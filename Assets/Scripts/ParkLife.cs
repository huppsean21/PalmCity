using System.Collections.Generic;
using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// People on the spawn park's lawn and paths. The street crowd lives on the pavements and spawns out of sight
    /// beyond 30 m, and the spawn park has no pavement inside the camera's first 45 m, so the first view of the
    /// game was an empty lawn. Like San Andreas's parks, the park keeps its own strollers: walkers on the north-south
    /// path and across the lawn between the trees, the shops and the gym. They come from the same body pool as the
    /// street crowd (men and women, every build), scale with the crowd setting and the time of day, and are
    /// there whenever a player is near the park.
    /// </summary>
    public class ParkLife : MonoBehaviour
    {
        class Stroller { public Pedestrian body; public Vector3 goal; public float speed, wait; public bool onPath; }

        public static ParkLife Instance { get; private set; }

        /// <summary>People strolling the park round one player at noon on Busy.</summary>
        public const int Base = 20;
        /// <summary>The park is lively when a player is this close to it (m from its middle), gone beyond Despawn.</summary>
        public const float Reach = 75f, Despawn = 110f, HalfSize = CityBuilder.BlockSize * 0.5f - 3f;

        readonly List<Stroller> m_people = new List<Stroller>();
        readonly List<Vector3> m_centres = new List<Vector3>();
        float m_nextSpawn;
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
                for (int n = filling ? 4 : 1; n > 0 && m_people.Count < Target; n--) Spawn();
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
                if (!Clear2(from + d * (i / (float)steps))) return false;
            return true;
        }

        Vector3 PathPoint(float z) => m_middle + new Vector3(Random.Range(-2.1f, 2.1f), CityBuilder.CurbHeight, z);

        Vector3 LawnPoint()
        {
            for (int i = 0; i < 12; i++)
            {
                Vector3 p = m_middle + new Vector3(Random.Range(-HalfSize, HalfSize), CityBuilder.CurbHeight, Random.Range(-HalfSize, HalfSize));
                if (Mathf.Abs(p.x - m_middle.x) > 3.3f && Clear2(p)) return p;
            }
            return PathPoint(Random.Range(-HalfSize, HalfSize));
        }

        /// <summary>True when the game camera sees this spot from 8-42 m with nothing in the way (trees, kiosks).</summary>
        static bool Seen(Vector3 at)
        {
            Camera cam = Camera.main;
            if (cam == null) return false;
            Vector3 chest = at + Vector3.up * 1.2f;
            Vector3 v = cam.WorldToViewportPoint(chest);
            if (v.z < 8f || v.z > 42f || v.x < 0.04f || v.x > 0.96f || v.y < 0.04f || v.y > 0.96f) return false;
            return !Physics.Linecast(cam.transform.position, chest, ~0, QueryTriggerInteraction.Ignore);
        }

        Vector3 AnyPoint(bool onPath) => onPath ? PathPoint(Random.Range(-HalfSize, HalfSize)) : LawnPoint();

        void Spawn()
        {
            Pedestrian body = Pedestrians.Instance.Borrow();
            if (body == null) return;
            var s = new Stroller { body = body, speed = Random.Range(1.0f, 1.6f), onPath = Random.value < 0.65f };
            Vector3 at = Vector3.zero;
            // the first people to fill an empty park (arriving, or a new game) are placed where the camera sees them,
            // as the park would already be busy; later arrivals come in out of sight
            if (m_people.Count < Target * 0.75f)
            {
                for (int i = 0; i < 30; i++)
                {
                    s.onPath = Random.value < 0.5f;
                    Vector3 c = AnyPoint(s.onPath);
                    if (Seen(c) && Clear2(c)) { at = c; break; }
                }
            }
            for (int i = 0; at == Vector3.zero && i < 10; i++)
            {
                at = s.onPath ? PathPoint(Random.Range(-HalfSize, HalfSize)) : LawnPoint();
                Vector3 near = Game.Instance.Player.transform.position;
                // nobody pops up close in front of the camera
                if (!(Density.InView(at) && Vector3.Distance(at, near) < 14f) && Clear2(at)) break;
            }
            body.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            s.goal = NextGoal(s, at);
            m_people.Add(s);
        }

        Vector3 NextGoal(Stroller s, Vector3 from)
        {
            // someone out of the camera's sight often strolls back into it, so the park stays in view
            if (s.body != null && !Seen(from) && Random.value < 0.6f)
            {
                for (int i = 0; i < 10; i++)
                {
                    Vector3 g = AnyPoint(s.onPath);
                    if (Seen(g) && Vector3.Distance(g, from) > 4f && Walkable(from, g)) return g;
                }
            }
            for (int i = 0; i < 6; i++)
            {
                Vector3 g;
                if (s.onPath)
                {
                    // up or down the path, mostly to near its far end
                    float z = m_middle.z + (Random.value < 0.5f ? 1f : -1f) * Random.Range(10f, HalfSize);
                    g = PathPoint(z);
                }
                else g = LawnPoint();
                if (Vector3.Distance(g, from) > 4f && Walkable(from, g)) return g;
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
                if (Random.value < 0.3f) s.wait = Random.Range(2f, 7f);
                s.goal = NextGoal(s, p.transform.position);
            }
        }
    }
}
