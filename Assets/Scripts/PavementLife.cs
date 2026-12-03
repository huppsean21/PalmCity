using System.Collections.Generic;
using UnityEngine;

namespace PalmCity
{
    /// <summary>Where people hang out on the pavements: benches, bus shelters and the pavement in front of the shops. Filled in while the city is built (world
    /// positions at that moment), used by <see cref="PavementLife"/>.</summary>
    public static class Hangouts
    {
        public enum Kind { Bench, BusStop, Shopfront }
        public struct Spot { public Vector3 pos, facing; public Kind kind; public float width; }
        public static readonly List<Spot> Spots = new List<Spot>();
        public static void Reset() { Spots.Clear(); }
        public static void Add(Kind kind, Vector3 pos, Vector3 facing, float width)
        {
            facing.y = 0f;
            if (facing.sqrMagnitude < 0.01f) facing = Vector3.forward;
            Spots.Add(new Spot { pos = pos, facing = facing.normalized, kind = kind, width = width });
        }
        public static int Count(Kind k) { int n = 0; foreach (Spot s in Spots) if (s.kind == k) n++; return n; }
    }

    /// <summary>
    /// Urbanize-style ambient life: people doing things on the pavements, filled from the same pool as the walkers whenever a player is near. Pals chat in twos and
    /// threes facing each other and gesture now and then, others sit on benches and bus-shelter seats, lean on the shopfront or wait at the bus stop. Spawns out of
    /// sight, respects the crowd setting (Density), busy by day, a few at night. Bodies are the pool's adult pedestrians; nothing here makes a new kind of person.
    /// </summary>
    public class PavementLife : MonoBehaviour
    {
        public enum Role { Chat, Sit, Lean, Wait }

        class Person
        {
            public Pedestrian body;
            public Role role;
            public Vector3 pos, look;      // where they stand/sit, and the point they face
            public int spot, group;
            public float next, phase;
            public float tilt;
        }

        public static PavementLife Instance { get; private set; }
        /// <summary>People hanging out around one player at midday on Busy.</summary>
        public const int Base = 26;
        public const float Reach = 130f, Despawn = 170f;
        /// <summary>Tests: keep the pavements empty.</summary>
        public bool frozen;
        /// <summary>Tests: groups may form in sight of the camera.</summary>
        public bool spawnInView;
        /// <summary>Tests: nothing spawns or goes away on its own (people are placed with ForceSpawn).</summary>
        public bool manualOnly;
        public int Gestures { get; private set; }
        public int Target { get; private set; }

        readonly List<Person> m_people = new List<Person>();
        readonly List<Vector3> m_centres = new List<Vector3>();
        readonly HashSet<int> m_taken = new HashSet<int>();
        float m_nextSpawn; int m_groups;

        void Awake() { Instance = this; }

        static float Hour => Game.Instance != null && Game.Instance.Clock != null ? Game.Instance.Clock.hour : 12f;

        static float Daylight(float hour)
        {
            hour = Mathf.Repeat(hour, 24f);
            return hour < 5f || hour > 23.5f ? 0.15f : hour < 8f ? Mathf.Lerp(0.3f, 1f, (hour - 5f) / 3f) : hour > 21f ? Mathf.Lerp(1f, 0.3f, (hour - 21f) / 3f) : 1f;
        }

        public int Count => m_people.Count;
        public IReadOnlyList<Hangouts.Spot> SpotList => Hangouts.Spots;
        public int CountRole(Role r) { int n = 0; foreach (Person p in m_people) if (p.body != null && p.role == r) n++; return n; }

        /// <summary>Every person's body, role and where they should be (tests and pictures).</summary>
        public IEnumerable<(Pedestrian body, Role role, Vector3 pos, Vector3 look, int group)> All()
        {
            foreach (Person p in m_people) if (p.body != null) yield return (p.body, p.role, p.pos, p.look, p.group);
        }

