using System.Collections.Generic;
using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// How busy the streets are. San Andreas keeps a ring of people and traffic around the player, busier
    /// downtown and at rush hour, thinner at night, and recycles them as the player moves on. This works out
    /// how many people and cars each player's ring should carry right now; Pedestrians and Traffic fill the
    /// rings from their pools. The player picks the overall level in the pause menu (saved between sessions).
    /// Online, only the host spawns: these targets are worked out from every player's position, and the
    /// spawners run only where <see cref="HostSpawns"/> is true.
    /// </summary>
    public static class Density
    {
        /// <summary>Pause menu choices: a multiplier on the San Andreas-like baseline.</summary>
        public static readonly float[] Steps = { 0.3f, 0.6f, 1f, 1.25f };
        public static readonly string[] StepNames = { "Light", "Normal", "Busy (San Andreas)", "Packed" };
        public const int DefaultStep = 2;
        public const int MaxStep = 3;

        /// <summary>People and traffic cars around one player at noon, mid-city, on Busy.</summary>
        public const int PeopleBase = 78, CarsBase = 38;

        /// <summary>The ring: people appear between these distances from a player and go when further than PeopleDespawn
        /// (or out of sight beyond PeopleUnseen); cars likewise.</summary>
        public const float CarsSpawnMin = 70f, CarsSpawnMax = 240f, CarsDespawn = 290f;

        /// <summary>
        /// San Andreas's ambient people sit close round the player: they appear 25-60 m away (15 m when outside the
        /// camera's view), only where the camera can't see them, and go once past about 85 m or unseen for a while.
        /// <see cref="LegacyRing"/> is the earlier, wider ring (30-125 m, gone at 160 m), kept only so a test can
        /// measure frame time against it.
        /// </summary>
        public static bool LegacyRing;
        public static float PeopleSpawnMin => LegacyRing ? 30f : 25f;
        public static float PeopleSpawnMinBehind => LegacyRing ? 30f : 15f;
        public static float PeopleSpawnMax => LegacyRing ? 125f : 60f;
        public static float PeopleSpawnFar => LegacyRing ? 125f : 85f;
        public static float PeopleDespawn => LegacyRing ? 160f : 85f;
        public static float PeopleUnseen => LegacyRing ? 95f : 55f;
        /// <summary>Seconds out of sight beyond PeopleUnseen before someone is recycled (new ring only).</summary>
        public const float PeopleUnseenFor = 12f;

        const string PrefKey = "PalmCity.Density";
        static int s_step = -1;

        /// <summary>The chosen level (index into Steps). Saved between sessions.</summary>
        public static int Step
        {
            get
            {
                if (s_step < 0) s_step = Mathf.Clamp(PlayerPrefs.GetInt(PrefKey, DefaultStep), 0, Steps.Length - 1);
                return s_step;
            }
            set
            {
                s_step = Mathf.Clamp(value, 0, Steps.Length - 1);
                PlayerPrefs.SetInt(PrefKey, s_step);
                PlayerPrefs.Save();
            }
        }

        /// <summary>Tests: a level to use without touching the saved setting (below zero: the setting).</summary>
        public static int TestStep = -1;
        static int Current => TestStep >= 0 ? Mathf.Min(TestStep, Steps.Length - 1) : Step;
        public static float Level => Steps[Current];
        public static string Label => StepNames[Current];

        /// <summary>Steps to the next level (wrapping) and saves it.</summary>
        public static void Cycle() { Step = (Step + 1) % Steps.Length; }

        /// <summary>True where people and traffic are spawned: offline always; online, only on the host.</summary>
        public static bool HostSpawns => PlayerState.Local == null || PlayerState.Local.HasAuthority;

        /// <summary>Downtown (the middle of the old city) is busier than its edges; each district has its own level
        /// (the beach strip as busy as downtown, the hood a little less, docks and the airport thin, farmland sparse).</summary>
        public static float Area(Vector3 at) => Zone(at, true);
        public static float AreaCars(Vector3 at) => Zone(at, false);

        static float Zone(Vector3 at, bool people)
        {
            StreetGrid g = RoadNet.Nearest(at);
            if (g == null || g == RoadNet.Core)
                return CoreArea(at);
            float level = people ? g.people : g.cars;
            // out on a bridge or in open country, away from any street: thinner still
            float d = g.Distance(at);
            return d > 60f ? level * 0.3f : level;
        }

        static float CoreArea(Vector3 at)
        {
            Vector3 centre = Traffic.Node(CityBuilder.Blocks / 2, CityBuilder.Blocks / 2)
                + new Vector3(CityBuilder.BlockSize + CityBuilder.RoadWidth, 0f, CityBuilder.BlockSize + CityBuilder.RoadWidth) * 0.5f;
            float half = (CityBuilder.Blocks + 1) * (CityBuilder.BlockSize + CityBuilder.RoadWidth) * 0.5f;
            at.y = 0f; centre.y = 0f;
            return Mathf.Lerp(1.15f, 0.8f, Mathf.Clamp01(Vector3.Distance(at, centre) / half));
        }

        /// <summary>Through the day: thin at night, busiest at the morning and evening rush.</summary>
        public static float People(float hour)
        {
            hour = Mathf.Repeat(hour, 24f);
            if (hour < 5f) return 0.4f;
            if (hour < 7f) return Mathf.Lerp(0.4f, 0.9f, (hour - 5f) / 2f);
            if (hour < 9f) return 1.1f;
            if (hour < 17f) return 1f;
            if (hour < 19f) return 1.12f;
            if (hour < 22f) return Mathf.Lerp(1f, 0.6f, (hour - 19f) / 3f);
            return Mathf.Lerp(0.6f, 0.4f, (hour - 22f) / 2f);
        }

        public static float Cars(float hour)
        {
            hour = Mathf.Repeat(hour, 24f);
            if (hour < 5f) return 0.45f;
            if (hour < 7f) return Mathf.Lerp(0.45f, 0.95f, (hour - 5f) / 2f);
            if (hour < 9f) return 1.15f;
            if (hour < 16f) return 1f;
            if (hour < 19f) return 1.15f;
            if (hour < 23f) return Mathf.Lerp(1f, 0.55f, (hour - 19f) / 4f);
            return 0.5f;
        }

        static float Hour => Game.Instance != null && Game.Instance.Clock != null ? Game.Instance.Clock.hour : 12f;

        /// <summary>How many people one player's ring should hold right now.</summary>
        public static int PeopleNear(Vector3 at) => Mathf.RoundToInt(PeopleBase * Level * Area(at) * People(Hour));
        /// <summary>How many traffic cars one player's ring should hold right now.</summary>
        public static int CarsNear(Vector3 at) => Mathf.RoundToInt(CarsBase * Level * AreaCars(at) * Cars(Hour));

        /// <summary>Every player's position (rings overlap when players are close, so the total is capped).</summary>
        public static void Centres(List<Vector3> into)
        {
            into.Clear();
            foreach (PlayerState p in PlayerState.All)
                if (p != null && p.Controller != null) into.Add(p.Position);
            if (into.Count == 0 && Game.Instance != null && Game.Instance.Player != null)
                into.Add(Game.Instance.Player.transform.position);
        }

        /// <summary>Total target over all players: the first ring in full, each extra player adds up to 60% more.</summary>
        public static int Total(List<Vector3> centres, System.Func<Vector3, int> perPlayer)
        {
            int total = 0;
            for (int i = 0; i < centres.Count; i++)
                total += i == 0 ? perPlayer(centres[i]) : Mathf.RoundToInt(perPlayer(centres[i]) * 0.6f);
            return total;
        }

        /// <summary>Distance from a point to the nearest player.</summary>
        public static float Nearest(List<Vector3> centres, Vector3 at)
        {
            float best = float.MaxValue;
            foreach (Vector3 c in centres)
                best = Mathf.Min(best, Vector3.Distance(c, at));
            return best;
        }

        /// <summary>True when the local camera could see a point (roughly: in front and inside the view).</summary>
        public static bool InView(Vector3 at)
        {
            Camera cam = Camera.main;
            if (cam == null) return false;
            Vector3 v = cam.WorldToViewportPoint(at + Vector3.up);
            return v.z > 0f && v.x > -0.15f && v.x < 1.15f && v.y > -0.15f && v.y < 1.15f;
        }
    }
}
