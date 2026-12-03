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
        /// <summary>0→1 pose fades (reach, duck, sill-step) take this long. Under ~0.15 s reads as a pop.</summary>
        public const float PoseBlendSeconds = 0.25f;
        const float PoseBlendPerSec = 1f / PoseBlendSeconds;

        /// <summary>How far the hips-to-head line is from vertical (degrees). The after6 grab jackknife was ~24 deg.</summary>
        public float SpineLeanFromVertical()
        {
            if (Anim == null) return 0f;
            Transform hips = Anim.GetBoneTransform(HumanBodyBones.Hips);
            Transform head = Anim.GetBoneTransform(HumanBodyBones.Head);
            if (hips == null || head == null) return 0f;
            Vector3 v = head.position - hips.position;
            if (v.sqrMagnitude < 1e-6f) return 0f;
            return Vector3.Angle(v, Vector3.up);
        }
        /// <summary>World position of the head bone, or a stand-in above the hips.</summary>
        public Vector3 HeadWorld
        {
            get
            {
                if (Anim != null)
                {
                    Transform head = Anim.GetBoneTransform(HumanBodyBones.Head);
                    if (head != null) return head.position;
                }
                return transform.position + Vector3.up * 1.7f;
            }
        }
        public Transform HipBone => Anim != null ? Anim.GetBoneTransform(HumanBodyBones.Hips) : null;
        public Transform SpineBone => Anim != null ? (Anim.GetBoneTransform(HumanBodyBones.Spine) ?? Anim.GetBoneTransform(HumanBodyBones.Chest)) : null;
        /// <summary>How fast the body is being told it moves, in metres a second.</summary>
        public float Speed => m_speed;

        // ---- riding astride a bike, quad or cart (feature/vehicles, ported to the Humanoid rig in feature/integration) ----
        // feature/vehicles solved the rider's limbs on the old procedural figure's bone axes. The Quaternius rig has other
        // bind rotations, so here each limb is a rig-agnostic two-bone reach from the animated seated pose: the hips go on
        // the saddle, the feet on the pedals or pegs (pedalling follows the turning pedal markers) and the palms on the grips.
        float m_ride, m_rideTarget, m_pedalPhase, m_pedalAmount, m_rideLean;
        /// <summary>
        /// Astride a bike, quad or cart: hips on the saddle, hands on the bars. <paramref name="pedal"/> &gt; 0 turns the
        /// legs round with <paramref name="phase"/> (radians of crank); 0 keeps the feet on the pegs.
        /// </summary>
        public void SetRide(float amount, float phase = 0f, float pedal = 0f, float lean = 12f)
        {
            m_rideTarget = Mathf.Clamp01(amount); m_pedalPhase = phase; m_pedalAmount = Mathf.Clamp01(pedal); m_rideLean = lean;
        }
        public float Riding => m_ride;

        Transform m_tSeat, m_tFootL, m_tFootR, m_tGripL, m_tGripR;
        bool m_chestLeanSet, m_ridePosed;
        float m_chestLean;
        /// <summary>Hip joint above the seat surface, ankle above a pedal or peg, and palm beyond the wrist.</summary>
        public const float HipClearance = 0.10f, AnkleHeight = 0.09f, PalmDrop = 0.08f;
        public float FootErrorL { get; private set; }
        public float FootErrorR { get; private set; }
        public float HandErrorL { get; private set; }
        public float HandErrorR { get; private set; }
        Transform Bone(HumanBodyBones b) => Anim != null && Anim.isHuman ? Anim.GetBoneTransform(b) : null;
        public Transform Hips => Bone(HumanBodyBones.Hips);
        public Transform FootL => Bone(HumanBodyBones.LeftFoot);
        public Transform FootR => Bone(HumanBodyBones.RightFoot);
        static Vector3 Palm(Transform hand, Transform fore) => hand == null ? Vector3.zero
            : fore == null ? hand.position : hand.position + (hand.position - fore.position).normalized * PalmDrop;
        public Vector3 PalmL => Palm(m_handL, m_lowerL);
        public Vector3 PalmR => Palm(m_handR, m_lowerR);
        /// <summary>How far the drawn hips, feet and palms are from the seat, pegs and grips this frame (metres; -1 = no marker).</summary>
        public float ContactHip { get; private set; }
        /// <summary>Degrees between the rider's upright and the vehicle's this frame (they lean together).</summary>
        public float ContactTilt { get; private set; }
        public float ContactFoot { get; private set; } = -1f;
        public float ContactHand { get; private set; } = -1f;
        public int ContactFrame { get; private set; } = -1;
        /// <summary>The left thigh's swing right now, degrees (lets a test see the legs pedal).</summary>
        public float LeftThighAngle { get; private set; }

        /// <summary>Where the rider's body meets the vehicle; null clears them (off the bike).</summary>
        public void SetRideTargets(Transform seat, Transform footL, Transform footR, Transform gripL, Transform gripR)
        {
            if (seat != m_tSeat) m_chestLeanSet = false;
            m_tSeat = seat; m_tFootL = footL; m_tFootR = footR; m_tGripL = gripL; m_tGripR = gripR;
            m_tBack = null; m_tRoof = null; m_driveScale = 1f;
        }

        // ---- behind the wheel of a car (feature/carjack): seat back and roof lining too, and a body scaled to the cab ----
        Transform m_tBack, m_tRoof;
        float m_driveScale = 1f;
        /// <summary>Hip joint above the feet in the seated pose; the top of the head above the head joint (Quaternius rig).</summary>
        public const float SeatedHipHeight = 0.53f, HeadTop = 0.22f;

        /// <summary>
        /// Sits the body behind a steering wheel in plain view: hips on the cushion, back along the seat back, hands on the
        /// rim, feet on the floor by the pedals; scale shrinks the body for a tight cab. Clear with SetRideTargets(null...).
        /// </summary>
        public void SetDriveTargets(Transform seat, Transform back, Transform roof, Transform footL, Transform footR, Transform gripL, Transform gripR, float scale)
        {
            SetRideTargets(seat, footL, footR, gripL, gripR);
            m_tBack = back; m_tRoof = roof; m_driveScale = Mathf.Clamp(scale, 0.8f, 1.1f);
        }
        /// <summary>Skips the ease into the seat (a body posed once and then frozen, as traffic drivers are).</summary>
        public void SnapRide() { m_ride = m_rideTarget; m_seat = m_seatTarget; }
        /// <summary>Seated behind a wheel (rather than astride a saddle).</summary>
        public bool AtWheel => m_tSeat != null && m_tBack != null;
        /// <summary>The top of the hair, as drawn now.</summary>
        public Vector3 HeadTopPosition { get { Transform h = Bone(HumanBodyBones.Head); return h != null ? h.position + transform.up * HeadTop * transform.lossyScale.y : transform.position; } }
        /// <summary>Last pose: how far the roof lining is above the top of the head along the car's up (metres; -1 = no roof marker).</summary>
        public float ContactHeadClear { get; private set; } = -1f;
        /// <summary>Last pose: how far the back leans back from upright, degrees.</summary>
        public float ContactRecline { get; private set; }

        /// <summary>
        /// Two-bone reach: turns <paramref name="a"/> and <paramref name="b"/> so the end bone <paramref name="c"/> lands on
        /// target, with the middle joint bent toward <paramref name="hint"/>. Works on any rig (only positions are used).
        /// Returns how far <paramref name="c"/> still misses.
        /// </summary>
        static float TwoBone(Transform a, Transform b, Transform c, Vector3 target, Vector3 hint)
        {
            if (a == null || b == null || c == null) return 0f;
            float la = Vector3.Distance(a.position, b.position), lb = Vector3.Distance(b.position, c.position);
            Vector3 to = target - a.position;
            float d = Mathf.Clamp(to.magnitude, Mathf.Abs(la - lb) + 0.01f, la + lb - 0.002f);
            Vector3 dir = to.sqrMagnitude > 1e-8f ? to.normalized : (b.position - a.position).normalized;
            Vector3 pole = Vector3.ProjectOnPlane(hint - a.position, dir);
            if (pole.sqrMagnitude < 1e-8f) pole = Vector3.ProjectOnPlane(b.position - a.position, dir);
            pole = pole.normalized;
            float x = (la * la - lb * lb + d * d) / (2f * d);
            float h = Mathf.Sqrt(Mathf.Max(0f, la * la - x * x));
            Vector3 mid = a.position + dir * x + pole * h;
            a.rotation = Quaternion.FromToRotation(b.position - a.position, mid - a.position) * a.rotation;
            b.rotation = Quaternion.FromToRotation(c.position - b.position, target - b.position) * b.rotation;
            return Vector3.Distance(c.position, target);
        }

        /// <summary>
        /// Seats the rider: hips on the seat, feet on the pedals or pegs, hands on the grips. Runs every LateUpdate,
        /// after the vehicle has moved and the Animator has posed the body; call it directly before drawing a picture outside the normal frame.
        /// </summary>
        public void ApplyRidePose()
        {
            Transform hips = Hips;
            if (m_tSeat == null && transform.localScale != Vector3.one)
                transform.localScale = Vector3.one;
            if (m_tSeat == null || m_ride < 0.01f || hips == null)
            {
                // put the body back square once after a ride (only then: feature/movement pitches and lifts it to swim)
                if (m_rideTarget <= 0f && m_ridePosed)
                {
                    transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                    m_ridePosed = false;
                }
                FootErrorL = FootErrorR = HandErrorL = HandErrorR = 0f;
                return;
            }
            // fade in with m_ride (0.25 s). a 0.5 threshold used to slam the hips onto the seat and the hands onto the wheel in one frame
            float w = Mathf.SmoothStep(0f, 1f, m_ride);
            Vector3 up = m_tSeat.parent != null ? m_tSeat.parent.up : Vector3.up;
            m_ridePosed = true;
            if (m_tSeat.parent != null)
                transform.rotation = Quaternion.Slerp(transform.rotation, m_tSeat.parent.rotation, w);
            bool wheel = m_tBack != null;
            float hipClear = HipClearance * (wheel ? m_driveScale : 1f);
            Vector3 fwd = transform.forward, right = transform.right;
            if (wheel)
            {
                // a car seat: the body at the cab's scale, the spine along the seat back (on top of the Animator's driving pose)
                transform.localScale = Vector3.Lerp(Vector3.one, Vector3.one * m_driveScale, w);
                Quaternion frame = m_tSeat.parent != null ? m_tSeat.parent.rotation : Quaternion.identity;
                Vector3 d = Quaternion.Inverse(frame) * (m_tBack.position - m_tSeat.position);
                float recline = Mathf.Atan2(-d.z, Mathf.Max(0.01f, d.y)) * Mathf.Rad2Deg;
                ContactRecline = recline;
                hips.rotation = Quaternion.AngleAxis(-recline * 0.5f * w, right) * hips.rotation;
            }
            else
            {
                // a slight forward lean from the hips, as the vehicle asks
                hips.rotation = Quaternion.AngleAxis(m_rideLean * 0.5f * w, right) * hips.rotation;
            }
            Vector3 hipDelta = m_tSeat.position + up * hipClear - hips.position;
            transform.position += hipDelta * w;

            Transform footL = FootL, footR = FootR;
            Quaternion thighL0 = m_thighL != null ? m_thighL.rotation : Quaternion.identity;
            Quaternion thighR0 = m_thighR != null ? m_thighR.rotation : Quaternion.identity;
            Quaternion kneeL0 = m_kneeL != null ? m_kneeL.rotation : Quaternion.identity;
            Quaternion kneeR0 = m_kneeR != null ? m_kneeR.rotation : Quaternion.identity;
            Quaternion footL0 = footL != null ? footL.rotation : Quaternion.identity;
            Quaternion footR0 = footR != null ? footR.rotation : Quaternion.identity;
            Quaternion upperL0 = m_upperL != null ? m_upperL.rotation : Quaternion.identity;
            Quaternion upperR0 = m_upperR != null ? m_upperR.rotation : Quaternion.identity;
            Quaternion lowerL0 = m_lowerL != null ? m_lowerL.rotation : Quaternion.identity;
            Quaternion lowerR0 = m_lowerR != null ? m_lowerR.rotation : Quaternion.identity;
            Quaternion handL0 = m_handL != null ? m_handL.rotation : Quaternion.identity;
            Quaternion handR0 = m_handR != null ? m_handR.rotation : Quaternion.identity;
            if (m_tFootL != null) FootErrorL = TwoBone(m_thighL, m_kneeL, footL, m_tFootL.position + up * AnkleHeight, m_kneeL != null ? m_thighL.position + fwd + up * 0.3f - right * 0.1f : Vector3.zero);
            if (m_tFootR != null) FootErrorR = TwoBone(m_thighR, m_kneeR, footR, m_tFootR.position + up * AnkleHeight, m_kneeR != null ? m_thighR.position + fwd + up * 0.3f + right * 0.1f : Vector3.zero);
            // feet flat to the vehicle
            Quaternion flat = Quaternion.LookRotation(Vector3.ProjectOnPlane(fwd, up), up);
            if (footL != null && m_tFootL != null) footL.rotation = Quaternion.FromToRotation(footL.rotation * Vector3.up, up) * footL.rotation;
            if (footR != null && m_tFootR != null) footR.rotation = Quaternion.FromToRotation(footR.rotation * Vector3.up, up) * footR.rotation;

            // lean the chest over the bars until both grips are within a comfortable arm's reach
            Transform chest = Bone(HumanBodyBones.Chest) ?? m_spine;
            if (m_tGripL != null && m_tGripR != null && !wheel && chest != null && m_upperL != null && m_upperR != null)
            {
                Quaternion chest0 = chest.rotation;
                float reach = 0.56f, bestA = 0f, bestD = float.MaxValue;
                for (float a = -10f; a <= 60f; a += 2.5f)
                {
                    chest.rotation = Quaternion.AngleAxis(a, right) * chest0;
                    float dd = Mathf.Max(Vector3.Distance(m_upperL.position, m_tGripL.position), Vector3.Distance(m_upperR.position, m_tGripR.position));
                    float score = dd <= reach ? Mathf.Abs(a) * 0.001f : 10f + dd;
                    if (score < bestD) { bestD = score; bestA = a; }
                }
                m_chestLean = Mathf.Lerp(m_chestLean, bestA, m_chestLeanSet ? 0.35f : 1f);
                m_chestLeanSet = true;
                chest.rotation = Quaternion.AngleAxis(m_chestLean, right) * chest0;
            }
            // hands: aim the wrist so the palm lands on the grip (two passes settle the palm offset)
            for (int pass = 0; pass < 2; pass++)
            {
                if (m_tGripL != null && m_handL != null)
                    HandErrorL = TwoBone(m_upperL, m_lowerL, m_handL, m_tGripL.position - (PalmL - m_handL.position), m_upperL.position - up * 0.4f - fwd * 0.2f - right * 0.35f);
                if (m_tGripR != null && m_handR != null)
                    HandErrorR = TwoBone(m_upperR, m_lowerR, m_handR, m_tGripR.position - (PalmR - m_handR.position), m_upperR.position - up * 0.4f - fwd * 0.2f + right * 0.35f);
            }
            if (m_tGripL != null) HandErrorL = Vector3.Distance(PalmL, m_tGripL.position);
            if (m_tGripR != null) HandErrorR = Vector3.Distance(PalmR, m_tGripR.position);
            if (w < 0.999f)
            {
                if (m_thighL != null) m_thighL.rotation = Quaternion.Slerp(thighL0, m_thighL.rotation, w);
                if (m_thighR != null) m_thighR.rotation = Quaternion.Slerp(thighR0, m_thighR.rotation, w);
                if (m_kneeL != null) m_kneeL.rotation = Quaternion.Slerp(kneeL0, m_kneeL.rotation, w);
                if (m_kneeR != null) m_kneeR.rotation = Quaternion.Slerp(kneeR0, m_kneeR.rotation, w);
                if (footL != null) footL.rotation = Quaternion.Slerp(footL0, footL.rotation, w);
                if (footR != null) footR.rotation = Quaternion.Slerp(footR0, footR.rotation, w);
                if (m_upperL != null) m_upperL.rotation = Quaternion.Slerp(upperL0, m_upperL.rotation, w);
                if (m_upperR != null) m_upperR.rotation = Quaternion.Slerp(upperR0, m_upperR.rotation, w);
                if (m_lowerL != null) m_lowerL.rotation = Quaternion.Slerp(lowerL0, m_lowerL.rotation, w);
                if (m_lowerR != null) m_lowerR.rotation = Quaternion.Slerp(lowerR0, m_lowerR.rotation, w);
                if (m_handL != null) m_handL.rotation = Quaternion.Slerp(handL0, m_handL.rotation, w);
                if (m_handR != null) m_handR.rotation = Quaternion.Slerp(handR0, m_handR.rotation, w);
            }
            if (m_thighL != null && m_kneeL != null)
                LeftThighAngle = Vector3.SignedAngle(-up, m_kneeL.position - m_thighL.position, right);

            // measured on the final, drawn pose
            ContactTilt = Vector3.Angle(transform.up, up);
            ContactHip = Vector3.Distance(hips.position, m_tSeat.position + up * hipClear);
            ContactHeadClear = m_tRoof != null ? Vector3.Dot(m_tRoof.position - HeadTopPosition, up) : -1f;
            ContactFoot = m_tFootL == null || footL == null ? -1f : Mathf.Max(Vector3.Distance(footL.position - up * AnkleHeight, m_tFootL.position),
                m_tFootR == null || footR == null ? 0f : Vector3.Distance(footR.position - up * AnkleHeight, m_tFootR.position));
            ContactHand = m_tGripL == null ? -1f : Mathf.Max(Vector3.Distance(PalmL, m_tGripL.position),
                m_tGripR == null ? 0f : Vector3.Distance(PalmR, m_tGripR.position));
            ContactFrame = Time.frameCount;
        }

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


        /// <summary>0 = standing, 1 = sitting in a car seat.</summary>
        public void SetSeated(float amount) { m_seatTarget = Mathf.Clamp01(amount); }
        Vector3 m_reachAt;
        float m_reachW, m_reachTarget;
        bool m_reachRight = true;
        /// <summary>An arm reaches for a point in the world (a door handle): the shoulder, elbow and hand are solved to it (two-bone IK), 0..1 blended over the clip.</summary>
        Vector3 m_reachFrom;
        bool m_reachFromSet;
        public void SetReach(Vector3 worldTarget, float amount, bool rightHand = true)
        {
            if (m_reachW < 0.01f || m_reachRight != rightHand)
            {
                m_reachRight = rightHand;
                m_reachFromSet = false;   // recapture the hanging palm as the lerp start
            }
            m_reachAt = worldTarget;
            m_reachTarget = Mathf.Clamp01(amount);
            // fade over PoseBlendSeconds (~0.25 s). the door must not open until the palm has settled (the 0.2 m check still reads the open frame)
            if (Anim != null && m_reachTarget > 0.01f) Anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        }

        /// <summary>
        /// IK target that eases from the palm at the start of the reach to the handle.
        /// Ticket 227: Unity's hand IK jumped the upper arm 42–60 deg in one frame at weight 0.18; a moving target at weight 1 does not.
        /// </summary>
        public Vector3 ReachIkWorld(Vector3 currentPalm)
        {
            if (!m_reachFromSet)
            {
                m_reachFrom = currentPalm;
                m_reachFromSet = true;
            }
            float k = Mathf.SmoothStep(0f, 1f, m_reachW);
            return Vector3.Lerp(m_reachFrom, m_reachAt, k);
        }
        /// <summary>Lets the reaching arm go back to the clip.</summary>
        public void ClearReach() { m_reachTarget = 0f; }
        /// <summary>How far the arm is reaching right now, 0..1.</summary>
        public float ReachPose => m_reachW;
        /// <summary>The reach blend target, 0..1 (tests: a snap is target and pose jumping together).</summary>
        public float ReachTarget => m_reachTarget;
        /// <summary>How far the reaching palm is from its target (metres), -1 when not reaching.</summary>
        public float ReachError => m_reachW > 0.01f ? Vector3.Distance(m_reachRight ? PalmR : PalmL, m_reachAt) : -1f;
        /// <summary>World-space handle (or other) the reaching hand should land on.</summary>
        public Vector3 ReachWorld => m_reachAt;
        /// <summary>True when the right hand is the one reaching.</summary>
        public bool ReachUsesRight => m_reachRight;

        /// <summary>Solves the reaching arm onto its target. Public so ArmSwing (later in the LateUpdate order) can re-apply it last.</summary>
        public void ApplyReachNow() => ApplyReach();

        void ApplyReach()
        {
            if (m_reachW <= 0.001f || Anim == null) return;
            // always re-resolve: a stale field would leave the palm hanging and look like IK never ran
            Transform upper = Anim.GetBoneTransform(m_reachRight ? HumanBodyBones.RightUpperArm : HumanBodyBones.LeftUpperArm);
            Transform lower = Anim.GetBoneTransform(m_reachRight ? HumanBodyBones.RightLowerArm : HumanBodyBones.LeftLowerArm);
            Transform hand  = Anim.GetBoneTransform(m_reachRight ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand);
            if (upper == null || lower == null || hand == null) return;
            if (m_reachRight) { m_upperR = upper; m_lowerR = lower; m_handR = hand; }
            else { m_upperL = upper; m_lowerL = lower; m_handL = hand; }
            // lean the trunk toward the handle so the shoulder closes the last gap (does not move the handle)
            Transform trunk = m_spine != null ? m_spine : m_chest;
            if (trunk == null && Anim != null) trunk = Anim.GetBoneTransform(HumanBodyBones.Spine) ?? Anim.GetBoneTransform(HumanBodyBones.Chest);
            if (trunk != null)
            {
                Vector3 to = m_reachAt - trunk.position;
                if (to.sqrMagnitude > 0.01f)
                {
                    Vector3 axis = Vector3.Cross(transform.up, to);
                    if (axis.sqrMagnitude > 1e-6f)
                        // ~11 deg at full weight: a slight shoulder dip, not the after6 16 deg jackknife
                        trunk.rotation = Quaternion.AngleAxis(7f * m_reachW, axis.normalized) * trunk.rotation;
                }
            }
            // clip pose first: Unity OnAnimatorIK must not have moved these bones this frame
            Quaternion upper0 = upper.localRotation, lower0 = lower.localRotation, hand0 = hand.localRotation;
            Vector3 palmOffset = ((m_reachRight ? PalmR : PalmL) - hand.position);
            Vector3 wristAt = m_reachAt - palmOffset;
            float side = m_reachRight ? 1f : -1f;
            Vector3 pole = upper.position - transform.up * 0.5f - transform.forward * 0.15f + transform.right * 0.3f * side;
            // two-bone, then a short CCD pass with Point() so a tight reach (handle ~0.6 m from the shoulder) still lands
            TwoBone(upper, lower, hand, wristAt, pole);
            for (int i = 0; i < 3; i++)
            {
                Vector3 palm = m_reachRight ? PalmR : PalmL;
                if (Vector3.Distance(palm, m_reachAt) <= 0.05f) break;
                Point(upper, lower, (wristAt - upper.position).normalized, 1f);
                Point(lower, hand, (wristAt - lower.position).normalized, 1f);
                TwoBone(upper, lower, hand, wristAt, pole);
            }
            // fade the solved pose the same way as the wheel and sit blends (ticket 227: Unity IK weight jumped 42–60 deg at w≈0.18)
            float k = Mathf.SmoothStep(0f, 1f, m_reachW);
            upper.localRotation = Quaternion.Slerp(upper0, upper.localRotation, k);
            lower.localRotation = Quaternion.Slerp(lower0, lower.localRotation, k);
            hand.localRotation  = Quaternion.Slerp(hand0,  hand.localRotation,  k);
        }

        float m_stepIn, m_stepInTarget, m_stepPhase;
        bool m_stepRight;
        /// <summary>0..1 how strongly the inside leg is stepping over a car sill.</summary>
        public float StepInPose => m_stepIn;
        /// <summary>
        /// San Andreas get-in: the inside leg lifts, clears the sill, and plants in the footwell.
        /// amount 0..1 is the blend; phase 0..1 is raise (0-0.45) then plant (0.45-1). rightFoot is the stepping foot.
        /// </summary>
        public void SetStepIn(float amount, bool rightFoot, float phase)
        {
            m_stepInTarget = Mathf.Clamp01(amount);
            if (m_stepInTarget > 0.01f) m_stepRight = rightFoot;
            m_stepPhase = Mathf.Clamp01(phase);
            // fade; a snap here was a one-frame leg pop into the climb
        }
        public void ClearStepIn() { m_stepInTarget = 0f; }

        /// <summary>Applies the sill step. Public so ArmSwing can run it after its own LateUpdate.</summary>
        public void ApplyStepInNow() => ApplyStepIn();

        void ApplyStepIn()
        {
            if (m_stepIn <= 0.001f) return;
            if (m_thighL == null && Anim != null)
            {
                m_thighL = Anim.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
                m_thighR = Anim.GetBoneTransform(HumanBodyBones.RightUpperLeg);
                m_kneeL = Anim.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
                m_kneeR = Anim.GetBoneTransform(HumanBodyBones.RightLowerLeg);
                m_footL = Anim.GetBoneTransform(HumanBodyBones.LeftFoot);
                m_footR = Anim.GetBoneTransform(HumanBodyBones.RightFoot);
            }
            Transform thigh = m_stepRight ? m_thighR : m_thighL, knee = m_stepRight ? m_kneeR : m_kneeL, foot = m_stepRight ? m_footR : m_footL;
            if (thigh == null || knee == null || foot == null) return;
            Quaternion thigh0 = thigh.localRotation, knee0 = knee.localRotation, foot0 = foot.localRotation;
            Vector3 fwd = transform.forward, up = transform.up, down = -up;
            float w = m_stepIn, p = m_stepPhase;
            // 0-0.45: thigh comes up and in, knee folds, foot clears a ~0.45 m sill; 0.45-1: the foot plants down and in
            float lift = p < 0.45f ? Mathf.Sin(p / 0.45f * Mathf.PI * 0.5f) : Mathf.Cos((p - 0.45f) / 0.55f * Mathf.PI * 0.5f);
            float inward = p < 0.45f ? p / 0.45f * 0.55f : 0.55f + (p - 0.45f) / 0.55f * 0.4f;
            // a high, clear knee (SA: the inside leg comes up over the sill, not a stiff lerp)
            Vector3 thighDir = Vector3.Slerp(down, (fwd * 0.55f + up * (0.95f * lift)).normalized, Mathf.Clamp01(0.35f + 0.65f * lift));
            Point(thigh, knee, thighDir, w);
            Vector3 shinDir = Vector3.Slerp(down, (fwd * inward + down * (0.25f + 0.75f * (1f - lift))).normalized, w);
            Point(knee, foot, shinDir, w);
            if (m_stepFootSet && p > 0.35f)
            {
                // plant: the foot is solved onto the footwell, knee forward and up, faded in over the plant half of the step
                float plant = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((p - 0.35f) / 0.4f));
                Quaternion tq = thigh.rotation, kq = knee.rotation;
                Vector3 ankleAt = m_stepFootAt + up * 0.09f;   // the ankle sits about 9 cm above the sole
                TwoBone(thigh, knee, foot, ankleAt, thigh.position + fwd * 0.6f + up * 0.15f);
                thigh.rotation = Quaternion.Slerp(tq, thigh.rotation, plant);
                knee.rotation = Quaternion.Slerp(kq, knee.rotation, plant);
            }
            Transform trunk = m_spine != null ? m_spine : m_chest;
            if (trunk != null) trunk.rotation = Quaternion.AngleAxis(10f * w * lift, transform.right) * trunk.rotation;
            float k = Mathf.SmoothStep(0f, 1f, w);
            thigh.localRotation = Quaternion.Slerp(thigh0, thigh.localRotation, k);
            knee.localRotation  = Quaternion.Slerp(knee0,  knee.localRotation,  k);
            foot.localRotation  = Quaternion.Slerp(foot0,  foot.localRotation,  k);
        }


        // ---- SA get-in style (feature/car-entry-style) -------------------------------------------------------------------
        // support hand: the free LEFT hand on the roof edge / door frame while ducking in, then on the wheel once seated
        float m_supW, m_supTarget;
        Vector3 m_supAt;
        public float SupportPose => m_supW;
        public void SetSupport(Vector3 worldTarget, float amount) { m_supAt = worldTarget; m_supTarget = Mathf.Clamp01(amount); }
        public void ClearSupport() { m_supTarget = 0f; }
        public void ApplySupportNow() => ApplySupport();
        public float SupportError => m_supW > 0.01f && Anim != null ? Vector3.Distance(PalmOf(HumanBodyBones.LeftHand, HumanBodyBones.LeftLowerArm), m_supAt) : -1f;
        Vector3 PalmOf(HumanBodyBones hand, HumanBodyBones lower)
        {
            Transform h = Anim.GetBoneTransform(hand), l = Anim.GetBoneTransform(lower);
            return h == null ? Vector3.zero : Palm(h, l);
        }
        void ApplySupport()
        {
            if (m_supW <= 0.001f || Anim == null) return;
            Transform upper = Anim.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            Transform lower = Anim.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            Transform hand = Anim.GetBoneTransform(HumanBodyBones.LeftHand);
            if (upper == null || lower == null || hand == null) return;
            Quaternion upper0 = upper.localRotation, lower0 = lower.localRotation, hand0 = hand.localRotation;
            Vector3 palmOffset = Palm(hand, lower) - hand.position;
            Vector3 wristAt = m_supAt - palmOffset;
            // elbow down and out, like a hand steadying itself on a frame
            Vector3 pole = upper.position - transform.up * 0.5f - transform.forward * 0.1f - transform.right * 0.35f;
            TwoBone(upper, lower, hand, wristAt, pole);
            float k = Mathf.SmoothStep(0f, 1f, m_supW);
            upper.localRotation = Quaternion.Slerp(upper0, upper.localRotation, k);
            lower.localRotation = Quaternion.Slerp(lower0, lower.localRotation, k);
            hand.localRotation  = Quaternion.Slerp(hand0,  hand.localRotation,  k);
        }

        // outside leg: lifted and swung in after the inside foot is planted
        float m_swW, m_swTarget, m_swPhase;
        bool m_swRight;
        Vector3 m_swIn;
        public float SwingPose => m_swW;
        public void SetOutsideSwing(float amount, bool rightLeg, float phase, Vector3 inboardWorldDir)
        {
            m_swTarget = Mathf.Clamp01(amount);
            if (m_swTarget > 0.01f) m_swRight = rightLeg;
            m_swPhase = Mathf.Clamp01(phase);
            m_swIn = inboardWorldDir;
        }
        public void ClearOutsideSwing() { m_swTarget = 0f; }
        public void ApplyOutsideSwingNow() => ApplyOutsideSwing();
        void ApplyOutsideSwing()
        {
            if (m_swW <= 0.001f || Anim == null) return;
            Transform thigh = Anim.GetBoneTransform(m_swRight ? HumanBodyBones.RightUpperLeg : HumanBodyBones.LeftUpperLeg);
            Transform knee = Anim.GetBoneTransform(m_swRight ? HumanBodyBones.RightLowerLeg : HumanBodyBones.LeftLowerLeg);
            Transform foot = Anim.GetBoneTransform(m_swRight ? HumanBodyBones.RightFoot : HumanBodyBones.LeftFoot);
            if (thigh == null || knee == null || foot == null) return;
            Quaternion thigh0 = thigh.localRotation, knee0 = knee.localRotation, foot0 = foot.localRotation;
            Vector3 fwd = transform.forward, up = transform.up, down = -up;
            Vector3 inb = Vector3.ProjectOnPlane(m_swIn, up).normalized;
            float p = m_swPhase;
            float lift = Mathf.Sin(p * Mathf.PI);                  // up and over, then back down
            float across = Mathf.SmoothStep(0f, 1f, p);             // 0 outside -> 1 inboard
            Vector3 thighDir = (down * (1f - 0.55f * lift) + up * (0.15f * lift) + fwd * (0.55f * lift) + inb * (0.9f * across * lift + 0.15f * across)).normalized;
            Point(thigh, knee, thighDir, 1f);
            // shin hangs, knee folded while it clears the sill
            Vector3 shinDir = (down * (0.6f + 0.4f * (1f - lift)) + fwd * (0.15f * lift) + inb * (0.5f * across)).normalized;
            Point(knee, foot, shinDir, 1f);
            float k = Mathf.SmoothStep(0f, 1f, m_swW);
            thigh.localRotation = Quaternion.Slerp(thigh0, thigh.localRotation, k);
            knee.localRotation  = Quaternion.Slerp(knee0,  knee.localRotation,  k);
            foot.localRotation  = Quaternion.Slerp(foot0,  foot.localRotation,  k);
        }

        // inside foot planted in the footwell (IK) during the second half of the step-in
        bool m_stepFootSet;
        Vector3 m_stepFootAt;
        public void SetStepInFoot(Vector3 worldTarget) { m_stepFootAt = worldTarget; m_stepFootSet = true; }
        public void ClearStepInFoot() { m_stepFootSet = false; }

        float m_duck, m_duckTarget;
        /// <summary>0..1 a crouch that ducks the head under a car roof while stepping in.</summary>
        public float DuckPose => m_duck;
        public void SetDuck(float amount)
        {
            m_duckTarget = Mathf.Clamp01(amount);
        }
        public void ClearDuck() { m_duckTarget = 0f; }
        public void ApplyDuckNow() => ApplyDuck();

        void ApplyDuck()
        {
            if (m_duck <= 0.001f) return;
            if (m_thighL == null && Anim != null)
            {
                m_thighL = Anim.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
                m_thighR = Anim.GetBoneTransform(HumanBodyBones.RightUpperLeg);
                m_kneeL = Anim.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
                m_kneeR = Anim.GetBoneTransform(HumanBodyBones.RightLowerLeg);
                m_footL = Anim.GetBoneTransform(HumanBodyBones.LeftFoot);
                m_footR = Anim.GetBoneTransform(HumanBodyBones.RightFoot);
            }
            Vector3 fwd = transform.forward, down = -transform.up, up = transform.up;
            float w = m_duck;
            Quaternion thighL0 = m_thighL != null ? m_thighL.localRotation : Quaternion.identity;
            Quaternion thighR0 = m_thighR != null ? m_thighR.localRotation : Quaternion.identity;
            Quaternion kneeL0  = m_kneeL  != null ? m_kneeL.localRotation  : Quaternion.identity;
            Quaternion kneeR0  = m_kneeR  != null ? m_kneeR.localRotation  : Quaternion.identity;
            Quaternion footL0  = m_footL  != null ? m_footL.localRotation  : Quaternion.identity;
            Quaternion footR0  = m_footR  != null ? m_footR.localRotation  : Quaternion.identity;
            // both knees bend and the trunk folds forward so the head drops under the roof line (~0.4 m)
            Point(m_thighL, m_kneeL, Vector3.Slerp(down, fwd, 0.42f), w);
            Point(m_thighR, m_kneeR, Vector3.Slerp(down, fwd, 0.42f), w);
            if (m_footL != null) Point(m_kneeL, m_footL, Vector3.Slerp(down, -fwd, 0.35f), w);
            if (m_footR != null) Point(m_kneeR, m_footR, Vector3.Slerp(down, -fwd, 0.35f), w);
            Transform trunk = m_spine != null ? m_spine : m_chest;
            if (trunk == null && Anim != null) trunk = Anim.GetBoneTransform(HumanBodyBones.Spine) ?? Anim.GetBoneTransform(HumanBodyBones.Chest);
            if (trunk != null) trunk.rotation = Quaternion.AngleAxis(28f * w, transform.right) * trunk.rotation;
            Transform head = m_head != null ? m_head : (Anim != null ? Anim.GetBoneTransform(HumanBodyBones.Head) : null);
            if (head != null) head.rotation = Quaternion.AngleAxis(12f * w, transform.right) * head.rotation;
            float k = Mathf.SmoothStep(0f, 1f, w);
            if (m_thighL != null) m_thighL.localRotation = Quaternion.Slerp(thighL0, m_thighL.localRotation, k);
            if (m_thighR != null) m_thighR.localRotation = Quaternion.Slerp(thighR0, m_thighR.localRotation, k);
            if (m_kneeL  != null) m_kneeL.localRotation  = Quaternion.Slerp(kneeL0,  m_kneeL.localRotation,  k);
            if (m_kneeR  != null) m_kneeR.localRotation  = Quaternion.Slerp(kneeR0,  m_kneeR.localRotation,  k);
            if (m_footL  != null) m_footL.localRotation  = Quaternion.Slerp(footL0,  m_footL.localRotation,  k);
            if (m_footR  != null) m_footR.localRotation  = Quaternion.Slerp(footR0,  m_footR.localRotation,  k);
        }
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
        /// <summary>A fighting move on the body's own layer ("Jab", "Cross", "Hook", "Kick", "Stomp").</summary>
        public void PlayMove(string state)
        {
            m_punchUntil = Time.time + 0.5f;
            if (Anim != null) Anim.CrossFadeInFixedTime(state, 0.06f, 0);
        }

        string m_swim;
        float m_swimPitch;
        /// <summary>The swim state playing ("Swim", "SwimCrawl", "SwimIdle", "ClimbOut"), or null on foot.</summary>
        public string SwimState => m_swim;
        /// <summary>In the water: plays a swim state and tips the body (degrees, + = head down); null goes back to the feet.</summary>
        public void SetSwim(string state, float pitch)
        {
            m_swimPitch = state == null ? 0f : pitch;
            if (state == m_swim || Anim == null) { m_swim = state; return; }
            m_swim = state;
            Anim.speed = 1f;
            m_swimSpeed = 1f;
            Anim.CrossFadeInFixedTime(state ?? "Locomotion", state == "ClimbOut" ? 0.12f : 0.3f, 0);
        }

        string m_crouch;
        /// <summary>The crouch state playing ("CrouchIdle", "CrouchWalk") behind low cover, or null.</summary>
        public string CrouchState => m_crouch;
        /// <summary>Behind low cover: plays a crouch state; null stands back up.</summary>
        public void SetCrouch(string state)
        {
            if (state == m_crouch || Anim == null) { m_crouch = state; return; }
            m_crouch = state;
            Anim.CrossFadeInFixedTime(state ?? "Locomotion", 0.2f, 0);
        }

        bool m_block;
        float m_blockWeight;
        /// <summary>Fists up in a guard (arms layer).</summary>
        public void SetBlock(bool on)
        {
            if (on == m_block || Anim == null) { m_block = on; return; }
            m_block = on;
            if (Anim.layerCount > 1) Anim.CrossFadeInFixedTime(on ? "Block" : "Aim", 0.08f, 1);
        }
        public bool Blocking => m_block;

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

        // ---------- procedural poses over the clips (bump, winded, jump takeoff, hard landing, tumble) ----------
        float m_bump, m_windTarget, m_windW, m_takeTarget, m_takeW, m_landW, m_landHold, m_tumbleRate, m_tumbleAngle, m_swimSpeed = 1f;
        Transform m_head, m_footL, m_footR, m_chest;

        /// <summary>A knock from running into something: the trunk rocks back and settles in about 0.45 s (TRV-02).</summary>
        public void PlayBump() { m_bump = 1f; }
        /// <summary>Winded after a sprint: hands on hips, a slight lean and a heaving chest (TRV-03). 0 = off, 1 = full.</summary>
        public void SetWinded(float amount) { m_windTarget = Mathf.Clamp01(amount); }
        public float WindedPose => m_windW;
        /// <summary>The knee comes up and the arms swing up just before a jump leaves the ground (TRV-06).</summary>
        public void SetTakeoff(float amount) { m_takeTarget = Mathf.Clamp01(amount); }
        public float TakeoffPose => m_takeW;
        /// <summary>A landing: knees bend and the trunk folds forward, then recovers; hard = longer and deeper (TRV-06).</summary>
        public void PlayLanding(bool hard) { m_landW = hard ? 1f : 0.45f; m_landHold = hard ? 0.35f : 0.05f; }
        public float LandingPose => m_landW;
        /// <summary>A long fall: the body rolls head over heels at this rate (degrees a second) with the arms windmilling (TRV-07); 0 stops it.</summary>
        public void SetTumble(float degreesPerSecond) { m_tumbleRate = degreesPerSecond; if (degreesPerSecond <= 0f) m_tumbleAngle = 0f; }
        public bool Tumbling => m_tumbleRate > 1f;
        /// <summary>Stands the body straight at once (a fatal landing hands an upright body to the ragdoll).</summary>
        /// <summary>True while a ragdoll has the body (no pose, bend or root offset is applied then).</summary>
        public bool Limp => Anim != null && Anim.TryGetComponent<Ragdoll>(out _);
        public void SnapUpright() { m_tumbleRate = 0f; m_tumbleAngle = 0f; m_diveW = 0f; m_diveTarget = 0f; transform.localRotation = Quaternion.identity; transform.localPosition = Vector3.zero; }
        float m_diveTarget, m_diveW;
        /// <summary>Falling toward water from a height: arms overhead, body straight and tipped head first (TRV-14). 0 = off.</summary>
        public void SetDive(float amount) { m_diveTarget = Mathf.Clamp01(amount); }
        public float DivePose => m_diveW;
        float m_chamberStart = -10f, m_chamberFor, m_chamberSide, m_chamberPower;
        /// <summary>Draws the fist back and coils the trunk before a blow (MEL-02); side +1 = right fist, -1 = left.</summary>
        public void PlayChamber(float seconds, int side, float power) { m_chamberStart = Time.time; m_chamberFor = Mathf.Max(0.05f, seconds); m_chamberSide = side; m_chamberPower = power; }
        /// <summary>0..1 how far the current chamber is drawn (tests).</summary>
        public float ChamberPose { get; private set; }
        /// <summary>How fast the trunk is turning right now (degrees a second, for tests).</summary>
        public float TrunkTurnRate { get; private set; }
        Quaternion m_lastTrunk = Quaternion.identity;
        /// <summary>Playback speed of a swim or traverse state (the vault plays the climb clip faster).</summary>
        public void SetSwimSpeed(float speed) { m_swimSpeed = Mathf.Clamp(speed, 0.5f, 2.5f); }
        /// <summary>The hands' height and mean position (tests: hands on the lip during a hang).</summary>
        public Vector3 HandsCentre => m_handL != null && m_handR != null ? (m_handL.position + m_handR.position) * 0.5f : transform.position;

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

        /// <summary>Which model this body wears: "Player", or "Officer"/"SWAT" for police occupants.</summary>
        public string Variant { get; private set; } = "Player";

        /// <summary>
        /// Builds a body on the shared Humanoid animator. By default the player's model; police occupants (feature/carjack's
        /// Occupant, which now drives every police car) pass the Quaternius officer model and its uniform colours.
        /// </summary>
        public static CharacterAnimator Build(Transform parent, string prefabPath = null, string variant = "Player", Dictionary<string, Color> recolour = null)
        {
            var root = new GameObject("Body");
            root.transform.SetParent(parent, false);
            var body = root.AddComponent<CharacterAnimator>();
            root.AddComponent<CharacterPoseLate>();   // reapplies reach / sill-step after ArmSwing and HoldGun
            body.Variant = variant;

            GameObject prefab = Resources.Load<GameObject>(prefabPath ?? CharacterKit.PlayerPath);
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
            if (recolour != null) colours = recolour;
            Animator anim = CharacterKit.Spawn(prefab, root.transform, variant, colours);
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
                if (anim.gameObject.GetComponent<ReachIK>() == null) anim.gameObject.AddComponent<ReachIK>();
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
            m_reachW = Mathf.MoveTowards(m_reachW, m_reachTarget, dt * PoseBlendPerSec);
            if (m_reachW <= 0.001f && m_reachTarget <= 0.001f) m_reachFromSet = false;
            m_stepIn = Mathf.MoveTowards(m_stepIn, m_stepInTarget, dt * PoseBlendPerSec);
            m_duck = Mathf.MoveTowards(m_duck, m_duckTarget, dt * PoseBlendPerSec);
            m_supW = Mathf.MoveTowards(m_supW, m_supTarget, dt * PoseBlendPerSec);
            m_swW = Mathf.MoveTowards(m_swW, m_swTarget, dt * PoseBlendPerSec);
            m_aim = Mathf.MoveTowards(m_aim, Time.time < m_punchUntil ? 0f : m_aimTarget, dt * 9f);
            m_lift = Mathf.MoveTowards(m_lift, m_liftTarget, dt * 3f);
            m_ride = Mathf.MoveTowards(m_ride, m_rideTarget, dt * 4f);
            m_bump = Mathf.MoveTowards(m_bump, 0f, dt / 0.45f);
            m_diveW = Mathf.MoveTowards(m_diveW, m_swim != null ? 0f : m_diveTarget, dt * 5f);
            m_windW = Mathf.MoveTowards(m_windW, m_windTarget, dt * 3f);
            m_takeW = Mathf.MoveTowards(m_takeW, m_takeTarget, dt * 10f);
            if (m_landHold > 0f) m_landHold -= dt; else m_landW = Mathf.MoveTowards(m_landW, 0f, dt * 2.6f);
            if (m_tumbleRate > 0f) m_tumbleAngle += m_tumbleRate * dt;

            // stride rate follows ground speed, so feet don't skate
            float stridesPerSecond = Mathf.Lerp(1.5f, 2.9f, Mathf.InverseLerp(1f, 9.5f, m_speed));
            m_phase += dt * stridesPerSecond * Mathf.PI * 2f * moving;

            if (Anim == null)
                return;
            // limp under physics: the ragdoll owns the bones and the model root, so nothing here may move them
            if (Limp) return;
            // 0.08 s is the normal locomotion damp. a 0.2 s damp would make sprint/jog starts sluggish
            Anim.SetFloat(CharacterKit.SpeedId, m_speed, 0.08f, dt);
            // a character controller can lose touch with the ground for a frame or two: only a real fall counts
            m_airTime = m_grounded ? 0f : m_airTime + dt;
            bool airborne = m_airTime > 0.2f && m_seatTarget < 0.5f && m_rideTarget < 0.5f;
            Anim.SetBool(CharacterKit.GroundedId, !airborne);
            Anim.SetBool(CharacterKit.SeatedId, m_seatTarget > 0.5f || m_rideTarget > 0.5f);
            m_blockWeight = Mathf.MoveTowards(m_blockWeight, m_block ? 1f : 0f, dt * 10f);
            if (m_tumbleRate > 1f || m_diveW > 0.001f)
            {
                // roll head over heels about the hips (a dive tips the body head first and holds it)
                Quaternion roll = Quaternion.Euler(m_tumbleRate > 1f ? m_tumbleAngle : 72f * m_diveW, 0f, 0f);
                transform.localRotation = roll;
                Vector3 pivot = new Vector3(0f, 1f, 0f);
                transform.localPosition = pivot - roll * pivot;
            }
            else
            {
                if (m_tumbleAngle != 0f) { m_tumbleAngle = 0f; transform.localPosition = new Vector3(0f, transform.localPosition.y, 0f); }
                transform.localRotation = Quaternion.Slerp(transform.localRotation, Quaternion.Euler(m_swimPitch, 0f, 0f), dt * 4f);
            }
            float lift = m_swim != null ? Swimmer.BodyLift(m_swim) : 0f;
            Vector3 lp = transform.localPosition;
            if (m_tumbleRate <= 1f && m_diveW <= 0.001f && (m_swim != null || Mathf.Abs(lp.y) > 0.0001f))
                transform.localPosition = new Vector3(lp.x, Mathf.MoveTowards(lp.y, lift, dt * (m_swim != null ? 0.8f : 3f)), lp.z);
            if (m_swim != null) { Anim.SetLayerWeight(1, 0f); Anim.speed = m_swimSpeed; return; }
            Anim.SetLayerWeight(1, Mathf.Max(m_aim, m_blockWeight) * (1f - m_lift));
            // the blend tree thresholds are the clips' own ground speeds, so between walk and sprint the blend
            // already matches; only past a full sprint does the clip need to play faster
            // (stride matching: the clip plays at body speed over the ground speed its feet really carry, at every speed)
            float clipSpeed = m_speed > CharacterKit.WalkClipSpeed ? m_speed / CharacterKit.ClipGroundSpeed(m_speed) : 1f;
            Anim.speed = m_seatTarget > 0.5f || airborne ? 1f : Mathf.Clamp(clipSpeed, 0.6f, 1.6f);
        }

        void LateUpdate()
        {
            if (Anim == null || !Modelled)
                return;
            ApplyScales();
            if (Limp) { CharacterKit.HoldGun(m_gunMount, m_handR, m_lowerR, transform, m_aim); return; }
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

            ApplyPoses();
            if (m_reachW > 0.001f) ApplyReach();
            if (m_stepIn > 0.001f) ApplyStepIn();
            if (m_duck > 0.001f) ApplyDuck();
            if (m_swW > 0.001f) ApplyOutsideSwing();
            if (m_supW > 0.001f) ApplySupport();
            // the gun stays in the palm; its barrel points along the forearm, or straight ahead when aiming
            ApplyRidePose();
            CharacterKit.HoldGun(m_gunMount, m_handR, m_lowerR, transform, m_aim);
        }

        void ApplyPoses()
        {
            if (m_head == null) m_head = Anim.GetBoneTransform(HumanBodyBones.Head);
            if (m_chest == null) m_chest = Anim.GetBoneTransform(HumanBodyBones.Chest) ?? m_spine;
            if (m_footL == null) m_footL = Anim.GetBoneTransform(HumanBodyBones.LeftFoot);
            if (m_footR == null) m_footR = Anim.GetBoneTransform(HumanBodyBones.RightFoot);
            Transform trunk = m_spine != null ? m_spine : m_chest;
            if (trunk != null)
            {
                float dt = Mathf.Max(Time.deltaTime, 0.0001f);
                Quaternion q = trunk.rotation;
                TrunkTurnRate = Quaternion.Angle(m_lastTrunk, q) / dt;
                m_lastTrunk = q;
            }
            Vector3 fwd = transform.forward, right = transform.right, down = -transform.up, up = transform.up;
            if (m_swim != null) return;

            // a fist drawn back: the trunk coils away from the striking side and the arm cocks, then it is gone as the blow travels
            float cu = (Time.time - m_chamberStart) / m_chamberFor;
            ChamberPose = cu >= 0f && cu < 1f ? Mathf.Sin(cu * Mathf.PI * 0.5f) * (1f - Mathf.Clamp01((cu - 0.7f) / 0.3f) * 0.6f) : 0f;
            if (ChamberPose > 0.001f && trunk != null)
            {
                float cw = ChamberPose * 0.55f * m_chamberPower;
                trunk.rotation = Quaternion.AngleAxis(-m_chamberSide * 26f * cw, up) * trunk.rotation;
                Transform cu1 = m_chamberSide > 0 ? m_upperR : m_upperL, cu2 = m_chamberSide > 0 ? m_lowerR : m_lowerL, ch = m_chamberSide > 0 ? m_handR : m_handL;
                Vector3 side = right * m_chamberSide;
                Point(cu1, cu2, (down * 0.35f - fwd * 0.55f + side * 0.45f).normalized, cw);
                Point(cu2, ch, (up * 0.35f + fwd * 0.4f - side * 0.2f).normalized, cw);
            }

            // knock from a collision: the trunk rocks back, the arms fly out a little
            if (m_bump > 0.001f && trunk != null)
            {
                float k = Mathf.Sin(m_bump * Mathf.PI * 0.5f);
                trunk.rotation = Quaternion.AngleAxis(-18f * k, right) * trunk.rotation;
                if (m_head != null) m_head.rotation = Quaternion.AngleAxis(-8f * k, right) * m_head.rotation;
            }

            // winded: hands on hips, a slight lean, chest heaving (SA: upright, hands at the waist, 3.5-4 s)
            if (m_windW > 0.001f && trunk != null)
            {
                float w = m_windW;
                float heave = Mathf.Sin(Time.time * 7.5f) * 2.2f;
                trunk.rotation = Quaternion.AngleAxis((13f + heave) * w, right) * trunk.rotation;
                if (m_head != null) m_head.rotation = Quaternion.AngleAxis((7f + heave * 0.5f) * w, right) * m_head.rotation;
                foreach (int side in new[] { -1, 1 })
                {
                    Transform upper = side < 0 ? m_upperL : m_upperR, lower = side < 0 ? m_lowerL : m_lowerR, hand = side < 0 ? m_handL : m_handR;
                    Vector3 outward = right * side;
                    Point(upper, lower, (outward * 0.55f + down * 0.8f - fwd * 0.12f).normalized, w);
                    Point(lower, hand, (down * 0.55f - outward * 0.62f + fwd * 0.38f).normalized, w);
                }
                // weight on the legs: knees soft
                Point(m_thighL, m_kneeL, Vector3.Slerp(down, fwd, 0.08f), w * 0.6f);
                Point(m_thighR, m_kneeR, Vector3.Slerp(down, fwd, 0.08f), w * 0.6f);
            }

            // jump takeoff: the near knee up and both arms swinging up
            if (m_takeW > 0.001f)
            {
                float w = m_takeW;
                Point(m_thighR, m_kneeR, Vector3.Slerp(down, fwd, 0.62f), w);
                if (m_footR != null) Point(m_kneeR, m_footR, Vector3.Slerp(down, -fwd, 0.4f), w);
                Point(m_thighL, m_kneeL, Vector3.Slerp(down, -fwd, 0.18f), w * 0.8f);
                Vector3 raise = (up * 0.8f + fwd * 0.5f).normalized;
                Point(m_upperL, m_lowerL, (raise - right * 0.2f).normalized, w);
                Point(m_upperR, m_lowerR, (raise + right * 0.2f).normalized, w);
                Point(m_lowerL, m_handL, raise, w);
                Point(m_lowerR, m_handR, raise, w);
                if (trunk != null) trunk.rotation = Quaternion.AngleAxis(-6f * w, right) * trunk.rotation;
            }

            // landing: knees bent, trunk folded forward, arms out for balance
            if (m_landW > 0.001f && trunk != null)
            {
                float w = m_landW;
                trunk.rotation = Quaternion.AngleAxis(26f * w, right) * trunk.rotation;
                Point(m_thighL, m_kneeL, Vector3.Slerp(down, fwd, 0.62f * w), 1f);
                Point(m_thighR, m_kneeR, Vector3.Slerp(down, fwd, 0.62f * w), 1f);
                if (m_footL != null) Point(m_kneeL, m_footL, Vector3.Slerp(down, -fwd, 0.55f * w), 1f);
                if (m_footR != null) Point(m_kneeR, m_footR, Vector3.Slerp(down, -fwd, 0.55f * w), 1f);
                Point(m_upperL, m_lowerL, (down * 0.4f - right * 0.9f + fwd * 0.2f).normalized, w * 0.7f);
                Point(m_upperR, m_lowerR, (down * 0.4f + right * 0.9f + fwd * 0.2f).normalized, w * 0.7f);
            }

            // dive: arms together overhead, legs straight and together
            if (m_diveW > 0.001f && m_tumbleRate <= 1f)
            {
                float w = m_diveW;
                Vector3 over = (up * 1f + fwd * 0.12f).normalized;
                Point(m_upperL, m_lowerL, (over - right * 0.08f).normalized, w);
                Point(m_upperR, m_lowerR, (over + right * 0.08f).normalized, w);
                Point(m_lowerL, m_handL, over, w); Point(m_lowerR, m_handR, over, w);
                Point(m_thighL, m_kneeL, Vector3.Slerp(down, -fwd, 0.04f), w);
                Point(m_thighR, m_kneeR, Vector3.Slerp(down, -fwd, 0.04f), w);
                if (m_footL != null) Point(m_kneeL, m_footL, Vector3.Slerp(down, -fwd, 0.1f), w);
                if (m_footR != null) Point(m_kneeR, m_footR, Vector3.Slerp(down, -fwd, 0.1f), w);
            }

            // tumble: arms windmill and the legs scissor while the body rolls
            if (m_tumbleRate > 1f)
            {
                float a = m_tumbleAngle * 0.0174533f * 1.4f;
                Vector3 l = (up * Mathf.Sin(a) + fwd * Mathf.Cos(a) - right * 0.5f).normalized;
                Vector3 r = (up * Mathf.Sin(a + 2.4f) + fwd * Mathf.Cos(a + 2.4f) + right * 0.5f).normalized;
                Point(m_upperL, m_lowerL, l, 1f); Point(m_upperR, m_lowerR, r, 1f);
                Point(m_lowerL, m_handL, l, 1f); Point(m_lowerR, m_handR, r, 1f);
                Point(m_thighL, m_kneeL, Vector3.Slerp(down, fwd, 0.55f + 0.3f * Mathf.Sin(a)), 1f);
                Point(m_thighR, m_kneeR, Vector3.Slerp(down, fwd, 0.55f - 0.3f * Mathf.Sin(a)), 1f);
            }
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
    /// Re-applies a handle reach and a sill step after every other LateUpdate (ArmSwing is 200, Weapons 900).
    /// After3 still had a hanging arm (palm 0.41-0.50 m) because something after CharacterAnimator (order 0) posed the arms again.
    /// </summary>
    [DefaultExecutionOrder(20000)]
    public class CharacterPoseLate : MonoBehaviour
    {
        CharacterAnimator m_body;
        void LateUpdate()
        {
            if (m_body == null) m_body = GetComponent<CharacterAnimator>();
            if (m_body == null) return;
            if (m_body.DuckPose > 0.001f) m_body.ApplyDuckNow();
            if (m_body.ReachPose > 0.001f) m_body.ApplyReachNow();
            if (m_body.StepInPose > 0.001f) m_body.ApplyStepInNow();
            if (m_body.SwingPose > 0.001f) m_body.ApplyOutsideSwingNow();
            if (m_body.SupportPose > 0.001f) m_body.ApplySupportNow();
        }
    }

    /// <summary>
    /// Lands a hand on a world target during the Animator's own IK pass (base layer, which already has IK Pass on).
    /// LateUpdate bone.rotation (two-bone / CCD) left the palm 0.42 m short on this humanoid, weight 1 — the feet and
    /// the aim pose already use OnAnimatorIK, so the handle reach does too.
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public class ReachIK : MonoBehaviour
    {
        Animator m_anim;
        void Awake() { m_anim = GetComponent<Animator>(); }

        CharacterAnimator Body()
        {
            if (m_anim == null) return null;
            CharacterAnimator[] found = m_anim.GetComponentsInParent<CharacterAnimator>(true);
            for (int i = 0; i < found.Length; i++)
                if (found[i] != null && found[i].Anim == m_anim) return found[i];
            return found.Length > 0 ? found[0] : null;
        }

        void OnAnimatorIK(int layer)
        {
            if (layer != 0 || m_anim == null || !m_anim.isHuman) return;
            CharacterAnimator body = Body();
            if (body == null) return;
            // ApplyReach now slerps the two-bone solve from the clip pose. A partial
            // SetIKPositionWeight jumped the upper arm 42–60 deg at w≈0.18 (ticket 227),
            // and any Unity IK here would also move the bones before that slerp.
            AvatarIKGoal goal = body.ReachUsesRight ? AvatarIKGoal.RightHand : AvatarIKGoal.LeftHand;
            AvatarIKHint hint = body.ReachUsesRight ? AvatarIKHint.RightElbow : AvatarIKHint.LeftElbow;
            m_anim.SetIKPositionWeight(goal, 0f);
            m_anim.SetIKRotationWeight(goal, 0f);
            m_anim.SetIKHintPositionWeight(hint, 0f);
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
                    // low 90s coupe: long hood, rounded nose, short deck, fastback
                    body = new[]
                    {
                        P(2.18f, 0.14f), P(2.28f, 0.26f), P(2.30f, 0.40f), P(2.22f, 0.52f),
                        P(1.90f, 0.62f), P(0.72f, 0.70f), P(-1.20f, 0.78f), P(-1.92f, 0.76f),
                        P(-2.16f, 0.66f), P(-2.24f, 0.50f), P(-2.22f, 0.32f), P(-2.12f, 0.14f)
                    };
                    cabin = new[]
                    {
                        P(0.70f, 0.68f), P(0.22f, 1.00f), P(-0.10f, 1.10f), P(-0.50f, 1.12f),
                        P(-1.00f, 1.06f), P(-1.48f, 0.80f)
                    };
                    break;
                case CarType.Truck:
                    // 90s pickup: rounded hood and bumper, short cab, square bed
                    body = new[]
                    {
                        P(2.62f, 0.28f), P(2.76f, 0.44f), P(2.78f, 0.70f), P(2.70f, 0.96f),
                        P(2.48f, 1.12f), P(1.28f, 1.20f), P(-0.42f, 1.20f), P(-0.52f, 1.02f),
                        P(-2.58f, 1.02f), P(-2.72f, 0.92f), P(-2.76f, 0.62f), P(-2.64f, 0.28f)
                    };
                    cabin = new[]
                    {
                        P(1.24f, 1.16f), P(0.96f, 1.62f), P(0.55f, 1.78f), P(0.18f, 1.82f),
                        P(-0.22f, 1.80f), P(-0.46f, 1.16f)
                    };
                    break;
                default: // sedan — 90s mid-size: rounded bumpers, soft C-pillar
                    body = new[]
                    {
                        P(2.16f, 0.16f), P(2.28f, 0.28f), P(2.30f, 0.46f), P(2.22f, 0.62f),
                        P(2.04f, 0.76f), P(1.10f, 0.86f), P(0.92f, 0.90f), P(-1.22f, 0.94f),
                        P(-1.92f, 0.90f), P(-2.16f, 0.78f), P(-2.28f, 0.58f), P(-2.30f, 0.36f),
                        P(-2.20f, 0.16f)
                    };
                    cabin = new[]
                    {
                        P(0.96f, 0.88f), P(0.52f, 1.22f), P(0.18f, 1.34f), P(-0.16f, 1.40f),
                        P(-0.70f, 1.38f), P(-1.10f, 1.28f), P(-1.42f, 0.92f)
                    };
                    break;
            }
        }

        /// <summary>A tyre with rounded shoulders, a dished rim, spokes and a brake disc.</summary>
        static void Wheel(Transform parent, float radius, float side)
        {
            int key = Mathf.RoundToInt(radius * 1000f);
            if (!s_wheelMeshes.TryGetValue(key, out Mesh[] m) || m[0] == null || m.Length < 2)
            {
                float R = radius;
                m = new[]
                {
                    MeshBuilder.Lathe("Tyre",
                        new[] { -0.105f, -0.122f, -0.114f, -0.082f, -0.030f, 0.030f, 0.082f, 0.114f, 0.122f, 0.105f },
                        new[] { 0.62f * R, 0.78f * R, 0.93f * R, 0.99f * R, R, R, 0.99f * R, 0.93f * R, 0.78f * R, 0.62f * R },
                        new[] { 0.62f * R, 0.78f * R, 0.93f * R, 0.99f * R, R, R, 0.99f * R, 0.93f * R, 0.78f * R, 0.62f * R }, 28),
                    // dish, barrel and outer lip sitting inside the tyre
                    MeshBuilder.Lathe("Rim",
                        new[] { -0.070f, -0.058f, -0.046f, -0.018f, 0.012f, 0.040f, 0.058f, 0.070f, 0.074f, 0.060f },
                        new[] { 0.58f * R, 0.70f * R, 0.50f * R, 0.46f * R, 0.48f * R, 0.60f * R, 0.70f * R, 0.76f * R, 0.72f * R, 0.56f * R },
                        new[] { 0.58f * R, 0.70f * R, 0.50f * R, 0.46f * R, 0.48f * R, 0.60f * R, 0.70f * R, 0.76f * R, 0.72f * R, 0.56f * R }, 28),
                };
                s_wheelMeshes[key] = m;
            }

            // lathe shapes stand along Y, so they are laid over to face outward along the axle
            Quaternion lay = Quaternion.Euler(0f, 0f, side > 0f ? -90f : 90f);

            MeshBuilder.Part("Tyre", parent, m[0], Prims.Mat(new Color(0.045f, 0.045f, 0.05f), Surface.Rubber), Vector3.zero).transform.localRotation = lay;
            MeshBuilder.Part("Rim", parent, m[1], Prims.Mat(new Color(0.78f, 0.78f, 0.80f), Surface.Paint), Vector3.zero).transform.localRotation = lay;
            // dark well behind the spokes, then a five-spoke alloy and hub cap
            GameObject well = Prims.Make(PrimitiveType.Cylinder, "Wheel Well", parent, new Vector3(side * 0.040f, 0f, 0f),
                new Vector3(radius * 0.96f, 0.018f, radius * 0.96f), new Color(0.08f, 0.08f, 0.09f), false);
            well.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);

            GameObject disc = Prims.Make(PrimitiveType.Cylinder, "Brake Disc", parent, new Vector3(side * 0.030f, 0f, 0f),
                new Vector3(radius * 0.72f, 0.008f, radius * 0.72f), new Color(0.22f, 0.22f, 0.23f), false);
            disc.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);

            GameObject cap = Prims.Make(PrimitiveType.Cylinder, "Hub Cap", parent, new Vector3(side * 0.088f, 0f, 0f),
                new Vector3(radius * 0.34f, 0.014f, radius * 0.34f), Chrome, false, Surface.Paint);
            cap.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);

            for (int i = 0; i < 5; i++)
            {
                GameObject spoke = Prims.Box("Spoke", parent, Vector3.zero, new Vector3(0.016f, radius * 0.46f, radius * 0.14f), Chrome, false, Surface.Paint);
                Quaternion turn = Quaternion.Euler(i * 72f, 0f, 0f);
                spoke.transform.localRotation = turn;
                spoke.transform.localPosition = new Vector3(side * 0.086f, 0f, 0f) + turn * new Vector3(0f, radius * 0.34f, 0f);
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

        static readonly Dictionary<(Color, float, float, Color), Material> s_carMats = new Dictionary<(Color, float, float, Color), Material>();
        static readonly Dictionary<Material, Material> s_texturedMats = new Dictionary<Material, Material>();

        /// <summary>One shared material per look (colour, metal, gloss, glow), so the graphics card can draw cars together.</summary>
        /// <summary>Brightest colour a car surface may have: brighter reads as glowing white in the sun.</summary>
        public const float MaxAlbedo = 0.82f;

        /// <summary>
        /// Car paint: a coloured base under a clear coat. Mostly dielectric, so a red stays red rather than going
        /// dark and mirror-like, and never brighter than <see cref="MaxAlbedo"/>.
        /// </summary>
        public static Material PaintMat(Color paint) => CarMat(paint, 0.28f, 0.95f, Color.black);

        /// <summary>Sets both Built-in and URP smoothness, and turns environment reflections on.</summary>
        static void ApplyCarFinish(Material m, float metallic, float smooth)
        {
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smooth);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            if (m.HasProperty("_SpecularHighlights")) m.SetFloat("_SpecularHighlights", 1f);
            if (m.HasProperty("_EnvironmentReflections")) m.SetFloat("_EnvironmentReflections", 1f);
            if (m.HasProperty("_GlossyReflections")) m.SetFloat("_GlossyReflections", 1f);
            m.EnableKeyword("_SPECULARHIGHLIGHTS_ON");
            m.EnableKeyword("_GLOSSYREFLECTIONS_ON");
            m.EnableKeyword("_ENVIRONMENTREFLECTIONS_ON");
        }

        static Shader CarShader()
        {
            if (UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline != null)
            {
                Shader urp = Shader.Find("Universal Render Pipeline/Lit");
                if (urp != null) return urp;
            }
            return Prims.Mat(Color.white).shader;
        }

        static Material CarMat(Color color, float metallic, float smooth, Color glow)
        {
            // only lamps glow; every other surface is kept below the albedo limit
            if (glow.maxColorComponent <= 0f && color.maxColorComponent > MaxAlbedo)
                color *= MaxAlbedo / color.maxColorComponent;
            var key = (color, metallic, smooth, glow);
            if (s_carMats.TryGetValue(key, out Material m) && m != null)
                return m;
            m = new Material(CarShader()) { name = glow.maxColorComponent > 0f ? "Car Lamp" : "Car Surface", color = color, enableInstancing = true };
            ApplyCarFinish(m, metallic, smooth);
            if (glow.maxColorComponent > 0f && m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", glow);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            s_carMats[key] = m;
            return m;
        }

        static readonly Dictionary<string, Material> s_liveries = new Dictionary<string, Material>();

        /// <summary>
        /// A material wearing one of the vehicle pictures in Resources/Vehicles/Textures (liveries, decals,
        /// printed tyres). The converter names such materials "tex &lt;picture&gt;".
        /// </summary>
        static Material Livery(string key, string n)
        {
            if (s_liveries.TryGetValue(key, out Material m) && m != null)
                return m;
            var tex = Resources.Load<Texture2D>("Vehicles/Textures/" + key);
            if (tex == null)
                return null;
            bool rubber = Has(n, "tyre", "tire"), decal = Has(n, "decal");
            // a touch under white, so a white livery is not blown out in the sun
            m = new Material(Prims.Mat(Color.white).shader) { name = "Car Livery " + key, mainTexture = tex, color = new Color(0.8f, 0.8f, 0.8f) };
            ApplyCarFinish(m, rubber ? 0f : 0.22f, rubber ? 0.3f : 0.88f);
            if (decal && m.HasProperty("_Mode"))
            {
                // stickers: only the printed part shows
                m.SetFloat("_Mode", 1f);
                m.SetFloat("_Cutoff", 0.5f);
                m.EnableKeyword("_ALPHATEST_ON");
                m.SetOverrideTag("RenderType", "TransparentCutout");
                m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
            }
            else
                m.enableInstancing = true;
            s_liveries[key] = m;
            return m;
        }

        static Material s_glass;
        /// <summary>
        /// Lightly tinted car glass you can see the driver through (as in San Andreas), turning mirror-like at a glancing
        /// angle. Null if the shader is missing, and the old opaque glass is used.
        /// </summary>
        public static Material SeeThroughGlass()
        {
            if (s_glass != null) return s_glass;
            Shader shader = Resources.Load<Shader>("Shaders/CarGlass");
            if (shader == null || !shader.isSupported) return null;
            s_glass = new Material(shader) { name = "Car Glass", color = new Color(GlassColor.r, GlassColor.g, GlassColor.b, 0.38f) };
            return s_glass;
        }

        static bool Has(string n, params string[] parts)
        {
            foreach (string p in parts)
                if (n.Contains(p)) return true;
            return false;
        }

        /// <summary>
        /// The game's own version of one of a model's materials, picked by its name: clear-coated paint,
        /// tinted glass, rubber, chrome, and lamps that glow. Painted liveries keep their picture.
        /// </summary>
        static Material CarSurface(Material source, string n)
        {
            Color c = source.HasProperty("_Color") ? source.color : Color.grey;
            // windows first (some models give their glass a texture): see-through, so drivers show
            if (n.StartsWith("windows") || n == "tint" || (Has(n, "glass", "windscreen", "window") && !Has(n, "mirror")))
                return SeeThroughGlass() ?? Prims.Mat(GlassColor, Surface.Glass);
            if (n.StartsWith("tex "))
            {
                Material livery = Livery(source.name.Substring(4).Replace(" (Instance)", "").Trim(), n);
                if (livery != null)
                    return livery;
            }
            if (source.mainTexture != null)
            {
                // liveries, decals and printed tyres keep their texture, with a car-like sheen
                if (!s_texturedMats.TryGetValue(source, out Material copy) || copy == null)
                {
                    copy = new Material(source) { name = source.name + " (car)", enableInstancing = true };
                    bool rubber = Has(n, "tyre", "tire");
                    ApplyCarFinish(copy, rubber ? 0f : 0.22f, rubber ? 0.3f : 0.88f);
                    // the exporter leaves a white glow switched on, which washes the livery out
                    copy.DisableKeyword("_EMISSION");
                    if (copy.HasProperty("_EmissionColor")) copy.SetColor("_EmissionColor", Color.black);
                    copy.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                    s_texturedMats[source] = copy;
                }
                return copy;
            }

            if (n.StartsWith("tires") || Has(n, "tyre", "tire", "rubber"))
                return CarMat(new Color(0.04f, 0.04f, 0.045f), 0f, 0.32f, Color.black);
            if (Has(n, "light_rear", "lamp_red", "lens_red", "rear light", "tail", "brake") || n == "red")
                return CarMat(new Color(0.55f, 0.03f, 0.03f), 0f, 0.92f, new Color(1.6f, 0.05f, 0.04f));
            if (Has(n, "amber"))
                return CarMat(new Color(0.9f, 0.45f, 0.05f), 0f, 0.92f, new Color(0.35f, 0.16f, 0.01f));
            if (Has(n, "bar_blue", "beacon") || n == "blue")
                return CarMat(new Color(0.05f, 0.15f, 0.9f), 0f, 0.9f, new Color(0.05f, 0.15f, 0.8f));
            if (Has(n, "light_front", "projector", "headlight", "bar_white") || n == "lamp" || n.StartsWith("lamp."))
                return CarMat(new Color(0.85f, 0.85f, 0.8f), 0f, 0.9f, new Color(2.2f, 2.1f, 1.8f));
            if (Has(n, "lens", "frosted", "bar_lens"))
                return CarMat(new Color(0.7f, 0.72f, 0.75f), 0.2f, 0.95f, new Color(0.06f, 0.06f, 0.06f));
            if (n.EndsWith("lights"))
                return Prims.Mat(c, Surface.Glass);
            if (Has(n, "chrome", "reflector", "mirror", "alloy", "exhaust", "gold", "rim_machined", "lamp_housing"))
                return CarMat(c, 1f, 0.9f, Color.black);
            if (Has(n, "rim", "brake_disc", "caliper"))
                return CarMat(c, 0.9f, 0.65f, Color.black);
            if (Has(n, "paint", "livery"))
                return CarMat(c, 0.45f, 0.88f, Color.black);
            if (Has(n, "screen", "backlight", "trim_gloss", "carbon"))
                return CarMat(c, 0.1f, 0.85f, Color.black);
            if (Has(n, "trim_matte", "panel_gap", "interior", "leather", "fabric", "belt", "bedliner", "mesh", "grille"))
                return CarMat(c, 0f, 0.25f, Color.black);
            // anything else (plastics, seats, the older low-poly pack): a satin finish, kept under the albedo limit
            return CarMat(c, 0.1f, 0.7f, Color.black);
        }

        /// <summary>Name of the downloaded model used for the last car built, or null if it was built from code.</summary>
        public static string LastModelName { get; private set; }
        /// <summary>The body of the last downloaded model built (wheels hang outside it), or null.</summary>
        public static Transform LastModelRoot { get; private set; }

        /// <summary>
        /// Dresses the car in a downloaded model (CC0 pack by rgsdev, in Resources/Vehicles),
        /// if one is available. Its wheels are separate parts, so they are hung on pivots that
        /// spin and steer; its main body colour is swapped for this car's paint.
        /// </summary>
        /// <summary>
        /// Maps the old low-poly pack names onto the detailed 90s bodies, so a
        /// spawn that still asks for "Sedan" or "Pickup" does not come out boxy.
        /// </summary>
        static string ResolveModel(string name)
        {
            switch (name)
            {
                case "Sedan":        return "Mariner";
                case "Hatchback":    return "Pipsqueak";
                case "Muscle":
                case "Muscle2":      return "Brawler";
                case "Pickup":       return "Bisonte";
                case "Van":          return "Haulmaster";
                case "SUV":          return "Landstrider";
                case "Taxi":         return "PalmCab";
                case "Sports":
                case "Roadster":     return "Kestrel";
                case "PoliceSedan":
                case "PoliceMuscle":
                case "PoliceSports": return "PoliceCruiser";
                case "PoliceSUV":    return "Landstrider";
                case "Ambulance":    return "Lifeline";
                case "Truck":        return "Cargomax";
                default:             return name;
            }
        }

        static bool BuildFromModel(Transform t, CarType type, Color paint, Vector3 size, int variant, string model, bool repaint, out Transform[] spin, out Transform[] steer,
            out float wheelRadius, out Vector3 seat, out Vector3 stand)
        {
            spin = new Transform[0];
            steer = new Transform[0];
            wheelRadius = 0.35f;
            seat = new Vector3(-0.38f, 0f, 0.10f);
            stand = new Vector3(-(size.x * 0.5f + 0.85f), 0.3f, -0.30f);
            LastModelName = null;

            // the 50–60 KB pack meshes (Sedan, Pickup, Muscle, …) read as boxes
            // next to the tevy models; always prefer the rounded 90s bodies
            string[] names = type == CarType.Sports ? new[] { "Kestrel", "Vortex", "Brawler" }
                : type == CarType.Truck ? new[] { "Bisonte", "Haulmaster", "Landstrider" }
                : new[] { "Mariner", "Pipsqueak", "PalmCab", "Cruzado", "MarinerEstate" };
            string name = ResolveModel(ForceModel ?? model ?? names[Mathf.Abs(variant) % names.Length]);

            GameObject prefab = Resources.Load<GameObject>("Vehicles/" + name);
            if (prefab == null)
                return false;

            // the pack's cars are a little oversized; this brings a sedan to about 4.3 m long
            const float scale = 0.87f;
            GameObject body = Object.Instantiate(prefab, t);
            body.name = "Model " + name;
            body.transform.localPosition = Vector3.zero;
            body.transform.localRotation = Quaternion.identity;
            body.transform.localScale = Vector3.one * scale;

            // rider markers (seat, footpegs, grips) are positions only: drop their tiny cubes
            foreach (Transform m in body.GetComponentsInChildren<Transform>(true))
            {
                if (!m.name.StartsWith("anchor ")) continue;
                Object.DestroyImmediate(m.GetComponent<MeshRenderer>());
                Object.DestroyImmediate(m.GetComponent<MeshFilter>());
            }

            var wheels = new List<Transform>();
            foreach (Transform child in body.transform)
                if (child.name.ToLowerInvariant().Contains("wheel") && !child.name.StartsWith("anchor ") && !child.name.ToLowerInvariant().Contains("steering"))
                    wheels.Add(child);
            // a motorbike's wheels are part of its single mesh, so it alone may have none
            bool twoWheeler = name == "Hornet" || name == "Nomad";
            if (wheels.Count == 0 && !twoWheeler)
            {
                Object.Destroy(body);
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

            // our own paint, glass, rubber, chrome and lamps, read from the model's material names, so the
            // car matches the rest of the game and can be resprayed
            repaint = repaint && name != "Taxi" && name != "PalmCab";
            foreach (MeshRenderer r in t.GetComponentsInChildren<MeshRenderer>())
            {
                Material[] mats = r.sharedMaterials;
                bool painted = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null)
                        continue;
                    string n = mats[i].name.ToLowerInvariant().Replace(" (instance)", "");
                    bool paintSlot = n.StartsWith("body paint") || (n.StartsWith("body ") && n != "body black" && n != "body white");
                    if (repaint && paintSlot && (!painted || n.StartsWith("body paint")))
                    {
                        mats[i] = PaintMat(paint);
                        painted = true;
                    }
                    else
                        mats[i] = CarSurface(mats[i], n);
                }
                r.sharedMaterials = mats;
            }

            spin = spinList.ToArray();
            steer = steerList.ToArray();
            LastModelName = name;
            LastModelRoot = body.transform;
            return true;
        }

        /// <summary>
        /// Adds the visible parts of a car under <paramref name="t"/>. Returns the four wheel
        /// pivots to spin, the two front pivots to steer, and the driver's door hinge.
        /// A tank has none of these.
        /// </summary>
        public static void Build(Transform t, CarType type, Color paint, Vector3 size, out Transform[] spin, out Transform[] steer,
            out float wheelRadius, out Transform driverDoor, out Vector3 seat, out Vector3 stand, int variant = 0, string model = null, bool repaint = true)
        {
            LastModelRoot = null;
            if (type != CarType.Tank && BuildFromModel(t, type, paint, size, variant, model, repaint, out spin, out steer, out wheelRadius, out seat, out stand))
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
