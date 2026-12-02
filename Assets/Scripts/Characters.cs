using System.Collections.Generic;
using UnityEngine;

namespace PalmCity
{
    /// <summary>Which character model a body was made from (for tests and debugging).</summary>
    public class CharacterVariant : MonoBehaviour
    {
        public string Variant;
    }

    /// <summary>
    /// The Quaternius characters (CC0) in Resources/Characters: one Humanoid skeleton shared by the
    /// player, the police and the crowd, all driven by the same Animator controller built from the
    /// Universal Animation Library clips. Materials are swapped for the game's own flat-colour ones.
    /// </summary>
    public static class CharacterKit
    {
        public const string ControllerPath = "Characters/Animations/Human";
        public const string PlayerPath = "Characters/Player/Player";
        public const string OfficerPath = "Characters/Police/Officer";
        public const string CrowdFolder = "Characters/Crowd";

        static RuntimeAnimatorController s_controller;
        public static RuntimeAnimatorController Controller
        {
            get
            {
                if (s_controller == null)
                    s_controller = Resources.Load<RuntimeAnimatorController>(ControllerPath);
                return s_controller;
            }
        }

        // the speed blend's thresholds: San Andreas's paces for CJ (citwiki ped style data) of walk 1.6 m/s, jog 5.7
        // and held sprint 6.7. Each clip plays at the rate (CharacterImport.ClipRate, measured from its planted
        // feet) that makes its steps cover exactly that, so steps match the ground speed
        public const float WalkClipSpeed = 1.6f, RunClipSpeed = 5.7f, SprintClipSpeed = 6.7f;
        /// <summary>How fast the jog clip really carries a planted foot back (measured 4.75-5.5 m/s by the gait check,
        /// not the 5.7 the blend tree is keyed to), so the jog plays a little fast to keep the feet from skating.</summary>
        public const float RunClipGround = 5.1f;

        /// <summary>The ground speed the blended walk, jog and sprint clips really carry the feet at when the speed
        /// parameter is <paramref name="speed"/> (the clips' own speeds, with the jog's measured value).</summary>
        public static float ClipGroundSpeed(float speed)
        {
            if (speed <= WalkClipSpeed) return Mathf.Max(speed, 0.01f);
            if (speed <= RunClipSpeed) return Mathf.Lerp(WalkClipSpeed, RunClipGround, Mathf.InverseLerp(WalkClipSpeed, RunClipSpeed, speed));
            if (speed <= SprintClipSpeed) return Mathf.Lerp(RunClipGround, SprintClipSpeed, Mathf.InverseLerp(RunClipSpeed, SprintClipSpeed, speed));
            return SprintClipSpeed;
        }

        public static readonly int SpeedId = Animator.StringToHash("Speed");
        public static readonly int GroundedId = Animator.StringToHash("Grounded");
        public static readonly int SeatedId = Animator.StringToHash("Seated");
        public static readonly int DeadId = Animator.StringToHash("Dead");
        public static readonly int PunchId = Animator.StringToHash("Punch");
        public static readonly int ShootId = Animator.StringToHash("Shoot");
        public static readonly int HitId = Animator.StringToHash("Hit");
        public static readonly int GripLId = Animator.StringToHash("GripL");
        public static readonly int GripRId = Animator.StringToHash("GripR");
        public static readonly int GetUpSpeedId = Animator.StringToHash("GetUpSpeed");

        // ---------- hands ----------
        // Every body on the shared controller has two finger layers (LeftHand, RightHand, masked to the fingers):
        // a relaxed curl at grip 0 and a closed grip (steering wheel, handlebar, gun, fist) at 1, blended by the
        // GripL / GripR parameters. Vehicles and weapons call SetGrip; nothing else is needed.

        public enum Hand { Left, Right, Both }

        /// <summary>Closes a hand: 0 = relaxed, 1 = a full grip around a bar ~3-4 cm thick (wheel rim, handlebar,
        /// pistol grip). Safe on any animator (does nothing without the hand layers).</summary>
        public static void SetGrip(Animator anim, Hand hand, float amount)
        {
            if (anim == null || anim.runtimeAnimatorController == null)
                return;
            amount = Mathf.Clamp01(amount);
            if (hand != Hand.Right && HasParam(anim, GripLId)) anim.SetFloat(GripLId, amount);
            if (hand != Hand.Left && HasParam(anim, GripRId)) anim.SetFloat(GripRId, amount);
        }

