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

        public static readonly int SpeedId = Animator.StringToHash("Speed");
        public static readonly int GroundedId = Animator.StringToHash("Grounded");
        public static readonly int SeatedId = Animator.StringToHash("Seated");
        public static readonly int DeadId = Animator.StringToHash("Dead");
        public static readonly int PunchId = Animator.StringToHash("Punch");
        public static readonly int ShootId = Animator.StringToHash("Shoot");
        public static readonly int HitId = Animator.StringToHash("Hit");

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
    /// A police officer: sits at the wheel of a police car, and when the car has pulled up beside a
    /// suspect on foot, gets out and aims at them. Purely visual; the arrest itself is decided by Wanted.
    /// </summary>
    public class Officer : MonoBehaviour
    {
        public Animator Anim { get; private set; }
        public bool Out { get; private set; }
        /// <summary>True at any time since spawning that the officer stood beside the car aiming.</summary>
        public bool HasAimed { get; private set; }
        public string Variant { get; private set; }

        Car m_car;
        Vector3 m_seatLocal;
        float m_aim;

        public static readonly Color Uniform = new Color(0.10f, 0.15f, 0.34f);

        public static Officer Create(Car car)
        {
            GameObject prefab = Resources.Load<GameObject>(CharacterKit.OfficerPath);
            if (prefab == null || car == null)
                return null;
            var holder = new GameObject("Officer");
            holder.transform.SetParent(car.transform, false);
            var recolour = new Dictionary<string, Color>
            {
                { "Swat", Uniform }, { "Swat_Black", new Color(0.04f, 0.04f, 0.05f) }, { "Visor", new Color(0.05f, 0.07f, 0.10f) },
            };
            Animator anim = CharacterKit.Spawn(prefab, holder.transform, "Officer", recolour);
            var officer = holder.AddComponent<Officer>();
            officer.Anim = anim;
            officer.Variant = "Officer";
            officer.m_car = car;
            officer.m_seatLocal = car.transform.InverseTransformPoint(car.SeatPosition);
            officer.Sit();
            return officer;
        }

        void Sit()
        {
            Out = false;
            transform.SetParent(m_car.transform, false);
            transform.localPosition = m_seatLocal;
            transform.localRotation = Quaternion.identity;
            if (Anim != null)
            {
                Anim.SetBool(CharacterKit.SeatedId, true);
                Anim.SetFloat(CharacterKit.SpeedId, 0f);
            }
        }

        /// <summary>Called every frame by the police car: suspect is who they are after (null when idle).</summary>
        public void Tick(Vector3? suspect, bool stopped)
        {
            if (m_car == null || Anim == null)
                return;
            if (m_car.Wrecked)
            {
                Anim.SetBool(CharacterKit.DeadId, true);
                return;
            }
            bool getOut = suspect.HasValue && stopped && Vector3.Distance(m_car.transform.position, suspect.Value) < 9f;
            if (getOut && !Out)
            {
                Out = true;
                transform.SetParent(null, true);
                transform.position = m_car.ExitPosition;
                Anim.SetBool(CharacterKit.SeatedId, false);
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
            if (m_aim > 0.9f) HasAimed = true;
        }

        public void Shoot()
        {
            if (Out && Anim != null)
                Anim.SetTrigger(CharacterKit.ShootId);
        }

        void OnDestroy()
        {
            // an officer standing in the street is not a child of the car, so goes with it explicitly
        }
    }
}