        void Update()
        {
            Pedestrians pool = Pedestrians.Instance;
            if (pool == null || !pool.Ready || !Density.HostSpawns) return;
            if (manualOnly) { float mdt = Time.deltaTime; foreach (Person mp in m_people) if (mp.body != null && !mp.body.Dead) Act(mp, mdt); return; }
            Density.Centres(m_centres);
            Target = frozen ? 0 : Density.Total(m_centres, c => Mathf.RoundToInt(Base * Density.Level * Daylight(Hour)));

            for (int i = m_people.Count - 1; i >= 0; i--)
            {
                Person p = m_people[i];
                if (p.body == null || !p.body.gameObject.activeSelf) { Remove(i); continue; }
                float d = Density.Nearest(m_centres, p.pos);
                bool excess = m_people.Count > Target && !Density.InView(p.pos);
                if (d > Despawn || excess || (p.body.Dead && p.body.DeadFor > 15f)) Remove(i);
            }

            if (Time.time >= m_nextSpawn && m_centres.Count > 0 && Hangouts.Spots.Count > 0)
            {
                bool filling = m_people.Count < Target - 4;
                m_nextSpawn = Time.time + (filling ? 0f : 0.5f);
                for (int n = filling ? 4 : 1; n > 0 && m_people.Count < Target; n--)
                    TrySpawnGroup();
            }

            float dt = Time.deltaTime;
            foreach (Person p in m_people)
                if (p.body != null && !p.body.Dead) Act(p, dt);
        }

        bool TrySpawnGroup()
        {
            for (int tries = 0; tries < 12; tries++)
            {
                int si = Random.Range(0, Hangouts.Spots.Count);
                if (m_taken.Contains(si)) continue;
                Hangouts.Spot s = Hangouts.Spots[si];
                float d = Density.Nearest(m_centres, s.pos);
                if (d > Reach || d < 20f) continue;
                if (!spawnInView && Density.InView(s.pos) && d < Density.PeopleUnseen) continue;   // appear out of sight, or from far off
                return Spawn(si, s, null);
            }
            return false;
        }

        Person Make(int si, Role role, Vector3 pos, Vector3 look, float tilt = 0f)
        {
            Pedestrian body = Pedestrians.Instance.Borrow();
            if (body == null) return null;
            var p = new Person { body = body, role = role, pos = pos, look = look, spot = si, group = m_groups, phase = Random.value * 10f, tilt = tilt, next = Time.time + Random.Range(1f, 4f) };
            body.transform.position = pos;
            body.transform.rotation = Quaternion.LookRotation(Flat(look - pos));
            if (role == Role.Sit) body.ScriptedSeated(true);
            m_people.Add(p);
            return p;
        }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v.sqrMagnitude < 0.01f ? Vector3.forward : v; }

        /// <summary>Tests: a group at a chosen spot now (a shopfront spot takes Role.Chat or Role.Lean). Returns how many people it made.</summary>
        public int ForceSpawn(int si, Role? role)
        {
            int before = m_people.Count;
            if (si >= 0 && si < Hangouts.Spots.Count) Spawn(si, Hangouts.Spots[si], role);
            return m_people.Count - before;
        }

