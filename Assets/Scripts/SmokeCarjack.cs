using System.Collections;
using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
#endif

namespace PalmCity
{
    /// <summary>
    /// Doors, getting in and out, and carjacking: every car model's front doors swing on real hinges and close
    /// again; the player gets in by either door and out again (and bails out at speed); a driver is dragged
    /// out of their car; locked cars stay shut; a witnessing cop adds a star; people and police use doors too.
    /// </summary>
    public partial class SmokeTest
    {
        static bool ShouldHaveDoors(VehicleSpec spec) =>
            !spec.riderVisible && spec.cls != VehicleClass.Tractor && spec.cls != VehicleClass.Combine && spec.cls != VehicleClass.Forklift;

        IEnumerator DoorChecks(Game game, PlayerController player)
        {
            Vector3 origin = new Vector3(600f, 160f, 6000f);
            var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.name = "Smoke Door Ground";
            ground.transform.position = origin + new Vector3(0f, -0.5f, 0f);
            ground.transform.localScale = new Vector3(300f, 1f, 300f);
            ground.GetComponent<Renderer>().enabled = false;

            var missing = new List<string>();
            var stuck = new List<string>();
            int models = 0;
            float x = -120f;
            foreach (VehicleSpec spec in Vehicles.All)
            {
                if (!ShouldHaveDoors(spec))
                    continue;
                foreach (string model in spec.models)
                {
                    models++;
                    Car car = Car.Spawn(spec, origin + new Vector3(x, 0f, 0f), Quaternion.identity, 0, model);
                    x += 9f;
                    yield return null;
                    for (int side = 0; side < 2; side++)
                    {
                        if (!car.HasDoorOn(side)) { missing.Add($"{model}/{(side == 0 ? "L" : "R")}"); continue; }
                    }
                    if (!car.HasDoorOn(0) || !car.HasDoorOn(1)) { Destroy(car.gameObject); continue; }
                    float shutL = Mathf.Abs(car.transform.InverseTransformPoint(car.DoorPanelCentre(0)).x);
                    float shutR = Mathf.Abs(car.transform.InverseTransformPoint(car.DoorPanelCentre(1)).x);
                    car.SetDoor(0, true); car.SetDoor(1, true);
                    yield return new WaitForSeconds(0.45f);
                    float openL = Mathf.Abs(car.transform.InverseTransformPoint(car.DoorPanelCentre(0)).x);
                    float openR = Mathf.Abs(car.transform.InverseTransformPoint(car.DoorPanelCentre(1)).x);
                    bool opened = car.DoorAngleOf(0) > Car.DoorOpenAngle - 1f && car.DoorAngleOf(1) > Car.DoorOpenAngle - 1f
                        && openL > shutL + 0.2f && openR > shutR + 0.2f;
                    car.SetDoor(0, false); car.SetDoor(1, false);
                    yield return new WaitForSeconds(0.45f);
                    float backL = Mathf.Abs(car.transform.InverseTransformPoint(car.DoorPanelCentre(0)).x);
                    float backR = Mathf.Abs(car.transform.InverseTransformPoint(car.DoorPanelCentre(1)).x);
                    bool closed = car.DoorAngleOf(0) < 1f && car.DoorAngleOf(1) < 1f && Mathf.Abs(backL - shutL) < 0.03f && Mathf.Abs(backR - shutR) < 0.03f;
                    if (!opened || !closed)
                        stuck.Add($"{model}(open {car.DoorAngleOf(0):F0}/{car.DoorAngleOf(1):F0}deg, panel out {openL - shutL:F2}/{openR - shutR:F2}m, back {backL - shutL:F2}/{backR - shutR:F2}m)");
                    car.gameObject.SetActive(false);
                    Destroy(car.gameObject);
                }
            }
            Check("every car model has both front doors on hinges", missing.Count == 0, $"models={models} missing: {string.Join(" ", missing)}");
            Check("doors swing open (about 64 degrees, panel swings out) and close flush again", stuck.Count == 0, string.Join(" | ", stuck));

            // ---- in plain view at the wheel (San Andreas shows its drivers): the player and NPC drivers, every car model ----
            var seatFails = new List<string>();
            var heads = new List<string>();
            int seatModels = 0;
            x = -120f;
            foreach (VehicleSpec spec in Vehicles.All)
            {
                if (spec.riderVisible)
                    continue;
                foreach (string model in spec.models)
                {
                    seatModels++;
                    Car car = SpawnAt(spec, model, origin + new Vector3(x, 0f, 30f));
                    x += 12f;
                    yield return null;
                    if (!car.HasCabin) { seatFails.Add(model + ":no-cab-markers"); Tidy(car); continue; }
                    Occupant npc = Occupant.SeatIn(car, Occupant.Role.Civilian);
                    yield return new WaitForSeconds(0.4f);
                    string npcNote = AtWheelNote(npc != null ? npc.Body : null, car, out float npcHead);
                    if (npcNote != null) seatFails.Add(model + ":npc " + npcNote);
                    if (npc != null) Destroy(npc.gameObject);
                    yield return null;
                    player.Teleport(car.ExitPosition, Quaternion.identity);
                    player.EnterCar(car);
                    yield return new WaitForSeconds(0.4f);
                    string meNote = player.CurrentCar != car ? "not-in" : AtWheelNote(player.Body, car, out float meHead);
                    if (meNote != null) seatFails.Add(model + ":player " + meNote);
                    heads.Add($"{model}={npcHead * 100f:F0}cm/x{car.CabinScale:F2}");
                    player.ExitCar();
                    yield return null;
                    Tidy(car);
                }
            }
            Check("drivers sit in plain view at the wheel, player and NPC, every car model (hips within 4 cm of the seat, hands on the wheel)",
                seatFails.Count == 0 && seatModels >= 18, $"models={seatModels} {string.Join(" | ", seatFails)}");
            Check("a driver's head clears the roof in every car model (per model: clearance, body scale)",
                seatFails.FindAll(f => f.Contains("head")).Count == 0 && heads.Count >= 18, string.Join(" ", heads));
            Destroy(ground);
            yield return null;
        }