        /// <summary>How closed a hand is (0 relaxed .. 1 gripping).</summary>
        public static float GetGrip(Animator anim, Hand hand)
        {
            if (anim == null || anim.runtimeAnimatorController == null)
                return 0f;
            int id = hand == Hand.Left ? GripLId : GripRId;
            return HasParam(anim, id) ? anim.GetFloat(id) : 0f;
        }

        /// <summary>Both hands back to the relaxed curl.</summary>
        public static void RelaxHands(Animator anim) => SetGrip(anim, Hand.Both, 0f);

        static bool HasParam(Animator anim, int id)
        {
            foreach (AnimatorControllerParameter p in anim.parameters)
                if (p.nameHash == id) return true;
            return false;
        }

        /// <summary>How bent a finger is, in degrees (0 = dead straight): the angle between its first and second
        /// bones, averaged over index, middle, ring and little fingers. For tests and for the vehicles' hand checks.</summary>
        public static float FingerCurl(Animator anim, bool left)
        {
            if (anim == null || !anim.isHuman)
                return -1f;
            HumanBodyBones[] first = left
                ? new[] { HumanBodyBones.LeftIndexProximal, HumanBodyBones.LeftMiddleProximal, HumanBodyBones.LeftRingProximal, HumanBodyBones.LeftLittleProximal }
                : new[] { HumanBodyBones.RightIndexProximal, HumanBodyBones.RightMiddleProximal, HumanBodyBones.RightRingProximal, HumanBodyBones.RightLittleProximal };
            float sum = 0f;
            int n = 0;
            foreach (HumanBodyBones b in first)
            {
                Transform a = anim.GetBoneTransform(b), m = anim.GetBoneTransform(b + 1), d = anim.GetBoneTransform(b + 2);
                if (a == null || m == null) continue;
                Vector3 one = m.position - a.position;
                Vector3 two = d != null ? d.position - m.position : m.rotation * (Quaternion.Inverse(a.rotation) * one);
                // the hand to the knuckle, then the finger: a curl bends at the knuckle too
                Transform hand = anim.GetBoneTransform(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
                float knuckle = hand != null ? Vector3.Angle(a.position - hand.position, one) : 0f;
                sum += Vector3.Angle(one, two) + knuckle;
                n++;
            }
            return n > 0 ? sum / n : -1f;
        }

        /// <summary>
        /// Makes a body from a character prefab: sets up its Animator and replaces each material with the
        /// game's material of the same colour (or the colour given for that material's name).
        /// </summary>
        public static Animator Spawn(GameObject prefab, Transform parent, string variant, Dictionary<string, Color> recolour = null)
        {
            GameObject go = Object.Instantiate(prefab, parent, false);
            go.name = variant;
            go.AddComponent<CharacterVariant>().Variant = variant;
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;

            foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
            {
                Material[] mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    string key = BaseName(mats[i]);
                    Color c = mats[i] != null ? mats[i].color : Color.grey;
                    if (recolour != null && recolour.TryGetValue(key, out Color over))
                        c = over;
                    c.a = 1f;
                    mats[i] = Prims.Mat(c);
                }
                r.sharedMaterials = mats;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                if (r is SkinnedMeshRenderer smr)
                    smr.updateWhenOffscreen = false;
            }

            Animator anim = go.GetComponent<Animator>();
            if (anim == null)
                anim = go.AddComponent<Animator>();
            anim.runtimeAnimatorController = Controller;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            if (go.GetComponent<ArmSwing>() == null) go.AddComponent<ArmSwing>();
            return anim;
        }

        /// <summary>A material's name without Unity's " (Instance)" and FBX numbering.</summary>
        public static string BaseName(Material m)
        {
            if (m == null)
                return "";
            string n = m.name.Replace(" (Instance)", "");
            int dot = n.IndexOf('.');
            return dot > 0 ? n.Substring(0, dot) : n;
        }

