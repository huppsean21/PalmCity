using System.Collections.Generic;
using UnityEngine;

namespace PalmCity
{
    /// <summary>On-screen display: money, health, speed, short messages and the pause menu.</summary>
    public class Hud : MonoBehaviour
    {
        struct ToastEntry
        {
            public string text;
            public float until;
        }

        readonly List<ToastEntry> m_toasts = new List<ToastEntry>();
        GUIStyle m_money, m_label, m_toast, m_title;
        Texture2D m_white;

        string m_hint;
        float m_hintUntil;

        /// <summary>
        /// A short, large prompt in the middle of the screen on a dark panel (e.g. "Locked"), readable in rain and
        /// at night, unlike the small top-centre messages.
        /// </summary>
        public void Hint(string text, float seconds = 3f)
        {
            m_hint = text;
            m_hintUntil = Time.unscaledTime + seconds;
            Debug.Log("HINT: " + text);
        }

        /// <summary>The centre prompt on screen right now, or null.</summary>
        public string ActiveHint => m_hint != null && Time.unscaledTime < m_hintUntil ? m_hint : null;

        public void Toast(string text, float seconds = 4f)
        {
            m_toasts.Add(new ToastEntry { text = text, until = Time.unscaledTime + seconds });
            if (m_toasts.Count > 5)
                m_toasts.RemoveAt(0);
            Debug.Log("TOAST: " + text);
        }

        void EnsureStyles()
        {
            if (m_money != null)
                return;

            m_white = Texture2D.whiteTexture;
            m_money = new GUIStyle(GUI.skin.label) { fontSize = 34, fontStyle = FontStyle.Bold, alignment = TextAnchor.UpperRight };
            m_label = new GUIStyle(GUI.skin.label) { fontSize = 16, alignment = TextAnchor.UpperLeft };
            m_toast = new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            m_title = new GUIStyle(GUI.skin.label) { fontSize = 40, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        }

        void Shadowed(Rect rect, string text, GUIStyle style, Color color)
        {
            style.normal.textColor = Color.black;
            GUI.Label(new Rect(rect.x + 2, rect.y + 2, rect.width, rect.height), text, style);
            style.normal.textColor = color;
            GUI.Label(rect, text, style);
        }

        void Bar(Rect rect, float fraction, Color color)
        {
            Color old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.6f);
            GUI.DrawTexture(rect, m_white);
            GUI.color = color;
            GUI.DrawTexture(new Rect(rect.x + 2, rect.y + 2, (rect.width - 4) * Mathf.Clamp01(fraction), rect.height - 4), m_white);
            GUI.color = old;
        }

