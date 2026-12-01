using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace PalmCity.DevTools
{
    /// <summary>
    /// Import settings for the Quaternius characters in Assets/Resources/Characters: every body is a
    /// Humanoid rig, so the Universal Animation Library clips (Animations/HumanAnims.fbx) play on the
    /// player, the police and the crowd alike. Also builds the shared Animator controller
    /// (Animations/Human.controller); run BuildController after changing the clips or states.
    /// </summary>
    public class CharacterImport : AssetPostprocessor
    {
        const string Root = "Assets/Resources/Characters/";
        const string AnimPath = Root + "Animations/HumanAnims.fbx";
        public const string ControllerPath = Root + "Animations/Human.controller";
        // the clips' own ground speeds (CharacterProbe.Gait); the same numbers are in CharacterKit for the game,
        // which this editor assembly can't reference
        // San Andreas's paces for CJ (citwiki ped style data): walk 1.6 m/s, jog 5.7, sprint held 6.7
        const float WalkClipSpeed = 1.6f, RunClipSpeed = 5.7f, SprintClipSpeed = 6.7f;

        // Unity bakes each clip's root turn from the average way the body faces, and these locomotion clips
        // lean their hips off the line of travel, so the whole body ran a few tens of degrees off its path
        // (measured by the smoke test's gait checks: hips turned 18 / 34 / 28 degrees). Turned back here.
        static readonly Dictionary<string, float> RootTurn = new Dictionary<string, float>
            { { "Walk", 18f }, { "WalkFormal", 18f }, { "Run", 34f }, { "Sprint", 28f } };

        /// <summary>Playback rate of each gait in the speed blend, measured (SmokeTest gait checks: the clip's ground
        /// speed at 1x against its threshold).</summary>
        static readonly Dictionary<string, float> ClipRate = new Dictionary<string, float>
            { { "Walk", 1.6f / 0.9494f }, { "Run", 5.7f / 5.97f }, { "Sprint", 6.7f / 7.037f } };
        // (thresholds over each clip's own ground speed at 1x, as measured by the SmokeTest gait checks)

        /// <summary>San Andreas's fight timings (ped.ifp, standard fist style): each move's state plays in this many seconds.</summary>
        static readonly Dictionary<string, float> MoveSeconds = new Dictionary<string, float>
            { { "Jab", 0.43f }, { "Cross", 0.77f }, { "HookRec", 0.40f }, { "Down", 1.4f } };

        static readonly HashSet<string> Looping = new HashSet<string>
            { "Idle", "Walk", "Run", "Sprint", "JumpLoop", "Driving", "PistolIdle", "Aim", "Talk", "WalkFormal", "Punch", "Swim", "SwimCrawl", "SwimIdle", "CrouchIdle", "CrouchWalk" };

        void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(Root))
                return;
            var importer = (ModelImporter)assetImporter;
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            // Unity keeps the avatar's bone list in the .meta file, so a re-exported model can be rigged against
            // its old hierarchy (once that tilted the player's head 90 degrees back): map the bones afresh every time
            HumanDescription human = importer.humanDescription;
            human.human = new HumanBone[0];
            human.skeleton = new SkeletonBone[0];
            importer.humanDescription = human;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            importer.importBlendShapes = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.isReadable = false;
            // the source meshes are flat shaded (every face its own normals), which reads as blocky low-poly up close,
            // worst on the hands: work the normals out again, smoothing across creases under 70 degrees
            importer.meshCompression = ModelImporterMeshCompression.Off;
            importer.weldVertices = true;
            importer.importNormals = ModelImporterNormals.Calculate;
            importer.normalCalculationMode = ModelImporterNormalCalculationMode.AngleWeighted;
            importer.normalSmoothingAngle = 70f;
            importer.importTangents = ModelImporterTangents.CalculateMikk;
            importer.optimizeGameObjects = false;   // code finds hand and hair objects by name
            bool clips = assetPath == AnimPath;
            importer.importAnimation = clips;
        }

        void OnPreprocessAnimation()
        {
            if (assetPath != AnimPath)
                return;
            var importer = (ModelImporter)assetImporter;
            ModelImporterClipAnimation[] defaults = importer.defaultClipAnimations;
            if (defaults == null || defaults.Length == 0)
                return;
            var list = new List<ModelImporterClipAnimation>();
            foreach (ModelImporterClipAnimation clip in defaults)
            {
                string name = clip.name.Contains("|") ? clip.name.Substring(clip.name.LastIndexOf('|') + 1) : clip.name;
                clip.name = name;
                clip.loopTime = Looping.Contains(name);
                clip.loopPose = false;
                // the clips have no root motion: keep the body where the code puts it
                clip.lockRootRotation = true;
                clip.lockRootHeightY = true;
                clip.lockRootPositionXZ = true;
                // face the way the body faces, not the way the clip was authored (Blender exports face -Z)
                clip.keepOriginalOrientation = false;
                clip.keepOriginalPositionY = true;
                clip.keepOriginalPositionXZ = true;
                clip.rotationOffset = RootTurn.TryGetValue(name, out float turn) ? turn : 0f;
                list.Add(clip);
            }
            importer.clipAnimations = list.ToArray();
        }

        static Dictionary<string, AnimationClip> Clips()
        {
            var clips = new Dictionary<string, AnimationClip>();
            foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(AnimPath))
            {
                if (o is AnimationClip c && !c.name.StartsWith("__preview__"))
                    clips[c.name] = c;
            }
            return clips;
        }

        // ---------- clips made here: a kick, a stomp, a guard, and the hand poses ----------
        // Neither Universal Animation Library has a kick, a stomp, a boxing guard or any finger animation, so these
        // are written as humanoid muscle curves (they play on every body on the controller). Each muscle's direction
        // is found on the player's rig first (which way raises the leg, bends the knee, curls a finger), so a pose is
        // given as a share of each muscle's travel rather than a raw value whose sign varies by muscle.

        const string AuthoredDir = Root + "Animations/Authored/";

        sealed class Rig : System.IDisposable
        {
            readonly GameObject m_go;
            readonly Animator m_anim;
            readonly HumanPoseHandler m_handler;
            HumanPose m_pose;
            readonly Dictionary<string, Vector2> m_range = new Dictionary<string, Vector2>();

            public bool Ok => m_anim != null && m_anim.isHuman;

            public Rig()
            {
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "Player/Player.fbx");
                if (prefab == null) return;
                m_go = Object.Instantiate(prefab);
                m_go.hideFlags = HideFlags.HideAndDontSave;
                m_anim = m_go.GetComponentInChildren<Animator>();
                if (m_anim == null || m_anim.avatar == null || !m_anim.avatar.isHuman) { m_anim = null; return; }
                m_handler = new HumanPoseHandler(m_anim.avatar, m_anim.transform);
                m_handler.GetHumanPose(ref m_pose);
            }

            public void Dispose()
            {
                m_handler?.Dispose();
                if (m_go != null) Object.DestroyImmediate(m_go);
            }

            Vector3 P(HumanBodyBones b)
            {
                Transform t = m_anim.GetBoneTransform(b);
                return t != null ? m_anim.transform.InverseTransformPoint(t.position) : Vector3.zero;
            }

            static float Bend(Vector3 a, Vector3 b, Vector3 c) => Vector3.Angle(b - a, c - b);

            /// <summary>A number that rises the way the muscle should go when its share goes from 0 to 1.</summary>
            float Metric(string muscle)
            {
                bool left = muscle.StartsWith("Left");
                HumanBodyBones U(HumanBodyBones l, HumanBodyBones r) => left ? l : r;
                if (muscle.EndsWith("Upper Leg Front-Back"))
                    return P(U(HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightLowerLeg)).z - P(U(HumanBodyBones.LeftUpperLeg, HumanBodyBones.RightUpperLeg)).z;
                if (muscle.EndsWith("Lower Leg Stretch"))
                    return Bend(P(U(HumanBodyBones.LeftUpperLeg, HumanBodyBones.RightUpperLeg)), P(U(HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightLowerLeg)), P(U(HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot)));
                if (muscle.EndsWith("Foot Up-Down"))
                    return P(U(HumanBodyBones.LeftToes, HumanBodyBones.RightToes)).y;
                if (muscle == "Spine Front-Back" || muscle == "Chest Front-Back" || muscle == "UpperChest Front-Back")
                    return P(HumanBodyBones.Head).z;
                if (muscle.EndsWith("Arm Down-Up"))
                    return P(U(HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm)).y;
                if (muscle.EndsWith("Arm Front-Back"))
                    return P(U(HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm)).z;
                if (muscle.EndsWith("Forearm Stretch"))
                    return Bend(P(U(HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm)), P(U(HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm)), P(U(HumanBodyBones.LeftHand, HumanBodyBones.RightHand)));
                if (muscle.EndsWith("Hand Down-Up"))
                    return P(U(HumanBodyBones.LeftMiddleProximal, HumanBodyBones.RightMiddleProximal)).y;
                // fingers: how far the finger bends at its joints
                foreach (string f in new[] { "Thumb", "Index", "Middle", "Ring", "Little" })
                {
                    if (!muscle.Contains(" " + f + " ") || !muscle.Contains("Stretched")) continue;
                    int fi = System.Array.IndexOf(new[] { "Thumb", "Index", "Middle", "Ring", "Little" }, f);
                    var prox = (HumanBodyBones)((left ? (int)HumanBodyBones.LeftThumbProximal : (int)HumanBodyBones.RightThumbProximal) + fi * 3);
                    Vector3 h = P(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand), a = P(prox), b = P(prox + 1), c = P(prox + 2);
                    return Bend(h, a, b) + Bend(a, b, c);
                }
                return float.NaN;
            }

            /// <summary>The raw muscle values at the two ends of the metric: (least, most).</summary>
            public Vector2 Range(string muscle)
            {
                if (m_range.TryGetValue(muscle, out Vector2 r)) return r;
                // the last finger joint has no bone past it to measure: it bends the same way as the middle joint
                if (muscle.Contains(" 3 Stretched")) { r = Range(muscle.Replace(" 3 Stretched", " 2 Stretched")); m_range[muscle] = r; return r; }
                int index = System.Array.IndexOf(HumanTrait.MuscleName, muscle);
                r = new Vector2(-1f, 1f);
                if (Ok && index >= 0)
                {
                    float lo = float.MaxValue, hi = float.MinValue, vlo = -1f, vhi = 1f;
                    for (int i = 0; i <= 20; i++)
                    {
                        float v = -1f + i * 0.1f;
                        for (int k = 0; k < m_pose.muscles.Length; k++) m_pose.muscles[k] = 0f;
                        m_pose.bodyPosition = Vector3.up;
                        m_pose.bodyRotation = Quaternion.identity;
                        m_pose.muscles[index] = v;
                        m_handler.SetHumanPose(ref m_pose);
                        float m = Metric(muscle);
                        if (float.IsNaN(m)) break;
                        if (m < lo) { lo = m; vlo = v; }
                        if (m > hi) { hi = m; vhi = v; }
                    }
                    if (hi - lo > 1e-3f) r = new Vector2(vlo, vhi);
                    else Debug.LogWarning("CHARACTERS muscle " + muscle + " moves nothing measurable");
                }
                m_range[muscle] = r;
                Debug.Log($"CHARACTERS muscle {muscle}: least {r.x:F1} most {r.y:F1}");
                return r;
            }

            public float Value(string muscle, float share) => Mathf.Lerp(Range(muscle).x, Range(muscle).y, share);
        }

        /// <summary>The curve name of a muscle in a humanoid clip (fingers are LeftHand.Index.1 Stretched).</summary>
        static string Prop(string muscle)
        {
            foreach (string side in new[] { "Left", "Right" })
                foreach (string f in new[] { "Thumb", "Index", "Middle", "Ring", "Little" })
                    if (muscle.StartsWith(side + " " + f + " "))
                        return side + "Hand." + f + "." + muscle.Substring(side.Length + f.Length + 2);
            return muscle;
        }

        static EditorCurveBinding Bind(string muscle) => EditorCurveBinding.FloatCurve("", typeof(Animator), Prop(muscle));

        /// <summary>One muscle's keys: (time, share of its travel); NaN share = the base pose's own value.</summary>
        struct Track { public string muscle; public float[] times, shares; }

        static AnimationClip Author(string name, AnimationClip basePose, Rig rig, float length, bool loop, params Track[] tracks)
        {
            var clip = new AnimationClip { name = name, frameRate = 30f };
            var overridden = new HashSet<string>();
            foreach (Track t in tracks) overridden.Add(Prop(t.muscle));
            if (basePose != null)
            {
                foreach (EditorCurveBinding b in AnimationUtility.GetCurveBindings(basePose))
                {
                    if (overridden.Contains(b.propertyName)) continue;
                    AnimationCurve src = AnimationUtility.GetEditorCurve(basePose, b);
                    if (src == null) continue;
                    float v = src.Evaluate(0f);
                    AnimationUtility.SetEditorCurve(clip, b, AnimationCurve.Constant(0f, length, v));
                }
            }
            foreach (Track t in tracks)
            {
                float baseValue = 0f;
                if (basePose != null)
                {
                    AnimationCurve src = AnimationUtility.GetEditorCurve(basePose, Bind(t.muscle));
                    if (src != null) baseValue = src.Evaluate(0f);
                }
                var keys = new Keyframe[t.times.Length];
                for (int i = 0; i < keys.Length; i++)
                    keys[i] = new Keyframe(t.times[i], float.IsNaN(t.shares[i]) ? baseValue : rig.Value(t.muscle, t.shares[i]));
                var curve = new AnimationCurve(keys);
                for (int i = 0; i < keys.Length; i++) AnimationUtility.SetKeyLeftTangentMode(curve, i, AnimationUtility.TangentMode.Auto);
                for (int i = 0; i < keys.Length; i++) AnimationUtility.SetKeyRightTangentMode(curve, i, AnimationUtility.TangentMode.Auto);
                AnimationUtility.SetEditorCurve(clip, Bind(t.muscle), curve);
            }
            AnimationClipSettings settings = basePose != null ? AnimationUtility.GetAnimationClipSettings(basePose) : new AnimationClipSettings();
            settings.loopTime = loop;
            settings.startTime = 0f;
            settings.stopTime = length;
            AnimationUtility.SetAnimationClipSettings(clip, settings);

            Directory.CreateDirectory(AuthoredDir);
            string path = AuthoredDir + name + ".anim";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(clip, path);
            Debug.Log($"CHARACTERS authored {name}: {AnimationUtility.GetCurveBindings(clip).Length} curves, human={clip.humanMotion}");
            return clip;
        }

        static Track K(string muscle, float[] times, params float[] shares) => new Track { muscle = muscle, times = times, shares = shares };
        const float B = float.NaN;   // the base pose's value

        static Track[] Guard(float[] times, params float[] amount)
        {
            var list = new List<Track>();
            foreach (string side in new[] { "Left", "Right" })
            {
                float[] up = new float[amount.Length], fwd = new float[amount.Length], bend = new float[amount.Length];
                for (int i = 0; i < amount.Length; i++)
                {
                    bool none = float.IsNaN(amount[i]);
                    up[i] = none ? B : 0.55f * amount[i] + 0.05f;
                    fwd[i] = none ? B : 0.5f + 0.32f * amount[i];
                    bend[i] = none ? B : 0.92f * amount[i];
                }
                list.Add(K(side + " Arm Down-Up", times, up));
                list.Add(K(side + " Arm Front-Back", times, fwd));
                list.Add(K(side + " Forearm Stretch", times, bend));
            }
            return list.ToArray();
        }

        /// <summary>A copy of a move with its legs, hips height and forward bend pulled toward the idle stance
        /// (keep = share of the move's own travel left).</summary>
        static AnimationClip Upright(AnimationClip src, AnimationClip idle, float keep)
        {
            var clip = new AnimationClip { name = src.name + "Upright", frameRate = src.frameRate };
            int softened = 0;
            foreach (EditorCurveBinding b in AnimationUtility.GetCurveBindings(src))
            {
                AnimationCurve c = AnimationUtility.GetEditorCurve(src, b);
                string n = b.propertyName;
                bool soften = n.Contains("Leg") || n.Contains("Foot") || n.Contains("Toes") || n == "RootT.y"
                    || n == "Spine Front-Back" || n == "Chest Front-Back" || n == "UpperChest Front-Back";
                if (soften && c != null && c.length > 0)
                {
                    AnimationCurve ic = idle != null ? AnimationUtility.GetEditorCurve(idle, b) : null;
                    float rest = ic != null && ic.length > 0 ? ic.Evaluate(0f) : c.keys[0].value;
                    Keyframe[] k = c.keys;
                    for (int i = 0; i < k.Length; i++)
                    {
                        k[i].value = rest + (k[i].value - rest) * keep;
                        k[i].inTangent *= keep; k[i].outTangent *= keep;
                    }
                    c.keys = k;
                    softened++;
                }
                AnimationUtility.SetEditorCurve(clip, b, c);
            }
            AnimationUtility.SetAnimationClipSettings(clip, AnimationUtility.GetAnimationClipSettings(src));
            Directory.CreateDirectory(AuthoredDir);
            string path = AuthoredDir + clip.name + ".anim";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(clip, path);
            Debug.Log($"CHARACTERS authored {clip.name}: {softened} leg/hip curves pulled toward standing");
            return clip;
        }

        static void AuthorClips(Dictionary<string, AnimationClip> clips)
        {
            using (var rig = new Rig())
            {
                if (!rig.Ok) { Debug.LogError("CHARACTERS no player rig to author clips on"); return; }
                AnimationClip idle = clips["Idle"];

                // front kick, 0.77 s (San Andreas FightKick): chamber the knee, snap the leg out at waist height, back
                float[] kt = { 0f, 0.14f, 0.30f, 0.42f, 0.58f, 0.77f };
                var kick = new List<Track>
                {
                    K("Right Upper Leg Front-Back", kt, B, 0.62f, 0.92f, 0.92f, 0.6f, B),
                    K("Right Lower Leg Stretch", kt, B, 0.85f, 0.04f, 0.06f, 0.75f, B),
                    K("Left Lower Leg Stretch", kt, B, 0.22f, 0.18f, 0.18f, 0.2f, B),
                    K("Spine Front-Back", kt, B, 0.45f, 0.36f, 0.38f, 0.46f, B),
                };
                kick.AddRange(Guard(kt, B, 0.8f, 0.7f, 0.7f, 0.8f, B));
                clips["Kick"] = Author("Kick", idle, rig, 0.77f, false, kick.ToArray());

                // stomp on someone on the ground, 0.93 s (San Andreas FightA_G): knee up, drive the heel down, recover
                float[] st = { 0f, 0.28f, 0.45f, 0.62f, 0.93f };
                var stomp = new List<Track>
                {
                    K("Right Upper Leg Front-Back", st, B, 0.75f, 0.58f, 0.58f, B),
                    K("Right Lower Leg Stretch", st, B, 0.9f, 0.25f, 0.25f, B),
                    K("Left Lower Leg Stretch", st, B, 0.3f, 0.35f, 0.3f, B),
                    K("Spine Front-Back", st, B, 0.6f, 0.72f, 0.7f, B),
                };
                stomp.AddRange(Guard(st, B, 0.6f, 0.4f, 0.4f, B));
                clips["Stomp"] = Author("Stomp", idle, rig, 0.93f, false, stomp.ToArray());

                // the guard: fists up in front of the face (arms layer), held
                clips["Block"] = Author("Block", idle, rig, 1f, true, Guard(new[] { 0f, 1f }, 1f, 1f));

                // the hands: a relaxed curl (each finger a little more than the one before, as a resting hand does) and a grip
                Track[] Hands(float[] fingers, float thumb)
                {
                    var t = new List<Track>();
                    string[] names = { "Index", "Middle", "Ring", "Little" };
                    foreach (string side in new[] { "Left", "Right" })
                    {
                        for (int j = 1; j <= 3; j++)
                            t.Add(K($"{side} Thumb {j} Stretched", new[] { 0f, 1f }, thumb, thumb));
                        for (int f = 0; f < names.Length; f++)
                            for (int j = 1; j <= 3; j++)
                                t.Add(K($"{side} {names[f]} {j} Stretched", new[] { 0f, 1f }, fingers[f], fingers[f]));
                    }
                    return t.ToArray();
                }
                // UAL's cross drops into a deep lunge; San Andreas's cross stays upright and the power comes from
                // the trunk turning. Keep the arms and trunk turn, take the legs and hip drop most of the way back to standing.
                if (clips.TryGetValue("PunchCross", out AnimationClip crossSrc) && crossSrc != null)
                    clips["PunchCross"] = Upright(crossSrc, idle, 0.35f);
                if (clips.TryGetValue("Hook", out AnimationClip hookSrc) && hookSrc != null)
                    clips["Hook"] = Upright(hookSrc, idle, 0.2f);
                clips["HandRelaxed"] = Author("HandRelaxed", null, rig, 1f, true, Hands(new[] { 0.3f, 0.36f, 0.42f, 0.48f }, 0.2f));
                clips["HandGrip"] = Author("HandGrip", null, rig, 1f, true, Hands(new[] { 0.9f, 0.92f, 0.94f, 0.95f }, 0.7f));
            }
            AssetDatabase.SaveAssets();
        }

        /// <summary>Builds Animations/Human.controller from the imported clips. Safe to run again.</summary>
        [MenuItem("Palm City/Rebuild character animator")]
        public static void BuildController()
        {
            AssetDatabase.ImportAsset(AnimPath, ImportAssetOptions.ForceUpdate);
            Dictionary<string, AnimationClip> clips = Clips();
            string[] needed = { "Idle", "Walk", "Run", "Sprint", "JumpStart", "JumpLoop", "Driving", "Aim", "Shoot", "Death", "Punch", "Hit",
                "PunchCross", "Hook", "HookRec", "Knockdown", "GetUp", "HitHead", "Swim", "SwimCrawl", "SwimIdle", "ClimbOut", "CrouchIdle", "CrouchWalk" };
            foreach (string n in needed)
            {
                if (!clips.ContainsKey(n))
                {
                    Debug.LogError("CHARACTERS missing clip " + n + " in " + AnimPath + " (have: " + string.Join(", ", clips.Keys) + ")");
                    return;
                }
            }

            AuthorClips(clips);
            foreach (string n in new[] { "Kick", "Stomp", "Block", "HandRelaxed", "HandGrip" })
                if (!clips.ContainsKey(n) || clips[n] == null) { Debug.LogError("CHARACTERS could not author " + n); return; }

            AssetDatabase.DeleteAsset(ControllerPath);
            AnimatorController ac = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            ac.AddParameter("Speed", AnimatorControllerParameterType.Float);
            ac.AddParameter(new AnimatorControllerParameter { name = "Grounded", type = AnimatorControllerParameterType.Bool, defaultBool = true });
            ac.AddParameter("Seated", AnimatorControllerParameterType.Bool);
            ac.AddParameter("Dead", AnimatorControllerParameterType.Bool);
            ac.AddParameter("Punch", AnimatorControllerParameterType.Trigger);
            ac.AddParameter("Shoot", AnimatorControllerParameterType.Trigger);
            ac.AddParameter("Hit", AnimatorControllerParameterType.Trigger);
            ac.AddParameter("GripL", AnimatorControllerParameterType.Float);
            ac.AddParameter("GripR", AnimatorControllerParameterType.Float);
            ac.AddParameter(new AnimatorControllerParameter { name = "GetUpSpeed", type = AnimatorControllerParameterType.Float, defaultFloat = 1f });

            AnimatorStateMachine sm = ac.layers[0].stateMachine;
            {
                // the base layer's IK pass plants the feet on slopes (FootIK)
                AnimatorControllerLayer[] baseLayers = ac.layers;
                baseLayers[0].iKPass = true;
                ac.layers = baseLayers;
            }

            // the player: speed in metres a second picks the gait
            BlendTree tree;
            AnimatorState loco = ac.CreateBlendTreeInController("Locomotion", out tree, 0);
            tree.blendType = BlendTreeType.Simple1D;
            tree.blendParameter = "Speed";
            tree.useAutomaticThresholds = false;
            tree.AddChild(clips["Idle"], 0f);
            tree.AddChild(clips["Walk"], WalkClipSpeed);
            tree.AddChild(clips["Run"], RunClipSpeed);
            tree.AddChild(clips["Sprint"], SprintClipSpeed);
            // each gait played at the rate that makes its steps cover the ground at its threshold speed
            ChildMotion[] kids = tree.children;
            for (int k = 0; k < kids.Length; k++)
                if (kids[k].motion != null && ClipRate.TryGetValue(kids[k].motion.name, out float rate)) kids[k].timeScale = rate;
            tree.children = kids;
            sm.defaultState = loco;

            // single clips, also played directly by name (people on the pavement use these)
            AnimatorState Add(string name, string clip, Vector3 pos)
            {
                AnimatorState s = sm.AddState(name, pos);
                s.motion = clips[clip];
                return s;
            }
            Add("Idle", "Idle", new Vector3(300, -120));
            Add("Walk", "Walk", new Vector3(300, -60));
            Add("Run", "Run", new Vector3(300, 0));
            Add("Sprint", "Sprint", new Vector3(300, 60));
            AnimatorState jump = Add("Jump", "JumpLoop", new Vector3(560, -120));
            AnimatorState drive = Add("Driving", "Driving", new Vector3(560, -40));
            AnimatorState punch = Add("Punch", "Punch", new Vector3(560, 40));
            AnimatorState hit = Add("Hit", "Hit", new Vector3(560, 120));
            AnimatorState death = Add("Death", "Death", new Vector3(560, 200));
            if (clips.ContainsKey("Talk")) Add("Talk", "Talk", new Vector3(300, 120));

            AnimatorStateTransition T(AnimatorState from, AnimatorState to, float fade)
            {
                AnimatorStateTransition t = from.AddTransition(to);
                t.hasExitTime = false;
                t.duration = fade;
                return t;
            }
            T(loco, jump, 0.12f).AddCondition(AnimatorConditionMode.IfNot, 0, "Grounded");
            T(jump, loco, 0.12f).AddCondition(AnimatorConditionMode.If, 0, "Grounded");
            T(loco, drive, 0.25f).AddCondition(AnimatorConditionMode.If, 0, "Seated");
            T(drive, loco, 0.25f).AddCondition(AnimatorConditionMode.IfNot, 0, "Seated");
            T(loco, punch, 0.05f).AddCondition(AnimatorConditionMode.If, 0, "Punch");
            AnimatorStateTransition back = punch.AddTransition(loco);
            back.hasExitTime = true; back.exitTime = 0.8f; back.duration = 0.1f;
            T(loco, hit, 0.05f).AddCondition(AnimatorConditionMode.If, 0, "Hit");
            AnimatorStateTransition hitBack = hit.AddTransition(loco);
            hitBack.hasExitTime = true; hitBack.exitTime = 0.85f; hitBack.duration = 0.1f;
            // fighting (played by name from code), timed to San Andreas's moves
            AnimatorState Timed(string name, string clip, Vector3 pos, float seconds = 0f)
            {
                AnimatorState st = Add(name, clip, pos);
                if (seconds <= 0f) MoveSeconds.TryGetValue(name, out seconds);
                if (seconds > 0f && clips[clip].length > 0f) st.speed = clips[clip].length / seconds;
                return st;
            }
            void Back(AnimatorState from, AnimatorState to, float exit = 0.95f, float fade = 0.1f)
            {
                AnimatorStateTransition t = from.AddTransition(to);
                t.hasExitTime = true; t.exitTime = exit; t.duration = fade;
            }
            Back(Timed("Jab", "Punch", new Vector3(820, -160)), loco);
            Back(Timed("Cross", "PunchCross", new Vector3(820, -100)), loco);
            AnimatorState hook = Timed("Hook", "Hook", new Vector3(820, -40), clips["Hook"].length);
            AnimatorState hookRec = Timed("HookRec", "HookRec", new Vector3(1040, -40));
            Back(hook, hookRec, 1f, 0.04f);
            Back(hookRec, loco);
            Back(Timed("Kick", "Kick", new Vector3(820, 20)), loco);
            Back(Timed("Stomp", "Stomp", new Vector3(820, 80)), loco);
            Back(Timed("HitHead", "HitHead", new Vector3(820, 140)), loco, 0.9f);
            // knocked down: thrown over, then lying still (the get-up clip held at its first frame by GetUpSpeed 0)
            // until code sets GetUpSpeed to 1 and the body gets up (San Andreas getup_front: 1.4 s)
            AnimatorState knock = Timed("Knockdown", "Knockdown", new Vector3(820, 200), clips["Knockdown"].length);
            AnimatorState down = Timed("Down", "GetUp", new Vector3(1040, 200));
            down.speedParameter = "GetUpSpeed";
            down.speedParameterActive = true;
            Back(knock, down, 1f, 0.12f);
            Back(down, loco, 0.92f, 0.25f);

            // in the water (played by name from Swimmer and BeachLife): breaststroke, the crawl (a quicker stroke rate),
            // treading water, and hauling out onto a ledge (Swimmer.ClimbSeconds)
            Timed("Swim", "Swim", new Vector3(1260, -160), clips["Swim"].length);
            Timed("SwimCrawl", "SwimCrawl", new Vector3(1260, -100), clips["SwimCrawl"].length / 1.5f);
            Timed("SwimIdle", "SwimIdle", new Vector3(1260, -40), clips["SwimIdle"].length);
            Back(Timed("ClimbOut", "ClimbOut", new Vector3(1260, 20), 1.0f), loco, 0.97f, 0.1f);
            // behind low cover (played by name from Cover): crouched still and crouch-walking along it
            Timed("CrouchIdle", "CrouchIdle", new Vector3(1260, 80), clips["CrouchIdle"].length);
            Timed("CrouchWalk", "CrouchWalk", new Vector3(1260, 140), clips["CrouchWalk"].length);

            AnimatorStateTransition die = sm.AddAnyStateTransition(death);
            die.hasExitTime = false; die.duration = 0.1f; die.canTransitionToSelf = false;
            die.AddCondition(AnimatorConditionMode.If, 0, "Dead");
            T(death, loco, 0.2f).AddCondition(AnimatorConditionMode.IfNot, 0, "Dead");

            // the arms: aiming a gun, layered over whatever the legs are doing (weight set by code)
            var mask = new AvatarMask { name = "Arms" };
            for (int i = 0; i < (int)AvatarMaskBodyPart.LastBodyPart; i++)
            {
                var part = (AvatarMaskBodyPart)i;
                bool on = part == AvatarMaskBodyPart.LeftArm || part == AvatarMaskBodyPart.RightArm || part == AvatarMaskBodyPart.LeftFingers
                    || part == AvatarMaskBodyPart.RightFingers || part == AvatarMaskBodyPart.Head;
                mask.SetHumanoidBodyPartActive(part, on);
            }
            AssetDatabase.AddObjectToAsset(mask, ac);
            ac.AddLayer("Arms");
            AnimatorControllerLayer[] layers = ac.layers;
            layers[1].avatarMask = mask;
            layers[1].defaultWeight = 0f;
            layers[1].blendingMode = AnimatorLayerBlendingMode.Override;
            layers[1].iKPass = true;   // AimIK points the arms where the body faces
            ac.layers = layers;
            AnimatorStateMachine arms = ac.layers[1].stateMachine;
            AnimatorState aim = arms.AddState("Aim", new Vector3(300, 0));
            aim.motion = clips["Aim"];
            AnimatorState shoot = arms.AddState("Shoot", new Vector3(300, 80));
            shoot.motion = clips["Shoot"];
            arms.defaultState = aim;
            AnimatorStateTransition fire = aim.AddTransition(shoot);
            fire.hasExitTime = false; fire.duration = 0.03f;
            fire.AddCondition(AnimatorConditionMode.If, 0, "Shoot");
            AnimatorStateTransition recover = shoot.AddTransition(aim);
            recover.hasExitTime = true; recover.exitTime = 0.9f; recover.duration = 0.08f;
            // the fists-up guard, blended in by the same layer weight
            AnimatorState block = arms.AddState("Block", new Vector3(300, 160));
            block.motion = clips["Block"];

            // the hands: one layer per hand, masked to its fingers, relaxed curl (0) to a full grip (1).
            // Vehicles and weapons drive GripL / GripR through CharacterKit.SetGrip
            foreach (bool left in new[] { true, false })
            {
                string side = left ? "LeftHand" : "RightHand";
                var handMask = new AvatarMask { name = side };
                for (int i = 0; i < (int)AvatarMaskBodyPart.LastBodyPart; i++)
                    handMask.SetHumanoidBodyPartActive((AvatarMaskBodyPart)i, (AvatarMaskBodyPart)i == (left ? AvatarMaskBodyPart.LeftFingers : AvatarMaskBodyPart.RightFingers));
                AssetDatabase.AddObjectToAsset(handMask, ac);
                ac.AddLayer(side);
                AnimatorControllerLayer[] ls = ac.layers;
                int li = ls.Length - 1;
                ls[li].avatarMask = handMask;
                ls[li].defaultWeight = 1f;
                ls[li].blendingMode = AnimatorLayerBlendingMode.Override;
                ac.layers = ls;
                BlendTree grip;
                AnimatorState pose = ac.CreateBlendTreeInController("Hand", out grip, li);
                grip.blendType = BlendTreeType.Simple1D;
                grip.blendParameter = left ? "GripL" : "GripR";
                grip.useAutomaticThresholds = false;
                grip.AddChild(clips["HandRelaxed"], 0f);
                grip.AddChild(clips["HandGrip"], 1f);
                ac.layers[li].stateMachine.defaultState = pose;
            }

            EditorUtility.SetDirty(ac);
            AssetDatabase.SaveAssets();
            Debug.Log("CHARACTERS controller built with clips: " + string.Join(", ", clips.Keys));
        }

        /// <summary>Command line: reimport the characters, rebuild the controller and report the avatars.</summary>
        public static void BuildFromCommandLine()
        {
            AssetDatabase.ImportAsset(Root.TrimEnd('/'), ImportAssetOptions.ImportRecursive | ImportAssetOptions.ForceUpdate);
            BuildController();
            foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { Root.TrimEnd('/') }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                Avatar avatar = AssetDatabase.LoadAssetAtPath<Avatar>(path);
                Debug.Log($"CHARACTERS avatar {Path.GetFileName(path)} valid={(avatar != null && avatar.isValid)} human={(avatar != null && avatar.isHuman)}");
            }
            EditorApplication.Exit(0);
        }
    }
}
