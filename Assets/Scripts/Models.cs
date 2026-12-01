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
    /// The player's body: a jointed figure with shaped torso, limbs, head and clothes, moved by
    /// a walk and run cycle driven from how fast the player is actually going.
    /// </summary>
    public class CharacterAnimator : MonoBehaviour
    {
        Transform m_hips, m_chest, m_head;
        Transform m_thighL, m_thighR, m_shinL, m_shinR, m_footL, m_footR;
        Transform m_armL, m_armR, m_foreL, m_foreR;

        float m_phase, m_blend, m_air, m_seat, m_seatTarget;

        /// <summary>0 = standing, 1 = sitting in a car seat. The body eases between the two.</summary>
        public void SetSeated(float amount) { m_seatTarget = Mathf.Clamp01(amount); }
        public float Seated => m_seat;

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

        // ---- rider contact: hips on the seat, feet on the pedals or pegs, hands on the grips ----
        Transform m_tSeat, m_tFootL, m_tFootR, m_tGripL, m_tGripR;
        Vector3 m_ikLegL, m_ikLegR, m_ikArmL, m_ikArmR;
        bool m_ikSeeded, m_chestLeanSet;
        float m_chestLean;
        /// <summary>Hip joint above the seat surface, ankle above a pedal or peg, and palm below the elbow.</summary>
        public const float HipClearance = 0.10f, AnkleHeight = 0.09f, PalmDrop = 0.33f;
        /// <summary>After the last pose: how far each contact missed its target, in metres.</summary>
        public float FootErrorL { get; private set; }
        public float FootErrorR { get; private set; }
        public float HandErrorL { get; private set; }
        public float HandErrorR { get; private set; }
        public Transform Hips => m_hips;
        public Transform HeadJoint => m_head;
        public Transform FootL => m_footL;
        public Transform FootR => m_footR;
        public Vector3 PalmL => m_foreL.TransformPoint(0f, -PalmDrop, 0f);
        public Vector3 PalmR => m_foreR.TransformPoint(0f, -PalmDrop, 0f);
        public Vector3 ElbowL => m_foreL.position;
        /// <summary>What the hug aim worked out last frame (for the smoke check's detail line).</summary>
        public string HugDebug { get; private set; }
        public Vector3 ElbowR => m_foreR.position;

        /// <summary>Where the rider's body meets the vehicle; null clears them (off the bike).</summary>
        public void SetRideTargets(Transform seat, Transform footL, Transform footR, Transform gripL, Transform gripR)
        {
            if (seat != m_tSeat) { m_ikSeeded = false; m_chestLeanSet = false; }
            m_tSeat = seat; m_tFootL = footL; m_tFootR = footR; m_tGripL = gripL; m_tGripR = gripR;
            m_tBack = null; m_tRoof = null; m_driveScale = 1f;
        }

        // ---- behind the wheel of a car: seat back (recline) and roof lining too, and a body scaled to the cab ----
        Transform m_tBack, m_tRoof;
        float m_driveScale = 1f;
        /// <summary>Hip joint above the feet when sitting in the seated pose; the top of the head above the head joint.</summary>
        public const float SeatedHipHeight = HipHeight - 0.42f, HeadTop = 0.262f;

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
        public Vector3 HeadTopPosition => m_head.TransformPoint(0f, HeadTop, 0f);
        /// <summary>Last pose: how far the roof lining is above the top of the head along the car's up (metres; -1 = no roof marker).</summary>
        public float ContactHeadClear { get; private set; } = -1f;
        /// <summary>Last pose: how far the back leans back from upright, degrees.</summary>
        public float ContactRecline { get; private set; }

        static float Signed(float a) => a > 180f ? a - 360f : a;

        /// <summary>
        /// Two-joint reach by coordinate descent on (swing, splay, bend): robust to the rig's axis conventions,
        /// and cheap enough for the one rider on screen. Returns how far the end point still misses.
        /// </summary>
        static float Reach(Transform upper, Transform lower, System.Func<Vector3> end, Vector3 target, ref Vector3 p, Vector3 lo, Vector3 hi)
        {
            void Apply(Vector3 q) { upper.localRotation = Quaternion.Euler(q.x, 0f, q.y); lower.localRotation = Quaternion.Euler(q.z, 0f, 0f); }
            Apply(p);
            float best = (end() - target).sqrMagnitude;
            float step = 12f;
            for (int it = 0; it < 60 && step > 0.1f && best > 1e-6f; it++)
            {
                bool improved = false;
                for (int k = 0; k < 3; k++)
                {
                    for (int dir = -1; dir <= 1; dir += 2)
                    {
                        Vector3 q = p;
                        q[k] = Mathf.Clamp(q[k] + dir * step, lo[k], hi[k]);
                        Apply(q);
                        float e = (end() - target).sqrMagnitude;
                        if (e < best) { best = e; p = q; improved = true; break; }
                    }
                }
                if (!improved) step *= 0.5f;
            }
            Apply(p);
            return Mathf.Sqrt(best);
        }

        // where the sole touches a pedal or peg, in the foot's own space: under the arch with the foot flat,
        // or the ball of the foot when the toes point down to reach a pedal at the bottom of its turn
        static readonly Vector3 ArchContact = new Vector3(0f, -AnkleHeight, 0f), BallContact = new Vector3(0f, -0.075f, 0.12f);
        Vector3 m_contactL = ArchContact, m_contactR = ArchContact;

        /// <summary>Puts a sole on a pedal or peg: flat foot if the leg reaches, else toes pointed down (as a cyclist does).</summary>
        static float SolveFoot(Transform thigh, Transform shin, Transform foot, Vector3 pedal, Quaternion flat, ref Vector3 ik, ref Vector3 contact, Vector3 lo, Vector3 hi)
        {
            Vector3 start = ik;
            float err = Reach(thigh, shin, () => foot.position, pedal - flat * ArchContact, ref ik, lo, hi);
            foot.rotation = flat;
            contact = ArchContact;
            if (err <= 0.012f) return err;
            Vector3 bestIk = ik; float bestErr = err, bestPitch = 0f;
            for (float pitch = 10f; pitch <= 70f; pitch += 10f)
            {
                Quaternion r = flat * Quaternion.Euler(pitch, 0f, 0f);
                Vector3 p = start;
                float e = Reach(thigh, shin, () => foot.position, pedal - r * BallContact, ref p, lo, hi);
                if (e < bestErr - 0.002f) { bestErr = e; bestIk = p; bestPitch = pitch; }
                if (e <= 0.01f) break;
            }
            ik = bestIk;
            thigh.localRotation = Quaternion.Euler(ik.x, 0f, ik.y); shin.localRotation = Quaternion.Euler(ik.z, 0f, 0f);
            foot.rotation = flat * Quaternion.Euler(bestPitch, 0f, 0f);
            if (bestPitch > 0f) contact = BallContact;
            return bestErr;
        }

        void LateUpdate() => ApplyRidePose();

        /// <summary>
        /// Seats the rider: hips on the seat, feet on the pedals or pegs, hands on the grips. Runs every LateUpdate,
        /// after the vehicle has moved; call it directly before drawing a picture outside the normal frame.
        /// </summary>
        public void ApplyRidePose()
        {
            if (m_tSeat == null && transform.localScale != Vector3.one)
                transform.localScale = Vector3.one;
            if (m_tSeat == null || m_ride < 0.5f)
            {
                if (m_rideTarget <= 0f && (transform.localPosition != Vector3.zero || transform.localRotation != Quaternion.identity))
                    transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                FootErrorL = FootErrorR = HandErrorL = HandErrorR = 0f;
                return;
            }
            Vector3 up = m_tSeat.parent != null ? m_tSeat.parent.up : Vector3.up;
            // sit square to the vehicle as it is drawn this frame (it leans after the player has moved)
            if (m_tSeat.parent != null) transform.rotation = m_tSeat.parent.rotation;
            // hips onto the saddle: move the whole body, so legs and arms then only have to reach
            bool wheel = m_tBack != null;
            float hipClear = HipClearance * (wheel ? m_driveScale : 1f);
            if (wheel)
            {
                // a car seat: the body at the cab's scale, the spine along the seat back, eyes level on the road
                transform.localScale = Vector3.one * m_driveScale;
                Quaternion frame = m_tSeat.parent != null ? m_tSeat.parent.rotation : Quaternion.identity;
                Vector3 d = Quaternion.Inverse(frame) * (m_tBack.position - m_tSeat.position);
                float recline = Mathf.Atan2(-d.z, Mathf.Max(0.01f, d.y)) * Mathf.Rad2Deg;
                ContactRecline = recline;
                m_hips.localRotation = Quaternion.Euler(-recline, 0f, 0f);
                m_chest.localRotation = Quaternion.identity;
                m_head.localRotation = Quaternion.Euler(recline * 0.7f, 0f, 0f);
            }
            transform.position += m_tSeat.position + up * hipClear - m_hips.position;

            if (!m_ikSeeded)
            {
                m_ikLegL = new Vector3(Signed(m_thighL.localEulerAngles.x), 0f, Signed(m_shinL.localEulerAngles.x));
                m_ikLegR = new Vector3(Signed(m_thighR.localEulerAngles.x), 0f, Signed(m_shinR.localEulerAngles.x));
                m_ikArmL = new Vector3(-50f, -10f, -30f);
                m_ikArmR = new Vector3(-50f, 10f, -30f);
                m_ikSeeded = true;
            }
            var legLo = new Vector3(-150f, -45f, 0f); var legHi = new Vector3(70f, 45f, 165f);
            var armLo = new Vector3(-175f, -90f, -165f); var armHi = new Vector3(70f, 90f, 5f);
            Quaternion flat = Quaternion.LookRotation(Vector3.ProjectOnPlane(transform.forward, up), up);
            if (m_tFootL != null) FootErrorL = SolveFoot(m_thighL, m_shinL, m_footL, m_tFootL.position, flat, ref m_ikLegL, ref m_contactL, legLo, legHi);
            if (m_tFootR != null) FootErrorR = SolveFoot(m_thighR, m_shinR, m_footR, m_tFootR.position, flat, ref m_ikLegR, ref m_contactR, legLo, legHi);
            // lean the chest over the bars until both grips are within a comfortable arm's reach
            if (m_tGripL != null && m_tGripR != null && !wheel)
            {
                Quaternion chest0 = m_chest.localRotation;
                float reach = 0.56f, bestA = 0f, bestD = float.MaxValue;
                for (float a = -10f; a <= 80f; a += 2.5f)
                {
                    m_chest.localRotation = Quaternion.Euler(a, 0f, 0f);
                    float d = Mathf.Max(Vector3.Distance(m_armL.position, m_tGripL.position), Vector3.Distance(m_armR.position, m_tGripR.position));
                    // prefer the most upright posture that reaches; otherwise get as close as possible
                    float score = d <= reach ? Mathf.Abs(a) * 0.001f : 10f + d;
                    if (score < bestD) { bestD = score; bestA = a; }
                }
                m_chestLean = Mathf.Lerp(m_chestLean, bestA, m_chestLeanSet ? 0.35f : 1f);
                m_chestLeanSet = true;
                m_chest.localRotation = Quaternion.Euler(m_chestLean, 0f, 0f);
            }
            if (m_tGripL != null) HandErrorL = Reach(m_armL, m_foreL, () => PalmL, m_tGripL.position, ref m_ikArmL, armLo, armHi);
            if (m_tGripR != null) HandErrorR = Reach(m_armR, m_foreR, () => PalmR, m_tGripR.position, ref m_ikArmR, armLo, armHi);

            // measured on the final, drawn pose (independent of the solver's own bookkeeping)
            ContactTilt = Vector3.Angle(transform.up, up);
            ContactHip = Vector3.Distance(m_hips.position, m_tSeat.position + up * hipClear);
            ContactHeadClear = m_tRoof != null ? Vector3.Dot(m_tRoof.position - HeadTopPosition, up) : -1f;
            ContactFoot = m_tFootL == null ? -1f : Mathf.Max(Vector3.Distance(m_footL.TransformPoint(m_contactL), m_tFootL.position),
                m_tFootR == null ? 0f : Vector3.Distance(m_footR.TransformPoint(m_contactR), m_tFootR.position));
            ContactHand = m_tGripL == null ? -1f : Mathf.Max(Vector3.Distance(PalmL, m_tGripL.position),
                m_tGripR == null ? 0f : Vector3.Distance(PalmR, m_tGripR.position));
            ContactFrame = Time.frameCount;
        }
        /// <summary>How far the drawn hips, feet and palms are from the seat, pegs and grips this frame (metres; -1 = no marker).</summary>
        public float ContactHip { get; private set; }
        /// <summary>Degrees between the rider's upright and the vehicle's this frame (they lean together).</summary>
        public float ContactTilt { get; private set; }
        public float ContactFoot { get; private set; } = -1f;
        public float ContactHand { get; private set; } = -1f;
        public int ContactFrame { get; private set; } = -1;
        /// <summary>The left thigh's swing right now, degrees (lets a test see the legs pedal).</summary>
        public float LeftThighAngle { get; private set; }
        float m_speed;
        bool m_grounded = true;

        const float HipHeight = 0.95f;

        static Mesh s_pelvis, s_torso, s_neck, s_head, s_hair, s_upperArm, s_forearm, s_hand, s_thigh, s_shin, s_shoe, s_sole;

        static void EnsureMeshes()
        {
            if (s_torso != null)
                return;

            s_pelvis = MeshBuilder.Lathe("Pelvis", new[] { -0.10f, -0.04f, 0.04f, 0.12f, 0.17f },
                new[] { 0.10f, 0.165f, 0.172f, 0.160f, 0.150f }, new[] { 0.07f, 0.115f, 0.118f, 0.108f, 0.100f });
            s_torso = MeshBuilder.Lathe("Torso", new[] { 0.14f, 0.22f, 0.34f, 0.46f, 0.55f, 0.60f, 0.63f },
                new[] { 0.150f, 0.146f, 0.170f, 0.190f, 0.200f, 0.150f, 0.060f },
                new[] { 0.100f, 0.098f, 0.118f, 0.125f, 0.112f, 0.090f, 0.055f }, 14);
            s_neck = MeshBuilder.Lathe("Neck", new[] { 0f, 0.05f, 0.10f }, new[] { 0.055f, 0.048f, 0.050f }, new[] { 0.055f, 0.050f, 0.052f }, 10);
            s_head = MeshBuilder.Lathe("Head", new[] { 0f, 0.02f, 0.06f, 0.11f, 0.16f, 0.20f, 0.235f, 0.25f },
                new[] { 0.020f, 0.050f, 0.074f, 0.086f, 0.090f, 0.080f, 0.050f, 0.004f },
                new[] { 0.024f, 0.062f, 0.090f, 0.102f, 0.106f, 0.095f, 0.060f, 0.004f }, 14);
            s_hair = MeshBuilder.Lathe("Hair", new[] { 0.135f, 0.17f, 0.21f, 0.245f, 0.262f },
                new[] { 0.094f, 0.096f, 0.086f, 0.055f, 0.004f }, new[] { 0.110f, 0.112f, 0.101f, 0.066f, 0.004f }, 14);

            // limbs hang down from their joint
            s_upperArm = MeshBuilder.Lathe("Upper Arm", new[] { 0.03f, 0f, -0.10f, -0.22f, -0.31f },
                new[] { 0.030f, 0.054f, 0.052f, 0.044f, 0.038f }, new[] { 0.030f, 0.056f, 0.054f, 0.045f, 0.038f }, 10);
            s_forearm = MeshBuilder.Lathe("Forearm", new[] { 0.02f, -0.02f, -0.10f, -0.20f, -0.27f },
                new[] { 0.034f, 0.042f, 0.041f, 0.032f, 0.027f }, new[] { 0.034f, 0.042f, 0.040f, 0.030f, 0.024f }, 10);
            s_hand = MeshBuilder.Lathe("Hand", new[] { 0.01f, -0.02f, -0.07f, -0.11f, -0.13f },
                new[] { 0.020f, 0.034f, 0.040f, 0.030f, 0.004f }, new[] { 0.012f, 0.018f, 0.020f, 0.016f, 0.004f }, 8);
            s_thigh = MeshBuilder.Lathe("Thigh", new[] { 0.05f, 0f, -0.12f, -0.30f, -0.45f },
                new[] { 0.060f, 0.088f, 0.086f, 0.070f, 0.058f }, new[] { 0.070f, 0.094f, 0.092f, 0.074f, 0.060f }, 10);
            s_shin = MeshBuilder.Lathe("Shin", new[] { 0.03f, -0.03f, -0.14f, -0.32f, -0.44f },
                new[] { 0.050f, 0.060f, 0.058f, 0.044f, 0.046f }, new[] { 0.052f, 0.062f, 0.064f, 0.046f, 0.048f }, 10);

            // shoe: a rounded wedge, longer toward the toe
            s_shoe = MeshBuilder.Lathe("Shoe", new[] { -0.075f, -0.05f, 0f, 0.03f },
                new[] { 0.050f, 0.054f, 0.052f, 0.040f }, new[] { 0.120f, 0.128f, 0.105f, 0.060f }, 10);
            s_sole = MeshBuilder.Lathe("Sole", new[] { -0.095f, -0.075f, -0.070f },
                new[] { 0.050f, 0.056f, 0.052f }, new[] { 0.126f, 0.132f, 0.124f }, 10);
        }

        static Transform Joint(string name, Transform parent, Vector3 localPos)
        {
            Transform joint = new GameObject(name).transform;
            joint.SetParent(parent, false);
            joint.localPosition = localPos;
            return joint;
        }

        // ---------- body made in Blender (Assets/Resources/Models/Character.fbx) ----------

        readonly Dictionary<Transform, Vector3> m_baseScale = new Dictionary<Transform, Vector3>();
        Transform m_torsoVis, m_bellyVis, m_pelvisVis;
        readonly Transform[] m_upperVis = new Transform[2], m_lowerVis = new Transform[2], m_thighVis = new Transform[2], m_shinVis = new Transform[2];
        float m_muscle, m_fat, m_lift, m_liftTarget, m_rep;

        struct Slot { public Renderer renderer; public int index; public string key; }
        readonly List<Slot> m_slots = new List<Slot>();
        readonly Transform[] m_hair = new Transform[5];
        Transform m_beard;

        public static readonly string[] HairNames = { "Short", "Afro", "Mohawk", "Flat top", "Long", "Bald" };
        static readonly string[] HairParts = { "Hair", "HairAfro", "HairMohawk", "HairFlat", "HairLong" };
        public int HairStyle { get; private set; }
        public bool HasBeard { get; private set; }
        public int HairStylesAvailable { get; private set; }

        /// <summary>Picks a haircut (an index into HairNames) and whether to wear a beard.</summary>
        public void SetHair(int style, bool beard)
        {
            HairStyle = Mathf.Clamp(style, 0, HairNames.Length - 1);
            HasBeard = beard;
            for (int i = 0; i < m_hair.Length; i++)
            {
                if (m_hair[i] != null)
                    m_hair[i].gameObject.SetActive(i == HairStyle);
            }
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

        /// <summary>True when the body is the sculpted Blender model rather than the simple built-in one.</summary>
        public bool Modelled { get; private set; }
        public float Muscle => m_muscle;
        public float Fat => m_fat;
        /// <summary>How wide the upper arms and the belly currently are, for tests.</summary>
        public float ArmWidth => m_upperVis[0] != null ? Mathf.Abs(m_upperVis[0].localScale.x) : 1f;
        public float BellyDepth => m_bellyVis != null ? m_bellyVis.localScale.z : 0f;

        float m_aim, m_aimTarget;
        /// <summary>The right forearm, where a gun is held.</summary>
        public Transform RightHand => m_foreR;
        /// <summary>1 = right arm raised to aim a gun.</summary>
        public void SetAim(float amount) { m_aimTarget = Mathf.Clamp01(amount); }
        float m_hug, m_hugTarget;
        /// <summary>Arms round someone in front (a hug or a kiss): upper arms forward and in, forearms wrapped.</summary>
        public void SetHug(float amount) { m_hugTarget = Mathf.Clamp01(amount); if (amount <= 0f) m_hugPartner = null; }
        /// <summary>Hug someone: both arms go round their back (they face the player).</summary>
        public void SetHug(float amount, Transform partner) { m_hugTarget = Mathf.Clamp01(amount); m_hugPartner = amount > 0f ? partner : null; }
        Transform m_hugPartner;
        /// <summary>Where the hands meet behind the partner's back (chest height on them).</summary>
        public Vector3 HugBackPoint => m_hugPartner != null ? HugTorso(m_hugPartner, 0.5f) - m_hugPartner.forward * 0.19f : Vector3.zero;
        /// <summary>A point on the partner's spine line, at a fraction of the way from her hips (0) to her shoulders (1), read off her own bones.</summary>
        public static Vector3 HugTorso(Transform partner, float up)
        {
            Pedestrian p = partner.GetComponent<Pedestrian>();
            Transform hips = p != null ? p.Bone("Hips") : null, la = p != null ? p.Bone("LeftArm") : null, ra = p != null ? p.Bone("RightArm") : null;
            if (hips == null || la == null || ra == null)
                return partner.position + Vector3.up * HugChest(partner);
            Vector3 shoulders = (la.position + ra.position) * 0.5f;
            Vector3 c = Vector3.Lerp(hips.position, shoulders, 0.5f);
            return new Vector3(c.x, Mathf.Lerp(hips.position.y, shoulders.y, up), c.z);
        }
        /// <summary>Farthest of the two hands from the partner's back, in metres (for tests).</summary>
        public float HugHandsReach => m_hugPartner == null ? 99f : Mathf.Max(Vector3.Distance(PalmL, HugBackPoint + transform.right * -0.07f), Vector3.Distance(PalmR, HugBackPoint + transform.right * 0.07f));
        static float HugChest(Transform partner)
        {
            Pedestrian p = partner.GetComponent<Pedestrian>();
            float h = p != null && p.targetHeight > 0f ? p.targetHeight : 1.7f;
            return h * 0.70f;
        }
        public float Hugging => m_hug;
        float m_lie, m_lieTarget, m_lieRep;
        /// <summary>Lying on a bench on the back, knees bent, feet on the floor; rep 0 = bar at the chest, 1 = arms locked out.</summary>
        public void SetLie(float amount, float rep) { m_lieTarget = Mathf.Clamp01(amount); m_lieRep = Mathf.Clamp01(rep); }
        public float Lying => m_lie;
        /// <summary>Hip height above the feet while lying on the bench (the bench top is about half a metre).</summary>
        public const float BenchHipHeight = 0.62f;

        /// <summary>Turns a joint so its child (or a point it carries) lines up with a target.</summary>
        static void AimJoint(Transform joint, Vector3 childPoint, Vector3 target)
        {
            Vector3 now = childPoint - joint.position, want = target - joint.position;
            if (now.sqrMagnitude < 1e-6f || want.sqrMagnitude < 1e-6f) return;
            joint.rotation = Quaternion.FromToRotation(now, want) * joint.rotation;
        }

        /// <summary>Holding a barbell: amount 0..1 raises the arms, rep 0..1 curls them.</summary>
        public void SetLift(float amount, float rep) { m_liftTarget = Mathf.Clamp01(amount); m_rep = Mathf.Clamp01(rep); m_press = false; }
        /// <summary>Overhead press on the bench (seated): dumbbells from the shoulders to straight up with each rep.</summary>
        public void SetPress(float amount, float rep) { m_liftTarget = Mathf.Clamp01(amount); m_rep = Mathf.Clamp01(rep); m_press = true; }
        public bool Pressing => m_press && m_lift > 0.5f;
        bool m_press;

        Transform Visual(Transform source, string name, Transform parent, Vector3 pos, bool mirror, bool copy,
            Quaternion fix, float scale, Dictionary<string, Material> materials)
        {
            Transform child = source.Find(name);
            if (child == null)
                return null;

            Transform holder = new GameObject(name).transform;
            holder.SetParent(parent, false);
            holder.localPosition = pos;
            holder.localRotation = fix;
            holder.localScale = new Vector3(mirror ? -scale : scale, scale, scale);
            m_baseScale[holder] = holder.localScale;

            Transform part = copy ? Instantiate(child) : child;
            part.SetParent(holder, false);
            part.localPosition = Vector3.zero;

            foreach (Renderer r in part.GetComponentsInChildren<Renderer>())
            {
                Material[] mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    string key = mats[i] != null ? mats[i].name.ToLowerInvariant() : "";
                    foreach (var pair in materials)
                    {
                        if (key.StartsWith(pair.Key)) { mats[i] = pair.Value; m_slots.Add(new Slot { renderer = r, index = i, key = pair.Key }); break; }
                    }
                }
                r.sharedMaterials = mats;
            }
            return holder;
        }

        void Grow(Transform holder, float x, float y, float z)
        {
            if (holder == null || !m_baseScale.TryGetValue(holder, out Vector3 b))
                return;
            holder.localScale = new Vector3(b.x * x, b.y * y, b.z * z);
        }

        /// <summary>Reshapes the body: muscle and fat both run from 0 to 1.</summary>
        public void SetBuild(float muscle, float fat)
        {
            m_muscle = Mathf.Clamp01(muscle);
            m_fat = Mathf.Clamp01(fat);
            if (!Modelled)
                return;

            float m = m_muscle, f = m_fat;
            // max muscle is San Andreas's built CJ: the smooth "Muscle" shape on the torso and limbs (capped delts,
            // peaked biceps, pecs, lats, traps, quads) does the sculpting; a light overall scale adds the frame
            SetMuscleShape(m);
            float chest = 1f + 0.16f * m + 0.14f * f;
            Grow(m_torsoVis, chest, 1f + 0.03f * m, 1f + 0.10f * m + 0.22f * f);
            Grow(m_bellyVis, 0.95f + 0.30f * f, 1f, 0.55f + 1.15f * f);
            Grow(m_pelvisVis, 1f + 0.04f * m + 0.18f * f, 1f, 1f + 0.25f * f);
            for (int i = 0; i < 2; i++)
            {
                float arm = 1f + 0.30f * m + 0.22f * f, fore = 1f + 0.22f * m + 0.15f * f;
                float thigh = 1f + 0.12f * m + 0.24f * f, shin = 1f + 0.06f * m + 0.12f * f;
                Grow(m_upperVis[i], arm, 1f, arm);
                Grow(m_lowerVis[i], fore, 1f, fore);
                Grow(m_thighVis[i], thigh, 1f, thigh);
                Grow(m_shinVis[i], shin, 1f, shin);
            }
            m_armL.localPosition = new Vector3(-0.225f * chest - 0.03f * m, 0.545f, 0f);
            m_armR.localPosition = new Vector3(0.225f * chest + 0.03f * m, 0.545f, 0f);
            m_thighL.localPosition = new Vector3(-0.092f * (1f + 0.2f * f), -0.02f, 0f);
            m_thighR.localPosition = new Vector3(0.092f * (1f + 0.2f * f), -0.02f, 0f);
        }

        readonly List<(SkinnedMeshRenderer r, int index)> m_muscleShapes = new List<(SkinnedMeshRenderer, int)>();
        bool m_muscleShapesFound;
        /// <summary>How many body parts carry the smooth muscle shape (torso, both upper arms, forearms, thighs, shins).</summary>
        public int MuscleShapeParts { get { FindMuscleShapes(); return m_muscleShapes.Count; } }
        public float MuscleShapeWeight { get; private set; }

        void FindMuscleShapes()
        {
            if (m_muscleShapesFound) return;
            m_muscleShapesFound = true;
            foreach (SkinnedMeshRenderer r in GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                int i = r.sharedMesh != null ? r.sharedMesh.GetBlendShapeIndex("Muscle") : -1;
                if (i >= 0) m_muscleShapes.Add((r, i));
            }
        }

        void SetMuscleShape(float m)
        {
            FindMuscleShapes();
            MuscleShapeWeight = 100f * m;
            foreach (var (r, i) in m_muscleShapes)
                if (r != null) r.SetBlendShapeWeight(i, MuscleShapeWeight);
        }

        public static CharacterAnimator Build(Transform parent)
        {
            var materials = new Dictionary<string, Material>
            {
                { "skin", Prims.Mat(new Color(0.50f, 0.36f, 0.27f)) },
                { "shirt", Prims.Mat(new Color(0.93f, 0.93f, 0.91f)) },
                { "jeans", Prims.Mat(new Color(0.19f, 0.27f, 0.45f)) },
                { "shoe", Prims.Mat(new Color(0.92f, 0.92f, 0.90f)) },
                { "dark", Prims.Mat(new Color(0.07f, 0.06f, 0.05f)) },
                { "hair", Prims.Mat(new Color(0.07f, 0.06f, 0.05f)) },
                { "eyewhite", Prims.Mat(new Color(0.95f, 0.95f, 0.93f)) },
                { "lips", Prims.Mat(new Color(0.42f, 0.25f, 0.21f)) },
                { "belt", Prims.Mat(new Color(0.10f, 0.08f, 0.06f)) },
            };
            Material skin = materials["skin"], shirt = materials["shirt"], jeans = materials["jeans"], shoe = materials["shoe"], dark = materials["dark"];

            var root = new GameObject("Body");
            root.transform.SetParent(parent, false);
            var anim = root.AddComponent<CharacterAnimator>();

            // the sculpted body, if it has been exported from Blender
            GameObject prefab = Resources.Load<GameObject>("Models/Character");
            Transform source = null;
            Quaternion fix = Quaternion.identity;
            float scale = 1f;
            if (prefab != null)
            {
                source = Instantiate(prefab).transform;
                source.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                Transform thighProbe = source.Find("Thigh"), shoeProbe = source.Find("Shoe");
                Renderer tr = thighProbe != null ? thighProbe.GetComponentInChildren<Renderer>() : null;
                Renderer sr = shoeProbe != null ? shoeProbe.GetComponentInChildren<Renderer>() : null;
                if (tr == null || sr == null || source.Find("Torso") == null || source.Find("Head") == null)
                {
                    Destroy(source.gameObject);
                    source = null;
                }
                else
                {
                    scale = 0.546f / Mathf.Max(0.0001f, tr.bounds.size.y);
                    if (scale > 0.9f && scale < 1.1f) scale = 1f;
                    if (sr.bounds.center.z < 0f) fix = Quaternion.Euler(0f, 180f, 0f);   // toes must point forward
                    Debug.Log($"CHARACTER model: thigh height={tr.bounds.size.y:F3} shoe centre z={sr.bounds.center.z:F3} scale={scale:F2}");
                }
            }
            bool modelled = source != null;
            anim.Modelled = modelled;
            if (!modelled)
                EnsureMeshes();

            anim.m_hips = Joint("Hips", root.transform, new Vector3(0f, HipHeight, 0f));
            anim.m_chest = Joint("Chest", anim.m_hips, Vector3.zero);
            anim.m_head = Joint("Head", anim.m_chest, new Vector3(0f, modelled ? 0.635f : 0.68f, 0.01f));

            if (modelled)
            {
                anim.m_pelvisVis = anim.Visual(source, "Pelvis", anim.m_hips, Vector3.zero, false, false, fix, scale, materials);
                anim.m_torsoVis = anim.Visual(source, "Torso", anim.m_chest, Vector3.zero, false, false, fix, scale, materials);
                anim.m_bellyVis = anim.Visual(source, "Belly", anim.m_chest, Vector3.zero, false, false, fix, scale, materials);
                foreach (string face in new[] { "Head", "EyeWhite", "EyeDark", "Lips" })
                    anim.Visual(source, face, anim.m_head, Vector3.zero, false, false, fix, scale, materials);
                for (int i = 0; i < HairParts.Length; i++)
                {
                    anim.m_hair[i] = anim.Visual(source, HairParts[i], anim.m_head, Vector3.zero, false, false, fix, scale, materials);
                    if (anim.m_hair[i] != null) anim.HairStylesAvailable++;
                }
                anim.m_beard = anim.Visual(source, "Beard", anim.m_head, Vector3.zero, false, false, fix, scale, materials);
            }
            else
            {
                MeshBuilder.Part("Pelvis", anim.m_hips, s_pelvis, jeans, Vector3.zero);
                MeshBuilder.Part("Belt", anim.m_hips, s_neck, dark, new Vector3(0f, 0.10f, 0f)).transform.localScale = new Vector3(2.85f, 0.45f, 1.95f);
                MeshBuilder.Part("Torso", anim.m_chest, s_torso, shirt, Vector3.zero);
                MeshBuilder.Part("Neck", anim.m_chest, s_neck, skin, new Vector3(0f, 0.60f, 0f));
                MeshBuilder.Part("Skull", anim.m_head, s_head, skin, Vector3.zero);
                MeshBuilder.Part("Hair", anim.m_head, s_hair, dark, new Vector3(0f, 0f, -0.006f));
                Prims.Make(PrimitiveType.Sphere, "EyeL", anim.m_head, new Vector3(-0.034f, 0.135f, 0.094f), new Vector3(0.022f, 0.014f, 0.012f), new Color(0.05f, 0.04f, 0.04f), false);
                Prims.Make(PrimitiveType.Sphere, "EyeR", anim.m_head, new Vector3(0.034f, 0.135f, 0.094f), new Vector3(0.022f, 0.014f, 0.012f), new Color(0.05f, 0.04f, 0.04f), false);
                Prims.Make(PrimitiveType.Sphere, "Nose", anim.m_head, new Vector3(0f, 0.105f, 0.106f), new Vector3(0.026f, 0.04f, 0.03f), new Color(0.50f, 0.36f, 0.27f), false);
            }

            for (int side = -1; side <= 1; side += 2)
            {
                int i = side < 0 ? 0 : 1;
                bool mirror = side < 0;
                Transform arm = Joint(side < 0 ? "ArmL" : "ArmR", anim.m_chest, new Vector3(side * 0.225f, 0.545f, 0f));
                Transform fore = Joint("Forearm", arm, new Vector3(0f, -0.30f, 0f));
                Transform thigh = Joint(side < 0 ? "LegL" : "LegR", anim.m_hips, new Vector3(side * 0.092f, -0.02f, 0f));
                Transform shin = Joint("Shin", thigh, new Vector3(0f, -0.44f, 0f));
                Transform foot = Joint("Foot", shin, new Vector3(0f, -0.40f, 0f));

                if (modelled)
                {
                    anim.m_upperVis[i] = anim.Visual(source, "UpperArm", arm, Vector3.zero, mirror, true, fix, scale, materials);
                    anim.m_lowerVis[i] = anim.Visual(source, "Forearm", fore, Vector3.zero, mirror, true, fix, scale, materials);
                    anim.Visual(source, "Hand", fore, new Vector3(0f, -0.27f, 0f), mirror, true, fix, scale, materials);
                    anim.m_thighVis[i] = anim.Visual(source, "Thigh", thigh, Vector3.zero, mirror, true, fix, scale, materials);
                    anim.m_shinVis[i] = anim.Visual(source, "Shin", shin, Vector3.zero, mirror, true, fix, scale, materials);
                    anim.Visual(source, "Shoe", foot, Vector3.zero, mirror, true, fix, scale, materials);
                    anim.Visual(source, "Sole", foot, Vector3.zero, mirror, true, fix, scale, materials);
                }
                else
                {
                    MeshBuilder.Part("Upper", arm, s_upperArm, skin, Vector3.zero);
                    MeshBuilder.Part("Lower", fore, s_forearm, skin, Vector3.zero);
                    MeshBuilder.Part("Hand", fore, s_hand, skin, new Vector3(0f, -0.27f, 0f));
                    MeshBuilder.Part("Thigh", thigh, s_thigh, jeans, Vector3.zero);
                    MeshBuilder.Part("Lower", shin, s_shin, jeans, Vector3.zero);
                    MeshBuilder.Part("Shoe", foot, s_shoe, shoe, new Vector3(0f, 0f, 0.05f));
                    MeshBuilder.Part("Sole", foot, s_sole, dark, new Vector3(0f, 0f, 0.05f));
                }

                if (side < 0) { anim.m_armL = arm; anim.m_foreL = fore; anim.m_thighL = thigh; anim.m_shinL = shin; anim.m_footL = foot; }
                else { anim.m_armR = arm; anim.m_foreR = fore; anim.m_thighR = thigh; anim.m_shinR = shin; anim.m_footR = foot; }
            }

            if (source != null)
                Destroy(source.gameObject);

            anim.SetBuild(0f, 0f);
            anim.SetHair(0, false);
            anim.Pose(0f);
            return anim;
        }

        /// <summary>Tells the body how the player is moving this frame.</summary>
        public void SetMotion(float horizontalSpeed, bool grounded)
        {
            m_speed = horizontalSpeed;
            m_grounded = grounded;
        }

        /// <summary>How far through a stride the legs are, for tests.</summary>
        public float Phase => m_phase;
        public float LegSwing => m_thighL != null ? Mathf.Abs(Mathf.DeltaAngle(0f, m_thighL.localEulerAngles.x)) : 0f;

        void Update()
        {
            Pose(Time.deltaTime);
        }

        void Pose(float dt)
        {
            float moving = Mathf.Clamp01(m_speed / 1.2f);
            float run = Mathf.InverseLerp(5.5f, 9.5f, m_speed);

            m_blend = Mathf.MoveTowards(m_blend, moving, dt * 6f);
            m_air = Mathf.MoveTowards(m_air, m_grounded ? 0f : 1f, dt * 8f);
            m_seat = Mathf.MoveTowards(m_seat, m_seatTarget, dt * 3.5f);
            m_ride = Mathf.MoveTowards(m_ride, m_rideTarget, dt * 4f);

            // stride rate follows ground speed, so feet don't skate
            float stridesPerSecond = Mathf.Lerp(1.5f, 2.9f, Mathf.InverseLerp(1f, 9.5f, m_speed));
            m_phase += dt * stridesPerSecond * Mathf.PI * 2f * moving;

            float s = Mathf.Sin(m_phase), c = Mathf.Cos(m_phase);
            float legSwing = Mathf.Lerp(30f, 46f, run) * m_blend;
            float armSwing = Mathf.Lerp(26f, 48f, run) * m_blend;
            float breathe = Mathf.Sin(Time.time * 1.6f);

            // legs: a negative X turn swings a limb forward, a positive turn bends the knee back
            float thighL = -s * legSwing, thighR = s * legSwing;
            float kneeL = (8f + Mathf.Lerp(48f, 78f, run) * Mathf.Max(0f, -c)) * m_blend;
            float kneeR = (8f + Mathf.Lerp(48f, 78f, run) * Mathf.Max(0f, c)) * m_blend;

            // in the air: knees tucked a little, arms out
            thighL = Mathf.Lerp(thighL, -22f, m_air); thighR = Mathf.Lerp(thighR, 8f, m_air);
            kneeL = Mathf.Lerp(kneeL, 42f, m_air); kneeR = Mathf.Lerp(kneeR, 26f, m_air);

            // sitting: thighs forward, knees bent, hips dropped to seat height
            thighL = Mathf.Lerp(thighL, -82f, m_seat); thighR = Mathf.Lerp(thighR, -82f, m_seat);
            kneeL = Mathf.Lerp(kneeL, 80f, m_seat); kneeR = Mathf.Lerp(kneeR, 80f, m_seat);

            // riding astride: thighs forward to the pegs or pedals; pedalling turns them round half a turn apart
            if (m_ride > 0f)
            {
                float ps = Mathf.Sin(m_pedalPhase) * m_pedalAmount, pc = Mathf.Cos(m_pedalPhase) * m_pedalAmount;
                thighL = Mathf.Lerp(thighL, -48f - ps * 24f, m_ride); thighR = Mathf.Lerp(thighR, -48f + ps * 24f, m_ride);
                kneeL = Mathf.Lerp(kneeL, 62f + pc * 30f, m_ride); kneeR = Mathf.Lerp(kneeR, 62f - pc * 30f, m_ride);
            }
            LeftThighAngle = thighL;

            m_thighL.localRotation = Quaternion.Euler(thighL, 0f, 0f);
            m_thighR.localRotation = Quaternion.Euler(thighR, 0f, 0f);
            m_shinL.localRotation = Quaternion.Euler(kneeL, 0f, 0f);
            m_shinR.localRotation = Quaternion.Euler(kneeR, 0f, 0f);
            m_footL.localRotation = Quaternion.Euler(-(thighL + kneeL) * 0.35f, 0f, 0f);
            m_footR.localRotation = Quaternion.Euler(-(thighR + kneeR) * 0.35f, 0f, 0f);

            // arms swing opposite the legs, elbows bent more when running
            float elbow = -(10f + Mathf.Lerp(18f, 72f, run) * m_blend) - 35f * m_seat;
            armSwing *= 1f - m_seat;
            float spread = 5f + 28f * m_air;
            float reach = -48f * m_seat - 62f * m_ride;   // hands toward the wheel or the bars
            m_armL.localRotation = Quaternion.Euler(s * armSwing + breathe * 1.2f + reach, 0f, -spread);
            m_armR.localRotation = Quaternion.Euler(-s * armSwing + breathe * 1.2f + reach, 0f, spread);
            m_foreL.localRotation = Quaternion.Euler(elbow - Mathf.Max(0f, -s) * 14f * m_blend, 0f, 0f);
            m_foreR.localRotation = Quaternion.Euler(elbow - Mathf.Max(0f, s) * 14f * m_blend, 0f, 0f);

            // lifting a barbell: upper arms a little forward, forearms curl up with each rep
            m_lift = Mathf.MoveTowards(m_lift, m_liftTarget, dt * 3f);
            if (m_lift > 0.001f)
            {
                Quaternion upper = m_press ? Quaternion.Euler(-105f - 65f * m_rep, 0f, 0f) : Quaternion.Euler(-12f - 14f * m_rep, 0f, 0f);
                Quaternion lower = m_press ? Quaternion.Euler(-95f + 88f * m_rep, 0f, 0f) : Quaternion.Euler(-18f - 112f * m_rep, 0f, 0f);
                m_armL.localRotation = Quaternion.Slerp(m_armL.localRotation, upper * Quaternion.Euler(0f, 0f, -6f), m_lift);
                m_armR.localRotation = Quaternion.Slerp(m_armR.localRotation, upper * Quaternion.Euler(0f, 0f, 6f), m_lift);
                m_foreL.localRotation = Quaternion.Slerp(m_foreL.localRotation, lower, m_lift);
                m_foreR.localRotation = Quaternion.Slerp(m_foreR.localRotation, lower, m_lift);
            }

            // aiming a gun: right arm straight out in front
            m_aim = Mathf.MoveTowards(m_aim, m_aimTarget, dt * 9f);
            if (m_aim > 0.001f)
            {
                m_armR.localRotation = Quaternion.Slerp(m_armR.localRotation, Quaternion.Euler(-86f, 0f, 0f), m_aim);
                m_foreR.localRotation = Quaternion.Slerp(m_foreR.localRotation, Quaternion.Euler(-4f, 0f, 0f), m_aim);
            }

            // body: bob twice per stride, lean into the run, shoulders counter-rotate
            float bob = Mathf.Abs(c) * Mathf.Lerp(0.025f, 0.05f, run) * m_blend;
            m_hips.localPosition = new Vector3(0f, HipHeight - 0.03f * m_blend + bob - 0.42f * m_seat - 0.22f * m_ride, 0f);
            m_hips.localRotation = Quaternion.Euler(Mathf.Lerp(3f, 11f, run) * m_blend + m_rideLean * m_ride, -s * 5f * m_blend, 0f);
            m_chest.localRotation = Quaternion.Euler(breathe * 0.8f, s * 10f * m_blend, 0f);
            m_head.localRotation = Quaternion.Euler(-Mathf.Lerp(2f, 8f, run) * m_blend, -s * 5f * m_blend, 0f);

            // a hug: both arms forward and round the other person's back
            m_hug = Mathf.MoveTowards(m_hug, m_hugTarget, dt * 3f);
            if (m_hug > 0.001f)
            {
                // lean in a little from the hips, head tipped toward her (the arms are aimed after this, so they still land)
                m_hips.localRotation = m_hips.localRotation * Quaternion.Euler(5f * m_hug, 0f, 0f);
                // a much shorter partner: bend the knees (hips down, feet planted) so his shoulder comes within an upper arm's
                // reach of hers; the elbow can only hang about 0.29 m under his shoulder, and a 1.55 m woman's shoulder sits
                // 0.28 m under his (body24, body25 landed 3 cm under hers, 4 needed). Equal thigh and shin: knee bend of twice
                // the thigh angle keeps the feet where they were.
                if (m_hugPartner != null)
                {
                    float gap = m_armL.position.y - HugTorso(m_hugPartner, 1f).y;
                    float dd = Mathf.Clamp(gap - 0.20f, 0f, 0.18f) * m_hug;
                    if (dd > 0.001f)
                    {
                        float ca = Mathf.Clamp(1f - dd / HipHeight, 0.5f, 1f), ang = Mathf.Acos(ca) * Mathf.Rad2Deg;
                        m_hips.localPosition -= new Vector3(0f, dd, 0f);
                        m_thighL.localRotation = m_thighL.localRotation * Quaternion.Euler(-ang, 0f, 0f);
                        m_thighR.localRotation = m_thighR.localRotation * Quaternion.Euler(-ang, 0f, 0f);
                        m_shinL.localRotation = m_shinL.localRotation * Quaternion.Euler(2f * ang, 0f, 0f);
                        m_shinR.localRotation = m_shinR.localRotation * Quaternion.Euler(2f * ang, 0f, 0f);
                        m_footL.localRotation = m_footL.localRotation * Quaternion.Euler(-ang, 0f, 0f);
                        m_footR.localRotation = m_footR.localRotation * Quaternion.Euler(-ang, 0f, 0f);
                    }
                }
                // a shorter partner: lean further down to her (up to 12 degrees more), so the elbows can go under her arms
                float drop = m_hugPartner != null ? Mathf.Clamp01((m_armL.position.y - HugTorso(m_hugPartner, 1f).y - 0.08f) / 0.25f) : 0f;
                m_chest.localRotation = m_chest.localRotation * Quaternion.Euler((6f + 16f * drop) * m_hug, 0f, 0f);
                m_head.localRotation = m_head.localRotation * Quaternion.Euler(8f * m_hug, 0f, 0f);
                m_armL.localRotation = Quaternion.Slerp(m_armL.localRotation, Quaternion.Euler(-72f, 0f, 28f), m_hug);
                m_armR.localRotation = Quaternion.Slerp(m_armR.localRotation, Quaternion.Euler(-72f, 0f, -28f), m_hug);
                m_foreL.localRotation = Quaternion.Slerp(m_foreL.localRotation, Quaternion.Euler(-30f, 0f, 55f), m_hug);
                m_foreR.localRotation = Quaternion.Slerp(m_foreR.localRotation, Quaternion.Euler(-30f, 0f, -55f), m_hug);
                if (m_hugPartner != null && m_hug > 0.98f)
                {
                    // wrap her: elbows past her sides, hands meeting low across her back
                    Vector3 back = HugBackPoint, right = transform.right;
                    // elbows low at her sides, under her arms (not over her shoulders); hands flat on the middle of her back
                    Vector3 side = HugTorso(m_hugPartner, 0.22f);
                    float herShoulderY = HugTorso(m_hugPartner, 1f).y;   // a little lower: body16's elbows sat 3 cm under her shoulders, 4 needed
                    for (int i = 0; i < 2; i++)
                    {
                        float sgn = i == 0 ? -1f : 1f;
                        Transform arm = i == 0 ? m_armL : m_armR, fore = i == 0 ? m_foreL : m_foreR;
                        // elbows out round her sides and a little low, so the forearms bend up and in round her back instead of a straight bar
                        Vector3 hugElbow = side + right * sgn * 0.31f - m_hugPartner.forward * 0.03f - Vector3.up * 0.04f;
                        // the elbow sits an upper arm from his shoulder, so aiming lower alone moves it only part way (it was
                        // 1-3 cm under her shoulders, varying with her height): put the elbow itself 8 cm under her shoulder
                        // line, in the direction of the aim point
                        Vector3 sh = arm.position, to = hugElbow - sh;
                        float upper = Vector3.Distance(fore.position, sh);
                        float dy = Mathf.Clamp(Mathf.Min(hugElbow.y, herShoulderY - 0.12f) - sh.y, -0.97f * upper, 0.9f * upper);   // (a short woman's shoulder is 0.25 m under his: body24 reached only 3 cm under it with the 0.9 limit)
                        Vector3 flat = new Vector3(to.x, 0f, to.z);
                        if (flat.sqrMagnitude < 1e-4f) flat = transform.forward;
                        Vector3 elbowAt = sh + flat.normalized * Mathf.Sqrt(upper * upper - dy * dy) + Vector3.up * dy;
                        AimJoint(arm, fore.position, elbowAt);
                        AimJoint(fore, i == 0 ? PalmL : PalmR, back + right * sgn * 0.07f);
                        if (i == 0) HugDebug = $"shoulder y={sh.y:F2} upper={upper:F2} aim dy={dy:F2} want elbow y={elbowAt.y:F2} got {fore.position.y:F2} her shoulder y={herShoulderY:F2} chest lean={(6f + 16f * drop):F0} knees bent, hips down={(m_hips.localPosition.y - HipHeight):F2}";
                    }
                }
            }


            // lying bench press: flat on the back (head toward the rack), thighs along the bench, shins down to the floor,
            // and the arms driven by aiming: elbows flared low beside the chest, then the bar pressed straight up
            m_lie = Mathf.MoveTowards(m_lie, m_lieTarget, dt * 3f);
            if (m_lie > 0.001f)
            {
                float L = m_lie;
                m_hips.localPosition = Vector3.Lerp(m_hips.localPosition, new Vector3(0f, BenchHipHeight, 0f), L);
                m_hips.localRotation = Quaternion.Slerp(m_hips.localRotation, Quaternion.Euler(-90f, 0f, 0f), L);
                m_chest.localRotation = Quaternion.Slerp(m_chest.localRotation, Quaternion.Euler(breathe * 0.6f, 0f, 0f), L);
                m_head.localRotation = Quaternion.Slerp(m_head.localRotation, Quaternion.Euler(-8f, 0f, 0f), L);
                m_thighL.localRotation = Quaternion.Slerp(m_thighL.localRotation, Quaternion.Euler(-4f, 0f, -14f), L);
                m_thighR.localRotation = Quaternion.Slerp(m_thighR.localRotation, Quaternion.Euler(-4f, 0f, 14f), L);
                m_shinL.localRotation = Quaternion.Slerp(m_shinL.localRotation, Quaternion.Euler(92f, 0f, 0f), L);
                m_shinR.localRotation = Quaternion.Slerp(m_shinR.localRotation, Quaternion.Euler(92f, 0f, 0f), L);
                m_footL.localRotation = Quaternion.Slerp(m_footL.localRotation, Quaternion.identity, L);
                m_footR.localRotation = Quaternion.Slerp(m_footR.localRotation, Quaternion.identity, L);
                if (L > 0.98f)
                {
                    Vector3 up = Vector3.up, right = transform.right;
                    Vector3 mid = (m_armL.position + m_armR.position) * 0.5f;
                    float r = m_lieRep;
                    for (int i = 0; i < 2; i++)
                    {
                        float side = i == 0 ? -1f : 1f;
                        Transform arm = i == 0 ? m_armL : m_armR, fore = i == 0 ? m_foreL : m_foreR;
                        Vector3 elbowAt = arm.position + right * side * Mathf.Lerp(0.27f, 0.05f, r) + up * Mathf.Lerp(-0.04f, 0.27f, r);
                        Vector3 hand = mid + right * side * 0.32f + up * Mathf.Lerp(0.14f, 0.56f, r);
                        AimJoint(arm, fore.position, elbowAt);
                        AimJoint(fore, i == 0 ? PalmL : PalmR, hand);
                    }
                }
            }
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

        static readonly Dictionary<(Color, float, float, Color), Material> s_carMats = new Dictionary<(Color, float, float, Color), Material>();
        static readonly Dictionary<Material, Material> s_texturedMats = new Dictionary<Material, Material>();

        /// <summary>One shared material per look (colour, metal, gloss, glow), so the graphics card can draw cars together.</summary>
        /// <summary>Brightest colour a car surface may have: brighter reads as glowing white in the sun.</summary>
        public const float MaxAlbedo = 0.82f;

        /// <summary>
        /// Car paint: a coloured base under a clear coat. Mostly dielectric, so a red stays red rather than going
        /// dark and mirror-like, and never brighter than <see cref="MaxAlbedo"/>.
        /// </summary>
        public static Material PaintMat(Color paint) => CarMat(paint, 0.05f, 0.93f, Color.black);

        static Material CarMat(Color color, float metallic, float smooth, Color glow)
        {
            // only lamps glow; every other surface is kept below the albedo limit
            if (glow.maxColorComponent <= 0f && color.maxColorComponent > MaxAlbedo)
                color *= MaxAlbedo / color.maxColorComponent;
            var key = (color, metallic, smooth, glow);
            if (s_carMats.TryGetValue(key, out Material m) && m != null)
                return m;
            m = new Material(Prims.Mat(Color.white).shader) { name = glow.maxColorComponent > 0f ? "Car Lamp" : "Car Surface", color = color, enableInstancing = true };
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smooth);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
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
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", rubber ? 0.3f : 0.72f);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", rubber ? 0f : 0.15f);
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
                    if (copy.HasProperty("_Glossiness")) copy.SetFloat("_Glossiness", rubber ? 0.3f : 0.7f);
                    if (copy.HasProperty("_Metallic")) copy.SetFloat("_Metallic", rubber ? 0f : 0.15f);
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
                return CarMat(new Color(0.55f, 0.03f, 0.03f), 0f, 0.92f, new Color(0.45f, 0.02f, 0.02f));
            if (Has(n, "amber"))
                return CarMat(new Color(0.9f, 0.45f, 0.05f), 0f, 0.92f, new Color(0.35f, 0.16f, 0.01f));
            if (Has(n, "bar_blue", "beacon") || n == "blue")
                return CarMat(new Color(0.05f, 0.15f, 0.9f), 0f, 0.9f, new Color(0.05f, 0.15f, 0.8f));
            if (Has(n, "light_front", "projector", "headlight", "bar_white") || n == "lamp" || n.StartsWith("lamp."))
                return CarMat(new Color(0.72f, 0.72f, 0.7f), 0f, 0.85f, new Color(0.1f, 0.1f, 0.09f));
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
        static bool BuildFromModel(Transform t, CarType type, Color paint, Vector3 size, int variant, string model, bool repaint, out Transform[] spin, out Transform[] steer,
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
            string name = ForceModel ?? model ?? names[Mathf.Abs(variant) % names.Length];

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
