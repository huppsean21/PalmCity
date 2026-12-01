using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// Getting over things on foot, San Andreas style. Jogging or sprinting into a low wall or fence (up to about
    /// 1.3 m) vaults it without stopping (TRV-09): hands plant on the lip, the knee comes up, the body goes over and
    /// lands moving. Jumping at a higher ledge (up to about 2.1 m) mantles it with both hands on the lip, a pull-up
    /// and a stand (TRV-10). Anything higher is refused, the player just stands there. Only fixed scenery counts:
    /// not cars, people, trees thinner than a body, or ledges with no room on top.
    /// </summary>
    public class Traverse : MonoBehaviour
    {
        public enum Mode { None, Vault, Climb }
        public enum Phase { None, Reach, Hang, Pull, Over, Drop, Stand }

        public const float MinHeight = 0.6f, VaultMax = 1.3f, ClimbMax = 2.1f, MaxThickness = 1.1f, LookAhead = 1.25f;

        public Mode Current { get; private set; }
        public Phase Stage { get; private set; }
        public int Vaults { get; private set; }
        public int Climbs { get; private set; }
        public int Refusals { get; private set; }
        /// <summary>The last obstacle's lip height above the feet, and how long the last move took (tests).</summary>
        public float LastHeight { get; private set; }
        public float LastSeconds { get; private set; }
        /// <summary>The worst distance of the hands from the lip during the hang of the last move (tests).</summary>
        public float HangGap { get; private set; }
        public bool Active => Current != Mode.None;

        PlayerController m_player;
        CharacterController m_cc;
        float m_t, m_started, m_nextRefusal;
        Vector3 m_start, m_face, m_dir, m_lip, m_stand, m_far, m_hangRoot;
        float m_topY, m_groundY, m_farY, m_thick;
        float m_hangEnter = -1f;
        bool m_clipPlaying;

        void Awake()
        {
            m_player = GetComponent<PlayerController>();
            m_cc = GetComponent<CharacterController>();
        }

        // phase lengths, seconds
        const float VReach = 0.20f, VHang = 0.16f, VOver = 0.40f, VDrop = 0.20f;
        const float CReach = 0.35f, CHang = 0.25f, CPull = 0.95f, CStand = 0.15f;

        /// <summary>The standing player's ledge check and, while a move is running, its animation. True while the move owns the body.</summary>
        public bool Tick(float dt)
        {
            if (m_player == null) return false;
            if (Current == Mode.None)
                return TryStart();
            Run(dt);
            return Current != Mode.None;
        }

        bool Solid(Collider c)
        {
            if (c == null || c.isTrigger) return false;
            if (c.attachedRigidbody != null) return false;
            if (c.GetComponentInParent<PlayerController>() != null || c.GetComponentInParent<Car>() != null) return false;
            if (c.GetComponentInParent<Pedestrian>() != null) return false;
            if (Foliage.IsThinForCamera(c)) return false;
            return true;
        }

        bool TryStart()
        {
            if (!m_player.IsGrounded || m_player.Tired || m_player.Busy || m_player.Frozen || m_player.Wasted || m_player.CurrentCar != null) return false;
            Melee fists = m_player.Fists;
            if (fists != null && (fists.LockedOn || fists.Attacking)) return false;
            bool jump = GameInput.JumpDown;
            Vector2 stick = GameInput.Move;
            float speed = m_player.GroundSpeed;
            bool running = speed > 2.8f && stick.sqrMagnitude > 0.25f;
            if (!jump && !running) return false;

            Vector3 fwd = transform.forward; fwd.y = 0f; fwd.Normalize();
            Vector3 feet = transform.position;
            // a wall face in front, found low (above the kerb) so a pillar or a railing does not count as one
            float reach = LookAhead + Mathf.Clamp(speed - 4f, 0f, 5f) * 0.08f;
            if (!Physics.Raycast(feet + Vector3.up * 0.55f, fwd, out RaycastHit face, reach, ~0, QueryTriggerInteraction.Ignore)) return false;
            if (!Solid(face.collider) || Mathf.Abs(face.normal.y) > 0.3f) return false;
            Vector3 n = face.normal; n.y = 0f; n.Normalize();
            if (Vector3.Dot(n, -fwd) < 0.6f) return false;           // head on, not scraping along it
            // the top: straight down from above the highest ledge we would try
            Vector3 inward = -n;
            Vector3 above = face.point + inward * 0.3f + Vector3.up * (ClimbMax + 1.2f);
            float topY;
            if (Physics.Raycast(above, Vector3.down, out RaycastHit top, ClimbMax + 1.2f + 0.5f, ~0, QueryTriggerInteraction.Ignore) && Solid(top.collider) && top.normal.y > 0.7f)
                topY = top.point.y;
            else
            {
                // too tall to find a top within reach (or no flat top): a refusal when the player tried to jump at it
                if (jump) Refuse();
                return false;
            }
            float h = topY - feet.y;
            if (h < MinHeight) return false;
            if (h > ClimbMax)
            {
                if (jump) Refuse();
                return false;
            }
            // room to stand on the top
            Vector3 topSpot = new Vector3(face.point.x, topY, face.point.z) + inward * 0.45f;
            if (Physics.CheckCapsule(topSpot + Vector3.up * 0.45f, topSpot + Vector3.up * 1.45f, 0.3f, ~0, QueryTriggerInteraction.Ignore)) return false;

            bool vault = h <= VaultMax;
            if (!vault && !jump) return false;                       // a high ledge needs a jump at it
            if (vault && !running && !jump) return false;
            if (jump && !vault && !GroundBelowTop(topSpot)) return false;

            // thickness (for a vault the far side must be near)
            Vector3 farSide = new Vector3(face.point.x, topY - 0.25f, face.point.z) + inward * 3f;
            m_thick = 3f;
            if (Physics.Raycast(farSide, n, out RaycastHit back, 3f, ~0, QueryTriggerInteraction.Ignore))
                m_thick = 3f - back.distance;
            if (vault && m_thick > MaxThickness) vault = false;
            if (!vault && !jump) return false;
            if (!vault && h < VaultMax && m_thick > MaxThickness) { /* a wide low ledge: mantle it */ }

            m_dir = inward;
            m_face = face.point;
            m_topY = topY;
            m_groundY = feet.y;
            m_start = feet;
            m_stand = new Vector3(face.point.x, feet.y, face.point.z) + n * 0.55f;
            // a vault ends on the ground beyond, found below the far side
            m_far = new Vector3(face.point.x, feet.y, face.point.z) + inward * (m_thick + 0.75f);
            m_farY = feet.y;
            if (vault)
            {
                Vector3 fo = m_far + Vector3.up * (h + 1f);
                if (Physics.Raycast(fo, Vector3.down, out RaycastHit fl, h + 6f, ~0, QueryTriggerInteraction.Ignore) && fl.normal.y > 0.7f)
                    m_farY = fl.point.y;
                else return false;
                if (Physics.CheckCapsule(m_far + new Vector3(0f, m_farY + 0.5f - m_far.y, 0f), m_far + new Vector3(0f, m_farY + 1.5f - m_far.y, 0f), 0.3f, ~0, QueryTriggerInteraction.Ignore)) return false;
                m_far.y = m_farY;
            }
            m_lip = new Vector3(face.point.x, topY, face.point.z) + inward * 0.06f;

            Current = vault ? Mode.Vault : Mode.Climb;
            LastHeight = h;
            Stage = Phase.Reach;
            m_t = 0f;
            m_started = Time.time;
            m_hangEnter = -1f;
            HangGap = 0f;
            m_clipPlaying = false;
            if (vault) Vaults++; else Climbs++;
            if (m_player.Body != null) { m_player.Body.SetTakeoff(vault ? 0.6f : 1f); }
            m_cc.enabled = false;
            return true;
        }

        bool GroundBelowTop(Vector3 spot) => Physics.Raycast(spot + Vector3.up * 0.3f, Vector3.down, 0.6f, ~0, QueryTriggerInteraction.Ignore);

        void Refuse()
        {
            if (Time.time < m_nextRefusal) return;
            m_nextRefusal = Time.time + 0.5f;
            Refusals++;
        }

        void Run(float dt)
        {
            bool vault = Current == Mode.Vault;
            float reach = vault ? VReach : CReach, hang = vault ? VHang : CHang;
            float over = vault ? VOver : CPull;
            m_t += dt;
            CharacterAnimator body = m_player.Body;

            // face the wall
            Quaternion want = Quaternion.LookRotation(m_dir, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, want, 900f * dt);

            Vector3 pos = transform.position;
            // where the root sits with the hands on the lip: found once from the animation, then held
            if (m_t < reach)
            {
                Stage = Phase.Reach;
                float k = Mathf.SmoothStep(0f, 1f, m_t / reach);
                float handHang = Mathf.Max(0.35f, m_topY - 1.05f - m_groundY);
                Vector3 p = Vector3.Lerp(m_start, m_stand, k);
                p.y = Mathf.Lerp(m_start.y, m_groundY + handHang, k * k);
                Place(p);
                return;
            }
            if (m_t < reach + hang)
            {
                if (Stage != Phase.Hang)
                {
                    Stage = Phase.Hang;
                    if (body != null)
                    {
                        body.SetTakeoff(0f);
                        body.SetSwim("ClimbOut", 0f);
                        body.SetSwimSpeed(vault ? 1.55f : 1f);
                        m_clipPlaying = true;
                    }
                    m_hangEnter = m_t;
                }
                // plant the hands on the lip: nudge the root until the hands meet it
                if (body != null)
                {
                    Vector3 err = m_lip - body.HandsCentre;
                    float gap = err.magnitude;
                    if (m_t - m_hangEnter > 0.05f) HangGap = Mathf.Max(HangGap, gap);
                    // eases in over the first 0.06 s so the root does not pop, then keeps the hands on the lip
                    Vector3 step = Vector3.ClampMagnitude(err * Mathf.Clamp01(0.45f + (m_t - m_hangEnter) * 10f), 0.6f);
                    Place(pos + step);
                    m_hangRoot = transform.position;
                }
                return;
            }
            float u = (m_t - reach - hang) / over;
            if (u < 1f)
            {
                Stage = vault ? Phase.Over : Phase.Pull;
                float up = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u / 0.7f));
                float fwd = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((u - 0.4f) / 0.6f));
                Vector3 topRoot = vault ? new Vector3(m_face.x, 0f, m_face.z) + m_dir * 0.35f : new Vector3(m_face.x, 0f, m_face.z) + m_dir * 0.55f;
                Vector3 p = new Vector3(Mathf.Lerp(m_hangRoot.x, topRoot.x, fwd), Mathf.Lerp(m_hangRoot.y, m_topY + 0.04f, up), Mathf.Lerp(m_hangRoot.z, topRoot.z, fwd));
                Place(p);
                if (vault && body != null && u > 0.45f) body.SetTakeoff(Mathf.Clamp01((u - 0.45f) * 4f));   // the knee comes up over the lip
                return;
            }
            if (vault)
            {
                float v = (m_t - reach - hang - over) / VDrop;
                if (v < 1f)
                {
                    Stage = Phase.Drop;
                    if (m_clipPlaying && body != null)
                    {
                        // off the wall: back to the legs, landing on the run
                        body.SetSwim(null, 0f);
                        body.SetTakeoff(0.5f);
                        m_clipPlaying = false;
                    }
                    Vector3 from = new Vector3(m_face.x, m_topY + 0.04f, m_face.z) + m_dir * 0.35f;
                    Vector3 to = m_far;
                    float kx = Mathf.SmoothStep(0f, 1f, v), ky = v * v;
                    Place(new Vector3(Mathf.Lerp(from.x, to.x, kx), Mathf.Lerp(from.y, to.y, ky), Mathf.Lerp(from.z, to.z, kx)));
                    return;
                }
                Finish(m_far, 4.9f);
                return;
            }
            // mantle: stand up on the top
            float s = (m_t - reach - hang - over) / CStand;
            if (s < 1f)
            {
                Stage = Phase.Stand;
                return;
            }
            Vector3 end = new Vector3(m_face.x, m_topY + 0.02f, m_face.z) + m_dir * 0.6f;
            Finish(end, 0f);
        }

        void Place(Vector3 p)
        {
            transform.position = p;
        }

        void Finish(Vector3 at, float speed)
        {
            transform.position = at + Vector3.up * 0.02f;
            if (m_player.Body != null)
            {
                if (m_player.Body.SwimState != null) m_player.Body.SetSwim(null, 0f);
                m_player.Body.SetTakeoff(0f);
                if (Current == Mode.Vault) m_player.Body.PlayLanding(false);
            }
            m_cc.enabled = true;
            m_player.SetGroundSpeed(speed);
            LastSeconds = Time.time - m_started;
            Current = Mode.None;
            Stage = Phase.None;
        }

        /// <summary>Drops whatever is under way (death, teleport, a test's cleanup).</summary>
        public void Cancel()
        {
            if (Current == Mode.None) return;
            if (m_player != null && m_player.Body != null)
            {
                if (m_player.Body.SwimState != null) m_player.Body.SetSwim(null, 0f);
                m_player.Body.SetTakeoff(0f);
            }
            if (m_cc != null) m_cc.enabled = true;
            Current = Mode.None;
            Stage = Phase.None;
        }
    }
}
