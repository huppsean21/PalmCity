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
    /// Playtest fixes (rain): brake rotors and rims never glow; few parked cars are locked and a locked one says so
    /// loudly and plainly; getting in and out works in the rain with keys and pad; and the pad drives GTA V style
    /// (RT accelerate, LT brake then reverse, left stick steer, right stick camera only) on Xbox and PlayStation layouts.
    /// </summary>
    public partial class SmokeTest
    {
        /// <summary>Brightest glow (emission luminance) on anything at a wheel: the rims, discs, calipers, or any lamp-like part at a hub.</summary>
        static float WheelGlow(Car car, out string where)
        {
            where = "";
            float max = 0f;
            var hubs = new List<Vector3>();
            foreach (Transform w in car.SpinWheels) if (w != null) hubs.Add(w.position);
            foreach (Renderer r in car.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null || !r.enabled) continue;
                string n = r.name.ToLowerInvariant();
                bool atWheel = CarModel.IsBrakeHardware(n) || n.Contains("wheel");
                for (Transform t = r.transform; t != null && t != car.transform && !atWheel; t = t.parent)
                    foreach (Transform w in car.SpinWheels) if (t == w) { atWheel = true; break; }
                if (!atWheel)
                    foreach (Vector3 hub in hubs)
                        if (Vector3.Distance(r.bounds.center, hub) < 0.4f && r.bounds.size.magnitude < 1.2f) { atWheel = true; break; }
                if (!atWheel) continue;
                foreach (Material m in r.sharedMaterials)
                {
                    if (m == null || !m.HasProperty("_EmissionColor") || !m.IsKeywordEnabled("_EMISSION")) continue;
                    Color e = m.GetColor("_EmissionColor");
                    float lum = 0.2126f * e.r + 0.7152f * e.g + 0.0722f * e.b;
                    if (lum > max) { max = lum; where = r.name + ":" + m.name; }
                }
            }
            return max;
        }

#if ENABLE_INPUT_SYSTEM
        /// <summary>Writes triggers, sticks and A into any pad layout (Xbox or PlayStation HID formats alike).</summary>
        static void PadWrite(Gamepad pad, float lt = 0f, float rt = 0f, Vector2 ls = default, Vector2 rs = default, bool north = false)
        {
            using (StateEvent.From(pad, out InputEventPtr ev))
            {
                pad.leftTrigger.WriteValueIntoEvent(lt, ev);
                pad.rightTrigger.WriteValueIntoEvent(rt, ev);
                pad.leftStick.WriteValueIntoEvent(ls, ev);
                pad.rightStick.WriteValueIntoEvent(rs, ev);
                pad.buttonNorth.WriteValueIntoEvent(north ? 1f : 0f, ev);
                InputSystem.QueueEvent(ev);
            }
        }
