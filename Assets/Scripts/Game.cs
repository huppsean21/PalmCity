using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// Starts the game: builds the city, spawns the player and cars, and owns saving.
    /// Money and the wanted level live on each player (<see cref="PlayerState"/>).
    /// Everything is created from code, so the scene file stays empty.
    /// </summary>
    public class Game : MonoBehaviour
    {
        public static Game Instance { get; private set; }

        public const int CitySeed = 1986;
        public const int StartingMoney = PlayerState.StartingMoney;
        public const int MaxMoney = PlayerState.MaxMoney;

        public PlayerController Player { get; private set; }
        public CityBuilder City { get; private set; }
        public CameraRig Rig { get; private set; }
        public Hud Hud { get; private set; }
        public Radar Radar { get; private set; }
        public WeaponWheel Wheel { get; private set; }
        public DayNight Clock { get; private set; }
        public Lifestyle Life { get; private set; }
        public Traffic Roads { get; private set; }
        public Wanted Heat { get; private set; }
        public Weapons Arms { get; private set; }
        public Pedestrians People { get; private set; }
        /// <summary>People on the beach and in the sea off the strip.</summary>
        public BeachLife Beach { get; private set; }

        /// <summary>The local player's money, wanted level and counters. Change them only through its methods.</summary>
        public PlayerState Me { get; private set; }
        public bool Paused { get; private set; }

        public float autosaveInterval = 30f;
        float m_nextAutosave;
        Transform m_cityRoot;

        public bool Optimized { get; private set; }

        /// <summary>
        /// Merges the city's fixed parts into large meshes per material. Measured on 2026-11-28:
        /// this was slower (98 frames per second against 117), because identical parts were
        /// already being drawn together by the graphics card. Kept for re-testing, not used.
        /// </summary>
        public void Optimize()
        {
            if (Optimized || m_cityRoot == null)
                return;
            Optimized = true;
            StaticBatchingUtility.Combine(m_cityRoot.gameObject);
        }

        bool m_devSession;   // a development run must not overwrite the real save

        IEnumerator PhotoPose()
        {
            yield return new WaitForSeconds(1f);
            var spot = City.CarSpawns[0];
            Player.Teleport(spot.position + new Vector3(2.6f, 0.1f, 2.9f), Quaternion.Euler(0f, -35f, 0f));
            Rig.yaw = 152f;
            Rig.pitch = 9f;
        }

        public bool SoundOn => AudioListener.volume > 0f;
        public void SetSound(bool on) { AudioListener.volume = on ? 1f : 0f; }

        /// <summary>Tests may point this at a throwaway file so they never touch the player's save.</summary>
        public static string SavePathOverride;
        public static string SavePath => string.IsNullOrEmpty(SavePathOverride)
            ? Path.Combine(Application.persistentDataPath, "save.json")
            : SavePathOverride;
        public static string BackupPath => SavePath + ".bak";

        public const int SaveVersion = 2;

        [Serializable]
        class SaveData
        {
            /// <summary>1: the first format. 2: adds the wanted level (stars, heat) and times busted.</summary>
            public int version = SaveVersion;
            public int money;
            public int stars;
            public float heat = 1f;
            public int timesBusted;
            public float health;
            public Vector3 position;
            public float yaw;
            public float hour = 10f;
            public float muscle, fat, stamina;
            public int[] look;
            public int[] ammo;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Instance != null)
                return;
            new GameObject("Game").AddComponent<Game>();
        }

        void Awake()
        {
            Instance = this;
            Application.targetFrameRate = 120;
            Prims.Reset();

            // the game brings its own camera and sun
            foreach (Camera cam in FindObjectsByType<Camera>())
                Destroy(cam.gameObject);
            foreach (Light light in FindObjectsByType<Light>())
                Destroy(light.gameObject);

            BuildSky();

            Sfx.Init(gameObject);
            // the sound of the place: traffic, crowds, birds, crickets, surf, wind and rain
            var ambience = new GameObject("Ambience");
            ambience.transform.SetParent(transform, false);
            ambience.AddComponent<Ambience>();
            Radio.Create(transform);

            City = new CityBuilder();
            m_cityRoot = City.Build(CitySeed);
            Clock.BuildClouds();
            gameObject.AddComponent<TrafficSignals>();

            gameObject.AddComponent<GrassRenderer>();

            Player = PlayerController.Create(City.PlayerSpawn);
            Me = Player.gameObject.AddComponent<PlayerState>();
            Me.MakeLocal();

            for (int i = 0; i < City.CarSpawns.Count; i++)
            {
                var sp = City.CarSpawns[i];
                // the first car by the player is always something quick; the rest suit the part of town they are in
                VehicleSpec spec = i == 0 ? Vehicles.Get(VehicleClass.Sports) : Vehicles.PickForStreet(sp.position, false);
                if (spec.oversize)
                    spec = Vehicles.Get(VehicleClass.Sedan);   // parking bays are car-sized; bikes and quads fit
                Car parked = Car.Spawn(spec, sp.position, sp.rotation, i == 0 ? 0 : -1);
                // about one parked car in eight is locked (never the first one, by the player)
                if (i >= 2 && !spec.riderVisible && UnityEngine.Random.value < 0.12f)
                    parked.Locked = true;
            }

            Roads = gameObject.AddComponent<Traffic>();
            People = gameObject.AddComponent<Pedestrians>();
            Beach = gameObject.AddComponent<BeachLife>();
            Heat = gameObject.AddComponent<Wanted>();
            Arms = gameObject.AddComponent<Weapons>();
            Arms.Init(Player);
            Life = gameObject.AddComponent<Lifestyle>();
            Life.Build(m_cityRoot.transform, Player);

            Rig = new GameObject("Camera").AddComponent<CameraRig>();
            Rig.player = Player;
            Rig.gameObject.AddComponent<PostFX>();
            Rig.gameObject.AddComponent<BloodEdges>();   // after the post effects, so the blood sits on top

            Hud = gameObject.AddComponent<Hud>();
            Radar = Radar.Create(transform);
            Wheel = WeaponWheel.Create(transform);
            WorldPickup.SeedCity();
            gameObject.AddComponent<CheatCodes>();

#if UNITY_EDITOR
            // development hook: start from a fresh save
            string newGameRequest = Path.Combine(Application.dataPath, "..", "DevLog", "newgame.request");
            if (File.Exists(newGameRequest))
            {
                File.Delete(newGameRequest);
                if (File.Exists(SavePath))
                    File.Delete(SavePath);
            }
#endif
            SmokeTest.ConsumeRequest();
            if (SmokeTest.IsRequested) { Roads.frozen = true; Roads.minSpawnDistance = 130f; Heat.spawning = false; People.frozen = true; Roads.target = 16; People.target = 22; }

#if UNITY_EDITOR
            // development hook: start at a fixed time of day and hold it there
            string hourRequest = Path.Combine(Application.dataPath, "..", "DevLog", "hour.request");
            bool holdHour = false;
            float heldHour = 0f;
            if (File.Exists(hourRequest))
            {
                holdHour = float.TryParse(File.ReadAllText(hourRequest).Trim(), System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out heldHour);
                File.Delete(hourRequest);
            }
#endif

            if (Load())
                Hud.Toast("Game loaded");
            else
                Hud.Toast("Welcome to Palm City");

            m_nextAutosave = Time.time + autosaveInterval;

#if UNITY_EDITOR
            if (holdHour)
            {
                Clock.SetHour(heldHour);
                Clock.frozen = true;
            }
#endif
            if (SmokeTest.IsRequested)
                Clock.frozen = true;

#if UNITY_EDITOR
            // development hook: stand next to the first parked car for a close-up screenshot
            string photoRequest = Path.Combine(Application.dataPath, "..", "DevLog", "photo.request");
            if (File.Exists(photoRequest))
            {
                File.Delete(photoRequest);
                m_devSession = true;
                StartCoroutine(PhotoPose());
            }
            if (holdHour)
                m_devSession = true;

            // development hook: look at the player from the front, with a given muscle and fat (0-100)
            string bodyRequest = Path.Combine(Application.dataPath, "..", "DevLog", "body.request");
            if (File.Exists(bodyRequest))
            {
                string[] parts = File.ReadAllText(bodyRequest).Trim().Split(' ');
                File.Delete(bodyRequest);
                m_devSession = true;
                float.TryParse(parts.Length > 0 ? parts[0] : "0", System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float bm);
                float.TryParse(parts.Length > 1 ? parts[1] : "0", System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float bf);
                float.TryParse(parts.Length > 2 ? parts[2] : "200", System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float byaw);
                float.TryParse(parts.Length > 3 ? parts[3] : "2.6", System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float bdist);
                Player.Teleport(City.PlayerSpawn, Quaternion.identity);
                Life.SetStats(bm, bf, Life.Stamina, false);
                if (parts.Length >= 10)
                {
                    int[] look = new int[6];
                    for (int i = 0; i < 6; i++) int.TryParse(parts[4 + i], out look[i]);
                    Life.SetLook(look);
                }
if (parts.Length >= 12
                    && float.TryParse(parts[10], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float bx2)
                    && float.TryParse(parts[11], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float bz2))
                    Player.Teleport(new Vector3(bx2, 0.3f, bz2), Quaternion.Euler(0f, byaw, 0f));
                if (parts.Length >= 13 && int.TryParse(parts[12], out int bstars))
                    Me.SetStars(bstars);
                if (parts.Length >= 14)
                    StartCoroutine(GatherPeople(byaw));
                                Rig.yaw = byaw; Rig.pitch = 6f; Rig.fixedDistance = bdist; Rig.fixedHeight = bdist < 1.5f ? 1.66f : 1.05f;
            }
#endif

            if (SmokeTest.IsRequested)
            {
                AudioListener.volume = 0f;   // tests run silently
                gameObject.AddComponent<SmokeTest>();
            }
            else
            {
                AudioListener.volume = 1f;
                SetPaused(false);
            }
        }

