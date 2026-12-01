using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

namespace PalmCity
{
    /// <summary>
    /// The game's sound. Every sound is an event named after its folder under Resources/Audio
    /// (for example "Footsteps/Grass" or "Police/Radio"); playing an event picks one of the recordings in
    /// that folder, never the same one twice running, and routes it through the AudioMixer group for its
    /// kind (SFX, Ambience, Vehicles, Voice, Music). World sounds are 3D: they come from where they happen
    /// and fade with distance. Voices duck the ambience and music, the way San Andreas drops the street
    /// bed under a line of dialogue.
    /// </summary>
    public static class Sfx
    {
        public enum Group { Sfx, Ambience, Vehicles, Voice, Music }

        /// <summary>Every sound event in the game. The smoke test checks each one resolves to real clips.</summary>
        public static readonly string[] Events =
        {
            // vehicles
            "Vehicles/EngineStart", "Vehicles/EngineStop", "Vehicles/Gear", "Vehicles/Skid", "Vehicles/CrashLight", "Vehicles/CrashHeavy",
            "Vehicles/HornCar", "Vehicles/HornTruck", "Vehicles/DoorOpen", "Vehicles/DoorClose", "Vehicles/DoorSlam",
            "Vehicles/Handbrake", "Vehicles/Alarm", "Vehicles/Explosion", "Vehicles/Struggle", "Vehicles/Freewheel",
            // feet
            "Footsteps/Concrete", "Footsteps/Grass", "Footsteps/Sand", "Footsteps/Wood", "Footsteps/Metal", "Footsteps/Water",
            "Footsteps/Carpet", "Footsteps/Land",
            // fighting and guns
            "Melee/Whoosh", "Melee/Hit", "Melee/HitHeavy", "Melee/BodyFall",
            "Weapons/Pistol", "Weapons/Shotgun", "Weapons/SMG", "Weapons/Reload", "Weapons/DryFire", "Weapons/Ricochet",
            "Weapons/Impact", "Weapons/Glass", "Weapons/Switch",
            // voices
            // (a plain name is a man's voice, F a woman's)
            "Voice/Grunt", "Voice/Pain", "Voice/PainF", "Voice/Insult", "Voice/InsultF", "Voice/Flee", "Voice/FleeF",
            "Voice/Chatter", "Voice/ChatterF", "Voice/Scream", "Voice/ScreamF", "Voice/Laugh", "Voice/LaughF",
            "Voice/Victim", "Voice/VictimF", "Voice/Hey", "Voice/HeyF", "Voice/Jacker", "Voice/Panic",
            "Voice/ComplimentF", "Voice/DissF", "Voice/AcceptF", "Voice/RefuseF", "Voice/PrivateF",
            "Voice/Compliment", "Voice/Diss", "Voice/CallCops", "Voice/CallCopsF", "Voice/Cop",
            "Voice/Gang", "Voice/GangF", "Voice/NearMiss", "Voice/NearMissF", "Voice/Point", "Voice/PointF",
            "Voice/Bump", "Voice/BumpF", "Voice/Turf", "Voice/TurfF", "Voice/Snub", "Voice/SnubF",
            "Voice/Thug", "Voice/ThugF", "Voice/FlirtyF", "Voice/Nice", "Voice/NiceF", "Voice/AttitudeF",
            "Voice/HoodIn", "Voice/HoodInF",
            // police
            "Police/Siren", "Police/Radio", "Police/Dispatch", "Police/Megaphone", "Police/Heli",
            // world beds
            "Ambience/Downtown", "Ambience/DowntownNight", "Ambience/Suburb", "Ambience/Crickets", "Ambience/Beach",
            "Ambience/Wind", "Ambience/Walla", "Ambience/Gulls", "Ambience/Birds",
            // weather and water
            "Weather/Rain", "Weather/RainLight", "Weather/ThunderNear", "Weather/ThunderFar",
            "Water/Splash", "Water/SplashBig", "Water/Swim", "Water/Underwater",
            // gym hooks
            "Gym/Weights", "Gym/Rack", "Gym/Treadmill", "Gym/Bag", "Gym/Effort", "Gym/Line",
            // fade-to-black scenes: suggestive, never graphic
            "Intimate/Creak", "Intimate/Kiss", "Intimate/Giggle", "Intimate/Line", "Intimate/Murmur", "Intimate/Rock",
            // interface
            "UI/Click", "UI/Confirm", "UI/Back", "UI/Error", "UI/Cheat", "UI/Pickup", "UI/Passed", "UI/Save",
        };

