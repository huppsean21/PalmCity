using System.Collections.Generic;
using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// Thunder and rain. Whatever draws the weather calls <see cref="Lightning"/> at the moment of a flash
    /// and sets <see cref="RainAmount"/>; the thunder then arrives after the time sound takes to travel from
    /// the strike (343 m/s), a sharp crack when close and a low roll when far, as in a real storm.
    /// </summary>
    public static class WeatherAudio
    {
        public const float SpeedOfSound = 343f;
        /// <summary>0 = dry, 1 = downpour. Drives the rain loops.</summary>
        public static float RainAmount;
        public static int Strikes { get; private set; }
        public static int ThundersPlayed { get; private set; }
        public static float LastFlashTime { get; private set; } = -1f;
        public static float LastThunderTime { get; private set; } = -1f;
        /// <summary>Seconds between the last flash and its thunder.</summary>
        public static float LastThunderDelay { get; private set; } = -1f;
        public static string LastThunderEvent { get; private set; }

        struct Pending { public float at, flash, volume; public string id; public Vector3 pos; }
        static readonly List<Pending> s_pending = new List<Pending>();

        public static void Reset() { s_pending.Clear(); RainAmount = 0f; }

        /// <summary>A lightning flash at this point in the sky. Returns the delay before its thunder.</summary>
        public static float Lightning(Vector3 strike)
        {
            Vector3 ear = Listener();
            float distance = Vector3.Distance(ear, strike);
            float delay = Mathf.Clamp(distance / SpeedOfSound, 0.08f, 14f);
            Strikes++;
            LastFlashTime = Time.time;
            bool near = distance < 700f;
            s_pending.Add(new Pending
            {
                at = Time.time + delay, flash = Time.time,
                volume = Mathf.Clamp(1.15f - distance / 4000f, 0.35f, 1f),
                id = near ? "Weather/ThunderNear" : "Weather/ThunderFar",
                // the sound comes from the strike's direction, placed at a fixed hearing distance
                pos = ear + (strike - ear).normalized * Mathf.Min(distance, 60f),
            });
            return delay;
        }

        public static Vector3 Listener() => Sfx.Ear;

        /// <summary>Plays thunder that is due. Called each frame by the ambience.</summary>
        public static void Tick()
        {
            for (int i = s_pending.Count - 1; i >= 0; i--)
            {
                Pending p = s_pending[i];
                if (Time.time < p.at)
                    continue;
                s_pending.RemoveAt(i);
                Sfx.PlayAt(p.id, p.pos, p.volume, 1f);
                ThundersPlayed++;
                LastThunderTime = Time.time;
                LastThunderDelay = Time.time - p.flash;
                LastThunderEvent = p.id;
                Sfx.Duck(0.75f, 2.5f);
            }
        }

        public static int PendingCount => s_pending.Count;
    }

    /// <summary>
    /// The sound of the place: downtown traffic and crowds by day, a quieter hum and far-off sirens at night,
    /// birds in the suburbs and crickets after dark, surf and gulls on the beach, wind, and rain. Beds
    /// cross-fade with where the player is and the hour, and close in (muffled and quieter) inside a car,
    /// like San Andreas' zone ambience.
    /// </summary>
    public class Ambience : MonoBehaviour
    {
        public static Ambience Instance { get; private set; }

        static readonly string[] Beds =
        {
            "Ambience/Downtown", "Ambience/DowntownNight", "Ambience/Walla", "Ambience/Suburb", "Ambience/Crickets",
            "Ambience/Beach", "Ambience/Wind", "Weather/Rain", "Weather/RainLight",
        };
        readonly Dictionary<string, AudioSource> m_beds = new Dictionary<string, AudioSource>();
        AudioLowPassFilter m_carFilter;
        float m_nextGull, m_nextBird, m_nextSiren, m_nextChatter;
        public string Zone { get; private set; } = "";
        /// <summary>Target level of each bed this frame (for tests and the debug overlay).</summary>
        public float Level(string bed) => m_beds.TryGetValue(bed, out AudioSource s) && s != null ? s.volume : 0f;
        public AudioSource Source(string bed) => m_beds.TryGetValue(bed, out AudioSource s) ? s : null;

        /// <summary>When set, ambience is computed for this spot instead of the player (tests).</summary>
        public Vector3? probe;
        public float? hourOverride;

        void Awake()
        {
            Instance = this;
            WeatherAudio.Reset();
            foreach (string bed in Beds)
            {
                AudioSource s = Sfx.AddLoop(gameObject, bed, false, 0f);
                s.Play();
                m_beds[bed] = s;
            }
            m_nextGull = Time.time + 4f;
            m_nextBird = Time.time + 3f;
            m_nextSiren = Time.time + 30f;
            m_nextChatter = Time.time + 8f;
        }

        void Update()
        {
            WeatherAudio.Tick();

            Game game = Game.Instance;
            PlayerController player = game != null ? game.Player : null;
            Vector3 p = probe ?? (player != null ? player.transform.position : Vector3.zero);
            float night = DayNight.Instance != null ? DayNight.Instance.Night01 : 0f;
            if (hourOverride.HasValue)
                night = hourOverride.Value < 6f || hourOverride.Value > 20f ? 1f : 0f;
            bool inCar = probe == null && player != null && player.CurrentCar != null;

            float half = CityBuilder.CitySize * 0.5f;
            float fromCentre = Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.z));
            float coast = half + CityBuilder.BeachWidth;
            float beach = Mathf.Clamp01((fromCentre - (coast - 150f)) / 150f);
            float downtown = (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(half * 0.32f, half * 0.6f, fromCentre))) * (1f - beach);
            float suburb = Mathf.Clamp01(1f - downtown - beach);
            float height = Mathf.Clamp01((p.y - 15f) / 80f);
            float rain = Mathf.Clamp01(WeatherAudio.RainAmount);
            Zone = beach > 0.5f ? "Beach" : downtown > 0.5f ? "Downtown" : "Suburb";

            // inside a car the world is closed out: quieter, and the top end gone
            float shut = inCar ? 0.45f : 1f;
            Set("Ambience/Downtown", downtown * (1f - night) * 0.55f * shut);
            Set("Ambience/DowntownNight", downtown * night * 0.5f * shut);
            Set("Ambience/Walla", downtown * (1f - night) * 0.22f * shut * (1f - rain * 0.7f));
            Set("Ambience/Suburb", suburb * (1f - night) * 0.4f * shut * (1f - rain * 0.6f));
            Set("Ambience/Crickets", (suburb + beach * 0.4f) * night * 0.38f * shut * (1f - rain));
            Set("Ambience/Beach", beach * 0.65f * shut);
            Set("Ambience/Wind", (0.1f + 0.18f * beach + 0.35f * height) * shut);
            Set("Weather/Rain", Mathf.Clamp01((rain - 0.4f) / 0.6f) * 0.7f * (inCar ? 0.8f : 1f));
            Set("Weather/RainLight", Mathf.Clamp01(rain / 0.4f) * (1f - Mathf.Clamp01((rain - 0.5f) / 0.5f)) * 0.55f);

            if (m_carFilter == null)
            {
                m_carFilter = gameObject.AddComponent<AudioLowPassFilter>();
                m_carFilter.cutoffFrequency = 22000f;
            }
            m_carFilter.cutoffFrequency = Mathf.MoveTowards(m_carFilter.cutoffFrequency, inCar ? 2200f : 22000f, 40000f * Time.deltaTime);

            if (probe != null || Time.timeScale == 0f)
                return;

            // spot sounds around the listener
            Vector3 ear = WeatherAudio.Listener();
            if (beach > 0.4f && night < 0.5f && rain < 0.5f && Time.time >= m_nextGull)
            {
                m_nextGull = Time.time + Random.Range(5f, 14f);
                Sfx.PlayAt("Ambience/Gulls", ear + Around(25f, 60f) + Vector3.up * 15f, 0.55f);
            }
            if (suburb > 0.5f && night < 0.4f && rain < 0.3f && Time.time >= m_nextBird)
            {
                m_nextBird = Time.time + Random.Range(6f, 16f);
                Sfx.PlayAt("Ambience/Birds", ear + Around(10f, 30f) + Vector3.up * 6f, 0.4f);
            }
            if (downtown > 0.4f && Time.time >= m_nextSiren)
            {
                // a far-off siren now and then, as in Los Santos at night
                m_nextSiren = Time.time + Random.Range(night > 0.5f ? 35f : 70f, night > 0.5f ? 80f : 150f);
                Sfx.PlayAt("Police/Siren", ear + Around(150f, 200f), 0.35f);
            }
        }

        static Vector3 Around(float min, float max)
        {
            Vector2 d = Random.insideUnitCircle.normalized * Random.Range(min, max);
            return new Vector3(d.x, 0f, d.y);
        }

        void Set(string bed, float level)
        {
            if (!m_beds.TryGetValue(bed, out AudioSource s) || s == null)
                return;
            float target = Mathf.Clamp01(level);
            s.volume = probe != null ? target : Mathf.MoveTowards(s.volume, target, 0.6f * Time.unscaledDeltaTime);
        }
    }
}