#if UNITY_EDITOR
        /// <summary>Development close-ups: brings a few pedestrians in front of the camera.</summary>
        System.Collections.IEnumerator GatherPeople(float cameraYaw)
        {
            yield return new WaitForSeconds(2.5f);
            Vector3 ahead = Quaternion.Euler(0f, cameraYaw, 0f) * Vector3.forward, side = Quaternion.Euler(0f, cameraYaw, 0f) * Vector3.right;
            for (int i = 0; i < People.All.Count && i < 5; i++)
                People.All[i].transform.position = Player.transform.position + ahead * (3.5f + 1.6f * i) + side * (i * 1.3f - 2.6f);
        }
#endif

        public const float DrawLodBias = 3f;

        void BuildSky()
        {
            QualitySettings.antiAliasing = 4;
            QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
            // long, layered shadows: towers throw shade across whole blocks, and the near cascade stays crisp
            QualitySettings.shadowDistance = 340f;
            QualitySettings.shadowCascades = 4;
            QualitySettings.shadowCascade4Split = new Vector3(0.035f, 0.11f, 0.33f);
            QualitySettings.shadowResolution = ShadowResolution.VeryHigh;
            // draw distance: small things stay drawn well past where fog takes over, so nothing pops in
            QualitySettings.lodBias = DrawLodBias;
            QualitySettings.shadows = ShadowQuality.All;
            QualitySettings.shadowProjection = ShadowProjection.StableFit;

            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.96f, 0.88f);
            sun.intensity = 1.35f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.85f;
            sun.shadowBias = 0.03f;
            sun.shadowNormalBias = 0.3f;
            sun.transform.rotation = Quaternion.Euler(42f, -40f, 0f);
            RenderSettings.sun = sun;

            Clock = gameObject.AddComponent<DayNight>();
            Clock.sun = sun;

            // a photographed sky (Poly Haven CC0 HDRIs) when the project has one: day, dusk, night and overcast blended
            Material photoSky = BuildPhotoSky();
            Shader skyShader = Shader.Find("Skybox/Procedural");
            if (photoSky != null)
            {
                RenderSettings.skybox = photoSky;
                Clock.sky = photoSky;
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Skybox;
                RenderSettings.ambientIntensity = 1.0f;
                RenderSettings.defaultReflectionMode = UnityEngine.Rendering.DefaultReflectionMode.Skybox;
                RenderSettings.defaultReflectionResolution = 256;
                RenderSettings.reflectionIntensity = 1f;
                HasSky = true;
            }
            else if (skyShader != null)
            {
                var sky = new Material(skyShader);
                sky.SetFloat("_SunSize", 0.035f);
                sky.SetFloat("_SunSizeConvergence", 6f);
                sky.SetFloat("_AtmosphereThickness", 0.9f);
                sky.SetColor("_SkyTint", new Color(0.50f, 0.56f, 0.62f));
                sky.SetColor("_GroundColor", new Color(0.52f, 0.56f, 0.58f));
                sky.SetFloat("_Exposure", 1.25f);
                RenderSettings.skybox = sky;
                Clock.sky = sky;
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Skybox;
                RenderSettings.ambientIntensity = 1.1f;
                RenderSettings.defaultReflectionMode = UnityEngine.Rendering.DefaultReflectionMode.Skybox;
                RenderSettings.defaultReflectionResolution = 256;
                RenderSettings.reflectionIntensity = 1f;
                HasSky = true;
            }
            else
            {
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
                RenderSettings.ambientSkyColor = new Color(0.62f, 0.72f, 0.85f);
                RenderSettings.ambientEquatorColor = new Color(0.62f, 0.60f, 0.56f);
                RenderSettings.ambientGroundColor = new Color(0.36f, 0.34f, 0.30f);
            }

            // smoggy distance like San Andreas; the weather thickens or thins it from here
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = HazeColor;
            RenderSettings.fogDensity = 0.001f;    // thinner since the map grew: downtown's towers show from the districts

            gameObject.AddComponent<Weather>();
            DynamicGI.UpdateEnvironment();
        }

        /// <summary>Sun position (u across the panorama) measured in each sky picture, so the sky can be turned to match the game's sun.</summary>
        static readonly Vector4 SkySunOffsets = new Vector4((0.5f - 0.5997f), (0.5f - 0.6044f), (0.5f - 0.6239f), (0.5f - 0.582f)) * (2f * Mathf.PI);

        public static Material BuildPhotoSky()
        {
            Shader shader = Resources.Load<Shader>("Shaders/Sky");
            Texture day = Resources.Load<Texture>("Sky/Day");
            if (shader == null || !shader.isSupported || day == null)
                return null;
            var sky = new Material(shader) { name = "Photo Sky" };
            sky.SetTexture("_Day", day);
            sky.SetTexture("_Dusk", Resources.Load<Texture>("Sky/Dusk") ?? day);
            sky.SetTexture("_Night", Resources.Load<Texture>("Sky/Night") ?? day);
            sky.SetTexture("_Overcast", Resources.Load<Texture>("Sky/Overcast") ?? day);
            sky.SetVector("_Offsets", SkySunOffsets);
            sky.SetVector("_Scales", new Vector4(1.25f, 1.0f, 0.08f, 0.95f));
            sky.SetFloat("_Exposure", 1f);
            return sky;
        }

        public static bool HasSky { get; private set; }
        public static readonly Color HazeColor = new Color(0.78f, 0.75f, 0.66f);

        void Update()
        {
            // Esc or Start
            if (GameInput.PauseDown)
                SetPaused(!Paused);

            // square brackets (or d-pad left / right) move the clock an hour back or forward
            if (GameInput.HourForwardDown) Clock.SetHour(Clock.hour + 1f);
            if (GameInput.HourBackDown) Clock.SetHour(Clock.hour - 1f);

            // F5 or Back / View
            if (GameInput.SaveDown)
            {
                if (Save())
                {
                    Sfx.Play("UI/Save", 0.6f);
                    Hud.Toast("Game saved");
                }
                else
                    Hud.Toast("Save failed");
            }


            if (!SmokeTest.IsRequested && !m_devSession && Time.time >= m_nextAutosave)
            {
                m_nextAutosave = Time.time + autosaveInterval;
                Save();
            }

            // fell in the water or off the map
            // (the sea is swimmable: only falling under the sea bed or into a hole counts)
            if (Player != null && (Water.Surface(Player.transform.position).HasValue
                    ? Player.transform.position.y < Water.Bed(Player.transform.position) - 1f : Player.transform.position.y < Mathf.Min(-1.6f, Water.Bed(Player.transform.position) - 1f)))
            {
                if (PlayerFlow.Of(Player).TryTerminal(PlayerMode.Wasted, "fell off the world"))
                {
                    Sfx.Play("Water/SplashBig", 0.8f);
                    Respawn("Fell off the world");
                }
            }

            // one terminal outcome per life, through the player's state machine (INT-A4, INT-C3, INT-C5)
            if (Player != null && Player.health <= 0f && PlayerFlow.Of(Player).TryTerminal(PlayerMode.Wasted, "health"))
                Respawn("Wasted");
        }

        public void SetPaused(bool paused)
        {
            Paused = paused;
            Time.timeScale = paused ? 0f : 1f;
            Cursor.lockState = paused ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = paused;
        }

        /// <summary>Throws away the saved game and starts over.</summary>
        public void NewGame()
        {
            if (Player.CurrentCar != null)
                Player.ExitCar();
            Me.ResetToNew();
            Heat.DismissAll();
            Arms.SetAmmo(null);
            Life.SetStats(0f, 0f, 0f, false);
            Life.SetLook(null);
            Player.health = Player.maxHealth;
            Player.armour = 0f;
            Player.Teleport(City.PlayerSpawn, Quaternion.identity);
            try { if (File.Exists(SavePath)) File.Delete(SavePath); } catch (Exception) { }
            Hud.Toast("New game started");
        }

        public void Respawn(string message)
        {
            Player.InterruptTransition();
            if (Me != null) Me.CancelArrest();   // an arrest from the life that just ended is over
            if (Player.CurrentCar != null)
                Player.ExitCar();
            Player.Teleport(City.PlayerSpawn, Quaternion.identity);
            Player.health = Player.maxHealth;
            Player.armour = 0f;
            Hud.Toast(message);
            Respawns++;
            PlayerFlow.Of(Player).Respawned();
        }

        /// <summary>Respawns so far (tests: exactly one per terminal outcome).</summary>
        public int Respawns { get; private set; }

        // ---------- saving ----------

        public bool Save()
        {
            try
            {
                var data = new SaveData
                {
                    money = Me.Money,
                    stars = Me.Stars,
                    heat = Me.Heat,
                    timesBusted = Me.TimesBusted,
                    health = Player.health,
                    position = Player.CurrentCar != null ? Player.CurrentCar.ExitPosition : Player.transform.position,
                    yaw = Player.transform.eulerAngles.y,
                    hour = Clock.hour,
                    muscle = Life.Muscle, fat = Life.Fat, stamina = Life.Stamina,
                    look = (int[])Life.Look.Clone(),
                    ammo = (int[])Arms.Ammo.Clone(),
                };

                string json = JsonUtility.ToJson(data, true);
                string temp = SavePath + ".tmp";
                string dir = Path.GetDirectoryName(SavePath);
                if (!string.IsNullOrEmpty(dir))
                    Directory.CreateDirectory(dir);
                File.WriteAllText(temp, json);
                if (File.Exists(SavePath))
                    File.Replace(temp, SavePath, BackupPath);
                else
                    File.Move(temp, SavePath);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError("Save failed: " + e.Message);
                return false;
            }
        }

        public bool Load()
        {
            try
            {
                SaveData data;
                if (TryReadSave(SavePath, out data) || TryReadSave(BackupPath, out data))
                {
                    CommitSave(data);
                    return true;
                }
                return false;
            }
            catch (Exception e)
            {
                Debug.LogError("Load failed: " + e.Message);
                return false;
            }
        }

        static bool TryReadSave(string path, out SaveData data)
        {
            data = null;
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
                return false;
            return TryParseSave(File.ReadAllText(path), out data);
        }

        /// <summary>
        /// Validates a save into a temporary model. Nothing on the live game is touched
        /// until <see cref="CommitSave"/> runs. Incomplete or non-finite files are rejected.
        /// </summary>
        static bool TryParseSave(string json, out SaveData data)
        {
            data = null;
            if (string.IsNullOrWhiteSpace(json))
                return false;
            SaveData parsed;
            try { parsed = JsonUtility.FromJson<SaveData>(json); }
            catch (Exception) { return false; }
            if (parsed == null)
                return false;
            if (parsed.version < 1 || parsed.version > SaveVersion)
                return false;
            // a stub like {"version":2} would otherwise load as money=0 and wipe the current game
            if (json.IndexOf("\"money\"", StringComparison.Ordinal) < 0
                && json.IndexOf("\"health\"", StringComparison.Ordinal) < 0)
                return false;
            if (!IsFinite(parsed.health) || !IsFinite(parsed.hour) || !IsFinite(parsed.heat)
                || !IsFinite(parsed.muscle) || !IsFinite(parsed.fat) || !IsFinite(parsed.stamina)
                || !IsFinite(parsed.position.x) || !IsFinite(parsed.position.y) || !IsFinite(parsed.position.z)
                || !IsFinite(parsed.yaw))
                return false;
            data = parsed;
            return true;
        }

        static bool IsFinite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);

        void CommitSave(SaveData data)
        {
            // version 1 saves have no wanted level: they load with none
            bool hasWanted = data.version >= 2;
            Me.Restore(data.money, hasWanted ? data.stars : 0, hasWanted ? data.heat : 1f, hasWanted ? data.timesBusted : 0);
            Clock.SetHour(data.hour);
            Life.SetStats(data.muscle, data.fat, data.stamina, false);
            Life.SetLook(data.look);
            Arms.SetAmmo(data.ammo);
            Player.health = Mathf.Clamp(data.health, 1f, Player.maxHealth);

            // only trust a saved position that is on land somewhere on the map (feature/world's WorldMap)
            Vector3 p = data.position;
            if (WorldMap.OnLand(p) && p.y > -1f && p.y < 400f)
                Player.Teleport(p + Vector3.up * 0.2f, Quaternion.Euler(0f, data.yaw, 0f));
        }

        void OnApplicationQuit()
        {
            if (Player != null && !SmokeTest.IsRequested && !m_devSession)
                Save();
        }
    }

    /// <summary>Third-person camera that orbits the player, or the car being driven.</summary>
    public class CameraRig : MonoBehaviour
    {
        public PlayerController player;
        public float sensitivity = 2.2f;
        public float yaw;
        public float pitch = 14f;

        Camera m_camera;
        float m_distance = 6f;

        // GTA V feel: the lens widens a touch at a flat-out sprint and a lot in a long fall, with a subtle shake
        // that grows with the speed (Perlin, so it wanders rather than jitters)
        public const float BaseFov = 65f, SprintFov = 71f, FallFovMax = 80f;
        float m_fov = BaseFov, m_shake;
        /// <summary>The lens's field of view and shake (degrees) this frame (tests).</summary>
        public float Fov => m_fov;
        public float Shake => m_shake;
        float m_jolt;
        /// <summary>A sudden knock to the camera (crashes), degrees; dies away in about half a second.</summary>
        public void Jolt(float degrees) { m_jolt = Mathf.Max(m_jolt, degrees); m_shake = Mathf.Max(m_shake, degrees); }

        // aiming a gun pulls the lens in, GTA V style; the mouse wheel (or the test) steps it further in and back out
        public const float AimFov = 50f;
        public static readonly float[] ZoomSteps = { 1f, 0.72f, 0.5f };
        public int zoomStep;
        public float AimFovNow => AimFov * ZoomSteps[Mathf.Clamp(zoomStep, 0, ZoomSteps.Length - 1)];
        /// <summary>Development close-ups: a fixed camera distance and aim height (0 = normal camera).</summary>
        public float fixedDistance, fixedHeight;

        // ---------- the camera's pull-in (keeping it out of walls) ----------
        /// <summary>Smoke test only: the old pull-in (snap to every hit, no hysteresis) and old sprint lens, for a "before" clip.</summary>
        public static bool LegacyForTest;
        /// <summary>The camera's distance from its target this frame, after the pull-in (tests).</summary>
        public float CurrentDistance { get; private set; } = 6f;
        float m_pulled = -1f, m_lastSnap = -10f, m_runSpeed;
        static readonly RaycastHit[] s_camHits = new RaycastHit[24];
        static readonly Collider[] s_lensHits = new Collider[16];
        /// <summary>Smoke test only: the pull-in as it was in #23 (a SphereCast that starts inside a wall is ignored, a 1.2 m floor, no lift), for "before" shots.</summary>
        public static bool LegacyWallForTest;
        /// <summary>The closest the lens may come to the player's head (m) and the lens's own radius for the wall test.</summary>
        public const float MinPull = 0.3f, AbsMinPull = 0.05f, LensRadius = 0.25f;
        /// <summary>When a wall leaves less than this (m), the camera rises over the player's shoulder (steeper pitch) to find more room.</summary>
        public const float ComfortDistance = 2.2f;
        const float MaxLiftPitch = 75f;
        float m_lift, m_liftHold;
        Vector3 m_lastTarget;
        /// <summary>Extra pitch (degrees) the camera has risen to get out from under a wall (tests).</summary>
        public float Lift => m_lift;
        /// <summary>Colliders thinner than this (lamp posts, palm trunks, sign poles, hydrants) never pull the camera in.</summary>
        public const float ThinObstacle = 0.35f;
        /// <summary>Seconds the view must stay clear before the camera eases back out, and how fast it then goes (m/s).</summary>
        public const float EaseOutDelay = 0.4f, EaseOutSpeed = 2.5f;

        float LegacyPull(Vector3 target, Vector3 back)
        {
            float distance = m_distance;
            if (Physics.SphereCast(target, 0.3f, back, out RaycastHit hit, m_distance, ~0, QueryTriggerInteraction.Ignore)
                && hit.rigidbody == null)
                distance = Mathf.Max(1.2f, hit.distance);
            return distance;
        }

        /// <summary>True if this hit is something the camera should stay in front of: solid, still, and wider than a pole.</summary>
        bool Blocks(RaycastHit h, Car car) => h.rigidbody == null && BlocksCollider(h.collider, car);

        bool BlocksCollider(Collider c, Car car)
        {
            if (c == null || c.isTrigger) return false;
            if (c.attachedRigidbody != null) return false;   // cars, people, props: they move on
            if (c is CharacterController) return false;                               // the player and anyone else walking
            int layer = c.gameObject.layer;
            if (layer == 2 || layer == 4) return false;                               // Ignore Raycast, Water
            if (player != null && c.transform.IsChildOf(player.transform)) return false;
            if (car != null && c.transform.IsChildOf(car.transform)) return false;
            if (c.GetComponentInParent<ParticleSystem>() != null) return false;
            Vector3 e = c.bounds.extents;
            // thin uprights (narrow in both horizontal directions) are let through, as GTA does
            if (Mathf.Max(e.x, e.z) < ThinObstacle)
                return false;
            return true;
        }

        // ---------- thin posts in the way (lamp posts, sign poles, palm trunks) ----------
        // They never pull the camera in (that pumped the view in and out), so while one stands between the lens and the
        // player it is hidden instead, and shown again a moment after the view is clear of it.
        static readonly Collider[] s_postHits = new Collider[32];
        readonly Dictionary<Renderer, float> m_hiddenPosts = new Dictionary<Renderer, float>();
        readonly List<Renderer> m_postScratch = new List<Renderer>();
        /// <summary>Seconds a post stays hidden after it was last in the way, and the corridor round the view line (m).</summary>
        public const float PostHideHold = 0.6f, PostCorridor = 0.45f;
        /// <summary>How many posts are hidden right now (tests).</summary>
        public int HiddenPosts => m_hiddenPosts.Count;

        bool IsThinPost(Collider c, Car car)
        {
            if (c == null || c.isTrigger || c is CharacterController) return false;
            if (c.attachedRigidbody != null) return false;
            int layer = c.gameObject.layer;
            if (layer == 2 || layer == 4) return false;
            if (player != null && c.transform.IsChildOf(player.transform)) return false;
            if (car != null && c.transform.IsChildOf(car.transform)) return false;
            Vector3 e = c.bounds.extents;
            return Mathf.Max(e.x, e.z) < ThinObstacle && e.y > 0.3f;   // narrow in both directions and upright
        }

        void HideThinPosts(Vector3 lens, Vector3 target, Car car)
        {
            float now = Time.unscaledTime;
            Vector3 to = target - lens;
            float len = to.magnitude;
            if (len > 1.5f)
            {
                // from the lens to just short of the player (a post at the player's own shoulder is not in the way)
                Vector3 end = lens + to / len * (len - 1.0f);
                int n = Physics.OverlapCapsuleNonAlloc(lens, end, PostCorridor, s_postHits, ~0, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < n; i++)
                {
                    Collider c = s_postHits[i];
                    if (!IsThinPost(c, car)) continue;
                    Renderer r = c.GetComponent<Renderer>();
                    if (r == null) continue;
                    Vector3 size = r.bounds.size;
                    if (size.x > 0.9f || size.z > 0.9f) continue;   // a mesh that is more than a post: leave it be
                    if (r.enabled || m_hiddenPosts.ContainsKey(r))
                    {
                        r.enabled = false;
                        m_hiddenPosts[r] = now + PostHideHold;
                    }
                }
            }
            if (m_hiddenPosts.Count == 0) return;
            m_postScratch.Clear();
            foreach (var kv in m_hiddenPosts)
                if (kv.Key == null || now > kv.Value) m_postScratch.Add(kv.Key);
            foreach (Renderer r in m_postScratch)
            {
                if (r != null) r.enabled = true;
                m_hiddenPosts.Remove(r);
            }
        }

        void ShowAllPosts()
        {
            foreach (var kv in m_hiddenPosts)
                if (kv.Key != null) kv.Key.enabled = true;
            m_hiddenPosts.Clear();
        }

        void OnDisable() => ShowAllPosts();

        /// <summary>
        /// How far back from the target the lens can sit without being in, or behind, a wall (m): no hysteresis, no state.
        /// A sphere cast that starts inside a collider (the player standing against a wall, a ragdoll pinned to one) reports it at
        /// distance 0, so the cast alone lets the lens through; the ray back from the lens and a check at the lens catch those.
        /// </summary>
        float FreeDistance(Vector3 target, Vector3 back, Car car)
        {
            float limit = m_distance;
            int n = Physics.SphereCastNonAlloc(target, 0.3f, back, s_camHits, m_distance, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                RaycastHit h = s_camHits[i];
                if (h.distance <= 0f || !Blocks(h, car)) continue;   // distance 0: started inside it (handled below)
                limit = Mathf.Min(limit, Mathf.Max(LegacyWallForTest ? 1.2f : MinPull, h.distance));
            }
            // bushes and tree crowns have no collider: stay out of them, so leaves never fill the screen
            limit = Mathf.Min(limit, Mathf.Max(1.2f, Foliage.CameraClearance(target, back, m_distance)));
            if (LegacyWallForTest) return limit;

            // a wall between the lens and the player that the cast started inside: look back from the lens
            Vector3 lens = target + back * limit;
            int r = Physics.RaycastNonAlloc(lens, -back, s_camHits, limit, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < r; i++)
            {
                RaycastHit h = s_camHits[i];
                if (!Blocks(h, car)) continue;
                limit = Mathf.Min(limit, Mathf.Max(AbsMinPull, limit - h.distance - 0.3f));
            }
            // and never leave the lens itself in a solid (concrete filling the frame)
            for (int guard = 0; guard < 14 && limit > AbsMinPull + 0.01f; guard++)
            {
                int o = Physics.OverlapSphereNonAlloc(target + back * limit, LensRadius, s_lensHits, ~0, QueryTriggerInteraction.Ignore);
                bool inside = false;
                for (int i = 0; i < o && !inside; i++) inside = BlocksCollider(s_lensHits[i], car);
                if (!inside) break;
                limit = Mathf.Max(AbsMinPull, limit - 0.2f);
            }
            return limit;
        }

        float PullIn(Vector3 target, Vector3 back, Car car)
        {
            float now = Time.unscaledTime, dt = Time.unscaledDeltaTime;
            float limit = FreeDistance(target, back, car);
            if (m_pulled < 0f) m_pulled = limit;
            if (limit < m_pulled - 0.01f)
            {
                // something solid in the way: in at once, so the lens never goes through a wall
                m_pulled = limit;
                m_lastSnap = now;
            }
            else if (now - m_lastSnap > EaseOutDelay)
            {
                // clear for a moment: ease back out, gently (hysteresis, so a flickering hit cannot pump it)
                m_pulled = Mathf.MoveTowards(m_pulled, limit, EaseOutSpeed * dt);
            }
            else if (limit < m_pulled)
                m_pulled = limit;
            return Mathf.Min(m_pulled, m_distance);
        }

        /// <summary>
        /// A wall close behind the player leaves the lens too near. Rather than crush in (or sit in the wall), the camera rises over
        /// the player's shoulder: the smallest extra pitch that gives <see cref="ComfortDistance"/>, or the best there is. It rises
        /// fast and comes back down slowly, and only once the lower view has had room for a while, so it cannot pump.
        /// </summary>
        void UpdateLift(Vector3 target, float yawDeg, float basePitch, Car car, float dt)
        {
            float need = Mathf.Min(ComfortDistance, m_distance - 0.05f);
            float want = 0f, best = -1f, bestLift = 0f;
            for (int step = 0; step <= 6; step++)
            {
                float lift = step * 10f;
                if (basePitch + lift > MaxLiftPitch) break;
                Vector3 b = Quaternion.Euler(basePitch + lift, yawDeg, 0f) * Vector3.back;
                float free = FreeDistance(target, b, car);
                float threshold = lift < m_lift - 0.5f ? need + 0.3f : need;   // coming back down asks for a margin
                if (free > best) { best = free; bestLift = lift; }
                if (free >= threshold) { want = lift; best = -2f; break; }
            }
            if (best > -1.5f) want = bestLift;
            if (want > m_lift) { m_liftHold = 0f; m_lift = Mathf.MoveTowards(m_lift, want, 90f * dt); }
            else if (want < m_lift)
            {
                m_liftHold += dt;
                if (m_liftHold > 0.5f) m_lift = Mathf.MoveTowards(m_lift, want, 20f * dt);
            }
            else m_liftHold = 0f;
        }

        /// <summary>The point the camera orbits: the head, or a point on the body when the head is inside something solid.</summary>
        Vector3 SafeTarget(Vector3 target, Car car)
        {
            if (LegacyWallForTest || player == null) return target;
            if (!InsideSolid(target, 0.2f, car)) return target;
            Vector3 root = player.transform.position;
            Vector3[] fallbacks = { root + Vector3.up * 1.0f, root + Vector3.up * 0.5f };
            foreach (Vector3 f in fallbacks)
                if (!InsideSolid(f, 0.2f, car)) return f;
            return target;
        }

        bool InsideSolid(Vector3 at, float radius, Car car)
        {
            int o = Physics.OverlapSphereNonAlloc(at, radius, s_lensHits, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < o; i++)
                if (BlocksCollider(s_lensHits[i], car)) return true;
            return false;
        }

        void Awake()
        {
            m_camera = gameObject.AddComponent<Camera>();
            m_camera.nearClipPlane = 0.2f;
            m_camera.farClipPlane = 5200f;   // the mountains round the whole map
            m_camera.fieldOfView = 65f;
            m_camera.clearFlags = Game.HasSky ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
            m_camera.allowMSAA = true;
            m_camera.backgroundColor = Game.HazeColor;
            gameObject.AddComponent<AudioListener>();
            gameObject.tag = "MainCamera";
        }

        void LateUpdate()
        {
            if (player == null)
                return;

            bool paused = Game.Instance != null && Game.Instance.Paused;
            if (!paused)
            {
                Vector2 look = GameInput.Look;
                yaw += look.x * sensitivity;
                pitch = Mathf.Clamp(pitch - look.y * sensitivity, -10f, 70f);
            }

            Car car = player.CurrentCar;
            Vector3 target;
            float wantedDistance;

            if (car != null)
            {
                target = car.transform.position + Vector3.up * 1.6f;
                wantedDistance = car.type == CarType.Tank ? 13f : car.Spec != null ? car.Spec.cameraDistance : 9f;

                // drift behind the car while it moves and the mouse (and right stick) is still
                if (!paused && !GameInput.Aim && GameInput.Look.sqrMagnitude < 0.0001f && Mathf.Abs(car.Speed) > 3f)
                {
                    float behind = car.transform.eulerAngles.y + (car.Speed < 0f ? 180f : 0f);
                    yaw = Mathf.LerpAngle(yaw, behind, 2f * Time.deltaTime);
                }
            }
            else
            {
                target = player.transform.position + Vector3.up * 1.6f;
                wantedDistance = 6f;
            }

            if (fixedDistance > 0f && car == null)
            {
                wantedDistance = fixedDistance;
                target = player.transform.position + Vector3.up * fixedHeight;
            }
            m_distance = Mathf.Lerp(m_distance, wantedDistance, 5f * Time.unscaledDeltaTime);
            player.lookYaw = yaw;

            if (!LegacyForTest)
            {
                // a teleport (respawn, a test): forget the old view's pull-in and lift
                // the old camera (LegacyWallForTest) kept the pulled-in distance, so a respawn in the open stayed tight
                if (!LegacyWallForTest && (target - m_lastTarget).sqrMagnitude > 25f) { m_pulled = -1f; m_lift = 0f; m_liftHold = 0f; }
                m_lastTarget = target;
                if (car == null) target = SafeTarget(target, null);
                if (car == null && !LegacyWallForTest) UpdateLift(target, yaw, pitch, null, Time.unscaledDeltaTime);
                else m_lift = 0f;
            }

            Quaternion rotation = Quaternion.Euler(pitch + m_lift, yaw, 0f);
            Vector3 back = rotation * Vector3.back;

            // keep the camera out of walls
            float distance = LegacyForTest ? LegacyPull(target, back) : PullIn(target, back, car);
            CurrentDistance = distance;
            if (LegacyForTest) ShowAllPosts();
            else HideThinPosts(target + back * distance, target, car);

            // field of view and shake: sprint and fall (on foot, out of the water)
            float wantFov = BaseFov, wantShake = 0f;
            Swimmer sw = car == null ? player.GetComponent<Swimmer>() : null;
            // the sprint widening follows a smoothed ground speed above a jog, not the sprint flag: tapping
            // B (or Shift) flips that flag several times a second, which pumped the lens in and out
            float dtSpeed = Time.unscaledDeltaTime;
            m_runSpeed = Mathf.Lerp(m_runSpeed, car == null ? player.GroundSpeed : 0f, 1f - Mathf.Exp(-2f * dtSpeed));
            if (car == null && (sw == null || !sw.Swimming))
            {
                if (LegacyForTest ? player.Sprinting : m_runSpeed > player.walkSpeed + 0.1f)
                {
                    float run = LegacyForTest ? Mathf.Clamp01(player.GroundSpeed / Mathf.Max(1f, player.sprintSpeed))
                        : Mathf.Clamp01(m_runSpeed / Mathf.Max(1f, player.sprintSpeed))
                          * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(player.walkSpeed + 0.1f, player.walkSpeed + 0.9f, m_runSpeed));   // eases in just above a walk, so the edge cannot pump
                    wantFov = Mathf.Lerp(BaseFov, SprintFov, run);
                    wantShake = 0.22f * run;
                }
                float drop = -player.VerticalSpeed;
                if (!player.IsGrounded && drop > 6f)
                {
                    float fall = Mathf.Clamp01((drop - 6f) / 14f);
                    wantFov = Mathf.Max(wantFov, Mathf.Lerp(BaseFov + 4f, FallFovMax, fall));
                    wantShake = Mathf.Max(wantShake, Mathf.Lerp(0.25f, 0.9f, fall));
                }
            }
            Weapons arms = Game.Instance != null ? Game.Instance.Arms : null;
            if (car == null && arms != null && arms.Aiming)
            {
                if (!paused && !GameInput.overrideEnabled)
                {
                    float wheel = Input.mouseScrollDelta.y;
                    if (wheel > 0.1f) zoomStep = Mathf.Min(zoomStep + 1, ZoomSteps.Length - 1);
                    else if (wheel < -0.1f) zoomStep = Mathf.Max(zoomStep - 1, 0);
                }
                wantFov = AimFovNow;
                wantShake *= 0.3f;
            }
            float dtc = Time.unscaledDeltaTime;
            m_fov = Mathf.Lerp(m_fov, wantFov, 1f - Mathf.Exp(-(wantFov < BaseFov - 1f ? 9f : wantFov > m_fov ? 3.5f : 2.5f) * dtc));
            m_jolt = Mathf.MoveTowards(m_jolt, 0f, 6f * dtc);
            m_shake = Mathf.Max(Mathf.Lerp(m_shake, wantShake, 1f - Mathf.Exp(-4f * dtc)), m_jolt);
            m_camera.fieldOfView = m_fov;
            if (m_shake > 0.005f && !paused)
            {
                float tn = Time.time * 7f;
                rotation *= Quaternion.Euler((Mathf.PerlinNoise(tn, 0.3f) - 0.5f) * 2f * m_shake,
                    (Mathf.PerlinNoise(0.7f, tn) - 0.5f) * 2f * m_shake, (Mathf.PerlinNoise(tn, 5.1f) - 0.5f) * 1.2f * m_shake);
            }

            transform.SetPositionAndRotation(target + back * distance, rotation);
        }
    }
}
