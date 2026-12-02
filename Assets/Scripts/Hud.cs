using System.Collections.Generic;
using UnityEngine;

namespace PalmCity
{
    /// <summary>On-screen display: money, health, speed, short messages and the pause menu.</summary>
    public partial class Hud : MonoBehaviour
    {
        struct ToastEntry
        {
            public string text;
            public float until;
        }

        readonly List<ToastEntry> m_toasts = new List<ToastEntry>();
        GUIStyle m_money, m_label, m_toast, m_title;
        Texture2D m_white;

        public void Toast(string text, float seconds = 4f)
        {
            m_toasts.Add(new ToastEntry { text = text, until = Time.unscaledTime + seconds });
            if (m_toasts.Count > 5)
                m_toasts.RemoveAt(0);
            Debug.Log("TOAST: " + text);
        }

        // ---------- layout: one place for every rect, inside the screen's safe area, for any aspect ratio ----------

        public struct Layout
        {
            public Rect safe, money, clock, speed, breath, banner, cheatPanel, weapon, zone, cheatView;
            public Rect[] toasts;
            /// <summary>How the cheat list is laid out: columns of rows, and whether every row is on screen at once (else it scrolls).</summary>
            public int cheatColumns, cheatRowsPerColumn;
            public bool cheatFits;
            public float cheatCellWidth;
        }

        public const float ToastLineHeight = 26f, ToastMaxWidth = 760f, CheatRowHeight = 30f, CheatMinCellWidth = 520f;
        /// <summary>Panel height above and below the rows: title, help line, the Back button.</summary>
        public const float CheatChrome = 140f;

        /// <summary>Where cheat <paramref name="i"/> goes when the list fits on screen: columns fill top to bottom, in the view's own coordinates.</summary>
        public static Rect CheatCell(Layout L, int i)
        {
            int per = Mathf.Max(1, L.cheatRowsPerColumn);
            return new Rect((i / per) * L.cheatCellWidth, (i % per) * CheatRowHeight, L.cheatCellWidth, CheatRowHeight);
        }
        public const float CheatCodeShare = 0.42f;

        /// <summary>The safe area in GUI coordinates (top-left origin), with a small margin.</summary>
        public static Rect GuiSafe(float w, float h, Rect screenSafe)
        {
            Rect r = new Rect(screenSafe.x, h - screenSafe.yMax, screenSafe.width, screenSafe.height);
            return new Rect(r.x + 12f, r.y + 12f, Mathf.Max(0f, r.width - 24f), Mathf.Max(0f, r.height - 24f));
        }

