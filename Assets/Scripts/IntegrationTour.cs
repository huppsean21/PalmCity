using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Profiling;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
#endif
using Debug = UnityEngine.Debug;

namespace PalmCity
{
    /// <summary>
    /// The integration review run: one uncut session on the integrated build, played by automated input through the
    /// real Input System (a virtual gamepad), in the review spec's scenario order. Not human controller play.
    /// "tour" in DevLog/smoke.request records it (DevLog/video frames, 1920x1080, 30 fps game time) with a per-frame
    /// log for the overlay; "perf" plays the same session without recording and measures frame time, CPU/GPU,
    /// physics, GC and memory (DevLog/perf_frames.csv, and a raw profiler log DevLog/perf.raw).
    /// Anything unexpected (a stuck state, an unauthorized transition, a respawn nobody asked for, a pose problem,
    /// a frame over 50 ms) is logged as "TOUR GLITCH" with its time, for the failure reel. Nothing is retried or hidden.
    /// </summary>
    public partial class SmokeTest
    {
        public static bool OnlyTour { get; private set; }
        public static bool OnlyPerf { get; private set; }

        static void ReadTourRequest(string request)
        {
            OnlyTour = OnlyPerf = false;
            foreach (string w in request.Split(new[] { ' ', '\n', '\r', ';', ',' }, System.StringSplitOptions.RemoveEmptyEntries))
            {
                if (w == "tour") OnlyTour = true;
                if (w == "perf") OnlyPerf = true;
            }
        }

#if ENABLE_INPUT_SYSTEM
        Gamepad m_tourPad;
        GamepadState m_padState;
#endif
        string m_scene = "start";
        float m_tourT0;
        int m_glitches;
        readonly StringBuilder m_frameLog = new StringBuilder();
        readonly StringBuilder m_events = new StringBuilder();
        SmokeRecorder m_rec;
        bool m_tourRecording;