        /// <summary>Null if a body sits properly at a car's wheel (visible, hips on the seat, head under the roof, hands on the rim); else what is wrong.</summary>
        static string AtWheelNote(CharacterAnimator body, Car car, out float headClear)
        {
            headClear = -1f;
            if (body == null) return "no-body";
            if (!body.gameObject.activeInHierarchy) return "hidden";
            if (!body.AtWheel) return "not-at-wheel";
            if (body.ContactFrame < Time.frameCount - 2) return "not-posed";
            headClear = body.ContactHeadClear;
            string note = "";
            if (body.ContactHip > 0.04f) note += $" hips-off-seat({body.ContactHip:F3})";
            if (body.ContactHeadClear < 0.02f) note += $" head-in-roof({body.ContactHeadClear:F3})";
            if (body.ContactHand < 0f || body.ContactHand > 0.04f) note += $" hands-off-wheel({body.ContactHand:F3})";
            return note.Length == 0 ? null : note.Trim();
        }

        static VehicleSpec SpecWithModel(string model)
        {
            foreach (VehicleSpec spec in Vehicles.All)
                if (System.Array.IndexOf(spec.models, model) >= 0) return spec;
            return null;
        }

        Car SpawnAt(VehicleSpec spec, string model, Vector3 at)
        {
            Car car = Car.Spawn(spec, at, Quaternion.identity, 0, model);
            car.Locked = false;
            return car;
        }

        static void Tidy(Car car)
        {
            if (car == null) return;
            if (car.NpcDriver != null) Destroy(car.NpcDriver.gameObject);
            car.gameObject.SetActive(false);
            Destroy(car.gameObject);
        }

        static void TidyPeople()
        {
            foreach (Occupant o in new List<Occupant>(Occupant.All))
                if (o != null) Destroy(o.gameObject);
        }

        /// <summary>Gets in by one door the animated way and out again; returns a failure note or null.</summary>
        IEnumerator EnterExitOnce(PlayerController player, Car car, int side, Vector3 from, List<string> fails, string label, bool checkPath = false)
        {
            player.Teleport(from, Quaternion.identity);
            yield return new WaitForSeconds(0.3f);
            float maxDoor = 0f, otherDoor = 0f;
            bool throughCar = false;
            Vector3 half = car.Size * 0.5f;
            player.BeginEnter(car, side);
            for (float t = 0f; t < 6f && (player.Busy || player.CurrentCar != car); t += Time.deltaTime)
            {
                maxDoor = Mathf.Max(maxDoor, car.DoorAngleOf(side));
                otherDoor = Mathf.Max(otherDoor, car.DoorAngleOf(1 - side));
                if (checkPath && player.Body.Seated < 0.05f)
                {
                    Vector3 l = car.transform.InverseTransformPoint(player.transform.position);
                    if (Mathf.Abs(l.x) < half.x - 0.15f && Mathf.Abs(l.z) < half.z - 0.4f) throughCar = true;
                }
                yield return null;
            }
            bool doored = car.HasDoorOn(side) && !(car.Spec != null && car.Spec.riderVisible);
            if (player.CurrentCar != car) { fails.Add($"{label}: never got in (busy={player.Busy})"); yield break; }
            if (doored && maxDoor < Car.DoorOpenAngle * 0.75f) fails.Add($"{label}: door only opened {maxDoor:F0}deg");
            if (doored && side == Car.PassengerSide && !player.Shuffled) fails.Add($"{label}: no slide across to the wheel");
            if (doored && otherDoor > 2f && side == Car.PassengerSide) fails.Add($"{label}: driver's door opened too");
            if (car.DoorAngleOf(side) > 3f) fails.Add($"{label}: door left open after getting in ({car.DoorAngleOf(side):F0})");
            if (throughCar) fails.Add($"{label}: walked through the car");
            player.BeginExit();
            for (float t = 0f; t < 3f && player.Busy; t += Time.deltaTime) yield return null;
            yield return new WaitForSeconds(0.3f);
            if (player.CurrentCar != null || player.Busy) fails.Add($"{label}: never got out");
            else if (Vector3.Distance(player.transform.position, car.ExitPosition) > 0.9f)
                fails.Add($"{label}: stood {Vector3.Distance(player.transform.position, car.ExitPosition):F2} m from the door");
            if (car.DoorAngle > 3f) fails.Add($"{label}: door left open after getting out");
        }