        /// <summary>
        /// Where everything goes: money, clock and speed down the top-right corner; messages top-centre, wrapped,
        /// never as wide as the right-hand column; the cheat banner and the cheat list centred below them.
        /// <paramref name="toastLines"/> is how many wrapped lines each message needs.
        /// </summary>
        public static Layout ComputeLayout(float w, float h, Rect screenSafe, IList<int> toastLines, int cheatRows)
        {
            var L = new Layout();
            Rect s = GuiSafe(w, h, screenSafe);
            L.safe = s;
            float col = Mathf.Min(400f, s.width * 0.32f);
            L.money = new Rect(s.xMax - col, s.y, col, 44f);
            L.clock = new Rect(s.xMax - col, L.money.yMax + 4f, col, 28f);
            L.breath = new Rect(s.xMax - Mathf.Min(200f, col), L.clock.yMax + 2f, Mathf.Min(200f, col), 10f);
            L.speed = new Rect(s.xMax - col, L.breath.yMax + 2f, col, 44f);
            // the weapon and its rounds sit under the speed, in the same column
            L.weapon = new Rect(s.xMax - col, L.speed.yMax + 4f, col, 56f);
            // the district title: bottom right, clear of the help line along the bottom left
            float zw = Mathf.Min(620f, s.width * 0.6f);
            L.zone = new Rect(s.xMax - zw, s.yMax - 150f, zw, 60f);
            float colBottom = L.weapon.yMax;

            // messages: centred, as wide as fits left of the money column (mirrored), or under the column if narrow
            float cx = s.center.x;
            float half = Mathf.Min(ToastMaxWidth * 0.5f, L.money.x - 16f - cx, cx - s.x);
            float tx, tw, ty;
            if (half >= 180f) { tw = half * 2f; tx = cx - half; ty = s.y; }
            else { tw = Mathf.Min(ToastMaxWidth, s.width); tx = s.x + (s.width - tw) * 0.5f; ty = colBottom + 8f; }
            int n = toastLines != null ? toastLines.Count : 0;
            L.toasts = new Rect[n];
            for (int i = 0; i < n; i++)
            {
                float th = Mathf.Max(1, toastLines[i]) * ToastLineHeight;
                th = Mathf.Min(th, Mathf.Max(ToastLineHeight, s.yMax - ty));
                L.toasts[i] = new Rect(tx, ty, tw, th);
                ty += th + 2f;
            }

            float bw = Mathf.Min(560f, s.width - 40f);
            float top = Mathf.Max(colBottom + 12f, s.y + s.height * 0.26f);
            L.banner = new Rect(cx - bw * 0.5f, top, bw, 70f);

            // the cheat list: one column if every row fits, else two or three, else it scrolls
            float maxH = s.yMax - (colBottom + 12f);
            int rows = Mathf.Max(1, cheatRows);
            int cols = 1;
            bool fits = false;
            float pw = Mathf.Min(720f, s.width - 40f);
            for (int c = 1; c <= 3; c++)
            {
                float cw = Mathf.Min(c == 1 ? 720f : c == 2 ? 1200f : 1700f, s.width - 40f);
                if (c > 1 && (cw - 40f) / c < CheatMinCellWidth) break;
                int per = Mathf.CeilToInt(rows / (float)c);
                if (CheatChrome + per * CheatRowHeight <= maxH)
                {
                    cols = c; pw = cw; fits = true;
                    break;
                }
            }
            int perCol = fits ? Mathf.CeilToInt(rows / (float)cols) : rows;
            float ph = Mathf.Min(CheatChrome + (fits ? perCol : rows) * CheatRowHeight, maxH);
            float py = Mathf.Max(colBottom + 12f, s.y + (s.height - ph) * 0.5f);
            ph = Mathf.Min(ph, s.yMax - py);
            L.cheatPanel = new Rect(cx - pw * 0.5f, py, pw, ph);
            L.cheatView = new Rect(L.cheatPanel.x + 20f, L.cheatPanel.y + 84f, pw - 40f, Mathf.Max(0f, ph - 136f));
            L.cheatColumns = cols;
            L.cheatRowsPerColumn = perCol;
            L.cheatFits = fits;
            L.cheatCellWidth = L.cheatView.width / cols;
            return L;
        }

        /// <summary>
        /// The old one-column cheat list: the panel is 110 px plus a row per code, and the view is 136 px
        /// shorter, so the last codes do not fit. Used only to prove the picture check still fails a clipped list.
        /// </summary>
        public static Layout LegacyClipCheatLayout(float w, float h, Rect screenSafe, int cheatRows)
        {
            Layout L = ComputeLayout(w, h, screenSafe, new int[0], cheatRows);
            Rect s = L.safe;
            float colBottom = L.weapon.yMax;
            int rows = Mathf.Max(1, cheatRows);
            float oldPh = Mathf.Min(110f + rows * CheatRowHeight, s.yMax - (colBottom + 12f));
            float pw = Mathf.Min(720f, s.width - 40f);
            float cx = s.center.x;
            float py = Mathf.Max(colBottom + 12f, s.y + (s.height - oldPh) * 0.5f);
            oldPh = Mathf.Min(oldPh, s.yMax - py);
            L.cheatPanel = new Rect(cx - pw * 0.5f, py, pw, oldPh);
            L.cheatView = new Rect(L.cheatPanel.x + 20f, L.cheatPanel.y + 84f, pw - 40f, Mathf.Max(0f, oldPh - 136f));
            L.cheatColumns = 1;
            L.cheatRowsPerColumn = rows;
            L.cheatFits = false;
            L.cheatCellWidth = L.cheatView.width;
            return L;
        }