        /// <summary>Engine sound sets; each has idle, low, med and high loops recorded at rising revs.</summary>
        public static readonly string[] EngineSets = { "Sedan", "Muscle", "Sports", "Truck", "Bike", "Scooter" };
        public static readonly string[] EngineLayers = { "Idle", "Low", "Med", "High" };

        // old names kept so older code and checks still read naturally
        public static AudioClip Engine, Skid, Horn, Wind, Ocean;
        public static AudioClip Step, Land, Door, Cheat, Blip, Crash, Splash, Shot;

        /// <summary>Counts footsteps played, so the automated test can check them.</summary>
        public static int StepsPlayed { get; private set; }
        /// <summary>The surface of the last footstep ("Footsteps/Grass" and so on).</summary>
        public static string LastStep { get; private set; }
        public static int Played { get; private set; }
        public static string LastEvent { get; private set; }
        /// <summary>Every event heard at least once this session (for tests).</summary>
        public static readonly HashSet<string> Heard = new HashSet<string>();
        /// <summary>The voice that played the last event.</summary>
        public static AudioSource LastSource { get; private set; }

        public static bool Ready => s_source != null;
        public static AudioMixer Mixer { get; private set; }

        static AudioListener s_listener;
        static int s_lookedFrame = -1;
        /// <summary>Where the listener (the camera's ears) is.</summary>
        public static Vector3 Ear
        {
            get
            {
                if ((s_listener == null || !s_listener.isActiveAndEnabled) && s_lookedFrame != Time.frameCount)
                {
                    s_lookedFrame = Time.frameCount;   // at most one search a frame, however many ask
                    s_listener = Object.FindAnyObjectByType<AudioListener>();
                }
                if (s_listener != null) return s_listener.transform.position;
                return Camera.main != null ? Camera.main.transform.position : Vector3.zero;
            }
        }
        static readonly AudioMixerGroup[] s_groups = new AudioMixerGroup[5];

        static AudioSource s_source;
        static GameObject s_host;
        static readonly Dictionary<string, AudioClip[]> s_banks = new Dictionary<string, AudioClip[]>();
        static readonly Dictionary<string, int> s_last = new Dictionary<string, int>();
        static readonly List<AudioSource> s_pool = new List<AudioSource>();
        static System.Random s_rng = new System.Random(7);

        public static void Init(GameObject host)
        {
            s_host = host;
            s_rng = new System.Random(7);
            s_banks.Clear();
            s_pool.Clear();
            Mixer = Resources.Load<AudioMixer>("Audio/PalmCityMixer");
            if (Mixer != null)
                for (int i = 0; i < s_groups.Length; i++)
                {
                    AudioMixerGroup[] found = Mixer.FindMatchingGroups("Master/" + ((Group)i == Group.Sfx ? "SFX" : ((Group)i).ToString()));
                    s_groups[i] = found.Length > 0 ? found[0] : null;
                }
            else
                Debug.LogError("Sfx: Resources/Audio/PalmCityMixer is missing");

            s_source = host.AddComponent<AudioSource>();
            s_source.spatialBlend = 0f;
            s_source.playOnAwake = false;
            s_source.outputAudioMixerGroup = s_groups[(int)Group.Sfx];

            Engine = First("Vehicles/Engine/Sedan/Idle");
            Skid = First("Vehicles/Skid");
            Horn = First("Vehicles/HornCar");
            Wind = First("Ambience/Wind");
            Ocean = First("Ambience/Beach");
            Step = First("Footsteps/Concrete");
            Land = First("Footsteps/Land");
            Door = First("Vehicles/DoorClose");
            Cheat = First("UI/Cheat");
            Blip = First("UI/Click");
            Crash = First("Vehicles/CrashHeavy");
            Splash = First("Water/Splash");
            Shot = First("Weapons/Pistol");

            s_duckHost = host.AddComponent<DuckDriver>();
        }

