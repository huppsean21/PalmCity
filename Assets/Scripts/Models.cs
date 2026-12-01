using System.Collections.Generic;
using UnityEngine;

namespace PalmCity
{
    /// <summary>Small toolkit for making smooth shapes in code.</summary>
    public class MeshBuilder
    {
        public readonly List<Vector3> v = new List<Vector3>();
        public readonly List<Vector3> n = new List<Vector3>();
        public readonly List<int> t = new List<int>();
        bool m_explicitNormals;

        /// <summary>Adds a triangle, flipping it if needed so it faces the given direction.</summary>
        void Tri(int a, int b, int c, Vector3 outward)
        {
            Vector3 face = Vector3.Cross(v[b] - v[a], v[c] - v[a]);
            if (Vector3.Dot(face, outward) >= 0f) { t.Add(a); t.Add(b); t.Add(c); }
            else { t.Add(a); t.Add(c); t.Add(b); }
        }

        /// <summary>
        /// A rounded shape made by stacking ellipses along the Y axis: bodies, limbs, heads.
        /// ys are heights; rx and rz are the half-width and half-depth at each height.
        /// </summary>
        public static Mesh Lathe(string name, float[] ys, float[] rx, float[] rz, int sides = 12, float zOffsetTop = 0f)
        {
            var m = new MeshBuilder();
            for (int i = 0; i < ys.Length; i++)
            {
                float lean = zOffsetTop * i / Mathf.Max(1, ys.Length - 1);
                for (int j = 0; j < sides; j++)
                {
                    float a = j / (float)sides * Mathf.PI * 2f;
                    m.v.Add(new Vector3(Mathf.Cos(a) * rx[i], ys[i], Mathf.Sin(a) * rz[i] + lean));
                }
            }

            for (int i = 0; i < ys.Length - 1; i++)
            {
                for (int j = 0; j < sides; j++)
                {
                    int a = i * sides + j, b = i * sides + (j + 1) % sides;
                    int c = a + sides, d = b + sides;
                    float ang = (j + 0.5f) / sides * Mathf.PI * 2f;
                    var outward = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                    m.Tri(a, c, b, outward);
                    m.Tri(b, c, d, outward);
                }
            }

            return m.ToMesh(name);
        }

        /// <summary>
        /// A side-view outline (z, y) stretched across a width: car bodies and cabins.
        /// Faces are flat, which gives crisp panel edges.
        /// </summary>
        public static Mesh Extrude(string name, Vector2[] outline, float halfWidth)
        {
            var m = new MeshBuilder { m_explicitNormals = true };

            Vector2 centre = Vector2.zero;
            foreach (Vector2 p in outline) centre += p;
            centre /= outline.Length;

            for (int k = 0; k < outline.Length; k++)
            {
                Vector2 p0 = outline[k], p1 = outline[(k + 1) % outline.Length];
                Vector2 edge = p1 - p0;
                var normal2 = new Vector2(-edge.y, edge.x).normalized;
                if (Vector2.Dot(normal2, (p0 + p1) * 0.5f - centre) < 0f)
                    normal2 = -normal2;
                var normal = new Vector3(0f, normal2.y, normal2.x);

                int a = m.Add(new Vector3(-halfWidth, p0.y, p0.x), normal);
                int b = m.Add(new Vector3(halfWidth, p0.y, p0.x), normal);
                int c = m.Add(new Vector3(halfWidth, p1.y, p1.x), normal);
                int d = m.Add(new Vector3(-halfWidth, p1.y, p1.x), normal);
                m.Tri(a, b, c, normal);
                m.Tri(a, c, d, normal);
            }

            // the two flat sides
            for (int side = -1; side <= 1; side += 2)
            {
                var normal = new Vector3(side, 0f, 0f);
                int mid = m.Add(new Vector3(side * halfWidth, centre.y, centre.x), normal);
                int first = m.v.Count;
                foreach (Vector2 p in outline)
                    m.Add(new Vector3(side * halfWidth, p.y, p.x), normal);
                for (int k = 0; k < outline.Length; k++)
                    m.Tri(mid, first + k, first + (k + 1) % outline.Length, normal);
            }

            return m.ToMesh(name);
        }

        int Add(Vector3 pos, Vector3 normal)
        {
            v.Add(pos);
            n.Add(normal);
            return v.Count - 1;
        }

        Mesh ToMesh(string name)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(v);
            mesh.SetTriangles(t, 0);
            if (m_explicitNormals)
                mesh.SetNormals(n);
            else
                mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        public static GameObject Part(string name, Transform parent, Mesh mesh, Material material, Vector3 localPos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            return go;
        }
    }

    /// <summary>
    /// The player's body: Quaternius's Ultimate Modular Men "Casual" character (CC0) on a Humanoid rig,
    /// animated by the shared Animator controller (idle, walk, run and sprint by speed, jump, driving,
    /// punch, aim and shoot). Clothes and hair can be recoloured, five haircuts and a beard switched on
    /// and off, and muscle and fat reshape the arms and belly.
    /// </summary>
    public class CharacterAnimator : MonoBehaviour
    {
        public static readonly string[] HairNames = { "Short", "Afro", "Mohawk", "Flat top", "Long", "Bald" };
        static readonly string[] HairParts = { "Hair", "HairAfro", "HairMohawk", "HairFlat", "HairLong" };

        /// <summary>The Animator that plays the body's clips.</summary>
        public Animator Anim { get; private set; }
        /// <summary>True when the body is the downloaded character model rather than nothing at all.</summary>
        public bool Modelled { get; private set; }
        public int HairStyle { get; private set; }
        public bool HasBeard { get; private set; }
        public int HairStylesAvailable { get; private set; }
        public float Muscle => m_muscle;
        public float Fat => m_fat;
        public float Seated => m_seat;
        /// <summary>How fast the body is being told it moves, in metres a second.</summary>
        public float Speed => m_speed;

        struct Slot { public Renderer renderer; public int index; public string key; }
        readonly List<Slot> m_slots = new List<Slot>();
        readonly Transform[] m_hair = new Transform[5];
        Transform m_beard;