        // ---------- the San Andreas style cheat banner ----------

        string m_banner, m_bannerSub;
        float m_bannerAt = -10f;
        public const float BannerHold = 1.5f, BannerFade = 0.5f;

        /// <summary>A short message centred on screen that fades after about two seconds ("Cheat activated").</summary>
        public void Banner(string text, string sub = null)
        {
            m_banner = text;
            m_bannerSub = sub;
            m_bannerAt = Time.unscaledTime;
            Debug.Log("BANNER: " + text + (sub != null ? " (" + sub + ")" : ""));
        }

        /// <summary>The banner on screen now, or null once it has faded.</summary>
        public string BannerSub => m_bannerSub;
        public string ActiveBanner => m_banner != null && Time.unscaledTime - m_bannerAt < BannerHold + BannerFade ? m_banner : null;
        public float BannerAlpha => Mathf.Clamp01(1f - (Time.unscaledTime - m_bannerAt - BannerHold) / BannerFade);

        // ---------- the cheat list, a scrolling panel in the pause menu ----------

        bool m_cheatsOpen;
        Vector2 m_cheatScroll;
        /// <summary>True while the pause menu shows the cheat list.</summary>
        public bool CheatsOpen => m_cheatsOpen;
        public float CheatScroll => m_cheatScroll.y;
        public void OpenCheats(bool open) { m_cheatsOpen = open; m_cheatScroll = Vector2.zero; }
        /// <summary>Messages queued now (tests).</summary>
        public IEnumerable<string> ToastTexts { get { foreach (var t in m_toasts) if (t.until >= Time.unscaledTime) yield return t.text; } }