#endif

        IEnumerator RainEntryChecks(Game game, PlayerController player)
        {
            game.Me.ClearWanted();
            game.Heat.DismissAll();
            Vector3 origin = new Vector3(1800f, 200f, 7600f);
            var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.name = "Smoke Rain Ground";
            ground.transform.position = origin + new Vector3(0f, -0.5f, 0f);
            ground.transform.localScale = new Vector3(500f, 1f, 500f);
            ground.GetComponent<Renderer>().sharedMaterial = Prims.Mat(new Color(0.16f, 0.16f, 0.17f));
            Physics.SyncTransforms();

            Weather weather = Weather.Instance;
            WeatherKind oldWeather = weather != null ? weather.Current : WeatherKind.Clear;
            bool oldCycle = weather != null && weather.autoCycle;
            float oldHour = game.Clock.hour;
            if (weather != null) { weather.autoCycle = false; weather.Set(WeatherKind.Rain, true); }
            game.Clock.hour = 20.5f;
            player.Teleport(origin + new Vector3(0f, 0.2f, -12f), Quaternion.identity);
            yield return new WaitForSeconds(0.6f);
            Check("rain is falling for these checks", weather != null && weather.Current == WeatherKind.Rain && weather.RainAmount > 0.5f,
                weather == null ? "no weather" : $"rain={weather.RainAmount:F2}");

            // ---- 1. brake rotors: dark metal on every model, parked and cruising ----
            var glowing = new List<string>();
            int models = 0;
            float x = -200f;
            foreach (VehicleSpec spec in Vehicles.All)
            {
                foreach (string model in spec.models)
                {
                    Car car = Car.Spawn(spec, origin + new Vector3(x, 0.3f, 60f), Quaternion.identity, 0, model);
                    x += 8f;
                    models++;
                    float g = WheelGlow(car, out string where);
                    if (g > 0.02f) glowing.Add($"{model} {where}={g:F2}");
                    Tidy(car);
                }
            }
            yield return null;
            Check("brake rotors and rims never glow on a parked car (every model, wheel emission ~0)", models > 0 && glowing.Count == 0,
                $"models={models} " + string.Join(" | ", glowing));

            {
                Car cruiser = Car.Spawn(SpecWithModel("Mariner"), origin + new Vector3(-60f, 0.3f, -120f), Quaternion.identity, 0, "Mariner");
                cruiser.Locked = false;
                yield return new WaitForSeconds(0.4f);
                cruiser.ai = true;
                cruiser.AiInput.Set(0f, 1f, 0f, false);
                float maxGlow = 0f, top = 0f;
                string where = "";
                for (float t = 0f; t < 3f; t += Time.deltaTime)
                {
                    maxGlow = Mathf.Max(maxGlow, WheelGlow(cruiser, out string w)); if (w != "") where = w;
                    top = Mathf.Max(top, cruiser.Speed);
                    yield return null;
                }
                cruiser.AiInput.Set(0f, 0f, 1f, false);   // hard braking
                for (float t = 0f; t < 1.5f; t += Time.deltaTime)
                {
                    maxGlow = Mathf.Max(maxGlow, WheelGlow(cruiser, out string w)); if (w != "") where = w;
                    yield return null;
                }
                cruiser.ai = false;
                Check("brake rotors stay dark while cruising and under hard braking", top > 5f && maxGlow <= 0.02f,
                    $"top={top:F1} glow={maxGlow:F2} {where}");
                Tidy(cruiser);
            }

            // before / after pictures in the rain at night: three models that name their discs "brake_disc"
            Camera cam = Camera.main;
            string[] discModels = { "Caravel", "Mariner", "Vortex" };
            for (int pass = 0; pass < 2; pass++)
            {
                CarModel.ReproduceRotorGlowForTest = pass == 0;
                var row = new List<Car>();
                float glow = 0f;
                for (int i = 0; i < discModels.Length; i++)
                {
                    VehicleSpec spec = SpecWithModel(discModels[i]);
                    if (spec == null) continue;
                    Car c = Car.Spawn(spec, origin + new Vector3(i * 6f, 0.3f, 0f), Quaternion.identity, 0, discModels[i]);
                    c.Locked = false;
                    row.Add(c);
                    glow = Mathf.Max(glow, WheelGlow(c, out _));
                }
                CarModel.ReproduceRotorGlowForTest = false;
                yield return new WaitForSeconds(0.8f);
                if (pass == 0)
                    Check("the old rule really made the discs glow (the check above would have caught it)", glow > 0.3f, $"glow={glow:F2}");
                if (cam != null)
                {
                    Vector3 mid = origin + new Vector3(6f, 0.5f, 0f);
                    Texture2D pic = RenderView(cam, mid + new Vector3(-8.5f, 1.4f, -4.5f), mid + new Vector3(0f, 0.1f, 0f), 48f, 1600, 900);
                    SaveShot(pic, pass == 0 ? "rain_rotors_before.png" : "rain_rotors_after.png");
                    Object.Destroy(pic);
                }
                foreach (Car c in row) Tidy(c);
                yield return null;
            }

            // ---- 2. locked cars: few of them, and a clear rattle and "Locked" when you try one ----
            {
                int parked = game.City.CarSpawns.Count, locked = 0;
                foreach (Car c in Object.FindObjectsByType<Car>(FindObjectsSortMode.None))
                    if (c != null && c.Locked && c.Spec != null && c.Spec.cls != VehicleClass.Police && c.Driver == null && c.NpcDriver == null)
                        locked++;
                Check("few parked cars are locked, as in San Andreas (no more than 1 in 12)", Game.LockedParkedChance <= 0.05f && locked * 12 <= Mathf.Max(12, parked),
                    $"chance={Game.LockedParkedChance:F2} locked={locked} parked={parked}");
            }

#if ENABLE_INPUT_SYSTEM
            InputSettings settings = InputSystem.settings;
            var oldBackground = settings.backgroundBehavior;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            Gamepad pad = InputSystem.AddDevice<Gamepad>("SmokeRainPad");
            pad.MakeCurrent();
            GameInput.forcedPad = pad;
#endif
            GameInput.overrideEnabled = false;
            {
                Car car = SpawnAt(SpecWithModel("Mariner"), "Mariner", origin + new Vector3(30f, 0.3f, 30f));
                car.Locked = true;
                yield return new WaitForSeconds(0.5f);
                var fails = new List<string>();
                for (int device = 0; device < 2; device++)
                {
                    string dev = device == 0 ? "keys" : "pad";
                    player.Teleport(car.ExitPosition - car.transform.right * 1.5f, Quaternion.identity);
                    yield return new WaitForSeconds(0.3f);
                    int tries = player.LockedTries, rattles = player.LockRattles;
                    if (device == 0) { GameInput.forcedKeys = new GameInput.KeyState { fDown = true }; yield return null; GameInput.forcedKeys = new GameInput.KeyState(); }
#if ENABLE_INPUT_SYSTEM
                    else { PadWrite(pad, north: true); yield return null; PadWrite(pad); }
#endif
                    string hint = null;
                    float hintAt = -1f, start = Time.time, maxDoor = 0f;
                    for (float t = 0f; t < 5f && (player.Busy || t < 0.1f || player.LockedTries == tries); t += Time.deltaTime)
                    {
                        if (hint == null && game.Hud.ActiveHint != null && player.LockedTries > tries) { hint = game.Hud.ActiveHint; hintAt = Time.time - start; }
                        maxDoor = Mathf.Max(maxDoor, car.DoorAngle);
                        yield return null;
                    }
                    if (hint == null && game.Hud.ActiveHint != null) hint = game.Hud.ActiveHint;
                    if (player.CurrentCar != null) { fails.Add(dev + ": got into a locked car"); player.ExitCar(); }
                    if (player.LockedTries != tries + 1) fails.Add($"{dev}: tries={player.LockedTries - tries}");
                    if (player.LockRattles - rattles < 3) fails.Add($"{dev}: rattles={player.LockRattles - rattles}");
                    if (hint != "Locked") fails.Add($"{dev}: hint='{hint}'");
                    if (maxDoor > 2f) fails.Add($"{dev}: door opened {maxDoor:F0}");
                    yield return new WaitForSeconds(0.4f);
                }
                Check("a locked car in the rain: loud handle rattle (3x, vol>=0.8) and a big \"Locked\" hint, keys and pad",
                    fails.Count == 0 && PlayerController.LockRattleVolume >= 0.8f, string.Join(" | ", fails));
                Tidy(car);
            }

            // ---- 3. in and out in the rain, keys (F / G) and pad (Y / d-pad up), both doors ----
            {
                var fails = new List<string>();
                Car car = SpawnAt(SpecWithModel("Mariner"), "Mariner", origin + new Vector3(-30f, 0.3f, 30f));
                yield return new WaitForSeconds(0.5f);
                for (int device = 0; device < 2; device++)
                {
                    string dev = device == 0 ? "keys" : "pad";
                    for (int side = 0; side < 2; side++)
                    {
                        player.Teleport(car.ExitPositionOf(side) + car.transform.right * (side == 0 ? -1.2f : 1.2f), Quaternion.identity);
                        yield return new WaitForSeconds(0.3f);
                        if (device == 0) { GameInput.forcedKeys = new GameInput.KeyState { fDown = side == 0, gDown = side == 1 }; yield return null; GameInput.forcedKeys = new GameInput.KeyState(); }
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
                        if (player.CurrentCar != car || player.EnteredSide != side)
                            fails.Add($"{dev}/{(side == 0 ? "driver" : "passenger")}: in={player.CurrentCar == car} side={player.EnteredSide}");
                        if (device == 0) { GameInput.forcedKeys = new GameInput.KeyState { fDown = true }; yield return null; GameInput.forcedKeys = new GameInput.KeyState(); }
#if ENABLE_INPUT_SYSTEM
                        else
                        {
                            InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.North));
                            yield return null;
                            InputSystem.QueueStateEvent(pad, new GamepadState());
                        }
#endif
                        for (float t = 0f; t < 3f && (player.CurrentCar != null || player.Busy); t += Time.deltaTime) yield return null;
                        if (player.CurrentCar != null) { fails.Add(dev + ": exit did nothing"); player.ExitCar(); }
                        yield return new WaitForSeconds(0.3f);
                    }
                }
                GameInput.forcedKeys = null;
                Check("in the rain: get in by either door and out again with keys (F / G) and pad (Y / d-pad up)", fails.Count == 0, string.Join(" | ", fails));
                Tidy(car);
            }