        IEnumerator CarjackChecks(Game game, PlayerController player)
        {
            Vector3 origin = new Vector3(600f, 160f, 6000f);
            var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.name = "Smoke Carjack Ground";
            ground.transform.position = origin + new Vector3(0f, -0.5f, 0f);
            ground.transform.localScale = new Vector3(300f, 1f, 300f);
            game.Me.ClearWanted();
            game.Heat.DismissAll();
            bool oldOverride = GameInput.overrideEnabled;
            GameInput.overrideEnabled = true;
            GameInput.overrideMove = Vector2.zero;
            float oldHealth = player.health;

            // ---- each door class: hinged model doors, doors cut from the shell, a truck, bikes and quads ----
            var fails = new List<string>();
            string[] models = { "Mariner", "Kestrel", "Cargomax", "PalmCab" };
            float x = -60f;
            foreach (string model in models)
            {
                VehicleSpec spec = SpecWithModel(model);
                if (spec == null) { fails.Add(model + ": no spec"); continue; }
                Car car = SpawnAt(spec, model, origin + new Vector3(x, 0.2f, 0f));
                x += 12f;
                yield return new WaitForSeconds(0.5f);
                Vector3 driverSide = car.ExitPositionOf(Car.DriverSide) - car.transform.right * 2.5f - car.transform.forward * 1.5f;
                yield return EnterExitOnce(player, car, Car.DriverSide, driverSide, fails, model + "/driver");
                if (model == "Mariner")
                {
                    Vector3 farSide = car.ExitPositionOf(Car.PassengerSide) + car.transform.right * 1.2f;
                    yield return EnterExitOnce(player, car, Car.DriverSide, farSide, fails, model + "/round-the-car", true);
                    yield return EnterExitOnce(player, car, Car.PassengerSide, farSide, fails, model + "/passenger");
                }
                Tidy(car);
            }
            foreach (VehicleClass cls in new[] { VehicleClass.Motorbike, VehicleClass.Quad, VehicleClass.Bicycle })
            {
                VehicleSpec spec = Vehicles.Get(cls);
                Car car = SpawnAt(spec, spec.models[0], origin + new Vector3(x, 0.2f, 0f));
                x += 10f;
                yield return new WaitForSeconds(0.5f);
                yield return EnterExitOnce(player, car, Car.DriverSide, car.ExitPosition - car.transform.right * 2f, fails, cls + "/side");
                Tidy(car);
            }
            Check("getting in and out by the doors: walk round, door opens, sit, door shuts (cars, a truck, a cab, bikes, a quad)", fails.Count == 0, string.Join(" | ", fails));

            // ---- the controls: F or pad Y for the driver's door, G or d-pad up for the passenger's ----
            fails.Clear();
            {
                VehicleSpec spec = SpecWithModel("Mariner");
                Car car = SpawnAt(spec, "Mariner", origin + new Vector3(0f, 0.2f, 30f));
                yield return new WaitForSeconds(0.5f);
                GameInput.overrideEnabled = false;
#if ENABLE_INPUT_SYSTEM
                InputSettings settings = InputSystem.settings;
                var oldBackground = settings.backgroundBehavior;
                settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                Gamepad pad = InputSystem.AddDevice<Gamepad>("SmokeCarjackPad");
                pad.MakeCurrent();
                GameInput.forcedPad = pad;
#endif
                for (int device = 0; device < 2; device++)
                {
                    string dev = device == 0 ? "keys" : "pad";
                    for (int side = 0; side < 2; side++)
                    {
                        Vector3 at = car.ExitPositionOf(side) + car.transform.right * (side == 0 ? -1.2f : 1.2f);
                        player.Teleport(at, Quaternion.identity);
                        yield return new WaitForSeconds(0.3f);
                        int passengerOpens = car.PassengerDoorOpenCount, driverOpens = car.DoorOpenCount;
                        if (device == 0)
                        {
                            GameInput.forcedKeys = new GameInput.KeyState { fDown = side == 0, gDown = side == 1 };
                            yield return null;
                            GameInput.forcedKeys = new GameInput.KeyState();
                        }
#if ENABLE_INPUT_SYSTEM
                        else
                        {
                            InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(side == 0 ? GamepadButton.North : GamepadButton.DpadUp));
                            yield return null;
                            InputSystem.QueueStateEvent(pad, new GamepadState());
                        }
#endif
                        for (float t = 0f; t < 5f && player.CurrentCar != car; t += Time.deltaTime) yield return null;
                        yield return new WaitForSeconds(0.2f);
                        bool rightDoor = side == 0 ? car.DoorOpenCount > driverOpens && car.PassengerDoorOpenCount == passengerOpens
                            : car.PassengerDoorOpenCount > passengerOpens;
                        if (player.CurrentCar != car || !rightDoor || player.EnteredSide != side)
                            fails.Add($"{dev}/{(side == 0 ? "driver" : "passenger")}: in={player.CurrentCar == car} side={player.EnteredSide} opens d{car.DoorOpenCount - driverOpens}/p{car.PassengerDoorOpenCount - passengerOpens}");
                        // and out again with the same device
                        if (device == 0)
                        {
                            GameInput.forcedKeys = new GameInput.KeyState { fDown = true };
                            yield return null;
                            GameInput.forcedKeys = new GameInput.KeyState();
                        }
#if ENABLE_INPUT_SYSTEM
                        else
                        {
                            InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.North));
                            yield return null;
                            InputSystem.QueueStateEvent(pad, new GamepadState());
                        }
#endif
                        for (float t = 0f; t < 3f && (player.CurrentCar != null || player.Busy); t += Time.deltaTime) yield return null;
                        if (player.CurrentCar != null) { fails.Add(dev + ": exit button did nothing"); player.ExitCar(); }
                        yield return new WaitForSeconds(0.3f);
                    }
                }
                GameInput.forcedKeys = null;
#if ENABLE_INPUT_SYSTEM
                GameInput.forcedPad = null;
                InputSystem.RemoveDevice(pad);
                settings.backgroundBehavior = oldBackground;
#endif
                GameInput.overrideEnabled = true;
                Tidy(car);
            }
            Check("keyboard (F / G) and gamepad (Y / d-pad up) get in by the driver's or passenger's door and out", fails.Count == 0, string.Join(" | ", fails));

            // ---- a locked car: the handle rattles, the door stays shut ----
            {
                VehicleSpec spec = Vehicles.Get(VehicleClass.Police);
                Car car = Car.Spawn(spec, origin + new Vector3(30f, 0.2f, 30f), Quaternion.identity, 2, spec.models[0]);
                yield return new WaitForSeconds(0.5f);
                bool policeLocked = car.Locked;
                car.Locked = true;
                player.Teleport(car.ExitPosition - car.transform.right * 2f, Quaternion.identity);
                yield return new WaitForSeconds(0.3f);
                int tries = player.LockedTries;
                float maxDoor = 0f;
                player.BeginEnter(car);
                for (float t = 0f; t < 4f && (player.Busy || t < 0.1f); t += Time.deltaTime)
                {
                    maxDoor = Mathf.Max(maxDoor, car.DoorAngle);
                    yield return null;
                }
                Check("a locked car stays shut: the handle is tried, the door never opens (parked police cars are locked)",
                    policeLocked && player.CurrentCar == null && !player.Busy && player.LockedTries == tries + 1 && maxDoor < 2f,
                    $"policeLocked={policeLocked} in={player.CurrentCar != null} tries={player.LockedTries - tries} door={maxDoor:F0}");
                Tidy(car);
            }

            // ---- bailing out at speed ----
            {
                VehicleSpec spec = SpecWithModel("Mariner");
                Car car = SpawnAt(spec, "Mariner", origin + new Vector3(-100f, 0.2f, -120f));
                yield return new WaitForSeconds(0.5f);
                player.EnterCar(car);
                GameInput.overrideMove = new Vector2(0f, 1f);
                for (float t = 0f; t < 6f && car.Speed < 12f; t += Time.deltaTime) yield return null;
                GameInput.overrideMove = Vector2.zero;
                float speed = car.Speed;
                float healthBefore = player.health;
                player.BeginExit();
                bool tumbled = false;
                for (float t = 0f; t < 3f && (player.Busy || t < 0.1f); t += Time.deltaTime)
                {
                    tumbled |= player.TumbleAngle > 60f;
                    yield return null;
                }
                yield return new WaitForSeconds(0.4f);
                float apart = Vector3.Distance(player.transform.position, car.transform.position);
                Check("bailing out at speed: dive out, tumble, get hurt, and the car rolls on without you",
                    speed > PlayerController.BailOutSpeed && player.CurrentCar == null && !player.Busy && car.Driver == null && tumbled
                    && Time.time - player.BailedAt < 4f && player.health < healthBefore && apart > 4f,
                    $"speed={speed:F1} tumbled={tumbled} hurt={healthBefore - player.health:F0} apart={apart:F1}");
                player.health = oldHealth;
                Tidy(car);
            }

            // ---- carjacking a driver (with pictures), unseen by the police ----
            {
                VehicleSpec spec = SpecWithModel("Mariner");
                Car car = SpawnAt(spec, "Mariner", origin + new Vector3(60f, 0.2f, 0f));
                yield return new WaitForSeconds(0.5f);
                Occupant driver = Occupant.SeatIn(car, Occupant.Role.Civilian);
                driver.reaction = Occupant.Reaction.Flee;
                game.Me.ClearWanted();
                yield return new WaitForSeconds(0.4f);
                bool seatedFirst = driver.Seated && car.NpcDriver == driver;
                player.Teleport(car.ExitPosition - car.transform.right * 2.5f - car.transform.forward * 1f, Quaternion.identity);
                yield return new WaitForSeconds(0.3f);
                int jacks = player.Jacks;
                player.BeginEnter(car);
                bool landedOutside = false;
                float landDist = 0f;
                for (float t = 0f; t < 6f && (player.Busy || player.CurrentCar != car); t += Time.deltaTime)
                {
                    if (driver.Lying && !landedOutside)
                    {
                        Vector3 l = car.transform.InverseTransformPoint(driver.transform.position);
                        landDist = -l.x - car.Size.x * 0.5f;
                        landedOutside = landDist > 0.5f && Mathf.Abs(driver.transform.position.y - origin.y) < 0.3f;
                    }
                    yield return null;
                }
                yield return new WaitForSeconds(3.2f);
                Check("carjack: the driver is dragged out and thrown to the ground outside, the player ends up in the seat",
                    seatedFirst && driver != null && driver.Jacked && landedOutside && player.CurrentCar == car && car.NpcDriver == null && player.Jacks == jacks + 1,
                    $"seatedFirst={seatedFirst} landed={landedOutside} ({landDist:F2} m out) inSeat={player.CurrentCar == car} jacks={player.Jacks - jacks}");
                Check("a jacked driver gets up and reacts (flees, fights or pulls a gun); nobody saw it so no star",
                    driver != null && !driver.Lying && driver.ReactedWith != "" && !player.LastJackWitnessed && game.Me.Stars == 0,
                    $"reaction={(driver != null ? driver.ReactedWith : "gone")} witnessed={player.LastJackWitnessed} stars={game.Me.Stars}");
                player.ExitCar();
                yield return new WaitForSeconds(0.3f);
                Tidy(car);
                TidyPeople();
            }

            // ---- a jack in front of a cop adds a star; one behind a wall does not ----
            {
                VehicleSpec spec = SpecWithModel("Mariner");
                bool[] witnessed = new bool[2];
                int[] stars = new int[2];
                for (int round = 0; round < 2; round++)
                {
                    game.Me.ClearWanted();
                    game.Heat.DismissAll();
                    Vector3 at = origin + new Vector3(-30f + round * 60f, 0.2f, -60f);
                    Car car = SpawnAt(spec, "Mariner", at);
                    Occupant.SeatIn(car, Occupant.Role.Civilian).reaction = Occupant.Reaction.Flee;
                    // stand by first: an off-duty police car far from its player is cleared away
                    player.Teleport(car.ExitPosition - car.transform.right * 1.5f, Quaternion.identity);
                    yield return null;
                    PoliceCar cop = PoliceCar.Create(at + new Vector3(-22f, 0f, 2f), Quaternion.LookRotation(Vector3.right), game.Me);
                    game.Heat.Cops.Add(cop);
                    GameObject wall = null;
                    if (round == 1)
                    {
                        wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        wall.transform.position = at + new Vector3(-11f, 3f, 0f);
                        wall.transform.localScale = new Vector3(1f, 6f, 16f);
                    }
                    yield return new WaitForSeconds(0.6f);
                    player.Teleport(car.ExitPosition - car.transform.right * 1.5f, Quaternion.identity);
                    yield return new WaitForSeconds(0.2f);
                    player.BeginEnter(car);
                    for (float t = 0f; t < 5f && (player.Busy || player.CurrentCar != car); t += Time.deltaTime) yield return null;
                    witnessed[round] = player.LastJackWitnessed;
                    stars[round] = game.Me.Stars;
                    player.ExitCar();
                    yield return new WaitForSeconds(0.2f);
                    if (wall != null) Destroy(wall);
                    game.Heat.DismissAll();
                    Tidy(car);
                    TidyPeople();
                }
                Check("a cop who sees a carjack adds a star (one behind a wall sees nothing)",
                    witnessed[0] && stars[0] >= 1 && !witnessed[1] && stars[1] == 0,
                    $"inView: witnessed={witnessed[0]} stars={stars[0]}; behindWall: witnessed={witnessed[1]} stars={stars[1]}");
                game.Me.ClearWanted();
            }

            // ---- knocking a rider off a bike counts as a jack ----
            {
                VehicleSpec spec = Vehicles.Get(VehicleClass.Motorbike);
                Car bike = SpawnAt(spec, spec.models[0], origin + new Vector3(90f, 0.2f, 0f));
                yield return new WaitForSeconds(0.5f);
                Occupant rider = Occupant.SeatIn(bike, Occupant.Role.Civilian);
                rider.reaction = Occupant.Reaction.Flee;
                yield return new WaitForSeconds(0.3f);
                bool riding = rider.Seated && rider.Body.Riding > 0.5f;
                player.Teleport(bike.ExitPosition - bike.transform.right * 2f, Quaternion.identity);
                yield return new WaitForSeconds(0.2f);
                int jacks = player.Jacks;
                player.BeginEnter(bike);
                for (float t = 0f; t < 5f && (player.Busy || player.CurrentCar != bike); t += Time.deltaTime) yield return null;
                float off = rider != null ? Vector3.Distance(rider.transform.position, bike.transform.position) : 0f;
                Check("a rider is knocked off a bike (counts as a jack) and the player rides away on it",
                    riding && rider != null && rider.Jacked && player.Jacks == jacks + 1 && player.CurrentCar == bike && off > 1f,
                    $"riding={riding} jacked={(rider != null && rider.Jacked)} jacks={player.Jacks - jacks} on={player.CurrentCar == bike} off={off:F1}");
                player.ExitCar();
                yield return new WaitForSeconds(0.2f);
                Tidy(bike);
                TidyPeople();
            }

            // ---- people use doors too: walk up, open, climb in, close; and out again ----
            {
                VehicleSpec spec = SpecWithModel("Kestrel");
                Car car = SpawnAt(spec, "Kestrel", origin + new Vector3(0f, 0.2f, 60f));
                yield return new WaitForSeconds(0.5f);
                player.Teleport(origin + new Vector3(0f, 0.2f, 40f), Quaternion.identity);
                Occupant walker = Occupant.Create(Occupant.Role.Civilian, car.ExitPosition - car.transform.right * 4f + car.transform.forward * 2f, Quaternion.identity);
                walker.GetIn(car);
                float inDoor = 0f;
                for (float t = 0f; t < 7f && !(walker.Seated && !walker.Busy); t += Time.deltaTime) { inDoor = Mathf.Max(inDoor, car.DoorAngle); yield return null; }
                bool inOk = walker.Seated && car.NpcDriver == walker && car.DoorAngle < 3f && inDoor > 45f;
                string inNote = $"in: seated={walker.Seated} door max {inDoor:F0} now {car.DoorAngle:F0}";
                yield return new WaitForSeconds(0.3f);
                walker.GetOut();
                float outDoor = 0f;
                for (float t = 0f; t < 4f && (walker.Busy || t < 0.1f); t += Time.deltaTime) { outDoor = Mathf.Max(outDoor, car.DoorAngle); yield return null; }
                float stand = Vector3.Distance(walker.transform.position, car.ExitPosition);
                bool outOk = !walker.Seated && car.NpcDriver == null && car.DoorAngle < 3f && outDoor > 45f && stand < 0.6f;
                Check("a person walks to a car, opens the door, gets in and shuts it, then gets out the same way",
                    inOk && outOk, inNote + $"; out: door max {outDoor:F0} now {car.DoorAngle:F0} stand {stand:F2} m");
                Tidy(car);
                TidyPeople();
            }

            // ---- a police officer gets out to chase a suspect on foot, and back in when they drive off ----
            {
                game.Me.ClearWanted();
                game.Heat.DismissAll();
                Vector3 at = origin + new Vector3(40f, 0.2f, 90f);
                player.Teleport(at, Quaternion.identity);
                PoliceCar cop = PoliceCar.Create(at + new Vector3(-9f, 0f, 0f), Quaternion.LookRotation(Vector3.right), game.Me);
                game.Heat.Cops.Add(cop);
                yield return new WaitForSeconds(0.4f);
                game.Me.SetStars(1);
                bool officerSeated = cop.Officer != null && cop.Officer.Seated;
                bool gotOut = false;
                float copDoor = 0f;
                for (float t = 0f; t < 6f && !gotOut; t += Time.deltaTime)
                {
                    copDoor = Mathf.Max(copDoor, cop.Car.DoorAngle);
                    gotOut = cop.Officer != null && cop.Officer.phase == Occupant.Phase.OnFoot && cop.FootChases > 0;
                    yield return null;
                }
                // the suspect jumps in a car: the officer runs back to the cruiser and gets in
                VehicleSpec spec = SpecWithModel("Mariner");
                Car getaway = SpawnAt(spec, "Mariner", at + new Vector3(0f, 0f, 8f));
                yield return new WaitForSeconds(0.3f);
                player.EnterCar(getaway);
                bool backIn = false;
                for (float t = 0f; t < 10f && !backIn; t += Time.deltaTime)
                {
                    backIn = cop != null && cop.Officer != null && cop.Officer.Seated && !cop.Officer.Busy;
                    yield return null;
                }
                Check("a police officer gets out of the cruiser (door opens) to chase on foot, and gets back in when the suspect drives",
                    officerSeated && gotOut && copDoor > 45f && backIn,
                    $"seated={officerSeated} out={gotOut} door={copDoor:F0} backIn={backIn}");
                player.ExitCar();
                game.Me.ClearWanted();
                game.Heat.DismissAll();
                yield return new WaitForSeconds(0.2f);
                Tidy(getaway);
                TidyPeople();
            }

            Destroy(ground);
            yield return JackPictures(game, player);
            GameInput.overrideMove = Vector2.zero;
            GameInput.overrideEnabled = oldOverride;
            player.health = player.maxHealth;
            player.Teleport(game.City.PlayerSpawn, Quaternion.identity);
            yield return null;
        }

        /// <summary>Three pictures of a carjack on a city street: the door open, the driver thrown out, the player in the seat.</summary>
        /// <summary>
        /// Drivers in plain view: passing traffic shows its drivers while it moves (pooled, posed once, cheap); drivers and
        /// officers at the wheel can be punched through the window or the open door and shot, flinch, take damage and bail out.
        /// </summary>
        IEnumerator DriverChecks(Game game, PlayerController player)
        {
            game.Me.ClearWanted();
            game.Heat.DismissAll();
            Camera cam = Camera.main;

            // ---- traffic: drivers at the wheel of moving cars near the camera, none far away ----
            if (game.Roads != null && cam != null)
            {
                bool oldFrozen = game.Roads.frozen;
                game.Roads.frozen = false;
                player.Teleport(Traffic.Node(2, 2) + new Vector3(6f, 0.2f, 6f), Quaternion.identity);
                // let the camera catch up with the teleport first (traffic detail is judged from the camera)
                yield return new WaitForSeconds(0.6f);
                // traffic spawns out of sight: send a few cars of different models up each road towards this junction
                string[] models = { "Mariner", "PalmCab", "Pipsqueak", "Landstrider" };
                for (int dir = 0; dir < 4; dir++)
                {
                    int si = 2 - Traffic.NextI(0, dir), sj = 2 - Traffic.NextJ(0, dir);
                    if (!Traffic.Valid(si, sj)) continue;
                    VehicleSpec ms = SpecWithModel(models[dir]);
                    Vector3 from = Vector3.Lerp(Traffic.Node(si, sj), Traffic.Node(2, 2), 0.55f) + Traffic.Right(dir) * Traffic.LaneOffset;
                    game.Roads.Cars.Add(TrafficCar.Create(game.Roads, ms, Vehicles.PickPaint(ms), from, dir, 2, 2, models[dir]));
                }
                int sampled = 0, near = 0, shown = 0, moving = 0, far = 0, farShown = 0;
                float hipMax = 0f;
                string bad = "";
                float t0 = Time.realtimeSinceStartup; int f0 = Time.frameCount;
                for (float t = 0f; t < 6f; t += Time.deltaTime)
                {
                    yield return null;
                    if (Time.frameCount % 10 != 0) continue;
                    sampled++;
                    Vector3 eye = cam.transform.position;
                    foreach (TrafficCar tc in game.Roads.Cars)
                    {
                        if (tc == null || !tc.HasCabin) continue;
                        float d = Vector3.Distance(eye, tc.transform.position);
                        if (d < TrafficCar.DriverRange - 15f)
                        {
                            near++;
                            CharacterAnimator body = tc.DriverBody;
                            if (body != null && body.gameObject.activeInHierarchy)
                            {
                                shown++;
                                if (tc.Speed > 2f) moving++;
                                Cabin c = tc.Cabin;
                                float hip = Vector3.Distance(body.Hips.position, c.seat.position + c.seat.parent.up * CharacterAnimator.HipClearance * c.scale);
                                hipMax = Mathf.Max(hipMax, hip);
                                if (hip > 0.04f && bad.Length < 200) bad += $" {tc.ModelName}:hip{hip:F3}";
                            }
                            else if (bad.Length < 200) bad += $" {tc.ModelName}@{d:F0}m:no-driver";
                        }
                        else if (d > TrafficCar.DriverRange + 25f) { far++; if (tc.DriverBody != null) farShown++; }
                    }
                }
                float fps = (Time.frameCount - f0) / Mathf.Max(0.01f, Time.realtimeSinceStartup - t0);
                Debug.Log($"SMOKE INFO: traffic drivers fps={fps:F0} bodies built={TrafficDrivers.Built} in use={TrafficDrivers.InUse}");
                Check("traffic cars show their driver at the wheel while moving (hips on the seat as the car drives)",
                    near > 0 && shown == near && moving > 0 && hipMax <= 0.04f, $"samples={sampled} near={near} shown={shown} moving={moving} hip<={hipMax:F3}{bad}");
                Check("distant traffic draws no driver, and driver bodies are pooled", farShown == 0 && TrafficDrivers.Built <= 30,
                    $"far={far} farShown={farShown} built={TrafficDrivers.Built} inUse={TrafficDrivers.InUse}");

                // a driver in passing traffic can be shot through the glass
                TrafficCar target = null;
                float targetD = 1e9f;
                foreach (TrafficCar tc in game.Roads.Cars)
                {
                    if (tc == null || tc.DriverBody == null) continue;
                    float d = Vector3.Distance(tc.transform.position, player.transform.position);
                    if (d < targetD) { targetD = d; target = tc; }
                }
                game.Roads.frozen = true;
                if (target != null)
                {
                    Weapons arms0 = game.Arms;
                    int[] keep0 = (int[])arms0.Ammo.Clone(); Weapons.Kind cur0 = arms0.Current;
                    arms0.Give(Weapons.Kind.Pistol, 5);
                    player.Teleport(target.transform.position - target.transform.right * 5f + Vector3.up * 0.1f, Quaternion.LookRotation(target.transform.right));
                    yield return new WaitForSeconds(0.6f);
                    Vector3 aim = target.DriverBody.Hips.position + target.transform.up * 0.45f;
                    int before = arms0.ShotsOnPeople;
                    arms0.FireAt(aim);
                    yield return new WaitForSeconds(0.3f);
                    Occupant hitOne = null;
                    foreach (Occupant o in Occupant.All) if (o != null && o.HitsTaken > 0 && o.HitBy == "shot") hitOne = o;
                    Check("a traffic car's driver can be shot through the window (the car becomes a real one, the driver is hurt)",
                        arms0.ShotsOnPeople == before + 1 && hitOne != null && hitOne.health < 100f, $"shots={arms0.ShotsOnPeople - before} hit={(hitOne != null ? hitOne.health.ToString("F0") : "none")}");
                    arms0.SetAmmo(keep0); arms0.Select(cur0);
                    yield return new WaitForSeconds(0.5f);
                    foreach (Car c in new List<Car>(Car.All)) if (c != null && c.Driver == null && Vector3.Distance(c.transform.position, player.transform.position) < 15f) Tidy(c);
                    TidyPeople();
                }
                else Check("a traffic car's driver can be shot through the window (the car becomes a real one, the driver is hurt)", false, "no traffic car with a driver near");
                game.Roads.frozen = oldFrozen;
                game.Me.ClearWanted();
                game.Heat.DismissAll();
            }

            // ---- punched through the window, shot, flinch, damage, bail out: a civilian, a gang driver and an officer ----
            Vector3 origin = new Vector3(-600f, 160f, 6000f);
            var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.name = "Smoke Driver Ground";
            ground.transform.position = origin + new Vector3(0f, -0.5f, 0f);
            ground.transform.localScale = new Vector3(200f, 1f, 200f);
            ground.GetComponent<Renderer>().enabled = false;
            Weapons arms = game.Arms;
            int[] keep = (int[])arms.Ammo.Clone();
            Weapons.Kind cur = arms.Current;

            // punch: civilian at the wheel of a parked car, window down
            {
                Car car = SpawnAt(SpecWithModel("Mariner"), "Mariner", origin);
                yield return null;
                Occupant npc = Occupant.SeatIn(car, Occupant.Role.Civilian);
                npc.reaction = Occupant.Reaction.Flee;
                arms.Select(Weapons.Kind.Unarmed);
                Vector3 stand = car.transform.TransformPoint(new Vector3(-(car.Size.x * 0.5f + 0.45f), 0f, car.transform.InverseTransformPoint(npc.Body.Hips.position).z));
                player.Teleport(stand + Vector3.up * 0.1f, Quaternion.LookRotation(car.transform.right));
                yield return new WaitForSeconds(0.7f);
                float flinch = 0f;
                int landed = arms.PunchesLanded;
                bool punched = arms.Punch();
                for (float t = 0f; t < 0.3f; t += Time.deltaTime) { yield return null; flinch = Mathf.Max(flinch, npc.FlinchAngle); }
                for (float t = 0f; t < 4f && npc.phase != Occupant.Phase.OnFoot; t += Time.deltaTime) yield return null;
                yield return new WaitForSeconds(0.3f);
                Check("a driver can be punched through the open window: damage, a flinch, and they bail out",
                    punched && arms.PunchesLanded == landed + 1 && npc.health < 100f && flinch > 3f && npc.BailedOut && npc.phase == Occupant.Phase.OnFoot && !npc.Seated && car.NpcDriver == null && npc.ReactedWith != "",
                    $"punched={punched} hp={npc.health:F0} flinch={flinch:F1}deg bailed={npc.BailedOut} phase={npc.phase} react={npc.ReactedWith}");
                // with the window up and the door shut, the fist stops at the glass
                Occupant npc2 = Occupant.SeatIn(car, Occupant.Role.Civilian);
                car.WindowDown[Car.DriverSide] = false;
                yield return new WaitForSeconds(0.6f);
                bool through = arms.Punch();
                yield return null;
                car.SetDoor(Car.DriverSide, true);
                yield return new WaitForSeconds(0.6f);
                bool door = arms.Punch();
                yield return new WaitForSeconds(0.2f);
                Check("a closed window stops a punch; an open door lets it in", !through && door && npc2.HitsTaken == 1, $"window={through} door={door} hits={npc2.HitsTaken}");
                Tidy(car);
                TidyPeople();
                game.Me.ClearWanted();
                game.Heat.DismissAll();
            }

            // shot: through the windscreen; the first bullet makes them flinch and bail, more kill
            {
                Car car = SpawnAt(SpecWithModel("Brawler"), "Brawler", origin + new Vector3(20f, 0f, 0f));
                yield return null;
                Occupant npc = Occupant.SeatIn(car, Occupant.Role.Gang);
                npc.reaction = Occupant.Reaction.Flee;
                arms.Give(Weapons.Kind.Pistol, 20);
                player.Teleport(car.transform.position + car.transform.forward * 7f + Vector3.up * 0.1f, Quaternion.LookRotation(-car.transform.forward));
                yield return new WaitForSeconds(0.7f);
                float flinch = 0f;
                arms.FireAt(npc.Body.Hips.position + car.transform.up * 0.45f);
                for (float t = 0f; t < 0.3f; t += Time.deltaTime) { yield return null; flinch = Mathf.Max(flinch, npc.FlinchAngle); }
                float hp1 = npc.health;
                for (float t = 0f; t < 4f && npc.phase != Occupant.Phase.OnFoot; t += Time.deltaTime) yield return null;
                Check("a driver can be shot through the windscreen: damage, a flinch, and they bail out",
                    hp1 < 100f && npc.HitBy == "shot" && flinch > 3f && npc.BailedOut && npc.phase == Occupant.Phase.OnFoot,
                    $"hp={hp1:F0} by={npc.HitBy} flinch={flinch:F1}deg bailed={npc.BailedOut} phase={npc.phase}");
                for (int i = 0; i < 12 && !npc.Dead; i++)
                {
                    yield return new WaitForSeconds(0.5f);
                    if (npc == null) break;
                    arms.FireAt(npc.Body.Hips.position + Vector3.up * 0.4f);
                }
                yield return new WaitForSeconds(0.8f);
                Check("enough bullets kill them: they fall and stay down", npc != null && npc.Dead && npc.Lying, $"dead={(npc != null && npc.Dead)} hp={(npc != null ? npc.health : -1f):F0}");
                Tidy(car);
                TidyPeople();
                game.Me.ClearWanted();
                game.Heat.DismissAll();
            }

            // an officer at the wheel: a punch is assault on the police, and they get out and draw
            {
                Car car = SpawnAt(Vehicles.Get(VehicleClass.Police), "PoliceCruiser", origin + new Vector3(40f, 0f, 0f));
                yield return null;
                Occupant cop = Occupant.SeatIn(car, Occupant.Role.Cop);
                arms.Select(Weapons.Kind.Unarmed);
                Vector3 stand = car.transform.TransformPoint(new Vector3(-(car.Size.x * 0.5f + 0.45f), 0f, car.transform.InverseTransformPoint(cop.Body.Hips.position).z));
                player.Teleport(stand + Vector3.up * 0.1f, Quaternion.LookRotation(car.transform.right));
                yield return new WaitForSeconds(0.7f);
                float flinch = 0f;
                bool punched = arms.Punch();
                for (float t = 0f; t < 0.3f; t += Time.deltaTime) { yield return null; flinch = Mathf.Max(flinch, cop.FlinchAngle); }
                for (float t = 0f; t < 4f && cop.phase != Occupant.Phase.OnFoot; t += Time.deltaTime) yield return null;
                yield return new WaitForSeconds(0.6f);
                Check("an officer at the wheel can be punched: flinch, damage, two stars, and they get out and draw",
                    punched && cop.health < 100f && flinch > 3f && cop.BailedOut && game.Me.Stars >= 2 && cop.ReactedWith == "weapon",
                    $"punched={punched} hp={cop.health:F0} flinch={flinch:F1} bailed={cop.BailedOut} stars={game.Me.Stars} react={cop.ReactedWith}");
                Tidy(car);
                TidyPeople();
                game.Me.ClearWanted();
                game.Heat.DismissAll();
            }
            arms.SetAmmo(keep);
            arms.Select(cur);
            Destroy(ground);

            yield return DriverPictures(game, player);
        }

        /// <summary>Pictures: the player driving in plain view, and a passing traffic car with its driver at the wheel.</summary>
        IEnumerator DriverPictures(Game game, PlayerController player)
        {
            Camera cam = Camera.main;
            if (cam == null) yield break;
            float oldHour = game.Clock != null ? game.Clock.hour : 12f;
            bool oldClockFrozen = game.Clock != null && game.Clock.frozen;
            if (game.Clock != null) { game.Clock.SetHour(16.5f); game.Clock.frozen = true; }
            bool oldTraffic = game.Roads != null && game.Roads.frozen;
            if (game.Roads != null) game.Roads.frozen = true;

            Vector3 node = Traffic.Node(3, 3);
            Vector3 at = node + new Vector3(-30f, 0.1f, -2.5f);
            Car car = SpawnAt(SpecWithModel("Mariner"), "Mariner", at);
            car.transform.rotation = Quaternion.LookRotation(Vector3.right);
            yield return null;
            player.Teleport(car.ExitPosition, Quaternion.identity);
            player.EnterCar(car);
            yield return new WaitForSeconds(0.5f);
            // rolling along the street
            if (car.Body != null) car.Body.linearVelocity = car.transform.forward * 6f;
            yield return new WaitForSeconds(0.35f);
            Vector3 seat = car.SeatPosition;
            // the pose is applied in LateUpdate; a picture taken from a coroutine must apply it first
            player.Body.ApplyRidePose();
            Texture2D drive = RenderView(cam, seat - car.transform.right * 2.4f + car.transform.forward * 1.9f + Vector3.up * 1.15f,
                seat + Vector3.up * 0.85f, 44f, 1600, 1000);
            SaveShot(drive, "carjack_4_player_driving.png");
            // a cutaway with the driver's door hidden, to judge the seated pose itself
            var hidden = new List<Renderer>();
            if (car.DoorPivot(Car.DriverSide) != null)
                foreach (Renderer r in car.DoorPivot(Car.DriverSide).GetComponentsInChildren<Renderer>())
                    if (r.enabled) { r.enabled = false; hidden.Add(r); }
            player.Body.ApplyRidePose();
            Texture2D cut = RenderView(cam, seat - car.transform.right * 3.2f + car.transform.forward * 0.4f + Vector3.up * 1.0f,
                seat + Vector3.up * 0.7f + car.transform.forward * 0.3f, 40f, 1600, 1000);
            SaveShot(cut, "carjack_debug_cutaway.png");
            foreach (Renderer r in hidden) r.enabled = true;
            // and the body on its own, side and front, to judge the pose (arms, legs, lean)
            var carParts = new List<Renderer>();
            foreach (Renderer r in car.GetComponentsInChildren<Renderer>()) if (r.enabled) { r.enabled = false; carParts.Add(r); }
            player.Body.ApplyRidePose();
            SaveShot(RenderView(cam, seat - car.transform.right * 2.6f + Vector3.up * 0.8f, seat + Vector3.up * 0.7f, 40f, 1000, 800), "carjack_debug_body_side.png");
            player.Body.ApplyRidePose();
            SaveShot(RenderView(cam, seat + car.transform.forward * 2.6f + Vector3.up * 0.9f, seat + Vector3.up * 0.7f, 40f, 1000, 800), "carjack_debug_body_front.png");
            foreach (Renderer r in carParts) r.enabled = true;
            CharacterAnimator me = player.Body;
            Debug.Log($"SMOKE INFO: driving pose recline={me.ContactRecline:F0} hip={me.ContactHip:F3} hand={me.ContactHand:F3} head={me.ContactHeadClear:F3} foot={me.ContactFoot:F3} scale={car.CabinScale:F2}");
            player.ExitCar();
            yield return new WaitForSeconds(0.2f);
            Tidy(car);
            TidyPeople();

            if (game.Roads != null)
            {
                VehicleSpec spec = SpecWithModel("PalmCab");
                TrafficCar tc = TrafficCar.Create(game.Roads, spec, Vehicles.PickPaint(spec), node + new Vector3(-22f, 0f, -Traffic.LaneOffset), 0, 3, 3, "PalmCab");
                tc.SetDetail(10f);
                yield return null;
                Vector3 p = tc.transform.position;
                Vector3 head = tc.DriverBody != null ? tc.DriverBody.Hips.position + tc.transform.up * 0.4f : p + Vector3.up * 1.0f;
                Texture2D pic = RenderView(cam, head - tc.transform.right * 3.4f + tc.transform.forward * 2.4f + Vector3.up * 0.35f,
                    head - tc.transform.forward * 0.3f, 46f, 1600, 1000);
                SaveShot(pic, "carjack_5_traffic_driver.png");
                Debug.Log($"SMOKE INFO: traffic picture driver={(tc.DriverBody != null)} active={(tc.DriverBody != null && tc.DriverBody.gameObject.activeInHierarchy)} at {(tc.DriverBody != null ? tc.transform.InverseTransformPoint(tc.DriverBody.Hips.position).ToString("F2") : "-")}");
                Destroy(tc.gameObject);
            }
            Debug.Log("SMOKE INFO: driver pictures saved");
            if (game.Roads != null) game.Roads.frozen = oldTraffic;
            if (game.Clock != null) { game.Clock.SetHour(oldHour); game.Clock.frozen = oldClockFrozen; }
        }

        IEnumerator JackPictures(Game game, PlayerController player)
        {
            Camera cam = Camera.main;
            if (cam == null) yield break;
            float oldHour = game.Clock != null ? game.Clock.hour : 12f;
            bool oldClockFrozen = game.Clock != null && game.Clock.frozen;
            if (game.Clock != null) { game.Clock.SetHour(16.5f); game.Clock.frozen = true; }
            bool oldTraffic = game.Roads != null && game.Roads.frozen;
            if (game.Roads != null) game.Roads.frozen = true;
            game.Me.ClearWanted();
            game.Heat.DismissAll();

            Vector3 node = Traffic.Node(3, 3);
            Vector3 at = node + new Vector3(-30f, 0.1f, -2.5f);
            VehicleSpec spec = SpecWithModel("Mariner");
            Car car = Car.Spawn(spec, at, Quaternion.LookRotation(Vector3.right), 3, "Mariner");
            car.Locked = false;
            player.Teleport(car.ExitPosition - car.transform.right * 3f - car.transform.forward * 2f, Quaternion.identity);
            yield return new WaitForSeconds(0.8f);
            Occupant driver = Occupant.SeatIn(car, Occupant.Role.Civilian);
            driver.reaction = Occupant.Reaction.Flee;
            yield return new WaitForSeconds(0.5f);

            Texture2D[] pics = new Texture2D[3];
            Vector3 eye() => car.transform.position - car.transform.right * 6.5f - car.transform.forward * 4.2f + Vector3.up * 2.0f;
            Vector3 look() => car.ExitPosition + car.transform.forward * 0.4f + Vector3.up * 0.7f;
            player.BeginEnter(car);
            for (float t = 0f; t < 6f && (player.Busy || player.CurrentCar != car); t += Time.deltaTime)
            {
                if (pics[0] == null && car.DoorAngle > 40f && driver != null && driver.Seated)
                    pics[0] = RenderView(cam, eye(), look(), 42f, 1600, 1000);
                if (pics[1] == null && driver != null && driver.Lying)
                {
                    yield return null;
                    pics[1] = RenderView(cam, eye() - car.transform.forward * 1.5f, look() - car.transform.right * 1.2f, 46f, 1600, 1000);
                }
                if (pics[2] == null && pics[1] != null && player.Busy && player.Body.Seated > 0.9f
                    && Vector3.Distance(player.transform.position, car.SeatPosition + car.transform.up * Occupant.SeatLift) < 0.15f)
                    pics[2] = RenderView(cam, car.ExitPosition - car.transform.right * 2.4f + car.transform.forward * 1.4f + Vector3.up * 1.45f,
                        car.SeatPosition + Vector3.up * 0.75f, 42f, 1600, 1000);
                yield return null;
            }
            int got = 0;
            string[] names = { "carjack_1_door_open.png", "carjack_2_driver_out.png", "carjack_3_player_seated.png" };
            for (int i = 0; i < 3; i++) if (pics[i] != null) { SaveShot(pics[i], names[i]); got++; }
            Debug.Log("SMOKE INFO: carjack pictures " + got + "/3");

            player.ExitCar();
            yield return new WaitForSeconds(0.2f);
            Tidy(car);
            TidyPeople();
            if (game.Roads != null) game.Roads.frozen = oldTraffic;
            if (game.Clock != null) { game.Clock.SetHour(oldHour); game.Clock.frozen = oldClockFrozen; }
        }
    }
}