        void EnsureStyles()
        {
            if (m_money != null)
                return;

            m_white = Texture2D.whiteTexture;
            m_money = new GUIStyle(GUI.skin.label) { fontSize = 34, fontStyle = FontStyle.Bold, alignment = TextAnchor.UpperRight };
            m_label = new GUIStyle(GUI.skin.label) { fontSize = 16, alignment = TextAnchor.UpperLeft };
            m_toast = new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            m_title = new GUIStyle(GUI.skin.label) { fontSize = 40, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            m_toastWrap = new GUIStyle(m_toast) { wordWrap = true, clipping = TextClipping.Clip };
            m_row = new GUIStyle(GUI.skin.label) { fontSize = HudCapture.RowPx, alignment = TextAnchor.MiddleLeft };
            m_rowCode = new GUIStyle(m_row) { fontStyle = FontStyle.Bold };
        }

        GUIStyle m_toastWrap, m_row, m_rowCode;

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
            float now = Time.unscaledTime;
            m_toasts.RemoveAll(t => t.until < now);
            var lines = new List<int>();
            {
                Layout probe = ComputeLayout(w, h, Screen.safeArea, new[] { 1 }, CheatCodes.Count);
                float tw = probe.toasts[0].width;
                foreach (var t in m_toasts)
                    lines.Add(Mathf.Max(1, Mathf.CeilToInt(m_toastWrap.CalcHeight(new GUIContent(t.text), tw) / ToastLineHeight - 0.05f)));
            }
            Layout L = ComputeLayout(w, h, Screen.safeArea, lines, CheatCodes.Count);

            // money and the clock stay top right; health and armour live under the radar
            Shadowed(L.money, "$" + game.Me.Money.ToString("D8"), m_money, new Color(0.2f, 0.62f, 0.25f));

            // the breath meter: under water, and while sprinting has used some
            Swimmer swim = player.Swim;
            if (swim != null && swim.Current == Swimmer.Mode.Under)
                Bar(L.breath, swim.Lungs, new Color(0.85f, 0.9f, 1f));
            else if (player.CurrentCar == null && player.Breath < 0.999f)
                Bar(new Rect(L.breath.x, L.breath.y, L.breath.width, 6f), player.Breath, player.Winded ? new Color(0.9f, 0.5f, 0.2f) : new Color(0.85f, 0.85f, 0.3f));

            m_toast.alignment = TextAnchor.MiddleRight;
            Shadowed(L.clock, game.Clock.ClockText, m_toast, Color.white);
            m_toast.alignment = TextAnchor.MiddleCenter;

            Car car = player.CurrentCar;
            if (car != null)
                Shadowed(L.speed, Mathf.RoundToInt(Mathf.Abs(car.Speed) * 2.237f) + " mph", m_money, Color.white);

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

            // messages, top centre, wrapped inside their own column (never over the money and clock)
            for (int i = 0; i < m_toasts.Count && i < L.toasts.Length; i++)
                Shadowed(L.toasts[i], m_toasts[i].text, m_toastWrap, new Color(1f, 0.9f, 0.4f));

            // "Cheat activated": centred, held a moment, then fades
            if (ActiveBanner != null)
            {
                Color keep = GUI.color;
                float a = BannerAlpha;
                GUI.color = new Color(1f, 1f, 1f, a);
                Shadowed(new Rect(L.banner.x, L.banner.y, L.banner.width, 44f), m_banner, m_title, new Color(1f, 0.9f, 0.4f, a));
                if (!string.IsNullOrEmpty(m_bannerSub))
                    Shadowed(new Rect(L.banner.x, L.banner.y + 44f, L.banner.width, 26f), m_bannerSub, m_toast, new Color(1f, 1f, 1f, a));
                GUI.color = keep;
            }

            DrawZoneAndWeapon(game, L);

            if (game.Paused)
                DrawPauseMenu(game, w, h, L);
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
                    OpenCheats(!m_cheatsOpen);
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
                m_cheatsOpen = false;
                return;
            }
            if (!m_wasPaused)
            {
                m_wasPaused = true;
                m_menuIndex = 0;
            }

            if (m_cheatsOpen)
            {
                // the list scrolls on the d-pad / left stick; A or B closes it (Esc still resumes the game)
                if (GameInput.MenuDown) m_cheatScroll.y += CheatRowHeight * 2f;
                if (GameInput.MenuUp) m_cheatScroll.y = Mathf.Max(0f, m_cheatScroll.y - CheatRowHeight * 2f);
                m_cheatScroll.y = Mathf.Min(m_cheatScroll.y, Mathf.Max(0f, CheatCodes.Count * CheatRowHeight - CheatRowHeight * 4f));
                if (GameInput.MenuConfirm || GameInput.MenuBack)
                {
                    GameInput.ConsumePad();
                    m_cheatsOpen = false;
                }
                return;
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

        void DrawPauseMenu(Game game, float w, float h, Layout L)
        {
            Color old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.55f);
            GUI.DrawTexture(new Rect(0, 0, w, h), m_white);
            GUI.color = old;

            if (m_cheatsOpen)
            {
                DrawCheatList(L);
                return;
            }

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
                Shadowed(new Rect(0, y + 50 * count + 6, w, 24), "D-pad / left stick to move   A choose   B resume", m_toast, Color.white);
        }
    }