#if ENABLE_INPUT_SYSTEM
            GameInput.forcedPad = null;
            InputSystem.RemoveDevice(pad);

            // ---- 4. pad driving, GTA V style, on an Xbox and two PlayStation layouts ----
            {
                var kinds = new List<(string, Gamepad)>
                {
                    ("Xbox", InputSystem.AddDevice<UnityEngine.InputSystem.XInput.XInputController>("SmokeXbox")),
                    ("DualShock 4", InputSystem.AddDevice<UnityEngine.InputSystem.DualShock.DualShock4GamepadHID>("SmokeDS4")),
                    ("DualSense", InputSystem.AddDevice<UnityEngine.InputSystem.DualShock.DualSenseGamepadHID>("SmokeDualSense")),
                };
                float lane = -150f;
                foreach (var (label, gp) in kinds)
                {
                    var fails = new List<string>();
                    gp.MakeCurrent();
                    GameInput.forcedPad = gp;
                    PadWrite(gp);
                    Car car = SpawnAt(Vehicles.Get(VehicleClass.Sedan), null, origin + new Vector3(lane, 0.3f, -200f));
                    lane += 30f;
                    yield return new WaitForSeconds(0.6f);
                    player.Teleport(car.ExitPosition, Quaternion.identity);
                    yield return null;
                    player.EnterCar(car);
                    yield return new WaitForSeconds(0.3f);

                    // the pure mapping first: what each control alone asks the car for
                    PadWrite(gp, rt: 1f); yield return null;
                    var rtRead = GameInput.ReadPad(gp);
                    Vector2 rtMove = GameInput.Move;
                    PadWrite(gp, lt: 1f); yield return null;
                    Vector2 ltMove = GameInput.Move;
                    PadWrite(gp, rs: new Vector2(0f, 1f)); yield return null;
                    Vector2 rsUp = GameInput.Move;
                    PadWrite(gp, rs: new Vector2(0f, -1f)); yield return null;
                    Vector2 rsDown = GameInput.Move;
                    PadWrite(gp, ls: new Vector2(1f, 0f)); yield return null;
                    Vector2 lsRight = GameInput.Move;
                    PadWrite(gp); yield return null;
                    if (rtRead.rightTrigger < 0.9f || rtRead.leftTrigger > 0.05f) fails.Add($"RT reads rt={rtRead.rightTrigger:F2} lt={rtRead.leftTrigger:F2}");
                    if (rtMove.y < 0.9f) fails.Add($"RT move={rtMove}");
                    if (ltMove.y > -0.9f) fails.Add($"LT move={ltMove}");
                    if (Mathf.Abs(rsUp.y) > 0.01f || Mathf.Abs(rsDown.y) > 0.01f) fails.Add($"right stick throttles up={rsUp} down={rsDown}");
                    if (lsRight.x < 0.9f || Mathf.Abs(lsRight.y) > 0.01f) fails.Add($"left stick move={lsRight}");

                    // RT alone: forward along the car's nose
                    Vector3 start = car.transform.position, nose = car.transform.forward;
                    PadWrite(gp, rt: 1f);
                    yield return new WaitForSeconds(2f);
                    float ahead = Vector3.Dot(car.transform.position - start, nose), fwd = car.Speed;
                    if (!(ahead > 6f && fwd > 5f)) fails.Add($"RT alone: ahead={ahead:F1} speed={fwd:F1}");

                    // LT alone: slows first, then reverses
                    float minSpeed = fwd, slowedAt = -1f, reversedAt = -1f;
                    PadWrite(gp, lt: 1f);
                    for (float t = 0f; t < 7f; t += Time.deltaTime)
                    {
                        float s = car.Speed;
                        minSpeed = Mathf.Min(minSpeed, s);
                        if (slowedAt < 0f && s < fwd - 3f && s > 0f) slowedAt = t;
                        if (reversedAt < 0f && s < -1.5f) { reversedAt = t; }
                        if (reversedAt >= 0f && t > reversedAt + 0.5f) break;
                        yield return null;
                    }
                    if (!(slowedAt >= 0f && reversedAt > slowedAt && minSpeed < -1.5f)) fails.Add($"LT alone: slowed@{slowedAt:F1} reversed@{reversedAt:F1} min={minSpeed:F1}");

                    // stop, then the right stick alone (every direction) never moves the car
                    PadWrite(gp);
                    for (float t = 0f; t < 6f && Mathf.Abs(car.Speed) > 0.2f; t += Time.deltaTime) yield return null;
                    yield return new WaitForSeconds(0.4f);
                    Vector3 still = car.transform.position;
                    float rsMax = 0f;
                    foreach (Vector2 rs in new[] { new Vector2(0f, 1f), new Vector2(0f, -1f), new Vector2(1f, 0f), new Vector2(-1f, 0f) })
                    {
                        PadWrite(gp, rs: rs);
                        for (float t = 0f; t < 0.8f; t += Time.deltaTime) { rsMax = Mathf.Max(rsMax, Mathf.Abs(car.Speed)); yield return null; }
                    }
                    PadWrite(gp);
                    float rsMoved = Vector3.Distance(still, car.transform.position);
                    if (rsMax > 0.5f || rsMoved > 0.5f) fails.Add($"right stick alone: speed={rsMax:F2} moved={rsMoved:F2}");

                    Check($"{label} pad drives GTA V style: RT alone forward, LT alone brakes then reverses, right stick alone never moves the car",
                        fails.Count == 0, string.Join(" | ", fails));
                    player.ExitCar();
                    yield return new WaitForSeconds(0.3f);
                    Tidy(car);
                    GameInput.forcedPad = null;
                    InputSystem.RemoveDevice(gp);
                }
            }
            settings.backgroundBehavior = oldBackground;
#endif
            GameInput.overrideEnabled = true;
            GameInput.forcedKeys = null;
            if (weather != null) { weather.Set(oldWeather, true); weather.autoCycle = oldCycle; }
            game.Clock.hour = oldHour;
            Destroy(ground);
            player.Teleport(game.City.PlayerSpawn, Quaternion.identity);
            yield return new WaitForSeconds(0.3f);
        }
    }
}