        /// <summary>The recordings behind one event (loaded once, then cached).</summary>
        public static AudioClip[] Clips(string id)
        {
            if (!s_banks.TryGetValue(id, out AudioClip[] clips))
            {
                clips = Resources.LoadAll<AudioClip>("Audio/" + id);
                var own = new List<AudioClip>();
                foreach (AudioClip c in clips)
                    if (c != null) own.Add(c);
                clips = own.ToArray();
                s_banks[id] = clips;
            }
            return clips;
        }

        public static bool HasClips(string id)
        {
            AudioClip[] c = Clips(id);
            return c != null && c.Length > 0;
        }

        public static AudioClip First(string id)
        {
            AudioClip[] c = Clips(id);
            return c.Length > 0 ? c[0] : null;
        }

        /// <summary>A recording for this event, never the same as last time when there is a choice.</summary>
        public static AudioClip Pick(string id)
        {
            AudioClip[] c = Clips(id);
            if (c.Length == 0)
            {
                Debug.LogWarning("Sfx: no clips for " + id);
                return null;
            }
            s_last.TryGetValue(id, out int last);
            int i = c.Length == 1 ? 0 : s_rng.Next(c.Length - 1);
            if (c.Length > 1 && i >= last) i++;
            s_last[id] = i;
            return c[i];
        }

        /// <summary>The mixer group an event plays through, from its folder.</summary>
        public static Group GroupOf(string id)
        {
            if (id.StartsWith("Vehicles/") || id == "Police/Siren" || id == "Police/Heli") return Group.Vehicles;
            if (id.StartsWith("Ambience/") || id.StartsWith("Weather/") || id == "Intimate/Murmur") return Group.Ambience;
            if (id.StartsWith("Voice/") || id == "Police/Radio" || id == "Police/Dispatch" || id == "Police/Megaphone"
                || id == "Intimate/Line" || id == "Intimate/Giggle" || id == "Gym/Line" || id == "Gym/Effort") return Group.Voice;
            if (id.StartsWith("Music/")) return Group.Music;
            return Group.Sfx;
        }

        public static AudioMixerGroup MixerGroup(Group g) => s_groups[(int)g];
        public static AudioMixerGroup MixerGroup(string id) => s_groups[(int)GroupOf(id)];


        /// <summary>Plays an event that isn't tied to a place (menus, the player's own body).</summary>
        public static AudioClip Play(string id, float volume = 1f, float pitch = 1f)
        {
            AudioClip clip = Pick(id);
            if (clip == null || s_source == null)
                return clip;
            AudioSource src = Free();
            src.transform.position = s_host.transform.position;
            Configure(src, id, clip, volume, pitch, false);
            src.Play();
            return clip;
        }

        /// <summary>Plays an event at a place in the world, so it pans and fades with distance.</summary>
        public static AudioClip PlayAt(string id, Vector3 position, float volume = 1f, float pitch = 1f)
        {
            AudioClip clip = Pick(id);
            if (clip == null || s_source == null)
                return clip;
            AudioSource src = Free();
            src.transform.position = position;
            Configure(src, id, clip, volume, pitch, true);
            src.Play();
            return clip;
        }