        void OnGUI()
        {
            Game game = Game.Instance;
            if (game == null || game.Player == null)
                return;

            EnsureStyles();

            float w = Screen.width, h = Screen.height;
            PlayerController player = game.Player;

            // money and the clock stay top right; health and armour live under the radar
            Shadowed(new Rect(w - 420, 20, 400, 44), "$" + game.Me.Money.ToString("D8"), m_money, new Color(0.2f, 0.62f, 0.25f));

            // the breath meter: under water, and while sprinting has used some
            Swimmer swim = player.Swim;
            if (swim != null && swim.Current == Swimmer.Mode.Under)
                Bar(new Rect(w - 220, 92, 200, 10), swim.Lungs, new Color(0.85f, 0.9f, 1f));
            else if (player.CurrentCar == null && player.Breath < 0.999f)
                Bar(new Rect(w - 220, 92, 200, 6), player.Breath, player.Winded ? new Color(0.9f, 0.5f, 0.2f) : new Color(0.85f, 0.85f, 0.3f));

            m_toast.alignment = TextAnchor.MiddleRight;
            Shadowed(new Rect(w - 420, 70, 400, 30), game.Clock.ClockText, m_toast, Color.white);
            m_toast.alignment = TextAnchor.MiddleCenter;

            Car car = player.CurrentCar;
            if (car != null)
                Shadowed(new Rect(w - 420, 100, 400, 44), Mathf.RoundToInt(Mathf.Abs(car.Speed) * 2.237f) + " mph", m_money, Color.white);

            // controls, bottom left (gamepad hints only while a gamepad is plugged in)
            string help;
            if (GameInput.PadConnected)
                help = car != null
                    ? "LS steer   RT gas   LT brake/reverse   A handbrake   L3 horn   Y exit   X spray   LB/RB radio   hold D-pad down radio wheel   R3 weapons   P waypoint   D-pad L/R time   Start pause"
                    : "LS move   RS look   B sprint   A jump   Y enter car   X use   RT fire   LT aim   LB/RB weapon   hold R3 weapon wheel   P waypoint   D-pad time   Start pause";
            else
                help = car != null
                    ? "W/S drive   A/D steer   Space handbrake   H horn   F exit   -/= radio   hold R radio wheel   Tab weapons   P waypoint   [ ] time   Esc pause"
                    : "WASD move   Shift sprint   Space jump   F enter car   E use   LMB fire   Q weapon   Tab weapon wheel   P waypoint   [ ] time   Esc pause";
            Shadowed(new Rect(20, h - 34, 1100, 24), help, m_label, Color.white);

            // messages, top centre
            float now = Time.unscaledTime;
            m_toasts.RemoveAll(t => t.until < now);
            for (int i = 0; i < m_toasts.Count; i++)
                Shadowed(new Rect(0, 24 + i * 28, w, 28), m_toasts[i].text, m_toast, new Color(1f, 0.9f, 0.4f));

            string hint = ActiveHint;
            if (hint != null && !game.Paused)
            {
                var size = m_title.CalcSize(new GUIContent(hint));
                var panel = new Rect((w - size.x) * 0.5f - 28f, h * 0.60f, size.x + 56f, 64f);
                Color old = GUI.color;
                GUI.color = new Color(0f, 0f, 0f, 0.72f);
                GUI.DrawTexture(panel, m_white);
                GUI.color = old;
                Shadowed(panel, hint, m_title, new Color(1f, 0.35f, 0.25f));
            }

            if (game.Paused)
                DrawPauseMenu(game, w, h);
        }

        // ---------- pause menu ----------

        int m_menuIndex;
        bool m_wasPaused;

        /// <summary>The pause menu entry the gamepad has highlighted.</summary>
        public int MenuIndex => m_menuIndex;

        /// <summary>Pause menu entries top to bottom: 0 resume, 1 save, 2 cheat codes, 3 new game, 4 quit,
        /// 5 sound, 6 crowds (street density, saved), and 7 stick look speed while a gamepad is plugged in.</summary>
        public int MenuCount => GameInput.PadConnected ? 8 : 7;
        public const int DensityEntry = 6;

        public string MenuLabel(Game game, int index)
        {
            switch (index)
            {
                case 0: return "Resume";
                case 1: return "Save game";
                case 2: return "Cheat codes";
                case 3: return "New game";
                case 4: return "Quit";
                case 5: return game.SoundOn ? "Sound: on" : "Sound: off";
                case DensityEntry: return "Crowds: " + Density.Label;
                default: return "Stick look speed: " + GameInput.LookSensitivity.ToString("0.##") + "x";
            }
        }

        public void ActivateMenu(Game game, int index)
        {
            switch (index)
            {
                case 0:
                    game.SetPaused(false);
                    break;
                case 1:
                    game.Save();
                    Sfx.Play("UI/Save", 0.6f);
                    Toast("Game saved");
                    break;
                case 2:
                    Toast(CheatCodes.ListText, 10f);
                    break;
                case 3:
                    game.NewGame();
                    game.SetPaused(false);
                    break;
                case 4:
                    game.Save();
#if UNITY_EDITOR
                    UnityEditor.EditorApplication.isPlaying = false;
#else
                    Application.Quit();
#endif
                    break;
                case 5:
                    game.SetSound(!game.SoundOn);
                    break;
                case DensityEntry:
                    Density.Cycle();
                    Toast("Crowds: " + Density.Label, 2f);
                    break;
                case 7:
                    GameInput.CycleLookSensitivity();
                    break;
            }
        }