        Transform m_upperL, m_upperR, m_lowerL, m_lowerR, m_handL, m_handR, m_spine, m_thighL, m_thighR, m_kneeL, m_kneeR;
        Transform m_gunMount;
        float m_phase, m_speed, m_seat, m_seatTarget, m_aim, m_aimTarget, m_lift, m_liftTarget, m_rep, m_muscle, m_fat, m_punchUntil;
        bool m_grounded = true;
        float m_airTime;
        float m_armScale = 1f, m_belly = 1f;

        // bone scaling for muscle and fat: each bone's own scale, kept in its own axes
        readonly Dictionary<Transform, Vector3> m_scale = new Dictionary<Transform, Vector3>();
        readonly Dictionary<Transform, int> m_lengthAxis = new Dictionary<Transform, int>();

        // material names in Player.fbx and the colour keys the shops use
        static readonly Dictionary<string, string> SlotKeys = new Dictionary<string, string>
        {
            { "Skin", "skin" }, { "Shirt", "shirt" }, { "Jeans", "jeans" }, { "Shoe", "shoe" }, { "Sole", "dark" }, { "Hair", "hair" },
            { "Eyebrows", "brows" }, { "Eye", "eye" },
        };

        /// <summary>Picks a haircut (an index into HairNames) and whether to wear a beard.</summary>
        public void SetHair(int style, bool beard)
        {
            HairStyle = Mathf.Clamp(style, 0, HairNames.Length - 1);
            HasBeard = beard;
            for (int i = 0; i < m_hair.Length; i++)
                if (m_hair[i] != null) m_hair[i].gameObject.SetActive(i == HairStyle);
            if (m_beard != null)
                m_beard.gameObject.SetActive(beard);
        }

        /// <summary>Recolours one kind of surface on the body: "hair", "shirt", "jeans", "shoe" or "skin".</summary>
        public void SetColor(string key, Color color)
        {
            Material mat = Prims.Mat(color);
            foreach (Slot slot in m_slots)
            {
                if (slot.key != key || slot.renderer == null)
                    continue;
                Material[] mats = slot.renderer.sharedMaterials;
                mats[slot.index] = mat;
                slot.renderer.sharedMaterials = mats;
            }
        }

        /// <summary>The colour currently worn on a surface, for tests.</summary>
        public Color ColorOf(string key)
        {
            foreach (Slot slot in m_slots)
            {
                if (slot.key == key && slot.renderer != null)
                    return slot.renderer.sharedMaterials[slot.index].color;
            }
            return Color.clear;
        }

        /// <summary>How wide the upper arms and the belly currently are, for tests.</summary>
        public float ArmWidth => m_armScale;
        public float BellyDepth => m_belly;

        /// <summary>Where a gun is held: a point in the right hand whose -Y runs along the barrel.</summary>
        public Transform RightHand => m_gunMount;
        /// <summary>The right hand bone itself (the gun mount hangs under it).</summary>
        public Transform HandBone => m_handR;

        // foot sliding: while walking, the feet are sampled every frame; a foot counts as planted while it is
        // within 4 cm of its lowest point in the window, and then it should not travel along the ground
        struct FootSample { public Vector3 left, right, body; public Quaternion facing; public float dt; }
        readonly List<FootSample> m_feet = new List<FootSample>();
        /// <summary>Starts a new foot-slide measurement.</summary>
        public void ResetFootSlide() { m_feet.Clear(); }

        /// <summary>
        /// Since ResetFootSlide: how fast the planted foot slides forward or back along the ground, over the
        /// body's speed (for tests). Near 0 when the steps match the ground speed, near 1 when the feet skate
        /// with the body. -1 if there was nothing to measure.
        /// </summary>
        public float FootSlide => MeasureFeet(out _);
        /// <summary>The same measurement in words, with the sideways drift (for test details).</summary>
        public string FootSlideDetail { get { MeasureFeet(out string d); return d; } }

        float MeasureFeet(out string detail)
        {
            detail = "nothing measured";
            if (m_feet.Count < 10) return -1f;
            float lowL = float.MaxValue, lowR = float.MaxValue;
            foreach (FootSample f in m_feet) { lowL = Mathf.Min(lowL, f.left.y - f.body.y); lowR = Mathf.Min(lowR, f.right.y - f.body.y); }
            Vector3 foot = Vector3.zero, body = Vector3.zero;
            float planted = 0f, total = 0f;
            for (int i = 1; i < m_feet.Count; i++)
            {
                FootSample p = m_feet[i - 1], n = m_feet[i];
                Quaternion toLocal = Quaternion.Inverse(n.facing);
                Vector3 b = toLocal * (n.body - p.body);
                total += n.dt;
                if (n.left.y - n.body.y < lowL + 0.04f && p.left.y - p.body.y < lowL + 0.04f) { foot += toLocal * (n.left - p.left); body += b; planted += n.dt; }
                if (n.right.y - n.body.y < lowR + 0.04f && p.right.y - p.body.y < lowR + 0.04f) { foot += toLocal * (n.right - p.right); body += b; planted += n.dt; }
            }
            if (planted < 0.02f || body.z < 0.05f) return -1f;
            Vector3 fv = foot / planted, bv = body / planted;
            detail = $"planted foot forward={fv.z:F2} sideways={fv.x:F2} m/s, body={bv.z:F2} m/s, planted {planted / Mathf.Max(total, 1e-4f) * 100f:F0}%, animSpeed={(Anim != null ? Anim.speed : 0f):F2}";
            return Mathf.Abs(fv.z) / bv.z;
        }

        void TrackFeet()
        {
            Transform fl = Anim.GetBoneTransform(HumanBodyBones.LeftFoot), fr = Anim.GetBoneTransform(HumanBodyBones.RightFoot);
            if (fl == null || fr == null) return;
            if (m_grounded && m_seatTarget < 0.5f && m_speed > 0.5f && m_feet.Count < 600)
                m_feet.Add(new FootSample { left = fl.position, right = fr.position, body = transform.position, facing = transform.rotation, dt = Time.deltaTime });
        }