        static void Configure(AudioSource src, string id, AudioClip clip, float volume, float pitch, bool world)
        {
            Group g = GroupOf(id);
            src.clip = clip;
            src.volume = Mathf.Clamp01(volume);
            // a little pitch spread so repeats don't sound like a machine gun of the same file
            float spread = id.StartsWith("UI/") || id.StartsWith("Voice/") || id.StartsWith("Police/") ? 0.03f : 0.08f;
            src.pitch = pitch * (1f + spread * ((float)s_rng.NextDouble() * 2f - 1f));
            src.outputAudioMixerGroup = s_groups[(int)g];
            src.spatialBlend = world ? 1f : 0f;
            src.rolloffMode = AudioRolloffMode.Custom;
            bool loud = id.StartsWith("Weapons/Pistol") || id.StartsWith("Weapons/Shotgun") || id.StartsWith("Weapons/SMG")
                || id.StartsWith("Weather/Thunder") || id.StartsWith("Vehicles/Crash") || id == "Vehicles/Explosion" || id == "Police/Siren";
            src.minDistance = loud ? 8f : g == Group.Voice ? 2.5f : 3f;
            src.maxDistance = loud ? 220f : g == Group.Voice ? 45f : 70f;
            src.SetCustomCurve(AudioSourceCurveType.CustomRolloff, Falloff);
            src.dopplerLevel = 0f;
            src.spread = 0f;
            src.loop = false;
            Played++;
            LastEvent = id;
            LastSource = src;
            Heard.Add(id);
            // a voice ducks the street only when you can actually hear it (a passer-by 300 m away does not)
            if (g == Group.Voice && (src.spatialBlend < 0.5f || Vector3.Distance(Ear, src.transform.position) < src.maxDistance))
                Duck(0.55f, clip.length / Mathf.Max(0.5f, src.pitch));
        }

        /// <summary>Inverse-distance falloff that reaches silence at max distance (plain log rolloff never quite does).</summary>
        static readonly AnimationCurve Falloff = new AnimationCurve(
            new Keyframe(0f, 1f), new Keyframe(0.04f, 1f), new Keyframe(0.1f, 0.45f), new Keyframe(0.25f, 0.18f),
            new Keyframe(0.5f, 0.07f), new Keyframe(1f, 0f));

        static AudioSource Free()
        {
            foreach (AudioSource s in s_pool)
                if (s != null && !s.isPlaying)
                    return s;
            if (s_pool.Count >= 40)
            {
                // steal the quietest (oldest) voice rather than drop the new sound
                AudioSource oldest = s_pool[0];
                s_pool.RemoveAt(0);
                s_pool.Add(oldest);
                oldest.Stop();
                return oldest;
            }
            var go = new GameObject("Sfx Voice " + s_pool.Count);
            go.transform.SetParent(s_host.transform, false);
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            s_pool.Add(src);
            return src;
        }

        // ---- legacy clip API, routed through the mixer ----

        public static void Play(AudioClip clip, float volume = 1f)
        {
            if (s_source != null && clip != null)
                s_source.PlayOneShot(clip, volume);
        }

        public static void PlayAt(AudioClip clip, Vector3 position, float volume = 1f)
        {
            if (clip == null || s_source == null)
                return;
            AudioSource src = Free();
            src.transform.position = position;
            src.clip = clip;
            src.volume = Mathf.Clamp01(volume);
            src.pitch = 1f;
            src.outputAudioMixerGroup = s_groups[(int)Group.Sfx];
            src.spatialBlend = 1f;
            src.rolloffMode = AudioRolloffMode.Custom;
            src.minDistance = 3f; src.maxDistance = 70f;
            src.SetCustomCurve(AudioSourceCurveType.CustomRolloff, Falloff);
            src.loop = false;
            src.Play();
        }

        /// <summary>A footstep on whatever is underfoot at this position.</summary>
        public static void PlayStep(float volume) => PlayStep(volume, s_host != null && Game.Instance != null && Game.Instance.Player != null
            ? Game.Instance.Player.transform.position : Vector3.zero, false);

        public static void PlayStep(float volume, Vector3 feet, bool world)
        {
            StepsPlayed++;
            string id = StepEvent(feet);
            LastStep = id;
            if (world) PlayAt(id, feet, volume);
            else Play(id, volume);
        }