        bool Spawn(int si, Hangouts.Spot s, Role? force)
        {
            Vector3 right = Vector3.Cross(Vector3.up, s.facing);   // along the bench / shopfront
            m_groups++;
            int made = 0;
            switch (s.kind)
            {
                case Hangouts.Kind.Bench:
                {
                    // one or two sitting, facing the way the bench faces; seat top is 0.45 m
                    int n = Random.value < 0.55f ? 1 : 2;
                    for (int k = 0; k < n; k++)
                    {
                        Vector3 at = s.pos + right * ((n == 1 ? 0f : (k - 0.5f) * 0.8f) + Random.Range(-0.1f, 0.1f));
                        at.y = s.pos.y + SeatDrop(0.45f);
                        if (Make(si, Role.Sit, at, at + s.facing * 5f) != null) made++;
                    }
                    break;
                }
                case Hangouts.Kind.BusStop:
                {
                    // waiting under the shelter: one on the seat, the rest standing, all looking up the road
                    int n = Random.Range(1, 4);
                    for (int k = 0; k < n; k++)
                    {
                        Vector3 slot = s.pos + right * ((k - (n - 1) * 0.5f) * 1.0f);
                        bool sit = k == 0 && Random.value < 0.5f;
                        Vector3 at = sit ? slot + s.facing * -0.8f : slot + s.facing * 0.5f;
                        at.y = s.pos.y + (sit ? SeatDrop(0.53f) : 0f);
                        Vector3 look = at + s.facing * 3f + right * Random.Range(-14f, 14f);
                        if (Make(si, sit ? Role.Sit : Role.Wait, at, look) != null) made++;
                    }
                    break;
                }
                default:
                {
                    float roll = force == Role.Lean ? 1f : force == Role.Chat ? 0f : Random.value;
                    if (roll < 0.62f)
                    {
                        // two or three pals in a ring, facing each other
                        int n = Random.value < 0.6f ? 2 : 3;
                        Vector3 centre = s.pos + s.facing * 0.6f + right * Random.Range(-0.4f, 0.4f);
                        float a0 = Random.Range(0f, 360f);
                        for (int k = 0; k < n; k++)
                        {
                            float a = (a0 + k * 360f / n) * Mathf.Deg2Rad;
                            Vector3 at = centre + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (n == 2 ? 0.55f : 0.7f);
                            at.y = s.pos.y;
                            if (Make(si, Role.Chat, at, centre) != null) made++;
                        }
                    }
                    else
                    {
                        // leaning on the shopfront, back to the wall, watching the street
                        Vector3 at = s.pos - s.facing * (s.width > 0f ? 0.9f : 0.9f) + right * Random.Range(-1.5f, 1.5f);
                        at.y = s.pos.y;
                        if (Make(si, Role.Lean, at, at + s.facing * 6f + right * Random.Range(-6f, 6f), -9f) != null) made++;
                    }
                    break;
                }
            }
            if (made > 0) m_taken.Add(si);
            return made > 0;
        }

        /// <summary>The seated pose is drawn with the body root at the hips' height above the seat: the root sits this far under the seat top. A first guess, judged from the still.</summary>
        static float SeatDrop(float seatTop) => seatTop - (CharacterAnimator.SeatedHipHeight - CharacterAnimator.HipClearance);   // the same root-to-seat offset the drivers use (0.43)

        void Act(Person p, float dt)
        {
            Pedestrian b = p.body;
            switch (p.role)
            {
                case Role.Chat:
                    b.ScriptedHold(p.pos, p.look, dt);
                    if (Time.time > p.next) { b.Gesture(); Gestures++; p.next = Time.time + Random.Range(2.5f, 6f) + p.phase * 0.1f; }
                    break;
                case Role.Sit:
                    b.transform.position = p.pos;
                    b.transform.rotation = Quaternion.RotateTowards(b.transform.rotation, Quaternion.LookRotation(Flat(p.look - p.pos)), 180f * dt);
                    break;
                case Role.Lean:
                    b.transform.position = p.pos;
                    b.transform.rotation = Quaternion.LookRotation(Flat(p.look - p.pos)) * Quaternion.Euler(p.tilt, 0f, 0f);
                    break;
                default:
                    // waiting: stands, shifts the way it faces now and then, looks up the road
                    if (Time.time > p.next) { p.look = p.pos + Quaternion.Euler(0f, Random.Range(-35f, 35f), 0f) * Flat(p.look - p.pos) .normalized * 4f; p.next = Time.time + Random.Range(3f, 8f); }
                    b.ScriptedHold(p.pos, p.look, dt);
                    break;
            }
        }

        void Remove(int i)
        {
            Person p = m_people[i];
            m_people.RemoveAt(i);
            bool last = true;
            foreach (Person o in m_people) if (o.spot == p.spot) { last = false; break; }
            if (last) m_taken.Remove(p.spot);
            if (p.body != null && Pedestrians.Instance != null) Pedestrians.Instance.Return(p.body);
        }

        /// <summary>Everyone off the pavements (tests, a new game).</summary>
        public void Clear()
        {
            for (int i = m_people.Count - 1; i >= 0; i--) Remove(i);
            m_taken.Clear();
        }
    }
}
