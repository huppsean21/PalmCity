using System.Collections;
using System.IO;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
#endif

namespace PalmCity
{
    /// <summary>
    /// Automated play test. Runs only when the file DevLog/smoke.request exists next to the
    /// Assets folder. It plays the game through code and logs PASS or FAIL for each check,
    /// so a regression shows up without anyone having to play.
    /// </summary>
    public partial class SmokeTest : MonoBehaviour
    {
        /// <summary>True for the whole session when this run is an automated test.</summary>
        public static bool IsRequested { get; private set; }
        /// <summary>True when the request asked only for the walking (foot-slide) measurements.</summary>
        public static bool OnlyGait { get; private set; }
        /// <summary>True when the request asked only for the street density checks.</summary>
        public static bool OnlyDensity { get; private set; }
        public static bool OnlyFight { get; private set; }
        /// <summary>True when the request asked only for the motion strip pictures (no checks).</summary>
        public static bool OnlyMotion { get; private set; }
        public static bool OnlyVideo { get; private set; }
        public static bool OnlyCover { get; private set; }
        /// <summary>True when the request asked only for car-vs-pedestrian impact checks (DMG-09).</summary>
        public static bool OnlyPedHit { get; private set; }
        /// <summary>The movement and melee checks of this lane ("trav" or "trav.bump,trav.vault"...): bump, camera, tired, jump, fall, vault, climb, dodge, punch, swim.</summary>
        public static bool OnlyTrav { get; private set; }
        static string s_travRequest = "";
        /// <summary>True when the request asked only for the movement reel (one clip per mechanic, DevLog/video_*).</summary>
        public static bool OnlyReel { get; private set; }

        /// <summary>
        /// Checks for the request file and removes it, so the test runs once and never
        /// surprises someone who presses Play later.
        /// </summary>
        public static bool ConsumeRequest()
        {
            IsRequested = false;
#if UNITY_EDITOR
            string path = Path.Combine(Application.dataPath, "..", "DevLog", "smoke.request");
            if (File.Exists(path))
            {
                // "gait" in the file: only the quick walking measurements (for tuning animation speeds)
                string request = File.ReadAllText(path);
                OnlyGait = request.Contains("gait");
                OnlyDensity = request.Contains("density");
                // "only=world.light,world.sea": a targeted pass that runs just those sections (each one whole: no check
                // inside a section is skipped or loosened); the full smoke is the default
                Only = null;
                foreach (string part in request.Split(new[] { ' ', '\n', '\r', ';' }, System.StringSplitOptions.RemoveEmptyEntries))
                    if (part.StartsWith("only="))
                        Only = new System.Collections.Generic.HashSet<string>(part.Substring(5).Split(new[] { ',' }, System.StringSplitOptions.RemoveEmptyEntries));
                // "fight": only on-foot movement, fighting and hands
                OnlyFight = request.Contains("fight");
                // "motion": only the frame strips of each motion, for comparing against Vice City
                OnlyMotion = request.Contains("motion");
                // "video": a real-time recording of movement and combat in use (DevLog/video frames)
                OnlyVideo = request.Contains("video");
                // "cover": only cover, ragdoll deaths and the police and player-state checks they touch
                OnlyCover = request.Contains("cover");
                // "pedhit": only the car-vs-pedestrian impact checks
                OnlyPedHit = request.Contains("pedhit");
                // "tour": the recorded integration review session; "perf": the same session unrecorded, profiled
                ReadTourRequest(request);
                // "trav": the traversal, stamina, camera, fall and melee checks (all, or named: trav.vault ...)
                OnlyTrav = request.Contains("trav");
                s_travRequest = request;
                OnlyReel = request.Contains("mvreel");
                File.Delete(path);
                IsRequested = true;
            }
#endif
            return IsRequested;
        }

        /// <summary>Sections of a targeted pass (null = the full smoke). Names: graphics, world (all of it) or world.build,
        /// world.perf, world.streets, world.beach, world.shots, world.sea, world.rain, world.props, world.facades, world.flicker, world.light, world.draw,
        /// world.flare, world.downtown; video records the world video too.</summary>
        static System.Collections.Generic.HashSet<string> Only;

        /// <summary>True when this section runs: always in the full smoke, else when it (or its group) was asked for.
        /// world.flare goes with world.light (both are about the light).</summary>
        static bool Sec(string name)
        {
            if (Only == null) return true;
            if (Only.Contains(name)) return true;
            int dot = name.IndexOf('.');
            if (dot > 0 && Only.Contains(name.Substring(0, dot))) return true;
            return name == "world.flare" && Only.Contains("world.light");
        }

        int m_pass, m_fail;
        float m_startYaw;

        void Check(string name, bool ok, string detail = "")
        {
            if (ok) m_pass++; else m_fail++;
            // [t=...] play time, so the review packet can give each section a duration
            Debug.Log($"SMOKE {(ok ? "PASS" : "FAIL")}: {name} {detail} [t={Time.realtimeSinceStartup:F1}s]");
        }

        IEnumerator Start()
        {
            Game game = Game.Instance;
            PlayerController player = game.Player;
            GameInput.overrideEnabled = true;
            m_startYaw = game.Rig != null ? game.Rig.yaw : 0f;

            // this test must not touch a real save
            player.Teleport(game.City.PlayerSpawn, Quaternion.identity);
            int moneyAtStart = game.Me.Money;

            yield return new WaitForSeconds(1.5f);

            if (OnlyDensity)
            {
                yield return StartCoroutine(DensityChecks(game, player));
                Debug.Log($"SMOKE DONE pass={m_pass} fail={m_fail}");
                GameInput.overrideEnabled = false;
                yield break;
            }
            // the lane modes (trav, mvreel, pedhit, gait, fight, cover, motion) have their own runners below
            bool laneMode = OnlyTrav || OnlyReel || OnlyPedHit || OnlyGait || OnlyFight || OnlyCover || OnlyMotion;
            if (Only != null && !laneMode)
            {
                float tOnly = Time.realtimeSinceStartup;
                Debug.Log("SMOKE INFO: targeted pass, sections=" + string.Join(",", Only));
                if (Sec("graphics")) yield return StartCoroutine(GraphicsChecks(game, player));
                bool anyWorld = false;
                foreach (string o in Only) if (o == "world" || o.StartsWith("world.")) anyWorld = true;
                if (anyWorld) yield return StartCoroutine(WorldChecks(game, player));
                if (Only.Contains("video") && WorldVideo.ConsumeRequest())
                    yield return StartCoroutine(WorldVideo.Record(game, player));
                Debug.Log($"SMOKE INFO: targeted pass took {Time.realtimeSinceStartup - tOnly:F0} s of play time");
                Debug.Log($"SMOKE DONE pass={m_pass} fail={m_fail} (targeted: {string.Join(",", Only)})");
                GameInput.overrideEnabled = false;
                yield break;
            }

            if (OnlyTour || OnlyPerf)
            {
                yield return StartCoroutine(IntegrationTour(game, player, OnlyTour));
                Debug.Log($"SMOKE DONE pass={m_pass} fail={m_fail}");
                GameInput.overrideEnabled = false;
                yield break;
            }
            if (OnlyVideo)
            {
                yield return StartCoroutine(VideoReel(game, player));
                Debug.Log($"SMOKE DONE pass={m_pass} fail={m_fail}");
                GameInput.overrideEnabled = false;
                yield break;
            }
            if (OnlyCover)
            {
                yield return StartCoroutine(CoverChecks(game, player));
                yield return StartCoroutine(PlayerStateChecks(game, player));
                Debug.Log($"SMOKE DONE pass={m_pass} fail={m_fail}");
                GameInput.overrideEnabled = false;
                yield break;
            }
            if (OnlyReel && !OnlyTrav)
            {
                yield return StartCoroutine(MoveReel(game, player));
                Debug.Log($"SMOKE DONE pass={m_pass} fail={m_fail}");
                GameInput.overrideEnabled = false;
                yield break;
            }
            if (OnlyTrav)
            {
                yield return StartCoroutine(TravelChecks(game, player));
                if (OnlyPedHit) yield return StartCoroutine(CarHitPedestrianChecks(game, player));
                // trav + gait: also the stride and arm-swing checks the new poses could disturb
                if (OnlyGait) { yield return StartCoroutine(GaitChecks(game, player)); yield return StartCoroutine(ArmChecks(game, player)); }
                // trav + mvreel in one request: the checks first, then the clips, in one Unity run
                if (OnlyReel) yield return StartCoroutine(MoveReel(game, player));
                Debug.Log($"SMOKE DONE pass={m_pass} fail={m_fail}");
                GameInput.overrideEnabled = false;
                yield break;
            }
            if (OnlyPedHit)
            {
                yield return StartCoroutine(CarHitPedestrianChecks(game, player));
                Debug.Log($"SMOKE DONE pass={m_pass} fail={m_fail}");
                GameInput.overrideEnabled = false;
                yield break;
            }
            if (OnlyMotion)
            {
                yield return StartCoroutine(MotionStrips(game, player));
                Debug.Log($"SMOKE DONE pass={m_pass} fail={m_fail}");
                GameInput.overrideEnabled = false;
                yield break;
            }
            if (OnlyFight)
            {
                yield return StartCoroutine(MovementChecks(game, player));
                yield return StartCoroutine(ArmChecks(game, player));
                yield return StartCoroutine(MeleeChecks(game, player));
                yield return StartCoroutine(HandChecks(game, player));
                yield return StartCoroutine(SprintPicture(game, player));
                yield return StartCoroutine(SlopeChecks(game, player));
                yield return StartCoroutine(SwimChecks(game, player));
                Debug.Log($"SMOKE DONE pass={m_pass} fail={m_fail}");
                GameInput.overrideEnabled = false;
                yield break;
            }
            if (OnlyGait)
            {
                yield return StartCoroutine(GaitChecks(game, player));
                Debug.Log($"SMOKE DONE pass={m_pass} fail={m_fail}");
                GameInput.overrideEnabled = false;
                yield break;
            }

            // world
            Check("city built", GameObject.Find("City") != null && GameObject.Find("City").transform.childCount > 40);
            Check("cars spawned", Car.All.Count > 5, "count=" + Car.All.Count);
            Check("houses use the downloaded models", CityKit.Placed > 40 && game.City.HouseDoors.Count >= CityKit.Placed, "placed=" + CityKit.Placed);
            int modelled = 0;
            foreach (Car c in Car.All)
                if (c.ModelName != null) modelled++;
            int near = 0, far = 0;
            foreach (Car c in Car.All)
            {
                if (c.DetailLevel == 0) near++;
                else if (c.DetailLevel > 0) far++;
            }
            Check("distant cars drop detail", near >= 1 && far >= 5, $"near={near} far={far}");
            Check("cars wear the downloaded models", modelled >= Car.All.Count - 1, "modelled=" + modelled + " first=" + Car.All[0].ModelName);
            Check("player on ground", player.IsGrounded && Mathf.Abs(player.transform.position.y - 0.2f) < 0.4f,
                "y=" + player.transform.position.y.ToString("F2"));

            Check("sounds generated", Sfx.Ready && Sfx.Engine != null && Sfx.Engine.samples > 1000
                && Sfx.Step != null && Sfx.Cheat != null && Sfx.Ocean != null && Sfx.Crash != null);

            // world dressing and time of day
            Check("street lamps built", StreetLights.Count > 150, "count=" + StreetLights.Count);
            Check("trees planted", CityBuilder.TreeCount > 30, "count=" + CityBuilder.TreeCount);
            Check("foliage shaders work", Foliage.ShadersOk);
            Check("picture effects active", PostFX.Instance != null && PostFX.Instance.Active);
            Check("street detail placed", CityBuilder.DetailCount > 400, "count=" + CityBuilder.DetailCount);
            Check("roads and crossings laid", GameObject.Find("Roads") != null && GameObject.Find("Roads").transform.childCount > 250,
                "pieces=" + (GameObject.Find("Roads") != null ? GameObject.Find("Roads").transform.childCount : 0));
            Check("surfaces have detail and relief", Prims.Mat(Color.white, Surface.Asphalt).GetTexture("_BumpMap") != null
                && Prims.Mat(Color.white, Surface.Road).GetTexture("_BumpMap") != null && Prims.Mat(Color.white, Surface.Facade).GetTexture("_BumpMap") != null
                && Prims.Mat(Color.white, Surface.Grass).mainTexture.width >= 512);
            Check("tree shapes generated", Foliage.TreeVariants >= 3, "variants=" + Foliage.TreeVariants);
            Check("grass blades planted", GrassRenderer.Instance != null && GrassRenderer.Instance.TotalClumps > 20000,
                "clumps=" + (GrassRenderer.Instance != null ? GrassRenderer.Instance.TotalClumps : 0));
            Check("grass drawn near player", GrassRenderer.Instance != null && GrassRenderer.Instance.CellsDrawn > 0,
                "cells=" + (GrassRenderer.Instance != null ? GrassRenderer.Instance.CellsDrawn : 0));
            game.Clock.SetHour(12f);
            yield return null;
            Check("noon: sun up, lamps off", !StreetLights.On && game.Clock.sun.intensity > 1f && StreetLights.ActiveLights == 0);
            game.Clock.SetHour(0f);
            yield return null;
            Check("midnight: lamps on", StreetLights.On && game.Clock.sun.intensity < 0.3f && StreetLights.ActiveLights >= 6,
                "lights=" + StreetLights.ActiveLights);
            Check("clock text", game.Clock.ClockText == "00:00", game.Clock.ClockText);
            game.Clock.SetHour(10f);

            // walking
            int stepsBefore = Sfx.StepsPlayed;
            Vector3 before = player.transform.position;
            GameInput.overrideMove = new Vector2(0f, 1f);
            yield return new WaitForSeconds(0.3f);
            GaitOf(player).Restart();
            yield return new WaitForSeconds(0.7f);
            float runSlide = GaitOf(player).Measure(out string runSlideDetail, out float runSlideSide, out float runSlideYaw);
            float walked = Vector3.Distance(before, player.transform.position);
            Check("walk", walked > 3.5f && walked < 6.5f, "moved=" + walked.ToString("F2"));
            Check("legs swing while walking", player.Body != null && player.Body.Phase > 3f, "phase=" + (player.Body != null ? player.Body.Phase.ToString("F1") : "none"));
            Check("footsteps while walking", Sfx.StepsPlayed >= stepsBefore + 2, "steps=" + (Sfx.StepsPlayed - stepsBefore));
            string runClip = player.Body != null ? player.Body.MainClip : "";

            before = player.transform.position;
            GameInput.overrideSprint = true;
            yield return new WaitForSeconds(0.3f);
            GaitOf(player).Restart();
            yield return new WaitForSeconds(0.7f);
            float sprintSlide = GaitOf(player).Measure(out string sprintSlideDetail, out float sprintSlideSide, out float sprintSlideYaw);
            float sprinted = Vector3.Distance(before, player.transform.position);
            Check("sprint is faster", sprinted > walked + 2f, "moved=" + sprinted.ToString("F2"));
            string sprintClip = player.Body != null ? player.Body.MainClip : "";
            GameInput.overrideSprint = false;
            // a gentle push on the stick: a slow walk
            GameInput.overrideMove = new Vector2(0f, 0.3f);
            yield return new WaitForSeconds(0.3f);
            GaitOf(player).Restart();
            yield return new WaitForSeconds(0.5f);
            float walkSlide = GaitOf(player).Measure(out string walkSlideDetail, out float walkSlideSide, out float walkSlideYaw);
            string walkClip = player.Body != null ? player.Body.MainClip : "";
            GameInput.overrideMove = Vector2.zero;
            yield return new WaitForSeconds(0.6f);
            string idleClip = player.Body != null ? player.Body.MainClip : "";
            Check("animation follows speed: idle, walk, run and sprint", idleClip == "Idle" && walkClip == "Walk" && runClip == "Run" && sprintClip == "Sprint",
                $"idle={idleClip} walk={walkClip} run={runClip} sprint={sprintClip}");
            Debug.Log($"SMOKE INFO: foot slide while testing the walk: walk={walkSlide:F2} run={runSlide:F2} sprint={sprintSlide:F2}");

            yield return StartCoroutine(GaitChecks(game, player));
            // (the arm checks go before the movement checks so traffic comes back the way the driving checks expect)
            yield return StartCoroutine(ArmChecks(game, player));
            yield return StartCoroutine(MovementChecks(game, player));

            // money and cheats
            game.Me.Earn(100);
            Check("add money", game.Me.Money == moneyAtStart + 100);
            Check("spend money", game.Me.TrySpend(100) && game.Me.Money == moneyAtStart);
            Check("cannot overspend", !game.Me.TrySpend(game.Me.Money + 1) && game.Me.Money == moneyAtStart);
            Check("unknown cheat rejected", !CheatCodes.Apply("NOTACHEAT"));
            player.health = 10f;
            Check("HESOYAM", CheatCodes.Apply("hesoyam") && game.Me.Money == moneyAtStart + 250000 && player.health == player.maxHealth);

            // driving: spawn a car on the road south of the park and drive it
            // (north lane, heading west, which keeps clear of the parked cars)
            Vector3 road = new Vector3(-20f, 0.1f, CityBuilder.RoadCentre(CityBuilder.Blocks / 2) + 2.5f);
            Car car = Car.Spawn(CarType.Sedan, road, Quaternion.Euler(0f, -90f, 0f), 0);
            yield return new WaitForSeconds(1f);
            Check("car rests on road", Mathf.Abs(car.transform.position.y) < 0.15f, "y=" + car.transform.position.y.ToString("F2"));

            player.Teleport(car.ExitPosition, Quaternion.identity);
            yield return null;
            Check("car in reach", player.FindNearestCar() == car);
            player.EnterCar(car);
            Check("enter car", player.CurrentCar == car && car.Driver == player);
            Check("parked cars are silent", !Car.All[0].EngineOn);

            // the test is about the car itself, so the stretch of road it drives along is closed to traffic and
            // people for those few seconds (they come back after); anything it still hits gets logged
            // (kept closed every frame of the test: traffic can turn in from a junction or spawn mid-test)
            var closed = new System.Collections.Generic.List<GameObject>();
            float closeZc = CityBuilder.RoadCentre(CityBuilder.Blocks / 2), closeHalf = CityBuilder.RoadWidth * 0.5f + 3f;
            float closeX0 = car.transform.position.x;
            void CloseStretch()
            {
                bool OnStretch(Vector3 qPos) => qPos.x < closeX0 + 4f && qPos.x > closeX0 - 95f && Mathf.Abs(qPos.z - closeZc) < closeHalf;
                foreach (Car other in Car.All.ToArray())
                    if (other != null && other != car && other.gameObject.activeSelf && OnStretch(other.transform.position)) { other.gameObject.SetActive(false); closed.Add(other.gameObject); }
                foreach (Pedestrian ped in FindObjectsByType<Pedestrian>(FindObjectsSortMode.None))
                    if (ped != null && ped.gameObject.activeSelf && OnStretch(ped.transform.position)) { ped.gameObject.SetActive(false); closed.Add(ped.gameObject); }
            }
            CloseStretch();
            var crashLog = car.gameObject.AddComponent<SmokeCollisionLog>();
            Vector3 carStart = car.transform.position;
            GameInput.overrideMove = new Vector2(0f, 1f);
            for (float closeT = Time.time; Time.time - closeT < 3f;) { CloseStretch(); yield return null; }
            float driven = Vector3.Distance(carStart, car.transform.position);
            Check("drive forward", driven > 15f && car.Speed > 8f, $"moved={driven:F1} speed={car.Speed:F1}");
            Check("car has four turning wheels", car.WheelCount == 4 && car.WheelAngle != 0f, "wheels=" + car.WheelCount);
            Check("engine sound rises with speed", car.EngineOn && car.EnginePitch > 1.5f, "pitch=" + car.EnginePitch.ToString("F2"));

            // steer left, toward the wide side of the road, and measure before reaching the kerb
            float headingBefore = car.transform.eulerAngles.y;
            GameInput.overrideMove = new Vector2(-1f, 1f);
            for (float closeT = Time.time; Time.time - closeT < 0.5f;) { CloseStretch(); yield return null; }
            float turned = Mathf.Abs(Mathf.DeltaAngle(headingBefore, car.transform.eulerAngles.y));
            Check("steer", turned > 15f, "turned=" + turned.ToString("F0"));

            // cars must be able to climb kerbs instead of sliding along them
            GameInput.overrideMove = new Vector2(0f, 1f);
            for (float closeT = Time.time; Time.time - closeT < 1.2f;) { CloseStretch(); yield return null; }
            Check("kerb does not launch the car", car.transform.position.y < 1.2f, "y=" + car.transform.position.y.ToString("F2"));
            Check("car mounts kerb", car.transform.position.z < CityBuilder.RoadCentre(CityBuilder.Blocks / 2) - CityBuilder.RoadWidth * 0.5f
                || car.transform.position.y > 0.1f, "pos=" + car.transform.position);

            Debug.Log($"SMOKE INFO: driving test: closed the stretch to {closed.Count} cars and people; the test car hit: {crashLog.Log}");
            Destroy(crashLog);
            foreach (GameObject reopened in closed) if (reopened != null) reopened.SetActive(true);

            GameInput.overrideMove = Vector2.zero;
            GameInput.overrideHandbrake = true;
            yield return new WaitForSeconds(2.5f);
            Check("handbrake stops car", Mathf.Abs(car.Speed) < 2f, "speed=" + car.Speed.ToString("F1"));
            GameInput.overrideHandbrake = false;
            Check("car stayed on the ground", car.transform.position.y > -0.2f && car.transform.position.y < 0.6f);

            player.ExitCar();
            yield return new WaitForSeconds(0.5f);
            Check("engine stops after exit", !car.EngineOn);
            Check("exit car", player.CurrentCar == null && car.Driver == null
                && Vector3.Distance(player.transform.position, car.transform.position) < 5f);

            // getting in and out the animated way, using the untouched car parked by the park
            Car parked = Car.All[0];
            player.Teleport(parked.ExitPosition + parked.transform.right * -1.5f, Quaternion.identity);
            yield return null;
            player.BeginEnter(parked);
            // wait for the door to swing, allowing for a slow frame or two
            for (float waited = 0f; waited < (parked.HasDoor ? 1f : 0.4f) && parked.DoorAngle <= 20f; waited += Time.deltaTime)
                yield return null;
            Check("getting in starts (door swings if the car has one)", (!parked.HasDoor || parked.DoorAngle > 20f) && player.Busy,
                $"angle={parked.DoorAngle:F0} hasDoor={parked.HasDoor} busy={player.Busy} opens={parked.DoorOpenCount} type={parked.type}");
            yield return new WaitForSeconds(1.6f);
            Check("animated entry ends in the driver's seat", player.CurrentCar == parked && !player.Busy && parked.DoorAngle < 3f);
            player.BeginExit();
            yield return new WaitForSeconds(1.5f);
            Check("animated exit ends standing by the car", player.CurrentCar == null && !player.Busy && parked.Driver == null
                && parked.DoorAngle < 3f && parked.DoorOpenCount == 2 && Vector3.Distance(player.transform.position, parked.ExitPosition) < 0.6f,
                "doorOpens=" + parked.DoorOpenCount);

            // a cheat-spawned car appears in front of the player
            int carsBefore = Car.All.Count;
            Check("spawn cheat", CheatCodes.Apply("AIWPRTON") && Car.All.Count == carsBefore + 1);

            // the sea is swimmable now (San Andreas): jumping in leaves the player swimming at the surface, not respawned
            player.Teleport(new Vector3(0f, 2f, CityBuilder.CitySize * 0.5f + CityBuilder.BeachWidth + 30f), Quaternion.identity);
            yield return new WaitForSeconds(2.5f);
            Check("falling in the sea: swimming at the surface", player.Swim != null && player.Swim.Current == Swimmer.Mode.Surface
                && Mathf.Abs(player.transform.position.y - (Water.SeaLevel - Swimmer.FloatDepth)) < 0.3f, "pos=" + player.transform.position);
            // still respawned when falling out of the world (under the sea bed)
            player.Teleport(new Vector3(0f, Water.Bed(new Vector3(0f, 0f, CityBuilder.CitySize * 0.5f + CityBuilder.BeachWidth + 30f)) - 4f,
                CityBuilder.CitySize * 0.5f + CityBuilder.BeachWidth + 30f), Quaternion.identity);
            yield return new WaitForSeconds(1.0f);
            Check("respawn when falling out of the world", Vector3.Distance(player.transform.position, game.City.PlayerSpawn) < 3f,
                "pos=" + player.transform.position);

            // body: gym, food, and the stats that reshape the player
            Lifestyle life = game.Life;
            Check("player wears the character model", player.Body != null && player.Body.Modelled);
            {
                Animator a = player.Body != null ? player.Body.Anim : null;
                string missing = "";
                if (a != null)
                {
                    foreach (string st in new[] { "Locomotion", "Idle", "Walk", "Run", "Sprint", "Jump", "Driving", "Punch", "Death" })
                        if (!a.HasState(0, Animator.StringToHash(st))) missing += st + " ";
                    foreach (string st in new[] { "Aim", "Shoot" })
                        if (a.layerCount < 2 || !a.HasState(1, Animator.StringToHash(st))) missing += st + " ";
                }
                Check("player has an Animator with valid states", a != null && a.runtimeAnimatorController != null && a.avatar != null && a.avatar.isValid
                    && a.isHuman && missing == "", a == null ? "no animator" : "missing=" + missing);
                Check("the player's head is drawn on the body", player.Body != null && player.Body.HeadVisible);
                Check("the player's head sits upright on the neck", player.Body != null && player.Body.HeadTilt < 25f, "tilt=" + (player.Body != null ? player.Body.HeadTilt.ToString("F0") : "?"));
            }
            life.SetStats(0f, 0f, 0f);
            float thinArm = player.Body.ArmWidth, thinBelly = player.Body.BellyDepth;
            Check("gym and burger stand built", life.Places.Count == 7 && GameObject.Find("Gun Store") != null && GameObject.Find("Gym") != null && GameObject.Find("Burger Stand") != null && GameObject.Find("Barber") != null && GameObject.Find("Spray Garage") != null);

            Check("start lifting", life.Begin(life.Find(Lifestyle.Kind.Weights)) && player.Frozen);
            for (int i = 0; i < 3; i++)
            {
                life.Rep();
                yield return new WaitForSeconds(1.0f);
            }
            Check("lifting builds muscle", life.RepsDone == 3 && life.Muscle > 1.5f && player.Body.ArmWidth > thinArm,
                $"reps={life.RepsDone} muscle={life.Muscle:F1}");
            life.End();
            Check("stop lifting", life.Active == null && !player.Frozen);

            Check("start treadmill", life.Begin(life.Find(Lifestyle.Kind.Treadmill)));
            life.Rep();
            yield return new WaitForSeconds(1.0f);
            Check("treadmill builds stamina", life.Stamina > 0.5f && player.sprintSpeed > 9.5f, "stamina=" + life.Stamina.ToString("F1"));
            life.End();

            int moneyBeforeFood = game.Me.Money;
            player.health = 30f;
            Check("order food", life.Begin(life.Find(Lifestyle.Kind.Food)) && life.Eat(2));
            Check("eating costs money, heals and adds fat", game.Me.Money == moneyBeforeFood - Lifestyle.Menu[2].price && player.health > 100f
                && life.Fat > 5f && player.Body.BellyDepth > thinBelly, $"fat={life.Fat:F1} health={player.health:F0}");
            life.End();
            Check("fat cheat slows you down", CheatCodes.Apply("BTCDBCB") && life.Fat == 100f && player.sprintSpeed < 8f);
            Check("muscle cheat toughens you up", CheatCodes.Apply("JYSDSOD") && life.Muscle == 100f && player.maxHealth == 150f);

            // barber and clothes
            life.SetLook(null);
            Check("hair styles came with the model", player.Body.HairStylesAvailable == 5, "styles=" + player.Body.HairStylesAvailable);
            int moneyBeforeBarber = game.Me.Money;
            Check("barber: haircut, dye and beard", life.Begin(life.Find(Lifestyle.Kind.Barber)) && life.Choose(0) && life.Choose(1) && life.Choose(2)
                && player.Body.HairStyle == 1 && player.Body.HasBeard && player.Body.ColorOf("hair") == Lifestyle.HairColors[1].color
                && game.Me.Money == moneyBeforeBarber - Lifestyle.HaircutPrice - Lifestyle.HairDyePrice - Lifestyle.BeardPrice && game.Rig.fixedDistance > 0f,
                "style=" + player.Body.HairStyle);
            life.End();
            Check("camera returns after the barber", game.Rig.fixedDistance == 0f && !player.Frozen);
            Check("clothes shop: new top, trousers and shoes", life.Begin(life.Find(Lifestyle.Kind.Clothes)) && life.Choose(0) && life.Choose(0) && life.Choose(1) && life.Choose(2)
                && player.Body.ColorOf("shirt") == Lifestyle.Tops[2].color && player.Body.ColorOf("jeans") == Lifestyle.Trousers[1].color
                && player.Body.ColorOf("shoe") == Lifestyle.Shoes[1].color);
            life.End();

            // spray garage: drive in, pay, come out repaired in a new colour
            {
                Lifestyle.Place sprayPlace = life.Find(Lifestyle.Kind.Spray);
                Car sprayCar = Car.Spawn(CarType.Sedan, sprayPlace.position + Vector3.up * 0.3f, Quaternion.Euler(0f, 270f, 0f), 0);
                yield return new WaitForSeconds(1f);
                player.EnterCar(sprayCar);
                yield return new WaitForSeconds(0.3f);
                sprayCar.health = 200f;
                int moneyBeforeSpray = game.Me.Money;
                Color oldPaint = sprayCar.PaintColor;
                bool ready = life.SprayReady;
                bool sprayed = life.Spray();
                Check("spray garage repairs and repaints", ready && sprayed && sprayCar.health == sprayCar.maxHealth && sprayCar.PaintColor != oldPaint
                    && game.Me.Money == moneyBeforeSpray - Lifestyle.SprayPrice, $"ready={ready} model={sprayCar.ModelName} y={sprayCar.transform.position.y:F2}");
                player.ExitCar();
                Destroy(sprayCar.gameObject);
                yield return null;
            }

            // traffic: held still until now so it could not interfere
            {
                Traffic roads = game.Roads;
                Check("traffic cars on the roads", roads.Cars.Count >= 12, "count=" + roads.Cars.Count);
                roads.frozen = false;
                yield return new WaitForSeconds(5f);
                int moving = 0;
                foreach (TrafficCar tc in roads.Cars)
                    if (tc != null && tc.Travelled > 8f) moving++;
                Check("traffic drives itself", moving >= roads.Cars.Count / 2, $"moving={moving} of {roads.Cars.Count}");
                roads.frozen = true;
                TrafficCar pick = roads.Cars.Count > 0 ? roads.Cars[0] : null;
                int carsNow = Car.All.Count;
                Car taken = pick != null ? roads.ConvertNear(pick.transform.position, 2f) : null;
                yield return null;
                Check("a traffic car becomes a normal car when taken", taken != null && Car.All.Count == carsNow + 1 && !roads.Cars.Contains(pick));
                if (taken != null) Destroy(taken.gameObject);
                yield return null;
            }

            // wanted level and police
            {
                Wanted heat = game.Heat;
                player.Teleport(game.City.PlayerSpawn, Quaternion.identity);
                Check("no stars to begin with", game.Me.Stars == 0 && heat.Cops.Count == 0);
                Check("a crime adds a star, and repeats are throttled", game.Me.AddHeat("Test crime", 1) && game.Me.Stars == 1 && !game.Me.AddHeat("Test crime", 1) && game.Me.Stars == 1);
                Check("wanted cheats", CheatCodes.Apply("OSRBLHH") && game.Me.Stars == 3 && CheatCodes.Apply("ASNAEB") && game.Me.Stars == 0);

                // a police car two junctions away drives itself to the player
                game.Me.SetStars(1);
                Vector3 copStart = Traffic.Node(CityBuilder.Blocks / 2 + 3, CityBuilder.Blocks / 2);
                PoliceCar cop = PoliceCar.Create(copStart, Quaternion.LookRotation(Vector3.left));   // any model: each one is checked below
                heat.Cops.Add(cop);
                var hits = cop.gameObject.AddComponent<SmokeCollisionLog>();
                float startDistance = Vector3.Distance(copStart, player.transform.position);
                yield return new WaitForSeconds(4f);
                float nowDistance = cop != null ? Vector3.Distance(cop.transform.position, player.transform.position) : 999f;
                if (cop != null && nowDistance >= startDistance - 30f)
                {
                    // say what is in the way, so a failure here is easy to chase down
                    Vector3 cp = cop.transform.position;
                    string blockers = "";
                    foreach (Collider c in Physics.OverlapSphere(cp + cop.transform.forward * 4f, 4f))
                        if (c.attachedRigidbody == null || c.attachedRigidbody.gameObject != cop.gameObject)
                            blockers += c.name + "@" + c.transform.position.ToString("F0") + " ";
                    Debug.Log($"SMOKE INFO: police car stuck at {cp:F1} facing {cop.transform.forward:F2} speed={cop.Car.Speed:F1} near: {blockers}");
                }
                Check("police car chases the player", cop != null && cop.Car.ModelName.StartsWith("Police") && nowDistance < startDistance - 30f,
                    $"from {startDistance:F0} to {nowDistance:F0} model={(cop != null ? cop.Car.ModelName : "none")} hit={(hits != null ? hits.Summary : "")}");

                // (checked on the chase car before it is dismissed for the speed runs below)
                {
                    Occupant o = cop != null ? cop.Officer : null;
                    string why = "";
                    bool ok = o != null && o.Variant == "Officer" && o.Anim != null && o.Anim.isHuman && o.Anim.avatar != null && o.Anim.avatar.isValid
                        && CharacterKit.MaterialsOk(o.gameObject, out why);
                    Check("police cars carry an officer in the police model", ok, o == null ? "no officer" : $"variant={o.Variant} {why}");
                }
                // every police model must be quick enough to chase: same road, same distance, one at a time
                heat.DismissAll();
                yield return StartCoroutine(PoliceModelSpeedChecks(game, player, heat));
                game.Me.SetStars(1);


                // a police car right beside a standing player: busted
                heat.DismissAll();
                int moneyBeforeBust = game.Me.Money, bustedBefore = game.Me.TimesBusted;
                player.Teleport(new Vector3(0f, 0.3f, -37f), Quaternion.identity);
                game.Me.SetStars(2);
                PoliceCar arresting = PoliceCar.Create(new Vector3(4.5f, 0.1f, -37f), Quaternion.identity);
                heat.Cops.Add(arresting);
                bool aimed = false, shot = false, armed = false;
                float aimedFor = 0f, rootOff = 180f, chestOff = 180f, armOff = 180f;
                string armedWhy = "never measured";
                for (float t = 0f; t < 3.5f; t += Time.deltaTime)
                {
                    Occupant o = arresting != null ? arresting.Officer : null;
                    if (o != null && o.HasAimed && o.Out)
                    {
                        aimed = true;
                        aimedFor += Time.deltaTime;
                        // give him a moment to turn, then measure where he faces and points the gun
                        if (!shot && aimedFor > 0.35f)
                        {
                            shot = true;
                            CharacterKit.FacingError(o.Anim, player.transform.position, out rootOff, out chestOff, out armOff);
                            armed = CharacterKit.GunInHand(o.Gun, o.Hand, out armedWhy);
                            Vector3 mid = (o.transform.position + player.transform.position) * 0.5f;
                            Vector3 side = Vector3.Cross(Vector3.up, o.transform.position - player.transform.position).normalized;
                            Snapshot("officer_arrest", mid + side * 5.5f + Vector3.up * 1.8f, mid + Vector3.up * 1.0f);
                        }
                    }
                    yield return null;
                }
                Check("an officer gets out and aims during an arrest", aimed);
                Check("the officer faces and aims at the player during an arrest (within 20 degrees)", shot && rootOff < 20f && armOff < 20f && chestOff < 30f,
                    $"off by: body={rootOff:F0} arm={armOff:F0} chest={chestOff:F0} (the idle stance turns the chest a little, so it gets 30)");
                Check("the officer holds a pistol in his right hand", armed, armedWhy);
                Check("busted: fined, stars gone, back at the start", game.Me.TimesBusted == bustedBefore + 1 && game.Me.Stars == 0 && game.Me.Money == moneyBeforeBust - 300
                    && Vector3.Distance(player.transform.position, game.City.PlayerSpawn) < 3f && heat.Cops.Count == 0,
                    $"busted={game.Me.TimesBusted} stars={game.Me.Stars} money={game.Me.Money - moneyBeforeBust}");
                game.Me.Earn(moneyBeforeBust - game.Me.Money);

                // the spray garage clears a wanted level
                game.Me.SetStars(2);
                Lifestyle.Place sprayAgain = life.Find(Lifestyle.Kind.Spray);
                Car getaway = Car.Spawn(CarType.Sedan, sprayAgain.position + Vector3.up * 0.3f, Quaternion.Euler(0f, 270f, 0f), 0);
                yield return new WaitForSeconds(1f);
                player.EnterCar(getaway);
                Check("respray clears the wanted level", life.Spray() && game.Me.Stars == 0);
                player.ExitCar();
                Destroy(getaway.gameObject);
                game.Me.ClearWanted();
                heat.DismissAll();
                player.Teleport(game.City.PlayerSpawn, Quaternion.identity);
                yield return null;
            }

            // pedestrians: kept off the streets until now
            {
                Pedestrians people = game.People;
                Wanted heat = game.Heat;
                Check("people model loaded with its animations", people.Ready && people.ClipNames.Contains("Walk") && people.ClipNames.Contains("Death"), people.ClipNames);
                player.Teleport(game.City.PlayerSpawn, Quaternion.identity);
                people.frozen = false;
                yield return new WaitForSeconds(5f);
                int walking = 0;
                bool calm = false, nervous = false, aggressive = false;
                foreach (Pedestrian p in people.All)
                {
                    if (p.Walked > 1.5f) walking++;
                    calm |= p.mood == Pedestrian.Mood.Calm; nervous |= p.mood == Pedestrian.Mood.Nervous; aggressive |= p.mood == Pedestrian.Mood.Aggressive;
                }
                Check("pedestrians walk the pavements", people.All.Count >= 18 && walking >= people.All.Count * 2 / 3, $"count={people.All.Count} walking={walking}");
                Check("pedestrians have different temperaments", calm && nervous && aggressive);
                {
                    var kinds = new System.Collections.Generic.HashSet<string>();
                    string bad = "";
                    bool matsOk = CharacterKit.MaterialsOk(player.Body != null ? player.Body.gameObject : null, out bad);
                    foreach (Pedestrian p in people.All)
                    {
                        if (p == null) continue;
                        kinds.Add(p.Variant);
                        if (matsOk && !CharacterKit.MaterialsOk(p.gameObject, out bad)) matsOk = false;
                    }
                    PoliceCar probe = PoliceCar.Create(game.City.PlayerSpawn + new Vector3(0f, 0.1f, 60f), Quaternion.identity);
                    if (matsOk && !CharacterKit.MaterialsOk(probe.Officer != null ? probe.Officer.gameObject : null, out bad)) matsOk = false;
                    Destroy(probe.gameObject);
                    Check("the crowd mixes at least 3 different people models", kinds.Count >= 3 && people.VariantCount >= 3,
                        $"on street={kinds.Count} available={people.VariantCount}");
                    Check("no missing materials (nothing pink) on the player, police or people", matsOk, bad);
                    yield return StartCoroutine(LineUp(game, player));
                }

                Pedestrian nervy = people.All.Find(p => p.mood == Pedestrian.Mood.Nervous);
                Pedestrian angry = people.All.Find(p => p.mood == Pedestrian.Mood.Aggressive);
                if (nervy != null && angry != null)
                {
                    player.Teleport(angry.transform.position + new Vector3(1.2f, 0.1f, 0f), Quaternion.LookRotation(Vector3.left));
                    yield return null;
                    game.Arms.SetAmmo(null);
                    life.SetStats(0f, 0f, 0f, false);
                    float healthBeforeFight = player.health;
                    bool punched = game.Arms.Punch();
                    Check("a punch lands, hurts, and counts as assault", punched && angry.health == 86f && game.Me.Stars == 1, $"punched={punched} health={angry.health} stars={game.Me.Stars}");
                    Check("an aggressive person fights back", angry.state == Pedestrian.State.Attack);
                    yield return new WaitForSeconds(2.5f);
                    Check("their punches hurt the player", player.health < healthBeforeFight, "health=" + player.health);
                    nervy.Frighten(player.transform.position);
                    Check("a nervous person runs from trouble", nervy.state == Pedestrian.State.Flee);
                    int moneyBeforeKill = game.Me.Money, killedBefore = people.Killed;
                    angry.Damage(500f, true);
                    Check("killing someone raises the wanted level and drops cash", angry.Dead && people.Killed == killedBefore + 1 && game.Me.Stars == 2 && game.Me.Money > moneyBeforeKill,
                        $"stars={game.Me.Stars}");
                }
                else Check("found a nervous and an aggressive person", false);

                people.frozen = true;
                people.Clear();
                game.Me.ClearWanted();
                heat.DismissAll();
                player.health = player.maxHealth;
                player.Teleport(game.City.PlayerSpawn, Quaternion.identity);
                yield return null;
            }

            // guns
            {
                Weapons arms = game.Arms;
                Wanted heat = game.Heat;
                arms.SetAmmo(null);
                player.Teleport(new Vector3(-30f, 0.3f, -37f), Quaternion.Euler(0f, 90f, 0f));
                yield return new WaitForSeconds(0.3f);
                int moneyBeforeGun = game.Me.Money;
                Check("gun store sells a pistol", life.Begin(life.Find(Lifestyle.Kind.Guns)) && life.Choose(0) && arms.Current == Weapons.Kind.Pistol
                    && arms.Ammo[1] == 60 && game.Me.Money == moneyBeforeGun - 200);
                life.End();
                Check("unarmed players cannot fire", !new System.Func<bool>(() => { arms.SetAmmo(null); return arms.FireAt(Vector3.zero); })());
                arms.Give(Weapons.Kind.Pistol, 10);

                player.Teleport(new Vector3(-30f, 0.3f, -37f), Quaternion.Euler(0f, 90f, 0f));
                Car targetCar = Car.Spawn(CarType.Sedan, new Vector3(-16f, 0.1f, -37f), Quaternion.identity, 1);
                yield return new WaitForSeconds(1.2f);
                float healthBefore = targetCar.health;
                bool fired = arms.FireAt(targetCar.transform.position + Vector3.up * 0.9f);
                Check("a bullet damages a car and brings the police", fired && targetCar.health == healthBefore - 35f && arms.Ammo[1] == 9 && game.Me.Stars == 1,
                    $"fired={fired} health={targetCar.health} stars={game.Me.Stars}");
                Check("guns cannot fire faster than their rate", !arms.FireAt(targetCar.transform.position + Vector3.up * 0.9f));
                yield return new WaitForSeconds(0.25f);
                {
                    string gunWhy = "no body";
                    bool held = player.Body != null && CharacterKit.GunInHand(player.Body.RightHand, player.Body.HandBone, out gunWhy);
                    Check("the player's pistol is drawn in the right hand while aiming", held, gunWhy);
                }
                // from the gun side, a little in front
                Snapshot("player_aiming", player.transform.position + player.transform.right * 3.0f + player.transform.forward * 1.6f + Vector3.up * 1.6f,
                    player.transform.position + Vector3.up * 1.3f + player.transform.forward * 0.5f);
                targetCar.Damage(5000f);
                yield return null;
                Check("a wrecked car cannot be driven", targetCar.Wrecked && player.FindNearestCar() != targetCar);
                Destroy(targetCar.gameObject);
                Check("weapons cheat", CheatCodes.Apply("LXGIWYL") && arms.Ammo[2] == 300 && arms.Ammo[3] == 60 && arms.Current == Weapons.Kind.Pistol);
                {
                    // GTA V-style spread: a careful first shot is true, sustained fire blooms the cone, moving widens it,
                    // and it closes again after letting off; aiming pulls the lens in, and zoom steps in and out
                    float spFirst = arms.SpreadNow;
                    bool spTrue = arms.FireAt(player.transform.position + player.transform.forward * 30f + Vector3.up * 1.4f) && arms.LastDeviation < 0.01f;
                    yield return new WaitForSeconds(0.4f);
                    // weapon switch: the pistol goes down to the hip and the SMG comes up; no shot until it is up
                    Transform swHand = player.Body != null && player.Body.Anim != null ? player.Body.Anim.GetBoneTransform(HumanBodyBones.RightHand) : null;
                    float swHand0 = swHand != null ? swHand.position.y - player.transform.position.y : 0f;
                    for (int spi = 0; spi < 8 && arms.Current != Weapons.Kind.Smg; spi++) arms.Cycle();
                    bool swNoShot = !arms.FireAt(player.transform.position + player.transform.forward * 30f + Vector3.up * 1.4f);
                    yield return new WaitForSeconds(0.17f);
                    float swHandLow = swHand != null ? swHand.position.y - player.transform.position.y : 0f, swDrop = arms.SwitchDrop;
                    Transform swGun = player.Body != null && player.Body.RightHand != null ? player.Body.RightHand.Find("Gun") : null;
                    bool swHidden = swGun == null || !swGun.gameObject.activeSelf;
                    yield return new WaitForSeconds(0.35f);
                    bool swUp = !arms.Switching && swGun != null && swGun.gameObject.activeSelf;
                    Check("switching weapons: the old gun goes down to the hip, the new one comes up, no shot until it is up (GTA V)",
                        swNoShot && swDrop > 0.8f && swHand0 - swHandLow > 0.08f && swHidden && swUp,
                        $"no shot mid-switch={swNoShot}, arm drop {swDrop:F2}, hand {swHand0:F2} -> {swHandLow:F2} m, gun hidden mid-switch={swHidden}, up after={swUp}");
                    yield return new WaitForSeconds(2.0f);
                    float spBase = arms.SpreadNow, spDevMax = 0f;
                    for (int spi = 0; spi < 14; spi++)
                    {
                        arms.FireAt(player.transform.position + player.transform.forward * 30f + Vector3.up * 1.4f);
                        spDevMax = Mathf.Max(spDevMax, arms.LastDeviation);
                        yield return new WaitForSeconds(Weapons.Specs[(int)Weapons.Kind.Smg].interval + 0.01f);
                    }
                    float spBloomed = arms.SpreadNow;
                    float zFov = game.Rig != null ? game.Rig.Fov : 0f;
                    if (game.Rig != null) game.Rig.zoomStep = 2;
                    yield return new WaitForSeconds(0.5f);
                    float zIn = game.Rig != null ? game.Rig.Fov : 0f;
                    if (game.Rig != null) game.Rig.zoomStep = 0;
                    yield return new WaitForSeconds(2.6f);
                    float spRest = arms.SpreadNow, zOut = game.Rig != null ? game.Rig.Fov : 0f;
                    Check("bullet spread: a careful first pistol shot is true, sustained SMG fire blooms the cone, it closes after letting off",
                        spTrue && spFirst < 0.45f && spBloomed > Weapons.Specs[2].spread * Weapons.AimSteady + 1.5f && spDevMax > 0.3f && spDevMax <= Weapons.BloomMax + Weapons.Specs[2].spread + 0.01f
                        && Mathf.Abs(spRest - Weapons.Specs[2].spread) < 0.05f,
                        $"pistol first {spFirst:F2} true={spTrue}; smg {spBase:F2} -> {spBloomed:F2} deg after 14 shots (widest bullet {spDevMax:F2}), rest {spRest:F2}");
                    Check("aiming a gun pulls the camera in, zoom steps further in, and it eases back out after",
                        Mathf.Abs(zFov - CameraRig.AimFov) < 2f && zIn < CameraRig.AimFov * 0.6f && Mathf.Abs(zOut - CameraRig.BaseFov) < 1.5f,
                        $"aiming {zFov:F1}, zoomed {zIn:F1}, after {zOut:F1}");
                }
                game.Me.ClearWanted();
                heat.DismissAll();
                arms.SetAmmo(new[] { 0, 7, 0, 3 });
                player.health = player.maxHealth;
                player.Teleport(game.City.PlayerSpawn, Quaternion.identity);
                yield return null;
            }

            life.SetLook(new[] { 2, 3, 1, 4, 2, 1 });
            life.SetStats(40f, 10f, 20f);
            player.Teleport(game.City.PlayerSpawn, Quaternion.identity);
            yield return null;

            // save and load round trip, using the real code path but restoring the old file after
            string path = Game.SavePath;
            string backup = File.Exists(path) ? File.ReadAllText(path) : null;
            int moneySaved = game.Me.Money;
            Vector3 posSaved = player.transform.position;
            game.Save();
            game.Me.Earn(777);
            life.SetStats(0f, 90f, 0f);
            life.SetLook(null);
            game.Arms.SetAmmo(null);
            player.Teleport(posSaved + new Vector3(15f, 0f, 0f), Quaternion.identity);
            bool loaded = game.Load();
            Check("body stats are saved", Mathf.Abs(life.Muscle - 40f) < 0.5f && Mathf.Abs(life.Fat - 10f) < 0.5f && Mathf.Abs(life.Stamina - 20f) < 0.5f,
                $"muscle={life.Muscle:F1} fat={life.Fat:F1}");
            Check("look is saved", life.Look[0] == 2 && life.Look[1] == 3 && life.Look[2] == 1 && life.Look[3] == 4 && life.Look[4] == 2 && life.Look[5] == 1
                && player.Body.HairStyle == 2, string.Join(",", life.Look));
            Check("guns and ammunition are saved", game.Arms.Ammo[1] == 7 && game.Arms.Ammo[3] == 3 && game.Arms.Current == Weapons.Kind.Pistol);
            game.Arms.SetAmmo(null);
            life.SetLook(null);
            life.SetStats(0f, 0f, 0f, false);
            Check("save and load", loaded && game.Me.Money == moneySaved
                && Vector3.Distance(player.transform.position, posSaved) < 1f, "money=" + game.Me.Money);
            if (backup != null) File.WriteAllText(path, backup); else File.Delete(path);

            Check("traffic lights built and cycling", TrafficSignals.Count > 80 && (TrafficSignals.State[0] == 0) != (TrafficSignals.State[1] == 0),
                "count=" + TrafficSignals.Count);
            Check("clouds and sea shaders work", GameObject.Find("Clouds") != null && Resources.Load<Shader>("Shaders/Water").isSupported);

            // PC_ONLY (env or DevLog/smoke.only) runs just the named suites: input, state,
            // vehicles, rides, doors, carjack, drivers, sound, radio, hud, shadows, audit.
            // Empty means the full smoke, used once before a pull request.
            string only = SmokeOnlyFilter();
            if (SmokeWant(only, "shadows"))
                yield return StartCoroutine(ContactShadowCheck());

            if (SmokeWant(only, "input"))
                yield return StartCoroutine(InputChecks(game, player));

            if (SmokeWant(only, "state"))
                yield return StartCoroutine(PlayerStateChecks(game, player));

            if (SmokeWant(only, "vehicles"))
                yield return StartCoroutine(VehicleChecks(game, player));

            if (SmokeWant(only, "rides"))
                yield return StartCoroutine(RideChecks(game, player));

            if (SmokeWant(only, "doors"))
                yield return StartCoroutine(DoorChecks(game, player));
            if (SmokeWant(only, "carjack"))
                yield return StartCoroutine(CarjackChecks(game, player));
            if (SmokeWant(only, "drivers"))
                yield return StartCoroutine(DriverChecks(game, player));
            if (SmokeWant(only, "sound"))
                yield return StartCoroutine(SoundChecks(game, player));
            // fighting on foot, the hands, slopes and swimming (feature/movement)
            if (SmokeWant(only, "movement"))
            {
                // fighting on foot and the hands
                yield return StartCoroutine(MeleeChecks(game, player));
                yield return StartCoroutine(HandChecks(game, player));
                yield return StartCoroutine(SprintPicture(game, player));
                yield return StartCoroutine(SlopeChecks(game, player));
                yield return StartCoroutine(SwimChecks(game, player));
            }
            if (SmokeWant(only, "radio"))
                yield return StartCoroutine(RadioChecks(game, player));
            if (SmokeWant(only, "hud"))
                yield return StartCoroutine(HudVehicleChecks(game, player));
            if (SmokeWant(only, "audit"))
                yield return StartCoroutine(AuditChecks(game, player));
            if (SmokeWant(only, "integration"))
                yield return StartCoroutine(IntegrationChecks(game, player));

            // speed: frames per second looking across the park (information, not a pass or fail)
            yield return new WaitForSeconds(0.5f);
            int frames = Time.frameCount;
            float t0 = Time.realtimeSinceStartup;
            yield return new WaitForSeconds(3f);
            float fps = (Time.frameCount - frames) / Mathf.Max(0.01f, Time.realtimeSinceStartup - t0);
            Debug.Log($"SMOKE INFO: frames per second={fps:F0} at {Screen.width}x{Screen.height}");
            yield return StartCoroutine(CrowdSpeed(game, player));
            yield return StartCoroutine(DensityChecks(game, player));

            // the look of the city: fixed camera spots, weather states, and pictures for before-and-after comparisons
            yield return StartCoroutine(GraphicsChecks(game, player));

            // the whole map: districts, roads, bridges, brands, full streets and police everywhere, the beach
            yield return StartCoroutine(WorldChecks(game, player));

            // raw world footage for Michael (only when DevLog/world_video.request is present)
            if (WorldVideo.ConsumeRequest())
                yield return StartCoroutine(WorldVideo.Record(game, player));

            Debug.Log($"SMOKE DONE pass={m_pass} fail={m_fail}");
            GameInput.overrideEnabled = false;
        }