        /// <summary>Which footstep bank fits the ground under a point: grass, sand, wood, metal, water or hard ground.</summary>
        public static string StepEvent(Vector3 feet)
        {
            if (feet.y < -0.35f)
                return "Footsteps/Water";
            if (Physics.Raycast(feet + Vector3.up * 0.5f, Vector3.down, out RaycastHit hit, 1.6f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider.GetComponentInParent<Car>() != null)
                    return "Footsteps/Metal";
                Renderer r = hit.collider.GetComponent<Renderer>();
                if (r != null && Prims.SurfaceOf(r.sharedMaterial, out Surface s))
                    switch (s)
                    {
                        case Surface.Grass: return "Footsteps/Grass";
                        case Surface.Sand: return "Footsteps/Sand";
                        case Surface.Bark: return "Footsteps/Wood";
                        case Surface.Water: return "Footsteps/Water";
                        case Surface.Rubber: return "Footsteps/Carpet";
                        case Surface.Glass: case Surface.FacadeGlass: return "Footsteps/Metal";
                    }
                string n = hit.collider.name.ToLowerInvariant();
                if (n.Contains("porch") || n.Contains("deck") || n.Contains("pier") || n.Contains("wood") || n.Contains("bench")) return "Footsteps/Wood";
                if (n.Contains("metal") || n.Contains("grate") || n.Contains("drain") || n.Contains("roof")) return "Footsteps/Metal";
                if (n.Contains("beach") || n.Contains("sand")) return "Footsteps/Sand";
                if (n.Contains("grass") || n.Contains("lawn") || n.Contains("park")) return "Footsteps/Grass";
            }
            return "Footsteps/Concrete";
        }

        /// <summary>A looping source on an object; in the world it is 3D and routed to the given group.</summary>
        public static AudioSource AddLoop(GameObject host, AudioClip clip, bool inWorld, float volume, Group group = Group.Sfx)
        {
            var source = host.AddComponent<AudioSource>();
            source.clip = clip;
            source.loop = true;
            source.playOnAwake = false;
            source.volume = volume;
            source.spatialBlend = inWorld ? 1f : 0f;
            source.rolloffMode = AudioRolloffMode.Custom;
            source.SetCustomCurve(AudioSourceCurveType.CustomRolloff, Falloff);
            source.minDistance = 6f;
            source.maxDistance = 90f;
            source.dopplerLevel = inWorld ? 0.3f : 0f;
            source.outputAudioMixerGroup = s_groups[(int)group];
            if (clip != null && clip.length > 1f)
                source.time = (float)s_rng.NextDouble() * clip.length * 0.9f;   // two cars never loop in step
            return source;
        }

        public static AudioSource AddLoop(GameObject host, string id, bool inWorld, float volume)
            => AddLoop(host, Pick(id), inWorld, volume, GroupOf(id));

        // ---- ducking: voices and sirens pull the street bed and music down for a moment ----

        static DuckDriver s_duckHost;
        // every duck request keeps its own depth and end time; the mix follows the deepest one still running.
        // (One shared depth used to stick at its deepest value for as long as any voice kept talking, so a chatty
        // crowd held the street bed at the scene-depth -10 dB forever.)
        static readonly List<Vector2> s_ducks = new List<Vector2>();   // x = level, y = until (unscaled time)
        /// <summary>Current ambience/music level from ducking (1 = not ducked).</summary>
        public static float DuckLevel { get; private set; } = 1f;
        public static float MixerVolumeDb(string param) => Mixer != null && Mixer.GetFloat(param, out float v) ? v : float.NaN;

        /// <summary>Pulls ambience and music down to this level (0..1) for a while, then lets them back up.</summary>
        public static void Duck(float level, float seconds)
        {
            s_ducks.Add(new Vector2(Mathf.Clamp01(level), Time.unscaledTime + seconds));
            if (s_ducks.Count > 64) s_ducks.RemoveAt(0);
        }

        class DuckDriver : MonoBehaviour
        {
            void LateUpdate()
            {
                float target = 1f;
                for (int i = s_ducks.Count - 1; i >= 0; i--)
                {
                    if (Time.unscaledTime >= s_ducks[i].y) { s_ducks.RemoveAt(i); continue; }
                    target = Mathf.Min(target, s_ducks[i].x);
                }
                // fast down, slow back up, as a sidechain compressor would
                float rate = target < DuckLevel ? 6f : 1.2f;
                DuckLevel = Mathf.MoveTowards(DuckLevel, target, rate * Time.unscaledDeltaTime);
                if (Mixer != null)
                {
                    float db = 20f * Mathf.Log10(Mathf.Max(0.0001f, DuckLevel));
                    Mixer.SetFloat("AmbienceVol", db);
                    Mixer.SetFloat("MusicVol", db);
                }
            }
        }
    }
}
