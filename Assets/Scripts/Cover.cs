using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// GTA V-style cover: C (or the right stick click) presses the player against the nearest wall, car or crate in
    /// reach. Low cover (up to chest height) is crouched behind and shot over by rising to aim; high cover is
    /// stood flat against and shot round by leaning out at its edge. Moving slides along the cover and stops at its
    /// ends; pulling away, jumping or pressing the button again leaves it. Bullets that would have to pass through
    /// the cover to reach the crouched or flattened body hit the cover instead.
    /// </summary>
    public class Cover : MonoBehaviour
    {
        /// <summary>How far away cover can be taken, the gap kept between the body's centre and the cover, the
        /// tallest cover still crouched behind (above it the player stands flat), the lowest that counts at all.</summary>
        public const float Reach = 1.8f, Gap = 0.42f, LowMax = 1.35f, MinHeight = 0.7f;
        /// <summary>Sliding speed along cover (crouched, standing), m/s; how far out the player leans at an edge.</summary>
        public const float SlideLow = 1.6f, SlideHigh = 2.0f, LeanOut = 0.75f, Snap = 0.18f;
        /// <summary>Where shots aim at the body: crouched behind low cover, flat behind high cover, standing.</summary>
        public const float CrouchedChest = 0.75f, StandingChest = 1.25f;

        public bool InCover { get; private set; }
        public bool Low { get; private set; }
        /// <summary>Rising over low cover or leaning out of high cover to aim.</summary>
        public bool Peeking { get; private set; }
        /// <summary>Out of the cover's face, toward the player.</summary>
        public Vector3 Normal { get; private set; }
        /// <summary>Height of the cover above the ground the player stands on.</summary>
        public float Height { get; private set; }
        public Collider Against { get; private set; }
        /// <summary>Where along the cover the player rests (peeking moves away from it and back).</summary>
        public Vector3 Rest { get; private set; }

        PlayerController m_player;
        CharacterController m_cc;
        float m_snapUntil;
        Vector3 m_snapFrom;
        int m_leanSide;

        void Awake()
        {
            m_player = GetComponent<PlayerController>();
            m_cc = GetComponent<CharacterController>();
        }

        static bool Ignored(Collider c)
        {
            if (c == null || c.isTrigger) return true;
            if (c is CharacterController) return true;
            return c.GetComponentInParent<Pedestrian>() != null || c.GetComponentInParent<PlayerController>() != null
                || c.GetComponentInParent<Officer>() != null || c.GetComponentInParent<Occupant>() != null;
        }

        /// <summary>The cover face nearest the player within reach, preferring the way the camera looks.</summary>
        bool Probe(out RaycastHit best, out float height)
        {
            best = default; height = 0f;
            Vector3 origin = transform.position + Vector3.up * 0.5f;
            float bestScore = float.MaxValue;
            Vector3 look = Quaternion.Euler(0f, m_player.lookYaw, 0f) * Vector3.forward;
            for (int i = 0; i < 16; i++)
            {
                Vector3 dir = Quaternion.Euler(0f, i * 22.5f, 0f) * look;
                foreach (RaycastHit h in Physics.RaycastAll(origin, dir, Reach, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (Ignored(h.collider) || Mathf.Abs(h.normal.y) > 0.5f) continue;
                    float tall = HeightAt(h.point, h.normal, h.collider);
                    if (tall < MinHeight) continue;
                    // nearer is better; facing the way the camera looks breaks ties
                    float score = h.distance - 0.3f * Vector3.Dot(dir, look);
                    if (score < bestScore) { bestScore = score; best = h; height = tall; }
                }
            }
            return bestScore < float.MaxValue;
        }

        /// <summary>How tall the cover is at a point on its face, above the player's feet.</summary>
        float HeightAt(Vector3 point, Vector3 normal, Collider c)
        {
            float feet = transform.position.y;
            Vector3 inside = point - normal * 0.08f;
            Vector3 from = new Vector3(inside.x, feet + 3.2f, inside.z);
            if (c.Raycast(new Ray(from, Vector3.down), out RaycastHit top, 3.2f))
                return top.point.y - feet;
            // no top within reach from above: taller than that (or the ray started inside it)
            return c.bounds.max.y - feet;
        }

        /// <summary>Is there still cover face beside this resting point (for sliding and the edges)?</summary>
        bool FaceAt(Vector3 rest, out RaycastHit hit)
        {
            Vector3 from = rest + Vector3.up * Mathf.Min(0.5f, Height * 0.5f);
            foreach (RaycastHit h in Physics.RaycastAll(from, -Normal, Gap + 0.35f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (Ignored(h.collider) || Mathf.Abs(h.normal.y) > 0.5f) continue;
                hit = h;
                return true;
            }
            hit = default;
            return false;
        }

        /// <summary>Presses into the nearest cover. Returns false if there's none in reach.</summary>
        public bool TryTake()
        {
            if (m_player == null || m_player.CurrentCar != null || m_player.Busy || m_player.Frozen) return false;
            if (m_player.Swim != null && m_player.Swim.Swimming) return false;
            if (!Probe(out RaycastHit hit, out float height)) return false;
            Normal = new Vector3(hit.normal.x, 0f, hit.normal.z).normalized;
            Height = height;
            Low = height <= LowMax;
            Against = hit.collider;
            Vector3 rest = hit.point + Normal * Gap;
            rest.y = transform.position.y;
            Rest = rest;
            m_snapFrom = transform.position;
            m_snapUntil = Time.time + Snap;
            InCover = true;
            Peeking = false;
            m_leanSide = 0;
            transform.rotation = Quaternion.LookRotation(-Normal);
            if (Sfx.Ready) Sfx.PlayStep(0.5f);
            Pose();
            return true;
        }

        public void Leave()
        {
            if (!InCover) return;
            InCover = false;
            Peeking = false;
            Against = null;
            if (m_player != null && m_player.Body != null) m_player.Body.SetCrouch(null);
        }

        void Pose()
        {
            if (m_player == null || m_player.Body == null) return;
            // crouched behind low cover; standing flat against high cover or while rising/leaning to shoot
            m_player.Body.SetCrouch(InCover && Low && !Peeking ? (m_sliding ? "CrouchWalk" : "CrouchIdle") : null);
        }

        bool m_sliding;

        void MoveTo(Vector3 target, float dt, float speed)
        {
            Vector3 d = target - transform.position;
            d.y = 0f;
            Vector3 step = Vector3.MoveTowards(Vector3.zero, d, speed * dt);
            step.y = -2f * dt;   // stay on the ground
            if (m_cc != null && m_cc.enabled) m_cc.Move(step);
            else transform.position += step;
        }

        /// <summary>Called by the player each frame: true while in cover (the player's own movement is skipped).</summary>
        public bool Tick(float dt)
        {
            if (GameInput.CoverDown)
            {
                if (InCover) { Leave(); return false; }
                TryTake();
            }
            if (!InCover) return false;
            if (Against == null || !Against.enabled || !Against.gameObject.activeInHierarchy || GameInput.JumpDown) { Leave(); return false; }

            // snapping in: a quick slide to the resting spot
            if (Time.time < m_snapUntil)
            {
                float k = 1f - (m_snapUntil - Time.time) / Snap;
                Vector3 to = Vector3.Lerp(m_snapFrom, Rest, k);
                MoveTo(to, dt, 20f);
                if (m_player.Body != null) m_player.Body.SetMotion(0f, true);
                return true;
            }

            Vector2 input = GameInput.Move;
            Vector3 wish = Quaternion.Euler(0f, m_player.lookYaw, 0f) * new Vector3(input.x, 0f, input.y);
            bool aiming = GameInput.Aim && Game.Instance != null && Game.Instance.Arms != null && Game.Instance.Arms.Current != Weapons.Kind.Unarmed;
            if (!aiming && wish.sqrMagnitude > 0.25f && Vector3.Dot(wish.normalized, Normal) > 0.75f) { Leave(); return false; }

            Vector3 along = Vector3.Cross(Vector3.up, Normal);   // right, looking at the cover
            m_sliding = false;
            if (aiming)
            {
                if (!Peeking)
                {
                    Peeking = true;
                    m_leanSide = 0;
                    if (!Low)
                    {
                        // lean out at the nearer edge, if there is one within a stride and a half
                        for (float off = 0.25f; off <= 1.5f && m_leanSide == 0; off += 0.25f)
                        {
                            if (!FaceAt(Rest + along * off, out _)) m_leanSide = 1;
                            else if (!FaceAt(Rest - along * off, out _)) m_leanSide = -1;
                        }
                    }
                }
                Vector3 spot = Rest;
                if (!Low && m_leanSide != 0)
                {
                    // just past the end of the cover's face
                    float off = 0.25f;
                    while (off < 1.4f && FaceAt(Rest + along * m_leanSide * off, out _)) off += 0.1f;
                    spot = Rest + along * m_leanSide * (off + LeanOut * 0.5f);
                }
                MoveTo(spot, dt, 4f);
            }
            else
            {
                if (Peeking) { Peeking = false; m_leanSide = 0; }
                float slide = Vector3.Dot(wish, along);
                Vector3 back = Rest;
                if (Mathf.Abs(slide) > 0.2f && Vector3.Distance(Flat(transform.position), Flat(Rest)) < 0.1f)
                {
                    float sp = (Low ? SlideLow : SlideHigh) * Mathf.Clamp(Mathf.Abs(slide), 0f, 1f);
                    Vector3 next = Rest + along * Mathf.Sign(slide) * sp * dt;
                    // only while there is still cover beside: stop at its end
                    if (FaceAt(next, out RaycastHit face))
                    {
                        Vector3 n = new Vector3(face.normal.x, 0f, face.normal.z).normalized;
                        if (n.sqrMagnitude > 0.5f) Normal = n;
                        next = face.point + Normal * Gap;
                        next.y = transform.position.y;
                        Rest = next;
                        m_sliding = true;
                    }
                    back = Rest;
                }
                MoveTo(back, dt, 6f);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(-Normal), 540f * dt);
            }
            if (m_player.Body != null) m_player.Body.SetMotion(m_sliding && !Low ? SlideHigh : 0f, true);
            Pose();
            return true;
        }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        /// <summary>The point on the player that shots go for right now.</summary>
        public Vector3 Chest => transform.position + Vector3.up * (InCover && Low && !Peeking ? CrouchedChest : StandingChest);

        /// <summary>Does the cover stop a shot fired from here at the player? (Cover only shields while in it and
        /// not rising or leaning out to shoot.)</summary>
        public bool Shields(Vector3 from)
        {
            if (!InCover || Peeking || Against == null) return false;
            Vector3 to = Chest;
            return Against.Raycast(new Ray(from, (to - from).normalized), out _, Vector3.Distance(from, to));
        }

        /// <summary>Shots at a player: false when the player's cover takes the bullet.</summary>
        public static bool Exposed(PlayerController player, Vector3 from)
        {
            Cover c = player != null ? player.Cover : null;
            return c == null || !c.Shields(from);
        }
    }
}