        // ---------- street density: the San Andreas-like ring of people, traffic and police ----------

        /// <summary>Frames per second over a stretch, uncapped (no frame-rate limit, no vsync), with the worst frame.</summary>
        IEnumerator MeasureFps(float seconds, System.Action<float, float> result)
        {
            int oldRate = Application.targetFrameRate, oldSync = QualitySettings.vSyncCount;
            Application.targetFrameRate = -1;
            QualitySettings.vSyncCount = 0;
            yield return null;
            yield return null;
            int frames = 0;
            float worst = 0f, t0 = Time.realtimeSinceStartup, last = t0;
            while (Time.realtimeSinceStartup - t0 < seconds)
            {
                yield return null;
                float now = Time.realtimeSinceStartup;
                worst = Mathf.Max(worst, now - last);
                last = now;
                frames++;
            }
            float fps = frames / Mathf.Max(0.01f, Time.realtimeSinceStartup - t0);
            Application.targetFrameRate = oldRate;
            QualitySettings.vSyncCount = oldSync;
            result(fps, worst > 0f ? 1f / worst : 0f);
        }

        int ChasingMe(Wanted police, PlayerState me, out int blocks, out int swat)
        {
            int n = 0;
            blocks = 0; swat = 0;
            foreach (PoliceCar c in police.Cops)
            {
                if (c == null || c.Taken || c.Target != me) continue;
                if (c.Roadblock) blocks++; else n++;
                if (c.Swat) swat++;
            }
            return n;
        }

        IEnumerator FillStreets(Pedestrians people, Traffic roads, float timeout)
        {
            float until = Time.time + timeout;
            while (Time.time < until && (people.All.Count < people.TargetNow - 2 || roads.Cars.Count < roads.TargetNow - 2 || people.TargetNow == 0))
                yield return null;
            yield return new WaitForSeconds(1f);
        }

        /// <summary>
        /// Every active person is animated: has a controller and a valid humanoid avatar, is in a real state, and
        /// is not standing in the bind pose (upper arms straight out to the sides).
        /// </summary>
        IEnumerator PoseChecks(Pedestrians people, string when)
        {
            int judged = 0, bad = 0;
            float lowest = 1f;   // the most level "lower arm of the two" seen: a T-pose would be about 0
            var problems = new System.Text.StringBuilder();
            foreach (Pedestrian p in people.All)
            {
                if (p == null || p.Dead) continue;
                Animator a = p.GetComponentInChildren<Animator>(true);
                judged++;
                string why = null;
                if (a == null || a.runtimeAnimatorController == null) why = "no controller";
                else if (a.avatar == null || !a.avatar.isValid || !a.isHuman) why = "no avatar";
                else
                {
                    AnimatorStateInfo st = a.GetCurrentAnimatorStateInfo(0);
                    Transform l = a.GetBoneTransform(HumanBodyBones.LeftUpperArm), le = a.GetBoneTransform(HumanBodyBones.LeftLowerArm);
                    Transform r = a.GetBoneTransform(HumanBodyBones.RightUpperArm), re = a.GetBoneTransform(HumanBodyBones.RightLowerArm);
                    if (st.fullPathHash == 0) why = "no state";
                    else if (l == null || le == null || r == null || re == null) why = "no arm bones";
                    else
                    {
                        // the bind pose holds both upper arms level (pointing down ~0); walking swings one arm forward
                        // (down ~0.4) while the other hangs (~0.9), so a T-pose is both arms near level
                        float ld = Vector3.Dot((le.position - l.position).normalized, Vector3.down);
                        float rd = Vector3.Dot((re.position - r.position).normalized, Vector3.down);
                        if (ld < 0.3f && rd < 0.3f) why = $"arms out (down {ld:F2}/{rd:F2})";
                        lowest = Mathf.Min(lowest, Mathf.Max(ld, rd));
                    }
                }
                if (why != null)
                {
                    bad++;
                    if (bad <= 5) problems.Append($" [{p.Variant} detail {p.Detail} {p.state}: {why}]");
                }
            }
            Check($"every active pedestrian is animated, none in a T-pose ({when})", judged > 0 && bad == 0, $"{judged - bad} of {judged} posed, most raised hanging arm down={lowest:F2}{problems}");
            yield return null;
        }