        /// <summary>0 = standing, 1 = sitting in a car seat.</summary>
        public void SetSeated(float amount) { m_seatTarget = Mathf.Clamp01(amount); }
        /// <summary>1 = arms raised to aim a gun.</summary>
        public void SetAim(float amount) { m_aimTarget = Mathf.Clamp01(amount); }
        /// <summary>Holding a barbell: amount 0..1 raises the arms, rep 0..1 curls them.</summary>
        public void SetLift(float amount, float rep) { m_liftTarget = Mathf.Clamp01(amount); m_rep = Mathf.Clamp01(rep); }
        /// <summary>Throws a punch.</summary>
        public void PlayPunch()
        {
            m_punchUntil = Time.time + 0.45f;
            if (Anim != null) Anim.SetTrigger(CharacterKit.PunchId);
        }
        /// <summary>Recoil from firing a gun.</summary>
        public void PlayShoot()
        {
            if (Anim != null) Anim.SetTrigger(CharacterKit.ShootId);
        }

        /// <summary>Tells the body how the player is moving this frame.</summary>
        public void SetMotion(float horizontalSpeed, bool grounded)
        {
            m_speed = horizontalSpeed;
            m_grounded = grounded;
        }

        /// <summary>How far through a stride the legs are, for tests.</summary>
        public float Phase => m_phase;
        /// <summary>The angle between the thighs: wide mid-stride, small standing still.</summary>
        public float LegSwing => m_thighL != null && m_kneeL != null && m_thighR != null && m_kneeR != null
            ? Vector3.Angle(m_kneeL.position - m_thighL.position, m_kneeR.position - m_thighR.position) : 0f;

        /// <summary>True when the head is drawn where the head bone is (for tests: catches a culled or missing head).</summary>
        public bool HeadVisible
        {
            get
            {
                if (Anim == null || !Anim.isHuman) return false;
                Transform bone = Anim.GetBoneTransform(HumanBodyBones.Head);
                Transform mesh = Deep(Anim.transform, "Player_Head");
                Renderer r = mesh != null ? mesh.GetComponent<Renderer>() : null;
                return bone != null && r != null && r.enabled && r.gameObject.activeInHierarchy && r.bounds.Contains(bone.position + bone.up * 0.08f);
            }
        }

        /// <summary>How far, in degrees, the head leans away from the body's up (for tests: a bad avatar once bent it 90 back).</summary>
        public float HeadTilt
        {
            get
            {
                if (Anim == null || !Anim.isHuman) return 180f;
                Transform neck = Anim.GetBoneTransform(HumanBodyBones.Neck), head = Anim.GetBoneTransform(HumanBodyBones.Head);
                Transform mesh = Deep(Anim.transform, "Player_Head");
                Renderer r = mesh != null ? mesh.GetComponent<Renderer>() : null;
                if (neck == null || head == null || r == null) return 180f;
                // the drawn head should sit straight above the neck, whatever the bones say
                return Vector3.Angle(r.bounds.center - neck.position, transform.up);
            }
        }

        /// <summary>The clip with the most weight on the legs right now (for tests): Idle, Walk, Run, Sprint...</summary>
        public string MainClip
        {
            get
            {
                if (Anim == null || !Anim.isActiveAndEnabled) return "";
                var infos = Anim.GetCurrentAnimatorClipInfo(0);
                string best = ""; float weight = -1f;
                foreach (var info in infos)
                    if (info.weight > weight && info.clip != null) { weight = info.weight; best = info.clip.name; }
                return best;
            }
        }

        public static CharacterAnimator Build(Transform parent)
        {
            var root = new GameObject("Body");
            root.transform.SetParent(parent, false);
            var body = root.AddComponent<CharacterAnimator>();

            GameObject prefab = Resources.Load<GameObject>(CharacterKit.PlayerPath);
            if (prefab == null || CharacterKit.Controller == null)
            {
                Debug.LogError("CHARACTER player model or animator controller missing from Resources/Characters");
                return body;
            }

            var colours = new Dictionary<string, Color>
            {
                { "Skin", new Color(0.50f, 0.36f, 0.27f) }, { "Shirt", new Color(0.93f, 0.93f, 0.91f) }, { "Jeans", new Color(0.19f, 0.27f, 0.45f) },
                { "Shoe", new Color(0.92f, 0.92f, 0.90f) }, { "Sole", new Color(0.07f, 0.06f, 0.05f) }, { "Hair", new Color(0.07f, 0.06f, 0.05f) },
                { "Eyebrows", new Color(0.07f, 0.06f, 0.05f) }, { "Eye", new Color(0.05f, 0.04f, 0.04f) },
            };
            Animator anim = CharacterKit.Spawn(prefab, root.transform, "Player", colours);
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            // the camera is always on the player: keep the skinned bounds exact so no part is culled by mistake
            foreach (SkinnedMeshRenderer smr in anim.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                smr.updateWhenOffscreen = true;
            body.Anim = anim;
            body.Modelled = anim.avatar != null && anim.avatar.isValid && anim.isHuman;

            // remember which material slot is which, so the shops can recolour them
            var originals = new Dictionary<string, Material[]>();
            foreach (Renderer r in prefab.GetComponentsInChildren<Renderer>(true))
                originals[r.name] = r.sharedMaterials;
            foreach (Renderer r in anim.GetComponentsInChildren<Renderer>(true))
            {
                Material[] mats = r.sharedMaterials;
                originals.TryGetValue(r.name, out Material[] original);
                for (int i = 0; i < mats.Length; i++)
                {
                    string name = original != null && i < original.Length ? CharacterKit.BaseName(original[i]) : "";
                    if (SlotKeys.TryGetValue(name, out string key))
                        body.m_slots.Add(new Slot { renderer = r, index = i, key = key });
                }
            }

            for (int i = 0; i < HairParts.Length; i++)
            {
                body.m_hair[i] = Deep(anim.transform, HairParts[i]);
                if (body.m_hair[i] != null) body.HairStylesAvailable++;
            }
            body.m_beard = Deep(anim.transform, "Beard");

            if (body.Modelled)
            {
                body.m_upperL = anim.GetBoneTransform(HumanBodyBones.LeftUpperArm);
                body.m_upperR = anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
                body.m_lowerL = anim.GetBoneTransform(HumanBodyBones.LeftLowerArm);
                body.m_lowerR = anim.GetBoneTransform(HumanBodyBones.RightLowerArm);
                body.m_handL = anim.GetBoneTransform(HumanBodyBones.LeftHand);
                body.m_handR = anim.GetBoneTransform(HumanBodyBones.RightHand);
                body.m_spine = anim.GetBoneTransform(HumanBodyBones.Spine);
                body.m_thighL = anim.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
                body.m_thighR = anim.GetBoneTransform(HumanBodyBones.RightUpperLeg);
                body.m_kneeL = anim.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
                body.m_kneeR = anim.GetBoneTransform(HumanBodyBones.RightLowerLeg);
                foreach (Transform b in new[] { body.m_upperL, body.m_upperR, body.m_lowerL, body.m_lowerR, body.m_spine })
                    body.Prepare(b);

                anim.gameObject.AddComponent<AimIK>().Body = body.transform;
                body.m_gunMount = new GameObject("Gun Mount").transform;
                body.m_gunMount.SetParent(body.m_handR != null ? body.m_handR : root.transform, false);
            }

            body.SetBuild(0f, 0f);
            body.SetHair(0, false);
            return body;
        }

        static Transform Deep(Transform root, string name)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            return null;
        }

