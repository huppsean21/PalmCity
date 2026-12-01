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
        const float WalkClipSpeed = 1.5f, RunClipSpeed = 5.0f, SprintClipSpeed = 9.5f;

        // Unity bakes each clip's root turn from the average way the body faces, and these locomotion clips
        // lean their hips off the line of travel, so the whole body ran a few tens of degrees off its path
        // (measured by the smoke test's gait checks: hips turned 18 / 34 / 28 degrees). Turned back here.
        static readonly Dictionary<string, float> RootTurn = new Dictionary<string, float>
            { { "Walk", 18f }, { "WalkFormal", 18f }, { "Run", 34f }, { "Sprint", 28f } };

        /// <summary>Playback rate of each gait in the speed blend, measured (SmokeTest gait checks: the clip's ground
        /// speed at 1x against its threshold).</summary>
        static readonly Dictionary<string, float> ClipRate = new Dictionary<string, float>
            { { "Walk", 1.58f }, { "Run", 0.92f }, { "Sprint", 1.35f } };

        static readonly HashSet<string> Looping = new HashSet<string>
            { "Idle", "Walk", "Run", "Sprint", "JumpLoop", "Driving", "PistolIdle", "Aim", "Talk", "WalkFormal", "Punch" };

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
            importer.meshCompression = ModelImporterMeshCompression.Medium;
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

        /// <summary>Builds Animations/Human.controller from the imported clips. Safe to run again.</summary>
        [MenuItem("Palm City/Rebuild character animator")]
        public static void BuildController()
        {
            AssetDatabase.ImportAsset(AnimPath, ImportAssetOptions.ForceUpdate);
            Dictionary<string, AnimationClip> clips = Clips();
            string[] needed = { "Idle", "Walk", "Run", "Sprint", "JumpStart", "JumpLoop", "Driving", "Aim", "Shoot", "Death", "Punch", "Hit" };
            foreach (string n in needed)
            {
                if (!clips.ContainsKey(n))
                {
                    Debug.LogError("CHARACTERS missing clip " + n + " in " + AnimPath + " (have: " + string.Join(", ", clips.Keys) + ")");
                    return;
                }
            }

            AssetDatabase.DeleteAsset(ControllerPath);
            AnimatorController ac = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            ac.AddParameter("Speed", AnimatorControllerParameterType.Float);
            ac.AddParameter(new AnimatorControllerParameter { name = "Grounded", type = AnimatorControllerParameterType.Bool, defaultBool = true });
            ac.AddParameter("Seated", AnimatorControllerParameterType.Bool);
            ac.AddParameter("Dead", AnimatorControllerParameterType.Bool);
            ac.AddParameter("Punch", AnimatorControllerParameterType.Trigger);
            ac.AddParameter("Shoot", AnimatorControllerParameterType.Trigger);
            ac.AddParameter("Hit", AnimatorControllerParameterType.Trigger);

            AnimatorStateMachine sm = ac.layers[0].stateMachine;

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
