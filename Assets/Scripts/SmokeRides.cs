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
    /// Riding checks: every bike, quad and work vehicle is ridden through the real controls (keyboard keys and a
    /// virtual gamepad, both through GameInput.Compose): get on, pull away, steer and lean, brake to a stop, creep
    /// at walking pace without tipping, get off, and crash off. The rider must stay on the seat, feet on the
    /// pedals or pegs and hands on the grips, and the camera must keep the rider in view.
    /// </summary>
    public partial class SmokeTest
    {
        struct Ride { public VehicleClass cls; public string model; public Ride(VehicleClass c, string m) { cls = c; model = m; } }

        static readonly Ride[] Rides =
        {
            new Ride(VehicleClass.Bicycle, "Spoke"), new Ride(VehicleClass.Bicycle, "Promenade"), new Ride(VehicleClass.BMX, "Kickflip"),
            new Ride(VehicleClass.MountainBike, "Ridgeline"), new Ride(VehicleClass.DirtBike, "Mudlark"), new Ride(VehicleClass.Quad, "Burrow"),
            new Ride(VehicleClass.Scooter, "Zipper"), new Ride(VehicleClass.Motorbike, "Hornet"), new Ride(VehicleClass.Motorbike, "Nomad"),
            new Ride(VehicleClass.GolfCart, "Caddie"), new Ride(VehicleClass.Tractor, "Furrow"), new Ride(VehicleClass.Forklift, "Liftmaster"),
        };

#if ENABLE_INPUT_SYSTEM
        Gamepad m_ridePad;
#endif

        /// <summary>Holds the controls: throttle -1..1 (negative brakes), steer -1..1. Keys are on/off, as on a keyboard.</summary>
        void RideControls(bool pad, float throttle, float steer, bool enterExit = false)
        {
            if (!pad)
            {
                GameInput.forcedKeys = new GameInput.KeyState
                {
                    w = throttle > 0.01f, s = throttle < -0.01f, d = steer > 0.01f, a = steer < -0.01f, fDown = enterExit,
                };
                return;
            }
#if ENABLE_INPUT_SYSTEM
            var state = new GamepadState
            {
                leftStick = new Vector2(steer, 0f),
                rightTrigger = Mathf.Max(0f, throttle),
                leftTrigger = Mathf.Max(0f, -throttle),
            };
            if (enterExit) state = state.WithButton(GamepadButton.North);
            InputSystem.QueueStateEvent(m_ridePad, state);
#endif
        }

        IEnumerator PressEnterExit(bool pad)
        {
            RideControls(pad, 0f, 0f, true);
            yield return null;
            RideControls(pad, 0f, 0f, false);
            yield return null;
        }

        IEnumerator RideChecks(Game game, PlayerController player)
        {
            bool oldOverride = GameInput.overrideEnabled;
            GameInput.overrideEnabled = false;
#if ENABLE_INPUT_SYSTEM
            InputSettings settings = InputSystem.settings;
            var oldBackground = settings.backgroundBehavior;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
#if UNITY_EDITOR
            var oldEditor = settings.editorInputBehaviorInPlayMode;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            m_ridePad = InputSystem.AddDevice<Gamepad>("SmokeRidePad");
            m_ridePad.MakeCurrent();
            GameInput.forcedPad = m_ridePad;
#endif
            game.Me.ClearWanted();
            game.Heat.DismissAll();
            Camera cam = Camera.main;

            // a private, flat test ground high above the city, with a wall at the far end for the crash
            Vector3 origin = new Vector3(0f, 160f, 6000f);
            var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.name = "Smoke Ride Ground";
            ground.transform.position = origin + new Vector3(0f, -0.5f, 0f);
            ground.transform.localScale = new Vector3(500f, 1f, 500f);
            ground.GetComponent<Renderer>().enabled = false;
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = "Smoke Ride Wall";
            wall.transform.localScale = new Vector3(8f, 3f, 1f);
            wall.SetActive(false);
            float top = origin.y;

            var failures = new List<string>();
            var report = new System.Text.StringBuilder();
            for (int pass = 0; pass < 2; pass++)
            {
                bool pad = pass == 1;
#if !ENABLE_INPUT_SYSTEM
                if (pad) break;
#endif
                string how = pad ? "gamepad" : "keyboard";
                for (int r = 0; r < Rides.Length; r++)
                {
                    Ride ride = Rides[r];
                    VehicleSpec spec = Vehicles.Get(ride.cls);
                    Vector3 at = origin + new Vector3((r - Rides.Length * 0.5f) * 30f, 0f, -200f);
                    Car car = Car.Spawn(spec, at, Quaternion.identity, 0, ride.model);
                    player.Teleport(car.ExitPosition, Quaternion.LookRotation(car.transform.right));
                    RideControls(pad, 0f, 0f);
                    yield return new WaitForSeconds(0.5f);
                    string fail = "";
                    void Fail(string what) { if (fail.Length < 400) fail += " " + what; }

                    // ---- mount ----
                    yield return StartCoroutine(PressEnterExit(pad));
                    for (float t = 0f; t < 3f && player.CurrentCar != car; t += Time.deltaTime) yield return null;
                    if (player.CurrentCar != car) { Fail("no-mount"); }
                    else
                    {
                        yield return new WaitForSeconds(0.4f);
                        bool visible = spec.riderVisible;
                        float hipMax = 0f, footMax = 0f, handMax = 0f, minUp = 1f, minY = 1e9f, camMiss = 0f, frames = 0f;
                        float leanMin = 0f, rollMax = 0f, riderTilt = 0f, contactFrames = 0f, headClearMin = 9f;
                        // a car's driver sits in plain view behind the wheel (San Andreas does): measured like a rider
                        bool cab = !visible;
                        Transform seatMark = visible ? car.AnchorSeat : car.CabinSeat;
                        void Sample()
                        {
                            frames++;
                            minUp = Mathf.Min(minUp, car.transform.up.y);
                            minY = Mathf.Min(minY, Mathf.Min(car.transform.position.y, player.transform.position.y));
                            leanMin = Mathf.Min(leanMin, car.BodyRoll); rollMax = Mathf.Max(rollMax, car.BodyRoll);
                            // contacts are read off the pose as drawn last frame (the rider is posed in LateUpdate)
                            if (player.Body != null && seatMark != null && player.Body.ContactFrame >= Time.frameCount - 1)
                            {
                                hipMax = Mathf.Max(hipMax, player.Body.ContactHip);
                                footMax = Mathf.Max(footMax, player.Body.ContactFoot);
                                handMax = Mathf.Max(handMax, player.Body.ContactHand);
                                if (cab) headClearMin = Mathf.Min(headClearMin, player.Body.ContactHeadClear);
                                riderTilt = Mathf.Max(riderTilt, player.Body.ContactTilt);
                                contactFrames++;
                            }
                            if (cam != null)
                            {
                                Vector3 vp = cam.WorldToViewportPoint(car.transform.position + Vector3.up * 0.8f);
                                float d = Vector3.Distance(cam.transform.position, car.transform.position);
                                if (vp.z <= 0f || vp.x < 0.05f || vp.x > 0.95f || vp.y < 0.05f || vp.y > 0.95f || d > spec.cameraDistance + 10f || d < 1.5f) camMiss++;
                            }
                        }
                        if (visible && !player.Body.gameObject.activeInHierarchy) Fail("rider-hidden");
                        // (this used to require a car's driver to be hidden in the cab; the driver is now shown, seated)
                        if (cab && !player.Body.gameObject.activeInHierarchy) Fail("driver-hidden");

                        // ---- pull away to a minimum speed ----
                        float need = Mathf.Min(spec.maxSpeed * 0.5f, 12f);
                        float tAccel = 0f;
                        RideControls(pad, 1f, 0f);
                        for (; tAccel < 8f && car.Speed < need; tAccel += Time.deltaTime) { yield return null; Sample(); }
                        if (car.Speed < need) Fail($"slow({car.Speed:F1}<{need:F1})");
                        float speedReached = car.Speed;

                        // ---- steer right: heading changes, two-wheelers lean in ----
                        float yaw0 = car.transform.eulerAngles.y;
                        RideControls(pad, 0.6f, 1f);
                        for (float t = 0f; t < 1.5f; t += Time.deltaTime) { yield return null; Sample(); }
                        float turned = Mathf.Abs(Mathf.DeltaAngle(yaw0, car.transform.eulerAngles.y));
                        if (turned < 20f) Fail($"turn({turned:F0}deg)");
                        if (spec.twoWheeler && leanMin > -4f) Fail($"no-lean({leanMin:F1})");

                        // ---- brake to a stop ----
                        float tStop = 0f;
                        RideControls(pad, -1f, 0f);
                        for (; tStop < 7f && Mathf.Abs(car.Speed) > 0.3f; tStop += Time.deltaTime) { yield return null; Sample(); }
                        RideControls(pad, 0f, 0f);
                        if (Mathf.Abs(car.Speed) > 0.3f) Fail($"no-stop({car.Speed:F1})");

                        // ---- walking pace with full lock: must not tip ----
                        for (float t = 0f; t < 2f; t += Time.deltaTime)
                        {
                            RideControls(pad, Mathf.Repeat(t, 0.5f) < 0.15f ? 0.4f : 0f, -1f);
                            yield return null; Sample();
                        }
                        RideControls(pad, 0f, 0f);
                        yield return new WaitForSeconds(0.3f);
                        Sample();
                        float upLimit = spec.twoWheeler ? 0.7f : 0.85f;
                        if (minUp < upLimit) Fail($"tipped(up={minUp:F2})");
                        if (minY < top - 0.5f) Fail($"fell-through(y={minY - top:F2})");
                        if (visible)
                        {
                            if (car.AnchorSeat == null) Fail("no-seat-marker");
                            if (contactFrames < 30f) Fail($"rider-contacts-not-measured({contactFrames})");
                            if (hipMax > 0.04f) Fail($"hips-off-seat({hipMax:F3}m)");
                            if (car.AnchorFootL == null || footMax > 0.05f) Fail($"feet-off({footMax:F3}m)");
                            if (car.AnchorGripL == null || handMax > 0.05f) Fail($"hands-off({handMax:F3}m)");
                            if (riderTilt > 3f) Fail($"rider-not-leaning-with-bike({riderTilt:F1}deg)");
                        }
                        if (cab)
                        {
                            if (!car.HasCabin) Fail("no-cab-markers");
                            if (contactFrames < 30f) Fail($"driver-contacts-not-measured({contactFrames})");
                            if (hipMax > 0.04f) Fail($"driver-hips-off-seat({hipMax:F3}m)");
                            if (headClearMin < 0.02f) Fail($"driver-head-in-roof({headClearMin:F3}m)");
                            if (handMax < 0f || handMax > 0.04f) Fail($"driver-hands-off-wheel({handMax:F3}m)");
                            report.Append($" [{spec.name} driver hip={hipMax:F3} head={headClearMin:F3} hand={handMax:F3}]");
                        }
                        if (frames > 0f && camMiss / frames > 0.1f) Fail($"camera-lost({camMiss / frames * 100f:F0}%)");

                        // ---- get off ----
                        yield return StartCoroutine(PressEnterExit(pad));
                        for (float t = 0f; t < 3f && (player.CurrentCar != null || player.Busy); t += Time.deltaTime) yield return null;
                        yield return new WaitForSeconds(0.6f);
                        if (player.CurrentCar != null) Fail("no-dismount");
                        else
                        {
                            if (player.Body.Riding > 0.1f || player.Body.transform.localPosition.sqrMagnitude > 1e-4f || Quaternion.Angle(player.Body.transform.localRotation, Quaternion.identity) > 1f) Fail("still-in-ride-pose");
                            if (player.transform.position.y < top - 0.3f || Vector3.Distance(player.transform.position, car.transform.position) > 4f) Fail("bad-dismount-spot");
                        }
                        report.Append($" {ride.model}:{speedReached:F0}m/s,{tAccel:F1}s,stop{tStop:F1}s,hip{hipMax * 100f:F0}cm,foot{footMax * 100f:F0}cm,hand{handMax * 100f:F0}cm");

                        // ---- crash: a hard hit throws the rider off (keyboard pass, bikes and quads) ----
                        if (!pad && visible && player.CurrentCar == null)
                        {
                            wall.SetActive(true);
                            wall.transform.position = car.transform.position + car.transform.forward * 30f + Vector3.up * 1.5f;
                            wall.transform.rotation = car.transform.rotation;
                            Physics.SyncTransforms();
                            yield return StartCoroutine(PressEnterExit(pad));
                            for (float t = 0f; t < 3f && player.CurrentCar != car; t += Time.deltaTime) yield return null;
                            float health0 = player.health;
                            RideControls(pad, 1f, 0f);
                            float thrownBefore = player.ThrownAt;
                            for (float t = 0f; t < 8f && player.CurrentCar == car; t += Time.deltaTime) yield return null;
                            RideControls(pad, 0f, 0f);
                            yield return new WaitForSeconds(0.8f);
                            bool thrown = player.ThrownAt > thrownBefore && player.CurrentCar == null;
                            if (car.Spec.maxSpeed > Car.ThrowOffSpeed + 1f)
                            {
                                if (!thrown) Fail("crash-did-not-throw-off");
                                else if (player.health >= health0 || player.Body.Riding > 0.1f || player.transform.position.y < top - 0.3f) Fail("bad-throw-off");
                            }
                            else if (player.CurrentCar != null)
                            {
                                // too slow to be thrown (pedal bikes): just get off
                                yield return StartCoroutine(PressEnterExit(pad));
                                yield return new WaitForSeconds(1f);
                            }
                            report.Append(thrown ? ",crash-thrown" : ",crash-stays-on");
                            player.health = player.maxHealth;
                            wall.SetActive(false);
                        }
                    }
                    if (player.CurrentCar != null) player.ExitCar();
                    RideControls(pad, 0f, 0f);
                    if (fail.Length > 0) failures.Add($"{how}/{ride.model}:{fail}");
                    car.gameObject.SetActive(false);
                    Destroy(car.gameObject);
                    yield return null;
                }
                Check($"riding works through the {how} (mount, speed, steer and lean, brake, no tip, rider on seat/pegs/grips, camera, dismount, crash)",
                    failures.Count == 0, failures.Count > 0 ? string.Join(" | ", failures) : report.ToString());
                failures.Clear();
                report.Clear();
            }

            GameInput.forcedKeys = null;
#if ENABLE_INPUT_SYSTEM
            GameInput.forcedPad = null;
            InputSystem.RemoveDevice(m_ridePad);
            m_ridePad = null;
            settings.backgroundBehavior = oldBackground;
#if UNITY_EDITOR
            settings.editorInputBehaviorInPlayMode = oldEditor;
#endif
#endif
            Destroy(ground);
            Destroy(wall);
            GameInput.overrideEnabled = oldOverride;
            player.health = player.maxHealth;
            player.Teleport(game.City.PlayerSpawn, Quaternion.identity);
            yield return null;
        }
    }
}
