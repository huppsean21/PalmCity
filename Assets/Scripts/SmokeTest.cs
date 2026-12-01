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
            Debug.Log($"SMOKE {(ok ? "PASS" : "FAIL")}: {name} {detail}");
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
            if (Only != null)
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

            Vector3 carStart = car.transform.position;
            GameInput.overrideMove = new Vector2(0f, 1f);
            yield return new WaitForSeconds(3f);
            float driven = Vector3.Distance(carStart, car.transform.position);
            Check("drive forward", driven > 15f && car.Speed > 8f, $"moved={driven:F1} speed={car.Speed:F1}");
            Check("car has four turning wheels", car.WheelCount == 4 && car.WheelAngle != 0f, "wheels=" + car.WheelCount);
            Check("engine sound rises with speed", car.EngineOn && car.EnginePitch > 1.5f, "pitch=" + car.EnginePitch.ToString("F2"));

            // steer left, toward the wide side of the road, and measure before reaching the kerb
            float headingBefore = car.transform.eulerAngles.y;
            GameInput.overrideMove = new Vector2(-1f, 1f);
            yield return new WaitForSeconds(0.5f);
            float turned = Mathf.Abs(Mathf.DeltaAngle(headingBefore, car.transform.eulerAngles.y));
            Check("steer", turned > 15f, "turned=" + turned.ToString("F0"));

            // cars must be able to climb kerbs instead of sliding along them
            GameInput.overrideMove = new Vector2(0f, 1f);
            yield return new WaitForSeconds(1.2f);
            Check("kerb does not launch the car", car.transform.position.y < 1.2f, "y=" + car.transform.position.y.ToString("F2"));
            Check("car mounts kerb", car.transform.position.z < CityBuilder.RoadCentre(CityBuilder.Blocks / 2) - CityBuilder.RoadWidth * 0.5f
                || car.transform.position.y > 0.1f, "pos=" + car.transform.position);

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

            // respawn when falling in the water
            player.Teleport(new Vector3(0f, 2f, CityBuilder.CitySize * 0.5f + CityBuilder.BeachWidth + 30f), Quaternion.identity);
            yield return new WaitForSeconds(2.5f);
            Check("respawn from water", Vector3.Distance(player.transform.position, game.City.PlayerSpawn) < 3f,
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

                // every police model must be quick enough to chase: same road, same distance, one at a time
                heat.DismissAll();
                yield return StartCoroutine(PoliceModelSpeedChecks(game, player, heat));
                game.Me.SetStars(1);

                {
                    Occupant o = cop != null ? cop.Officer : null;
                    string why = "";
                    bool ok = o != null && o.Variant == "Officer" && o.Anim != null && o.Anim.isHuman && o.Anim.avatar != null && o.Anim.avatar.isValid
                        && CharacterKit.MaterialsOk(o.gameObject, out why);
                    Check("police cars carry an officer in the police model", ok, o == null ? "no officer" : $"variant={o.Variant} {why}");
                }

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

            yield return StartCoroutine(ContactShadowCheck());

            // gamepad and the keyboard mappings behind it
            yield return StartCoroutine(InputChecks(game, player));

            // money and the wanted level per player
            yield return StartCoroutine(PlayerStateChecks(game, player));

            // the vehicle roster: classes, models, handling, traffic mix, and pictures of them all
            yield return StartCoroutine(VehicleChecks(game, player));

            // riding: every bike, quad and work vehicle through the keyboard and a gamepad
            yield return StartCoroutine(RideChecks(game, player));

            // car doors on hinges, getting in and out, carjacking
            yield return StartCoroutine(DoorChecks(game, player));
            yield return StartCoroutine(CarjackChecks(game, player));
            yield return StartCoroutine(DriverChecks(game, player));
            yield return StartCoroutine(SoundChecks(game, player));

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
                oldCops.Add(PoliceCar.Create(downtown + new Vector3(-9f + i * 6f, -0.2f, 16f), Quaternion.LookRotation(Vector3.right), null, PoliceCar.ModelNames[i]));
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
            Vector3 eye = crowd - (toCrowd.sqrMagnitude > 1f ? toCrowd.normalized : Vector3.forward) * 13f + Vector3.up * 8f;   // from above the junction side
            Debug.Log($"SMOKE INFO: density picture of the busiest pavement: {most} people within 18 m");
            Snapshot("density_busy_pavement", eye, crowd + Vector3.up);
            Snapshot("density_busy_street", downtown + new Vector3(-6f, 7f, -14f), downtown + new Vector3(10f, 0f, 40f));
            Snapshot("density_busy_junction", Traffic.Node(3, 3) + new Vector3(-30f, 22f, -30f), Traffic.Node(3, 3) + new Vector3(20f, 0f, 20f));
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

        /// <summary>Renders the main camera from a given spot into DevLog/shots/name.png. Editor test runs only.</summary>
        void Snapshot(string name, Vector3 from, Vector3 at)
        {
#if UNITY_EDITOR
            Camera cam = Camera.main;
            if (cam == null)
                return;
            const int W = 1280, H = 720;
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
                cam.Render();
                RenderSettings.fogDensity = oldFog;
                RenderTexture.active = rt;
                var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
                tex.Apply();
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

        // ---------- police cars ----------

        /// <summary>Minimum a police car of any model must manage from a standing start: top speed and distance in 4 seconds.</summary>
        public const float PoliceMinChaseSpeed = 25f, PoliceMinChaseDistance = 55f;

        IEnumerator PoliceModelSpeedChecks(Game game, PlayerController player, Wanted heat)
        {
            // a long straight road, the wanted player far down it
            Vector3 start = Traffic.Node(0, 1), far = Traffic.Node(CityBuilder.Blocks, 1);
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
        IEnumerator GaitChecks(Game game, PlayerController player)
        {
            player.Teleport(game.City.PlayerSpawn, Quaternion.identity);
            yield return new WaitForSeconds(0.5f);
            var results = new System.Text.StringBuilder();
            float worst = 0f, worstSide = 0f, worstYaw = 0f;
            bool sideOk = true, slideOk = true;
            foreach (var (name, stick, sprint) in new[] { ("walk", 0.3f, false), ("run", 1f, false), ("sprint", 1f, true) })
            {
                player.Teleport(game.City.PlayerSpawn, Quaternion.identity);
                GameInput.overrideMove = new Vector2(0f, stick);
                GameInput.overrideSprint = sprint;
                yield return new WaitForSeconds(0.6f);
                GaitOf(player).Restart();
                Vector3 p0 = player.transform.position;
                float t0 = Time.time;
                yield return new WaitForSeconds(1.6f);
                float pace = Vector3.Distance(p0, player.transform.position) / Mathf.Max(0.1f, Time.time - t0);
                // a planted foot may roll a little sideways: under 0.25 m/s, or 8% of the pace at a sprint
                float slide = GaitOf(player).Measure(out string detail, out float side, out float yaw);
                Debug.Log($"SMOKE INFO: gait player {name}: slide={slide:F2} | {detail}");
                results.Append($"{name}={slide:F2} ");
                // walk and run are measured over plenty of footfalls: held to 10%; sprint (few footfalls) to 25%
                float limit = name == "sprint" ? 0.25f : 0.10f;
                slideOk &= slide >= 0f && slide < limit;
                worst = slide < 0f ? 9f : Mathf.Max(worst, slide);
                // a sprinting foot is down for only ~11% of the window, too little to read sideways drift reliably
                // (it reads 0.4 to 1.8 m/s run to run), so sideways drift is judged at walk and run
                if (name != "sprint")
                {
                    sideOk &= Mathf.Abs(side) < Mathf.Max(0.25f, 0.08f * pace);
                    worstSide = Mathf.Max(worstSide, Mathf.Abs(side));
                } worstYaw = Mathf.Max(worstYaw, Mathf.Abs(yaw));
            }
            GameInput.overrideMove = Vector2.zero;
            GameInput.overrideSprint = false;
            Check("player steps match ground speed (planted foot slide under 10% at walk and run, 25% at sprint)", slideOk, results.ToString());
            Check("player runs facing the way it moves (hips within 10 degrees, no sideways foot drift at walk and run)", worstYaw < 10f && sideOk,
                $"hips={worstYaw:F0} deg sideways={worstSide:F2} m/s");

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
            player.Teleport(game.City.PlayerSpawn, Quaternion.identity);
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
            for (float t = 0f; t < 3f && chaser != null; t += Time.deltaTime)
            {
                wasChasing |= chaser.Chasing && chaser.Target == two;
                yield return null;
            }
            // (if it already caught them, the bust removed the car: that counts too)
            float nowDistance = chaser != null ? Vector3.Distance(chaser.transform.position, two.Position) : two.TimesBusted > 0 ? 0f : 999f;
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

    /// <summary>Test helper: remembers what a car bumped into, so a slow chase says why.</summary>
    public class SmokeCollisionLog : MonoBehaviour
    {
        readonly System.Collections.Generic.List<string> m_hits = new System.Collections.Generic.List<string>();
        public string Summary => m_hits.Count == 0 ? "none" : string.Join(",", m_hits);

        void OnCollisionEnter(Collision collision)
        {
            if (collision.relativeVelocity.magnitude < 4f || m_hits.Count >= 8)
                return;
            m_hits.Add($"{collision.collider.name}@{collision.relativeVelocity.magnitude:F0}");
        }
    }
}