        IEnumerator DensityChecks(Game game, PlayerController player)
        {
            Pedestrians people = game.People;
            Traffic roads = game.Roads;
            Wanted police = game.Heat;
            PlayerState me = game.Me;
            police.DismissAll();
            me.ClearWanted();
            people.Clear();
            roads.Clear();
            float oldHour = game.Clock != null ? game.Clock.hour : 12f;
            float oldMin = roads.minSpawnDistance;
            int oldStep = Density.Step;

            // the setting: a pause menu entry that steps through the levels and is saved
            Hud hud = game.Hud;
            string before = hud.MenuLabel(game, Hud.DensityEntry);
            hud.ActivateMenu(game, Hud.DensityEntry);
            int saved = PlayerPrefs.GetInt("PalmCity.Density", -1);
            Check("crowd density is a saved pause menu setting", before.StartsWith("Crowds:") && Density.Step == (oldStep + 1) % Density.Steps.Length
                && saved == Density.Step && hud.MenuLabel(game, Hud.DensityEntry) != before, $"'{before}' -> '{hud.MenuLabel(game, Hud.DensityEntry)}' saved={saved}");
            Density.Step = oldStep;

            // downtown at noon, on the pavement by a junction near the middle of the city
            Vector3 downtown = Traffic.Node(3, 3) + new Vector3(10f, 0.3f, 10f);
            Vector3 edgeA = Traffic.Node(0, 0) + new Vector3(10f, 0.3f, 10f), edgeB = Traffic.Node(CityBuilder.Blocks, CityBuilder.Blocks) + new Vector3(-10f, 0.3f, -10f);
            Check("downtown is busier than the edge of town", Density.PeopleNear(downtown) > Density.PeopleNear(edgeA) && Density.CarsNear(downtown) > Density.CarsNear(edgeA),
                $"people {Density.PeopleNear(downtown)} vs {Density.PeopleNear(edgeA)}, cars {Density.CarsNear(downtown)} vs {Density.CarsNear(edgeA)}");
            if (game.Clock != null) game.Clock.hour = 12f;
            player.Teleport(downtown, Quaternion.LookRotation(Vector3.forward));

            // before: the old street (22 people, 16 cars, 4 police cars), uncapped
            people.target = 22; roads.target = 16;
            people.frozen = false; roads.frozen = false; roads.minSpawnDistance = 60f;
            yield return StartCoroutine(FillStreets(people, roads, 10f));
            var oldCops = new System.Collections.Generic.List<PoliceCar>();
            for (int i = 0; i < 4; i++)
                oldCops.Add(PoliceCar.Create(downtown + new Vector3(-9f + i * 6f, -0.2f, 16f), Quaternion.LookRotation(Vector3.right), null, PoliceCar.ModelNames[i % PoliceCar.ModelNames.Length]));
            float fpsOld = 0f, worstOld = 0f;
            yield return StartCoroutine(MeasureFps(4f, (f, w) => { fpsOld = f; worstOld = w; }));
            foreach (PoliceCar c in oldCops) if (c != null) Destroy(c.gameObject);
            Debug.Log($"SMOKE INFO: density before (old street: {people.All.Count} people, {roads.Cars.Count} cars, 4 police cars) uncapped fps={fpsOld:F0} worst frame={worstOld:F0} fps");
            people.Clear(); roads.Clear();

            // Busy (San Andreas), noon, downtown
            people.target = -1; roads.target = -1;
            Density.TestStep = Density.DefaultStep;
            yield return StartCoroutine(FillStreets(people, roads, 15f));
            int pBusy = people.All.Count, cBusy = roads.Cars.Count;
            Check("Busy streets downtown at noon reach the San Andreas bands (60-100 people, 30-50 cars)", pBusy >= 60 && pBusy <= 100 && cBusy >= 30 && cBusy <= 50,
                $"people={pBusy} (target {people.TargetNow}) cars={cBusy} (target {roads.TargetNow})");
            int near = people.AtDetail(0), mid = people.AtDetail(1), far = people.AtDetail(2);
            Check("people close by animate fully and distant ones cheaply", near > 0 && mid + far > 0 && near < pBusy, $"full={near} reduced={mid} distant={far}");
            yield return new WaitForSeconds(0.5f);
            yield return StartCoroutine(PoseChecks(people, "at Busy"));
            yield return new WaitForSeconds(12f);   // let people walk in close before the pictures
            Pedestrian.AllFullDetail = true;   // as a drawing camera would see them
            yield return null; yield return null; yield return null;
            // the busiest bit of pavement nearby, framed from across the road
            Vector3 crowd = downtown;
            int most = -1;
            foreach (Pedestrian a in people.All)
            {
                int n = 0;
                foreach (Pedestrian b in people.All) if (Vector3.Distance(a.transform.position, b.transform.position) < 18f) n++;
                if (n > most && Vector3.Distance(a.transform.position, downtown) < 110f) { most = n; crowd = a.transform.position; }
            }
            Vector3 toCrowd = crowd - downtown; toCrowd.y = 0f;
            // from the road beside the pavement, at eye height (a camera up high landed inside roofs)
            Vector3 eye = StreetEye(crowd, 1.8f, 12f);
            Debug.Log($"SMOKE INFO: density picture of the busiest pavement: {most} people within 18 m");
            Snapshot("density_busy_pavement", eye, crowd + Vector3.up);
            Snapshot("density_busy_street", downtown + new Vector3(-6f, 7f, -14f), downtown + new Vector3(10f, 0f, 40f));
            {
                // the junction from one of its own roads, 22 m back and 3 m up, looking into the crossing
                Vector3 node = Traffic.Node(3, 3);
                Vector3 jEye = node + new Vector3(-3.5f, 3f, -22f);
                if (Physics.CheckSphere(jEye, 0.4f, ~0, QueryTriggerInteraction.Ignore) || Blocked(jEye, node + Vector3.up)) jEye = StreetEye(node, 3f, 22f);
                Snapshot("density_busy_junction", jEye, node + new Vector3(4f, 0.5f, 6f));
            }
            Pedestrian.AllFullDetail = false;

            // night thins the streets
            if (game.Clock != null) game.Clock.hour = 2f;
            yield return new WaitForSeconds(4f);
            int nightTarget = people.TargetNow, nightCars = roads.TargetNow, pNight = people.All.Count;
            Check("the streets thin out at night", nightTarget < pBusy * 0.6f && nightCars < cBusy * 0.7f && pNight < pBusy, $"people target {nightTarget} now {pNight}, car target {nightCars}");
            if (game.Clock != null) game.Clock.hour = 12f;
            yield return StartCoroutine(FillStreets(people, roads, 10f));

            // despawn and respawn: away to a far corner, then the other, then back downtown
            int createdP = people.Created, createdC = roads.Created, recycledP = people.Recycled, recycledC = roads.Recycled;
            int peak = people.All.Count;
            bool refilled = true, leftBehind = true;
            string trip = "";
            foreach (Vector3 spot in new[] { edgeA, edgeB, edgeA, edgeB, downtown })
            {
                Vector3 from = player.transform.position;
                player.Teleport(spot, Quaternion.identity);
                yield return StartCoroutine(FillStreets(people, roads, 14f));
                int behind = 0;
                foreach (Pedestrian p in people.All) if (Vector3.Distance(p.transform.position, from) < 50f) behind++;
                // cars may still be driving out of the ring; none may be left beyond it
                foreach (TrafficCar c in roads.Cars) if (Vector3.Distance(c.transform.position, spot) > Density.CarsDespawn + 10f) behind++;
                leftBehind &= behind == 0;
                refilled &= people.All.Count >= people.TargetNow * 0.8f && roads.Cars.Count >= roads.TargetNow * 0.75f;
                peak = Mathf.Max(peak, people.All.Count);
                trip += $" [{people.All.Count}/{people.TargetNow} people {roads.Cars.Count}/{roads.TargetNow} cars, {behind} left behind]";
            }
            Check("people and traffic go when left behind and fill in around the player", leftBehind && refilled
                && people.Recycled > recycledP && roads.Recycled > recycledC, trip);
            yield return new WaitForSeconds(0.5f);
            yield return StartCoroutine(PoseChecks(people, "after being pooled and reused"));
            bool pAccounted = people.All.Count + people.Pooled == people.Created;
            bool cAccounted = roads.Cars.Count + roads.Pooled + roads.Converted == roads.Created;
            Check("the pools do not leak (bodies and cars are reused, every one accounted for)",
                pAccounted && cAccounted && people.Created <= Mathf.Max(createdP, peak) + 12 && roads.Created <= createdC + 12,
                $"people built {createdP}->{people.Created} active {people.All.Count} pooled {people.Pooled} reused {people.Recycled - recycledP}; "
                + $"cars built {createdC}->{roads.Created} active {roads.Cars.Count} pooled {roads.Pooled} converted {roads.Converted} reused {roads.Recycled - recycledC}");

            // police: more cars with every star, roadblocks at four, SWAT at five
            police.spawning = true;
            police.calm = true;
            var counts = new int[Wanted.MaxStars + 1];
            int blocksAt4 = 0, swatAt5 = 0, roadblocksBefore = police.Roadblocks;
            for (int stars = 1; stars <= Wanted.MaxStars; stars++)
            {
                me.SetStars(stars);
                float until = Time.time + 6f + stars * 2.2f;
                int blocks = 0, swat = 0;
                while (Time.time < until)
                {
                    if (me.Stars != stars) me.SetStars(stars);
                    if (ChasingMe(police, me, out blocks, out swat) >= Wanted.CarsFor[stars] && (stars < Wanted.RoadblockStars || blocks > 0) && (stars < Wanted.SwatStars || swat > 0))
                        break;
                    yield return null;
                }
                counts[stars] = ChasingMe(police, me, out blocks, out swat);
                if (stars == Wanted.RoadblockStars)
                {
                    blocksAt4 = blocks;
                    // let them close in for the picture
                    float wait = Time.time + 8f;
                    while (Time.time < wait) { if (me.Stars != stars) me.SetStars(stars); yield return null; }
                    Pedestrian.AllFullDetail = true;
                    yield return null; yield return null; yield return null;
                    Snapshot("density_police_4_stars", downtown + new Vector3(-12f, 16f, -22f), downtown + new Vector3(4f, 0f, 10f));
                    PoliceCar block = police.Cops.Find(c => c != null && c.Roadblock);
                    if (block != null)
                        Snapshot("density_roadblock", block.transform.position + new Vector3(0f, 9f, 0f) - (downtown - block.transform.position).normalized * 16f, block.transform.position);
                    Pedestrian.AllFullDetail = false;
                }
                if (stars == Wanted.SwatStars) swatAt5 = swat;
            }
            Check("police response grows with the stars (1, 3, 4, 6 and 8 cars)",
                counts[1] >= 1 && counts[1] <= 2 && counts[2] >= counts[1] && counts[3] > counts[1] && counts[5] > counts[3] && counts[5] >= 6,
                "cars by star: " + $"{counts[1]}, {counts[2]}, {counts[3]}, {counts[4]}, {counts[5]}");
            Check("roadblocks at four stars and SWAT at five", blocksAt4 >= 2 && police.Roadblocks > roadblocksBefore && swatAt5 > 0,
                $"roadblock cars at 4={blocksAt4} roadblocks set={police.Roadblocks - roadblocksBefore} swat at 5={swatAt5}");

            // the frame rate at full density: Packed, noon, downtown, with the five-star response
            Density.TestStep = Density.MaxStep;
            yield return StartCoroutine(FillStreets(people, roads, 12f));
            float fpsMax = 0f, worstMax = 0f;
            yield return StartCoroutine(MeasureFps(6f, (f, w) => { fpsMax = f; worstMax = w; }));
            int policeNow = ChasingMe(police, me, out int blocksNow, out _);
            Debug.Log($"SMOKE INFO: density after (Packed: {people.All.Count} people, {roads.Cars.Count} cars, {policeNow + blocksNow} police cars) uncapped fps={fpsMax:F0} worst frame={worstMax:F0} fps "
                + $"(old street was {fpsOld:F0}); people at detail full/reduced/distant={people.AtDetail(0)}/{people.AtDetail(1)}/{people.AtDetail(2)}");
            Check("at least 60 frames per second at full density", fpsMax >= 60f, $"fps={fpsMax:F0} people={people.All.Count} cars={roads.Cars.Count} police={policeNow + blocksNow}");

            // back to the test defaults
            police.calm = false;
            police.spawning = false;
            me.ClearWanted();
            police.DismissAll();
            Density.TestStep = -1;
            people.frozen = true; roads.frozen = true;
            people.Clear(); roads.Clear();
            people.target = 22; roads.target = 16;
            roads.minSpawnDistance = oldMin;
            if (game.Clock != null) game.Clock.hour = oldHour;
            player.Teleport(game.City.PlayerSpawn, Quaternion.identity);
            yield return null;
        }

        // ---------- pictures of the characters (saved to DevLog/shots for a person to look at) ----------

        /// <summary>Share of near-white (blown-out) pixels in the last Snapshot.</summary>
        float m_lastWhite = -1f;
        /// <summary>Mean brightness of the top and bottom quarter of the last snapshot (0..1).</summary>
        float m_lastTopLum = -1f, m_lastBottomLum = -1f;
        /// <summary>Brightness of the top 4% of the last snapshot over the band just below it (a dark line along the top reads well under 1).</summary>
        float m_lastTopStrip = -1f;

        /// <summary>What near a point draws see-through or glowing (to find what lights up under water).</summary>
        static string Glowing(Vector3 at, float radius)
        {
            var sb = new System.Text.StringBuilder();
            foreach (ParticleSystem ps in FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None))
                if (ps.particleCount > 0 && Vector3.Distance(ps.transform.position, at) < radius * 4f)
                {
                    var buf = new ParticleSystem.Particle[ps.particleCount];
                    int n = ps.GetParticles(buf), under = 0;
                    float lo = float.MaxValue;
                    for (int i = 0; i < n; i++)
                    {
                        float? s = Water.Surface(buf[i].position);
                        if (s.HasValue && buf[i].position.y < s.Value - 0.1f) under++;
                        lo = Mathf.Min(lo, buf[i].position.y);
                    }
                    sb.Append($"particles {ps.transform.root.name}/{ps.name}={n} ({under} under the surface, lowest y {lo:F1}, {Vector3.Distance(ps.transform.position, at):F0} m away); ");
                }
            foreach (Renderer r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy || r is ParticleSystemRenderer) continue;
                if (!r.bounds.Intersects(new Bounds(at, Vector3.one * radius * 2f))) continue;
                Material m = r.sharedMaterial;
                if (m == null) continue;
                bool see = m.renderQueue >= 2450 || m.IsKeywordEnabled("_EMISSION");
                if (see) sb.Append($"{r.transform.root.name}/{r.name} [{m.shader.name} q{m.renderQueue}]; ");
            }
            return sb.Length > 0 ? sb.ToString() : "nothing";
        }

        /// <summary>Renders the main camera from a given spot into DevLog/shots/name.png. Editor test runs only.</summary>
        void Snapshot(string name, Vector3 from, Vector3 at, int W = 1280, int H = 720)
        {
#if UNITY_EDITOR
            Camera cam = Camera.main;
            if (cam == null)
                return;
            var rt = new RenderTexture(W, H, 24);
            Vector3 oldPos = cam.transform.position;
            Quaternion oldRot = cam.transform.rotation;
            RenderTexture oldTarget = cam.targetTexture;
            try
            {
                cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from));
                cam.targetTexture = rt;
                float oldFog = RenderSettings.fogDensity;
                RenderSettings.fogDensity = oldFog * Weather.AltitudeFog(from.y) / Weather.AltitudeFog(oldPos.y);
                cam.ResetAspect();
                cam.Render();
                RenderSettings.fogDensity = oldFog;
                RenderTexture.active = rt;
                var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
                tex.Apply();
                {
                    Color32[] px = tex.GetPixels32();
                    int white = 0;
                    foreach (Color32 c in px) if (c.r > 242 && c.g > 242 && c.b > 242) white++;
                    m_lastWhite = white / (float)Mathf.Max(1, px.Length);
                    double topSum = 0, botSum = 0; int band = H / 4;
                    for (int by = 0; by < band; by++)
                        for (int bx = 0; bx < W; bx++)
                        {
                            Color32 lo = px[by * W + bx], hi = px[(H - 1 - by) * W + bx];
                            botSum += (0.2126 * lo.r + 0.7152 * lo.g + 0.0722 * lo.b) / 255.0;
                            topSum += (0.2126 * hi.r + 0.7152 * hi.g + 0.0722 * hi.b) / 255.0;
                        }
                    m_lastTopLum = (float)(topSum / Mathf.Max(1, band * W));
                    m_lastBottomLum = (float)(botSum / Mathf.Max(1, band * W));
                    double stripSum = 0, belowSum = 0; int strip = Mathf.Max(1, H / 25);
                    for (int sy = 0; sy < strip * 3; sy++)
                        for (int sx = 0; sx < W; sx++)
                        {
                            Color32 q = px[(H - 1 - sy) * W + sx];
                            double l = (0.2126 * q.r + 0.7152 * q.g + 0.0722 * q.b) / 255.0;
                            if (sy < strip) stripSum += l; else belowSum += l;
                        }
                    m_lastTopStrip = (float)((stripSum / strip) / Mathf.Max(1e-4f, (float)(belowSum / (strip * 2))));
                }
                string dir = Path.Combine(Application.dataPath, "..", "DevLog", "shots");
                Directory.CreateDirectory(dir);
                File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
                Destroy(tex);
                Debug.Log("SMOKE INFO: picture saved DevLog/shots/" + name + ".png");
            }
            catch (System.Exception e) { Debug.Log("SMOKE INFO: picture failed " + name + ": " + e.Message); }
            finally
            {
                cam.targetTexture = oldTarget;
                cam.ResetAspect();
                RenderTexture.active = null;
                cam.transform.SetPositionAndRotation(oldPos, oldRot);
                rt.Release();
            }
