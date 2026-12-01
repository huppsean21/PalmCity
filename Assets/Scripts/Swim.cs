using System.Collections.Generic;
using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// Where the water is. The world's water volumes (feature/world) plug in through the providers; until they land
    /// this is the sea around the island: surface at y = -2 everywhere past the beach, with a bed that shelves away
    /// from the shore.
    /// </summary>
    public static class Water
    {
        /// <summary>Surface height at a point, or null over dry land. Set by the world's water volumes.</summary>
        public static System.Func<Vector3, float?> SurfaceProvider;
        /// <summary>Height of the bottom under a point in the water. Set by the world's water volumes.</summary>
        public static System.Func<Vector3, float> BedProvider;

        public const float SeaLevel = -2f;

        static float Edge => CityBuilder.CitySize * 0.5f + CityBuilder.BeachWidth;

        public static float? Surface(Vector3 p)
        {
            if (SurfaceProvider != null) return SurfaceProvider(p);
            return Mathf.Abs(p.x) > Edge || Mathf.Abs(p.z) > Edge ? SeaLevel : (float?)null;
        }

        public static bool IsInWater(Vector3 p)
        {
            float? s = Surface(p);
            return s.HasValue && p.y < s.Value;
        }

        /// <summary>Surface height, or negative infinity over land.</summary>
        public static float SurfaceHeight(Vector3 p) => Surface(p) ?? float.NegativeInfinity;

        public static float Bed(Vector3 p)
        {
            if (BedProvider != null) return BedProvider(p);
            float out_ = Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.z)) - Edge;
            return SeaLevel - Mathf.Clamp(3f + out_ * 0.2f, 3f, 30f);
        }

        /// <summary>How deep the water is at a point (surface to bed), 0 on land.</summary>
        public static float Depth(Vector3 p)
        {
            float? s = Surface(p);
            return s.HasValue ? Mathf.Max(0f, s.Value - Bed(p)) : 0f;
        }
    }

    /// <summary>
    /// The player in the water, San Andreas style: breaststroke on the surface, the front crawl while sprint is held,
    /// jump to dive and swim under (hold jump to go deeper, let go to float up) with a breath meter, and climbing
    /// out onto a ledge or the shore. Lung capacity grows with the stamina stat (San Andreas: lung capacity).
    /// </summary>
    public class Swimmer : MonoBehaviour
    {
        public enum Mode { None, Surface, Under, Climbing }

        // paces: San Andreas's CJ swims ~2 m/s breaststroke, ~3.5 m/s crawl
        public const float BreastSpeed = 1.9f, CrawlSpeed = 3.4f, UnderSpeed = 2.2f;
        /// <summary>The body floats with its back this far under the surface (the swim clips lie flat at the root).</summary>
        public const float FloatDepth = 0.28f;
        /// <summary>How far the body is raised off the floating root in each swim state, so the head, shoulders
        /// and back break the surface (the swim clips lie flat at root height; treading stands upright).</summary>
        public static float BodyLift(string state) =>
            state == "Swim" || state == "SwimCrawl" ? FloatDepth + 0.02f : state == "SwimIdle" ? FloatDepth - 0.2f : 0f;
        public const float ClimbSeconds = 1.0f, MaxLedge = 2.4f;

        public Mode Current { get; private set; }
        public bool Swimming => Current != Mode.None;
        public bool Crawling { get; private set; }
        /// <summary>Air left, 0..1 (the breath meter under water).</summary>
        public float Lungs { get; private set; } = 1f;
        public float LungSeconds => 10f + 20f * (Game.Instance != null && Game.Instance.Life != null ? Game.Instance.Life.Stamina / 100f : 0f);
        public float Speed { get; private set; }
        public float DepthUnder { get; private set; }
        public int Climbs { get; private set; }
        /// <summary>Times the head has come back up through the surface (tests and effects).</summary>
        public int Surfaced { get; private set; }
        /// <summary>When the head last broke the surface.</summary>
        public float SurfacedAt { get; private set; } = -10f;
        /// <summary>Biggest head-shake angle since the last surfacing, in degrees (tests).</summary>
        public float ShakePeak { get; private set; }

        PlayerController m_player;
        CharacterController m_cc;
        float m_climbT;
        Vector3 m_climbFrom, m_climbTo;
        bool m_diveRequest;

        void Awake()
        {
            m_player = GetComponent<PlayerController>();
            m_cc = GetComponent<CharacterController>();
            if (GetComponent<SwimWake>() == null) gameObject.AddComponent<SwimWake>();
        }

        // just up from under water, CJ shakes the water off his head: a quick side-to-side of the head
        // (about three swings, fading out), laid over the stroke after the gasp starts
        void LateUpdate()
        {
            if (Current != Mode.Surface || m_player == null || m_player.Body == null || m_player.Body.Anim == null) return;
            float since = Time.time - SurfacedAt - 0.25f;
            if (since < 0f || since > 0.85f) return;
            Transform head = m_player.Body.Anim.GetBoneTransform(HumanBodyBones.Head);
            if (head == null) return;
            float fade = 1f - since / 0.85f;
            float yaw = Mathf.Sin(since * Mathf.PI * 2f * 3.5f) * 28f * fade;
            head.rotation = Quaternion.AngleAxis(yaw, transform.up) * head.rotation;
            ShakePeak = Mathf.Max(ShakePeak, Mathf.Abs(yaw));
        }

        /// <summary>Dives under (the jump button on the surface).</summary>
        public void Dive() { if (Current == Mode.Surface) m_diveRequest = true; }

        /// <summary>Out of the water at once (teleports, respawns).</summary>
        public void Reset()
        {
            Current = Mode.None;
            Lungs = 1f;
            Speed = 0f;
            if (m_player != null && m_player.Body != null) m_player.Body.SetSwim(null, 0f);
        }

        float GroundBelow(Vector3 p)
        {
            foreach (RaycastHit h in Physics.RaycastAll(p + Vector3.up * 1.5f, Vector3.down, 6f, ~0, QueryTriggerInteraction.Ignore))
                if (h.collider.transform.root != transform.root) return h.point.y;
            return float.NegativeInfinity;
        }

        /// <summary>Called by the player every frame on foot; true while the water has the body (so walking is skipped).</summary>
        public bool Tick(float dt)
        {
            Vector3 p = transform.position;
            float? surfaceOrNull = Water.Surface(p);
            if (Current == Mode.Climbing) { Climb(dt); return true; }
            if (!surfaceOrNull.HasValue)
            {
                if (Current != Mode.None) Leave();
                return false;
            }
            float surface = surfaceOrNull.Value;
            float ground = GroundBelow(p);
            bool standing = ground > surface - 1.2f;   // shallow enough to wade
            if (Current == Mode.None)
            {
                if (p.y > surface - 0.35f || standing) return false;
                Current = Mode.Surface;
                Speed = m_player.GroundSpeed * 0.5f;
                if (Sfx.Ready) Sfx.Play(Sfx.Splash, 0.7f);
            }
            else if (standing && Current == Mode.Surface)
            {
                Leave();
                return false;
            }

            Vector2 input = GameInput.Move;
            Vector3 dir = Quaternion.Euler(0f, m_player.lookYaw, 0f) * new Vector3(input.x, 0f, input.y);
            float stick = Mathf.Min(1f, dir.magnitude);
            if (dir.sqrMagnitude > 0.0025f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(dir), 200f * dt);

            float bed = Water.Bed(p);
            float vy = 0f, targetSpeed;
            if (Current == Mode.Surface)
            {
                Crawling = GameInput.Sprint && stick > 0.5f;
                targetSpeed = stick < 0.05f ? 0f : Crawling ? CrawlSpeed : BreastSpeed * Mathf.Max(0.5f, stick);
                Lungs = Mathf.Min(1f, Lungs + dt * 0.25f);
                // just up: a gasp that lifts head and shoulders clear for a moment, then settles to the stroke
                float gasp = Mathf.Clamp01(1f - (Time.time - SurfacedAt) / 0.9f);
                float want = surface - FloatDepth + 0.16f * Mathf.Sin(gasp * Mathf.PI);
                vy = Mathf.Clamp((want - p.y) * 4f, -3f, 3f);
                if (GameInput.JumpDown) m_diveRequest = true;
                if (m_diveRequest)
                {
                    m_diveRequest = false;
                    Current = Mode.Under;
                    if (Sfx.Ready) Sfx.Play(Sfx.Splash, 0.4f);
                }
                if (TryClimb(surface, dir)) return true;
            }
            else
            {
                Crawling = false;
                targetSpeed = stick < 0.05f ? 0f : UnderSpeed * stick;
                bool down = GameInput.Handbrake;   // hold jump to swim down, let go to float up
                // let go and the body rises briskly, as CJ does (faster the deeper the air is needed)
                vy = down ? -1.6f : Lungs < 0.3f ? 1.7f : 1.3f;
                if (p.y + vy * dt < bed + 0.4f) vy = Mathf.Max(0f, (bed + 0.4f - p.y) / dt);
                Lungs = Mathf.Max(0f, Lungs - dt / LungSeconds);
                if (Lungs <= 0f) m_player.health -= 10f * dt;   // drowning
                if (!down && p.y >= surface - FloatDepth - 0.05f)
                {
                    Current = Mode.Surface;
                    Surfaced++;
                    SurfacedAt = Time.time;
                    ShakePeak = 0f;
                    if (Sfx.Ready) Sfx.Play(Sfx.Splash, 0.35f);
                }
            }
            Speed = Mathf.MoveTowards(Speed, targetSpeed, 4f * dt);
            DepthUnder = Mathf.Max(0f, surface - FloatDepth - p.y);
            m_cc.Move((transform.forward * Speed + Vector3.up * vy) * dt);

            if (m_player.Body != null)
            {
                string state = Current == Mode.Under ? "Swim" : Speed < 0.3f ? "SwimIdle" : Crawling ? "SwimCrawl" : "Swim";
                // diving tips the body head down, coming up tips it up
                float pitch = Current == Mode.Under ? Mathf.Clamp(-vy * 14f, -25f, 25f) : 0f;
                m_player.Body.SetSwim(state, pitch);
                m_player.Body.SetMotion(Speed, true);
            }
            return true;
        }

        bool TryClimb(float surface, Vector3 dir)
        {
            if (dir.sqrMagnitude < 0.25f || Vector3.Angle(dir, transform.forward) > 45f) return false;
            Vector3 eye = new Vector3(transform.position.x, surface + 0.2f, transform.position.z);
            if (!Physics.Raycast(eye, transform.forward, out RaycastHit wall, 1.1f, ~0, QueryTriggerInteraction.Ignore)) return false;
            if (wall.collider.transform.root == transform.root) return false;
            Vector3 over = wall.point + transform.forward * 0.45f + Vector3.up * (MaxLedge + 0.5f);
            if (!Physics.Raycast(over, Vector3.down, out RaycastHit top, MaxLedge + 1f, ~0, QueryTriggerInteraction.Ignore)) return false;
            if (top.point.y - surface > MaxLedge || top.point.y < surface) return false;
            Current = Mode.Climbing;
            m_climbT = 0f;
            m_climbFrom = transform.position;
            m_climbTo = top.point + Vector3.up * 0.05f;
            Climbs++;
            if (m_player.Body != null) m_player.Body.SetSwim("ClimbOut", 0f);
            return true;
        }

        void Climb(float dt)
        {
            m_climbT += dt / ClimbSeconds;
            float t = Mathf.Clamp01(m_climbT);
            // up the face first, then over the top
            float up = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.7f));
            float over = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.45f) / 0.55f));
            Vector3 target = new Vector3(Mathf.Lerp(m_climbFrom.x, m_climbTo.x, over), Mathf.Lerp(m_climbFrom.y, m_climbTo.y, up), Mathf.Lerp(m_climbFrom.z, m_climbTo.z, over));
            m_cc.enabled = false;
            transform.position = target;
            m_cc.enabled = true;
            if (t >= 1f) Leave();
        }

        void Leave()
        {
            Current = Mode.None;
            Crawling = false;
            Speed = 0f;
            if (m_player.Body != null) m_player.Body.SetSwim(null, 0f);
        }
    }

    /// <summary>
    /// (feature/movement's BeachLife, renamed SeaSwimmers in feature/integration: feature/world's BeachLife owns the beach crowd.)
    /// People at the beach: swimmers out in the sea (breaststroke along the shore, treading water now and then) and
    /// people on the sand lying in the sun or standing about talking.
    /// </summary>
    public class SeaSwimmers : MonoBehaviour
    {
        public static SeaSwimmers Instance { get; private set; }
        public int swimmers = 14, sunbathers = 6, standing = 6, strollers = 5;

        public class Bather
        {
            public Transform body;
            public Animator anim;
            public bool swimming, lying, strolling;
            public Vector3 a, b;
            public float t, speed, treadUntil, next;
            public string state;
        }

        public readonly List<Bather> All = new List<Bather>();
        bool m_built;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Instance == null) new GameObject("Sea Swimmers").AddComponent<SeaSwimmers>();
        }

        void Awake() { Instance = this; }

        void Update()
        {
            Game game = Game.Instance;
            if (game == null || game.City == null) return;
            if (!m_built) Build();
            float dt = Time.deltaTime;
            foreach (Bather x in All)
            {
                if (x.body == null) continue;
                if (x.strolling)
                {
                    x.t += dt * x.speed / Mathf.Max(1f, Vector3.Distance(x.a, x.b));
                    if (x.t >= 1f) { x.t = 0f; Vector3 s = x.a; x.a = x.b; x.b = s; }
                    Vector3 fwd = Flat(x.b - x.a);
                    x.body.rotation = Quaternion.RotateTowards(x.body.rotation, Quaternion.LookRotation(fwd), 180f * dt);
                    x.body.position = Vector3.Lerp(x.a, x.b, x.t);
                    if (x.anim != null) { x.anim.speed = 1f; x.anim.SetBool(CharacterKit.GroundedId, true); x.anim.SetFloat(CharacterKit.SpeedId, x.speed, 0.1f, dt); }
                    continue;
                }
                if (!x.swimming) continue;
                float surface = Water.SurfaceHeight(x.body.position);
                if (Time.time < x.treadUntil)
                {
                    Play(x, "SwimIdle", 1f);
                    Vector3 q = x.body.position;
                    float wantY = (float.IsInfinity(surface) ? Water.SeaLevel : surface) - Swimmer.FloatDepth + Swimmer.BodyLift("SwimIdle");
                    x.body.position = new Vector3(q.x, Mathf.MoveTowards(q.y, wantY, dt * 0.6f), q.z);
                }
                else
                {
                    x.t += dt * x.speed / Mathf.Max(1f, Vector3.Distance(x.a, x.b));
                    if (x.t >= 1f) { x.t = 0f; Vector3 s = x.a; x.a = x.b; x.b = s; }
                    Vector3 pos = Vector3.Lerp(x.a, x.b, x.t);
                    Vector3 fwd = x.b - x.a; fwd.y = 0f;
                    x.body.rotation = Quaternion.RotateTowards(x.body.rotation, Quaternion.LookRotation(fwd), 90f * dt);
                    float wantY = (float.IsInfinity(surface) ? Water.SeaLevel : surface) - Swimmer.FloatDepth + Swimmer.BodyLift("Swim");
                    x.body.position = new Vector3(pos.x, Mathf.MoveTowards(x.body.position.y, wantY, dt * 0.6f), pos.z);
                    Play(x, "Swim", x.speed / Swimmer.BreastSpeed);
                    if (Time.time > x.next) { x.treadUntil = Time.time + Random.Range(2f, 5f); x.next = x.treadUntil + Random.Range(6f, 14f); }
                }
            }
        }

        static void Play(Bather x, string state, float speed)
        {
            if (x.anim == null) return;
            x.anim.speed = Mathf.Clamp(speed, 0.6f, 1.5f);
            if (x.state == state) return;
            x.state = state;
            x.anim.CrossFadeInFixedTime(state, 0.3f, 0);
        }

        void Build()
        {
            m_built = true;
            GameObject[] crowd = Resources.LoadAll<GameObject>(CharacterKit.CrowdFolder);
            if (crowd.Length == 0) return;
            var rng = new System.Random(1986);
            float city = CityBuilder.CitySize * 0.5f, edge = city + CityBuilder.BeachWidth;
            // the south beach, either side of the middle
            // most people gather round one stretch of sand and the water in front of it, like a real beach
            Vector3 Pick(float zFrom, float zTo, float y)
            {
                float x = (float)(rng.NextDouble() * 2 - 1) * Mathf.Min(45f, city - 10f);
                float z = -Mathf.Lerp(zFrom, zTo, (float)rng.NextDouble());
                return new Vector3(x, y, z);
            }
            for (int i = 0; i < swimmers + sunbathers + standing + strollers; i++)
            {
                GameObject prefab = crowd[rng.Next(crowd.Length)];
                var holder = new GameObject("Bather " + i);
                holder.transform.SetParent(transform, false);
                Animator anim = CharacterKit.Spawn(prefab, holder.transform, prefab.name);
                anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                var x = new Bather { body = holder.transform, anim = anim };
                if (i < swimmers)
                {
                    x.swimming = true;
                    holder.AddComponent<SwimWake>().anim = anim;
                    Vector3 s = Pick(edge + 4f, edge + 18f, Water.SeaLevel - Swimmer.FloatDepth + Swimmer.BodyLift("Swim"));
                    float run = 6f + (float)rng.NextDouble() * 12f;
                    x.a = s; x.b = s + new Vector3(rng.NextDouble() < 0.5 ? run : -run, 0f, (float)(rng.NextDouble() * 6 - 3));
                    x.t = (float)rng.NextDouble();
                    x.speed = 1.3f + (float)rng.NextDouble() * 0.7f;
                    x.next = Time.time + (float)rng.NextDouble() * 10f;
                    holder.transform.position = Vector3.Lerp(x.a, x.b, x.t);
                    holder.transform.rotation = Quaternion.LookRotation(Flat(x.b - x.a));
                    Play(x, "Swim", 1f);
                }
                else if (i >= swimmers + sunbathers + standing)
                {
                    // walking or jogging along the sand by the water
                    x.strolling = true;
                    Vector3 s = Pick(edge - 9f, edge - 4f, -0.05f);
                    float run = 30f + (float)rng.NextDouble() * 30f;
                    x.a = s; x.b = s + new Vector3(rng.NextDouble() < 0.5 ? run : -run, 0f, 0f);
                    x.t = (float)rng.NextDouble();
                    x.speed = rng.NextDouble() < 0.4 ? 3.8f : 1.4f + (float)rng.NextDouble() * 0.3f;
                    holder.transform.position = Vector3.Lerp(x.a, x.b, x.t);
                    holder.transform.rotation = Quaternion.LookRotation(Flat(x.b - x.a));
                    Play(x, "Locomotion", 1f);
                }
                else
                {
                    bool lie = i < swimmers + sunbathers;
                    x.lying = lie;
                    holder.transform.position = Pick(city + 12f, edge - 8f, -0.05f);
                    holder.transform.rotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
                    if (lie)
                    {
                        // on their back in the sun: the get-up clip held at its first frame
                        anim.SetFloat(CharacterKit.GetUpSpeedId, 0f);
                        Play(x, "Down", 1f);
                    }
                    else Play(x, rng.NextDouble() < 0.6 ? "Talk" : "Idle", 1f);
                }
                All.Add(x);
            }
        }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v.sqrMagnitude > 0.001f ? v : Vector3.forward; }
    }
}