        /// <summary>True when every renderer under root has a working material (nothing would draw pink).</summary>
        public static bool MaterialsOk(GameObject root, out string problem)
        {
            problem = "";
            if (root == null) { problem = "missing"; return false; }
            int count = 0;
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            {
                count++;
                foreach (Material m in r.sharedMaterials)
                {
                    if (m == null) { problem = r.name + ": no material"; return false; }
                    if (m.shader == null || !m.shader.isSupported || m.shader.name.Contains("InternalError"))
                    {
                        problem = r.name + ": shader " + (m.shader != null ? m.shader.name : "none");
                        return false;
                    }
                }
            }
            if (count == 0) { problem = root.name + ": nothing to draw"; return false; }
            return true;
        }

        /// <summary>How tall a body stands, measured from its skeleton (top of the head above the feet).</summary>
        public static float Height(Animator anim)
        {
            Transform head = anim != null && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.Head) : null;
            if (head == null)
                return 1.8f;
            return Mathf.Max(0.5f, head.position.y - anim.transform.position.y + 0.17f * anim.transform.lossyScale.y);
        }

        /// <summary>
        /// A pistol held in a hand bone: returns its mount, a child of the hand whose -Y runs along the
        /// barrel. The grip sits at the mount; HoldGun keeps it in the palm every frame.
        /// </summary>
        public static Transform MakePistol(Transform hand, float length = 0.2f)
        {
            if (hand == null)
                return null;
            var mount = new GameObject("Gun Mount").transform;
            mount.SetParent(hand, false);
            var gun = new GameObject("Gun").transform;
            gun.SetParent(mount, false);
            Color metal = new Color(0.09f, 0.09f, 0.10f);
            Prims.Box("Barrel", gun, new Vector3(0f, -length * 0.5f, 0.02f), new Vector3(0.035f, length, 0.05f), metal, false);
            Prims.Box("Grip", gun, new Vector3(0f, 0f, -0.035f), new Vector3(0.035f, 0.05f, 0.11f), metal, false);
            return mount;
        }

        /// <summary>How far into the palm, from the wrist (the hand bone), a gun's grip sits.</summary>
        public const float PalmOffset = 0.06f;

        /// <summary>Keeps a gun in the palm: its barrel runs along the forearm, or straight ahead (body forward) when aiming.</summary>
        public static void HoldGun(Transform mount, Transform hand, Transform forearm, Transform body, float aim)
        {
            if (mount == null || hand == null || forearm == null || body == null)
                return;
            Vector3 along = (hand.position - forearm.position).normalized;
            Vector3 dir = Vector3.Slerp(along, body.forward, aim).normalized;
            Vector3 up = Vector3.ProjectOnPlane(body.up, dir);
            if (up.sqrMagnitude < 0.001f) up = body.forward;
            mount.SetPositionAndRotation(hand.position + along * PalmOffset, Quaternion.LookRotation(up.normalized, -dir));
            // some rigs carry a scale on their bones (the officer's is 100): keep the gun its real size
            Vector3 ls = hand.lossyScale;
            float k = (Mathf.Abs(ls.x) + Mathf.Abs(ls.y) + Mathf.Abs(ls.z)) / 3f;
            if (k > 1e-4f) mount.localScale = Vector3.one / k;
        }

        /// <summary>True when a held gun is drawn, hangs under the hand bone and its grip is within a few cm of it (for tests).</summary>
        public static bool GunInHand(Transform mount, Transform hand, out string detail)
        {
            detail = "no gun";
            if (mount == null || hand == null) return false;
            Transform grip = null;
            foreach (Transform t in mount.GetComponentsInChildren<Transform>(true))
                if (t.name == "Grip") grip = t;
            Renderer r = grip != null ? grip.GetComponent<Renderer>() : null;
            bool parented = mount.IsChildOf(hand);
            float d = grip != null ? Vector3.Distance(grip.position, hand.position) : 99f;
            bool drawn = r != null && r.enabled && r.gameObject.activeInHierarchy;
            float size = r != null ? r.bounds.size.magnitude : 99f;
            detail = $"drawn={drawn} parent={(mount.parent != null ? mount.parent.name : "none")} grip={d * 100f:F1}cm gripSize={size * 100f:F0}cm";
            return drawn && parented && d < 0.10f && size < 0.3f;
        }

