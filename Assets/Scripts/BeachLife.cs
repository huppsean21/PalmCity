using System.Collections.Generic;
using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// People on the strip's beach, filled from the same pool as the pavements whenever a player is near it:
    /// sunbathers lying on the towels, people strolling the sand, volleyball at the nets and frisbee by the
    /// water, waders in the shallows and swimmers further out. Busier at noon and on a higher crowd setting,
    /// nearly empty at night. Swimmers tread water chest deep (the SwimIdle clip: arms sculling at the surface,
    /// a slight bob and a slow drift), so they read as people in the water from the shore.
    /// </summary>
    public class BeachLife : MonoBehaviour
    {
        public enum Role { Sunbathe, Stroll, Volleyball, Frisbee, Wade, Swim }

        class Beachgoer
        {
            public Pedestrian body;
            public Role role;
            public Vector3 home, goal, partner;
            public float speed, phase, next;
            public bool Water => role == Role.Wade || role == Role.Swim;
        }

        public static BeachLife Instance { get; private set; }

        /// <summary>People on the sand and in the water around one player at noon on Busy.</summary>
        public const int SandBase = 34, WaterBase = 16;
        /// <summary>The beach is lively when a player is this close to it.</summary>
        public const float Reach = 240f, Despawn = 190f;

        readonly List<Beachgoer> m_people = new List<Beachgoer>();
        readonly List<Vector3> m_centres = new List<Vector3>();
        readonly List<GameObject> m_props = new List<GameObject>();
        /// <summary>Tests: keep the beach empty.</summary>
        public bool frozen;
        public int SandTarget { get; private set; }
        public int WaterTarget { get; private set; }
        float m_nextSpawn;

        void Awake() { Instance = this; }

        public int Count(bool water)
        {
            int n = 0;
            foreach (Beachgoer b in m_people) if (b.body != null && b.Water == water && !b.body.Dead) n++;
            return n;
        }

        public int CountRole(Role r)
        {
            int n = 0;
            foreach (Beachgoer b in m_people) if (b.body != null && b.role == r) n++;
            return n;
        }

        /// <summary>Every beachgoer's body and role (tests and pictures).</summary>
        public IEnumerable<(Pedestrian body, Role role)> All()
        {
            foreach (Beachgoer b in m_people) if (b.body != null) yield return (b.body, b.role);
        }

        static float Hour => Game.Instance != null && Game.Instance.Clock != null ? Game.Instance.Clock.hour : 12f;

        /// <summary>How far a point is from the beach (sand and shallows, x 700..900).</summary>
        public static float FromBeach(Vector3 p)
        {
            float dx = Mathf.Max(700f - p.x, 0f, p.x - Sea.ShelfBottom), dz = Mathf.Max(Sea.BeachZMin - p.z, 0f, p.z - Sea.BeachZMax);
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>Daylight on the beach: nobody swims at night, a few walk the sand.</summary>
        static float Daylight(float hour, bool water)
        {
            hour = Mathf.Repeat(hour, 24f);
            float day = hour < 6f || hour > 21f ? 0.1f : hour < 9f ? Mathf.Lerp(0.3f, 1f, (hour - 6f) / 3f) : hour > 18f ? Mathf.Lerp(1f, 0.3f, (hour - 18f) / 3f) : 1f;
            return water ? (day < 0.2f ? 0f : day) : day;
        }

        public int TargetNear(Vector3 at, bool water)
        {
            if (FromBeach(at) > Reach) return 0;
            return Mathf.RoundToInt((water ? WaterBase : SandBase) * Density.Level * Daylight(Hour, water));
        }

        void Update()
        {
            Pedestrians pool = Pedestrians.Instance;
            if (pool == null || !pool.Ready || !Density.HostSpawns)
                return;
            Density.Centres(m_centres);
            if (frozen) { SandTarget = WaterTarget = 0; return; }
            SandTarget = WaterTarget = 0;
            foreach (Vector3 c in m_centres) { SandTarget = Mathf.Max(SandTarget, TargetNear(c, false)); WaterTarget = Mathf.Max(WaterTarget, TargetNear(c, true)); }

            // people a long way from every player, dead for a while, or too many: back in the pool
            int sand = Count(false), water = Count(true);
            for (int i = m_people.Count - 1; i >= 0; i--)
            {
                Beachgoer b = m_people[i];
                if (b.body == null || !b.body.gameObject.activeSelf) { Remove(i); continue; }
                float d = NearestDz(b.body.transform.position);
                bool excess = (b.Water ? water > WaterTarget : sand > SandTarget) && !Density.InView(b.body.transform.position);
                if (d > Despawn || excess || (b.body.Dead && b.body.DeadFor > 15f))
                {
                    if (b.Water) water--; else sand--;
                    Remove(i);
                }
            }

            if (Time.time >= m_nextSpawn && m_centres.Count > 0)
            {
                bool filling = sand < SandTarget - 6 || water < WaterTarget - 4;
                m_nextSpawn = Time.time + (filling ? 0f : 0.25f);
                for (int n = filling ? 4 : 1; n > 0; n--)
                {
                    Vector3 c = m_centres[Random.Range(0, m_centres.Count)];
                    if (FromBeach(c) > Reach) continue;
                    if (Count(true) < WaterTarget) Spawn(c, true);
                    else if (Count(false) < SandTarget) Spawn(c, false);
                }
            }

            float dt = Time.deltaTime;
            foreach (Beachgoer b in m_people)
                if (b.body != null && !b.body.Dead) Act(b, dt);
        }

        float NearestDz(Vector3 p)
        {
            float best = float.MaxValue;
            foreach (Vector3 c in m_centres) best = Mathf.Min(best, Mathf.Max(Mathf.Abs(c.z - p.z), FromBeach(c)));
            return best;
        }

        void Remove(int i)
        {
            Beachgoer b = m_people[i];
            m_people.RemoveAt(i);
            if (b.body != null && Pedestrians.Instance != null) Pedestrians.Instance.Return(b.body);
        }

        /// <summary>Everyone off the beach (tests, a new game).</summary>
        public void Clear()
        {
            for (int i = m_people.Count - 1; i >= 0; i--) Remove(i);
        }

        void Spawn(Vector3 centre, bool water)
        {
            Pedestrian body = Pedestrians.Instance.Borrow();
            if (body == null) return;
            var b = new Beachgoer { body = body, phase = Random.value * 10f };
            // along the beach near the player, out of sight unless some way off
            float z = Mathf.Clamp(centre.z + Random.Range(-140f, 140f), Sea.BeachZMin + 20f, Sea.BeachZMax - 20f);
            if (water)
            {
                b.role = Random.value < 0.55f ? Role.Wade : Role.Swim;
                float x = b.role == Role.Wade ? Random.Range(Sea.Waterline + 10f, Sea.WadeLimit - 8f) : Random.Range(Sea.WadeLimit + 6f, Sea.ShelfBottom - 6f);
                b.home = new Vector3(x, 0f, z);
                b.speed = b.role == Role.Wade ? Random.Range(0.6f, 1.0f) : Random.Range(0.5f, 0.9f);
            }
            else
            {
                float roll = Random.value;
                b.role = roll < 0.45f ? Role.Sunbathe : roll < 0.8f ? Role.Stroll : roll < 0.9f ? Role.Volleyball : Role.Frisbee;
                if (b.role == Role.Sunbathe && WorldMap.Towels.Count > 0)
                {
                    Vector3 towel = NearestFreeTowel(new Vector3(770f, 0f, z));
                    if (towel != Vector3.zero) b.home = towel; else b.role = Role.Stroll;
                }
                if (b.role == Role.Volleyball)
                {
                    float net = WorldMap.Volleyball[0];
                    foreach (float v in WorldMap.Volleyball) if (Mathf.Abs(v - z) < Mathf.Abs(net - z)) net = v;
                    int side = CountRole(Role.Volleyball) % 2 == 0 ? -1 : 1;
                    b.home = new Vector3(730f + side * Random.Range(3f, 6f), 0f, net + Random.Range(-3f, 3f));
                    b.partner = new Vector3(730f, 0f, net);
                }
                if (b.role == Role.Frisbee)
                {
                    b.home = new Vector3(Random.Range(790f, 815f), 0f, z);
                    b.partner = b.home + new Vector3(Random.Range(-4f, 4f), 0f, Random.Range(8f, 12f));
                }
                if (b.role == Role.Stroll)
                {
                    b.home = new Vector3(Random.Range(712f, 822f), 0f, z);
                    b.speed = Random.Range(1.0f, 1.5f);
                }
            }
            b.goal = b.home + new Vector3(0f, 0f, Random.Range(-30f, 30f));
            Place(b);
            m_people.Add(b);
        }

        Vector3 NearestFreeTowel(Vector3 near)
        {
            Vector3 best = Vector3.zero;
            float bestD = 160f;
            foreach (Vector3 t in WorldMap.Towels)
            {
                float d = Mathf.Abs(t.z - near.z);
                if (d >= bestD) continue;
                bool taken = false;
                foreach (Beachgoer o in m_people) if (o.role == Role.Sunbathe && (o.home - t).sqrMagnitude < 1f) { taken = true; break; }
                if (!taken) { bestD = d; best = t; }
            }
            return best;
        }

        /// <summary>Swimmers tread water chest deep: the feet this far under the surface, so head and shoulders show.</summary>
        /// <summary>How far under the surface a treading swimmer's root sits: the same float height the player gets in SwimIdle
        /// (Swimmer.FloatDepth less its body lift). The clip is upright with the root near the hips, so the head and shoulders break the surface;
        /// the old 1.05 m was for a standing idle and put the whole body half a metre under water (ticket 111).</summary>
        public const float SwimDepth = 0.20f;

        /// <summary>Body height for a role at a spot: standing on the sand or sea floor, lying on a towel, or at the surface.</summary>
        public static float HeightFor(Role role, Vector3 at)
        {
            switch (role)
            {
                case Role.Sunbathe: return Sea.GroundAt(at) + 0.16f;
                case Role.Swim: return Sea.SurfaceHeight(at) - SwimDepth;
                default: return Sea.GroundAt(at);
            }
        }

        void Place(Beachgoer b)
        {
            Vector3 at = b.home;
            at.y = HeightFor(b.role, at);
            float yaw = Random.Range(0f, 360f);
            if (b.role == Role.Swim)
            {
                b.body.ScriptedSwim(at, Rotation(Role.Swim, yaw));
                b.body.LiftSwimHead(Sea.SurfaceHeight(at), 0.40f);
            }
            else b.body.transform.SetPositionAndRotation(at, Rotation(b.role, yaw));
        }

        /// <summary>Sunbathers lie on their backs along the towel; swimmers tread water upright, leaning into the stroke (a body lying along the surface read as a thin dark slab from the shore).</summary>
        static Quaternion Rotation(Role role, float yaw)
        {
            if (role == Role.Sunbathe) return Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(-90f, 0f, 0f);
            if (role == Role.Swim) return Quaternion.Euler(0f, yaw, 0f);   // upright treading; a 12° lean was leftover from a crawl and flattened the silhouette
            return Quaternion.Euler(0f, yaw, 0f);
        }

        void Act(Beachgoer b, float dt)
        {
            Pedestrian p = b.body;
            Vector3 pos = p.transform.position;
            switch (b.role)
            {
                case Role.Sunbathe:
                    // lie still along the towel (head up the beach)
                    p.transform.SetPositionAndRotation(new Vector3(b.home.x, HeightFor(Role.Sunbathe, b.home), b.home.z - 0.85f), Rotation(Role.Sunbathe, 180f));
                    break;
                case Role.Stroll:
                case Role.Wade:
                {
                    // up and down the beach (or the shallows), now and then a different line
                    if (p.ScriptedStep(b.goal, b.speed, HeightFor(b.role, pos), dt))
                    {
                        float x = b.role == Role.Wade ? Random.Range(Sea.Waterline + 10f, Sea.WadeLimit - 8f) : Random.Range(712f, 822f);
                        b.goal = new Vector3(x, 0f, Mathf.Clamp(b.home.z + Random.Range(-40f, 40f), Sea.BeachZMin + 10f, Sea.BeachZMax - 10f));
                    }
                    break;
                }
                case Role.Swim:
                {
                    // a slow crawl back and forth beyond the shallows, riding the swell
                    Vector3 to = b.goal - pos; to.y = 0f;
                    if (to.magnitude < 1f)
                        b.goal = new Vector3(Random.Range(Sea.WadeLimit + 6f, Sea.ShelfBottom - 6f), 0f, Mathf.Clamp(b.home.z + Random.Range(-35f, 35f), Sea.BeachZMin + 10f, Sea.BeachZMax - 10f));
                    else
                    {
                        Vector3 step = to.normalized * Mathf.Min(to.magnitude, b.speed * dt);
                        pos += step;
                    }
                    pos.y = HeightFor(Role.Swim, pos) + 0.03f * Mathf.Sin(Time.time * 1.8f + b.phase);
                    float yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                    p.ScriptedSwim(pos, Rotation(Role.Swim, yaw));
                    p.LiftSwimHead(Sea.SurfaceHeight(pos), 0.40f);
                    break;
                }
                case Role.Volleyball:
                case Role.Frisbee:
                {
                    // stand by the net or facing a partner, swinging at the ball now and then
                    Vector3 at = b.home + new Vector3(Mathf.Sin(Time.time * 0.7f + b.phase) * 0.8f, 0f, 0f);
                    at.y = Sea.GroundAt(at);
                    p.ScriptedHold(at, b.partner, dt);
                    if (Time.time > b.next) { p.Gesture(); b.next = Time.time + Random.Range(2.5f, 5f); }
                    break;
                }
            }
        }

        /// <summary>Tests (playtest N5): swimmers must read as people in the water, not as stretched dark slabs. Counts the
        /// swimmers whose rendered body does not show head and shoulders at least 0.35 m above the surface, or is wider
        /// than 1.3 m on the surface (a body lying along it), or has no renderers at all.</summary>
        /// <summary>World position of one live swimmer, or NaN if none, for a close snapshot.</summary>
        public Vector3 ASwimmer()
        {
            foreach (Beachgoer b in m_people)
                if (b.role == Role.Swim && b.body != null && b.body.gameObject.activeInHierarchy && !b.body.Dead)
                    return b.body.transform.position;
            return new Vector3(float.NaN, 0f, 0f);
        }

        public int SwimmersWrong(out string why, out int swimmers)
        {
            int bad = 0; swimmers = 0; why = "";
            foreach (Beachgoer b in m_people)
            {
                if (b.role != Role.Swim || b.body == null || b.body.Dead || !b.body.gameObject.activeInHierarchy) continue;
                swimmers++;
                Bounds box = default; bool any = false;
                foreach (Renderer r in b.body.GetComponentsInChildren<Renderer>())
                {
                    if (!r.enabled) continue;
                    if (!any) { box = r.bounds; any = true; } else box.Encapsulate(r.bounds);
                }
                float surface = Sea.SurfaceHeight(b.body.transform.position);
                float above = box.max.y - surface, wide = Mathf.Max(box.size.x, box.size.z);
                // treading water: the head bone clear of the surface by the same band the player's SwimIdle uses (0.02 to 0.6 m), the whole
                // figure at least 0.15 m clear, and no wider than 1.3 m (a T-pose or a prone slab is wider)
                Animator an = b.body.GetComponentInChildren<Animator>();
                Transform head = an != null && an.isHuman ? an.GetBoneTransform(HumanBodyBones.Head) : null;
                float headUp = head != null ? head.position.y - surface : above - 0.12f;
                string w = !any ? "no renderers" : headUp < 0.05f || headUp > 0.65f ? $"head {headUp:F2} m off the water (want 0.05 to 0.65)" : above < 0.15f ? $"only {above:F2} m above the water" : wide > 1.3f ? $"{wide:F2} m wide on the surface" : null;
                if (w != null)
                {
                    bad++;
                    if (bad <= 3) why += $" [swimmer at {b.body.transform.position.x:F0},{b.body.transform.position.z:F0}: {w}]";
                }
            }
            return bad;
        }

        /// <summary>Tests: how high each beachgoer stands against the ground and the sea surface. Returns how many
        /// are wrong (underwater, floating above the water, sunk into the sand or hovering) and a description.</summary>
        public int Misplaced(out string why)
        {
            int bad = 0;
            why = "";
            foreach (Beachgoer b in m_people)
            {
                if (b.body == null || b.body.Dead) continue;
                Vector3 p = b.body.transform.position;
                float ground = Sea.GroundAt(p), surface = Sea.SurfaceHeight(p);
                string w = null;
                switch (b.role)
                {
                    case Role.Swim:
                        if (p.y < surface - SwimDepth - 0.35f) w = "under water";
                        else if (p.y > surface - SwimDepth + 0.35f) w = "floating above the water";
                        break;
                    case Role.Wade:
                        if (Mathf.Abs(p.y - ground) > 0.2f) w = "not on the sea floor";
                        else if (surface - ground > 1.5f) w = "in over their head";
                        else if (surface - ground < 0.05f) w = "not in the water";
                        break;
                    case Role.Sunbathe:
                        if (p.y - ground > 0.4f || p.y < ground - 0.05f) w = "not lying on the sand";
                        break;
                    default:
                        if (Mathf.Abs(p.y - ground) > 0.2f) w = "not standing on the sand";
                        else if (Sea.IsInWater(p + Vector3.up * 0.1f) && surface - ground > 0.3f) w = "on the sand job but in the sea";
                        break;
                }
                if (w != null)
                {
                    bad++;
                    if (bad <= 4) why += $" [{b.role} at {p.x:F0},{p.y:F2},{p.z:F0} ground {ground:F2} surface {surface:F2}: {w}]";
                }
            }
            return bad;
        }
    }
}
