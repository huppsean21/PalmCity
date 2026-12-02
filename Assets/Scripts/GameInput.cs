using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace PalmCity
{
    /// <summary>
    /// All gameplay input goes through here, so that an automated test (or later a network
    /// layer) can drive the player the same way the keyboard or a gamepad does.
    ///
    /// Keyboard and mouse are read through the classic Input Manager, exactly as before.
    /// An Xbox or PlayStation style gamepad is read through the Input System package
    /// (Gamepad.current), with San Andreas style defaults. Both always work side by side.
    ///
    /// Raw device state is gathered into <see cref="KeyState"/> and <see cref="PadState"/>, and
    /// <see cref="Compose"/> turns them into one <see cref="Frame"/> of actions. Compose is a pure
    /// function, so the smoke test can check the mappings without a real keyboard.
    /// </summary>
    public static class GameInput
    {
        // ---------- override hooks: the smoke test now, a network layer later ----------

        /// <summary>When true, the overrides below drive the player and devices are ignored
        /// (apart from Esc, F5 and the time-of-day keys, which have always stayed live).</summary>
        public static bool overrideEnabled;
        public static Vector2 overrideMove;
        public static bool overrideSprint;
        public static bool overrideHandbrake;
        /// <summary>Hold aim (bare handed: lock on to the nearest person) while the overrides drive the player.</summary>
        public static bool overrideAim;
        /// <summary>One-shot presses for the tests (consumed by the first read): jump and dodge.</summary>
        public static bool overrideJumpDown, overrideDodgeDown, overrideEnterExitDown;

        // ---------- settings ----------

        /// <summary>Radial dead zone for both sticks (0..1 of full travel).</summary>
        public static float stickDeadZone = 0.15f;
        /// <summary>Trigger travel below this counts as released.</summary>
        public static float triggerDeadZone = 0.1f;
        /// <summary>Right stick look speed at full tilt, in mouse units per second, before sensitivity.
        /// The camera turns sensitivity (2.2) degrees per unit, so 80 is about 175 degrees a second.</summary>
        public const float PadLookSpeed = 80f;
        /// <summary>Choices offered in the pause menu for the stick look sensitivity.</summary>
        public static readonly float[] LookSensitivitySteps = { 0.5f, 0.75f, 1f, 1.25f, 1.5f, 2f };

        const string LookPrefKey = "PalmCity.PadLookSensitivity";
        static float s_lookSensitivity = 1f;
        static bool s_prefsLoaded;

        /// <summary>Multiplier for right stick look speed. Saved between sessions.</summary>
        public static float LookSensitivity
        {
            get
            {
                if (!s_prefsLoaded)
                {
                    s_prefsLoaded = true;
                    s_lookSensitivity = Mathf.Clamp(PlayerPrefs.GetFloat(LookPrefKey, 1f), 0.25f, 3f);
                }
                return s_lookSensitivity;
            }
            set
            {
                s_prefsLoaded = true;
                s_lookSensitivity = Mathf.Clamp(value, 0.25f, 3f);
            }
        }

        /// <summary>Steps the look sensitivity to the next choice (wrapping) and saves it.</summary>
        public static void CycleLookSensitivity()
        {
            float current = LookSensitivity;
            int next = 0;
            for (int i = 0; i < LookSensitivitySteps.Length; i++)
            {
                if (LookSensitivitySteps[i] > current + 0.01f)
                {
                    next = i;
                    break;
                }
            }
            LookSensitivity = LookSensitivitySteps[next];
            PlayerPrefs.SetFloat(LookPrefKey, LookSensitivity);
            PlayerPrefs.Save();
        }

        // ---------- raw device state ----------

        /// <summary>The keyboard and mouse this frame (classic Input Manager).</summary>
        public struct KeyState
        {
            public bool w, a, s, d, shift, space, h, lmb, rmb;
            public bool spaceDown, eDown, fDown, gDown, qDown, escDown, f5Down, leftBracketDown, rightBracketDown, lmbDown;
            public bool oneDown, twoDown, threeDown, cDown, minusDown, equalsDown, commaDown, periodDown, rHeld;
            public bool tabHeld, qHeld, pDown, xDown;
            public Vector2 mouse;
            public float mouseScroll;
        }

        /// <summary>The gamepad this frame, sticks and triggers already through the dead zones.</summary>
        public struct PadState
        {
            public bool connected;
            public Vector2 leftStick, rightStick;
            public float leftTrigger, rightTrigger;
            public bool aHeld, bHeld, lsHeld, rtHeld, rsHeld, rsDown;
            public bool aDown, bDown, xDown, yDown, lbDown, rbDown, rtDown, startDown, selectDown;
            /// <summary>Menu edges: the d-pad or the left stick pushed past halfway this frame.</summary>
            public bool upDown, downDown;
            public bool dpadLeftDown, dpadRightDown, dpadUpDown, dpadDownHeld;
        }

        /// <summary>Everything the game asks for, after keyboard and gamepad are combined.</summary>
        public struct Frame
        {
            public Vector2 move, look;
            public bool sprint, handbrake, jumpDown, repDown, horn, enterExitDown, enterPassengerDown, useDown;
            public bool mouseFire, mouseFireDown, padFire, padFireDown, aim;
            public bool weaponNextDown, weaponPrevDown, coverDown, dodgeDown;
            public bool pauseDown, saveDown, hourForwardDown, hourBackDown;
            public bool menuUp, menuDown, menuConfirm, menuBack;
            public bool choose1, choose2, choose3;
            public bool radioNextDown, radioPrevDown, radioWheelHeld;
            public bool weaponWheelHeld, waypointDown;
        }

        /// <summary>Radial dead zone that rescales what is left to 0..1, so small drift is ignored
        /// and full tilt (allowing for sticks that stop just short of 1) reads as 1.</summary>
        public static Vector2 ApplyDeadZone(Vector2 v, float deadZone)
        {
            float m = v.magnitude;
            if (m <= deadZone || m < 1e-5f)
                return Vector2.zero;
            const float fullTilt = 0.95f;
            float scaled = Mathf.Clamp01((m - deadZone) / Mathf.Max(0.01f, fullTilt - deadZone));
            return v / m * scaled;
        }

        public static float ApplyTriggerDeadZone(float t, float deadZone)
        {
            if (t <= deadZone)
                return 0f;
            return Mathf.Clamp01((t - deadZone) / Mathf.Max(0.01f, 1f - deadZone));
        }

        /// <summary>
        /// Turns raw device state into actions. San Andreas style gamepad defaults:
        /// left stick move / steer, right stick look, RT gas or fire, LT brake-reverse or aim,
        /// A jump / handbrake, B sprint, Y car (d-pad up: passenger door), X use, LB/RB weapon, L3 horn, d-pad left/right time,
        /// Start pause, Back save. <paramref name="padGameplay"/> false keeps only the menu buttons
        /// (used while paused).
        /// </summary>
        public static Frame Compose(in KeyState k, in PadState p, bool inCar, bool padGameplay, float deltaTime)
        {
            var f = new Frame();
            bool g = padGameplay && p.connected;

            Vector2 keys = new Vector2((k.d ? 1f : 0f) - (k.a ? 1f : 0f), (k.w ? 1f : 0f) - (k.s ? 1f : 0f));
            Vector2 pad = Vector2.zero;
            if (g)
                pad = inCar ? new Vector2(p.leftStick.x, p.rightTrigger - p.leftTrigger) : p.leftStick;
            f.move = new Vector2(Mathf.Clamp(keys.x + pad.x, -1f, 1f), Mathf.Clamp(keys.y + pad.y, -1f, 1f));

            f.look = k.mouse;
            if (g)
                f.look += p.rightStick * (PadLookSpeed * LookSensitivity * deltaTime);

            f.sprint = k.shift || (g && p.bHeld);
            f.handbrake = k.space || (g && p.aHeld);
            f.jumpDown = k.spaceDown || (g && p.aDown);
            f.repDown = f.jumpDown;
            f.horn = k.h || (g && p.lsHeld);
            f.enterExitDown = k.fDown || (g && p.yDown);
            f.enterPassengerDown = k.gDown || (g && p.dpadUpDown);
            f.useDown = k.eDown || (g && p.xDown);

            f.mouseFire = k.lmb;
            f.mouseFireDown = k.lmbDown;
            f.padFire = g && !inCar && p.rtHeld;
            f.padFireDown = g && !inCar && p.rtDown;
            // hold to aim (or, bare handed, to lock on to someone): the right mouse button or LT
            f.aim = !inCar && (k.rmb || (g && p.leftTrigger > 0.5f));

            f.weaponNextDown = k.qDown || (g && !inCar && p.rbDown);
            bool padAiming = g && p.leftTrigger > 0.5f;
            f.weaponPrevDown = g && !inCar && p.lbDown && !padAiming;
            // C or the right stick click: take or leave cover (GTA V)
            f.coverDown = k.cDown || (g && p.rsDown);
            // X, or LB while LT holds the lock-on: sidestep a punch (LB alone still steps the weapon back)
            f.dodgeDown = !inCar && (k.xDown || (padAiming && p.lbDown));

            f.radioNextDown = k.equalsDown || k.periodDown || k.mouseScroll > 0.02f || (g && inCar && p.rbDown);
            f.radioPrevDown = k.minusDown || k.commaDown || k.mouseScroll < -0.02f || (g && inCar && p.lbDown);
            f.radioWheelHeld = k.rHeld || (g && p.dpadDownHeld);
            // Tab, or R3 on a pad: the wheel itself waits a beat so a tap still does something else
            f.weaponWheelHeld = k.tabHeld || (g && p.rsHeld);
            f.waypointDown = k.pDown;

            f.pauseDown = k.escDown || (p.connected && p.startDown);
            f.saveDown = k.f5Down || (p.connected && p.selectDown);
            f.hourForwardDown = k.rightBracketDown || (g && p.dpadRightDown);
            f.hourBackDown = k.leftBracketDown || (g && p.dpadLeftDown);

            f.menuUp = p.connected && p.upDown;
            f.menuDown = p.connected && p.downDown;
            f.menuConfirm = p.connected && p.aDown;
            f.menuBack = p.connected && p.bDown;

            f.choose1 = k.oneDown;
            f.choose2 = k.twoDown;
            f.choose3 = k.threeDown;
            return f;
        }

        // ---------- live reading ----------

        static int s_consumedFrame = -1;

        /// <summary>Call after a menu used a gamepad button, so nothing else acts on the same press.</summary>
        public static void ConsumePad()
        {
            s_consumedFrame = Time.frameCount;
        }

#if ENABLE_INPUT_SYSTEM
        /// <summary>Use this pad instead of Gamepad.current (the smoke test's virtual pad).</summary>
        public static Gamepad forcedPad;

        public static Gamepad ActivePad
        {
            get
            {
                if (forcedPad != null && forcedPad.added)
                    return forcedPad;
                return Gamepad.current;
            }
        }

        public static PadState ReadPad(Gamepad pad)
        {
            var p = new PadState();
            if (pad == null)
                return p;
            p.connected = true;
            // unprocessed: the device's normalisation, but our own dead zone instead of the default one
            p.leftStick = ApplyDeadZone(pad.leftStick.ReadUnprocessedValue(), stickDeadZone);
            p.rightStick = ApplyDeadZone(pad.rightStick.ReadUnprocessedValue(), stickDeadZone);
            p.leftTrigger = ApplyTriggerDeadZone(pad.leftTrigger.ReadValue(), triggerDeadZone);
            p.rightTrigger = ApplyTriggerDeadZone(pad.rightTrigger.ReadValue(), triggerDeadZone);

            p.aHeld = pad.buttonSouth.isPressed;
            p.bHeld = pad.buttonEast.isPressed;
            p.lsHeld = pad.leftStickButton.isPressed;
            p.rsHeld = pad.rightStickButton.isPressed;
            p.rtHeld = pad.rightTrigger.isPressed;

            p.aDown = pad.buttonSouth.wasPressedThisFrame;
            p.bDown = pad.buttonEast.wasPressedThisFrame;
            p.xDown = pad.buttonWest.wasPressedThisFrame;
            p.yDown = pad.buttonNorth.wasPressedThisFrame;
            p.lbDown = pad.leftShoulder.wasPressedThisFrame;
            p.rbDown = pad.rightShoulder.wasPressedThisFrame;
            p.rtDown = pad.rightTrigger.wasPressedThisFrame;
            p.rsDown = pad.rightStickButton.wasPressedThisFrame;
            p.startDown = pad.startButton.wasPressedThisFrame;
            p.selectDown = pad.selectButton.wasPressedThisFrame;

            p.upDown = pad.dpad.up.wasPressedThisFrame || pad.leftStick.up.wasPressedThisFrame;
            p.downDown = pad.dpad.down.wasPressedThisFrame || pad.leftStick.down.wasPressedThisFrame;
            p.dpadLeftDown = pad.dpad.left.wasPressedThisFrame;
            p.dpadRightDown = pad.dpad.right.wasPressedThisFrame;
            p.dpadUpDown = pad.dpad.up.wasPressedThisFrame;
            p.dpadDownHeld = pad.dpad.down.isPressed;
            return p;
        }
#endif

        /// <summary>True when a gamepad is plugged in (used to show gamepad hints).</summary>
        public static bool PadConnected
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                return ActivePad != null;
#else
                return false;
#endif
            }
        }

        /// <summary>
        /// Test hook for the keyboard: when set, it stands in for the physical keys and flows through the same
        /// <see cref="Compose"/> path as a real key press (the legacy Input Manager cannot be fed from code).
        /// </summary>
        public static KeyState? forcedKeys;

        static KeyState ReadKeys()
        {
            if (forcedKeys.HasValue)
                return forcedKeys.Value;
            return new KeyState
            {
                w = Input.GetKey(KeyCode.W),
                a = Input.GetKey(KeyCode.A),
                s = Input.GetKey(KeyCode.S),
                d = Input.GetKey(KeyCode.D),
                shift = Input.GetKey(KeyCode.LeftShift),
                space = Input.GetKey(KeyCode.Space),
                h = Input.GetKey(KeyCode.H),
                lmb = Input.GetMouseButton(0),
                rmb = Input.GetMouseButton(1),
                spaceDown = Input.GetKeyDown(KeyCode.Space),
                eDown = Input.GetKeyDown(KeyCode.E),
                fDown = Input.GetKeyDown(KeyCode.F),
                gDown = Input.GetKeyDown(KeyCode.G),
                qDown = Input.GetKeyDown(KeyCode.Q),
                escDown = Input.GetKeyDown(KeyCode.Escape),
                f5Down = Input.GetKeyDown(KeyCode.F5),
                leftBracketDown = Input.GetKeyDown(KeyCode.LeftBracket),
                rightBracketDown = Input.GetKeyDown(KeyCode.RightBracket),
                lmbDown = Input.GetMouseButtonDown(0),
                oneDown = Input.GetKeyDown(KeyCode.Alpha1),
                twoDown = Input.GetKeyDown(KeyCode.Alpha2),
                threeDown = Input.GetKeyDown(KeyCode.Alpha3),
                cDown = Input.GetKeyDown(KeyCode.C),
                minusDown = Input.GetKeyDown(KeyCode.Minus),
                equalsDown = Input.GetKeyDown(KeyCode.Equals),
                commaDown = Input.GetKeyDown(KeyCode.Comma),
                periodDown = Input.GetKeyDown(KeyCode.Period),
                rHeld = Input.GetKey(KeyCode.R),
                tabHeld = Input.GetKey(KeyCode.Tab),
                qHeld = Input.GetKey(KeyCode.Q),
                pDown = Input.GetKeyDown(KeyCode.P),
                xDown = Input.GetKeyDown(KeyCode.X),
                mouse = new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")),
                mouseScroll = Input.mouseScrollDelta.y,
            };
        }

        static bool InCar
        {
            get
            {
                Game game = Game.Instance;
                return game != null && game.Player != null && game.Player.CurrentCar != null;
            }
        }

        static bool GamePaused => Game.Instance != null && Game.Instance.Paused;

        /// <summary>This frame's actions from keyboard, mouse and gamepad (or the overrides).</summary>
        public static Frame Current
        {
            get
            {
                KeyState k = ReadKeys();

                if (overrideEnabled)
                {
                    // the overrides drive the player; only the keys that never respected the
                    // override (pause, save, time of day) stay live, as before
                    var o = new Frame
                    {
                        move = overrideMove,
                        sprint = overrideSprint,
                        handbrake = overrideHandbrake,
                        aim = overrideAim,
                        pauseDown = k.escDown,
                        saveDown = k.f5Down,
                        hourForwardDown = k.rightBracketDown,
                        hourBackDown = k.leftBracketDown,
                    };
                    return o;
                }

                var p = new PadState();
#if ENABLE_INPUT_SYSTEM
                if (s_consumedFrame != Time.frameCount)
                    p = ReadPad(ActivePad);
#endif
                return Compose(k, p, InCar, !GamePaused, Time.deltaTime);
            }
        }

        // ---------- what the game reads ----------

        public static Vector2 Move => Current.move;
        public static bool Sprint => Current.sprint;
        public static bool Handbrake => Current.handbrake;
        static int s_ovJumpFrame = -1, s_ovDodgeFrame = -1, s_ovEnterFrame = -1;
        /// <summary>Space or A, pressed this frame. The tests' one-shot press lasts the frame it is first read in, so every system sees it.</summary>
        public static bool JumpDown
        {
            get
            {
                if (overrideEnabled)
                {
                    if (overrideJumpDown) { overrideJumpDown = false; s_ovJumpFrame = Time.frameCount; }
                    return s_ovJumpFrame == Time.frameCount;
                }
                return Current.jumpDown;
            }
        }
        /// <summary>X or the left bumper: a dodge.</summary>
        public static bool DodgeDown
        {
            get
            {
                if (overrideEnabled)
                {
                    if (overrideDodgeDown) { overrideDodgeDown = false; s_ovDodgeFrame = Time.frameCount; }
                    return s_ovDodgeFrame == Time.frameCount;
                }
                return Current.dodgeDown;
            }
        }
        public static bool Horn => Current.horn;
        public static bool EnterExitDown
        {
            get
            {
                if (overrideEnabled)
                {
                    if (overrideEnterExitDown) { overrideEnterExitDown = false; s_ovEnterFrame = Time.frameCount; }
                    return s_ovEnterFrame == Time.frameCount;
                }
                return Current.enterExitDown;
            }
        }
        /// <summary>G or d-pad up: get in by the passenger's door.</summary>
        public static bool EnterPassengerDown => Current.enterPassengerDown;
        public static Vector2 Look => Current.look;

        /// <summary>E or X: use a shop, the gym or the spray garage, or leave it.</summary>
        public static bool UseDown => Current.useDown;
        /// <summary>Space or A: one gym rep or treadmill burst.</summary>
        public static bool RepDown => Current.repDown;
        /// <summary>Keyboard 1, 2 or 3 (index 0..2) pressed this frame in a shop menu.</summary>
        public static bool ChooseDown(int index)
        {
            Frame f = Current;
            return index == 0 ? f.choose1 : index == 1 ? f.choose2 : index == 2 && f.choose3;
        }

        /// <summary>Left mouse: held for automatic guns, pressed for the rest.</summary>
        public static bool FireMouse(bool automatic)
        {
            Frame f = Current;
            return automatic ? f.mouseFire : f.mouseFireDown;
        }

        /// <summary>Right trigger on foot: held for automatic guns, pressed for the rest.</summary>
        public static bool FirePad(bool automatic)
        {
            Frame f = Current;
            return automatic ? f.padFire : f.padFireDown;
        }

        public static bool Aim => Current.aim;
        public static bool WeaponNextDown => Current.weaponNextDown;
        public static bool WeaponPrevDown => Current.weaponPrevDown;
        /// <summary>C or R3: take or leave cover.</summary>
        public static bool CoverDown => Current.coverDown;
        public static bool PauseDown => Current.pauseDown;
        public static bool SaveDown => Current.saveDown;
        public static bool HourForwardDown => Current.hourForwardDown;
        public static bool HourBackDown => Current.hourBackDown;

        // gamepad menu navigation: pause menu and shop menus
        public static bool MenuUp => Current.menuUp;
        public static bool MenuDown => Current.menuDown;
        public static bool MenuConfirm => Current.menuConfirm;
        public static bool MenuBack => Current.menuBack;

        /// <summary>Equals, period, mouse wheel up, or (in a car) RB: next radio station.</summary>
        public static bool RadioNextDown => Current.radioNextDown;
        /// <summary>Minus, comma, mouse wheel down, or (in a car) LB: previous radio station.</summary>
        public static bool RadioPrevDown => Current.radioPrevDown;
        /// <summary>R or d-pad down held: radio wheel.</summary>
        public static bool RadioWheelHeld => Current.radioWheelHeld;
        public static bool WeaponWheelHeld => Current.weaponWheelHeld;
        public static bool WaypointDown => Current.waypointDown;
    }
}
