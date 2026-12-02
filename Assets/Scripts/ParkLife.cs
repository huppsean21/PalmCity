using System.Collections.Generic;
using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// People on the spawn park's lawn and paths. The street crowd lives on the pavements and spawns out of sight
    /// beyond 30 m, and the spawn park has no pavement inside the camera's first 45 m, so the first view of the
    /// game was an empty lawn. Like San Andreas's parks, the park keeps its own strollers: walkers on the north-south
    /// path and across the open lawn between the trees, the shops and the gym, including the lawn by the gym itself.
    /// The path and the lawn areas follow the gym's real footprint (building, forecourt and car park), so people
    /// stroll the remaining grass instead of disappearing into the lot or the walls. They come from the same body
    /// pool as the street crowd (men and women, every build), scale with the crowd setting and the time of day, and
    /// are there whenever a player is near the park. They arrive the ambient-ring way (see AmbientRing): 25-60 m from
    /// the player and out of the camera's sight, never placed or steered to be in view.
    /// </summary>
    public class ParkLife : MonoBehaviour
    {
        class Stroller { public Pedestrian body; public Vector3 goal; public float speed, wait; public bool onPath; public float lane, dir; }

        public static ParkLife Instance { get; private set; }

        /// <summary>People strolling the park round one player at noon on Busy.</summary>
        public const int Base = 20;
        /// <summary>The park is lively when a player is this close to it (m from its middle), gone beyond Despawn.</summary>
        public const float Reach = 75f, Despawn = 110f, HalfSize = CityBuilder.BlockSize * 0.5f - 3f;

        readonly List<Stroller> m_people = new List<Stroller>();
        readonly List<Vector3> m_centres = new List<Vector3>();
        float m_nextSpawn;
        /// <summary>The gym in this park, and the north-south path's x (just east of its forecourt).</summary>
        Transform m_gym;
        float m_pathX;
        /// <summary>Tests: keep the park empty.</summary>
        public bool frozen;
        public int Target { get; private set; }
        Vector3 m_middle;

        void Awake() { Instance = this; }

        public int Count { get { int n = 0; foreach (Stroller s in m_people) if (s.body != null && !s.body.Dead) n++; return n; } }

        public IEnumerable<Pedestrian> Bodies() { foreach (Stroller s in m_people) if (s.body != null) yield return s.body; }

        static float Hour => Game.Instance != null && Game.Instance.Clock != null ? Game.Instance.Clock.hour : 12f;

        float FromPark(Vector3 p) { Vector3 d = p - m_middle; d.y = 0f; return d.magnitude; }

        void Update()
        {
            Pedestrians pool = Pedestrians.Instance;
            if (pool == null || !pool.Ready || !Density.HostSpawns || Game.Instance == null || Game.Instance.City == null)
                return;
            m_middle = Game.Instance.City.PlayerSpawn; m_middle.y = 0f;
            EnsureLayout();
            Density.Centres(m_centres);
            bool near = false;
            float nearest = float.MaxValue;
            foreach (Vector3 c in m_centres) { float d = FromPark(c); nearest = Mathf.Min(nearest, d); near |= d < Reach; }
            Target = frozen || pool.frozen || !near ? 0 : Mathf.RoundToInt(Base * Density.Level * Density.People(Hour));

            for (int i = m_people.Count - 1; i >= 0; i--)
            {
                Stroller s = m_people[i];
                if (s.body == null || !s.body.gameObject.activeSelf) { m_people.RemoveAt(i); continue; }
                bool excess = m_people.Count > Target && !Density.InView(s.body.transform.position);
                if (pool.frozen || frozen || nearest > Despawn || excess || (s.body.Dead && s.body.DeadFor > 15f))
                    Remove(i);
            }

            if (Time.time >= m_nextSpawn && m_people.Count < Target)
            {
                bool filling = m_people.Count < Target - 4;
                m_nextSpawn = Time.time + (filling ? 0f : 0.4f);
                for (int n = filling ? 4 : 1; n > 0 && m_people.Count < Target; n--)
                    if (!Spawn()) { m_nextSpawn = Time.time + 0.25f; break; }   // no hidden spot just now
            }

            float dt = Time.deltaTime;
            foreach (Stroller s in m_people)
                if (s.body != null && !s.body.Dead) Act(s, dt);
        }

        void Remove(int i)
        {
            Stroller s = m_people[i];
            m_people.RemoveAt(i);
            if (s.body != null && Pedestrians.Instance != null) Pedestrians.Instance.Return(s.body);
        }

        /// <summary>Everyone off the park (tests, a new game).</summary>
        public void Clear() { for (int i = m_people.Count - 1; i >= 0; i--) Remove(i); }

        /// <summary>True when a person could stand and walk through this spot: nothing but the ground there.</summary>
        static bool Clear2(Vector3 at)
        {
            foreach (Collider c in Physics.OverlapSphere(at + Vector3.up * 1.0f, 0.4f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (c.GetComponentInParent<Pedestrian>() != null || c.GetComponentInParent<PlayerController>() != null) continue;
                return false;
            }
            return true;
        }

        bool Walkable(Vector3 from, Vector3 to)
        {
            Vector3 d = to - from; d.y = 0f;
            int steps = Mathf.CeilToInt(d.magnitude / 1.5f);
            for (int i = 1; i <= steps; i++)
            {
                Vector3 p = from + d * (i / (float)steps);
                if (Reserved(p) || !Clear2(p)) return false;
            }
            return true;
        }

        /// <summary>
        /// The gym's #21 footprint, its forecourt and its car park (the same ground GrassFree
        /// keeps grass off) and the shop strips. Strollers stay off these and walk around them.
        /// </summary>
        bool Reserved(Vector3 at)
        {
            Vector3 gym = m_gym != null ? m_gym.position : m_middle + new Vector3(-8.5f, 0f, 0f);
            foreach (Rect r in GymFacade.GrassFree(gym))
            {
                var rr = new Rect(r.xMin - 0.3f, r.yMin - 0.3f, r.width + 0.6f, r.height + 0.6f);
                if (rr.Contains(new Vector2(at.x, at.z))) return true;
            }
            for (int i = 0; i < StreetLife.StripArea.GetLength(0); i++)
            {
                float x0 = m_middle.x + StreetLife.StripArea[i, 0], x1 = m_middle.x + StreetLife.StripArea[i, 1];
                float z0 = m_middle.z + StreetLife.StripArea[i, 2], z1 = m_middle.z + StreetLife.StripArea[i, 3];
                if (at.x >= x0 - 0.4f && at.x <= x1 + 0.4f && at.z >= z0 - 0.4f && at.z <= z1 + 0.4f)
                    return true;
            }
            return false;
        }

        bool OpenPark(Vector3 at) => !Reserved(at) && Clear2(at);

        /// <summary>
        /// After #21 the park's middle path sits on the gym's forecourt kerb and bollards.
        /// The path now runs on the open lawn just east of that, the full length of the park.
        /// </summary>
        void EnsureLayout()
        {
            if (m_gym == null)
            {
                GameObject go = GameObject.Find("Gym");
                if (go != null) m_gym = go.transform;
            }
            Vector3 gym = m_gym != null ? m_gym.position : m_middle + new Vector3(-8.5f, 0f, 0f);
            float east = float.NegativeInfinity;
            foreach (Rect r in GymFacade.GrassFree(gym))
                east = Mathf.Max(east, r.xMax);
            m_pathX = east + 2.5f;
        }

        Vector3 PathPoint(float z, float lane = float.NaN) => new Vector3(m_pathX + (float.IsNaN(lane) ? Random.Range(-2.1f, 2.1f) : Mathf.Clamp(lane + Random.Range(-0.3f, 0.3f), -2.1f, 2.1f)), CityBuilder.CurbHeight, m_middle.z + z);

        /// <summary>True when another stroller stands, or is bound, within r of this spot: people spread out instead of queuing up.</summary>
        bool Crowded(Vector3 at, Stroller self, float r = 3.5f)
        {
            foreach (Stroller o in m_people)
            {
                if (o == self || o.body == null) continue;
                Vector3 d = o.body.transform.position - at; d.y = 0f;
                if (d.sqrMagnitude < r * r) return true;
                d = o.goal - at; d.y = 0f;
                if (o.goal != Vector3.zero && d.sqrMagnitude < r * r) return true;
            }
            return false;
        }

        Vector3 LawnPoint()
        {
            for (int i = 0; i < 32; i++)
            {
                Vector3 p = m_middle + new Vector3(Random.Range(-HalfSize, HalfSize), CityBuilder.CurbHeight, Random.Range(-HalfSize, HalfSize));
                if (Mathf.Abs(p.x - m_pathX) > 3.3f && OpenPark(p)) return p;
            }
            return PathPoint(Random.Range(-HalfSize, HalfSize));
        }

        Vector3 AnyPoint(bool onPath, Stroller s = null) => onPath ? PathPoint(Random.Range(-HalfSize, HalfSize), s != null ? s.lane : float.NaN) : LawnPoint();

        /// <summary>The nearest player to the park (where the ring is measured from).</summary>
        Vector3 NearestPlayer(out bool any)
        {
            any = false;
            Vector3 best = Vector3.zero;
            float bd = float.MaxValue;
            foreach (Vector3 c in m_centres)
            {
                float d = FromPark(c);
                if (d < bd) { bd = d; best = c; any = true; }
            }
            return best;
        }

        /// <summary>
        /// Fill the park now (a concealed load, fade or long teleport). Strollers may stand in view. Does nothing
        /// while frozen, or while no player is near the park.
        /// </summary>
        public void FillAround()
        {
            Pedestrians pool = Pedestrians.Instance;
            if (pool == null || !pool.Ready || !Density.HostSpawns || frozen || pool.frozen) return;
            if (Game.Instance == null || Game.Instance.City == null) return;
            m_middle = Game.Instance.City.PlayerSpawn; m_middle.y = 0f;
            EnsureLayout();
            Density.Centres(m_centres);
            bool near = false;
            foreach (Vector3 c in m_centres) if (FromPark(c) < Reach) near = true;
            if (!near) return;
            Target = Mathf.RoundToInt(Base * Density.Level * Density.People(Hour));
            int guard = 40;
            while (m_people.Count < Target && guard-- > 0)
                if (!Spawn()) break;
        }

        bool Spawn()
        {
            Pedestrian body = Pedestrians.Instance.Borrow();
            if (body == null) return false;
            var s = new Stroller { body = body, speed = Random.Range(0.9f, 1.7f), onPath = Random.value < 0.3f,
                lane = Random.Range(-2.0f, 2.0f), dir = Random.value < 0.5f ? 1f : -1f };
            Vector3 at = Vector3.zero;
            // like the street crowd, people come into the park only where the camera cannot see them, 25-60 m from
            // the player (15 m when out of its view): San Andreas's ring, using the park's own path and lawn as the
            // valid places. No hidden spot this time: nobody arrives, and the next try is a moment later.
            Vector3 centre = NearestPlayer(out bool any);
            for (int i = 0; any && i < 40; i++)
            {
                s.onPath = Random.value < 0.3f;
                Vector3 c = AnyPoint(s.onPath, s);
                if (AmbientRing.CanSpawn(c, centre, i >= 24) && Clear2(c) && (!Crowded(c, s) || i > 30)) { at = c; break; }
            }
            if (at == Vector3.zero)
            {
                Pedestrians.Instance.Return(body);
                return false;
            }
            // some stand and talk in twos on the lawn, facing each other, for a good while
            Pedestrian mate = null; Vector3 mateAt = Vector3.zero;
            if (!s.onPath && m_people.Count + 1 < Target && Random.value < 0.22f)
            {
                Vector3 off = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * 1.3f;
                mateAt = at + off;
                if (Clear2(mateAt) && Walkable(at, mateAt) && AmbientRing.CanSpawn(mateAt, centre, true)) mate = Pedestrians.Instance.Borrow();
            }
            Quaternion face = mate != null ? Quaternion.LookRotation(mateAt - at) : Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            body.transform.SetPositionAndRotation(at, face);
            body.AmbientFrame = Time.frameCount;
            body.AmbientOpen = !AmbientRing.Concealed;
            body.AmbientCovered = AmbientRing.ScreenCovered;
            s.goal = NextGoal(s, at);
            if (mate != null)
            {
                s.wait = Random.Range(20f, 50f);
                var m2 = new Stroller { body = mate, speed = Random.Range(1.0f, 1.5f), wait = s.wait + Random.Range(-3f, 3f), lane = s.lane, dir = s.dir };
                mate.transform.SetPositionAndRotation(mateAt, Quaternion.LookRotation(at - mateAt));
                mate.AmbientFrame = Time.frameCount;
                mate.AmbientOpen = !AmbientRing.Concealed;
                mate.AmbientCovered = AmbientRing.ScreenCovered;
                m2.goal = NextGoal(m2, mateAt);
                m_people.Add(m2);
            }
            m_people.Add(s);
            return true;
        }

        Vector3 NextGoal(Stroller s, Vector3 from)
        {
            for (int i = 0; i < 10; i++)
            {
                Vector3 g;
                if (s.onPath)
                {
                    // along the path in their own direction and lane, then back the other way
                    float z = m_middle.z + s.dir * Random.Range(HalfSize * 0.5f, HalfSize);
                    g = PathPoint(z, s.lane);
                }
                else g = LawnPoint();
                if (Vector3.Distance(g, from) > 4f && (!Crowded(g, s) || i > 6) && Walkable(from, g)) return g;
            }
            return from;
        }

        void Act(Stroller s, float dt)
        {
            Pedestrian p = s.body;
            Vector3 pos = p.transform.position;
            if (s.wait > 0f)
            {
                s.wait -= dt;
                p.ScriptedHold(pos, pos + p.transform.forward, dt);
                return;
            }
            if (p.ScriptedStep(s.goal, s.speed, CityBuilder.CurbHeight, dt))
            {
                // now and then stop a while (a look round, a phone call), then on to somewhere else
                if (Random.value < 0.5f) s.wait = Random.Range(3f, 12f);
                if (s.onPath && Mathf.Abs(p.transform.position.z - m_middle.z) > HalfSize * 0.45f) s.dir = -s.dir;
                s.goal = NextGoal(s, p.transform.position);
            }
        }
    }
}