        /// <summary>Works out which local axis runs along a bone (towards its first child).</summary>
        void Prepare(Transform bone)
        {
            if (bone == null || m_lengthAxis.ContainsKey(bone))
                return;
            Vector3 d = bone.childCount > 0 ? bone.InverseTransformPoint(bone.GetChild(0).position) : Vector3.up;
            Vector3 a = new Vector3(Mathf.Abs(d.x), Mathf.Abs(d.y), Mathf.Abs(d.z));
            m_lengthAxis[bone] = a.x >= a.y && a.x >= a.z ? 0 : a.y >= a.z ? 1 : 2;
            m_scale[bone] = Vector3.one;
        }

        static Vector3 Thick(int lengthAxis, float s)
        {
            Vector3 v = new Vector3(s, s, s);
            v[lengthAxis] = 1f;
            return v;
        }

        /// <summary>Reshapes the body: muscle and fat both run from 0 to 1.</summary>
        public void SetBuild(float muscle, float fat)
        {
            m_muscle = Mathf.Clamp01(muscle);
            m_fat = Mathf.Clamp01(fat);
            float m = m_muscle, f = m_fat;
            m_armScale = 1f + 0.38f * m + 0.18f * f;
            float fore = 1f + 0.24f * m + 0.12f * f;
            m_belly = 1f + 0.05f * m + 0.34f * f;
            foreach (Transform b in new[] { m_upperL, m_upperR })
                if (b != null) m_scale[b] = Thick(m_lengthAxis[b], m_armScale);
            foreach (Transform b in new[] { m_lowerL, m_lowerR })
                if (b != null) m_scale[b] = Thick(m_lengthAxis[b], fore);
            if (m_spine != null) m_scale[m_spine] = Thick(m_lengthAxis[m_spine], m_belly);
            ApplyScales();
        }

        /// <summary>
        /// Sets each scaled bone, and undoes its parent's scale on the bones below it, so a thick upper
        /// arm does not also make the hand or the head bigger.
        /// </summary>
        void ApplyScales()
        {
            foreach (var pair in m_scale)
            {
                Transform bone = pair.Key;
                if (bone == null) continue;
                Vector3 own = pair.Value;
                Transform parent = bone.parent;
                Vector3 inherited = parent != null && m_scale.TryGetValue(parent, out Vector3 ps) ? Undo(parent, bone, ps) : Vector3.one;
                bone.localScale = Vector3.Scale(own, inherited);
                for (int i = 0; i < bone.childCount; i++)
                {
                    Transform child = bone.GetChild(i);
                    if (!m_scale.ContainsKey(child) && child != m_gunMount)
                        child.localScale = Undo(bone, child, own);
                }
            }
        }

        /// <summary>The scale on child that cancels parentScale (given in the parent's axes).</summary>
        static Vector3 Undo(Transform parent, Transform child, Vector3 parentScale)
        {
            Vector3 r = Vector3.one;
            Quaternion rel = child.localRotation;
            for (int k = 0; k < 3; k++)
            {
                Vector3 axis = Vector3.zero; axis[k] = 1f;
                Vector3 inParent = rel * axis;
                int j = Mathf.Abs(inParent.x) >= Mathf.Abs(inParent.y) && Mathf.Abs(inParent.x) >= Mathf.Abs(inParent.z) ? 0
                    : Mathf.Abs(inParent.y) >= Mathf.Abs(inParent.z) ? 1 : 2;
                r[k] = 1f / Mathf.Max(0.01f, parentScale[j]);
            }
            return r;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            float moving = Mathf.Clamp01(m_speed / 1.2f);
            m_seat = Mathf.MoveTowards(m_seat, m_seatTarget, dt * 3.5f);
            m_aim = Mathf.MoveTowards(m_aim, Time.time < m_punchUntil ? 0f : m_aimTarget, dt * 9f);
            m_lift = Mathf.MoveTowards(m_lift, m_liftTarget, dt * 3f);

            // stride rate follows ground speed, so feet don't skate
            float stridesPerSecond = Mathf.Lerp(1.5f, 2.9f, Mathf.InverseLerp(1f, 9.5f, m_speed));
            m_phase += dt * stridesPerSecond * Mathf.PI * 2f * moving;

            if (Anim == null)
                return;
            Anim.SetFloat(CharacterKit.SpeedId, m_speed, 0.08f, dt);
            // a character controller can lose touch with the ground for a frame or two: only a real fall counts
            m_airTime = m_grounded ? 0f : m_airTime + dt;
            bool airborne = m_airTime > 0.2f && m_seatTarget < 0.5f;
            Anim.SetBool(CharacterKit.GroundedId, !airborne);
            Anim.SetBool(CharacterKit.SeatedId, m_seatTarget > 0.5f);
            Anim.SetLayerWeight(1, m_aim * (1f - m_lift));
            // the blend tree thresholds are the clips' own ground speeds, so between walk and sprint the blend
            // already matches; only past a full sprint does the clip need to play faster
            float clipSpeed = m_speed > CharacterKit.SprintClipSpeed ? m_speed / CharacterKit.SprintClipSpeed : 1f;
            Anim.speed = m_seatTarget > 0.5f || airborne ? 1f : Mathf.Clamp(clipSpeed, 0.6f, 1.6f);
        }