        /// <summary>
        /// Which way a body faces and aims, in degrees off the flat direction to target: the root's forward,
        /// the chest's forward (worked out from the shoulders) and the aiming arm (shoulder to hand).
        /// </summary>
        public static void FacingError(Animator anim, Vector3 target, out float root, out float chest, out float arm)
        {
            root = chest = arm = 180f;
            if (anim == null || !anim.isHuman) return;
            Transform t = anim.transform;
            Vector3 to = target - t.position; to.y = 0f;
            if (to.sqrMagnitude < 1e-4f) return;
            Vector3 Flat(Vector3 v) { v.y = 0f; return v; }
            root = Vector3.Angle(Flat(t.forward), to);
            Transform sl = anim.GetBoneTransform(HumanBodyBones.LeftUpperArm), sr = anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
            Transform hr = anim.GetBoneTransform(HumanBodyBones.RightHand);
            if (sl != null && sr != null)
                chest = Vector3.Angle(Flat(Vector3.Cross(sr.position - sl.position, Vector3.up)), to);
            if (sr != null && hr != null)
                arm = Vector3.Angle(Flat(hr.position - sr.position), to);
        }

        public static readonly Color[] SkinTones =
        {
            new Color(0.93f, 0.76f, 0.62f), new Color(0.80f, 0.60f, 0.45f), new Color(0.62f, 0.42f, 0.28f),
            new Color(0.45f, 0.30f, 0.20f), new Color(0.30f, 0.20f, 0.14f),
        };
        public static readonly Color[] HairTones =
        {
            new Color(0.06f, 0.05f, 0.04f), new Color(0.22f, 0.13f, 0.07f), new Color(0.45f, 0.30f, 0.15f),
            new Color(0.75f, 0.62f, 0.35f), new Color(0.55f, 0.55f, 0.55f),
        };
    }

    /// <summary>
    /// Measures how well a body's steps match its ground speed (for tests). Every frame while it moves it
    /// samples each foot's ground contact point (the lower of ankle and toe tip), the body position and which
    /// way the hips face. A foot is planted while its contact point is within 3 cm of its lowest point in the
    /// window; a planted foot should not move along the ground.
    /// </summary>
    [DefaultExecutionOrder(10000)]
    public class GaitMeter : MonoBehaviour
    {
        public Animator Anim;
        /// <summary>The transform that moves the body around (its forward is the travel direction).</summary>
        public Transform Body;

        struct Sample { public Vector3 ankleL, toeL, ankleR, toeR, body; public Quaternion facing; public float hipYaw, dt; }
        readonly List<Sample> m_samples = new List<Sample>();
        Transform m_ankleL, m_ankleR, m_toeL, m_toeR, m_legL, m_legR;

        public void Restart() { m_samples.Clear(); }

        static Transform Toe(Animator a, HumanBodyBones toes, Transform ankle)
        {
            Transform t = a.GetBoneTransform(toes);
            if (t != null) return t;
            // no toe bone mapped: the ankle's child is the tip of the foot
            return ankle != null && ankle.childCount > 0 ? ankle.GetChild(0) : ankle;
        }

        /// <summary>Measuring a clip on a body that stands still (a calibration probe): no body travel is needed to read it.</summary>
        public bool Stationary;
        /// <summary>The clip ground speed (m/s per 1x playback) from the last Measure that could read one.</summary>
        public float LastClip = -1f;

        void LateUpdate()
        {
            if (!enabled) return;
            Capture(Time.deltaTime);
        }

        /// <summary>Records one frame's feet and body (LateUpdate does it every frame; a probe stepping its animator by hand calls it).</summary>
        public void Capture(float dt)
        {
            if (Anim == null || Body == null || !Anim.isHuman)
                return;
            if (m_ankleL == null)
            {
                m_ankleL = Anim.GetBoneTransform(HumanBodyBones.LeftFoot); m_ankleR = Anim.GetBoneTransform(HumanBodyBones.RightFoot);
                m_toeL = Toe(Anim, HumanBodyBones.LeftToes, m_ankleL); m_toeR = Toe(Anim, HumanBodyBones.RightToes, m_ankleR);
                m_legL = Anim.GetBoneTransform(HumanBodyBones.LeftUpperLeg); m_legR = Anim.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            }
            if (m_ankleL == null || m_ankleR == null || m_samples.Count > 1200)
                return;
            Vector3 hipsForward = Vector3.Cross(m_legR.position - m_legL.position, Vector3.up);
            hipsForward.y = 0f;
            Vector3 travel = Body.forward; travel.y = 0f;
            m_samples.Add(new Sample
            {
                ankleL = m_ankleL.position, toeL = m_toeL.position, ankleR = m_ankleR.position, toeR = m_toeR.position,
                body = Body.position, facing = Body.rotation, dt = dt,
                hipYaw = Vector3.SignedAngle(travel, hipsForward, Vector3.up),
            });
        }

        /// <summary>
        /// The worst slide over any window of windowSeconds, stepping by stepSeconds through the recording (a stride
        /// that skates for half a second must not hide inside a good average). Windows with too little contact to
        /// read are skipped; returns -1 if none could be read. average is the slide over the whole recording.
        /// </summary>
        public float MeasureWorstWindow(float windowSeconds, float stepSeconds, out float average, out int windows, out float startAt)
            => MeasureWorstWindow(windowSeconds, stepSeconds, out average, out windows, out startAt, out _);

        /// <summary>As above, with every window's slide listed ("0.0=0.03 0.4=0.05 ...", "-" where unreadable).</summary>
        public float MeasureWorstWindow(float windowSeconds, float stepSeconds, out float average, out int windows, out float startAt, out string perWindow)
        {
            var list = new System.Text.StringBuilder();
            average = Measure(out _, out _, out _); windows = 0; startAt = 0f;
            var all = new List<Sample>(m_samples);
            float worst = -1f, t0 = 0f, tAll = 0f;
            foreach (Sample x in all) tAll += x.dt;
            try
            {
                for (float t = 0f; t + windowSeconds <= tAll + 0.001f; t += stepSeconds)
                {
                    m_samples.Clear();
                    float acc = 0f;
                    foreach (Sample x in all)
                    {
                        if (acc >= t && acc < t + windowSeconds) m_samples.Add(x);
                        acc += x.dt;
                    }
                    float w = Measure(out _, out _, out _);
                    list.Append(w < 0f ? $"{t:F1}=- " : $"{t:F1}={w:F2} ");
                    if (w < 0f) continue;
                    windows++;
                    if (w > worst) { worst = w; t0 = t; }
                }
            }
            finally { m_samples.Clear(); m_samples.AddRange(all); }
            perWindow = list.ToString().TrimEnd();
            startAt = t0;
            return worst;
        }

        /// <summary>
        /// Planted-foot slide along the travel direction over body speed (0 = steps match the ground, 1 = the feet
        /// skate along with the body); -1 if nothing could be measured. detail has the numbers behind it.
        /// </summary>
        public float Measure(out string detail, out float sideways, out float hipYaw)
        {
            detail = "nothing measured"; sideways = 0f; hipYaw = 0f;
            if (m_samples.Count < 10) return -1f;
            float lowL = float.MaxValue, lowR = float.MaxValue, yaw = 0f;
            foreach (Sample s in m_samples)
            {
                lowL = Mathf.Min(lowL, Mathf.Min(s.ankleL.y, s.toeL.y) - s.body.y);
                lowR = Mathf.Min(lowR, Mathf.Min(s.ankleR.y, s.toeR.y) - s.body.y);
                yaw += s.hipYaw;
            }
            hipYaw = yaw / m_samples.Count;
            // fast gaits touch down briefly: if a 3 cm band catches too little of the stance, widen it to 6 cm
            float band = 0.03f;
            Vector3 foot, body;
            float planted, total;
            Collect(lowL, lowR, band, out foot, out body, out planted, out total);
            if (planted < total * 0.15f)
            {
                band = 0.06f;
                Collect(lowL, lowR, band, out foot, out body, out planted, out total);
            }
            if (planted < 0.02f || (!Stationary && body.z < 0.02f)) return -1f;
            Vector3 fv = foot / planted, bv = body / planted;
            sideways = fv.x;
            // how fast the clip carries a planted foot backwards (in the body's frame), per unit of playback speed
            float clip = Mathf.Sqrt((bv.z - fv.z) * (bv.z - fv.z) + fv.x * fv.x) / Mathf.Max(0.05f, Anim != null ? Anim.speed : 1f);
            LastClip = clip;
            if (Stationary) { detail = $"clip ground speed={clip:F2} m/s per 1x ({planted / Mathf.Max(total, 1e-4f) * 100f:F0}% planted)"; return clip; }
            detail = $"clip ground speed={clip:F2} m/s per 1x, planted foot forward={fv.z:F2} sideways={fv.x:F2} m/s, body={bv.z:F2} m/s (sideways {bv.x:F2}), planted {planted / Mathf.Max(total, 1e-4f) * 100f:F0}% (band {band * 100f:F0} cm), hips turned {hipYaw:F0} deg, animSpeed={(Anim != null ? Anim.speed : 0f):F2}";
            return Mathf.Abs(fv.z) / bv.z;
        }

        void Collect(float lowL, float lowR, float band, out Vector3 foot, out Vector3 body, out float planted, out float total)
        {
            foot = Vector3.zero; body = Vector3.zero; planted = 0f; total = 0f;
            for (int i = 1; i < m_samples.Count; i++)
            {
                Sample p = m_samples[i - 1], n = m_samples[i];
                Quaternion toLocal = Quaternion.Inverse(n.facing);
                Vector3 b = toLocal * (n.body - p.body);
                total += n.dt;
                for (int side = 0; side < 2; side++)
                {
                    Vector3 pa = side == 0 ? p.ankleL : p.ankleR, pt = side == 0 ? p.toeL : p.toeR;
                    Vector3 na = side == 0 ? n.ankleL : n.ankleR, nt = side == 0 ? n.toeL : n.toeR;
                    float low = side == 0 ? lowL : lowR;
                    // the contact point: whichever of heel/ankle and toe is lower in both frames
                    bool toe = nt.y < na.y && pt.y < pa.y;
                    Vector3 pc = toe ? pt : pa, nc = toe ? nt : na;
                    if (nc.y - n.body.y > low + band || pc.y - p.body.y > low + band) continue;
                    foot += toLocal * (nc - pc); body += b; planted += n.dt;
                }
            }
        }
    }

    /// <summary>
    /// Points the arms where the body faces while the arms layer (aiming) has weight: the aim clip alone
    /// leaves the arms off to one side, because its torso twist is masked out. Needs the IK pass on that layer.
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public class AimIK : MonoBehaviour
    {
        /// <summary>The transform whose forward is the aim (the body root).</summary>
        public Transform Body;
        Animator m_anim;

        void Awake() { m_anim = GetComponent<Animator>(); }

        void OnAnimatorIK(int layer)
        {
            // the arms layer's pass only (the base layer's pass plants the feet, FootIK)
            if (layer != 1 || m_anim == null || !m_anim.isHuman || m_anim.layerCount < 2)
                return;
            Transform body = Body != null ? Body : transform;
            float w = m_anim.GetLayerWeight(1);
            // the fists-up guard shares the arms layer: no gun to point
            if (m_anim.GetCurrentAnimatorStateInfo(1).IsName("Block") || m_anim.GetNextAnimatorStateInfo(1).IsName("Block")) w = 0f;
            m_anim.SetIKPositionWeight(AvatarIKGoal.RightHand, w);
            m_anim.SetIKPositionWeight(AvatarIKGoal.LeftHand, w * 0.9f);
            if (w < 0.01f)
                return;
            Transform sh = m_anim.GetBoneTransform(HumanBodyBones.RightUpperArm), el = m_anim.GetBoneTransform(HumanBodyBones.RightLowerArm),
                ha = m_anim.GetBoneTransform(HumanBodyBones.RightHand);
            if (sh == null || el == null || ha == null)
                return;
            float reach = (Vector3.Distance(sh.position, el.position) + Vector3.Distance(el.position, ha.position)) * 0.92f;
            Vector3 grip = sh.position + body.forward * reach;
            m_anim.SetIKPosition(AvatarIKGoal.RightHand, grip);
            // the left hand cups the right, just under and beside it
            m_anim.SetIKPosition(AvatarIKGoal.LeftHand, grip - body.right * 0.05f - body.up * 0.04f - body.forward * 0.03f);
        }
    }

    /// <summary>
    /// A police officer: sits at the wheel of a police car, and when the car has pulled up beside a
    /// suspect on foot, gets out and aims at them. Purely visual; the arrest itself is decided by Wanted.
    /// </summary>
    public class Officer : MonoBehaviour, IMeleeTarget
    {
        /// <summary>Every officer in the world (in a car or out of it).</summary>
        public static readonly List<Officer> All = new List<Officer>();
        public float health = 100f;
        public bool Dead { get; private set; }
        /// <summary>Knocked off his feet (a hook, a kick): lying there, then getting up.</summary>
        public bool Down => Time.time < m_downUntil;
        /// <summary>Can't shoot right now: down, reeling from a punch, or dead.</summary>
        public bool Incapacitated => Dead || Down || Time.time < m_reelUntil;
        /// <summary>Tests and pictures: stay standing beside the car whatever the wanted level.</summary>
        public bool HoldOut;
        float m_downUntil, m_getUpAt, m_reelUntil;

        void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        void OnDisable() { All.Remove(this); }

        // ---------- melee ----------
        public Transform Root => transform;
        public bool CanBeHit => Out && !Dead && Anim != null;
        public bool IsDown => Down;
        public bool IsPolice => true;

        public void TakeHit(MeleeHit hit)
        {
            if (!CanBeHit)
                return;
            health -= hit.damage;
            if (hit.by != null)
                hit.by.AddHeat("Assaulted an officer", 1, 3f);
            if (health <= 0f)
            {
                Dead = true;
                health = 0f;
                Anim.SetLayerWeight(1, 0f);
                Anim.SetBool(CharacterKit.DeadId, true);
                if (Gun != null) Gun.gameObject.SetActive(false);
                return;
            }
            if (hit.knockdown)
            {
                MeleeReactions.KnockDown(Anim, transform, hit.from);
                m_downUntil = Time.time + MeleeReactions.DownSeconds;
                m_getUpAt = Time.time + MeleeReactions.LieSeconds;
            }
            else
            {
                MeleeReactions.Flinch(Anim, transform, hit.from, hit.move);
                m_reelUntil = Time.time + MeleeReactions.ReelSeconds;
            }
        }

        /// <summary>Tests and pictures: get out and stand at the car door.</summary>
        public void StepOut()
        {
            HoldOut = true;
            if (Out || m_car == null) return;
            Out = true;
            transform.SetParent(null, true);
            transform.position = m_car.ExitPosition;
            if (Anim != null) Anim.SetBool(CharacterKit.SeatedId, false);
            if (Gun != null) Gun.gameObject.SetActive(true);
        }
        public Animator Anim { get; private set; }
        public bool Out { get; private set; }
        /// <summary>True at any time since spawning that the officer stood beside the car aiming.</summary>
        public bool HasAimed { get; private set; }
        public string Variant { get; private set; }

        Car m_car;
        Vector3 m_seatLocal;
        float m_aim;
        Transform m_hand, m_forearm;
        /// <summary>The officer's pistol (a child of his right hand bone), drawn whenever he is out of the car.</summary>
        public Transform Gun { get; private set; }
        public Transform Hand => m_hand;

        public static readonly Color Uniform = new Color(0.10f, 0.15f, 0.34f);

        /// <summary>SWAT (five stars) wear black.</summary>
        public static readonly Color SwatUniform = new Color(0.035f, 0.035f, 0.04f);
        public bool Swat { get; private set; }

        public static Officer Create(Car car, bool swat = false)
        {
            GameObject prefab = Resources.Load<GameObject>(CharacterKit.OfficerPath);
            if (prefab == null || car == null)
                return null;
            var holder = new GameObject("Officer");
            holder.transform.SetParent(car.transform, false);
            var recolour = new Dictionary<string, Color>
            {
                { "Swat", swat ? SwatUniform : Uniform }, { "Swat_Black", new Color(0.04f, 0.04f, 0.05f) }, { "Visor", new Color(0.05f, 0.07f, 0.10f) },
            };
            Animator anim = CharacterKit.Spawn(prefab, holder.transform, "Officer", recolour);
            var officer = holder.AddComponent<Officer>();
            officer.Anim = anim;
            officer.Variant = swat ? "SWAT" : "Officer";
            officer.Swat = swat;
            officer.m_car = car;
            officer.m_seatLocal = car.transform.InverseTransformPoint(car.SeatPosition);
            officer.m_hand = anim.GetBoneTransform(HumanBodyBones.RightHand);
            officer.m_forearm = anim.GetBoneTransform(HumanBodyBones.RightLowerArm);
            officer.Gun = CharacterKit.MakePistol(officer.m_hand);
            anim.gameObject.AddComponent<AimIK>().Body = holder.transform;
            // only a few officers exist and the player watches them closely: always pose them, even off screen
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            officer.Sit();
            return officer;
        }

        void Sit()
        {
            Out = false;
            transform.SetParent(m_car.transform, false);
            transform.localPosition = m_seatLocal;
            transform.localRotation = Quaternion.identity;
            if (Gun != null) Gun.gameObject.SetActive(false);
            if (Anim != null)
            {
                Anim.SetBool(CharacterKit.SeatedId, true);
                Anim.SetFloat(CharacterKit.SpeedId, 0f);
            }
        }

        /// <summary>Called every frame by the police car: suspect is who they are after (null when idle).</summary>
        public void Tick(Vector3? suspect, bool stopped, float reach = 9f)
        {
            if (m_car == null || Anim == null)
                return;
            if (m_car.Wrecked)
            {
                Anim.SetBool(CharacterKit.DeadId, true);
                return;
            }
            if (Dead)
                return;
            if (Out && (Down || Time.time < m_reelUntil))
            {
                // on the ground or reeling: no aiming, no getting back in until he is up
                m_aim = 0f;
                Anim.SetLayerWeight(1, 0f);
                CharacterKit.SetGrip(Anim, CharacterKit.Hand.Right, 1f);
                if (Down && Time.time >= m_getUpAt) Anim.SetFloat(CharacterKit.GetUpSpeedId, 1f);
                return;
            }
            bool getOut = HoldOut || (suspect.HasValue && stopped && Vector3.Distance(m_car.transform.position, suspect.Value) < reach);
            if (getOut && !Out)
            {
                Out = true;
                transform.SetParent(null, true);
                transform.position = m_car.ExitPosition;
                Anim.SetBool(CharacterKit.SeatedId, false);
                if (Gun != null) Gun.gameObject.SetActive(true);
            }
            else if (!getOut && Out)
            {
                Sit();
            }

            if (Out && suspect.HasValue)
            {
                Vector3 flat = suspect.Value - transform.position;
                flat.y = 0f;
                if (flat.sqrMagnitude > 0.01f)
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(flat), 540f * Time.deltaTime);
                Vector3 p = transform.position;
                transform.position = new Vector3(p.x, m_car.transform.position.y, p.z);
            }
            m_aim = Mathf.MoveTowards(m_aim, Out ? 1f : 0f, Time.deltaTime * 5f);
            Anim.SetLayerWeight(1, m_aim);
            // the pistol hand grips; the other rests in a relaxed curl
            CharacterKit.SetGrip(Anim, CharacterKit.Hand.Right, Out ? 1f : 0f);
            if (m_aim > 0.9f) HasAimed = true;
        }

        public void Shoot()
        {
            if (Out && Anim != null && !Incapacitated)
                Anim.SetTrigger(CharacterKit.ShootId);
        }

        void LateUpdate()
        {
            if (Out && Gun != null)
                CharacterKit.HoldGun(Gun, m_hand, m_forearm, transform, m_aim);
        }

        void OnDestroy()
        {
            // an officer standing in the street is not a child of the car, so goes with it explicitly
        }
    }
}