    public partial class Hud
    {
        void DrawCheatList(Layout L)
        {
            Rect panel = L.cheatPanel;
            Color old = GUI.color;
            GUI.color = new Color(0.05f, 0.05f, 0.08f, 0.92f);
            GUI.DrawTexture(panel, m_white);
            GUI.color = old;
            Shadowed(new Rect(panel.x, panel.y + 8f, panel.width, 44f), "CHEAT CODES", m_title, new Color(1f, 0.55f, 0.75f));
            string help = L.cheatFits
                ? "Type a code during play   Esc resumes"
                : GameInput.PadConnected ? "Type a code during play   D-pad to scroll   A / B back" : "Type a code during play   wheel to scroll   Esc resumes";
            Shadowed(new Rect(panel.x, panel.y + 52f, panel.width, 24f), help, m_toast, new Color(0.85f, 0.85f, 0.85f));

            Rect view = L.cheatView;
            var entries = CheatCodes.Entries;
            if (L.cheatFits)
            {
                // every code on screen at once: columns of rows, no scrolling
                for (int i = 0; i < entries.Count; i++)
                {
                    Rect cell = CheatCell(L, i);
                    Rect row = new Rect(view.x + cell.x, view.y + cell.y, cell.width - 8f, cell.height);
                    if ((i % Mathf.Max(1, L.cheatRowsPerColumn) & 1) == 0)
                    {
                        GUI.color = new Color(1f, 1f, 1f, 0.05f);
                        GUI.DrawTexture(row, m_white);
                        GUI.color = old;
                    }
                    float codeW = row.width * CheatCodeShare;
                    Shadowed(new Rect(row.x + 8f, row.y, codeW - 8f, row.height), entries[i].code, m_rowCode, new Color(1f, 0.9f, 0.4f));
                    Shadowed(new Rect(row.x + codeW, row.y, row.width - codeW - 8f, row.height), entries[i].description, m_row, Color.white);
                }
            }
            else
            {
                Rect content = new Rect(0f, 0f, view.width - 20f, entries.Count * CheatRowHeight);
                m_cheatScroll = GUI.BeginScrollView(view, m_cheatScroll, content);
                for (int i = 0; i < entries.Count; i++)
                {
                    Rect row = new Rect(0f, i * CheatRowHeight, content.width, CheatRowHeight);
                    if ((i & 1) == 0)
                    {
                        GUI.color = new Color(1f, 1f, 1f, 0.05f);
                        GUI.DrawTexture(row, m_white);
                        GUI.color = old;
                    }
                    float codeW = row.width * CheatCodeShare;
                    Shadowed(new Rect(row.x + 8f, row.y, codeW - 8f, row.height), entries[i].code, m_rowCode, new Color(1f, 0.9f, 0.4f));
                    Shadowed(new Rect(row.x + codeW, row.y, row.width - codeW - 8f, row.height), entries[i].description, m_row, Color.white);
                }
                GUI.EndScrollView();
            }
            if (GUI.Button(new Rect(panel.center.x - 80f, panel.yMax - 46f, 160f, 36f), "Back"))
                m_cheatsOpen = false;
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

        public static int Count => s_cheats.Count;
        /// <summary>Every cheat's code and what it does, one per row of the pause menu's list.</summary>
        public static IReadOnlyList<(string code, string description)> Entries
        {
            get
            {
                var list = new List<(string, string)>();
                foreach (Cheat c in s_cheats) list.Add((c.code, c.description));
                return list;
            }
        }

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
                // San Andreas: a short "Cheat activated", centred, gone in about two seconds
                if (game.Hud != null)
                    game.Hud.Banner("Cheat activated", string.IsNullOrEmpty(message) ? null : message);
                return true;
            }

            return false;
        }

        /// <summary>Feeds letters into the cheat buffer the same way a keypress does, for tests that drive the player with input overrides.</summary>
        public void FeedLetters(string letters)
        {
            if (string.IsNullOrEmpty(letters)) return;
            foreach (char ch in letters)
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

        /// <summary>Types a cheat from a test, even while <see cref="GameInput.overrideEnabled"/> is on.</summary>
        public static void TypeForTest(string letters)
        {
            CheatCodes inst = Object.FindObjectOfType<CheatCodes>();
            if (inst != null) inst.FeedLetters(letters);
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