        void LateUpdate()
        {
            if (Anim == null || !Modelled)
                return;
            ApplyScales();
            // lifting a barbell: upper arms a little forward, forearms curl up with each rep
            if (m_lift > 0.001f)
            {
                Vector3 fwd = transform.forward, down = -transform.up;
                Vector3 upperDir = Vector3.Slerp(down, fwd, 0.25f + 0.1f * m_rep);
                Vector3 foreDir = Vector3.Slerp(Vector3.Slerp(down, fwd, 0.6f), transform.up, m_rep * 0.85f);
                Point(m_upperL, m_lowerL, upperDir, m_lift);
                Point(m_upperR, m_lowerR, upperDir, m_lift);
                Point(m_lowerL, m_handL, foreDir, m_lift);
                Point(m_lowerR, m_handR, foreDir, m_lift);
            }

            // the gun stays in the palm; its barrel points along the forearm, or straight ahead when aiming
            CharacterKit.HoldGun(m_gunMount, m_handR, m_lowerR, transform, m_aim);
            TrackFeet();
        }

        /// <summary>Turns a bone so the line to its child points along dir, blended by weight.</summary>
        static void Point(Transform bone, Transform child, Vector3 dir, float weight)
        {
            if (bone == null || child == null)
                return;
            Vector3 now = child.position - bone.position;
            if (now.sqrMagnitude < 1e-6f)
                return;
            Quaternion turn = Quaternion.FromToRotation(now.normalized, dir.normalized);
            bone.rotation = Quaternion.Slerp(Quaternion.identity, turn, weight) * bone.rotation;
        }
    }

    /// <summary>
    /// Builds car bodies from side-view outlines: a painted body, a glass cabin with roof and
    /// pillars, hinged doors, bumpers, lights, trim, and shaped wheels that spin and steer.
    /// </summary>
    public static class CarModel
    {
        static readonly Dictionary<CarType, Mesh[]> s_meshes = new Dictionary<CarType, Mesh[]>();
        static readonly Dictionary<int, Mesh[]> s_wheelMeshes = new Dictionary<int, Mesh[]>();

        static readonly Color Dark = new Color(0.07f, 0.07f, 0.08f);
        static readonly Color Chrome = new Color(0.78f, 0.79f, 0.80f);
        public static readonly Color GlassColor = new Color(0.17f, 0.21f, 0.25f);
        /// <summary>When set, the next car built wears this downloaded model (police cars).</summary>
        public static string ForceModel;

        static Vector2 P(float z, float y) => new Vector2(z, y);

        static void Outlines(CarType type, out Vector2[] body, out Vector2[] cabin)
        {
            switch (type)
            {
                case CarType.Sports:
                    body = new[] { P(2.06f, 0.18f), P(2.15f, 0.36f), P(2.10f, 0.50f), P(1.85f, 0.60f), P(0.70f, 0.72f), P(-1.40f, 0.80f), P(-2.00f, 0.80f), P(-2.14f, 0.66f), P(-2.15f, 0.40f), P(-2.06f, 0.18f) };
                    cabin = new[] { P(0.66f, 0.70f), P(0.08f, 1.07f), P(-0.30f, 1.12f), P(-0.80f, 1.10f), P(-1.50f, 0.80f) };
                    break;
                case CarType.Truck:
                    body = new[] { P(2.60f, 0.36f), P(2.70f, 0.60f), P(2.68f, 0.96f), P(2.50f, 1.12f), P(1.25f, 1.20f), P(-0.45f, 1.20f), P(-0.50f, 1.02f), P(-2.66f, 1.02f), P(-2.70f, 0.70f), P(-2.60f, 0.36f) };
                    cabin = new[] { P(1.22f, 1.16f), P(0.88f, 1.74f), P(0.30f, 1.80f), P(-0.30f, 1.78f), P(-0.42f, 1.16f) };
                    break;
                default: // sedan
                    body = new[] { P(2.10f, 0.22f), P(2.20f, 0.42f), P(2.17f, 0.62f), P(2.00f, 0.76f), P(0.92f, 0.88f), P(-1.30f, 0.92f), P(-2.02f, 0.88f), P(-2.18f, 0.74f), P(-2.20f, 0.46f), P(-2.10f, 0.22f) };
                    cabin = new[] { P(0.96f, 0.86f), P(0.40f, 1.32f), P(-0.10f, 1.38f), P(-0.74f, 1.36f), P(-1.38f, 0.90f) };
                    break;
            }
        }

        /// <summary>A tyre with rounded shoulders, a dished rim, spokes and a brake disc.</summary>
        static void Wheel(Transform parent, float radius, float side)
        {
            int key = Mathf.RoundToInt(radius * 1000f);
            if (!s_wheelMeshes.TryGetValue(key, out Mesh[] m) || m[0] == null)
            {
                float R = radius;
                m = new[]
                {
                    MeshBuilder.Lathe("Tyre",
                        new[] { -0.105f, -0.120f, -0.112f, -0.080f, -0.030f, 0.030f, 0.080f, 0.112f, 0.120f, 0.105f },
                        new[] { 0.62f * R, 0.78f * R, 0.93f * R, 0.99f * R, R, R, 0.99f * R, 0.93f * R, 0.78f * R, 0.62f * R },
                        new[] { 0.62f * R, 0.78f * R, 0.93f * R, 0.99f * R, R, R, 0.99f * R, 0.93f * R, 0.78f * R, 0.62f * R }, 20),
                };
                s_wheelMeshes[key] = m;
            }

            // lathe shapes stand along Y, so they are laid over to face outward along the axle
            Quaternion lay = Quaternion.Euler(0f, 0f, side > 0f ? -90f : 90f);

            MeshBuilder.Part("Tyre", parent, m[0], Prims.Mat(new Color(0.045f, 0.045f, 0.05f), Surface.Rubber), Vector3.zero).transform.localRotation = lay;
            // a five-spoke alloy: dark well, bright spokes and hub cap
            GameObject well = Prims.Make(PrimitiveType.Cylinder, "Wheel Well", parent, new Vector3(side * 0.085f, 0f, 0f),
                new Vector3(radius * 1.26f, 0.006f, radius * 1.26f), new Color(0.10f, 0.10f, 0.11f), false);
            well.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);