#endif
        }

        /// <summary>Stands one of every person model, an officer and the player in a row and takes their picture.</summary>
        IEnumerator LineUp(Game game, PlayerController player)
        {
            Vector3 origin = game.City.PlayerSpawn + new Vector3(0f, 0f, 6f);
            var made = new System.Collections.Generic.List<GameObject>();
            GameObject[] crowd = Resources.LoadAll<GameObject>(CharacterKit.CrowdFolder);
            int count = crowd.Length + 1;
            for (int i = 0; i < count; i++)
            {
                var holder = new GameObject("Line-up " + i);
                holder.transform.position = origin + new Vector3((i - (count - 1) * 0.5f) * 0.85f, 0f, 0f);
                holder.transform.rotation = Quaternion.LookRotation(Vector3.back);
                Animator a;
                if (i < crowd.Length)
                {
                    a = CharacterKit.Spawn(crowd[i], holder.transform, crowd[i].name);
                }
                else
                {
                    GameObject cop = Resources.Load<GameObject>(CharacterKit.OfficerPath);
                    a = CharacterKit.Spawn(cop, holder.transform, "Officer", new System.Collections.Generic.Dictionary<string, Color>
                        { { "Swat", Officer.Uniform }, { "Swat_Black", new Color(0.04f, 0.04f, 0.05f) } });
                }
                a.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                made.Add(holder);
            }
            player.Teleport(origin + new Vector3((count * 0.5f + 0.6f) * 0.85f, 0.3f, 0f), Quaternion.LookRotation(Vector3.back));
            yield return new WaitForSeconds(0.6f);
            float span = count * 0.85f + 2f;
            Snapshot("lineup", origin + new Vector3(0.4f, 1.5f, -span * 0.62f), origin + new Vector3(0.4f, 0.95f, 0f));
            Snapshot("player_closeup", player.transform.position + new Vector3(0.9f, 1.55f, -2.4f), player.transform.position + Vector3.up * 1.05f);
            foreach (GameObject g in made) Destroy(g);
            player.Teleport(game.City.PlayerSpawn, Quaternion.identity);
            yield return null;
        }


        static string SmokeOnlyFilter()
        {
            string only = System.Environment.GetEnvironmentVariable("PC_ONLY");
            if (string.IsNullOrEmpty(only))
            {
                string path = Path.Combine(Application.dataPath, "..", "DevLog", "smoke.only");
                if (File.Exists(path))
                    only = File.ReadAllText(path).Trim();
            }
            return only ?? "";
        }

        static bool SmokeWant(string only, string key)
        {
            if (string.IsNullOrEmpty(only)) return true;
            string[] parts = only.Split(new[] { ',', ';', ' ' }, System.StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < parts.Length; i++)
                if (string.Equals(parts[i].Trim(), key, System.StringComparison.OrdinalIgnoreCase))
                    return true;
            return false;
        }

        // ---------- police cars ----------

        /// <summary>Minimum a police car of any model must manage from a standing start: top speed and distance in 4 seconds.</summary>
        public const float PoliceMinChaseSpeed = 25f, PoliceMinChaseDistance = 55f;

        IEnumerator PoliceModelSpeedChecks(Game game, PlayerController player, Wanted heat)
        {
            // a long straight road, the wanted player far down it
            // the wanted player 240 m down the road: feature/density calls off a chase car more than 260 m from its
            // target, so the old far end of the road (666 m) had the car recalled the moment it appeared
            Vector3 start = Traffic.Node(0, 1), far = start + Vector3.right * 240f;
            player.Teleport(far + Vector3.up * 0.3f, Quaternion.identity);

            // this measures the cars themselves, so the road is cleared of other cars first
            // (getting past traffic has its own check below)
            var cleared = new System.Collections.Generic.List<GameObject>();
            var onRoad = new System.Collections.Generic.List<Component>(Car.All);
            onRoad.AddRange(game.Roads.Cars);
            foreach (Component other in onRoad)
            {
                if (other == null || !other.gameObject.activeSelf || (game.Player != null && other == game.Player.CurrentCar))
                    continue;
                Vector3 at = other.transform.position;
                if (Mathf.Abs(at.z - start.z) < 9f && at.x > start.x - 6f && at.x < far.x + 6f)
                {
                    other.gameObject.SetActive(false);
                    cleared.Add(other.gameObject);
                }
            }

            foreach (string model in PoliceCar.ModelNames)
            {
                heat.DismissAll();
                game.Me.SetStars(1);   // (out of police sight the stars would fade during a long test)
                yield return null;
                PoliceCar cop = PoliceCar.Create(start, Quaternion.LookRotation(Vector3.right), game.Me, model);
                heat.Cops.Add(cop);
                var hits = cop.gameObject.AddComponent<SmokeCollisionLog>();
                float top = 0f;
                for (float t = 0f; t < 4f && cop != null; t += Time.deltaTime)
                {
                    top = Mathf.Max(top, cop.Car.Speed);
                    yield return null;
                }
                float covered = cop != null ? Vector3.Distance(new Vector3(start.x, 0f, start.z), new Vector3(cop.transform.position.x, 0f, cop.transform.position.z)) : 0f;
                Check("police car reaches chase speed: " + model, cop != null && cop.Car.ModelName == model && top >= PoliceMinChaseSpeed && covered >= PoliceMinChaseDistance,
                    $"top={top:F1} m/s covered={covered:F0} m in 4 s hit={(hits != null ? hits.Summary : "")}");
            }

            // traffic sits 1.8 m either side of the middle of the road, where police cars drive:
            // one car in each lane ahead must be passed, not rammed out of the way
            {
                heat.DismissAll();
                game.Me.SetStars(1);
                Traffic roads = game.Roads;
                bool wasFrozen = roads.frozen;
                roads.frozen = true;
                TrafficCar sameWay = TrafficCar.Create(roads, CarType.Sedan, 1, start + Vector3.right * 40f + Traffic.Right(0) * Traffic.LaneOffset, 0, 1, 1);
                TrafficCar oncoming = TrafficCar.Create(roads, CarType.Truck, 2, start + Vector3.right * 95f + Traffic.Right(2) * Traffic.LaneOffset, 2, 1, 1);
                roads.Cars.Add(sameWay);
                roads.Cars.Add(oncoming);
                int convertedBefore = roads.Converted;
                yield return null;
                PoliceCar cop = PoliceCar.Create(start, Quaternion.LookRotation(Vector3.right), game.Me);
                heat.Cops.Add(cop);
                var hits = cop.gameObject.AddComponent<SmokeCollisionLog>();
                var trace = new System.Text.StringBuilder();
                float nextSample = 0f;
                for (float t = 0f; t < 5f && cop != null; t += Time.deltaTime)
                {
                    if (t >= nextSample)
                    {
                        nextSample += 0.25f;
                        Vector3 at = cop.transform.position;
                        trace.Append($" {at.x - start.x:F0}:{start.z - at.z:F2}/{cop.PassOffset:F2}");
                    }
                    yield return null;
                }
                float covered = cop != null ? cop.transform.position.x - start.x : 0f;
                Check("a police car passes traffic in either lane without hitting it", cop != null && covered > 110f && roads.Converted == convertedBefore
                    && sameWay != null && oncoming != null,
                    $"covered={covered:F0} m converted={roads.Converted - convertedBefore} model={(cop != null ? cop.Car.ModelName : "none")} hit={(hits != null ? hits.Summary : "")} along:offset/line{trace}");
                roads.Cars.Remove(sameWay);
                roads.Cars.Remove(oncoming);
                if (sameWay != null) Destroy(sameWay.gameObject);
                if (oncoming != null) Destroy(oncoming.gameObject);
                roads.frozen = wasFrozen;
            }

            foreach (GameObject other in cleared)
            {
                if (other != null)
                    other.SetActive(true);
            }
            heat.DismissAll();
            game.Me.ClearWanted();
            player.Teleport(game.City.PlayerSpawn, Quaternion.identity);
            yield return null;
        }

        // ---------- on foot: San Andreas paces, momentum, turning and breath ----------

        bool m_tapping;
        int m_oldRoads = int.MinValue;
        void TrafficBack(Game game) { if (m_oldRoads != int.MinValue && game.Roads != null) game.Roads.target = m_oldRoads; m_oldRoads = int.MinValue; }
        IEnumerator TapSprint()
        {
            // tapping the sprint button about four times a second, the way San Andreas is played
            while (m_tapping)
            {
                GameInput.overrideSprint = true;
                yield return new WaitForSeconds(0.08f);
                GameInput.overrideSprint = false;
                yield return new WaitForSeconds(0.12f);
            }
            GameInput.overrideSprint = false;
        }

        IEnumerator Pace(PlayerController player, float seconds, float[] result)
        {
            Vector3 p0 = player.transform.position;
            float t0 = Time.time;
            yield return new WaitForSeconds(seconds);
            Vector3 d = player.transform.position - p0;
            d.y = 0f;
            result[0] = d.magnitude / Mathf.Max(0.05f, Time.time - t0);
        }

        /// <summary>A straight run of road from the player's spawn (the spawn faces along its road).</summary>
        void ToTrack(Game game, PlayerController player)
        {
            // in the right-hand lane of a long straight road (five blocks without a bend), facing along it, with the
            // traffic held off while the test is on it
            if (game.Roads != null && game.Roads.target != 0) { m_oldRoads = game.Roads.target; game.Roads.target = 0; game.Roads.Clear(); }
            player.Teleport(Traffic.Node(1, 1) + new Vector3(3.5f, 0.15f, 9f), Quaternion.identity);
            if (game.Rig != null) game.Rig.yaw = 0f;
            player.lookYaw = 0f;
        }

        IEnumerator MovementChecks(Game game, PlayerController player)
        {
            Lifestyle life = game.Life;
            life.SetStats(0f, 0f, 0f, false);
            game.Heat.DismissAll();
            game.Me.ClearWanted();
            yield return null;
            var r = new float[1];
            string paces = "";
            bool pacesOk = true;
            // San Andreas (CJ): walk 1.6 m/s, jog 5.7, sprint held 6.7, tapped ~9.4 (34 km/h)
            foreach (var (name, stick, mode, want, tol) in new[]
                { ("walk", 0.3f, 0, 1.6f, 0.12f), ("jog", 1f, 0, 5.7f, 0.15f), ("sprint held", 1f, 1, 6.7f, 0.2f), ("sprint tapped", 1f, 2, 9.4f, 0.4f) })
            {
                ToTrack(game, player);
                player.RestoreBreath();
                GameInput.overrideMove = new Vector2(0f, stick);
                GameInput.overrideSprint = mode == 1;
                if (mode == 2) { m_tapping = true; StartCoroutine(TapSprint()); }
                // a held sprint starts with a burst from the first press that fades within ~2 s
                yield return new WaitForSeconds(mode == 1 ? 2.6f : mode == 2 ? 2.2f : 1.0f);
                yield return StartCoroutine(Pace(player, 1.0f, r));
                m_tapping = false;
                GameInput.overrideSprint = false;
                bool ok = Mathf.Abs(r[0] - want) <= tol;
                pacesOk &= ok;
                paces += $"{name}={r[0]:F2} (want {want}±{tol}) ";
            }
            GameInput.overrideMove = Vector2.zero;
            Check("on foot paces match San Andreas: walk 1.6, jog 5.7, sprint held 6.7, tapped 9.4 m/s", pacesOk, paces);

            // getting going and stopping take a moment (weight), but not long
            ToTrack(game, player);
            yield return new WaitForSeconds(0.5f);
            GameInput.overrideMove = new Vector2(0f, 1f);
            float t0 = Time.time;
            while (player.GroundSpeed < 0.9f * player.walkSpeed && Time.time - t0 < 2f) yield return null;
            float start = Time.time - t0;
            yield return new WaitForSeconds(0.8f);
            Vector3 stopAt = player.transform.position;
            GameInput.overrideMove = Vector2.zero;
            t0 = Time.time;
            while (player.GroundSpeed > 0.05f && Time.time - t0 < 2f) yield return null;
            float stop = Time.time - t0;
            float skid = Vector3.Distance(stopAt, player.transform.position);
            Check("starting and stopping have a little weight (0.2-0.6 s each, under 1.5 m to stop from a jog)",
                start >= 0.2f && start <= 0.6f && stop >= 0.2f && stop <= 0.6f && skid < 1.5f, $"start={start:F2}s stop={stop:F2}s over {skid:F2} m");

            // turning round at a jog: quick but not instant
            ToTrack(game, player);
            GameInput.overrideMove = new Vector2(0f, 1f);
            yield return new WaitForSeconds(1.0f);
            GameInput.overrideMove = new Vector2(0f, -1f);
            t0 = Time.time;
            while (Vector3.Angle(player.transform.forward, Vector3.back) > 10f && Time.time - t0 < 2f) yield return null;
            float turn = Time.time - t0;
            yield return new WaitForSeconds(0.1f);
            float firstFrame = 0f;
            {
                // one frame of turning is far from the whole way round
                ToTrack(game, player);
                yield return null;
                GameInput.overrideMove = new Vector2(0f, 1f);
                yield return new WaitForSeconds(0.6f);
                GameInput.overrideMove = new Vector2(0f, -1f);
                yield return null;
                firstFrame = Vector3.Angle(player.transform.forward, Vector3.forward);
            }
            GameInput.overrideMove = Vector2.zero;
            Check("turning round at a jog is snappy, not instant (180 degrees in 0.2-0.6 s)", turn >= 0.2f && turn <= 0.6f && firstFrame < 60f,
                $"turn={turn:F2}s first frame={firstFrame:F0} deg");

            // breath: tapping flat out runs out; he stops and pants (TRV-03), and only a jog is allowed until breath is back over 30%
            ToTrack(game, player);
            player.RestoreBreath();
            GameInput.overrideMove = new Vector2(0f, 1f);
            m_tapping = true;
            StartCoroutine(TapSprint());
            t0 = Time.time;
            while (!player.Winded && Time.time - t0 < 9f) yield return null;
            float windedAfter = Time.time - t0;
            // still tapping: the pace the body is asked for (a wall or car in the way can't hide it)
            float after = 0f; bool pantedSeen = false;
            for (float t = 0f; t < 2.4f; t += Time.deltaTime)
            {
                if (t > 0.3f && player.Winded) after = Mathf.Max(after, player.GroundSpeed);
                if (player.Tired && player.Body != null && player.Body.WindedPose > 0.8f) pantedSeen = true;
                yield return null;
            }
            r[0] = after;
            m_tapping = false;
            GameInput.overrideMove = Vector2.zero;
            GameInput.overrideSprint = false;
            Check("sprinting uses up breath: flat out it runs out in 3-8 s, then he stops to pant and only a jog is allowed", windedAfter >= 3f && windedAfter <= 8f
                && r[0] <= player.walkSpeed + 0.25f && pantedSeen && !player.Sprinting, $"winded after {windedAfter:F1}s, pant seen={pantedSeen}, fastest while winded {r[0]:F2} m/s");
            yield return new WaitForSeconds(0.5f);
            player.RestoreBreath();

            // GTA V camera feel: the lens widens at a sprint and in a long fall, with a subtle shake, and settles back
            if (game.Rig != null)
            {
                ToTrack(game, player);
                yield return new WaitForSeconds(0.8f);
                float fovRest = game.Rig.Fov;
                GameInput.overrideMove = new Vector2(0f, 1f);
                GameInput.overrideSprint = true;
                float fovSprint = 0f, shakeSprint = 0f;
                for (float ft = 0f; ft < 2.2f; ft += Time.deltaTime) { fovSprint = Mathf.Max(fovSprint, game.Rig.Fov); shakeSprint = Mathf.Max(shakeSprint, game.Rig.Shake); yield return null; }
                GameInput.overrideSprint = false;
                GameInput.overrideMove = Vector2.zero;
                yield return new WaitForSeconds(2.5f);
                float fovAfter = game.Rig.Fov;
                Check("sprinting widens the lens a touch with a subtle shake, then it settles (GTA V camera feel)",
                    Mathf.Abs(fovRest - CameraRig.BaseFov) < 0.5f && fovSprint > CameraRig.BaseFov + 3f && fovSprint <= CameraRig.SprintFov + 0.01f
                    && shakeSprint > 0.05f && shakeSprint < 0.4f && Mathf.Abs(fovAfter - CameraRig.BaseFov) < 1f,
                    $"fov rest {fovRest:F1}, sprint peak {fovSprint:F1}, after {fovAfter:F1}; shake peak {shakeSprint:F2} deg");

                player.Teleport(player.transform.position + Vector3.up * 30f, player.transform.rotation);
                float fovFall = 0f, shakeFall = 0f; float hpFall = player.health;
                for (float ft = 0f; ft < 4f && !(ft > 0.3f && player.IsGrounded); ft += Time.deltaTime) { fovFall = Mathf.Max(fovFall, game.Rig.Fov); shakeFall = Mathf.Max(shakeFall, game.Rig.Shake); yield return null; }
                yield return new WaitForSeconds(2.5f);
                Check("a long fall widens the lens and shakes it harder, then it settles on landing (GTA V camera feel)",
                    fovFall > CameraRig.BaseFov + 8f && fovFall <= CameraRig.FallFovMax + 0.01f && shakeFall > 0.3f && Mathf.Abs(game.Rig.Fov - CameraRig.BaseFov) < 1f,
                    $"fall fov peak {fovFall:F1}, shake peak {shakeFall:F2} deg, after landing {game.Rig.Fov:F1}");
                if (player.Wasted) { player.Revive(); ToTrack(game, player); yield return new WaitForSeconds(0.5f); }
                player.health = Mathf.Max(player.health, hpFall);
                if (player.health <= 0f) player.health = player.maxHealth;

                // GTA V damage on screen: a hit sends blood in from the edges, scaled by the hit, then it fades
                BloodEdges blood = game.Rig.GetComponent<BloodEdges>();
                player.health = player.maxHealth;
                yield return null;
                yield return new WaitForSeconds(0.2f);
                float bl0 = blood != null ? blood.Amount : -1f;
                player.health -= 30f;
                yield return null; yield return null;
                float blHit = blood != null ? blood.Amount : -1f;
                Snapshot("blood_edges", game.Rig.transform.position, game.Rig.transform.position + game.Rig.transform.forward * 10f);
                player.health -= 10f;
                yield return null; yield return null;
                float blSmall = blood != null ? blood.Amount : -1f;
                player.health = player.maxHealth;
                yield return new WaitForSeconds(2.5f);
                float blAfter = blood != null ? blood.Amount : -1f;
                player.health = player.maxHealth * 0.2f;
                yield return new WaitForSeconds(2.5f);
                float blLow = blood != null ? blood.Amount : -1f;
                player.health = player.maxHealth;
                yield return null;
                Shader blSh = Resources.Load<Shader>("Shaders/BloodEdges");
                Component[] camComps = game.Rig.GetComponents<Component>();
                int iFx = System.Array.FindIndex(camComps, cc => cc is PostFX), iBl = System.Array.FindIndex(camComps, cc => cc is BloodEdges);
                Check("taking damage puts blood round the screen edges (more for a bigger hit), fading after; badly hurt it lingers (GTA V)",
                    blood != null && blSh != null && blSh.isSupported && iBl > iFx && bl0 < 0.01f && blHit > 0.75f && blSmall > blHit
                    && blAfter < 0.05f && blLow > 0.12f,
                    $"rest {bl0:F2}, after a 30 hit {blHit:F2}, +10 {blSmall:F2}, 2.5 s healed {blAfter:F2}, at 20% health {blLow:F2}; after post fx={iBl > iFx}");

                // GTA V: a hard crash hurts the driver (not fatally in one go) and jolts the camera
                {
                    ToTrack(game, player);
                    yield return null;
                    Vector3 crStart = player.transform.position + Vector3.forward * 2f;
                    Car crCar = Car.Spawn(CarType.Sedan, crStart, Quaternion.identity, 0);
                    GameObject crWall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    crWall.name = "Smoke Crash Wall";
                    crWall.transform.position = crStart + Vector3.forward * 45f + Vector3.up * 1.5f;
                    crWall.transform.localScale = new Vector3(14f, 3f, 1f);
                    yield return new WaitForSeconds(0.8f);
                    player.Teleport(crCar.ExitPosition, Quaternion.identity);
                    yield return null;
                    player.EnterCar(crCar);
                    player.health = player.maxHealth;
                    float crCarHp = crCar.health, crShake = 0f, crSpeed = 0f;
                    GameInput.overrideMove = new Vector2(0f, 1f);
                    for (float ct = 0f; ct < 6f && crCar.LastDriverHurt <= 0f; ct += Time.deltaTime) { crSpeed = Mathf.Max(crSpeed, crCar.Speed); yield return null; }
                    GameInput.overrideMove = Vector2.zero;
                    for (float ct = 0f; ct < 0.3f; ct += Time.deltaTime) { crShake = Mathf.Max(crShake, game.Rig.Shake); yield return null; }
                    float crHurt = player.maxHealth - player.health;
                    Check("a hard crash hurts the player at the wheel (not fatally in one go) and jolts the camera (GTA V)",
                        crHurt > 3f && crHurt <= Car.DriverHurtMax + 0.01f && player.health > 0f && crCar.health < crCarHp && crShake > 0.5f,
                        $"hit the wall at up to {crSpeed:F1} m/s: driver lost {crHurt:F1}, car {crCarHp:F0} -> {crCar.health:F0}, camera jolt {crShake:F2} deg");
                    player.ExitCar();
                    yield return new WaitForSeconds(0.8f);
                    Destroy(crWall);
                    Destroy(crCar.gameObject);
                    player.health = player.maxHealth;
                    yield return null;
                }
                yield return StartCoroutine(CarHitPedestrianChecks(game, player));
                yield return StartCoroutine(TravelChecks(game, player));
                yield return StartCoroutine(CoverChecks(game, player));
            }
            TrafficBack(game);
        }

        /// <summary>
        /// A car only hurts a pedestrian it actually meets (DMG-09). Near miss, light vs heavy
        /// impact, and a wall in between. Also the lean "pedhit" smoke mode.
        /// </summary>
        IEnumerator CarHitPedestrianChecks(Game game, PlayerController player)
        {
            Pedestrians people = game.People;
            if (people == null || !people.Ready)
            {
                Check("a car hitting a pedestrian is tested (people ready)", false, "people not ready");
                yield break;
            }

            // people are held off the streets until a test asks for them
            int pedTargetBefore = people.target;
            bool pedFrozenBefore = people.frozen;
            // (pooled people can be in the list but switched off: wait for a live one, spawning if need be)
            Pedestrian ped = null;
            for (float wait = 0f; wait < 12f && ped == null; wait += Time.deltaTime)
            {
                foreach (Pedestrian p in people.All)
                    if (p != null && p.gameObject.activeInHierarchy) { ped = p; break; }
                if (ped == null) { people.target = Mathf.Max(people.target, 22); people.frozen = false; yield return null; }
            }
            if (ped == null)
            {
                Check("a car hitting a pedestrian is tested (a pedestrian is available)", false);
                yield break;
            }

            ToTrack(game, player);
            yield return null;
            Vector3 origin = player.transform.position + Vector3.forward * 8f;
            origin.y = 0.15f;
            Quaternion face = Quaternion.identity;
            Car car = Car.Spawn(CarType.Sedan, origin, face, 0);
            yield return null;

            // hold the person still so they don't walk out of the trial
            bool held = ped.HoldPace;
            ped.HoldPace = true;
            int starsBefore = game.Me.Stars;
            game.Me.ClearWanted();

            IEnumerator Prep(Vector3 at)
            {
                // still down (or dead) from the last trial: stood up again, so each trial hits a standing person
                if (ped.Dead || ped.Down) { ped.Revive(); ped.HoldPace = true; }
                ped.GetComponent<Collider>().enabled = true;
                Place(ped, at, at + Vector3.forward);
                ped.health = 100f;
                Physics.SyncTransforms();
                yield return null;
            }

            IEnumerator Drive(float speed, float seconds)
            {
                car.transform.SetPositionAndRotation(origin + Vector3.up * 0.4f, face);
                car.Body.linearVelocity = Vector3.forward * speed;
                car.Body.angularVelocity = Vector3.zero;
                Physics.SyncTransforms();
                for (float t = 0f; t < seconds; t += Time.deltaTime)
                {
                    if (car.Body.linearVelocity.magnitude < speed * 0.8f)
                        car.Body.linearVelocity = Vector3.forward * speed;
                    yield return null;
                }
            }

            // 1) near miss: 1.7 m to the side of a 2 m-wide sedan (old code killed at 1.9 m from the centre)
            yield return StartCoroutine(Prep(origin + new Vector3(1.7f, 0f, 0f)));
            float missHp = ped.health;
            yield return StartCoroutine(Drive(15f, 0.55f));
            bool missOk = !ped.Dead && ped.health >= missHp - 0.01f;
            Check("a near miss by a fast car does no damage (DMG-09)",
                missOk, $"health {missHp:F0} -> {ped.health:F0}, dead={ped.Dead}, side 1.7 m at 15 m/s");

            // 2) light impact: about 6.5 m/s into the person standing just ahead of the bumper
            yield return StartCoroutine(Prep(origin + new Vector3(0f, 0f, 2.6f)));
            yield return StartCoroutine(Drive(6.5f, 0.7f));
            float lowHp = ped.health;
            bool lowAlive = !ped.Dead && lowHp < 99f && lowHp > 0f;
            Check("a light car impact hurts but does not kill (DMG-09)",
                lowAlive, $"health {lowHp:F0}, dead={ped.Dead}, 6.5 m/s");

            // 3) heavy impact
            yield return StartCoroutine(Prep(origin + new Vector3(0f, 0f, 2.6f)));
            yield return StartCoroutine(Drive(15f, 0.7f));
            float highHp = ped.health;
            bool highWorse = ped.Dead || highHp < lowHp - 20f;
            Check("a heavy car impact does more harm than a light one (DMG-09)",
                highWorse, $"light left {lowHp:F0}, heavy left {highHp:F0}, dead={ped.Dead}, 15 m/s");

            // 4) barrier: person 1.6 m to the side (old centre-distance would kill) with a wall in between
            GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = "Smoke Ped Hit Wall";
            wall.transform.position = origin + new Vector3(0.85f, 1f, 0f);
            wall.transform.localScale = new Vector3(0.25f, 2f, 5f);
            Physics.SyncTransforms();
            yield return StartCoroutine(Prep(origin + new Vector3(1.6f, 0f, 0f)));
            float wallHp = ped.health;
            yield return StartCoroutine(Drive(15f, 0.55f));
            bool wallOk = !ped.Dead && ped.health >= wallHp - 0.01f;
            Check("a barrier between a car and a pedestrian prevents injury (DMG-09)",
                wallOk, $"health {wallHp:F0} -> {ped.health:F0}, dead={ped.Dead}");

            Destroy(wall);
            Destroy(car.gameObject);
            if (ped != null && ped.Dead) ped.Revive();
            if (ped != null)
            {
                ped.health = 100f;
                ped.HoldPace = held;
            }
            people.target = pedTargetBefore;
            people.frozen = pedFrozenBefore;
            game.Me.ClearWanted();
            if (game.Me.Stars != starsBefore) game.Me.ClearWanted();
            yield return null;
        }

        /// <summary>GTA V cover and ragdoll deaths (also the "cover" smoke mode).</summary>
        IEnumerator CoverChecks(Game game, PlayerController player)
        {
            // GTA V cover: crouch behind a low wall, slide along it to its end, rise to shoot over it; stand flat
            // against a high wall and lean out past its edge to shoot; the cover takes the bullets meant for you
            {
                ToTrack(game, player);
                yield return new WaitForSeconds(0.5f);
                Cover cv = player.Cover;
                Weapons cvArms = game.Arms;
                int[] cvAmmo = (int[])cvArms.Ammo.Clone();
                Vector3 cvP = player.transform.position;
                float cvGround = cvP.y;
                GameObject cvLow = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cvLow.name = "Smoke Low Cover";
                cvLow.transform.position = new Vector3(cvP.x, cvGround + 0.55f, cvP.z + 1.3f);
                cvLow.transform.localScale = new Vector3(3f, 1.1f, 0.4f);
                Collider cvLowCol = cvLow.GetComponent<Collider>();
                Physics.SyncTransforms();
                player.lookYaw = 0f;
                bool cvWasOverride = GameInput.overrideEnabled;
                GameInput.overrideEnabled = true;
                GameInput.overrideMove = Vector2.zero;
                GameInput.overrideAim = false;
                bool cvTook = cv != null && cv.TryTake();
                yield return new WaitForSeconds(0.7f);
                Transform cvHeadBone = player.Body.Anim.GetBoneTransform(HumanBodyBones.Head);
                Transform cvShL = player.Body.Anim.GetBoneTransform(HumanBodyBones.LeftUpperArm);
                Transform cvShR = player.Body.Anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
                Transform cvHipsB = player.Body.Anim.GetBoneTransform(HumanBodyBones.Hips);
                float cvGap = (cvP.z + 1.1f) - player.transform.position.z;
                float cvAlong = Mathf.Abs(Vector3.Dot(player.transform.forward, Vector3.right));
                float cvInto = Vector3.Dot(player.transform.forward, Vector3.forward);
                float cvShCloser = 0f;
                if (cvShL != null && cvShR != null && cvHipsB != null)
                    cvShCloser = Mathf.Max(cvShL.position.z, cvShR.position.z) - cvHipsB.position.z;
                bool cvShoulder = cvAlong > 0.85f && Mathf.Abs(cvInto) < 0.4f && cvShCloser > 0.06f;
                string cvCrouchState = StateOf(player.Body.Anim);
                float cvHeadLow = cvHeadBone != null ? cvHeadBone.position.y - cvGround : 9f;
                Vector3 cvShooter = new Vector3(cvP.x, cvGround + 1.3f, cvP.z + 15f);
                bool cvShieldLow = cv != null && cv.Shields(cvShooter) && !Cover.Exposed(player, cvShooter);
                Check("cover: pressing into a low wall crouches behind it, a shoulder to the wall, facing along it, head below the top, out of the line of fire (GTA V)",
                    cvTook && cv.InCover && cv.Low && cvGap > 0.3f && cvGap < 0.56f && cvShoulder && cvCrouchState == "CrouchIdle"
                    && cvHeadLow < 1.1f && cvShieldLow,
                    $"took={cvTook} low={(cv != null && cv.Low)} height {(cv != null ? cv.Height : 0f):F2} m gap {cvGap:F2} m along {cvAlong:F2} into {cvInto:F2} shoulder {cvShCloser:F2} m closer to the wall than the hips, state {cvCrouchState} head {cvHeadLow:F2} m up (wall 1.10) shielded={cvShieldLow}");

                // slide along it (crouch-walking) and stop at its end, still in cover
                float cvX0 = player.transform.position.x;
                GameInput.overrideMove = new Vector2(1f, 0f);
                string cvSlideState = "";
                for (float st = 0f; st < 2.6f; st += Time.deltaTime)
                {
                    if (st > 0.4f && st < 0.6f) cvSlideState = StateOf(player.Body.Anim);
                    yield return null;
                }
                GameInput.overrideMove = Vector2.zero;
                yield return new WaitForSeconds(0.3f);
                float cvSlid = player.transform.position.x - cvX0;
                float cvPastEnd = player.transform.position.x - (cvP.x + 1.5f);
                float cvGapSlid = (cvP.z + 1.1f) - player.transform.position.z;
                Check("cover: moving slides along the cover crouch-walking and stops at its end without leaving it (GTA V)",
                    cv.InCover && cvSlid > 1.2f && cvPastEnd < 0.15f && cvPastEnd > -0.3f && cvSlideState == "CrouchWalk" && cvGapSlid > 0.3f && cvGapSlid < 0.56f,
                    $"slid {cvSlid:F2} m, {cvPastEnd:F2} m from the end, gap {cvGapSlid:F2} m, state while sliding {cvSlideState}, in cover={cv.InCover}");

                // rise and shoot over it
                player.Teleport(cvP, Quaternion.identity);
                yield return null;
                cv.TryTake();
                cvArms.Give(Weapons.Kind.Pistol, 30);
                yield return new WaitForSeconds(0.7f);
                GameInput.overrideAim = true;
                yield return new WaitForSeconds(0.5f);
                string cvPeekState = StateOf(player.Body.Anim);
                float cvHeadUp = cvHeadBone != null ? cvHeadBone.position.y - cvGround : 0f;
                Vector3 cvTarget = new Vector3(player.transform.position.x, cvGround + 1.2f, cvP.z + 12f);
                Vector3 cvMuzzle = player.transform.position + Vector3.up * 1.42f + Vector3.forward * 0.6f;
                bool cvOverClear = !cvLowCol.bounds.Contains(cvMuzzle) && !cvLowCol.Raycast(new Ray(cvTarget, (cvMuzzle - cvTarget).normalized), out _, Vector3.Distance(cvMuzzle, cvTarget));
                int cvShots = cvArms.ShotsFired;
                bool cvFiredLow = cvArms.FireAt(cvTarget) && cvArms.ShotsFired == cvShots + 1;
                bool cvExposedPeek = Cover.Exposed(player, cvShooter);
                GameInput.overrideAim = false;
                yield return new WaitForSeconds(0.6f);
                string cvBackState = StateOf(player.Body.Anim);
                Check("cover: aiming rises over low cover to shoot (exposed while up) and ducks back down after (GTA V)",
                    cvPeekState == "Locomotion" && cvHeadUp > 1.4f && cvOverClear && cvFiredLow && cvExposedPeek && !cv.Peeking && cvBackState == "CrouchIdle",
                    $"up: state {cvPeekState} head {cvHeadUp:F2} m, line over the wall clear={cvOverClear}, fired={cvFiredLow}, exposed={cvExposedPeek}; after: state {cvBackState} peeking={cv.Peeking}");

                // pulling back away from it leaves cover
                GameInput.overrideMove = new Vector2(0f, -1f);
                yield return new WaitForSeconds(0.3f);
                GameInput.overrideMove = Vector2.zero;
                yield return new WaitForSeconds(0.3f);
                bool cvLeft = !cv.InCover;
                string cvLeftState = StateOf(player.Body.Anim);
                Destroy(cvLow);

                // high cover: stand flat against it, lean out past the edge to shoot
                GameObject cvHigh = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cvHigh.name = "Smoke High Cover";
                cvHigh.transform.position = new Vector3(cvP.x, cvGround + 1.3f, cvP.z + 1.3f);
                cvHigh.transform.localScale = new Vector3(2f, 2.6f, 0.4f);
                Collider cvHighCol = cvHigh.GetComponent<Collider>();
                yield return null;
                Physics.SyncTransforms();
                player.Teleport(cvP, Quaternion.identity);
                yield return null;
                bool cvTookHigh = cv.TryTake();
                yield return new WaitForSeconds(0.7f);
                string cvHighState = StateOf(player.Body.Anim);
                bool cvShieldHigh = cv.Shields(cvShooter);
                GameInput.overrideAim = true;
                yield return new WaitForSeconds(0.8f);
                float cvLean = Mathf.Abs(player.transform.position.x - cvP.x);
                Vector3 cvTarget2 = new Vector3(player.transform.position.x, cvGround + 1.3f, cvP.z + 12f);
                Vector3 cvMuzzle2 = player.transform.position + Vector3.up * 1.42f + Vector3.forward * 0.6f;
                bool cvRoundClear = !cvHighCol.bounds.Contains(cvMuzzle2) && !cvHighCol.Raycast(new Ray(cvTarget2, (cvMuzzle2 - cvTarget2).normalized), out _, Vector3.Distance(cvMuzzle2, cvTarget2));
                yield return new WaitForSeconds(Weapons.Specs[(int)cvArms.Current].interval + 0.05f);
                int cvShots2 = cvArms.ShotsFired;
                bool cvFiredHigh = cvArms.FireAt(cvTarget2) && cvArms.ShotsFired == cvShots2 + 1;
                GameInput.overrideAim = false;
                yield return new WaitForSeconds(0.8f);
                float cvBackHigh = Mathf.Abs(player.transform.position.x - cvP.x);
                Check("cover: against a high wall the player stands flat, shielded, leans out past its edge to shoot and back in after (GTA V); pulling away leaves cover",
                    cvLeft && cvLeftState == "Locomotion" && cvTookHigh && !cv.Low && cvHighState == "Locomotion" && cvShieldHigh
                    && cvLean > 1.1f && cvRoundClear && cvFiredHigh && cvBackHigh < 0.15f && cv.InCover,
                    $"left low cover={cvLeft} ({cvLeftState}); high: took={cvTookHigh} height {cv.Height:F2} m state {cvHighState} shielded={cvShieldHigh}, leaned {cvLean:F2} m out (edge 1.00), line clear={cvRoundClear}, fired={cvFiredHigh}, back to {cvBackHigh:F2} m");
                cv.Leave();
                Destroy(cvHigh);
                GameInput.overrideAim = false;
                GameInput.overrideMove = Vector2.zero;
                GameInput.overrideEnabled = cvWasOverride;
                cvArms.SetAmmo(cvAmmo);
                yield return null;
            }

            // GTA V: wrap around an outside corner onto the next face, still in cover
            {
                ToTrack(game, player);
                yield return new WaitForSeconds(0.3f);
                Cover cv = player.Cover;
                Vector3 cvP = player.transform.position;
                float cvGround = cvP.y;
                GameObject cvBox = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cvBox.name = "Smoke Corner Cover";
                cvBox.transform.position = new Vector3(cvP.x + 1.0f, cvGround + 1.05f, cvP.z + 2.0f);
                cvBox.transform.localScale = new Vector3(2f, 2.1f, 2f);
                Physics.SyncTransforms();
                player.lookYaw = 0f;
                bool cvWasOverride = GameInput.overrideEnabled;
                GameInput.overrideEnabled = true;
                GameInput.overrideMove = Vector2.zero;
                player.Teleport(cvP, Quaternion.identity);
                yield return null;
                bool cvTook = cv != null && cv.TryTake();
                yield return new WaitForSeconds(0.5f);
                Vector3 cvN0 = cv != null ? cv.Normal : Vector3.zero;
                GameInput.overrideMove = new Vector2(1f, 0f);
                yield return new WaitForSeconds(2.8f);
                GameInput.overrideMove = Vector2.zero;
                yield return new WaitForSeconds(0.35f);
                Vector3 cvN1 = cv != null ? cv.Normal : Vector3.zero;
                Vector3 cvAt = player.transform.position;
                bool cvWrapped = cvTook && cv.InCover && cvN1.x > 0.7f && cvAt.x > cvP.x + 2.15f && cvAt.z > cvP.z + 1.15f;
                Check("cover: sliding past the end of a wall wraps around the outside corner onto the next face (GTA V)",
                    cvWrapped,
                    $"took={cvTook} in={cv != null && cv.InCover} normal {cvN0} -> {cvN1} pos {cvAt - cvP} (east face at +2 x, +2 z)");
                if (cv != null) cv.Leave();
                Destroy(cvBox);
                GameInput.overrideEnabled = cvWasOverride;
                GameInput.overrideMove = Vector2.zero;
                yield return null;
            }

            // the camera looks through a slim tree that sits between it and the player, but still stops at a wall
            {
                ToTrack(game, player);
                yield return new WaitForSeconds(0.2f);
                Vector3 camP = player.transform.position;
                if (game.Rig != null) { game.Rig.yaw = 0f; game.Rig.pitch = 14f; game.Rig.fixedDistance = 6f; game.Rig.fixedHeight = 1.6f; }
                player.lookYaw = 0f;
                GameObject camTree = Foliage.CreateTree(null, camP + new Vector3(0f, 0f, -2.2f), new System.Random(7), 1.15f);
                Physics.SyncTransforms();
                yield return new WaitForSeconds(0.7f);
                Vector3 camAim = camP + Vector3.up * 1.6f;
                float camTreeDist = game.Rig != null ? Vector3.Distance(game.Rig.transform.position, camAim) : 0f;
                if (camTree != null) Destroy(camTree);
                GameObject camWall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                camWall.name = "Smoke Camera Wall";
                camWall.transform.position = camP + new Vector3(0f, 1.5f, -2.2f);
                camWall.transform.localScale = new Vector3(3f, 3f, 0.4f);
                Physics.SyncTransforms();
                yield return new WaitForSeconds(0.7f);
                float camWallDist = game.Rig != null ? Vector3.Distance(game.Rig.transform.position, camAim) : 9f;
                Destroy(camWall);
                if (game.Rig != null) { game.Rig.fixedDistance = 0f; game.Rig.fixedHeight = 0f; }
                Check("the camera looks through thin foliage but still stops at a wall",
                    camTreeDist > 4.0f && camWallDist < 3.2f && camWallDist > 1.15f,
                    $"through a tree {camTreeDist:F2} m back (wanted 6); stopped by a wall at {camWallDist:F2} m");
                yield return null;
            }

            // GTA V deaths: the body goes limp under physics, carried away from the blow, and comes to rest lying down
            {
                ToTrack(game, player);
                yield return null;
                Pedestrians rgPeople = game.People;
                Pedestrian rgVictim = null;
                int rgOldTarget = rgPeople.target;
                bool rgFrozen0 = rgPeople.frozen;
                if (rgPeople.All.Count == 0) { rgPeople.target = Mathf.Max(rgPeople.target, 8); rgPeople.frozen = false; }
                float rgWait = Time.time;
                while (rgVictim == null && Time.time - rgWait < 12f)
                {
                    foreach (Pedestrian q in rgPeople.All) if (q != null && !q.Dead && q.gameObject.activeInHierarchy) { rgVictim = q; break; }
                    if (rgVictim == null) yield return null;
                }
                if (rgVictim == null) { Check("a killed person ragdolls (GTA V)", false, $"nobody to test on (people {rgPeople.All.Count}, target {rgPeople.target})"); }
                else
                {
                    bool rgFrozen = rgPeople.frozen;
                    rgPeople.frozen = true;
                    rgVictim.FullDetail = true;
                    Vector3 rgMe = player.transform.position;
                    Place(rgVictim, rgMe + Vector3.forward * 1.4f, rgMe);
                    yield return new WaitForSeconds(0.4f);
                    Animator rgAnim = rgVictim.GetComponentInChildren<Animator>();
                    Transform rgHipsBone = rgAnim != null ? rgAnim.GetBoneTransform(HumanBodyBones.Hips) : null;
                    Transform rgHeadBone = rgAnim != null ? rgAnim.GetBoneTransform(HumanBodyBones.Head) : null;
                    float rgGround = rgVictim.transform.position.y;
                    Vector3 rgHips0 = rgHipsBone != null ? rgHipsBone.position : Vector3.zero;
                    float rgSpan0 = rgHipsBone != null && rgHeadBone != null ? Vector3.Distance(rgHipsBone.position, rgHeadBone.position) : 0f;
                    int rgBodies0 = rgVictim.GetComponentsInChildren<Rigidbody>().Length;
                    rgVictim.Damage(500f, false);
                    yield return new WaitForSeconds(0.1f);
                    Ragdoll rg = rgVictim.GetComponentInChildren<Ragdoll>();
                    bool rgLimp = rg != null && rg.Bodies == 11 && rgAnim != null && !rgAnim.enabled;
                    float rgSpanMax = 0f, rgSpanMin = 9f;
                    for (float t = 0f; t < 2.5f; t += Time.deltaTime)
                    {
                        if (rgHipsBone != null && rgHeadBone != null)
                        {
                            float sp = Vector3.Distance(rgHipsBone.position, rgHeadBone.position);
                            rgSpanMax = Mathf.Max(rgSpanMax, sp); rgSpanMin = Mathf.Min(rgSpanMin, sp);
                        }
                        yield return null;
                    }
                    Vector3 rgHips1 = rgHipsBone != null ? rgHipsBone.position : Vector3.zero;
                    float rgAway = Vector3.Dot(rgHips1 - rgHips0, Vector3.forward);
                    float rgLying = rgHips1.y - rgGround;
                    float rgSettleWait = Time.time;
                    while (rg != null && !rg.Settled && Time.time - rgSettleWait < 8f) yield return null;
                    bool rgSettled = rg != null && rg.Settled;
                    Check("a killed person goes limp under physics (11 jointed bodies), carried away from the blow, lies down in one piece and comes to rest (GTA V ragdoll)",
                        rgLimp && rgAway > 0.4f && rgAway < 4f && rgLying < 0.45f && rgSpanMax < rgSpan0 * 1.25f && rgSpanMin > rgSpan0 * 0.6f && rgSettled,
                        $"limp={rgLimp} ({(rg != null ? rg.Bodies : 0)} bodies), hips carried {rgAway:F2} m away, hips {rgLying:F2} m up, hips-head {rgSpanMin:F2}-{rgSpanMax:F2} m (alive {rgSpan0:F2}), peak {(rg != null ? rg.PeakSpeed : 0f):F1} m/s, settled={rgSettled} after {Time.time - rgSettleWait:F1} s");
                    Ragdoll.Clear(rgAnim);
                    yield return null;
                    int rgBodies1 = rgVictim.GetComponentsInChildren<Rigidbody>().Length;
                    Check("a ragdoll is taken apart again for reuse (bodies, joints and colliders gone, animator back)",
                        rgVictim.GetComponentInChildren<Ragdoll>() == null && rgBodies1 == rgBodies0 && rgAnim != null && rgAnim.enabled
                        && rgVictim.GetComponentsInChildren<CharacterJoint>().Length == 0,
                        $"rigidbodies {rgBodies0} before, {rgBodies1} after; joints {rgVictim.GetComponentsInChildren<CharacterJoint>().Length}; animator on={(rgAnim != null && rgAnim.enabled)}");
                    rgPeople.frozen = rgFrozen;
                }
                rgPeople.target = rgOldTarget;
                rgPeople.frozen = rgFrozen0;
            }

            // the player's own death: goes limp, the camera stays on the body, then a delayed wasted respawn
            {
                ToTrack(game, player);
                yield return null;
                if (player.Cover != null && player.Cover.InCover) player.Cover.Leave();
                player.health = player.maxHealth;
                Vector3 pdAt = player.transform.position;
                Vector3 pdSpawn = game.City.PlayerSpawn;
                player.LastHit = Vector3.forward * 3.2f + Vector3.up * 0.9f;
                player.health = 0f;
                yield return null;
                yield return null;
                bool pdDown = player.Wasted && player.Death != null && player.Death.Bodies == 11
                    && player.Body != null && player.Body.Anim != null && !player.Body.Anim.enabled;
                Transform pdHips = player.Death != null ? player.Death.Hips : null;
                Vector3 pdHips0 = pdHips != null ? pdHips.position : pdAt + Vector3.up * 0.9f;
                for (float t = 0f; t < 1.2f; t += Time.deltaTime) yield return null;
                Vector3 pdHips1 = pdHips != null ? pdHips.position : pdHips0;
                float pdAway = Vector3.Dot(pdHips1 - pdHips0, Vector3.forward);
                float pdDrop = pdHips0.y - pdHips1.y;
                float pdCam = (game.Rig != null && pdHips != null) ? Vector3.Distance(game.Rig.transform.position, pdHips1) : 99f;
                float pdWait = Time.time;
                while (player.Wasted && Time.time - pdWait < 8f) yield return null;
                bool pdBack = !player.Wasted && player.health == player.maxHealth
                    && Vector3.Distance(player.transform.position, pdSpawn) < 3f
                    && player.Death == null
                    && player.Body != null && player.Body.Anim != null && player.Body.Anim.enabled;
                if (player.Wasted) game.Respawn("Wasted");
                Check("the player goes limp under physics when wasted, the camera stays on the body, then they respawn (GTA V)",
                    pdDown && pdAway > 0.3f && pdAway < 5f && pdDrop > 0.15f && pdCam < 6f && pdBack,
                    $"down={pdDown} hips carried {pdAway:F2} m, dropped {pdDrop:F2} m, camera {pdCam:F2} m from the hips, respawned={pdBack} at spawn {Vector3.Distance(player.transform.position, pdSpawn):F2} m");
            }
            TrafficBack(game);
        }

        // ---------- fighting ----------

        /// <summary>The camera on the road beside a subject, at eye height, with a clear view of it (not inside a building).</summary>
        Vector3 StreetEye(Vector3 subject, float height, float distance)
        {
            Vector3 best = subject + new Vector3(0f, height, -distance);
            float bestScore = float.MaxValue;
            for (int i = 0; i <= CityBuilder.Blocks; i++)
            {
                float c = CityBuilder.RoadCentre(i);
                foreach (bool alongZ in new[] { true, false })
                {
                    float lateral = alongZ ? Mathf.Abs(subject.x - c) : Mathf.Abs(subject.z - c);
                    if (lateral > distance + 2f) continue;
                    foreach (float side in new[] { -1f, 1f })
                    {
                        float along = Mathf.Sqrt(Mathf.Max(0f, distance * distance - lateral * lateral)) * side;
                        // two lanes either side of the centre line
                        foreach (float lane in new[] { 0f, -3.5f, 3.5f })
                        {
                            Vector3 p = alongZ ? new Vector3(c + lane, height, subject.z + along) : new Vector3(subject.x + along, height, c + lane);
                            if (Physics.CheckSphere(p, 0.4f, ~0, QueryTriggerInteraction.Ignore)) continue;
                            if (Blocked(p, subject + Vector3.up * 1.1f)) continue;
                            float score = Mathf.Abs(Vector3.Distance(p, subject) - distance) + Mathf.Abs(lane) * 0.2f;
                            if (score < bestScore) { bestScore = score; best = p; }
                        }
                    }
                }
            }
            if (bestScore == float.MaxValue) Debug.Log("SMOKE INFO: no clear street-side view of " + subject);
            return best;
        }

        static bool Blocked(Vector3 from, Vector3 to)
        {
            foreach (RaycastHit h in Physics.RaycastAll(from, to - from, Vector3.Distance(from, to), ~0, QueryTriggerInteraction.Ignore))
            {
                if (h.collider.GetComponentInParent<Pedestrian>() != null || h.collider.GetComponentInParent<PlayerController>() != null
                    || h.collider.GetComponentInParent<Officer>() != null) continue;
                return true;
            }
            return false;
        }

        /// <summary>Why an animator looks wrong (no controller or avatar, no state, arms out in a T-pose), or null.</summary>
        static string PoseProblem(Animator a)
        {
            if (a == null || a.runtimeAnimatorController == null) return "no controller";
            if (a.avatar == null || !a.avatar.isValid || !a.isHuman) return "no avatar";
            if (a.GetCurrentAnimatorStateInfo(0).fullPathHash == 0) return "no state";
            Transform l = a.GetBoneTransform(HumanBodyBones.LeftUpperArm), le = a.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            Transform r = a.GetBoneTransform(HumanBodyBones.RightUpperArm), re = a.GetBoneTransform(HumanBodyBones.RightLowerArm);
            if (l == null || le == null || r == null || re == null) return "no arm bones";
            float ld = Vector3.Dot((le.position - l.position).normalized, Vector3.down);
            float rd = Vector3.Dot((re.position - r.position).normalized, Vector3.down);
            // a T-pose holds both upper arms level and out to the sides (aiming or a guard holds them level but forward)
            Vector3 side = a.transform.right;
            float ls = Mathf.Abs(Vector3.Dot((le.position - l.position).normalized, side)), rs = Mathf.Abs(Vector3.Dot((re.position - r.position).normalized, side));
            if (ld < 0.3f && rd < 0.3f && ls > 0.8f && rs > 0.8f) return $"arms out (down {ld:F2}/{rd:F2}, sideways {ls:F2}/{rs:F2})";
            return null;
        }

        static void Place(Pedestrian p, Vector3 at, Vector3 face)
        {
            p.transform.position = at;
            Vector3 f = face - at; f.y = 0f;
            if (f.sqrMagnitude > 0.01f) p.transform.rotation = Quaternion.LookRotation(f);
            p.health = 100f;
        }

        string StateOf(Animator a)
        {
            if (a == null) return "";
            AnimatorStateInfo st = a.IsInTransition(0) ? a.GetNextAnimatorStateInfo(0) : a.GetCurrentAnimatorStateInfo(0);
            foreach (string n in new[] { "Jab", "Cross", "Hook", "HookRec", "Kick", "Stomp", "Knockdown", "Down", "HitHead", "Hit", "Locomotion", "Death", "Punch", "CrouchIdle", "CrouchWalk" })
                if (st.IsName(n)) return n;
            return "?";
        }

        float m_gapBody, m_gapHips, m_hipsLow;
        readonly System.Collections.Generic.Dictionary<string, float> m_hipsBy = new System.Collections.Generic.Dictionary<string, float>();

        /// <summary>How close the attacker's hips, chest, knees and feet come to the target's hips and chest (fists left out).</summary>
        IEnumerator SampleGap(Animator me, Animator foe, float seconds)
        {
            if (me == null || foe == null || !me.isHuman || !foe.isHuman) yield break;
            HumanBodyBones[] mine = { HumanBodyBones.Hips, HumanBodyBones.Chest, HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot };
            HumanBodyBones[] theirs = { HumanBodyBones.Hips, HumanBodyBones.Chest, HumanBodyBones.Spine };
            float end = Time.time + seconds;
            while (Time.time < end)
            {
                Transform mh = me.GetBoneTransform(HumanBodyBones.Hips), fh = foe.GetBoneTransform(HumanBodyBones.Hips);
                if (mh != null)
                {
                    float hy = mh.position.y - me.transform.position.y;
                    m_hipsLow = Mathf.Min(m_hipsLow, hy);
                    Melee mf = me.GetComponentInParent<Melee>();
                    string mv = mf != null ? mf.Current.ToString() : "?";
                    if (!m_hipsBy.TryGetValue(mv, out float was) || hy < was) m_hipsBy[mv] = hy;
                }
                if (mh != null && fh != null) m_gapHips = Mathf.Min(m_gapHips, Vector3.Distance(mh.position, fh.position));
                foreach (HumanBodyBones a in mine)
                {
                    Transform ta = me.GetBoneTransform(a);
                    if (ta == null) continue;
                    foreach (HumanBodyBones b in theirs)
                    {
                        Transform tb = foe.GetBoneTransform(b);
                        if (tb != null) m_gapBody = Mathf.Min(m_gapBody, Vector3.Distance(ta.position, tb.position));
                    }
                }
                yield return null;
            }
        }

        IEnumerator MeleeChecks(Game game, PlayerController player)
        {
            Pedestrians people = game.People;
            Wanted police = game.Heat;
            PlayerState me = game.Me;
            Lifestyle life = game.Life;
            Melee fists = player.Fists;
            Check("the player has fists (Melee)", fists != null);
            if (fists == null) yield break;
            police.DismissAll();
            me.ClearWanted();
            game.Arms.SetAmmo(null);
            life.SetStats(0f, 0f, 0f, false);
            bool wasCalm = police.calm;
            police.calm = true;

            // three people from the crowd, held still where the test puts them
            ToTrack(game, player);
            int oldTarget = people.target;
            people.target = 22;
            people.frozen = false;
            float wait = Time.time;
            while (people.All.Count < 6 && Time.time - wait < 12f) yield return null;
            yield return new WaitForSeconds(0.5f);
            people.frozen = true;
            var picked = new System.Collections.Generic.List<Pedestrian>();
            foreach (Pedestrian p in people.All) if (p != null && !p.Dead && picked.Count < 3) picked.Add(p);
            Check("people to fight", picked.Count == 3, "count=" + picked.Count);
            if (picked.Count < 3) { people.frozen = false; police.calm = wasCalm; yield break; }
            foreach (Pedestrian p in picked) p.FullDetail = true;
            Vector3 me0 = player.transform.position, fwd = Vector3.forward, right = Vector3.right;
            Pedestrian a = picked[0], b = picked[1], c = picked[2];

            // lock-on: the nearest person in front, not the one closer behind, and the body squares up to them
            Place(a, me0 + fwd * 3.2f + right * 1.0f, me0);
            Place(b, me0 + fwd * 4.5f - right * 1.5f, me0);
            Place(c, me0 - fwd * 1.8f, me0);
            yield return new WaitForSeconds(0.3f);
            GameInput.overrideAim = true;
            yield return new WaitForSeconds(0.4f);
            bool lockedNearest = fists.Target == (IMeleeTarget)a;
            float facing = Vector3.Angle(player.transform.forward, Flat(a.transform.position - player.transform.position));
            // the nearest moves away: still locked to them while in reach; release and lock again picks the new nearest
            Place(b, me0 + fwd * 2.4f, me0);
            yield return null;
            bool sticky = fists.Target == (IMeleeTarget)a;
            GameInput.overrideAim = false;
            yield return null;
            bool released = !fists.LockedOn;
            GameInput.overrideAim = true;
            yield return null; yield return null;
            bool relock = fists.Target == (IMeleeTarget)b;
            GameInput.overrideAim = false;
            yield return null;
            Check("lock-on picks the nearest person in front, holds them, lets go and re-picks", lockedNearest && sticky && released && relock && facing < 15f,
                $"first={(lockedNearest ? "nearest" : "wrong")} squared up {facing:F0} deg, held={sticky} released={released} re-picked={relock}");

            // the three-hit combo: jab, cross, hook; each next press is taken in the second half of a move
            ToTrack(game, player);
            yield return null;
            me0 = player.transform.position;
            Place(a, me0 + fwd * 1.15f, me0);
            Place(b, me0 + right * 6f, me0);
            Place(c, me0 - right * 6f, me0);
            yield return new WaitForSeconds(0.4f);
            float h0 = a.health;
            int hits0 = fists.HitsLanded;
            m_gapBody = m_gapHips = m_hipsLow = float.MaxValue;
            m_hipsBy.Clear();
            Transform hipsStand = player.Body.Anim.GetBoneTransform(HumanBodyBones.Hips);
            float standHips = hipsStand != null ? hipsStand.position.y - player.Body.Anim.transform.position.y : 0f;
            StartCoroutine(SampleGap(player.Body.Anim, a.GetComponentInChildren<Animator>(), 1.6f));
            bool jab = fists.Attack() && fists.Current == Melee.Move.Jab;
            float jabStart = Time.time;
            yield return new WaitForSeconds(0.08f);
            string jabState = StateOf(player.Body.Anim);
            bool early = !fists.Attack();             // too early: ignored
            yield return new WaitForSeconds(0.25f);  // ~0.33 s in: inside the window
            bool queued = fists.Attack();
            while (fists.Current == Melee.Move.Jab && Time.time - jabStart < 1.5f) yield return null;
            float jabTook = Time.time - jabStart;
            float crossStart = Time.time;
            bool cross = fists.Current == Melee.Move.Cross;
            float afterJab = h0 - a.health;
            yield return new WaitForSeconds(0.1f);
            string crossState = StateOf(player.Body.Anim);
            yield return new WaitForSeconds(0.45f);
            bool queued2 = fists.Attack();
            while (fists.Current == Melee.Move.Cross && Time.time - crossStart < 2f) yield return null;
            float crossTook = Time.time - crossStart;
            bool hook = fists.Current == Melee.Move.Hook;
            float hookStart = Time.time;
            yield return new WaitForSeconds(0.2f);
            string hookState = StateOf(player.Body.Anim);
            yield return new WaitForSeconds(0.35f);
            bool knocked = a.Down;
            string downState = StateOf(a.GetComponentInChildren<Animator>());
            float combo = h0 - a.health;
            Check("the combo chains jab, cross, hook on presses in the window (too early is ignored), timed like San Andreas (0.43 s, 0.77 s)",
                jab && early && queued && cross && queued2 && hook && Mathf.Abs(jabTook - 0.43f) < 0.06f && Mathf.Abs(crossTook - 0.77f) < 0.06f,
                $"jab={jab} early ignored={early} queued={queued}/{queued2} cross={cross} hook={hook} jab took {jabTook:F2}s cross took {crossTook:F2}s");
            Check("the fighters' bodies don't pass into each other during the combo (only the fists reach the target)",
                m_gapHips >= 0.6f && m_gapBody >= 0.3f, $"closest hips {m_gapHips:F2} m (want >= 0.6), closest attacker leg or body to the target trunk {m_gapBody:F2} m (want >= 0.3)");
            Check("the punches stay upright like San Andreas's (the hips drop under 15% of standing height in the combo)",
                standHips > 0.5f && m_hipsLow > standHips * 0.85f, $"hips {standHips:F2} m standing, lowest {m_hipsLow:F2} m ({(standHips > 0f ? m_hipsLow / standHips * 100f : 0f):F0}%), by move: {string.Join(" ", System.Linq.Enumerable.Select(m_hipsBy, kv => kv.Key + "=" + kv.Value.ToString("F2")))}");
            Check("the combo plays its moves on the body", jabState == "Jab" && crossState == "Cross" && (hookState == "Hook" || hookState == "HookRec"),
                $"{jabState} {crossState} {hookState}");
            Check("each hit registers its damage (9, 13.5, 22.5) and the hook knocks down", Mathf.Abs(afterJab - 9f) < 0.01f && Mathf.Abs(combo - 45f) < 0.01f
                && fists.HitsLanded == hits0 + 3 && knocked && (downState == "Knockdown" || downState == "Down"),
                $"jab={afterJab:F1} combo={combo:F1} hits={fists.HitsLanded - hits0} down={knocked} ({downState})");
            {
                // San Andreas's peds give way to where the blow came from (HIT_front/back/L/R); ours bend away from the fist
                HitReact[] hrAll = FindObjectsByType<HitReact>(FindObjectsSortMode.None);
                int hrN = 0; float hrMin = 9f;
                float hrShove = 9f;
                foreach (HitReact hr in hrAll) if (hr.Reactions > 0) { hrN++; hrMin = Mathf.Min(hrMin, hr.AwayShiftPeak); hrShove = Mathf.Min(hrShove, hr.Shoved); }
                Check("a punched body gives way away from the fist (directional hit reactions, like San Andreas)",
                    hrN > 0 && hrMin > 0.04f, $"{hrN} struck, smallest head shift away from the fist {(hrN > 0 ? hrMin : 0f):F3} m (want > 0.04)");
                Check("a blow knocks the body back a stumbling step (Euphoria-style give, GTA V)",
                    hrN > 0 && hrShove > 0.12f && hrShove < 0.6f, $"smallest push back {(hrN > 0 ? hrShove : 0f):F2} m (want 0.12-0.6)");
            }

            // too late: after the hook and a pause the next press starts over with a jab
            while (fists.Attacking) yield return null;
            yield return new WaitForSeconds(Melee.ChainGrace + 0.1f);
            Pedestrian standing = b;
            Place(standing, me0 + fwd * 1.6f + right * 0.6f, me0);
            yield return null;
            // a stomp on the one on the ground
            float hDown = a.health;
            bool stomp = fists.Attack() && fists.Current == Melee.Move.Stomp;
            yield return new WaitForSeconds(0.25f);
            string stompState = StateOf(player.Body.Anim);
            yield return new WaitForSeconds(0.4f);
            float stomped = hDown - a.health;
            Animator aa = a.GetComponentInChildren<Animator>();
            Transform hips = aa != null ? aa.GetBoneTransform(HumanBodyBones.Hips) : null;
            float lying = hips != null ? hips.position.y - a.transform.position.y : 9f;
            Check("a stomp lands on someone on the ground (25 x 1.5) while they lie there", stomp && Mathf.Abs(stomped - 37.5f) < 0.01f && a.Down && lying < 0.45f
                && stompState == "Stomp", $"stomp={stomp} ({stompState}) damage={stomped:F1} hips {lying:F2} m up");
            while (fists.Attacking) yield return null;
            yield return new WaitForSeconds(Melee.ChainGrace + 0.1f);
            Place(a, me0 - right * 6f, me0);
            yield return null;
            bool restart = fists.Attack() && fists.Current == Melee.Move.Jab && fists.ComboStep == 1;
            Check("pressing too late starts the combo over with a jab", restart, $"move={fists.Current} step={fists.ComboStep}");
            while (fists.Attacking) yield return null;

            // a kick knocks down too; people get back up after San Andreas's get-up time
            yield return new WaitForSeconds(0.5f);
            Place(c, me0 + fwd * 1.5f, me0);
            Place(standing, me0 + right * 6f, me0);
            yield return new WaitForSeconds(0.2f);
            float hc = c.health;
            bool kick = fists.Kick();
            yield return new WaitForSeconds(0.2f);
            string kickState = StateOf(player.Body.Anim);
            Transform foot = player.Body.Anim.GetBoneTransform(HumanBodyBones.RightFoot);
            float footUp = 0f, footOut = 0f;
            for (float t = 0; t < 0.3f; t += Time.deltaTime)
            {
                if (foot != null)
                {
                    footUp = Mathf.Max(footUp, foot.position.y - player.transform.position.y);
                    footOut = Mathf.Max(footOut, Vector3.Dot(foot.position - player.transform.position, player.transform.forward));
                }
                yield return null;
            }
            Check("a kick lands (20 x 1.5), knocks down, and the leg comes up and out", kick && Mathf.Abs(hc - c.health - 30f) < 0.01f && c.Down
                && kickState == "Kick" && footUp > 0.45f && footOut > 0.45f, $"kick={kick} ({kickState}) damage={hc - c.health:F1} down={c.Down} foot {footUp:F2} up {footOut:F2} out");
            float downT = Time.time;
            while (c.Down && Time.time - downT < 6f) yield return null;
            float gotUp = Time.time - downT;
            yield return new WaitForSeconds(0.6f);
            string upState = StateOf(c.GetComponentInChildren<Animator>());
            Check("someone knocked down gets back up (about 3 s on the ground, then standing again)", !c.Down && gotUp > 2.2f && gotUp < 4f && upState == "Locomotion",
                $"up after {gotUp + 0.5f:F1}s state={upState}");

            // block: locked on with jump held, a punch mostly glances off
            Place(c, me0 + fwd * 1.3f, me0);
            GameInput.overrideAim = true;
            yield return null;
            GameInput.overrideHandbrake = true;
            yield return new WaitForSeconds(0.35f);
            bool blocking = fists.Blocking && player.Body.Blocking;
            float armsUp = player.Body.Anim.GetLayerWeight(1);
            float hp = player.health;
            Melee.HurtPlayer(player, 10f);
            float blockedHurt = hp - player.health;
            GameInput.overrideHandbrake = false;
            yield return new WaitForSeconds(0.2f);
            hp = player.health;
            Melee.HurtPlayer(player, 10f);
            float openHurt = hp - player.health;
            GameInput.overrideAim = false;
            player.health = player.maxHealth;
            Check("block: locked on and holding jump, fists up, a punch does a quarter of its harm", blocking && armsUp > 0.8f && Mathf.Abs(blockedHurt - 2.5f) < 0.01f
                && Mathf.Abs(openHurt - 10f) < 0.01f, $"blocking={blocking} arms layer={armsUp:F2} blocked={blockedHurt:F1} open={openHurt:F1}");

            // the police: a punch on an officer raises the wanted level; a kick puts him down and he can't shoot
            foreach (Pedestrian p in picked) Place(p, me0 + right * (8f + picked.IndexOf(p) * 1.5f), me0);
            me.ClearWanted();
            PoliceCar car = PoliceCar.Create(me0 + right * 3.5f + fwd * 3f, Quaternion.LookRotation(Vector3.forward), null, PoliceCar.ModelNames[0]);
            yield return new WaitForSeconds(0.3f);
            Occupant cop = car != null ? car.Officer : null;
            bool copOk = cop != null;
            if (copOk)
            {
                cop.StepOut();
                yield return new WaitForSeconds(0.6f);
                Vector3 cp = cop.transform.position;
                player.Teleport(cp - Flat(cp - me0).normalized * 1.2f, Quaternion.LookRotation(Flat(cp - me0)));
                player.transform.rotation = Quaternion.LookRotation(Flat(cp - player.transform.position));
                yield return null;
                int stars0 = me.Stars;
                float ch = cop.health;
                fists.Attack();
                yield return new WaitForSeconds(0.3f);
                bool starred = me.Stars > stars0 && cop.health < ch;
                float copHurt = ch - cop.health;
                while (fists.Attacking) yield return null;
                yield return new WaitForSeconds(Melee.ChainGrace + 0.05f);
                fists.Kick();
                yield return new WaitForSeconds(0.45f);
                bool copDown = cop.Down && cop.Incapacitated;
                string copState = StateOf(cop.Anim);
                Check("hitting a cop raises your stars", starred, $"stars {stars0} -> {me.Stars}, officer took {copHurt:F1}");
                Check("a kick knocks an officer down, and down he can't shoot", copDown && (copState == "Knockdown" || copState == "Down"), $"down={cop.Down} state={copState}");
                string copPose = null;
                while (cop.Down) yield return null;
                yield return new WaitForSeconds(0.6f);
                copPose = PoseProblem(cop.Anim);
                Check("the officer gets back up, posed (no T-pose)", copPose == null && !cop.Down, copPose ?? "ok");
            }
            else Check("a police car with an officer for the fight", false);

            // the player is never left in a T-pose by any of it
            string playerPose = PoseProblem(player.Body.Anim);
            Check("the player is posed after fighting (valid state, no T-pose)", playerPose == null, playerPose ?? "ok");

            // a picture of a fight, from the street: a combo on someone in the road
            me.ClearWanted();
            police.DismissAll();
            ToTrack(game, player);
            yield return null;
            me0 = player.transform.position;
            Place(a, me0 + fwd * 1.15f, me0);
            Place(b, me0 + fwd * 2.2f + right * 1.6f, me0);
            Place(c, me0 + fwd * 3f - right * 1.4f, me0);
            Pedestrian.AllFullDetail = true;
            yield return new WaitForSeconds(0.4f);
            fists.Attack();
            yield return new WaitForSeconds(0.3f); fists.Attack();
            while (fists.Current == Melee.Move.Jab) yield return null;
            yield return new WaitForSeconds(0.5f); fists.Attack();
            while (fists.Current == Melee.Move.Cross) yield return null;
            yield return new WaitForSeconds(0.38f);
            Vector3 mid = (me0 + a.transform.position) * 0.5f;
            Vector3 eye = mid - right * 3.6f + fwd * 0.6f + Vector3.up * 1.5f;   // from the middle of the road
            if (Physics.CheckSphere(eye, 0.3f, ~0, QueryTriggerInteraction.Ignore) || Blocked(eye, mid + Vector3.up)) eye = StreetEye(mid, 1.6f, 4f);
            Snapshot("fight_hook", eye, mid + Vector3.up * 1.0f);
            yield return new WaitForSeconds(0.6f);
            fists.Attack();   // the stomp
            yield return new WaitForSeconds(0.42f);
            Snapshot("fight_stomp", eye, mid + Vector3.up * 0.6f);
            Pedestrian.AllFullDetail = false;

            while (fists.Attacking) yield return null;
            foreach (Pedestrian p in picked) if (p != null) p.FullDetail = false;
            if (car != null) Destroy(car.gameObject);
            police.calm = wasCalm;
            police.DismissAll();
            me.ClearWanted();
            people.Clear();
            people.target = oldTarget;
            ToTrack(game, player);
            yield return null;
            TrafficBack(game);
        }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        // ---------- hands ----------

        IEnumerator HandChecks(Game game, PlayerController player)
        {
            Pedestrians people = game.People;
            ToTrack(game, player);
            people.frozen = false;
            float wait = Time.time;
            while (people.All.Count < 3 && Time.time - wait < 10f) yield return null;
            people.frozen = true;
            yield return new WaitForSeconds(0.5f);
            var bodies = new System.Collections.Generic.List<(string, Animator)>();
            bodies.Add(("player", player.Body.Anim));
            int n = 0;
            foreach (Pedestrian p in people.All)
                if (p != null && !p.Dead && n < 3) { p.FullDetail = true; bodies.Add((p.Variant, p.GetComponentInChildren<Animator>())); n++; }
            PoliceCar car = PoliceCar.Create(player.transform.position + new Vector3(4f, 0.1f, 6f), Quaternion.identity, null, PoliceCar.ModelNames[0]);
            yield return new WaitForSeconds(0.3f);
            if (car != null && car.Officer != null) { car.Officer.StepOut(); bodies.Add(("officer", car.Officer.Anim)); }
            yield return new WaitForSeconds(0.5f);

            // relaxed: every hand curled a little (the bind pose has them flat and straight); the officer's gun hand grips
            string relaxed = "";
            float least = 999f;
            foreach (var (name, anim) in bodies)
            {
                float l = CharacterKit.FingerCurl(anim, true), r = CharacterKit.FingerCurl(anim, false);
                relaxed += $"{name}={l:F0}/{r:F0} ";
                least = Mathf.Min(least, Mathf.Min(l, name == "officer" ? 999f : r));
            }
            Check("fingers are not straight: a relaxed curl on the player, people and police (over 25 degrees)", bodies.Count >= 4 && least > 25f, relaxed);

            // the grip pose through the API the vehicles use
            var before = new float[bodies.Count];
            for (int i = 0; i < bodies.Count; i++) { before[i] = CharacterKit.FingerCurl(bodies[i].Item2, true); CharacterKit.SetGrip(bodies[i].Item2, CharacterKit.Hand.Both, 1f); }
            yield return new WaitForSeconds(0.3f);
            string grips = "";
            bool gripOk = true;
            for (int i = 0; i < bodies.Count; i++)
            {
                float l = CharacterKit.FingerCurl(bodies[i].Item2, true), r = CharacterKit.FingerCurl(bodies[i].Item2, false);
                grips += $"{bodies[i].Item1}={l:F0}/{r:F0} ";
                gripOk &= l > before[i] + 40f && r > 110f && CharacterKit.GetGrip(bodies[i].Item2, CharacterKit.Hand.Left) == 1f;
            }
            Snapshot("hands_grip", player.transform.position + player.transform.right * 0.55f + player.transform.forward * 0.5f + Vector3.up * 1.1f,
                player.Body.Anim.GetBoneTransform(HumanBodyBones.RightHand).position);
            for (int i = 0; i < bodies.Count; i++) CharacterKit.RelaxHands(bodies[i].Item2);
            yield return new WaitForSeconds(0.3f);
            Snapshot("hands_relaxed", player.transform.position + player.transform.right * 0.55f + player.transform.forward * 0.5f + Vector3.up * 1.1f,
                player.Body.Anim.GetBoneTransform(HumanBodyBones.RightHand).position);
            float back = CharacterKit.FingerCurl(player.Body.Anim, true);
            Check("CharacterKit.SetGrip closes both hands into a grip (and RelaxHands opens them back to the curl)", gripOk && Mathf.Abs(back - before[0]) < 8f,
                grips + $"| relaxed again {back:F0}");

            string poses = "";
            foreach (var (name, anim) in bodies) { string why = PoseProblem(anim); if (why != null) poses += $"[{name}: {why}] "; }
            Check("player, people and police are posed (valid state, no bind or T-pose)", poses == "", poses == "" ? $"{bodies.Count} bodies ok" : poses);

            foreach (Pedestrian p in people.All) if (p != null) p.FullDetail = false;
            if (car != null) Destroy(car.gameObject);
            people.Clear();
            yield return null;
            TrafficBack(game);
        }

        // ---------- a picture of a sprint, from the road ----------

        IEnumerator SprintPicture(Game game, PlayerController player)
        {
            ToTrack(game, player);
            player.RestoreBreath();
            yield return null;
            GameInput.overrideMove = new Vector2(0f, 1f);
            m_tapping = true;
            StartCoroutine(TapSprint());
            yield return new WaitForSeconds(2.2f);
            Vector3 p = player.transform.position;
            // ahead of the runner, in the next lane, at eye height
            Vector3 eye = p + Vector3.forward * 5.5f + Vector3.left * 3.2f + Vector3.up * 1.5f;
            if (Physics.CheckSphere(eye, 0.3f, ~0, QueryTriggerInteraction.Ignore) || Blocked(eye, p + Vector3.up)) eye = StreetEye(p, 1.5f, 6f);
            Snapshot("sprint", eye, p + Vector3.up * 1.0f + Vector3.forward * 0.8f);
            m_tapping = false;
            GameInput.overrideMove = Vector2.zero;
            GameInput.overrideSprint = false;
            yield return new WaitForSeconds(0.8f);
            player.RestoreBreath();
            TrafficBack(game);
        }

        // ---------- running arms ----------

        static float Corr(System.Collections.Generic.List<float> a, System.Collections.Generic.List<float> b)
        {
            int n = Mathf.Min(a.Count, b.Count);
            if (n < 3) return 0f;
            float ma = 0f, mb = 0f;
            for (int i = 0; i < n; i++) { ma += a[i]; mb += b[i]; }
            ma /= n; mb /= n;
            float c = 0f, va = 0f, vb = 0f;
            for (int i = 0; i < n; i++) { c += (a[i] - ma) * (b[i] - mb); va += (a[i] - ma) * (a[i] - ma); vb += (b[i] - mb) * (b[i] - mb); }
            return c / Mathf.Max(1e-5f, Mathf.Sqrt(va * vb));
        }

        IEnumerator ArmChecks(Game game, PlayerController player)
        {
            Animator an = player.Body != null ? player.Body.Anim : null;
            Check("the player's arms swing when running (ArmSwing)", an != null && an.GetComponent<ArmSwing>() != null);
            if (an == null || an.GetComponent<ArmSwing>() == null) yield break;
            // the trunk's lean standing still, so the run's lean is measured from the body's own posture
            ToTrack(game, player);
            yield return new WaitForSeconds(0.6f);
            float stand = 0f;
            for (int i = 0; i < 10; i++)
            {
                yield return null;
                Transform hips0 = an.GetBoneTransform(HumanBodyBones.Hips), neck0 = an.GetBoneTransform(HumanBodyBones.Neck);
                if (hips0 != null && neck0 != null) stand -= ArmSwing.Swing(neck0.position, hips0.position, Flat(player.transform.forward).normalized) / 10f;
            }
            foreach (var (name, mode, minRange) in new[] { ("jog", 0, 45f), ("sprint", 2, 60f) })
            {
                ToTrack(game, player);
                player.RestoreBreath();
                yield return new WaitForSeconds(0.3f);
                GameInput.overrideMove = new Vector2(0f, 1f);
                if (mode == 2) { m_tapping = true; StartCoroutine(TapSprint()); }
                yield return new WaitForSeconds(1.8f);
                var armL = new System.Collections.Generic.List<float>(); var armR = new System.Collections.Generic.List<float>();
                var legL = new System.Collections.Generic.List<float>(); var legR = new System.Collections.Generic.List<float>();
                float eMin = 999f, eMax = 0f, eSum = 0f, behind = 99f, lean = 0f, abMax = -99f, abSum = 0f; int n = 0, nl = 0;
                float t0 = Time.time;
                while (Time.time - t0 < 1.6f)
                {
                    yield return null;   // (end of frame never comes in batch mode) the bones still hold last frame's final pose
                    Vector3 fwd = Flat(player.transform.forward).normalized;
                    Transform hips = an.GetBoneTransform(HumanBodyBones.Hips), neck = an.GetBoneTransform(HumanBodyBones.Neck);
                    if (hips != null && neck != null) { lean += ArmSwing.Swing(neck.position, hips.position, fwd) * -1f; nl++; }
                    foreach (bool left in new[] { true, false })
                    {
                        Transform u = an.GetBoneTransform(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
                        Transform l = an.GetBoneTransform(left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
                        Transform h = an.GetBoneTransform(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
                        Transform t = an.GetBoneTransform(left ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg);
                        Transform k = an.GetBoneTransform(left ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg);
                        (left ? armL : armR).Add(ArmSwing.Swing(u.position, l.position, fwd));
                        (left ? legL : legR).Add(ArmSwing.Swing(t.position, k.position, fwd));
                        float e = Vector3.Angle(u.position - l.position, h.position - l.position);
                        eMin = Mathf.Min(eMin, e); eMax = Mathf.Max(eMax, e); eSum += e; n++;
                        float ab = ArmSwing.Abduction(u.position, l.position, Vector3.Cross(Vector3.up, fwd) * (left ? -1f : 1f));
                        abMax = Mathf.Max(abMax, ab); abSum += ab;
                        behind = Mathf.Min(behind, Vector3.Dot(h.position - u.position, fwd));
                    }
                }
                // the same run with the arm-width limit switched off: the clip's own abduction, so the check below means something
                ArmSwing.LimitAbduction = false;
                if (mode == 2) player.SetBreath(1f);   // a tapped sprint would run out of breath over the extra seconds
                yield return new WaitForSeconds(0.4f);
                float rawMax = -99f; t0 = Time.time;
                while (Time.time - t0 < 1.6f)
                {
                    if (mode == 2) player.SetBreath(1f);
                    yield return null;
                    Vector3 fwdR = Flat(player.transform.forward).normalized;
                    foreach (bool left in new[] { true, false })
                    {
                        Transform u = an.GetBoneTransform(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
                        Transform l = an.GetBoneTransform(left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
                        rawMax = Mathf.Max(rawMax, ArmSwing.Abduction(u.position, l.position, Vector3.Cross(Vector3.up, fwdR) * (left ? -1f : 1f)));
                    }
                }
                ArmSwing.LimitAbduction = true;
                yield return new WaitForSeconds(0.4f);
                Debug.Log($"SMOKE INFO: {name} arm abduction without the limit: up to {rawMax:F0} deg from the body's side (limit {ArmSwing.MaxAbduction:F0})");
                Check($"{name}: the upper arms stay close to the body, never out to the side like a T-pose (San Andreas: elbows in)",
                    abMax < ArmSwing.MaxAbduction + 6f, $"worst {abMax:F0} deg, mean {abSum / Mathf.Max(1, n):F0} deg from the body's side (want under {ArmSwing.MaxAbduction + 6f:F0}; clip alone {rawMax:F0})");
                m_tapping = false;
                GameInput.overrideSprint = false;
                GameInput.overrideMove = Vector2.zero;
                float cl = Corr(armL, legL), cr = Corr(armR, legR);
                float rangeL = Range(armL), rangeR = Range(armR), eMean = eSum / Mathf.Max(1, n);
                Check($"{name}: the arms swing opposite the legs, elbows bent near a right angle, hands passing back by the hips",
                    cl < -0.6f && cr < -0.6f && rangeL > minRange && rangeR > minRange && eMean > 75f && eMean < 105f && eMin > 60f && eMax < 125f && behind < -0.02f,
                    $"arm/leg same side corr L={cl:F2} R={cr:F2}, swing L={rangeL:F0} R={rangeR:F0} deg (want > {minRange}), elbow {eMin:F0}-{eMax:F0} mean {eMean:F0}, hand back to {behind:F2} m");
                lean = lean / Mathf.Max(1, nl);
                // (hips to neck, so the spine's own forward curve counts: about 10 degrees jogging upright)
                if (mode == 2)
                    Check("sprint: the trunk leans into the run like San Andreas (hips to neck 15-32 degrees forward)", lean > 15f && lean < 32f, $"lean {lean:F1} deg ({stand:F1} standing)");
                else
                    Check("jog: the trunk stays fairly upright (hips to neck under 15 degrees)", lean > -3f && lean < 15f, $"lean {lean:F1} deg ({stand:F1} standing)");
                yield return new WaitForSeconds(0.5f);
            }
            TrafficBack(game);
        }

        static float Range(System.Collections.Generic.List<float> v)
        {
            float a = 999f, b = -999f;
            foreach (float x in v) { a = Mathf.Min(a, x); b = Mathf.Max(b, x); }
            return v.Count > 0 ? b - a : 0f;
        }

        // ---------- motion strips (pictures for comparing each motion against Vice City) ----------

        /// <summary>A small portrait frame of the player for a motion strip, camera beside them.</summary>
        // movement and combat in use, recorded through the game camera: a sprint down a street, a fall off a roof,
        // a fist fight (front and back hit reactions), then a dive and back up in the sea
        IEnumerator VideoReel(Game game, PlayerController player)
        {
            game.Heat.DismissAll();
            game.Me.ClearWanted();
            game.Arms.SetAmmo(null);
            game.Life.SetStats(0f, 0f, 0f, false);
            bool wasCalm = game.Heat.calm;
            game.Heat.calm = true;
            Pedestrians people = game.People;
            people.target = 22;
            people.frozen = false;
            ToTrack(game, player);
            yield return new WaitForSeconds(3f);
            var rec = gameObject.AddComponent<SmokeRecorder>();
            rec.Begin();
            float clip0 = Time.time;

            // 1. sprint down the street (FOV widening and shake), the camera in close like GTA V's on-foot chase cam
            ToTrack(game, player);
            if (game.Rig != null) { game.Rig.fixedDistance = 3.4f; game.Rig.fixedHeight = 1.45f; game.Rig.pitch = 6f; }
            GameInput.overrideMove = new Vector2(0f, 1f);
            yield return new WaitForSeconds(1.0f);
            GameInput.overrideSprint = true;
            yield return new WaitForSeconds(2.5f);
            GameInput.overrideSprint = false;
            yield return new WaitForSeconds(1.2f);
            GameInput.overrideMove = Vector2.zero;
            yield return new WaitForSeconds(0.8f);
            if (game.Rig != null) { game.Rig.fixedDistance = 0f; game.Rig.fixedHeight = 0f; game.Rig.pitch = 14f; }
            Debug.Log($"SMOKE INFO: video sprint {clip0:F1}-{Time.time:F1}s");

            // 2. roof fall skipped in this short reel (shown in v2)

            // 3. a fist fight: a combo into someone in front, then punches into someone's back
            float clip2 = Time.time;
            ToTrack(game, player);
            float waitP = Time.time;
            while (people.All.Count < 3 && Time.time - waitP < 8f) yield return null;
            people.frozen = true;
            var two = new System.Collections.Generic.List<Pedestrian>();
            foreach (Pedestrian pp in people.All) if (pp != null && !pp.Dead && two.Count < 2) two.Add(pp);
            Melee fists = player.Fists;
            if (two.Count == 2 && fists != null)
            {
                Vector3 me0 = player.transform.position;
                foreach (Pedestrian pp in two) pp.FullDetail = true;
                Place(two[0], me0 + Vector3.forward * 1.15f, me0);
                Place(two[1], me0 + Vector3.right * 8f, me0);
                // side-on and close (2.6 m), so the head snapping back and the trunk folding read
                if (game.Rig != null) { game.Rig.yaw = 90f; game.Rig.pitch = 4f; game.Rig.fixedDistance = 2.6f; game.Rig.fixedHeight = 1.3f; }
                yield return new WaitForSeconds(0.6f);
                // front: jab, cross (head snaps back), then a pause and a jab again
                for (int n = 0; n < 2; n++)
                {
                    fists.Attack();
                    yield return new WaitForSeconds(0.33f);
                    fists.Attack();
                    yield return new WaitForSeconds(1.3f);
                    Place(two[0], me0 + Vector3.forward * 1.15f, me0);
                }
                // back: the second one stands with his back to us; jab, cross into his back (trunk folds forward)
                Vector3 behind = me0 + Vector3.forward * 1.15f;
                Place(two[0], me0 + Vector3.left * 8f, me0);
                Place(two[1], behind, behind + Vector3.forward * 5f);
                yield return new WaitForSeconds(0.6f);
                for (int n = 0; n < 2; n++)
                {
                    fists.Attack();
                    yield return new WaitForSeconds(0.33f);
                    fists.Attack();
                    yield return new WaitForSeconds(1.3f);
                    Place(two[1], behind, behind + Vector3.forward * 5f);
                }
                // and a finishing blow: he goes limp and falls away under physics (ragdoll)
                // pull the camera back a little first so the body stays in the picture as it drops
                if (game.Rig != null) game.Rig.fixedDistance = 3.8f;
                fists.Attack();
                yield return new WaitForSeconds(0.25f);
                two[1].Damage(500f, false);
                yield return new WaitForSeconds(1.8f);
            }
            people.frozen = false;
            if (game.Rig != null) { game.Rig.fixedDistance = 0f; game.Rig.fixedHeight = 0f; game.Rig.pitch = 14f; }
            Debug.Log($"SMOKE INFO: video fight with {two.Count} people, {clip2:F1}-{Time.time:F1}s");

            // 3b. cover: a shoulder to the wall, slide, and wrap around an outside corner; then lean out and shoot
            float clipC = Time.time;
            {
                ToTrack(game, player);
                yield return null;
                Vector3 vp = player.transform.position;
                bool vFrozen = people.frozen;
                people.frozen = true;
                foreach (Pedestrian pp in people.All)
                    if (pp != null && !pp.Dead && Vector3.Distance(pp.transform.position, vp) < 14f)
                    {
                        Vector3 away = pp.transform.position - vp; away.y = 0f;
                        if (away.sqrMagnitude < 0.01f) away = Vector3.back;
                        Place(pp, vp + away.normalized * 30f, vp);
                    }
                GameObject vBox = GameObject.CreatePrimitive(PrimitiveType.Cube);
                vBox.name = "Video Corner Cover";
                vBox.transform.position = new Vector3(vp.x + 1.0f, vp.y + 1.3f, vp.z + 2.0f);
                vBox.transform.localScale = new Vector3(2f, 2.6f, 2f);
                Physics.SyncTransforms();
                player.lookYaw = 0f;
                // three-quarter view, far enough that a street tree can't eat the shot (camera ignores thin foliage anyway)
                if (game.Rig != null) { game.Rig.yaw = 40f; game.Rig.pitch = 10f; game.Rig.fixedDistance = 4.2f; game.Rig.fixedHeight = 1.25f; }
                game.Arms.Give(Weapons.Kind.Pistol, 40);
                yield return new WaitForSeconds(0.4f);
                player.Cover.TryTake();
                yield return new WaitForSeconds(0.9f);
                GameInput.overrideMove = new Vector2(1f, 0f);
                yield return new WaitForSeconds(2.4f);
                GameInput.overrideMove = Vector2.zero;
                yield return new WaitForSeconds(0.4f);
                GameInput.overrideAim = true;
                yield return new WaitForSeconds(0.5f);
                for (int n = 0; n < 3; n++)
                {
                    game.Arms.FireAt(player.transform.position + new Vector3(6f, 1.3f, 4f));
                    yield return new WaitForSeconds(0.35f);
                }
                GameInput.overrideAim = false;
                yield return new WaitForSeconds(0.6f);
                player.Cover.Leave();
                Destroy(vBox);
                people.frozen = vFrozen;
                game.Arms.SetAmmo(null);
                if (game.Rig != null) { game.Rig.fixedDistance = 0f; game.Rig.fixedHeight = 0f; game.Rig.pitch = 14f; }
            }
            Debug.Log($"SMOKE INFO: video cover {clipC:F1}-{Time.time:F1}s");

            // 4. the player is wasted: goes limp under physics, camera on the body
            float clip3 = Time.time;
            ToTrack(game, player);
            yield return new WaitForSeconds(0.4f);
            if (game.Rig != null) { game.Rig.yaw = 90f; game.Rig.pitch = 8f; game.Rig.fixedDistance = 3.6f; game.Rig.fixedHeight = 1.2f; }
            player.LastHit = player.transform.right * 3.4f + Vector3.up * 1.0f;
            player.health = 0f;
            yield return new WaitForSeconds(3.0f);
            Debug.Log($"SMOKE INFO: video player death {clip3:F1}-{Time.time:F1}s, wasted={player.Wasted}");
            rec.End();
            if (player.Wasted) game.Respawn("Wasted");
            if (game.Rig != null) { game.Rig.fixedDistance = 0f; game.Rig.fixedHeight = 0f; game.Rig.pitch = 14f; }
            Debug.Log($"SMOKE INFO: video {rec.Frames} frames at {rec.fps} fps ({rec.Frames / (float)rec.fps:F1} s)");
            game.Heat.calm = wasCalm;
        }

        void StripShot(string motion, int i, Vector3 from, Vector3 at)
        {
            Snapshot($"motion_{motion}_{i:D2}", from, at, 480, 640);
        }

        Vector3 Side(PlayerController player, float dist, float up, float ahead)
        {
            Vector3 p = player.transform.position;
            return p + Vector3.left * dist + Vector3.up * up + Vector3.forward * ahead;
        }

        IEnumerator Strip(string motion, PlayerController player, int frames, float every, bool follow, float dist = 2.5f)
        {
            Vector3 fixedEye = Side(player, dist, 1.15f, 0.2f), fixedAt = player.transform.position + Vector3.up * 0.9f;
            for (int i = 0; i < frames; i++)
            {
                Vector3 p = player.transform.position;
                if (follow)
                {
                    StripShot(motion, i, Side(player, dist, 1.15f, 0.25f), p + Vector3.up * 0.9f);
                    // and from behind, where the game camera sits (the way Vice City is usually seen)
                    StripShot(motion + "back", i, p + Vector3.back * 3.4f + Vector3.up * 1.7f + Vector3.left * 0.4f, p + Vector3.up * 1.0f + Vector3.forward * 2f);
                }
                else StripShot(motion, i, fixedEye, fixedAt);
                yield return new WaitForSeconds(every);
            }
        }

        IEnumerator MotionStrips(Game game, PlayerController player)
        {
            game.Heat.DismissAll();
            game.Me.ClearWanted();
            game.Arms.SetAmmo(null);
            game.Life.SetStats(0f, 0f, 0f, false);

            // idle: standing still
            ToTrack(game, player);
            yield return new WaitForSeconds(1.5f);
            yield return StartCoroutine(Strip("idle", player, 8, 0.5f, false, 2.2f));

            // walk, jog, sprint: a stride cycle each, the camera keeping pace beside the body
            foreach (var (name, stick, mode, settle, every) in new[] { ("walk", 0.3f, 0, 1.5f, 0.13f), ("jog", 1f, 0, 1.5f, 0.06f), ("sprint", 1f, 2, 2.2f, 0.05f) })
            {
                ToTrack(game, player);
                player.RestoreBreath();
                yield return new WaitForSeconds(0.3f);
                GameInput.overrideMove = new Vector2(0f, stick);
                if (mode == 2) { m_tapping = true; StartCoroutine(TapSprint()); }
                yield return new WaitForSeconds(settle);
                yield return StartCoroutine(Strip(name, player, 8, every, true));
                m_tapping = false;
                GameInput.overrideSprint = false;
                GameInput.overrideMove = Vector2.zero;
                yield return new WaitForSeconds(0.6f);
            }

            // turning round at a jog: the camera holds still where the turn happens
            ToTrack(game, player);
            yield return new WaitForSeconds(0.3f);
            GameInput.overrideMove = new Vector2(0f, 1f);
            yield return new WaitForSeconds(1.6f);
            GameInput.overrideMove = new Vector2(0f, -1f);
            yield return StartCoroutine(Strip("turn", player, 8, 0.06f, false, 3.2f));
            GameInput.overrideMove = Vector2.zero;
            yield return new WaitForSeconds(0.8f);

            // stopping from a jog
            ToTrack(game, player);
            yield return new WaitForSeconds(0.3f);
            GameInput.overrideMove = new Vector2(0f, 1f);
            yield return new WaitForSeconds(1.6f);
            GameInput.overrideMove = Vector2.zero;
            yield return StartCoroutine(Strip("stop", player, 8, 0.07f, false, 3.2f));
            yield return new WaitForSeconds(0.5f);

            // fighting: the three-hit combo on someone in front
            Pedestrians people = game.People;
            bool wasCalm = game.Heat.calm;
            game.Heat.calm = true;
            ToTrack(game, player);
            int oldTarget = people.target;
            people.target = 22;
            people.frozen = false;
            float wait = Time.time;
            while (people.All.Count < 3 && Time.time - wait < 12f) yield return null;
            yield return new WaitForSeconds(0.5f);
            people.frozen = true;
            Pedestrian foe = null;
            foreach (Pedestrian q in people.All) if (q != null && !q.Dead) { foe = q; break; }
            if (foe != null && player.Fists != null)
            {
                foe.FullDetail = true;
                Vector3 me0 = player.transform.position;
                foreach (Pedestrian q in people.All) if (q != null && q != foe) Place(q, me0 + Vector3.right * 30f + Vector3.forward * Random.Range(-20f, 20f), me0);
                Place(foe, me0 + Vector3.forward * 1.15f, me0);
                yield return new WaitForSeconds(0.4f);
                Vector3 mid = me0 + Vector3.forward * 0.6f;
                // three-quarter view from behind the player's left shoulder: the punching arm, and the target's face
                Vector3 eye = mid + Vector3.left * 1.9f + Vector3.back * 1.25f + Vector3.up * 1.45f;
                Melee fists = player.Fists;
                float foeHealth = foe.health;
                Animator foeAnim = foe.GetComponentInChildren<Animator>();
                fists.Attack();
                float t0 = Time.time;
                int shot = 0;
                var log = new System.Text.StringBuilder();
                Melee.Move last = Melee.Move.None;
                int lastHits = fists.HitsLanded;
                while (Time.time - t0 < 2.7f && shot < 60)
                {
                    // press again just inside each move's window, like a player tapping the combo
                    if (fists.Current != Melee.Move.None && fists.Current != Melee.Move.Hook) fists.Attack();
                    yield return null;   // (end of frame never comes in batch mode) the bones still hold last frame's final pose
                    StripShot("fightraw", shot, eye, mid + Vector3.up * 1.0f);
                    string ev = fists.Current != last ? "start" : fists.HitsLanded != lastHits ? "hit" : "";
                    last = fists.Current; lastHits = fists.HitsLanded;
                    log.Append($"{shot}:{Time.time - t0:F2}:{fists.Current}:{StateOf(foeAnim)}:{ev} ");
                    shot++;
                    yield return new WaitForSeconds(0.045f);
                }
                Debug.Log($"SMOKE INFO: fight strip: {fists.HitsLanded} hits, foe lost {foeHealth - foe.health:F1}, down={foe.Down} | {log}");
            }
            people.frozen = false;
            people.target = oldTarget;
            game.Heat.calm = wasCalm;

            // swimming: breaststroke, then the crawl (sprint)
            Swimmer swim = player.Swim;
            if (swim != null)
            {
                float edge = CityBuilder.CitySize * 0.5f + CityBuilder.BeachWidth;
                FaceYaw(game, player, new Vector3(20f, 0.1f, -(edge - 3f)), 180f);
                yield return null;
                GameInput.overrideMove = new Vector2(0f, 1f);
                float t0 = Time.time;
                while (swim.Current != Swimmer.Mode.Surface && Time.time - t0 < 5f) yield return null;
                yield return new WaitForSeconds(3f);
                for (int i = 0; i < 8; i++)
                {
                    Vector3 p = player.transform.position;
                    StripShot("swim", i, p + new Vector3(2.0f, 1.1f, -0.5f), p + Vector3.up * 0.05f + Vector3.back * 0.3f);
                    yield return new WaitForSeconds(0.16f);
                }
                GameInput.overrideSprint = true;
                yield return new WaitForSeconds(2f);
                for (int i = 0; i < 8; i++)
                {
                    Vector3 p = player.transform.position;
                    StripShot("crawl", i, p + new Vector3(2.0f, 1.1f, -0.5f), p + Vector3.up * 0.05f + Vector3.back * 0.3f);
                    yield return new WaitForSeconds(0.1f);
                }
                GameInput.overrideSprint = false;
                // diving under, swimming about down there (steering round to the left), then coming back up
                swim.Dive();
                GameInput.overrideHandbrake = true;
                GameInput.overrideMove = new Vector2(0f, 1f);
                for (int i = 0; i < 8; i++)
                {
                    Vector3 p = player.transform.position;
                    StripShot("dive", i, p + new Vector3(2.4f, 0.4f, -0.8f), p);
                    yield return new WaitForSeconds(0.12f);
                }
                yield return new WaitForSeconds(0.6f);
                GameInput.overrideMove = new Vector2(-0.6f, 1f);
                for (int i = 0; i < 8; i++)
                {
                    Vector3 p = player.transform.position;
                    StripShot("under", i, p + Vector3.Cross(Vector3.up, player.transform.forward) * 2.6f + Vector3.up * 0.3f - player.transform.forward * 0.5f, p);
                    yield return new WaitForSeconds(0.2f);
                }
                GameInput.overrideHandbrake = false;
                GameInput.overrideMove = new Vector2(0f, 0.4f);
                {
                    // rise until close under the surface (two frames on the way), then the head breaking through,
                    // the gasp and splash ring, and back into the breaststroke, filmed from the water line
                    float rise0 = Time.time;
                    int shotN = 0;
                    float? sy = Water.Surface(player.transform.position);
                    while (swim.Current == Swimmer.Mode.Under && Time.time - rise0 < 8f)
                    {
                        Vector3 p = player.transform.position;
                        if (shotN < 2 && sy.HasValue && p.y > sy.Value - (shotN == 0 ? 2.2f : 1.2f))
                        {
                            // keep the lens clearly under the water line so the frame shows what the diver sees
                            Vector3 lens = p + Vector3.Cross(Vector3.up, player.transform.forward) * 2.6f + Vector3.up * 0.4f;
                            lens.y = Mathf.Min(lens.y, sy.Value - 0.45f);
                            StripShot("surface", shotN, lens, p + Vector3.up * 0.3f);
                            shotN++;
                        }
                        yield return null;
                    }
                    for (; shotN < 8; shotN++)
                    {
                        Vector3 p = player.transform.position;
                        float wl = sy.HasValue ? sy.Value : p.y;
                        Vector3 side = Vector3.Cross(Vector3.up, player.transform.forward) * 2.4f;
                        StripShot("surface", shotN, new Vector3(p.x, wl + 0.35f, p.z) + side + player.transform.forward * 0.6f, new Vector3(p.x, wl + 0.15f, p.z));
                        if (shotN == 4) GameInput.overrideMove = new Vector2(0f, 1f);
                        yield return new WaitForSeconds(0.16f);
                    }
                    Debug.Log($"SMOKE INFO: surfacing strip: rose for {Time.time - rise0:F1}s, surfaced {swim.Surfaced}x");
                }
                Debug.Log($"SMOKE INFO: swim strip ends mode={swim.Current} lungs={swim.Lungs:F2}");
                GameInput.overrideMove = Vector2.zero;
            }
            ToTrack(game, player);
            yield return null;
            TrafficBack(game);
        }

        // ---------- swimming ----------

        static string Layer0(Animator a)
        {
            if (a == null) return "";
            AnimatorStateInfo st = a.IsInTransition(0) ? a.GetNextAnimatorStateInfo(0) : a.GetCurrentAnimatorStateInfo(0);
            foreach (string n in new[] { "Swim", "SwimCrawl", "SwimIdle", "ClimbOut", "Down", "Talk", "Idle", "Locomotion" })
                if (st.IsName(n)) return n;
            return "?";
        }

        void FaceYaw(Game game, PlayerController player, Vector3 at, float yaw)
        {
            player.Teleport(at, Quaternion.Euler(0f, yaw, 0f));
            if (game.Rig != null) game.Rig.yaw = yaw;
            player.lookYaw = yaw;
        }

        IEnumerator SwimChecks(Game game, PlayerController player)
        {
            Swimmer swim = player.Swim;
            Check("the player can swim (Swimmer)", swim != null);
            if (swim == null) yield break;
            game.Heat.DismissAll();
            game.Me.ClearWanted();
            game.Life.SetStats(0f, 0f, 0f, false);
            player.health = player.maxHealth;
            float edge = CityBuilder.CitySize * 0.5f + CityBuilder.BeachWidth;
            var r = new float[1];

            // walk off the end of the beach into the sea (south shore, facing out)
            FaceYaw(game, player, new Vector3(20f, 0.1f, -(edge - 3f)), 180f);
            yield return null;
            GameInput.overrideMove = new Vector2(0f, 1f);
            float t0 = Time.time;
            while (swim.Current != Swimmer.Mode.Surface && Time.time - t0 < 5f) yield return null;
            bool entered = swim.Current == Swimmer.Mode.Surface && Water.IsInWater(player.transform.position + Vector3.up * 0.1f);
            yield return new WaitForSeconds(1.6f);
            yield return StartCoroutine(Pace(player, 1.0f, r));
            float breast = r[0];
            string breastState = Layer0(player.Body.Anim);
            float bodyY = player.transform.position.y;
            Check("walking into deep water: swimming breaststroke at the surface (~1.9 m/s)", entered && swim.Current == Swimmer.Mode.Surface && breastState == "Swim"
                && Mathf.Abs(breast - Swimmer.BreastSpeed) < 0.3f && Mathf.Abs(bodyY - (Water.SeaLevel - Swimmer.FloatDepth)) < 0.15f,
                $"entered={entered} state={breastState} pace={breast:F2} y={bodyY:F2}");
            Transform head = player.Body.Anim != null ? player.Body.Anim.GetBoneTransform(HumanBodyBones.Head) : null;
            Transform hips = player.Body.Anim != null ? player.Body.Anim.GetBoneTransform(HumanBodyBones.Hips) : null;
            float headUp = head != null ? head.position.y - Water.SeaLevel : -9f, hipsAt = hips != null ? hips.position.y - Water.SeaLevel : -9f;
            Check("swimming at the surface: the head and shoulders are out of the water, the back just under it", headUp > 0.05f && headUp < 0.5f && hipsAt > -0.35f && hipsAt < 0.1f,
                $"head {headUp:F2} m, hips {hipsAt:F2} m from the surface");
            {
                SwimWake wake = player.GetComponent<SwimWake>();
                int e0 = wake != null ? wake.Emitted : 0;
                yield return new WaitForSeconds(1.5f);
                int thrown = wake != null ? wake.Emitted - e0 : 0;
                Check("swimming at the surface throws up spray from the strokes and foam behind (San Andreas white water)", thrown >= 20, $"{thrown} particles in 1.5 s");
            }
            Vector3 p = player.transform.position;
            Snapshot("swim_breaststroke", p + new Vector3(3.6f, 1.1f, -2.2f), p + Vector3.up * 0.1f + Vector3.back * 0.4f);

            GameInput.overrideSprint = true;
            yield return new WaitForSeconds(1.2f);
            yield return StartCoroutine(Pace(player, 1.0f, r));
            string crawlState = Layer0(player.Body.Anim);
            Check("sprint in the water: the front crawl, faster (~3.4 m/s)", swim.Crawling && crawlState == "SwimCrawl" && Mathf.Abs(r[0] - Swimmer.CrawlSpeed) < 0.4f,
                $"crawling={swim.Crawling} state={crawlState} pace={r[0]:F2}");
            p = player.transform.position;
            Snapshot("swim_crawl", p + new Vector3(3.6f, 1.1f, -2.2f), p + Vector3.up * 0.1f + Vector3.back * 0.4f);
            GameInput.overrideSprint = false;

            // dive and swim down; the breath meter runs down, then drowning hurts; let go to come up
            GameInput.overrideMove = new Vector2(0f, 0.5f);
            swim.Dive();
            GameInput.overrideHandbrake = true;
            yield return new WaitForSeconds(2.0f);
            bool under = swim.Current == Swimmer.Mode.Under && swim.DepthUnder > 1.5f;
            float depth = swim.DepthUnder, lungsAt2 = swim.Lungs;
            p = player.transform.position;
            m_lastWhite = -1f;
            Snapshot("swim_under", p + new Vector3(3.2f, 0.6f, -1.5f), p);
            {
                Debug.Log("SMOKE INFO: see-through or glowing near the diver: " + Glowing(p, 6f));
                {
                    // a zero or NaN normal lights as NaN (blown-out white that the bloom floods): none in any mesh
                    // the game builds at run time (the sea weed had them from two-sided blades sharing vertices)
                    int nmMeshes = 0, badMeshes = 0; var nmWorst = new System.Text.StringBuilder();
                    var nmSeen = new System.Collections.Generic.HashSet<Mesh>();
                    foreach (MeshFilter nmMf in FindObjectsByType<MeshFilter>(FindObjectsSortMode.None))
                    {
                        Mesh nmMesh = nmMf.sharedMesh;
                        if (nmMesh == null || !nmMesh.isReadable || !nmSeen.Add(nmMesh)) continue;
#if UNITY_EDITOR
                        if (UnityEditor.AssetDatabase.Contains(nmMesh)) continue;   // imported models are checked by their importer
#endif
                        nmMeshes++;
                        var nmNs = new System.Collections.Generic.List<Vector3>();
                        nmMesh.GetNormals(nmNs);
                        int nmZero = 0;
                        foreach (Vector3 nmN in nmNs)
                            if (float.IsNaN(nmN.x) || float.IsNaN(nmN.y) || float.IsNaN(nmN.z) || nmN.sqrMagnitude < 0.25f) nmZero++;
                        if (nmZero > 0) { badMeshes++; if (nmWorst.Length < 300) nmWorst.Append($"{nmMf.transform.root.name}/{nmMf.name} '{nmMesh.name}' {nmZero} of {nmNs.Count}; "); }
                    }
                    Check("procedural meshes have no zero or NaN normals (they light as blown-out white)", nmMeshes > 0 && badMeshes == 0,
                        $"{nmMeshes} meshes, {badMeshes} with bad normals {nmWorst}");
                }
                {
                    // the same picture without the finishing effects (bloom etc), to tell a bloom flood from real geometry
                    float withFx = m_lastWhite;
                    PostFX fx = Camera.main != null ? Camera.main.GetComponent<PostFX>() : null;
                    if (fx != null) fx.enabled = false;
                    Snapshot("swim_under_nofx", p + new Vector3(3.2f, 0.6f, -1.5f), p);
                    if (fx != null) fx.enabled = true;
                    Debug.Log($"SMOKE INFO: under-water near-white with post effects {withFx * 100f:F1}%, without {m_lastWhite * 100f:F1}% (post effects on camera: {fx != null})");
                    m_lastWhite = withFx;
                }
#if UNITY_EDITOR
                Check("under water nothing glows blown-out white round the swimmer (San Andreas murk has no white blobs): near-white under 3% of the picture",
                    m_lastWhite >= 0f && m_lastWhite < 0.03f, $"near-white {m_lastWhite * 100f:F1}% of swim_under");
                {
                    // looking up at 45 degrees from beside him: the top of the frame is inside Snell's window
                    // (within 48.6 degrees of straight up, bright sky), the bottom is the teal mirror fading to murk
                    Vector3 luP = player.transform.position;
                    float? luS = Water.Surface(luP);
                    Vector3 luLens = luP + player.transform.right * 1.4f;
                    if (luS.HasValue) luLens.y = Mathf.Min(luLens.y, luS.Value - 1.2f);
                    Vector3 luDir = (player.transform.forward + Vector3.up).normalized;
                    Snapshot("swim_lookup", luLens, luLens + luDir * 10f);
                    Debug.Log($"SMOKE INFO: swim_lookup: top {m_lastTopLum:F2}, bottom {m_lastBottomLum:F2}, near-white {m_lastWhite * 100f:F1}%, lens {(luS.HasValue ? luS.Value - luLens.y : -1f):F1} m under");
                    Check("looking up under water shows Snell's window: bright sky overhead, the teal mirror toward the horizon, nothing blown out",
                        m_lastTopLum > 1.5f * m_lastBottomLum && m_lastTopLum > 0.3f && m_lastWhite < 0.03f,
                        $"top {m_lastTopLum:F2} vs bottom {m_lastBottomLum:F2}, near-white {m_lastWhite * 100f:F1}%");
                }
                {
                    // the first frame of surfacing: 1.8 m down, looking a little down, portrait; once a dark band ran along the top
                    Vector3 dlP = player.transform.position;
                    float? dlS = Water.Surface(dlP);
                    if (dlS.HasValue)
                    {
                        Vector3 dlLens = new Vector3(dlP.x + 2.6f, dlS.Value - 1.8f, dlP.z), dlAt = new Vector3(dlP.x, dlS.Value - 1.9f, dlP.z);
                        PostFX dlFx = Camera.main != null ? Camera.main.GetComponent<PostFX>() : null;
                        Snapshot("swim_topline", dlLens, dlAt, 480, 640);
                        float dlStrip = m_lastTopStrip;
                        bool dlAo = dlFx != null && dlFx.AoRunning;
                        Check("no dark line along the top of the picture just under the surface (contact shadows off under water)",
                            dlStrip > 0.9f && !dlAo && dlFx != null, $"top strip {dlStrip:F2} of the band below, contact shadows on={dlAo}, post fx={dlFx != null}");
                    }
                }
#endif
                UnderwaterView uv = Camera.main != null ? Camera.main.GetComponent<UnderwaterView>() : null;
                bool wasUnder = uv != null && uv.Under;
                bool restored = RenderSettings.fogColor != UnderwaterView.Tint || !RenderSettings.fog;
                SeaBed bed = SeaBed.Instance;
                Check("under water the view turns murky blue-green over a sandy sea bed with weed and rocks (San Andreas), and the haze lifts again after",
                    wasUnder && restored && bed != null && bed.Weed >= 1000 && bed.Rocks >= 100,
                    $"camera under={wasUnder}, fog restored={restored}, bed={(bed != null)} weed={(bed != null ? bed.Weed : 0)} rocks={(bed != null ? bed.Rocks : 0)}");
                SwimWake wk = player.GetComponent<SwimWake>();
                Check("no surface foam hangs round a swimmer under water", wk != null && wk.Alive == 0, $"{(wk != null ? wk.Alive : -1)} foam particles alive at {swim.DepthUnder:F1} m under");
            }
            float lungTime = swim.LungSeconds;
            Check("diving: under water, swimming down, breath running out at its rate", under && lungsAt2 < 1f - 1.5f / lungTime && lungsAt2 > 1f - 2.6f / lungTime,
                $"mode={swim.Current} depth={depth:F1} m lungs={lungsAt2:F2} of {lungTime:F0} s");
            GameInput.overrideHandbrake = false;
            GameInput.overrideMove = Vector2.zero;
            // hold the body down until the air is gone
            t0 = Time.time;
            while (swim.Lungs > 0f && Time.time - t0 < lungTime + 2f) { GameInput.overrideHandbrake = swim.DepthUnder < 2f; yield return null; }
            float hp = player.health;
            yield return new WaitForSeconds(1.0f);
            float drowned = hp - player.health;
            GameInput.overrideHandbrake = false;
            t0 = Time.time;
            while (swim.Current != Swimmer.Mode.Surface && Time.time - t0 < 6f) yield return null;
            float up = Time.time - t0;
            yield return new WaitForSeconds(1.0f);
            Check("out of breath under water hurts; letting go floats back up and the breath comes back", drowned > 5f && swim.Current == Swimmer.Mode.Surface
                && swim.Lungs > 0.15f, $"hurt {drowned:F1} in 1 s, surfaced after {up:F1}s, lungs={swim.Lungs:F2}");
            {
                Transform sfHead = player.Body != null && player.Body.Anim != null ? player.Body.Anim.GetBoneTransform(HumanBodyBones.Head) : null;
                float? sfY = Water.Surface(player.transform.position);
                float sfHeadUp = sfHead != null && sfY.HasValue ? sfHead.position.y - sfY.Value : -9f;
                SwimWake sfWake = player.GetComponent<SwimWake>();
                Check("surfacing like San Andreas: the head ends above the water, with a splash ring round it, then back to the stroke",
                    swim.Current == Swimmer.Mode.Surface && sfHeadUp > 0.05f && swim.Surfaced > 0 && sfWake != null && sfWake.Rings > 0,
                    $"head {sfHeadUp:F2} m above the surface, surfaced {swim.Surfaced}x, rings={(sfWake != null ? sfWake.Rings : -1)}");
                Check("he shakes the water off his head after surfacing", swim.ShakePeak > 12f, $"shake peak {swim.ShakePeak:F0} deg");
                {
                    GameObject sfUnder = GameObject.Find("Water Underside");
                    Check("the sea has an underside for swimmers (mirror and Snell's window)", sfUnder != null && sfUnder.GetComponent<Renderer>() != null
                        && sfUnder.GetComponent<Renderer>().enabled && sfUnder.transform.forward.y > 0.99f, sfUnder != null ? $"front faces down: {sfUnder.transform.forward.y > 0.99f}" : "missing");
                }
            }
            player.health = player.maxHealth;

            // back to the beach and climb out over the edge
            GameInput.overrideMove = new Vector2(0f, -1f);
            t0 = Time.time;
            bool sawClimb = false;
            int climbs = swim.Climbs;
            bool shot = false;
            while ((swim.Current != Swimmer.Mode.None || !sawClimb) && Time.time - t0 < 25f)
            {
                if (swim.Current == Swimmer.Mode.Climbing)
                {
                    sawClimb = true;
                    if (!shot && Time.time > 0f) { shot = true; yield return new WaitForSeconds(0.45f); Vector3 c = player.transform.position; Snapshot("swim_climb_out", c + new Vector3(3.5f, 1.2f, -4.5f), c + Vector3.up * 0.6f); }
                }
                yield return null;
            }
            GameInput.overrideMove = Vector2.zero;
            yield return new WaitForSeconds(0.6f);
            Vector3 outAt = player.transform.position;
            Check("swimming to the shore climbs out onto the beach and walks on", sawClimb && swim.Climbs == climbs + 1 && swim.Current == Swimmer.Mode.None
                && outAt.y > -0.3f && Mathf.Abs(outAt.z) < edge && Layer0(player.Body.Anim) == "Locomotion" && PoseProblem(player.Body.Anim) == null,
                $"climbed={sawClimb} mode={swim.Current} at {outAt} state={Layer0(player.Body.Anim)}");

            // the beach: people swimming out in the sea and people on the sand
            SeaSwimmers beach = SeaSwimmers.Instance;
            int swimming = 0, sand = 0, bad = 0, strolling = 0;
            string why = "";
            Vector3 swimmersAt = Vector3.zero;
            if (beach != null)
            {
                foreach (SeaSwimmers.Bather b in beach.All)
                {
                    if (b.body == null) continue;
                    string st = Layer0(b.anim);
                    if (b.swimming)
                    {
                        Transform bh = b.anim != null && b.anim.isHuman ? b.anim.GetBoneTransform(HumanBodyBones.Head) : null;
                        bool bHeadUp = bh != null && bh.position.y > Water.SeaLevel + 0.02f && bh.position.y < Water.SeaLevel + 0.6f;
                        bool ok = Water.IsInWater(b.body.position + Vector3.down * 0.05f) && Mathf.Abs(b.body.position.y - (Water.SeaLevel - Swimmer.FloatDepth + Swimmer.BodyLift(st))) < 0.2f
                            && (st == "Swim" || st == "SwimIdle") && b.anim.avatar != null && b.anim.avatar.isValid && bHeadUp;
                        if (!bHeadUp) why += $"[swimmer head {(bh != null ? bh.position.y - Water.SeaLevel : -9f):F2} off the surface]";
                        if (ok) { swimming++; swimmersAt += b.body.position; } else { bad++; why += $"[swimmer {st} y={b.body.position.y:F2}]"; }
                    }
                    else
                    {
                        string pose = b.lying ? (st == "Down" ? null : "not lying") : PoseProblem(b.anim);
                        if (b.strolling && pose == null && st != "Locomotion") pose = "not walking";
                        if (pose == null && b.body.position.y > -0.3f && !Water.IsInWater(b.body.position + Vector3.up)) { sand++; if (b.strolling) strolling++; } else { bad++; why += $"[sand {st} {pose}]"; }
                    }
                }
            }
            Check("people swim in the sea and lie, stand about or walk along the beach", swimming >= 8 && sand >= 6 && strolling >= 3 && bad == 0, $"swimming={swimming} on the sand={sand} walking={strolling} {why}");
            if (swimming > 0)
            {
                swimmersAt /= swimming;
                // the beach crowd: from the sand at the water's edge looking along the shore, swimmers on one side and
                // sunbathers and walkers on the other; then a closer look at the nearest swimmers
                float cx = 0f; int nb = 0;
                foreach (SeaSwimmers.Bather b in beach.All) if (b.body != null) { cx += b.body.position.x; nb++; }
                cx /= Mathf.Max(1, nb);
                Vector3 near = swimmersAt; float best = float.MaxValue;
                foreach (SeaSwimmers.Bather b in beach.All)
                    if (b.body != null && b.swimming && Mathf.Abs(b.body.position.z + edge) < best) { best = Mathf.Abs(b.body.position.z + edge); near = b.body.position; }
                Snapshot("beach_sand", new Vector3(cx + 30f, 1.8f, -(edge - 6f)), new Vector3(cx - 5f, 0f, -(edge - 1f)));
                Vector3 eye = new Vector3(near.x + 3.5f, 1.2f, -(edge - 1.0f));
                Snapshot("beach_swimmers", eye, new Vector3(near.x, Water.SeaLevel + 0.1f, near.z));
            }
            ToTrack(game, player);
            yield return null;
            TrafficBack(game);
        }

        // ---------- feet on slopes ----------

        IEnumerator SlopeChecks(Game game, PlayerController player)
        {
            ToTrack(game, player);
            yield return new WaitForSeconds(0.6f);
            Animator a = player.Body.Anim;
            Transform lf = a.GetBoneTransform(HumanBodyBones.LeftFoot), rf = a.GetBoneTransform(HumanBodyBones.RightFoot);
            Vector3 start = player.transform.position;
            // the ankles' height off flat ground standing still
            float ankle = Mathf.Min(lf.position.y, rf.position.y) - start.y;

            // a 14 degree ramp up the road ahead, 16 m long
            const float angle = 14f, length = 16f;
            var ramp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ramp.name = "Smoke ramp";
            ramp.transform.localScale = new Vector3(4f, 0.4f, length);
            ramp.transform.rotation = Quaternion.Euler(-angle, 0f, 0f);
            float rise = Mathf.Sin(angle * Mathf.Deg2Rad) * length * 0.5f;
            ramp.transform.position = start + new Vector3(0f, rise - 0.2f * Mathf.Cos(angle * Mathf.Deg2Rad), 2.5f + Mathf.Cos(angle * Mathf.Deg2Rad) * length * 0.5f);
            Collider rc = ramp.GetComponent<Collider>();
            yield return null;

            float worst = 0f, drop = 0f;
            string where = "";
            int samples = 0;
            IEnumerator Watch(float seconds, string label)
            {
                for (float t = 0f; t < seconds; t += Time.deltaTime)
                {
                    yield return null;
                    foreach (Transform f in new[] { lf, rf })
                    {
                        if (!rc.Raycast(new Ray(f.position + Vector3.up * 1.5f, Vector3.down), out RaycastHit hit, 4f)) continue;
                        float sink = hit.point.y + ankle * 0.75f - f.position.y;   // the sole under the surface (with a little allowance)
                        samples++;
                        if (sink > worst) { worst = sink; where = label; }
                    }
                    drop = Mathf.Min(drop, -player.GetComponentInChildren<FootIK>().HipDrop);
                }
            }
            foreach (var (label, stick) in new[] { ("walking up", 0.3f), ("jogging up", 1f) })
            {
                player.Teleport(start, Quaternion.identity);
                yield return new WaitForSeconds(0.3f);
                GameInput.overrideMove = new Vector2(0f, stick);
                yield return StartCoroutine(Watch(stick < 0.5f ? 7f : 2.6f, label));
                if (label == "walking up") { Vector3 q = player.transform.position; Snapshot("slope_walk", q + new Vector3(-3.4f, 0.9f, 1.2f), q + Vector3.up * 0.4f); }
                GameInput.overrideMove = Vector2.zero;
                yield return StartCoroutine(Watch(0.8f, label + " (stopping)"));
            }
            // and back down
            GameInput.overrideMove = new Vector2(0f, -0.3f);
            yield return StartCoroutine(Watch(5f, "walking down"));
            GameInput.overrideMove = Vector2.zero;
            yield return StartCoroutine(Watch(0.8f, "standing on the slope"));
            Destroy(ramp);
            Check("feet don't sink into a slope (14 degrees, walking and jogging up and down: soles within 5 cm of the surface)", samples > 50 && worst < 0.05f,
                $"worst {worst * 100f:F1} cm ({where}) over {samples} samples, hips lowered up to {-drop * 100f:F0} cm");
            ToTrack(game, player);
            yield return null;
            TrafficBack(game);
        }

        // ---------- walking: steps should match ground speed ----------

        GaitMeter GaitOf(PlayerController player)
        {
            Animator a = player.Body != null ? player.Body.Anim : null;
            if (a == null) return new GameObject("no body").AddComponent<GaitMeter>();
            GaitMeter m = a.GetComponent<GaitMeter>();
            if (m == null) { m = a.gameObject.AddComponent<GaitMeter>(); m.Anim = a; m.Body = player.Body.transform; }
            return m;
        }

        /// <summary>The player at a slow walk, a run and a sprint, then a pedestrian walking: foot slide and hip twist.</summary>
        static bool GaitWants(string section) => s_travRequest == null || !s_travRequest.Contains("gait.") || s_travRequest.Contains("gait." + section);

        IEnumerator GaitChecks(Game game, PlayerController player)
        {
            FaceYaw(game, player, game.City.PlayerSpawn, 0f);   // camera and look yaw too: the stick is camera-relative (trav7: the car walk left them pointing at a door)
            yield return new WaitForSeconds(0.5f);
            var results = new System.Text.StringBuilder();
            float worst = 0f, worstSide = 0f, worstYaw = 0f;
            bool sideOk = true, slideOk = true, windowOk = true;
            var windowResults = new System.Text.StringBuilder();
            foreach (var (name, stick, sprint) in new[] { ("walk", 0.3f, false), ("run", 1f, false), ("sprint", 1f, true), ("sprint tapped", 1f, true) })
            {
                // the long road, not PlayerSpawn: a sprint covers ~25 m, and ticket 133's last 1.6 s window
                // at the spawn crept to 0.37 with the body already aligned (sideways 0)
                ToTrack(game, player);
                player.RestoreBreath();
                GameInput.overrideMove = new Vector2(0f, stick);
                GameInput.overrideSprint = sprint;
                bool tapped = name == "sprint tapped";
                if (tapped) { m_tapping = true; StartCoroutine(TapSprint()); yield return new WaitForSeconds(1.2f); }
                yield return new WaitForSeconds(0.6f);
                GaitOf(player).Restart();
                Vector3 p0 = player.transform.position;
                float t0 = Time.time;
                // where the stick points against where the body faces, and what stands on the straight line ahead (trav7's
                // sprint slid because the stick pointed away from the body; this makes any repeat visible)
                {
                    Vector3 stickDir = Quaternion.Euler(0f, player.lookYaw, 0f) * Vector3.forward;
                    float turnNeeded = Vector3.Angle(player.transform.forward, stickDir);
                    string ahead = "clear";
                    if (Physics.SphereCast(p0 + Vector3.up * 0.9f, 0.3f, stickDir, out RaycastHit ah, 40f, ~0, QueryTriggerInteraction.Ignore))
                        ahead = $"{ah.collider.name} at {ah.distance:F1} m";
                    Debug.Log($"SMOKE INFO: gait player {name} start: look yaw {player.lookYaw:F0}, rig yaw {(game.Rig != null ? game.Rig.yaw : 0f):F0}, body turn needed {turnNeeded:F0} deg; ahead on the stick line: {ahead}");
                }
                // a run and a sprint are measured over twice the footfalls (3.2 s); a tapped sprint (very short stance)
                // is held until a planted-foot sample lands, up to 6.4 s. The limits are unchanged.
                float hold = name == "sprint tapped" ? 6.4f : name == "run" || name == "sprint" ? 3.2f : 1.6f;
                // Tapping drains breath about twice as fast as holding: from full it ran out ~2.7 s into the 6.4 s hold
                // (ticket 99), so the worst window (0.70 @ 3.6 s) was the winded stop and the walk-off, not the sprint;
                // the "tapped" clip speed (3.51 m/s per 1x) came from those few planted samples. Keep the breath topped up
                // so the whole window is tapped sprinting; the winded stop is measured on its own below (info).
                bool wentTired = false; float shownSum = 0f; int shownN = 0;
                for (float th = 0f; th < hold; th += Time.deltaTime)
                {
                    if (tapped) player.SetBreath(1f);
                    wentTired |= player.Tired;
                    if (player.Body != null) { shownSum += player.Body.Speed; shownN++; }
                    yield return null;
                }
                if (tapped) Debug.Log($"SMOKE INFO: gait tapped sprint held tapping for {hold:F1} s: went tired={wentTired}, mean shown speed={(shownN > 0 ? shownSum / shownN : 0f):F2} m/s, burst={player.Burst:F2}");
                float pace = Vector3.Distance(p0, player.transform.position) / Mathf.Max(0.1f, Time.time - t0);
                m_tapping = false;
                Debug.Log($"SMOKE INFO: gait player {name} covered {Vector3.Distance(p0, player.transform.position):F1} m in {Time.time - t0:F1} s (mean {pace:F2} m/s); body turned {Vector3.Angle(Quaternion.Euler(0f, player.lookYaw, 0f) * Vector3.forward, player.transform.forward):F0} deg off the stick at the end");
                // a planted foot may roll a little sideways: under 0.25 m/s, or 8% of the pace at a sprint
                float worstWin = GaitOf(player).MeasureWorstWindow(1.6f, 0.4f, out float avgSlide, out int nWin, out float winAt, out string perWin);
                Debug.Log($"SMOKE INFO: gait player {name} windows (start s=slide): {perWin}");
                float slide = GaitOf(player).Measure(out string detail, out float side, out float yaw);
                Debug.Log($"SMOKE INFO: gait player {name}: slide={slide:F2} | {detail}");
                results.Append($"{name}={slide:F2} ");
                // walk and run are measured over plenty of footfalls: held to 10%; sprint (few footfalls) to 25%
                float limit = name.StartsWith("sprint") ? 0.25f : 0.10f;
                slideOk &= slide >= 0f && slide < limit;
                // and no single 1.6 s window may skate more than the limit either (an average can hide a bad stride)
                windowOk &= worstWin >= 0f && worstWin < limit;
                windowResults.Append($"{name}={worstWin:F2}@{winAt:F1}s/{nWin} ");
                worst = slide < 0f ? 9f : Mathf.Max(worst, slide);
                // a sprinting foot is down for only ~11% of the window, too little to read sideways drift reliably
                // (it reads 0.4 to 1.8 m/s run to run), so sideways drift is judged at walk and run
                if (!name.StartsWith("sprint"))
                {
                    sideOk &= Mathf.Abs(side) < Mathf.Max(0.25f, 0.08f * pace);
                    worstSide = Mathf.Max(worstSide, Mathf.Abs(side));
                } worstYaw = Mathf.Max(worstYaw, Mathf.Abs(yaw));
            }
            GameInput.overrideMove = Vector2.zero;
            GameInput.overrideSprint = false;
            // info only: running out of breath mid tapped sprint (the stop and the walk-off), measured on its own
            {
                FaceYaw(game, player, game.City.PlayerSpawn, 0f);
                player.RestoreBreath();
                GameInput.overrideMove = new Vector2(0f, 1f);
                m_tapping = true; StartCoroutine(TapSprint());
                yield return new WaitForSeconds(1.2f);
                player.SetBreath(0.05f);
                float tw = 0f;
                while (!player.Tired && tw < 3f) { tw += Time.deltaTime; yield return null; }
                m_tapping = false;
                GaitOf(player).Restart();
                yield return new WaitForSeconds(3.2f);
                float ws = GaitOf(player).MeasureWorstWindow(1.6f, 0.4f, out float wAvg, out int wN, out float wAt, out string wPer);
                GaitOf(player).Measure(out string wd, out _, out _);
                Debug.Log($"SMOKE INFO: gait winded stop from a tapped sprint (tired={player.Tired} after {tw:F1} s): average={wAvg:F2} worst={ws:F2}@{wAt:F1}s/{wN} | {wPer} | {wd}");
                GameInput.overrideMove = Vector2.zero;
                yield return new WaitForSeconds(0.5f);
                player.RestoreBreath();
            }
            // diagnosis (info only): the same walk and run with the foot IK off, and where the ground under the run is uneven
            {
                FootIK fik = player.Body != null && player.Body.Anim != null ? player.Body.Anim.GetComponent<FootIK>() : null;
                if (fik != null) fik.enabled = false;
                foreach (var (dn, dstick) in new[] { ("walk", 0.3f), ("run", 1f) })
                {
                    FaceYaw(game, player, game.City.PlayerSpawn, 0f);
                    GameInput.overrideMove = new Vector2(0f, dstick);
                    yield return new WaitForSeconds(0.6f);
                    GaitOf(player).Restart();
                    float hmin = 99f, hmax = -99f;
                    float tEnd = Time.time + 1.6f;
                    while (Time.time < tEnd)
                    {
                        if (Physics.Raycast(player.transform.position + Vector3.up, Vector3.down, out RaycastHit gh, 3f)) { hmin = Mathf.Min(hmin, gh.point.y); hmax = Mathf.Max(hmax, gh.point.y); }
                        yield return null;
                    }
                    GaitOf(player).Measure(out string dd, out float dside, out float dyaw);
                    Debug.Log($"SMOKE INFO: gait diag {dn} with foot IK off: {dd} | ground under the path {hmin:F3}..{hmax:F3}");
                }
                GameInput.overrideMove = Vector2.zero;
                if (fik != null) fik.enabled = true;
            }
            Check("player steps match ground speed (planted foot slide under 10% at walk and run, 25% at sprint)", slideOk, results.ToString());
            Check("player steps match ground speed in every 1.6 s window, not just on average (worst window under 10% walk and run, 25% sprint)", windowOk, windowResults.ToString());
            Check("player runs facing the way it moves (hips within 10 degrees, no sideways foot drift at walk and run)", worstYaw < 10f && sideOk,
                $"hips={worstYaw:F0} deg sideways={worstSide:F2} m/s");

            // Players sprint wherever they spawn. The measures above use the long road so a clear stride can
            // be judged; this check keeps the same 0.25 bar at PlayerSpawn, default facing (+z), so a kerb or
            // shop in the first 25 m cannot be hidden. Ticket 133: last 1.6 s window crept to 0.37 with the
            // body already aligned — the spawn park's north shop kerb is at z ≈ 16.6 m, facades at z ≈ 20 m.
            if (GaitWants("spawnSprint"))
            {
                FaceYaw(game, player, game.City.PlayerSpawn, 0f);
                player.RestoreBreath();
                GameInput.overrideMove = Vector2.zero;
                GameInput.overrideSprint = false;
                yield return new WaitForSeconds(0.5f);
                Vector3 p0 = player.transform.position;
                Vector3 fwd = Flat(player.transform.forward); if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward; fwd.Normalize();
                string ahead = "clear";
                if (Physics.SphereCast(p0 + Vector3.up * 0.9f, 0.3f, fwd, out RaycastHit ah, 40f, ~0, QueryTriggerInteraction.Ignore))
                    ahead = $"{ah.collider.name} at {ah.distance:F1} m, hit y={ah.point.y:F2}";
                Debug.Log($"SMOKE INFO: gait spawnSprint start: spawn {p0}, facing {fwd}, ahead {ahead}");
                GameInput.overrideMove = new Vector2(0f, 1f);
                GameInput.overrideSprint = true;
                yield return new WaitForSeconds(0.6f);
                GaitOf(player).Restart();
                float t0 = Time.time; Vector3 p1 = player.transform.position;
                string firstHit = "none"; float hitAt = -1f; float yMin = 99f, yMax = -99f;
                while (Time.time - t0 < 3.2f)
                {
                    Vector3 now = player.transform.position;
                    if (now.y < yMin) yMin = now.y; if (now.y > yMax) yMax = now.y;
                    if (firstHit == "none" && Physics.SphereCast(now + Vector3.up * 0.9f, 0.3f, fwd, out RaycastHit hit, 0.8f, ~0, QueryTriggerInteraction.Ignore)
                        && hit.collider != null && !hit.collider.isTrigger)
                    {
                        firstHit = $"{hit.collider.name} at {Vector3.Dot(hit.point - p0, fwd):F1} m, hit y={hit.point.y:F2}";
                        hitAt = Time.time - t0;
                    }
                    yield return null;
                }
                Vector3 p2 = player.transform.position;
                float covered = Vector3.Distance(new Vector3(p1.x, 0f, p1.z), new Vector3(p2.x, 0f, p2.z));
                float worstWin = GaitOf(player).MeasureWorstWindow(1.6f, 0.4f, out _, out int nWin, out float winAt, out string perWin);
                float slide = GaitOf(player).Measure(out string detail, out _, out _);
                Debug.Log($"SMOKE INFO: gait spawnSprint: covered {covered:F1} m in 3.2 s, y {yMin:F2}..{yMax:F2}, first solid {firstHit} (t={(hitAt < 0f ? -1f : hitAt):F2} s), slide={slide:F2} window={worstWin:F2}@{winAt:F1}s/{nWin} | {perWin} | {ahead} | {detail}");
                Check("Sprint: from PlayerSpawn facing the default way, planted-foot slide stays under 25% (including every 1.6 s window)",
                    slide >= 0f && slide < 0.25f && worstWin >= 0f && worstWin < 0.25f,
                    $"slide={slide:F2} window={worstWin:F2}@{winAt:F1}s; covered {covered:F1} m; ahead {ahead}; first solid {firstHit}");
                GameInput.overrideMove = Vector2.zero;
                GameInput.overrideSprint = false;
                yield return new WaitForSeconds(0.3f);
            }

            // a step-up must not pop onto a low wall or a car, or snap up while standing still
            if (GaitWants("steplimit"))
            {
                ToTrack(game, player);
                player.RestoreBreath();
                GameInput.overrideMove = Vector2.zero;
                GameInput.overrideSprint = false;
                yield return new WaitForSeconds(0.4f);
                Vector3 p0 = player.transform.position;
                Vector3 fwd = Flat(player.transform.forward); if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward; fwd.Normalize();
                GameObject lip = TravWall(p0 + fwd * 0.7f, p0.y, 0.12f, 4f, 0.25f);
                yield return null;
                float stillY = p0.y, stillFwd = 0f;
                for (float t = 0f; t < 1.0f; t += Time.deltaTime)
                {
                    GameInput.overrideMove = Vector2.zero;
                    stillY = Mathf.Max(stillY, player.transform.position.y);
                    stillFwd = Mathf.Max(stillFwd, Vector3.Dot(player.transform.position - p0, fwd));
                    yield return null;
                }
                Object.Destroy(lip);
                float stillRise = stillY - p0.y;
                bool stood = stillRise < 0.08f && stillFwd < 0.35f;
                Debug.Log($"SMOKE INFO: gait steplimit standing by a 0.12 m kerb: y rose {stillRise:F2} m, forward {stillFwd:F2} m");

                ToTrack(game, player);
                player.RestoreBreath();
                yield return new WaitForSeconds(0.3f);
                p0 = player.transform.position;
                fwd = Flat(player.transform.forward); if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward; fwd.Normalize();
                const float ledgeH = 0.5f, ledgeAt = 4f;
                GameObject ledge = TravWall(p0 + fwd * ledgeAt, p0.y, ledgeH, 6f, 0.4f);
                yield return null;
                GameInput.overrideMove = new Vector2(0f, 1f);
                GameInput.overrideSprint = true;
                float yMax = p0.y, farthest = 0f;
                for (float t = 0f; t < 2.2f; t += Time.deltaTime)
                {
                    yMax = Mathf.Max(yMax, player.transform.position.y);
                    farthest = Mathf.Max(farthest, Vector3.Dot(player.transform.position - p0, fwd));
                    yield return null;
                }
                GameInput.overrideMove = Vector2.zero;
                GameInput.overrideSprint = false;
                float ledgeRise = yMax - p0.y;
                bool blocked = ledgeRise < ledgeH * 0.6f && farthest < ledgeAt + 0.35f;
                Debug.Log($"SMOKE INFO: gait steplimit 0.5 m ledge: y rose {ledgeRise:F2} m (ledge {ledgeH:F2}), farthest {farthest:F2} m of {ledgeAt:F1}");
                Object.Destroy(ledge);
                Check("Walk: a 0.5 m ledge still blocks, and a kerb is not climbed while standing still",
                    stood && blocked,
                    $"standing: y rose {stillRise:F2} m, forward {stillFwd:F2} m; 0.5 m ledge: y rose {ledgeRise:F2} m, farthest {farthest:F2} m");
                TravReset();
                ToTrack(game, player);
                yield return new WaitForSeconds(0.3f);
            }

            // a sprint that starts with the stick well off facing: San Andreas turns into the new heading in an arc
            if (GaitWants("sprintturn"))
            {
                var turnDetail = new System.Text.StringBuilder();
                bool turnFaceOk = true, turnSlideOk = true, turnKeepOk = true;
                float floor = CharacterKit.SprintClipSpeed * PlayerController.SharpTurnKeep;
                foreach (float offDeg in new[] { 90f, 160f })
                {
                    ToTrack(game, player);
                    player.RestoreBreath();
                    GameInput.overrideMove = Vector2.zero;
                    GameInput.overrideSprint = false;
                    // body faces off the road, stick (look yaw 0) points down the long straight so the sprint after the
                    // turn has a clear run, not a shop front a few metres to the side
                    player.Teleport(player.transform.position, Quaternion.Euler(0f, offDeg, 0f));
                    player.lookYaw = 0f;
                    if (game.Rig != null) game.Rig.yaw = 0f;
                    yield return new WaitForSeconds(0.4f);
                    Vector3 stickDir = Vector3.forward;
                    float startedOff = Vector3.Angle(Flat(player.transform.forward), stickDir);
                    GaitOf(player).Restart();
                    GameInput.overrideMove = new Vector2(0f, 1f);
                    GameInput.overrideSprint = true;
                    float t0 = Time.time, facedAt = -1f, below = 0f, minSp = 99f;
                    while (Time.time - t0 < 3.2f)
                    {
                        float ang = Vector3.Angle(Flat(player.transform.forward), stickDir);
                        if (facedAt < 0f && ang <= 20f) facedAt = Time.time - t0;
                        float sp = player.GroundSpeed;
                        if (sp < minSp) minSp = sp;
                        if (sp < floor) below += Time.deltaTime;
                        yield return null;
                    }
                    float worstWin = GaitOf(player).MeasureWorstWindow(1.6f, 0.4f, out _, out int nWin, out float winAt, out string perWin);
                    float slide = GaitOf(player).Measure(out string detail, out _, out _);
                    bool faced = facedAt >= 0f && facedAt <= 0.6f;
                    bool slides = slide >= 0f && slide < 0.25f && worstWin >= 0f && worstWin < 0.25f;
                    bool kept = offDeg != 90f || below <= 0.3f;
                    turnFaceOk &= faced;
                    turnSlideOk &= slides;
                    turnKeepOk &= kept;
                    Debug.Log($"SMOKE INFO: gait sprintturn {offDeg:F0} deg: started {startedOff:F0} deg off, faced the stick at {(facedAt < 0f ? -1f : facedAt):F2} s, below {floor:F2} m/s for {below:F2} s (min {minSp:F2}), slide={slide:F2} window={worstWin:F2}@{winAt:F1}s/{nWin} | {perWin} | {detail}");
                    turnDetail.Append($"[{offDeg:F0} deg: started {startedOff:F0} off, faced at {(facedAt < 0f ? -1f : facedAt):F2} s, below {below:F2} s, slide={slide:F2}, window={worstWin:F2}] ");
                    GameInput.overrideMove = Vector2.zero;
                    GameInput.overrideSprint = false;
                    yield return new WaitForSeconds(0.3f);
                }
                // a 90° cut mid-sprint, already up to speed: keep the arc (not a plant). Short window so a sideways
                // run off the lane is measured before a facade, not for 3 s into a wall.
                {
                    ToTrack(game, player);
                    player.RestoreBreath();
                    GameInput.overrideMove = new Vector2(0f, 1f);
                    GameInput.overrideSprint = true;
                    yield return new WaitForSeconds(1.2f);
                    GaitOf(player).Restart();
                    float pre = player.GroundSpeed;
                    player.lookYaw = 90f;
                    if (game.Rig != null) game.Rig.yaw = 90f;
                    Vector3 stickDir = Quaternion.Euler(0f, 90f, 0f) * Vector3.forward;
                    float t0 = Time.time, facedAt = -1f, below = 0f, minSp = 99f;
                    while (Time.time - t0 < 1.0f)
                    {
                        float ang = Vector3.Angle(Flat(player.transform.forward), stickDir);
                        if (facedAt < 0f && ang <= 20f) facedAt = Time.time - t0;
                        float sp = player.GroundSpeed;
                        if (sp < minSp) minSp = sp;
                        if (sp < floor) below += Time.deltaTime;
                        yield return null;
                    }
                    float slide = GaitOf(player).Measure(out string detail, out _, out _);
                    bool faced = facedAt >= 0f && facedAt <= 0.6f;
                    bool slides = slide >= 0f && slide < 0.25f;
                    bool kept = below <= 0.3f;
                    turnFaceOk &= faced;
                    turnSlideOk &= slides;
                    turnKeepOk &= kept;
                    Debug.Log($"SMOKE INFO: gait sprintturn mid-sprint 90 deg: pre {pre:F2} m/s, faced the stick at {(facedAt < 0f ? -1f : facedAt):F2} s, below {floor:F2} m/s for {below:F2} s (min {minSp:F2}), slide={slide:F2} | {detail}");
                    turnDetail.Append($"[mid-sprint 90: pre {pre:F2}, faced at {(facedAt < 0f ? -1f : facedAt):F2} s, below {below:F2} s, slide={slide:F2}] ");
                    GameInput.overrideMove = Vector2.zero;
                    GameInput.overrideSprint = false;
                    yield return new WaitForSeconds(0.3f);
                }
                Check("Sprint: starting with the stick 90 or 160 degrees off facing, the body turns to the stick within 0.6 s (within 20 deg) and planted-foot slide stays under 25%; at 90° a sprinting cut keeps at least 40% of sprint speed except for 0.3 s",
                    turnFaceOk && turnSlideOk && turnKeepOk, turnDetail.ToString());
                ToTrack(game, player);
                yield return new WaitForSeconds(0.2f);
            }

            // a pedestrian walking a pavement
            Pedestrians people = game.People;
            bool wasFrozen = people.frozen;
            people.frozen = false;
            yield return new WaitForSeconds(2.5f);
            // the three nearest walkers (different builds and heights), measured together
            var walkers = new System.Collections.Generic.List<Pedestrian>();
            foreach (Pedestrian p in people.All)
                if (p != null && !p.Dead && p.state == Pedestrian.State.Walk && !p.Jogger) walkers.Add(p);
            walkers.Sort((x, y) => Vector3.Distance(x.transform.position, player.transform.position).CompareTo(Vector3.Distance(y.transform.position, player.transform.position)));
            if (walkers.Count > 3) walkers.RemoveRange(3, walkers.Count - 3);
            var meters = new System.Collections.Generic.List<GaitMeter>();
            foreach (Pedestrian w in walkers)
            {
                GaitMeter m = w.gameObject.AddComponent<GaitMeter>();
                m.Anim = w.GetComponentInChildren<Animator>(); m.Body = w.transform;
                meters.Add(m);
                w.FullDetail = true;   // full animation, always posed (no camera draws in a headless run)
                w.HoldPace = true;
            }
            yield return new WaitForSeconds(2.5f);
            float pedWorst = walkers.Count > 0 ? 0f : -1f;
            string pedSlides = "";
            for (int i = 0; i < walkers.Count; i++)
            {
                Pedestrian w = walkers[i];
                string pedDetail = "";
                float slide = w != null ? meters[i].Measure(out pedDetail, out _, out _) : -1f;
                Debug.Log($"SMOKE INFO: gait pedestrian walk ({(w != null ? w.Variant : "gone")}, stride factor {(w != null ? w.StrideFactor : 0f):F2}, leg ratio {(w != null ? w.LegRatio : 0f):F2}): slide={slide:F2} | {(w != null ? pedDetail : "")}");
                pedWorst = slide < 0f ? 9f : Mathf.Max(pedWorst, slide);
                pedSlides += $"{(w != null ? w.Variant : "gone")}={slide:F2} ";
                if (w != null) { w.HoldPace = false; w.FullDetail = false; Destroy(meters[i]); }
            }
            Check("pedestrians' steps match their walking speed, tall or short (planted foot slide under 10%)", pedWorst >= 0f && pedWorst < 0.10f, pedSlides);
            people.frozen = wasFrozen;
            if (wasFrozen) people.Clear();
        }

        // ---------- speed with people on screen (information, not a pass or fail) ----------

        IEnumerator CrowdSpeed(Game game, PlayerController player)
        {
            Pedestrians people = game.People;
            FaceYaw(game, player, game.City.PlayerSpawn, 0f);
            var cops = new System.Collections.Generic.List<PoliceCar>();
            for (int i = 0; i < 4; i++)
            {
                Vector3 at = game.City.PlayerSpawn + new Vector3(-9f + i * 6f, 0.1f, 9f);
                cops.Add(PoliceCar.Create(at, Quaternion.LookRotation(Vector3.right), null, PoliceCar.ModelNames[i % PoliceCar.ModelNames.Length]));
            }
            int oldTarget = people.target;
            people.frozen = false;
            yield return new WaitForSeconds(5f);
            int frames = Time.frameCount;
            float t0 = Time.realtimeSinceStartup;
            yield return new WaitForSeconds(3f);
            float fps = (Time.frameCount - frames) / Mathf.Max(0.01f, Time.realtimeSinceStartup - t0);
            Debug.Log($"SMOKE INFO: frames per second with {people.All.Count} people and {cops.Count} police cars={fps:F0} at {Screen.width}x{Screen.height}");
            people.frozen = true;
            people.Clear();
            people.target = oldTarget;
            foreach (PoliceCar c in cops)
                if (c != null) Destroy(c.gameObject);
            yield return null;
        }

        // ---------- contact shadows ----------

        /// <summary>
        /// The picture effects run when the camera draws a frame. A headless run has no Game view, so
        /// nothing draws the camera on its own: the test draws it into a texture itself, which runs the
        /// same effect code. Drawing the contact-shadow layer alone then proves the shadows are real:
        /// open ground stays light, corners where things meet come out darker.
        /// </summary>
        IEnumerator ContactShadowCheck()
        {
            PostFX fx = PostFX.Instance;
            Camera cam = fx != null ? fx.GetComponent<Camera>() : null;
            if (fx == null || cam == null || !fx.Active)
            {
                Check("contact shadows running", false, "no picture effects on the camera");
                yield break;
            }

            yield return null;
            int framesBefore = fx.AoFrames;
            var rt = new RenderTexture(320, 180, 24, RenderTextureFormat.ARGB32) { name = "Smoke Contact Shadows" };
            var readBack = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
            RenderTexture oldTarget = cam.targetTexture, oldActive = RenderTexture.active;
            bool oldOnly = fx.showOnlyAo;
            fx.showOnlyAo = true;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            readBack.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            readBack.Apply();
            cam.targetTexture = oldTarget;
            RenderTexture.active = oldActive;
            fx.showOnlyAo = oldOnly;

            int shaded = 0, light = 0;
            Color32[] pixels = readBack.GetPixels32();
            foreach (Color32 c in pixels)
            {
                if (c.r < 215) shaded++;
                if (c.r > 240) light++;
            }
            float shadedShare = shaded / (float)pixels.Length, lightShare = light / (float)pixels.Length;
            Destroy(readBack);
            rt.Release();
            Destroy(rt);

            bool ran = fx.AoRunning && fx.AoFrames > framesBefore;
            Check("contact shadows running", ran && shadedShare > 0.005f && lightShare > 0.2f,
                $"frames={fx.AoFrames - framesBefore} shaded={shadedShare:P1} light={lightShare:P1}");
        }

        // ---------- per-player state: money, wanted level, the authority API and saving ----------

        IEnumerator PlayerStateChecks(Game game, PlayerController player)
        {
            PlayerState me = game.Me;
            Wanted police = game.Heat;
            police.DismissAll();
            me.ClearWanted();
            player.Teleport(game.City.PlayerSpawn, Quaternion.identity);
            yield return null;
            Check("the local player has a state", me != null && PlayerState.Local == me && PlayerState.Of(player) == me
                && PlayerState.All.Count == 1 && PlayerState.All[0] == me, "players=" + PlayerState.All.Count);

            // a second player, the way a client's character will sit on the host
            var otherObject = new GameObject("Smoke Player 2");
            otherObject.transform.position = Traffic.Node(6, 5) + Vector3.up * 0.3f;
            PlayerState two = otherObject.AddComponent<PlayerState>();
            two.playerId = 1;
            int changes = 0;
            two.Changed += s => changes++;
            Check("a second player starts fresh", PlayerState.All.Count == 2 && two.Money == PlayerState.StartingMoney && two.Stars == 0
                && PlayerState.Local == me);

            int mine = me.Money, myBusts = me.TimesBusted;
            bool spentAll = two.TrySpend(two.Money);
            Check("a broke player cannot spend", spentAll && two.Money == 0 && !two.TrySpend(1) && !two.TrySpend(-5) && two.Money == 0,
                "money=" + two.Money);
            Check("earning adds money, refuses negatives and stops at the cap", two.Earn(250) && two.Money == 250 && !two.Earn(-100) && two.Money == 250
                && two.Earn(int.MaxValue) && two.Money == PlayerState.MaxMoney && changes == 3, $"money={two.Money} changes={changes}");

            two.ResetToNew();
            bool first = two.AddHeat("Smoke robbery", 2), repeat = two.AddHeat("Smoke robbery", 2), other = two.AddHeat("Smoke arson", 4);
            Check("a crime raises stars (to five at most), repeats are throttled, heat is full", first && !repeat && other && two.Stars == 5
                && two.Heat == 1f && two.CrimesCommitted == 2, $"stars={two.Stars} heat={two.Heat:F2}");
            Check("two players stay independent", me.Money == mine && me.Stars == 0 && two.Money == PlayerState.StartingMoney
                && me.Earn(10) && me.Money == mine + 10 && two.Money == PlayerState.StartingMoney && me.TrySpend(10) && me.Money == mine);

            // stars fade out of police sight: 10 seconds plus 4 a star, one star at a time
            two.SetStars(2);
            bool held = !two.TickWanted(17.9f, false) && two.Stars == 2 && two.Heat < 0.02f;
            bool reset = !two.TickWanted(1f, true) && two.Heat == 1f && two.Unseen == 0f;
            two.TickWanted(17.9f, false);
            bool faded = two.TickWanted(0.2f, false) && two.Stars == 1 && two.Heat == 1f;
            Check("stars fade out of sight one at a time, and being seen resets the heat", held && reset && faded, $"stars={two.Stars}");

            // busted: $150 a star, never more than the player has, the local player untouched
            Vector3 myPosition = player.transform.position;
            two.Restore(1000, 3, 1f, 0);
            int fine = police.Bust(two);
            Check("busted: $150 a star, wanted level cleared, bust counted", fine == 450 && two.Money == 550 && two.Stars == 0 && two.TimesBusted == 1,
                $"fine={fine} money={two.Money}");
            two.Restore(100, 4, 1f, 1);
            int brokeFine = police.Bust(two);
            two.Restore(1000, 0, 1f, 2);
            int noStarFine = police.Bust(two);
            Check("a bust never takes more than the player has, and costs at least one star", brokeFine == 100 && noStarFine == 150 && two.TimesBusted == 3,
                $"broke={brokeFine} none={noStarFine}");
            Check("busting one player leaves the other alone", me.Money == mine && me.TimesBusted == myBusts
                && Vector3.Distance(player.transform.position, myPosition) < 0.5f);

            // the police go after the wanted player, not whoever is nearest
            two.ResetToNew();
            two.SetStars(2);
            PoliceCar idle = PoliceCar.Create(Traffic.Node(6, 5) + new Vector3(0f, 0.1f, -40f), Quaternion.identity);
            police.Cops.Add(idle);
            yield return null;
            yield return null;
            Check("an idle police car takes up a wanted player close by", idle.Target == two, "target=" + (idle.Target != null ? idle.Target.name : "none"));
            police.Cops.Remove(idle);
            Destroy(idle.gameObject);

            PoliceCar offDuty = PoliceCar.Create(Traffic.Node(3, 3) + new Vector3(0f, 0.1f, 0f), Quaternion.identity, me);
            Vector3 copStart = Traffic.Node(6, 3) + new Vector3(0f, 0.1f, 0f);
            PoliceCar chaser = PoliceCar.Create(copStart, Quaternion.LookRotation(Vector3.forward), two);
            police.Cops.Add(chaser);
            float startDistance = Vector3.Distance(copStart, two.Position);
            bool wasChasing = false;
            int killedBeforeChase = game.People != null ? game.People.Killed : 0;
            Vector3 twoAtStart = two.Position;
            float chaseTop = 0f;
            for (float t = 0f; t < 3f && chaser != null; t += Time.deltaTime)
            {
                if (chaser != null && chaser.Car != null) chaseTop = Mathf.Max(chaseTop, Mathf.Abs(chaser.Car.Speed));
                wasChasing |= chaser.Chasing && chaser.Target == two;
                yield return null;
            }
            // (if it already caught them, the bust removed the car: that counts too)
            float nowDistance = chaser != null ? Vector3.Distance(chaser.transform.position, two.Position) : two.TimesBusted > 0 ? 0f : 999f;
            Debug.Log($"SMOKE INFO: police chase: people killed on the way {(game.People != null ? game.People.Killed - killedBeforeChase : 0)}, chasing={wasChasing}, top speed {chaseTop:F1} m/s, the wanted player moved {Vector3.Distance(twoAtStart, two.Position):F1} m, car at {(chaser != null ? chaser.transform.position : Vector3.zero)}");
            Check("a police car chases its own wanted player and reads their stars", wasChasing && nowDistance < startDistance - 25f,
                $"from {startDistance:F0} to {nowDistance:F0}");
            Check("a police car after a player with no stars stays off duty", offDuty != null && offDuty.Target == me && !offDuty.Chasing
                && me.Stars == 0);
            police.DismissAll();
            if (offDuty != null) Destroy(offDuty.gameObject);

            // online clients have no authority: every change is refused
            two.ResetToNew();
            two.HasAuthority = false;
            Check("without authority (an online client) nothing changes", !two.TrySpend(1) && !two.Earn(1) && !two.AddHeat("Smoke client crime", 1)
                && !two.SetStars(3) && !two.ClearWanted() && police.Bust(two) == -1 && !two.Restore(1, 1, 1f, 1) && !two.ResetToNew()
                && two.Money == PlayerState.StartingMoney && two.Stars == 0 && two.TimesBusted == 0);

            Destroy(otherObject);
            yield return null;
            Check("a player that leaves is removed", PlayerState.All.Count == 1 && PlayerState.All[0] == me && PlayerState.Local == me);

            // saving: the wanted level goes into save.json and comes back
            string path = Game.SavePath;
            string backup = File.Exists(path) ? File.ReadAllText(path) : null;
            player.Teleport(game.City.PlayerSpawn, Quaternion.identity);
            me.Restore(mine, 3, 0.5f, myBusts);
            game.Save();
            string json = File.Exists(path) ? File.ReadAllText(path) : "";
            police.DismissAll();
            me.ClearWanted();
            me.Earn(123);
            bool loaded = game.Load();
            Check("wanted level, heat and busts are saved and loaded", loaded && json.Contains("\"stars\"") && json.Contains("\"version\": " + Game.SaveVersion)
                && me.Stars == 3 && Mathf.Abs(me.Heat - 0.5f) < 0.02f && me.Money == mine && me.TimesBusted == myBusts,
                $"stars={me.Stars} heat={me.Heat:F2} money={me.Money - mine}");

            // a save from before this change: no wanted level in it
            string oldSave = "{\"version\":1,\"money\":4321,\"health\":80.0,\"position\":{\"x\":0.0,\"y\":0.3,\"z\":-37.0},\"yaw\":0.0,\"hour\":10.0,"
                + "\"muscle\":0.0,\"fat\":0.0,\"stamina\":0.0,\"look\":[0,0,0,0,0,0],\"ammo\":[0,0,0,0]}";
            File.WriteAllText(path, oldSave);
            me.SetStars(4);
            bool oldLoaded = game.Load();
            Check("an old save without a wanted level still loads, with no stars", oldLoaded && me.Money == 4321 && me.Stars == 0,
                $"money={me.Money} stars={me.Stars}");

            // a damaged or edited save is clamped to what the game allows
            File.WriteAllText(path, "{\"version\":2,\"money\":-50,\"stars\":9,\"heat\":7.0,\"timesBusted\":-3,\"health\":80.0,\"position\":{\"x\":0.0,\"y\":0.3,\"z\":-37.0}}");
            bool odd = game.Load();
            Check("out-of-range saved values are clamped", odd && me.Money == 0 && me.Stars == PlayerState.MaxStars && me.Heat == 1f && me.TimesBusted == 0,
                $"money={me.Money} stars={me.Stars}");

            if (backup != null) File.WriteAllText(path, backup); else if (File.Exists(path)) File.Delete(path);
            police.DismissAll();
            me.Restore(mine, 0, 1f, myBusts);
            game.Arms.SetAmmo(null);
            game.Life.SetStats(0f, 0f, 0f, false);
            game.Life.SetLook(null);
            player.health = player.maxHealth;
            player.Teleport(game.City.PlayerSpawn, Quaternion.identity);
            yield return null;
        }

        // ---------- input: keyboard mappings and a virtual gamepad ----------

        IEnumerator InputChecks(Game game, PlayerController player)
        {
            // the mappings themselves, as pure functions (no device needed)
            var noPad = new GameInput.PadState();
            var keys = new GameInput.KeyState
            {
                w = true, d = true, shift = true, space = true, spaceDown = true, fDown = true, eDown = true, qDown = true,
                escDown = true, f5Down = true, rightBracketDown = true, lmb = true, twoDown = true, mouse = new Vector2(0.5f, -0.25f),
            };
            GameInput.Frame f = GameInput.Compose(keys, noPad, false, true, 0.016f);
            Check("keyboard still maps the same", f.move == new Vector2(1f, 1f) && f.sprint && f.handbrake && f.jumpDown && f.enterExitDown
                && f.useDown && f.weaponNextDown && !f.weaponPrevDown && f.pauseDown && f.saveDown && f.hourForwardDown && !f.hourBackDown
                && f.mouseFire && !f.padFire && f.choose2 && !f.choose1 && !f.choose3 && f.look == new Vector2(0.5f, -0.25f), "move=" + f.move);
            var keys2 = new GameInput.KeyState { s = true, a = true, h = true, leftBracketDown = true, oneDown = true, lmbDown = true };
            f = GameInput.Compose(keys2, noPad, true, true, 0.016f);
            Check("keyboard reverse, horn, time back and menu keys", f.move == new Vector2(-1f, -1f) && f.horn && f.hourBackDown && f.choose1
                && f.mouseFireDown && !f.mouseFire && !f.jumpDown, "move=" + f.move);

            var pad = new GameInput.PadState
            {
                connected = true, leftStick = new Vector2(-1f, 0.4f), rightTrigger = 1f, leftTrigger = 0.25f,
                rtHeld = true, rtDown = true, aHeld = true, bHeld = true, yDown = true, xDown = true, lbDown = true, lsHeld = true,
            };
            GameInput.Frame foot = GameInput.Compose(new GameInput.KeyState(), pad, false, true, 0.1f);
            Check("gamepad maps on foot", foot.move == new Vector2(-1f, 0.4f) && foot.padFire && foot.padFireDown && foot.sprint
                && foot.enterExitDown && foot.useDown && foot.weaponPrevDown && !foot.weaponNextDown && !foot.jumpDown && !foot.aim, "move=" + foot.move);
            GameInput.Frame drive = GameInput.Compose(new GameInput.KeyState(), pad, true, true, 0.1f);
            Check("gamepad maps in a car", drive.move == new Vector2(-1f, 0.75f) && drive.handbrake && drive.horn && !drive.padFire, "move=" + drive.move);
            var menuPad = new GameInput.PadState { connected = true, leftStick = new Vector2(0f, 1f), aDown = true, downDown = true, startDown = true, dpadRightDown = true };
            GameInput.Frame paused = GameInput.Compose(new GameInput.KeyState(), menuPad, false, false, 0.1f);
            Check("a paused gamepad only drives the menu", paused.move == Vector2.zero && !paused.jumpDown && !paused.hourForwardDown
                && paused.menuConfirm && paused.menuDown && paused.pauseDown);
            Check("stick dead zone", GameInput.ApplyDeadZone(new Vector2(0.1f, 0.05f), 0.15f) == Vector2.zero
                && Mathf.Abs(GameInput.ApplyDeadZone(new Vector2(1f, 0f), 0.15f).x - 1f) < 0.001f
                && Mathf.Abs(GameInput.ApplyDeadZone(new Vector2(0.55f, 0f), 0.15f).x - 0.5f) < 0.01f
                && GameInput.ApplyTriggerDeadZone(0.05f, 0.1f) == 0f);
            float oldSensitivity = GameInput.LookSensitivity;
            GameInput.LookSensitivity = 2f;
            GameInput.Frame look = GameInput.Compose(new GameInput.KeyState(), new GameInput.PadState { connected = true, rightStick = new Vector2(1f, 0f) }, false, true, 0.1f);
            GameInput.LookSensitivity = oldSensitivity;
            Check("right stick look follows the sensitivity setting", Mathf.Abs(look.look.x - GameInput.PadLookSpeed * 2f * 0.1f) < 0.01f, "x=" + look.look.x);

#if ENABLE_INPUT_SYSTEM
            // a virtual gamepad, driven through the Input System's own event queue
            InputSettings settings = InputSystem.settings;
            InputSettings.BackgroundBehavior oldBackground = settings.backgroundBehavior;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
#if UNITY_EDITOR
            InputSettings.EditorInputBehaviorInPlayMode oldEditor = settings.editorInputBehaviorInPlayMode;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            m_pad = InputSystem.AddDevice<Gamepad>("SmokeTestGamepad");
            m_pad.MakeCurrent();
            GameInput.forcedPad = m_pad;
            yield return null;
            Check("virtual gamepad connected", GameInput.PadConnected && GameInput.ActivePad == m_pad);

            // the override hooks (and later the network layer) still win over a device
            GameInput.overrideMove = Vector2.zero;
            Pad(new GamepadState { leftStick = new Vector2(1f, 0f) });
            yield return null;
            Check("test overrides win over the gamepad", GameInput.overrideEnabled && GameInput.Move == Vector2.zero);
            Pad(new GamepadState());
            yield return null;

            GameInput.overrideEnabled = false;
            Weapons arms = game.Arms;
            game.Me.ClearWanted();
            game.Heat.DismissAll();
            arms.SetAmmo(null);
            player.Teleport(game.City.PlayerSpawn, Quaternion.identity);
            if (game.Rig != null) { game.Rig.yaw = m_startYaw; game.Rig.pitch = 14f; }
            yield return new WaitForSeconds(0.4f);

            // walk, sprint, look, jump
            Vector3 before = player.transform.position;
            Pad(new GamepadState { leftStick = new Vector2(0f, 1f) });
            yield return new WaitForSeconds(1f);
            float padWalked = Vector3.Distance(before, player.transform.position);
            Check("gamepad left stick walks", padWalked > 3f && padWalked < 7f, "moved=" + padWalked.ToString("F2"));
            before = player.transform.position;
            Pad(new GamepadState { leftStick = new Vector2(0f, 1f) }.WithButton(GamepadButton.East));
            yield return new WaitForSeconds(1f);
            float padSprinted = Vector3.Distance(before, player.transform.position);
            Check("gamepad B sprints", padSprinted > padWalked + 1.5f, "moved=" + padSprinted.ToString("F2"));
            Pad(new GamepadState());
            yield return new WaitForSeconds(0.4f);

            float yawBefore = game.Rig.yaw;
            Pad(new GamepadState { rightStick = new Vector2(1f, 0f) });
            yield return new WaitForSeconds(0.3f);
            Pad(new GamepadState());
            yield return null;
            float yawTurned = Mathf.Abs(Mathf.DeltaAngle(yawBefore, game.Rig.yaw));
            Check("gamepad right stick turns the camera", yawTurned > 10f, "turned=" + yawTurned.ToString("F0"));

            float groundY = player.transform.position.y;
            yield return StartCoroutine(Tap(new GamepadState(GamepadButton.South)));
            yield return null;
            Check("gamepad A jumps", player.transform.position.y > groundY + 0.05f, "rise=" + (player.transform.position.y - groundY).ToString("F2"));
            yield return new WaitForSeconds(1f);

            // weapons: RB / LB change, RT fires
            arms.SetAmmo(new[] { 0, 10, 0, 0 });
            yield return StartCoroutine(Tap(new GamepadState(GamepadButton.RightShoulder)));
            Weapons.Kind afterRb = arms.Current;
            yield return StartCoroutine(Tap(new GamepadState(GamepadButton.LeftShoulder)));
            Check("gamepad RB / LB change weapon", afterRb == Weapons.Kind.Unarmed && arms.Current == Weapons.Kind.Pistol, "rb=" + afterRb + " lb=" + arms.Current);
            yield return new WaitForSeconds(0.5f);
            int shots = arms.ShotsFired;
            yield return StartCoroutine(Tap(new GamepadState { rightTrigger = 1f }));
            Check("gamepad RT fires", arms.ShotsFired == shots + 1 && arms.Ammo[1] == 9, $"shots={arms.ShotsFired - shots} ammo={arms.Ammo[1]}");
            arms.SetAmmo(null);
            game.Me.ClearWanted();
            game.Heat.DismissAll();

            // shops: X opens, d-pad picks, A buys, B leaves
            Lifestyle life = game.Life;
            var guns = life.Find(Lifestyle.Kind.Guns);
            game.Me.Earn(1000);
            player.Teleport(guns.position + Vector3.up * 0.3f, Quaternion.identity);
            yield return new WaitForSeconds(0.4f);
            yield return StartCoroutine(Tap(new GamepadState(GamepadButton.West)));
            bool opened = life.Active == guns;
            yield return StartCoroutine(Tap(new GamepadState(GamepadButton.DpadDown)));
            bool picked = life.PadChoice == 1;
            int moneyBefore = game.Me.Money;
            yield return StartCoroutine(Tap(new GamepadState(GamepadButton.South)));
            bool bought = arms.Ammo[2] > 0 && game.Me.Money == moneyBefore - Weapons.Specs[2].price;
            yield return StartCoroutine(Tap(new GamepadState(GamepadButton.East)));
            Check("gamepad X opens a shop, d-pad picks, A buys, B leaves", opened && picked && bought && life.Active == null,
                $"opened={opened} picked={picked} bought={bought} open={(life.Active != null)}");
            life.End();
            arms.SetAmmo(null);

            // driving: RT gas, left stick steer, L3 horn, LT brake, A handbrake, Y out
            Vector3 road = new Vector3(40f, 0.1f, CityBuilder.RoadCentre(CityBuilder.Blocks / 2) + 2.5f);
            Car padCar = Car.Spawn(CarType.Sedan, road, Quaternion.Euler(0f, -90f, 0f), 0);
            yield return new WaitForSeconds(1f);
            player.Teleport(padCar.ExitPosition, Quaternion.identity);
            yield return null;
            player.EnterCar(padCar);
            Vector3 carStart = padCar.transform.position;
            Pad(new GamepadState { rightTrigger = 1f });
            yield return new WaitForSeconds(2f);
            float padDriven = Vector3.Distance(carStart, padCar.transform.position);
            Check("gamepad RT accelerates", player.CurrentCar == padCar && padDriven > 8f && padCar.Speed > 5f,
                $"moved={padDriven:F1} speed={padCar.Speed:F1}");
            float heading = padCar.transform.eulerAngles.y;
            Pad(new GamepadState { rightTrigger = 1f, leftStick = new Vector2(-1f, 0f) }.WithButton(GamepadButton.LeftStick));
            yield return new WaitForSeconds(0.5f);
            bool horn = GameInput.Horn;
            float padTurned = Mathf.Abs(Mathf.DeltaAngle(heading, padCar.transform.eulerAngles.y));
            Check("gamepad left stick steers", padTurned > 10f, "turned=" + padTurned.ToString("F0"));
            Check("gamepad left stick click sounds the horn", horn);
            float speedBefore = padCar.Speed;
            Pad(new GamepadState { leftTrigger = 1f });
            yield return new WaitForSeconds(0.8f);
            Check("gamepad LT brakes", padCar.Speed < speedBefore - 3f, $"from={speedBefore:F1} to={padCar.Speed:F1}");
            Pad(new GamepadState(GamepadButton.South));
            yield return new WaitForSeconds(2.5f);
            Check("gamepad A handbrake stops the car", Mathf.Abs(padCar.Speed) < 2f, "speed=" + padCar.Speed.ToString("F1"));
            Pad(new GamepadState());
            yield return null;
            yield return StartCoroutine(Tap(new GamepadState(GamepadButton.North)));
            float until = Time.time + 4f;
            while (player.CurrentCar != null && Time.time < until)
                yield return null;
            Check("gamepad Y gets out of the car", player.CurrentCar == null && padCar.Driver == null);
            yield return new WaitForSeconds(0.5f);
            if (player.CurrentCar != null)
                player.ExitCar();
            Destroy(padCar.gameObject);
            yield return null;

            // time of day on the d-pad
            float hour = game.Clock.hour;
            yield return StartCoroutine(Tap(new GamepadState(GamepadButton.DpadRight)));
            float forward = Mathf.Repeat(game.Clock.hour - hour, 24f);
            hour = game.Clock.hour;
            yield return StartCoroutine(Tap(new GamepadState(GamepadButton.DpadLeft)));
            float back = Mathf.Repeat(hour - game.Clock.hour, 24f);
            Check("gamepad d-pad left / right moves the clock", forward > 0.9f && forward < 1.2f && back > 0.8f && back < 1.1f,
                $"forward={forward:F2} back={back:F2}");

            // Back / View saves (the real save file is put back afterwards)
            string path = Game.SavePath;
            string backup = File.Exists(path) ? File.ReadAllText(path) : null;
            if (backup != null) File.Delete(path);
            yield return StartCoroutine(Tap(new GamepadState(GamepadButton.Select)));
            bool saved = File.Exists(path);
            if (backup != null) File.WriteAllText(path, backup); else if (File.Exists(path)) File.Delete(path);
            Check("gamepad Back saves", saved);

            // pause menu: Start opens, d-pad and stick move, A chooses, B closes (game time is frozen, so count frames)
            yield return StartCoroutine(Tap(new GamepadState(GamepadButton.Start)));
            bool pausedByStart = game.Paused && Time.timeScale == 0f;
            yield return StartCoroutine(Tap(new GamepadState(GamepadButton.DpadDown)));
            int afterDpad = game.Hud.MenuIndex;
            yield return StartCoroutine(Tap(new GamepadState { leftStick = new Vector2(0f, -1f) }));
            int afterStick = game.Hud.MenuIndex;
            yield return StartCoroutine(Tap(new GamepadState(GamepadButton.DpadUp)));
            yield return StartCoroutine(Tap(new GamepadState(GamepadButton.DpadUp)));
            int afterUp = game.Hud.MenuIndex;
            Check("gamepad Start pauses", pausedByStart);
            Check("gamepad navigates the pause menu", game.Paused && afterDpad == 1 && afterStick == 2 && afterUp == 0,
                $"dpad={afterDpad} stick={afterStick} up={afterUp}");
            yield return StartCoroutine(Tap(new GamepadState(GamepadButton.South)));
            Check("gamepad A on Resume unpauses", !game.Paused && Time.timeScale == 1f);
            yield return StartCoroutine(Tap(new GamepadState(GamepadButton.Start)));
            bool pausedAgain = game.Paused;
            yield return StartCoroutine(Tap(new GamepadState(GamepadButton.East)));
            Check("gamepad B closes the pause menu", pausedAgain && !game.Paused && Time.timeScale == 1f);
            if (game.Paused)
                game.SetPaused(false);

            // tidy up
            Pad(new GamepadState());
            yield return null;
            GameInput.forcedPad = null;
            InputSystem.RemoveDevice(m_pad);
            m_pad = null;
            settings.backgroundBehavior = oldBackground;
#if UNITY_EDITOR
            settings.editorInputBehaviorInPlayMode = oldEditor;
#endif
            GameInput.overrideEnabled = true;
            game.Me.ClearWanted();
            game.Heat.DismissAll();
            player.health = player.maxHealth;
            player.Teleport(game.City.PlayerSpawn, Quaternion.identity);
            yield return null;
#else
            Check("Input System package enabled for gamepads", false, "set Active Input Handling to Both");
            yield return null;
#endif
        }

#if ENABLE_INPUT_SYSTEM
        Gamepad m_pad;

        void Pad(GamepadState state)
        {
            InputSystem.QueueStateEvent(m_pad, state);
        }

        /// <summary>Holds a state for one frame, then lets go, so "pressed this frame" fires exactly once.</summary>
        IEnumerator Tap(GamepadState state)
        {
            Pad(state);
            yield return null;
            Pad(new GamepadState());
            yield return null;
        }
#endif
    }

}