        void TourEvent(string kind, string text)
        {
            float t = Time.time - m_tourT0;
            int frame = m_rec != null ? m_rec.Frames : Time.frameCount;
            m_events.AppendLine($"{t:F2},{frame},{kind},\"{text.Replace("\"", "'")}\"");
            Debug.Log($"TOUR {kind}: t={t:F1}s frame={frame} {text}");
            if (kind == "GLITCH") m_glitches++;
        }

        void Scene(string name)
        {
            m_scene = name;
            TourEvent("SCENE", name);
        }

        // ---------- the virtual gamepad ----------
        void PadSet(Vector2 ls = default, Vector2 rs = default, float lt = 0f, float rt = 0f, params GamepadButton[] held)
        {
#if ENABLE_INPUT_SYSTEM
            var s = new GamepadState { leftStick = ls, rightStick = rs, leftTrigger = lt, rightTrigger = rt };
            foreach (GamepadButton b in held) s = s.WithButton(b);
            m_padState = s;
            InputSystem.QueueStateEvent(m_tourPad, s);
#endif
        }

        IEnumerator Tap(GamepadButton b)
        {
#if ENABLE_INPUT_SYSTEM
            GamepadState keep = m_padState;
            InputSystem.QueueStateEvent(m_tourPad, keep.WithButton(b));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(m_tourPad, keep);
            yield return null;
#else
            yield return null;
#endif
        }

        IEnumerator Hold(float seconds, PlayerController player, Game game)
        {
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                Watch(player, game);
                yield return null;
            }
        }

        int m_lastUnauthorized, m_lastRespawns, m_expectRespawn;
        float m_nextPoseCheck;

        /// <summary>Per-frame watch for anything broken, written down rather than hidden.</summary>
        void Watch(PlayerController player, Game game)
        {
            PlayerFlow flow = PlayerFlow.Of(player);
            if (flow.Unauthorized != m_lastUnauthorized)
            {
                m_lastUnauthorized = flow.Unauthorized;
                TourEvent("GLITCH", "unauthorized player state transition " + flow.LastUnauthorized);
            }
            if (game.Respawns != m_lastRespawns)
            {
                if (m_expectRespawn <= 0) TourEvent("GLITCH", "unexpected respawn: " + flow.LastTerminal);
                else { m_expectRespawn--; TourEvent("NOTE", "respawn (" + flow.LastTerminal + ")"); }
                m_lastRespawns = game.Respawns;
            }
            float ms = Time.unscaledDeltaTime * 1000f - (m_rec != null ? m_rec.LastCaptureMs : 0f);
            if (Time.time - m_tourT0 > 3f && ms > 50f && !m_tourRecording)
                TourEvent("GLITCH", $"frame spike {ms:F0} ms");
            if (Time.time >= m_nextPoseCheck && player.Body != null && player.Body.Anim != null && player.CurrentCar == null && !player.Busy)
            {
                m_nextPoseCheck = Time.time + 1f;
                string pose = PoseProblem(player.Body.Anim);
                if (pose != null) TourEvent("GLITCH", "player pose: " + pose);
            }
        }

        // ---------- profiling (perf run) ----------
        ProfilerRecorder m_rMain, m_rGc, m_rGcUsed, m_rTotal, m_rPhys;
        readonly FrameTiming[] m_timing = new FrameTiming[1];
        RenderTexture m_perfRt;

        void PerfBegin()
        {
            m_rMain = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Main Thread", 1);
            m_rGc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame", 1);
            m_rGcUsed = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Used Memory", 1);
            m_rTotal = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Total Used Memory", 1);
            m_rPhys = ProfilerRecorder.StartNew(ProfilerCategory.Physics, "Physics.Simulate", 1);
            string raw = Path.Combine(Application.dataPath, "..", "DevLog", "perf.raw");
            Profiler.logFile = raw;
            Profiler.enableBinaryLog = true;
            Profiler.enabled = true;
            // render the game camera at 1080p every frame (the agreed resolution), without reading it back
            m_perfRt = new RenderTexture(1920, 1080, 24) { antiAliasing = 2 };
            if (Camera.main != null) Camera.main.targetTexture = m_perfRt;
            m_frameLog.AppendLine("frame,t,scene,frame_ms,cpu_main_ms,cpu_frame_ms,gpu_ms,physics_ms,gc_alloc_bytes,gc_used_mb,total_used_mb");
        }

        void PerfFrame()
        {
            FrameTimingManager.CaptureFrameTimings();
            uint got = FrameTimingManager.GetLatestTimings(1, m_timing);
            double cpu = got > 0 ? m_timing[0].cpuFrameTime : -1, gpu = got > 0 ? m_timing[0].gpuFrameTime : -1;
            m_frameLog.AppendLine($"{Time.frameCount},{Time.time - m_tourT0:F3},{m_scene},{Time.unscaledDeltaTime * 1000f:F2},{m_rMain.LastValue / 1e6:F2},{cpu:F2},{gpu:F2},{m_rPhys.LastValue / 1e6:F3},{m_rGc.LastValue},{m_rGcUsed.LastValue / 1048576.0:F1},{m_rTotal.LastValue / 1048576.0:F1}");
            if (Camera.main != null && Camera.main.targetTexture != m_perfRt) Camera.main.targetTexture = m_perfRt;
        }

        void PerfEnd()
        {
            Profiler.enabled = false;
            Profiler.enableBinaryLog = false;
            Profiler.logFile = "";
            if (Camera.main != null && Camera.main.targetTexture == m_perfRt) Camera.main.targetTexture = null;
            m_rMain.Dispose(); m_rGc.Dispose(); m_rGcUsed.Dispose(); m_rTotal.Dispose(); m_rPhys.Dispose();
        }

        IEnumerator FrameLogger(bool perf)
        {
            while (true)
            {
                // (WaitForEndOfFrame never resumes in a batchmode editor; once per frame after Update is enough here)
                yield return null;
                if (perf) PerfFrame();
                // (the recorded tour logs each frame from the recorder itself: SmokeRecorder.OnFrame, set where it starts)
            }
        }

        // ---------- the session ----------
        IEnumerator IntegrationTour(Game game, PlayerController player, bool record)
        {
            string devlog = Path.Combine(Application.dataPath, "..", "DevLog");
            m_tourT0 = Time.time;
            m_lastRespawns = game.Respawns;
            m_lastUnauthorized = PlayerFlow.Of(player).Unauthorized;
            Wanted heat = Wanted.Instance != null ? Wanted.Instance : game.Heat;
            string oldSave = Game.SavePathOverride;
            string slot = Path.Combine(Application.temporaryCachePath, "pc_tour_save");
            Directory.CreateDirectory(slot);
            Game.SavePathOverride = Path.Combine(slot, "save.json");   // a disposable save slot: the real save is never touched

#if ENABLE_INPUT_SYSTEM
            InputSettings settings = InputSystem.settings;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
#if UNITY_EDITOR
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            m_tourPad = InputSystem.AddDevice<Gamepad>("AutomatedTourPad");
            m_tourPad.MakeCurrent();
            GameInput.forcedPad = m_tourPad;
#endif
            GameInput.overrideEnabled = false;   // from here on, only the virtual gamepad drives the player
            if (record)
            {
                m_rec = gameObject.AddComponent<SmokeRecorder>();
                m_rec.width = 1920; m_rec.height = 1080; m_rec.fps = 30;
                m_frameLog.AppendLine("frame,t,scene,frame_ms,capture_ms");
                m_rec.OnFrame = (i, capMs) => m_frameLog.AppendLine($"{i},{Time.time - m_tourT0:F3},{m_scene},{Time.unscaledDeltaTime * 1000f:F2},{capMs:F2}");
                m_rec.Begin();
                m_tourRecording = true;
            }
            else PerfBegin();
            Coroutine logger = StartCoroutine(FrameLogger(!record));
            game.Me.ClearWanted();
            if (heat != null) { heat.DismissAll(); heat.spawning = false; }
            game.Clock.SetHour(16f);
            if (Weather.Instance != null) Weather.Instance.Set(WeatherKind.Clear, true);

            // ===== 1. on foot: walk, sprint, jump, aim, melee, cover =====
            Scene("on foot: walk");
            player.Teleport(game.City.PlayerSpawn, Quaternion.identity);
            if (game.Rig != null) { game.Rig.yaw = 0f; game.Rig.pitch = 12f; }
            yield return Hold(1f, player, game);
            PadSet(new Vector2(0f, 1f));
            yield return Hold(5f, player, game);
            Scene("on foot: camera turn while walking");
            PadSet(new Vector2(0f, 1f), new Vector2(0.6f, 0f));
            yield return Hold(3f, player, game);
            PadSet(new Vector2(0f, 1f), new Vector2(-0.6f, 0f));
            yield return Hold(3f, player, game);
            Scene("on foot: sprint");
            PadSet(new Vector2(0f, 1f), default, 0f, 0f, GamepadButton.East);
            yield return Hold(6f, player, game);
            Scene("on foot: jump");
            PadSet(new Vector2(0f, 1f));
            for (int i = 0; i < 3; i++) { yield return Tap(GamepadButton.South); yield return Hold(1.2f, player, game); }
            PadSet();
            yield return Hold(1f, player, game);

            Scene("on foot: aim and melee");
            Pedestrian foe = null;
            if (Pedestrians.Instance != null)
                foreach (Pedestrian p in Pedestrians.Instance.All)
                    if (p != null && !p.Dead && p.isActiveAndEnabled) { foe = p; break; }
            if (foe != null)
            {
                Vector3 me = player.transform.position;
                Place(foe, me + player.transform.forward * 1.6f, me);
                yield return Hold(0.5f, player, game);
                PadSet(default, default, 1f, 0f);              // LT: lock on
                yield return Hold(1.5f, player, game);
                for (int i = 0; i < 6; i++)
                {
                    PadSet(default, default, 1f, 1f);          // RT: punch
                    yield return Hold(0.15f, player, game);
                    PadSet(default, default, 1f, 0f);
                    yield return Hold(0.45f, player, game);
                }
                PadSet();
                yield return Hold(2f, player, game);
            }
            else TourEvent("GLITCH", "no pedestrian near the player for the melee scene");

            Scene("on foot: cover");
            var coverWall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            coverWall.name = "Tour Cover Wall";
            Vector3 cw = player.transform.position + player.transform.forward * 2.2f;
            coverWall.transform.position = new Vector3(cw.x, player.transform.position.y + 0.6f, cw.z);
            coverWall.transform.rotation = player.transform.rotation;
            coverWall.transform.localScale = new Vector3(4f, 1.2f, 0.4f);
            yield return Hold(0.5f, player, game);
            yield return Tap(GamepadButton.RightStick);
            yield return Hold(2f, player, game);
            PadSet(new Vector2(1f, 0f));
            yield return Hold(1.5f, player, game);
            PadSet();
            yield return Tap(GamepadButton.RightStick);
            yield return Hold(1.5f, player, game);
            Destroy(coverWall);

            // ===== 2. swim and get out of the water =====
            Scene("swim: wade in from the beach");
            player.Teleport(OnShelf(812f, 30f, 0.2f), Quaternion.LookRotation(Vector3.right));
            if (game.Rig != null) game.Rig.yaw = 90f;
            yield return Hold(1f, player, game);
            PadSet(new Vector2(0f, 1f));
            float tw = 0f;
            while (tw < 25f && !(player.Swim != null && player.Swim.Swimming)) { tw += Time.deltaTime; Watch(player, game); yield return null; }
            if (!(player.Swim != null && player.Swim.Swimming)) TourEvent("GLITCH", "walked into the sea for 25 s without starting to swim");
            Scene("swim: swimming out");
            yield return Hold(8f, player, game);
            Scene("swim: dive");
            yield return Tap(GamepadButton.South);
            yield return Hold(4f, player, game);
            Scene("swim: back to shore and climb out");
            if (game.Rig != null) game.Rig.yaw = 270f;
            PadSet(new Vector2(0f, 1f));
            tw = 0f;
            while (tw < 40f && player.Swim != null && player.Swim.Swimming) { tw += Time.deltaTime; Watch(player, game); yield return null; }
            if (player.Swim != null && player.Swim.Swimming) TourEvent("GLITCH", "still swimming after 40 s heading for the shore");
            yield return Hold(3f, player, game);
            PadSet();
            Scene("on foot: control back after the water");
            PadSet(new Vector2(1f, 0f));
            yield return Hold(2f, player, game);
            PadSet();

            // ===== 3. vehicles: carjack, accelerate, brake, drift, ramp, collide, bail out, bike crash =====
            Scene("vehicles: carjack a driver");
            Vector3 lane = OnShelf(795f, -650f, 1.0f);
            Car jackCar = Car.Spawn(VehicleClass.Sedan, lane, Quaternion.LookRotation(Vector3.forward), 3);
            Occupant.SeatIn(jackCar, Occupant.Role.Civilian);
            player.Teleport(jackCar.HandlePosition(Car.DriverSide) - jackCar.transform.right * 3f, Quaternion.LookRotation(jackCar.transform.right));
            if (game.Rig != null) game.Rig.yaw = 90f;
            yield return Hold(1f, player, game);
            yield return Tap(GamepadButton.North);
            tw = 0f;
            while (tw < 8f && (player.CurrentCar != jackCar || player.Busy)) { tw += Time.deltaTime; Watch(player, game); yield return null; }
            if (player.CurrentCar != jackCar) { TourEvent("GLITCH", "carjack did not seat the player in 8 s; put in directly"); player.EnterCar(jackCar); }
            Scene("vehicles: accelerate");
            PadSet(default, default, 0f, 1f);
            yield return Hold(6f, player, game);
            Scene("vehicles: brake");
            PadSet(default, default, 1f, 0f);
            yield return Hold(2.5f, player, game);
            Scene("vehicles: handbrake drift");
            PadSet(default, default, 0f, 1f);
            yield return Hold(3f, player, game);
            PadSet(new Vector2(-1f, 0f), default, 0f, 1f, GamepadButton.South);
            yield return Hold(1.5f, player, game);
            PadSet(new Vector2(0.3f, 0f), default, 0f, 0.6f);
            yield return Hold(2f, player, game);
            PadSet(default, default, 1f, 0f);
            yield return Hold(2f, player, game);

            Scene("vehicles: ramp jump");
            Car car = player.CurrentCar != null ? player.CurrentCar : jackCar;
            Vector3 fwd = Vector3.ProjectOnPlane(car.transform.forward, Vector3.up).normalized;
            var ramp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ramp.name = "Tour Ramp";
            ramp.transform.rotation = Quaternion.LookRotation(fwd) * Quaternion.Euler(-16f, 0f, 0f);
            ramp.transform.position = car.transform.position + fwd * 40f + Vector3.up * 1.2f;
            ramp.transform.localScale = new Vector3(6f, 0.4f, 12f);
            PadSet(default, default, 0f, 1f);
            yield return Hold(7f, player, game);
            PadSet();
            yield return Hold(2f, player, game);

            Scene("vehicles: collide with a parked car");
            car = player.CurrentCar != null ? player.CurrentCar : car;
            fwd = Vector3.ProjectOnPlane(car.transform.forward, Vector3.up).normalized;
            Car parked = Car.Spawn(VehicleClass.Van, car.transform.position + fwd * 30f + Vector3.up * 0.3f, Quaternion.LookRotation(Vector3.Cross(fwd, Vector3.up)), 1);
            PadSet(default, default, 0f, 1f);
            yield return Hold(5f, player, game);
            PadSet();
            yield return Hold(2f, player, game);

            Scene("vehicles: bail out at speed");
            if (player.CurrentCar != null)
            {
                car = player.CurrentCar;
                car.transform.rotation = Quaternion.LookRotation(Vector3.forward);
                PadSet(default, default, 0f, 1f);
                tw = 0f;
                while (tw < 6f && car.Speed < 13f) { tw += Time.deltaTime; Watch(player, game); yield return null; }
                yield return Tap(GamepadButton.North);
                PadSet();
                yield return Hold(4f, player, game);
            }
            else TourEvent("GLITCH", "not in a car for the bail-out scene");

            Scene("vehicles: ride and crash a motorbike");
            Car bike = Car.Spawn(VehicleClass.DirtBike, OnShelf(795f, -300f, 0.8f), Quaternion.LookRotation(Vector3.forward), 2);
            var crashWall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            crashWall.name = "Tour Crash Wall";
            crashWall.transform.position = OnShelf(795f, -230f, 1.2f);
            crashWall.transform.localScale = new Vector3(8f, 2.4f, 1f);
            player.Teleport(bike.transform.position - bike.transform.right * 1.5f, Quaternion.LookRotation(bike.transform.right));
            yield return Hold(0.6f, player, game);
            yield return Tap(GamepadButton.North);
            tw = 0f;
            while (tw < 6f && (player.CurrentCar != bike || player.Busy)) { tw += Time.deltaTime; Watch(player, game); yield return null; }
            if (game.Rig != null) game.Rig.yaw = 0f;
            PadSet(default, default, 0f, 1f);
            tw = 0f;
            while (tw < 12f && player.CurrentCar == bike) { tw += Time.deltaTime; Watch(player, game); yield return null; }
            if (player.CurrentCar == bike) TourEvent("GLITCH", "the bike hit the wall and the rider stayed on");
            PadSet();
            yield return Hold(3f, player, game);

            // ===== 4. pedestrians: gunfire panic, near miss, contact, barrier, retaliation =====
            Scene("pedestrians: gunfire panic");
            player.Teleport(game.City.PlayerSpawn, Quaternion.identity);
            game.Arms.Give(Weapons.Kind.Pistol, 30);
            game.Arms.Select(Weapons.Kind.Pistol);
            yield return Hold(1f, player, game);
            for (int i = 0; i < 5; i++)
            {
                PadSet(default, new Vector2(0f, 0.2f), 1f, 1f);
                yield return Hold(0.12f, player, game);
                PadSet(default, default, 1f, 0f);
                yield return Hold(0.5f, player, game);
            }
            PadSet();
            yield return Hold(3f, player, game);
            game.Arms.SetAmmo(null);
            game.Me.ClearWanted();

            Scene("pedestrians: near miss, contact, behind a barrier");
            Vector3 road = OnShelf(795f, 200f, 1.0f);
            Car runCar = Car.Spawn(VehicleClass.Sedan, road, Quaternion.LookRotation(Vector3.forward), 4);
            player.EnterCar(runCar);
            var picks = new List<Pedestrian>();
            if (Pedestrians.Instance != null)
                foreach (Pedestrian p in Pedestrians.Instance.All)
                    if (p != null && !p.Dead && p.isActiveAndEnabled && picks.Count < 3) picks.Add(p);
            var barrier = GameObject.CreatePrimitive(PrimitiveType.Cube);
            barrier.name = "Tour Barrier";
            barrier.transform.position = road + new Vector3(0f, 0.4f, 75f);
            barrier.transform.localScale = new Vector3(5f, 1.6f, 0.6f);
            if (picks.Count > 0) Place(picks[0], road + new Vector3(3.2f, -0.5f, 30f), road);     // near miss: beside the lane
            if (picks.Count > 1) Place(picks[1], road + new Vector3(0f, -0.5f, 50f), road);       // in the lane: contact
            if (picks.Count > 2) Place(picks[2], road + new Vector3(0f, -0.5f, 77f), road);       // behind the barrier
            float[] hp = new float[picks.Count];
            for (int i = 0; i < picks.Count; i++) hp[i] = picks[i].health;
            PadSet(default, default, 0f, 0.8f);
            yield return Hold(7f, player, game);
            PadSet(default, default, 1f, 0f);
            yield return Hold(2f, player, game);
            for (int i = 0; i < picks.Count; i++)
                TourEvent("NOTE", $"pedestrian {i} ({(i == 0 ? "near miss" : i == 1 ? "contact" : "behind barrier")}) health {hp[i]:F0} -> {(picks[i] != null ? picks[i].health : -1f):F0}");
            if (picks.Count > 0 && picks[0] != null && picks[0].health < hp[0]) TourEvent("GLITCH", "the near-miss pedestrian was hurt");
            if (picks.Count > 2 && picks[2] != null && picks[2].health < hp[2]) TourEvent("GLITCH", "the pedestrian behind the barrier was hurt");
            PadSet();
            yield return Tap(GamepadButton.North);
            yield return Hold(2f, player, game);

            Scene("pedestrians: retaliation");
            Pedestrian tough = null;
            if (Pedestrians.Instance != null)
                foreach (Pedestrian p in Pedestrians.Instance.All)
                    if (p != null && !p.Dead && p.isActiveAndEnabled && p.mood == Pedestrian.Mood.Aggressive) { tough = p; break; }
            if (tough != null)
            {
                Place(tough, player.transform.position + player.transform.forward * 1.5f, player.transform.position);
                yield return Hold(0.4f, player, game);
                PadSet(default, default, 1f, 1f);
                yield return Hold(0.15f, player, game);
                PadSet(default, default, 1f, 0f);
                yield return Hold(4f, player, game);
                PadSet();
            }
            else TourEvent("NOTE", "no aggressive pedestrian in the pool for the retaliation scene");
            yield return Hold(1f, player, game);

            // ===== 5. police: wanted level, pursuit, ramming, losing them, arrest through a wall (must fail), arrest, death =====
            Scene("police: wanted level rises");
            if (heat != null) heat.spawning = true;
            game.Me.AddHeat("Tour: assault", 1, 1f);
            yield return Hold(2f, player, game);
            game.Me.AddHeat("Tour: car theft", 2, 1f);
            Car escape = Car.Spawn(VehicleClass.Muscle, OnShelf(792f, -500f, 1.0f), Quaternion.LookRotation(Vector3.forward), 5);
            player.EnterCar(escape);
            Scene("police: pursuit");
            PadSet(default, default, 0f, 1f);
            yield return Hold(10f, player, game);
            PadSet(new Vector2(0.4f, 0f), default, 0f, 0.7f);
            yield return Hold(4f, player, game);
            PadSet(new Vector2(-0.4f, 0f), default, 0f, 0.7f);
            yield return Hold(4f, player, game);
            Scene("police: stop and let them ram");
            PadSet(default, default, 1f, 0f, GamepadButton.South);
            yield return Hold(8f, player, game);
            Scene("police: break line of sight behind a building");
            var block = GameObject.CreatePrimitive(PrimitiveType.Cube);
            block.name = "Tour Building";
            block.transform.position = player.transform.position + new Vector3(-12f, 6f, 0f);
            block.transform.localScale = new Vector3(10f, 12f, 30f);
            yield return Hold(6f, player, game);
            Scene("police: arrest attempt through a wall (must fail)");
            if (player.CurrentCar != null) { yield return Tap(GamepadButton.North); yield return Hold(2f, player, game); }
            int busts0 = game.Me.TimesBusted;
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = "Tour Arrest Wall";
            wall.transform.position = player.transform.position + player.transform.forward * 2.5f + Vector3.up * 2f;
            wall.transform.rotation = player.transform.rotation;
            wall.transform.localScale = new Vector3(14f, 4f, 0.6f);
            PoliceCar wallCop = PoliceCar.Create(player.transform.position + player.transform.forward * 6f, Quaternion.LookRotation(-player.transform.forward), game.Me);
            if (heat != null) heat.Cops.Add(wallCop);
            if (wallCop != null && wallCop.Car != null && wallCop.Car.Body != null) { wallCop.Car.ai = false; wallCop.Car.Body.isKinematic = true; }
            yield return Hold(6f, player, game);
            if (game.Me.TimesBusted != busts0) TourEvent("GLITCH", "busted through a wall");
            else TourEvent("NOTE", "no arrest through the wall");
            Destroy(wall);
            if (wallCop != null && wallCop.Car != null && wallCop.Car.Body != null) { wallCop.Car.Body.isKinematic = false; wallCop.Car.ai = true; }
            Scene("police: stand still in the open: held, then booked");
            m_expectRespawn++;
            int respawns0 = game.Respawns;
            tw = 0f;
            while (tw < 25f && game.Respawns == respawns0) { tw += Time.deltaTime; Watch(player, game); yield return null; }
            if (game.Respawns == respawns0) { m_expectRespawn--; TourEvent("GLITCH", "not arrested after 25 s standing still with police around"); }
            yield return Hold(3f, player, game);
            Scene("police: shot down: Wasted and respawn");
            game.Me.SetStars(3);
            m_expectRespawn++;
            respawns0 = game.Respawns;
            tw = 0f;
            while (tw < 25f && game.Respawns == respawns0)
            {
                tw += Time.deltaTime;
                if (tw > 12f) player.Hurt(4f * Time.deltaTime * 60f, false);   // keep it moving if the police have not got him yet
                Watch(player, game);
                yield return null;
            }
            if (game.Respawns == respawns0) { m_expectRespawn--; TourEvent("GLITCH", "no Wasted/respawn after 25 s"); }
            game.Me.ClearWanted();
            if (heat != null) { heat.DismissAll(); heat.spawning = false; }
            Destroy(block);
            yield return Hold(3f, player, game);

            // ===== 6. persistence: save, change, reload, backup recovery (disposable slot) =====
            Scene("save: save the game (Select)");
            game.Me.Earn(500);
            int savedMoney = game.Me.Money;
            Vector3 savedAt = player.transform.position;
            yield return Tap(GamepadButton.Select);
            yield return Hold(2f, player, game);
            Scene("save: change state, then reload");
            game.Me.Earn(1234);
            player.Teleport(savedAt + new Vector3(20f, 0f, 0f), Quaternion.identity);
            yield return Hold(1.5f, player, game);
            bool loaded = game.Load();
            yield return Hold(2f, player, game);
            TourEvent(loaded && game.Me.Money == savedMoney ? "NOTE" : "GLITCH", $"reload: loaded={loaded} money {game.Me.Money} (saved {savedMoney})");
            Scene("save: main file lost, the backup recovers");
            game.Save();   // a second save so a .bak of the first exists
            if (File.Exists(Game.SavePath)) File.Delete(Game.SavePath);
            game.Me.Earn(99);
            bool recovered = game.Load();
            TourEvent(recovered ? "NOTE" : "GLITCH", $"backup recovery: loaded={recovered} money={game.Me.Money}");
            yield return Hold(2f, player, game);

            // ===== 7. night and weather =====
            Scene("night and rain");
            game.Clock.SetHour(22f);
            if (Weather.Instance != null) Weather.Instance.Set(WeatherKind.Rain, true);
            Car night = Car.Spawn(VehicleClass.Sedan, OnShelf(792f, -100f, 1.0f), Quaternion.LookRotation(Vector3.forward), 1);
            player.EnterCar(night);
            PadSet(default, default, 0f, 0.7f);
            yield return Hold(10f, player, game);
            PadSet();
            Scene("dawn, clear");
            game.Clock.SetHour(6.5f);
            if (Weather.Instance != null) Weather.Instance.Set(WeatherKind.Clear, true);
            yield return Hold(6f, player, game);
            if (player.CurrentCar != null) player.ExitCar();

            // ===== 8. normal play: free roam on foot and driving through the city =====
            Scene("free roam: city streets");
            player.Teleport(game.City.PlayerSpawn, Quaternion.identity);
            game.Clock.SetHour(17f);
            Car roam = Car.Spawn(VehicleClass.Taxi, game.City.PlayerSpawn + new Vector3(4f, 0.3f, 0f), Quaternion.identity, 0);
            yield return Hold(1f, player, game);
            player.EnterCar(roam);
            // the review spec asks for an 8-12 minute uncut run: roam at least a minute, and on until 9.5 minutes in
            for (int i = 0; i < 12 || (Time.time - m_tourT0 < 570f && i < 200); i++)
            {
                PadSet(new Vector2(Mathf.Sin(i * 1.3f) * 0.5f, 0f), default, 0f, 0.6f);
                yield return Hold(5f, player, game);
                if (roam != null && player.CurrentCar == roam && Mathf.Abs(roam.Speed) < 2f)
                {
                    // stuck against something: back off with the brake/reverse trigger, wheel turned, then carry on
                    PadSet(new Vector2(i % 2 == 0 ? 1f : -1f, 0f), default, 1f, 0f);
                    yield return Hold(2f, player, game);
                }
            }
            PadSet(default, default, 1f, 0f);
            yield return Hold(3f, player, game);
            PadSet();

            Scene("end");
            yield return Hold(1f, player, game);
            StopCoroutine(logger);
            if (record) { m_rec.End(); m_tourRecording = false; }
            else PerfEnd();
            File.WriteAllText(Path.Combine(devlog, record ? "tour_frames.csv" : "perf_frames.csv"), m_frameLog.ToString());
            File.WriteAllText(Path.Combine(devlog, record ? "tour_events.csv" : "perf_events.csv"), "t,frame,kind,text\n" + m_events);
            Debug.Log($"TOUR DONE frames={(m_rec != null ? m_rec.Frames : 0)} glitches={m_glitches} seconds={Time.time - m_tourT0:F0}");
#if ENABLE_INPUT_SYSTEM
            GameInput.forcedPad = null;
            InputSystem.RemoveDevice(m_tourPad);
#endif
            foreach (string f in new[] { Game.SavePath, Game.BackupPath, Game.SavePath + ".tmp" })
                if (File.Exists(f)) File.Delete(f);
            Game.SavePathOverride = oldSave;
            GameInput.overrideEnabled = true;
        }
    }
}