            GameObject cap = Prims.Make(PrimitiveType.Cylinder, "Hub Cap", parent, new Vector3(side * 0.10f, 0f, 0f),
                new Vector3(radius * 0.42f, 0.012f, radius * 0.42f), Chrome, false, Surface.Paint);
            cap.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);

            for (int i = 0; i < 5; i++)
            {
                GameObject spoke = Prims.Box("Spoke", parent, Vector3.zero, new Vector3(0.024f, radius * 0.50f, radius * 0.24f), Chrome, false, Surface.Paint);
                Quaternion turn = Quaternion.Euler(i * 72f, 0f, 0f);
                spoke.transform.localRotation = turn;
                spoke.transform.localPosition = new Vector3(side * 0.098f, 0f, 0f) + turn * new Vector3(0f, radius * 0.36f, 0f);
            }
        }

        /// <summary>A door hanging from a hinge at its front edge: painted panel, window, handle.</summary>
        static Transform Door(Transform t, float side, float hw, float zFront, float length, float sill, float belt, float roofY, Color paint, bool withWindow)
        {
            // what you see through an open door
            Prims.Box("Door Opening", t, new Vector3(side * (hw + 0.003f), (sill + belt) * 0.5f, zFront - length * 0.5f),
                new Vector3(0.006f, belt - sill - 0.04f, length - 0.06f), new Color(0.05f, 0.05f, 0.055f), false);

            Transform hinge = new GameObject(side < 0f ? "Door Left" : "Door Right").transform;
            hinge.SetParent(t, false);
            hinge.localPosition = new Vector3(side * (hw + 0.016f), 0f, zFront);

            Prims.Box("Panel", hinge, new Vector3(0f, (sill + belt) * 0.5f, -length * 0.5f), new Vector3(0.03f, belt - sill, length), paint, false, Surface.Paint);
            Prims.Box("Handle", hinge, new Vector3(side * 0.02f, belt - 0.12f, -length + 0.16f), new Vector3(0.025f, 0.03f, 0.13f), Chrome, false, Surface.Paint);
            Prims.Box("Trim", hinge, new Vector3(side * 0.005f, belt + 0.012f, -length * 0.5f), new Vector3(0.035f, 0.025f, length), Chrome, false, Surface.Paint);

            if (withWindow)
            {
                // the window stands in line with the cabin glass, a little inboard of the door skin
                float inset = -side * (hw * 0.12f + 0.012f);
                float top = roofY - 0.05f;
                Prims.Box("Window", hinge, new Vector3(inset, (belt + top) * 0.5f, -length * 0.5f), new Vector3(0.02f, top - belt, length * 0.9f), GlassColor, false, Surface.Glass);
                Prims.Box("Frame", hinge, new Vector3(inset, top + 0.012f, -length * 0.5f), new Vector3(0.03f, 0.03f, length * 0.94f), paint, false, Surface.Paint);
            }

            return hinge;
        }

        /// <summary>Name of the downloaded model used for the last car built, or null if it was built from code.</summary>
        public static string LastModelName { get; private set; }

        /// <summary>
        /// Dresses the car in a downloaded model (CC0 pack by rgsdev, in Resources/Vehicles),
        /// if one is available. Its wheels are separate parts, so they are hung on pivots that
        /// spin and steer; its main body colour is swapped for this car's paint.
        /// </summary>
        static bool BuildFromModel(Transform t, CarType type, Color paint, Vector3 size, int variant, out Transform[] spin, out Transform[] steer,
            out float wheelRadius, out Vector3 seat, out Vector3 stand)
        {
            spin = new Transform[0];
            steer = new Transform[0];
            wheelRadius = 0.35f;
            seat = new Vector3(-0.38f, 0f, 0.10f);
            stand = new Vector3(-(size.x * 0.5f + 0.85f), 0.3f, -0.30f);
            LastModelName = null;

            string[] names = type == CarType.Sports ? new[] { "Sports", "Roadster", "Muscle" }
                : type == CarType.Truck ? new[] { "Pickup", "Van" }
                : new[] { "Sedan", "Hatchback", "SUV", "Taxi", "Muscle2" };
            string name = ForceModel ?? names[Mathf.Abs(variant) % names.Length];

            GameObject prefab = Resources.Load<GameObject>("Vehicles/" + name);
            if (prefab == null)
                return false;

            // the pack's cars are a little oversized; this brings a sedan to about 4.3 m long
            const float scale = 0.87f;
            GameObject model = Object.Instantiate(prefab, t);
            model.name = "Model " + name;
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = Vector3.one * scale;

            var wheels = new List<Transform>();
            foreach (Transform child in model.transform)
                if (child.name.ToLowerInvariant().Contains("wheel"))
                    wheels.Add(child);
            if (wheels.Count == 0)
            {
                Object.Destroy(model);
                return false;
            }

            var spinList = new List<Transform>();
            var steerList = new List<Transform>();
            foreach (Transform wheel in wheels)
            {
                Vector3 local = t.InverseTransformPoint(wheel.position);

                Transform steerPivot = new GameObject("Wheel").transform;
                steerPivot.SetParent(t, false);
                steerPivot.localPosition = local;
                Transform spinPivot = new GameObject("Spin").transform;
                spinPivot.SetParent(steerPivot, false);
                wheel.SetParent(spinPivot, true);

                spinList.Add(spinPivot);
                if (wheel.name.ToLowerInvariant().Contains("front"))
                    steerList.Add(steerPivot);
                wheelRadius = Mathf.Max(0.2f, local.y);
            }

            // our own glass, rubber and paint, so the car matches the rest of the game and can be resprayed
            bool repaint = name != "Taxi";
            foreach (MeshRenderer r in t.GetComponentsInChildren<MeshRenderer>())
            {
                Material[] mats = r.sharedMaterials;
                bool painted = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    string n = mats[i] != null ? mats[i].name.ToLowerInvariant() : "";
                    if (n.StartsWith("windows")) mats[i] = Prims.Mat(GlassColor, Surface.Glass);
                    else if (n.StartsWith("tires")) mats[i] = Prims.Mat(new Color(0.045f, 0.045f, 0.05f), Surface.Rubber);
                    else if (repaint && !painted && n.StartsWith("body ") && n != "body black" && n != "body white")
                    {
                        mats[i] = Prims.Mat(paint, Surface.Paint);
                        painted = true;
                    }
                    else if (mats[i] != null && mats[i].HasProperty("_Color"))
                    {
                        // one shared material per colour across every car, which the graphics card can draw together
                        mats[i] = Prims.Mat(mats[i].color, n.EndsWith("lights") ? Surface.Glass : Surface.Paint);
                    }
                }
                r.sharedMaterials = mats;
            }

            spin = spinList.ToArray();
            steer = steerList.ToArray();
            LastModelName = name;
            return true;
        }

        /// <summary>
        /// Adds the visible parts of a car under <paramref name="t"/>. Returns the four wheel
        /// pivots to spin, the two front pivots to steer, and the driver's door hinge.
        /// A tank has none of these.
        /// </summary>
        public static void Build(Transform t, CarType type, Color paint, Vector3 size, out Transform[] spin, out Transform[] steer,
            out float wheelRadius, out Transform driverDoor, out Vector3 seat, out Vector3 stand, int variant = 0)
        {
            if (type != CarType.Tank && BuildFromModel(t, type, paint, size, variant, out spin, out steer, out wheelRadius, out seat, out stand))
            {
                driverDoor = null;   // downloaded models have no separate door parts yet
                return;
            }

            float hw = size.x * 0.5f;
            driverDoor = null;
            seat = new Vector3(0f, 1.35f, -0.5f);            // tank: in through the hatch
            stand = new Vector3(-(hw + 0.9f), 0.3f, 0f);

            if (type == CarType.Tank)
            {
                wheelRadius = 0.45f;
                spin = new Transform[0];
                steer = new Transform[0];

                Prims.Box("Hull", t, new Vector3(0f, 0.95f, 0f), new Vector3(size.x - 0.9f, 0.9f, size.z), paint, false, Surface.Paint);
                Prims.Box("Deck", t, new Vector3(0f, 1.42f, -0.2f), new Vector3(size.x - 0.5f, 0.12f, size.z - 0.8f), paint, false, Surface.Paint);
                for (int side = -1; side <= 1; side += 2)
                {
                    Prims.Box("Track", t, new Vector3(side * (hw - 0.3f), 0.45f, 0f), new Vector3(0.6f, 0.9f, size.z + 0.1f), Dark, false, Surface.Rubber);
                    Prims.Box("Guard", t, new Vector3(side * (hw - 0.3f), 0.95f, 0f), new Vector3(0.66f, 0.1f, size.z + 0.15f), paint, false, Surface.Paint);
                    for (int w = 0; w < 6; w++)
                    {
                        Prims.Make(PrimitiveType.Cylinder, "Road Wheel", t, new Vector3(side * (hw + 0.005f), 0.42f, -2.4f + w * 0.96f),
                            new Vector3(0.72f, 0.02f, 0.72f), new Color(0.2f, 0.24f, 0.16f), false).transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                    }
                }
                Prims.Box("Turret", t, new Vector3(0f, 1.85f, -0.3f), new Vector3(2.1f, 0.75f, 2.7f), paint, false, Surface.Paint);
                Prims.Make(PrimitiveType.Cylinder, "Hatch", t, new Vector3(0.4f, 2.25f, -0.6f), new Vector3(0.7f, 0.05f, 0.7f), Dark, false);
                Prims.Make(PrimitiveType.Cylinder, "Barrel", t, new Vector3(0f, 1.9f, 2.7f), new Vector3(0.26f, 1.9f, 0.26f), paint, false, Surface.Paint)
                    .transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                Prims.Make(PrimitiveType.Cylinder, "Muzzle", t, new Vector3(0f, 1.9f, 4.5f), new Vector3(0.34f, 0.2f, 0.34f), Dark, false)
                    .transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                return;
            }

            Outlines(type, out Vector2[] body, out Vector2[] cabin);

            if (!s_meshes.TryGetValue(type, out Mesh[] meshes) || meshes[0] == null)
            {
                meshes = new[] { MeshBuilder.Extrude(type + " Body", body, hw), MeshBuilder.Extrude(type + " Cabin", cabin, hw * 0.88f) };
                s_meshes[type] = meshes;
            }

            MeshBuilder.Part("Body", t, meshes[0], Prims.Mat(paint, Surface.Paint), Vector3.zero);
            MeshBuilder.Part("Cabin", t, meshes[1], Prims.Mat(GlassColor, Surface.Glass), Vector3.zero);

            // measurements taken from the outlines
            float front = 0f, rear = 0f, bottom = 99f;
            foreach (Vector2 p in body)
            {
                front = Mathf.Max(front, p.x); rear = Mathf.Min(rear, p.x); bottom = Mathf.Min(bottom, p.y);
            }
            float belt = cabin[0].y;
            float roofY = 0f, roofFront = 0f, roofRear = 0f;
            foreach (Vector2 p in cabin) roofY = Mathf.Max(roofY, p.y);
            roofFront = cabin[1].x; roofRear = cabin[cabin.Length - 2].x;
            float sill = bottom + 0.16f;

            // roof panel, pillars and mirrors in body colour
            Prims.Box("Roof", t, new Vector3(0f, roofY - 0.005f, (roofFront + roofRear) * 0.5f),
                new Vector3(hw * 1.80f, 0.06f, roofFront - roofRear + 0.14f), paint, false, Surface.Paint);
            for (int side = -1; side <= 1; side += 2)
            {
                Prims.Box("Mirror", t, new Vector3(side * (hw + 0.09f), belt + 0.10f, cabin[0].x - 0.14f), new Vector3(0.16f, 0.10f, 0.07f), paint, false, Surface.Paint);
                Prims.Box("Sill", t, new Vector3(side * (hw + 0.004f), bottom + 0.07f, 0f), new Vector3(0.02f, 0.14f, size.z * 0.60f), Dark, false);
            }

            float bumperY = bottom + 0.20f;
            float lightY = belt - 0.24f;
            Prims.Box("Front Bumper", t, new Vector3(0f, bumperY, front - 0.03f), new Vector3(size.x + 0.05f, 0.18f, 0.18f), Dark, false);
            Prims.Box("Rear Bumper", t, new Vector3(0f, bumperY, rear + 0.03f), new Vector3(size.x + 0.05f, 0.18f, 0.18f), Dark, false);
            Prims.Box("Grille", t, new Vector3(0f, lightY, front - 0.07f), new Vector3(hw * 0.86f, 0.14f, 0.06f), Dark, false);
            Prims.Box("Badge", t, new Vector3(0f, lightY, front - 0.035f), new Vector3(0.12f, 0.05f, 0.02f), Chrome, false, Surface.Paint);
            Prims.Box("Plate", t, new Vector3(0f, bumperY + 0.17f, rear + 0.005f), new Vector3(0.42f, 0.13f, 0.03f), new Color(0.92f, 0.92f, 0.88f), false);
            Prims.Make(PrimitiveType.Cylinder, "Exhaust", t, new Vector3(-hw * 0.55f, bottom + 0.06f, rear + 0.05f), new Vector3(0.07f, 0.09f, 0.07f), Chrome, false, Surface.Paint)
                .transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            for (int side = -1; side <= 1; side += 2)
            {
                Prims.Box("Headlight", t, new Vector3(side * hw * 0.68f, lightY, front - 0.065f), new Vector3(hw * 0.44f, 0.13f, 0.06f),
                    new Color(0.96f, 0.96f, 0.90f), false, Surface.Glass);
                Prims.Box("Indicator", t, new Vector3(side * hw * 0.94f, lightY - 0.01f, front - 0.09f), new Vector3(0.08f, 0.10f, 0.08f),
                    new Color(0.95f, 0.55f, 0.08f), false, Surface.Paint);
                Prims.Box("Tail Light", t, new Vector3(side * hw * 0.70f, belt - 0.20f, rear + 0.06f), new Vector3(hw * 0.42f, 0.12f, 0.06f),
                    new Color(0.78f, 0.04f, 0.04f), false, Surface.Paint);
            }

            if (type == CarType.Sports)
            {
                Prims.Box("Spoiler", t, new Vector3(0f, belt + 0.26f, rear + 0.22f), new Vector3(size.x * 0.92f, 0.04f, 0.34f), paint, false, Surface.Paint);
                for (int side = -1; side <= 1; side += 2)
                    Prims.Box("Spoiler Post", t, new Vector3(side * hw * 0.6f, belt + 0.14f, rear + 0.24f), new Vector3(0.05f, 0.22f, 0.12f), Dark, false);
            }

            if (type == CarType.Truck)
            {
                // open load bed behind the cab
                Prims.Box("Bed Liner", t, new Vector3(0f, 1.03f, -1.58f), new Vector3(size.x - 0.24f, 0.02f, 2.0f), new Color(0.10f, 0.10f, 0.11f), false);
                for (int side = -1; side <= 1; side += 2)
                    Prims.Box("Bed Rail", t, new Vector3(side * (hw - 0.06f), 1.10f, -1.58f), new Vector3(0.12f, 0.16f, 2.14f), paint, false, Surface.Paint);
                Prims.Box("Tailgate", t, new Vector3(0f, 1.10f, -2.62f), new Vector3(size.x - 0.02f, 0.16f, 0.1f), paint, false, Surface.Paint);
            }

            // wheels sit in dark arches on the body sides
            wheelRadius = type == CarType.Truck ? 0.46f : type == CarType.Sports ? 0.33f : 0.34f;
            float wheelZ = type == CarType.Truck ? 1.75f : 1.38f;
            spin = new Transform[4];
            steer = new Transform[2];
            int index = 0;

            for (int axle = 1; axle >= -1; axle -= 2)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    var arch = Prims.Make(PrimitiveType.Cylinder, "Arch", t, new Vector3(side * (hw + 0.002f), wheelRadius * 1.02f, axle * wheelZ),
                        new Vector3(wheelRadius * 2.5f, 0.004f, wheelRadius * 2.5f), Dark, false);
                    arch.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);

                    Transform steerPivot = new GameObject("Wheel").transform;
                    steerPivot.SetParent(t, false);
                    steerPivot.localPosition = new Vector3(side * (hw - 0.105f), wheelRadius, axle * wheelZ);

                    Transform spinPivot = new GameObject("Spin").transform;
                    spinPivot.SetParent(steerPivot, false);
                    Wheel(spinPivot, wheelRadius, side);

                    spin[index] = spinPivot;
                    if (axle > 0)
                        steer[index] = steerPivot;
                    index++;
                }
            }

            // doors: the front pair are hinged, and a four-door car gets a fixed rear pair
            float doorFront = Mathf.Min(cabin[0].x - 0.02f, wheelZ - wheelRadius * 1.3f);
            float doorLength = type == CarType.Sports ? 1.30f : 1.12f;

            // the driver sits behind the door and stands just behind where it swings
            seat = new Vector3(-hw * 0.40f, type == CarType.Truck ? 0.34f : type == CarType.Sports ? -0.06f : 0.0f, doorFront - doorLength * 0.62f);
            stand = new Vector3(-(hw + 0.85f), 0.3f, doorFront - doorLength - 0.05f);
            for (int side = -1; side <= 1; side += 2)
            {
                Transform hinge = Door(t, side, hw, doorFront, doorLength, sill, belt, roofY, paint, true);
                if (side < 0)
                    driverDoor = hinge;

                if (type == CarType.Sedan)
                    Door(t, side, hw, doorFront - doorLength - 0.03f, 0.92f, sill, belt, roofY, paint, true);
            }
        }
    }
}
