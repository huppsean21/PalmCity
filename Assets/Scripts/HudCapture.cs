using System.Collections.Generic;
using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// Draws the HUD's text and boxes from the same <see cref="Hud.Layout"/> rects the live HUD uses, with
    /// immediate-mode GL and the built-in font, so a batchmode picture (where OnGUI is never drawn) shows the money,
    /// clock, speed, weapon and rounds, district title, messages, banner and cheat list in the same places.
    /// Call it between GL.PushMatrix/LoadPixelMatrix(0, w, h, 0) and PopMatrix with a render texture active.
    /// </summary>
    public static class HudCapture
    {
        public const int MoneyPx = 34, ToastPx = 20, RowPx = 18, TitlePx = 40, WeaponNamePx = 22, WeaponAmmoPx = 30, ZonePx = 46;

        /// <summary>A test turns the text drawing off to show what pictures looked like before.</summary>
        public static bool LegacyNoTextForTest;
        /// <summary>Draw the cheat panel and its title, but no row text (baseline for the picture check).</summary>
        public static bool LegacyNoCheatRowsForTest;
        /// <summary>Draw the old one-column scrolling list, so the last codes are clipped.</summary>
        public static bool LegacyClipCheatListForTest;

        static Font s_font;
        static bool s_fontTried;

        public static Font Font
        {
            get
            {
                if (s_font == null && !s_fontTried)
                {
                    s_fontTried = true;
                    try { s_font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); }
                    catch (System.Exception) { s_font = null; }
                }
                return s_font;
            }
        }

        public static bool FontReady => Font != null;

        public static Color ZoneColor(float alpha) => new Color(0.98f, 0.9f, 0.62f, alpha);

        public static float Width(string s, int px, FontStyle style)
        {
            if (string.IsNullOrEmpty(s) || !FontReady) return 0f;
            Font.RequestCharactersInTexture(s, px, style);
            float w = 0f;
            foreach (char c in s)
                if (Font.GetCharacterInfo(c, out CharacterInfo ci, px, style))
                    w += ci.advance;
            return w;
        }

        /// <summary>Greedy word wrap into lines no wider than <paramref name="width"/> (a word longer than a line is split).</summary>
        public static List<string> Wrap(string text, float width, int px, FontStyle style)
        {
            var lines = new List<string>();
            if (string.IsNullOrEmpty(text)) { lines.Add(""); return lines; }
            string line = "";
            foreach (string word in text.Split(' '))
            {
                string w = word;
                string trial = line.Length == 0 ? w : line + " " + w;
                if (Width(trial, px, style) <= width) { line = trial; continue; }
                if (line.Length > 0) { lines.Add(line); line = ""; }
                while (Width(w, px, style) > width && w.Length > 1)
                {
                    int n = w.Length - 1;
                    while (n > 1 && Width(w.Substring(0, n), px, style) > width) n--;
                    lines.Add(w.Substring(0, n));
                    w = w.Substring(n);
                }
                line = w;
            }
            lines.Add(line);
            return lines;
        }

        public static void Fill(Rect r, Color c)
        {
            Graphics.DrawTexture(r, Texture2D.whiteTexture, new Rect(0, 0, 1, 1), 0, 0, 0, 0, c);
        }

        /// <summary>One line of text centred vertically in the rect.</summary>
        public static void Text(Rect r, string s, int px, FontStyle style, TextAnchor anchor, Color c)
        {
            if (string.IsNullOrEmpty(s) || !FontReady) return;
            Font.RequestCharactersInTexture(s, px, style);
            float w = Width(s, px, style);
            float x = r.x;
            if (anchor == TextAnchor.UpperCenter || anchor == TextAnchor.MiddleCenter || anchor == TextAnchor.LowerCenter) x = r.center.x - w * 0.5f;
            else if (anchor == TextAnchor.UpperRight || anchor == TextAnchor.MiddleRight || anchor == TextAnchor.LowerRight) x = r.xMax - w;
            Font.GetCharacterInfo('H', out CharacterInfo cap, px, style);
            float baseline = r.center.y + cap.maxY * 0.5f;

            Font.material.SetPass(0);
            GL.Begin(GL.QUADS);
            GL.Color(c);
            foreach (char ch in s)
            {
                if (!Font.GetCharacterInfo(ch, out CharacterInfo ci, px, style)) continue;
                float x0 = x + ci.minX, x1 = x + ci.maxX, y0 = baseline - ci.maxY, y1 = baseline - ci.minY;
                GL.TexCoord(ci.uvTopLeft); GL.Vertex3(x0, y0, 0f);
                GL.TexCoord(ci.uvTopRight); GL.Vertex3(x1, y0, 0f);
                GL.TexCoord(ci.uvBottomRight); GL.Vertex3(x1, y1, 0f);
                GL.TexCoord(ci.uvBottomLeft); GL.Vertex3(x0, y1, 0f);
                x += ci.advance;
            }
            GL.End();
        }

        /// <summary>Text with a dark drop shadow, as the live HUD does.</summary>
        public static void Shadowed(Rect r, string s, int px, FontStyle style, TextAnchor anchor, Color c)
        {
            Text(new Rect(r.x + 2f, r.y + 2f, r.width, r.height), s, px, style, anchor, new Color(0f, 0f, 0f, c.a));
            Text(r, s, px, style, anchor, c);
        }

        static void Outlined(Rect r, string s, int px, FontStyle style, TextAnchor anchor, Color c)
        {
            Color k = new Color(0f, 0f, 0f, 0.9f * c.a);
            for (int dx = -1; dx <= 2; dx += 3)
                for (int dy = -1; dy <= 2; dy += 3)
                    Text(new Rect(r.x + dx, r.y + dy, r.width, r.height), s, px, style, anchor, k);
            Text(r, s, px, style, anchor, c);
        }

        /// <summary>The wrapped line count of each queued message at this width, as the live HUD measures them.</summary>
        static List<int> ToastLines(Hud hud, float width)
        {
            var lines = new List<int>();
            foreach (string t in hud.ToastTexts)
                lines.Add(Mathf.Max(1, Wrap(t, width, ToastPx, FontStyle.Bold).Count));
            return lines;
        }

        /// <summary>
        /// Everything the live HUD draws with OnGUI except the radar and its bars (the caller paints those), laid out
        /// for a picture <paramref name="w"/> by <paramref name="h"/>. <paramref name="cheats"/> adds the pause menu's cheat list.
        /// </summary>
        public static Hud.Layout DrawHud(Hud hud, Game game, float w, float h, bool cheats)
        {
            Rect all = new Rect(0, 0, w, h);
            Hud.Layout probe = Hud.ComputeLayout(w, h, all, new[] { 1 }, CheatCodes.Count);
            if (LegacyNoTextForTest || hud == null || game == null || game.Player == null || !FontReady)
                return probe;

            Hud.Layout L = Hud.ComputeLayout(w, h, all, ToastLines(hud, probe.toasts[0].width), CheatCodes.Count);
            Color gold = new Color(1f, 0.9f, 0.4f);

            Shadowed(L.money, "$" + game.Me.Money.ToString("D8"), MoneyPx, FontStyle.Bold, TextAnchor.MiddleRight, new Color(0.2f, 0.62f, 0.25f));
            Shadowed(L.clock, game.Clock.ClockText, ToastPx, FontStyle.Bold, TextAnchor.MiddleRight, Color.white);
            Car car = game.Player.CurrentCar;
            if (car != null)
                Shadowed(L.speed, Mathf.RoundToInt(Mathf.Abs(car.Speed) * 2.237f) + " mph", MoneyPx, FontStyle.Bold, TextAnchor.MiddleRight, Color.white);

            Hud.WeaponLines(game.Arms, out string wname, out string ammo, out bool low);
            Shadowed(new Rect(L.weapon.x, L.weapon.y, L.weapon.width, L.weapon.height * 0.45f), wname, WeaponNamePx, FontStyle.Bold, TextAnchor.MiddleRight, new Color(1f, 0.95f, 0.8f));
            if (ammo != null)
                Shadowed(new Rect(L.weapon.x, L.weapon.y + L.weapon.height * 0.45f, L.weapon.width, L.weapon.height * 0.55f), ammo, WeaponAmmoPx,
                    FontStyle.Bold, TextAnchor.MiddleRight, low ? new Color(1f, 0.3f, 0.25f) : Color.white);

            int i = 0;
            foreach (string t in hud.ToastTexts)
            {
                if (i >= L.toasts.Length) break;
                Rect r = L.toasts[i++];
                List<string> lines = Wrap(t, r.width, ToastPx, FontStyle.Bold);
                for (int k = 0; k < lines.Count; k++)
                    Shadowed(new Rect(r.x, r.y + k * Hud.ToastLineHeight, r.width, Hud.ToastLineHeight), lines[k], ToastPx, FontStyle.Bold, TextAnchor.MiddleCenter, gold);
            }

            string banner = hud.ActiveBanner;
            if (banner != null)
            {
                float a = hud.BannerAlpha;
                Shadowed(new Rect(L.banner.x, L.banner.y, L.banner.width, 44f), banner, TitlePx, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(1f, 0.9f, 0.4f, a));
                if (!string.IsNullOrEmpty(hud.BannerSub))
                    Shadowed(new Rect(L.banner.x, L.banner.y + 44f, L.banner.width, 26f), hud.BannerSub, ToastPx, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, a));
            }

            float za = hud.ZoneAlpha;
            if (!cheats && za > 0f && hud.Zone.Text != null)
                Outlined(L.zone, hud.Zone.Text, ZonePx, FontStyle.BoldAndItalic, TextAnchor.MiddleRight, ZoneColor(za));

            if (cheats)
            {
                if (LegacyClipCheatListForTest)
                    L = Hud.LegacyClipCheatLayout(w, h, all, CheatCodes.Count);
                DrawCheats(L);
            }
            return L;
        }

        static void DrawCheats(Hud.Layout L)
        {
            Fill(new Rect(0, 0, L.safe.xMax + 12f, L.safe.yMax + 12f), new Color(0f, 0f, 0f, 0.55f));
            Fill(L.cheatPanel, new Color(0.05f, 0.05f, 0.08f, 0.92f));
            Rect p = L.cheatPanel;
            Shadowed(new Rect(p.x, p.y + 8f, p.width, 44f), "CHEAT CODES", TitlePx, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(1f, 0.55f, 0.75f));
            Shadowed(new Rect(p.x, p.y + 52f, p.width, 24f), L.cheatFits ? "Type a code during play   Esc resumes" : "Type a code during play   wheel to scroll   Esc resumes",
                ToastPx, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(0.85f, 0.85f, 0.85f));
            if (LegacyNoCheatRowsForTest)
                return;
            var entries = CheatCodes.Entries;
            for (int i = 0; i < entries.Count; i++)
            {
                Rect cell = Hud.CheatCell(L, i);
                Rect row = new Rect(L.cheatView.x + cell.x, L.cheatView.y + cell.y, cell.width - 8f, cell.height);
                if (row.yMax > L.cheatView.yMax + 0.5f) continue;   // the scrolling list shows what fits
                if ((i % Mathf.Max(1, L.cheatRowsPerColumn) & 1) == 0) Fill(row, new Color(1f, 1f, 1f, 0.05f));
                float codeW = row.width * Hud.CheatCodeShare;
                Shadowed(new Rect(row.x + 8f, row.y, codeW - 8f, row.height), entries[i].code, RowPx, FontStyle.Bold, TextAnchor.MiddleLeft, new Color(1f, 0.9f, 0.4f));
                Shadowed(new Rect(row.x + codeW, row.y, row.width - codeW - 8f, row.height), entries[i].description, RowPx, FontStyle.Normal, TextAnchor.MiddleLeft, Color.white);
            }
        }
    }
}