        /// <summary>Gamepad navigation: d-pad or left stick up / down, A to choose, B (or Start) to resume.</summary>
        void Update()
        {
            Game game = Game.Instance;
            if (game == null || !game.Paused)
            {
                m_wasPaused = false;
                return;
            }
            if (!m_wasPaused)
            {
                m_wasPaused = true;
                m_menuIndex = 0;
            }

            int count = MenuCount;
            if (m_menuIndex >= count)
                m_menuIndex = count - 1;
            if (GameInput.MenuDown)
                m_menuIndex = (m_menuIndex + 1) % count;
            if (GameInput.MenuUp)
                m_menuIndex = (m_menuIndex + count - 1) % count;

            if (GameInput.MenuConfirm)
            {
                int chosen = m_menuIndex;
                GameInput.ConsumePad();
                ActivateMenu(game, chosen);
            }
            else if (GameInput.MenuBack)
            {
                GameInput.ConsumePad();
                game.SetPaused(false);
            }
        }

        void DrawPauseMenu(Game game, float w, float h)
        {
            Color old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.55f);
            GUI.DrawTexture(new Rect(0, 0, w, h), m_white);
            GUI.color = old;

            Shadowed(new Rect(0, h * 0.22f, w, 60), "PALM CITY", m_title, new Color(1f, 0.55f, 0.75f));

            float bw = 260, bh = 44, x = w * 0.5f - bw * 0.5f, y = h * 0.34f;
            bool pad = GameInput.PadConnected;
            int count = MenuCount;
            for (int i = 0; i < count; i++)
            {
                Rect r = new Rect(x, y + 50 * i, bw, bh);
                if (pad && i == m_menuIndex)
                {
                    // highlight for the gamepad selection
                    GUI.color = new Color(1f, 0.55f, 0.75f, 0.9f);
                    GUI.DrawTexture(new Rect(r.x - 4, r.y - 4, r.width + 8, r.height + 8), m_white);
                    GUI.color = old;
                }
                if (GUI.Button(r, MenuLabel(game, i)))
                    ActivateMenu(game, i);
            }
            if (pad)
            {
                Shadowed(new Rect(0, y + 50 * count + 6, w, 24), "D-pad / left stick to move   A choose   B resume", m_toast, Color.white);
#if ENABLE_INPUT_SYSTEM
                // which controller the game sees and what its triggers read: RT held should show RT 1.00, LT 0.00
                Shadowed(new Rect(0, y + 50 * count + 34, w, 24), "Controller: " + GameInput.PadInfo, m_toast, new Color(0.85f, 0.85f, 0.85f));
                Shadowed(new Rect(0, y + 50 * count + 58, w, 24), GameInput.PadLive, m_toast, new Color(0.85f, 0.85f, 0.85f));
#endif
            }
        }
    }

    /// <summary>
    /// Classic cheat codes: type the letters during play, no text box needed.
    /// </summary>
    public class CheatCodes : MonoBehaviour
    {
        struct Cheat
        {
            public string code;
            public string description;
            public System.Func<Game, string> apply;
        }

        static readonly List<Cheat> s_cheats = new List<Cheat>
        {
            new Cheat { code = "HESOYAM", description = "health, armour, repair, $250,000", apply = g =>
            {
                g.Player.health = g.Player.maxHealth;
                g.Player.armour = g.Player.maxArmour;
                if (g.Player.CurrentCar != null) g.Player.CurrentCar.Repair();
                g.Me.Earn(250000);
                return "Health, armour, repair and $250,000";
            }},
            new Cheat { code = "AIWPRTON", description = "tank", apply = g => SpawnCar(g, CarType.Tank, "Tank") },
            new Cheat { code = "VROCKPOKEY", description = "sports car", apply = g => SpawnCar(g, CarType.Sports, "Sports car") },
            new Cheat { code = "JQNTDMH", description = "truck", apply = g => SpawnCar(g, CarType.Truck, "Truck") },
            new Cheat { code = "OLDSPEEDDEMON", description = "sedan", apply = g => SpawnCar(g, CarType.Sedan, "Sedan") },
            new Cheat { code = "NIGHTPROWLER", description = "midnight", apply = g => { g.Clock.SetHour(0f); return "Midnight"; } },
            new Cheat { code = "AFZLLQLL", description = "sunny noon", apply = g => { g.Clock.SetHour(12f); return "Sunny noon"; } },
            new Cheat { code = "BTCDBCB", description = "fat", apply = g => { g.Life.SetStats(g.Life.Muscle, 100f, g.Life.Stamina); return "Fat"; } },
            new Cheat { code = "JYSDSOD", description = "max muscle", apply = g => { g.Life.SetStats(100f, g.Life.Fat, g.Life.Stamina); return "Max muscle"; } },
            new Cheat { code = "KVGYZQK", description = "skinny", apply = g => { g.Life.SetStats(0f, 0f, g.Life.Stamina); return "Skinny"; } },
            new Cheat { code = "VKYPQCF", description = "max stamina", apply = g => { g.Life.SetStats(g.Life.Muscle, g.Life.Fat, 100f); return "Max stamina"; } },
            new Cheat { code = "LXGIWYL", description = "weapons", apply = g =>
            {
                g.Arms.Give(Weapons.Kind.Shotgun, 60); g.Arms.Give(Weapons.Kind.Smg, 300); g.Arms.Give(Weapons.Kind.Pistol, 120);
                return "Weapons";
            }},
            new Cheat { code = "OSRBLHH", description = "wanted +2", apply = g => { g.Me.SetStars(g.Me.Stars + 2); return "Wanted level up"; } },
            new Cheat { code = "ASNAEB", description = "clear wanted", apply = g => { g.Me.ClearWanted(); return "Wanted level cleared"; } },
            new Cheat { code = "LJSPQK", description = "max wanted", apply = g => { g.Me.SetStars(Wanted.MaxStars); return "Most wanted"; } },
            new Cheat { code = "GOODBYECRUELWORLD", description = "respawn", apply = g => { g.Respawn("Wasted"); return null; } },
        };

        public static string ListText
        {
            get
            {
                var parts = new List<string>();
                foreach (Cheat c in s_cheats)
                    parts.Add(c.code + " (" + c.description + ")");
                return string.Join("   ", parts);
            }
        }

        string m_buffer = "";

        static string SpawnCar(Game game, CarType type, string label)
        {
            Transform p = game.Player.CurrentCar != null ? game.Player.CurrentCar.transform : game.Player.transform;
            Vector3 forward = Quaternion.Euler(0f, game.Player.lookYaw, 0f) * Vector3.forward;
            Car.Spawn(type, p.position + forward * 8f + Vector3.up * 0.5f, Quaternion.LookRotation(forward));
            return label + " spawned";
        }

        /// <summary>Applies a cheat by its code. Returns false if the code is unknown.</summary>
        public static bool Apply(string code)
        {
            Game game = Game.Instance;
            if (game == null || game.Player == null)
                return false;

            foreach (Cheat cheat in s_cheats)
            {
                if (!string.Equals(cheat.code, code, System.StringComparison.OrdinalIgnoreCase))
                    continue;

                string message = cheat.apply(game);
                Sfx.Play("UI/Cheat", 0.7f);
                if (!string.IsNullOrEmpty(message))
                    game.Hud.Toast("Cheat activated: " + message);
                return true;
            }

            return false;
        }

        void Update()
        {
            if (GameInput.overrideEnabled)
                return;

            string typed = Input.inputString;
            if (string.IsNullOrEmpty(typed))
                return;

            foreach (char ch in typed)
            {
                if (char.IsLetter(ch))
                    m_buffer += char.ToUpperInvariant(ch);
            }

            if (m_buffer.Length > 32)
                m_buffer = m_buffer.Substring(m_buffer.Length - 32);

            foreach (Cheat cheat in s_cheats)
            {
                if (m_buffer.EndsWith(cheat.code, System.StringComparison.Ordinal))
                {
                    m_buffer = "";
                    Apply(cheat.code);
                    break;
                }
            }
        }
    }
}
