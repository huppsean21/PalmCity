using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Unity.Profiling;

namespace PalmCity
{
    /// <summary>
    /// HUD gap 9: the district title that fades in on entering a part of town, the weapon and rounds readout in the
    /// HUD's own layout, a cheat list with every code on screen at once, and a batchmode capture that draws the HUD's
    /// text and boxes from the same layout (OnGUI is never drawn in batchmode, so the clips were bare).
    /// Each check has a companion that shows the old behaviour really fails it.
    /// </summary>
    public partial class SmokeTest
    {
        static Vector3 GroundAt(float x, float z)
        {
            if (Physics.Raycast(new Vector3(x, 600f, z), Vector3.down, out RaycastHit hit, 1200f))
                return hit.point + Vector3.up * 1.2f;
            return new Vector3(x, 3f, z);
        }

        /// <summary>A spot that the game really calls this district (areas overlap, and the first one listed wins).</summary>
        static bool SpotIn(District d, out Vector3 spot)
        {
            foreach (WorldMap.Area a in WorldMap.Districts)
            {
                if (a.district != d) continue;
                for (int i = 1; i < 8; i++)
                    for (int j = 1; j < 8; j++)
                    {
                        float x = Mathf.Lerp(a.rect.xMin, a.rect.xMax, i / 8f), z = Mathf.Lerp(a.rect.yMin, a.rect.yMax, j / 8f);
                        var p = new Vector3(x, 0f, z);
                        if (WorldMap.DistrictAt(p) == d) { spot = GroundAt(x, z); return true; }
                    }
            }
            spot = Vector3.zero;
            return false;
        }

        static float ChangedFraction(Texture2D a, Texture2D b, Rect gui)
        {
            int H = a.height;
            int x = Mathf.Clamp(Mathf.FloorToInt(gui.x), 0, a.width - 1), w = Mathf.Clamp(Mathf.CeilToInt(gui.width), 1, a.width - x);
            int yTop = Mathf.Clamp(Mathf.FloorToInt(gui.y), 0, H - 1), h = Mathf.Clamp(Mathf.CeilToInt(gui.height), 1, H - yTop);
            int y = H - yTop - h;
            Color[] pa = a.GetPixels(x, y, w, h), pb = b.GetPixels(x, y, w, h);
            int changed = 0;
            for (int i = 0; i < pa.Length; i++)
                if (Mathf.Abs(pa[i].r - pb[i].r) + Mathf.Abs(pa[i].g - pb[i].g) + Mathf.Abs(pa[i].b - pb[i].b) > 0.15f) changed++;
            return pa.Length == 0 ? 0f : changed / (float)pa.Length;
        }

        static int ChangedPixels(Texture2D a, Texture2D b, Rect gui)
        {
            return Mathf.RoundToInt(ChangedFraction(a, b, gui) * Mathf.Max(1, Mathf.CeilToInt(gui.width)) * Mathf.Max(1, Mathf.CeilToInt(gui.height)));
        }

        /// <summary>How many pixels in a region are light enough to be text (white or the gold of the cheat codes).</summary>
        static int TextPixels(Texture2D t, Rect gui)
        {
            int H = t.height;
            int x = Mathf.Clamp(Mathf.FloorToInt(gui.x), 0, t.width - 1), w = Mathf.Clamp(Mathf.CeilToInt(gui.width), 1, t.width - x);
            int yTop = Mathf.Clamp(Mathf.FloorToInt(gui.y), 0, H - 1), h = Mathf.Clamp(Mathf.CeilToInt(gui.height), 1, H - yTop);
            int n = 0;
            foreach (Color c in t.GetPixels(x, H - yTop - h, w, h))
                if (c.r > 0.8f && c.g > 0.7f) n++;
            return n;
        }

        IEnumerator HudGap9Checks(Game game, PlayerController player)
        {
            Hud hud = game.Hud;
            game.Me.ClearWanted();
            game.Heat.DismissAll();
            game.SetPaused(false);
            yield return null;

            // ================= 1. the district title =================
            var names = new HashSet<string>();
            bool namesOk = true;
            foreach (District d in System.Enum.GetValues(typeof(District)))
            {
                string n = ZoneTitle.NameOf(d);
                namesOk &= !string.IsNullOrEmpty(n) && n.Length >= 4 && n == n.ToUpperInvariant();
                names.Add(n);
            }
            Check("every district has its own upper-case title", namesOk && names.Count == 7, "distinct=" + names.Count);

            {
                var z = new ZoneTitle();
                z.Tick(District.Downtown, 100f);
                float a0 = z.Alpha(100f), aIn = z.Alpha(100f + ZoneTitle.FadeIn * 0.5f), aHold = z.Alpha(100f + ZoneTitle.FadeIn + ZoneTitle.Hold * 0.5f);
                float aOut = z.Alpha(100f + ZoneTitle.FadeIn + ZoneTitle.Hold + ZoneTitle.FadeOut * 0.5f), aEnd = z.Alpha(100f + ZoneTitle.Duration + 0.01f);
                Check("the district title fades in, holds and fades out in about five seconds",
                    Mathf.Abs(a0) < 0.001f && Mathf.Abs(aIn - 0.5f) < 0.01f && aHold > 0.999f && Mathf.Abs(aOut - 0.5f) < 0.01f && aEnd == 0f
                    && ZoneTitle.Duration > 4f && ZoneTitle.Duration < 6.5f,
                    $"a0={a0:F2} in={aIn:F2} hold={aHold:F2} out={aOut:F2} end={aEnd:F2} total={ZoneTitle.Duration:F1}s");

                // staying in one district for half a minute shows it once
                var stay = new ZoneTitle();
                for (float t = 0f; t < 30f; t += 0.1f) stay.Tick(District.Strip, 200f + t);
                // stepping over a border and back (jitter) does not bring a title back
                var edge = new ZoneTitle();
                edge.Tick(District.Downtown, 300f);
                for (float t = 0.1f; t < 8f; t += 0.2f)
                {
                    edge.Tick(District.Strip, 300f + t);
                    edge.Tick(District.Downtown, 300f + t + 0.1f);
                }
                // really going into the next district, and staying a moment, shows its name once
                var enter = new ZoneTitle();
                enter.Tick(District.Downtown, 400f);
                for (float t = 0.1f; t < 3f; t += 0.1f) enter.Tick(District.Strip, 400f + t);
                Check("the title shows once per district visit: not while staying, not for border jitter, yes for a real entry",
                    stay.Shows == 1 && edge.Shows == 1 && enter.Shows == 2 && enter.Text == "BEACH STRIP",
                    $"stay={stay.Shows} edge={edge.Shows} enter={enter.Shows} text={enter.Text}");
            }

            // live: walk from one district to another, the title appears with its name; the old HUD had none
            {
                var pairs = new List<(District d, Vector3 p)>();
                foreach (District d in System.Enum.GetValues(typeof(District)))
                    if (SpotIn(d, out Vector3 sp)) pairs.Add((d, sp));
                Check("test spots found in at least two districts", pairs.Count >= 2, "districts=" + pairs.Count);
                if (pairs.Count >= 2)
                {
                    var A = pairs[0]; var B = pairs[pairs.Count - 1];
                    Hud.LegacyNoZoneForTest = false;
                    hud.Zone.Reset();
                    player.Teleport(A.p, Quaternion.identity);
                    yield return new WaitForSeconds(0.25f);
                    string first = hud.ActiveZone;
                    player.Teleport(B.p, Quaternion.identity);
                    yield return new WaitForSeconds(1.5f);
                    string now = hud.ActiveZone;
                    float alpha = hud.ZoneAlpha;
                    int shows = hud.Zone.Shows;
                    yield return new WaitForSeconds(1.5f);
                    int showsLater = hud.Zone.Shows;
                    Check("walking into another district puts its name on the HUD (and not again while you stay)",
                        now == ZoneTitle.NameOf(B.d) && alpha > 0.5f && showsLater == shows && first == ZoneTitle.NameOf(A.d),
                        $"first={first} now={now} alpha={alpha:F2} shows={shows}->{showsLater} {A.d}->{B.d}");

                    Hud.LegacyNoZoneForTest = true;
                    hud.Zone.Reset();
                    player.Teleport(A.p, Quaternion.identity);
                    yield return new WaitForSeconds(0.25f);
                    player.Teleport(B.p, Quaternion.identity);
                    yield return new WaitForSeconds(1.5f);
                    string old = hud.ActiveZone;
                    Hud.LegacyNoZoneForTest = false;
                    Check("the old HUD really fails: entering a district showed no name", old == null, "old=" + (old ?? "none"));
                }
            }

            // ================= 2. weapon and ammo readout =================
            Weapons arms = game.Arms;
            arms.SetAmmo(new int[] { 0, 0, 0, 0 });
            Hud.WeaponLines(arms, out string n0, out string a0s, out bool l0);
            arms.Give(Weapons.Kind.Pistol, 40);
            Hud.WeaponLines(arms, out string n1, out string a1, out bool l1);
            arms.Ammo[(int)Weapons.Kind.Pistol] = 7;
            Hud.WeaponLines(arms, out string n2, out string a2, out bool l2);
            arms.Give(Weapons.Kind.Smg, 150);
            Hud.WeaponLines(arms, out string n3, out string a3, out bool l3);
            Check("the weapon readout says fists, then the gun and its rounds, and warns when nearly empty",
                n0 == "FISTS" && a0s == null && !l0 && n1 == "PISTOL" && a1 == "40" && !l1 && a2 == "7" && l2 && n3 == "SMG" && a3 == "150" && !l3,
                $"[{n0}/{a0s}] [{n1}/{a1}/{l1}] [{n2}/{a2}/{l2}] [{n3}/{a3}/{l3}]");

            var sizes = new (float w, float h, Rect safe)[]
            {
                (1280, 720, new Rect(0, 0, 1280, 720)), (1920, 1080, new Rect(0, 0, 1920, 1080)),
                (1440, 900, new Rect(0, 0, 1440, 900)), (1680, 1050, new Rect(0, 0, 1680, 1050)),
                (2560, 1080, new Rect(0, 0, 2560, 1080)), (3440, 1440, new Rect(0, 0, 3440, 1440)),
                (5120, 1440, new Rect(0, 0, 5120, 1440)), (1512, 982, new Rect(0, 0, 1512, 950)),
                (2560, 1080, new Rect(120, 0, 2320, 1080)),
            };
            var fails = new List<string>();
            int oldOutside = 0;
            foreach (var sz in sizes)
            {
                Hud.Layout L = Hud.ComputeLayout(sz.w, sz.h, sz.safe, new[] { 1, 3, 1 }, CheatCodes.Count);
                var named = new List<(string, Rect)> { ("weapon", L.weapon), ("zone", L.zone) };
                foreach (var (n, r) in named)
                    if (!RectInside(r, L.safe)) fails.Add($"{sz.w}x{sz.h} {n} outside safe area");
                var others = new List<(string, Rect)> { ("money", L.money), ("clock", L.clock), ("speed", L.speed), ("banner", L.banner), ("cheats", L.cheatPanel) };
                for (int i = 0; i < L.toasts.Length; i++) others.Add(("toast" + i, L.toasts[i]));
                foreach (var (n, r) in others)
                    if (r.Overlaps(L.weapon)) fails.Add($"{sz.w}x{sz.h} {n} overlaps the weapon readout");
                foreach (var (n, r) in others)
                    if (n != "cheats" && r.Overlaps(L.zone)) fails.Add($"{sz.w}x{sz.h} {n} overlaps the district title");
                // the old readout: a fixed label 420 px from the right edge of the screen, 222 px down
                Rect oldLabel = new Rect(sz.w - 420f, 222f, 400f, 28f);
                if (!RectInside(oldLabel, L.safe)) oldOutside++;
            }
            Check("weapon readout and district title sit inside the safe area and clear of everything else, on every screen shape", fails.Count == 0, string.Join(" | ", fails));
            Check("the old fixed weapon label really fails: it left the safe area on a notch screen", oldOutside >= 1, "sizes outside=" + oldOutside);

            // ================= 3. the cheat list shows every code at once =================
            var entries = CheatCodes.Entries;
            var listFails = new List<string>();
            int oldHidden = 0;
            foreach (var sz in sizes)
            {
                Hud.Layout L = Hud.ComputeLayout(sz.w, sz.h, sz.safe, new int[0], CheatCodes.Count);
                if (!L.cheatFits) { listFails.Add($"{sz.w}x{sz.h} list does not fit ({L.cheatColumns} cols)"); continue; }
                if (L.cheatColumns * L.cheatRowsPerColumn < entries.Count) listFails.Add($"{sz.w}x{sz.h} {L.cheatColumns}x{L.cheatRowsPerColumn} cells for {entries.Count} codes");
                if (L.cheatRowsPerColumn * Hud.CheatRowHeight > L.cheatView.height + 0.5f) listFails.Add($"{sz.w}x{sz.h} rows taller than the view");
                if (!RectInside(L.cheatPanel, L.safe)) listFails.Add($"{sz.w}x{sz.h} panel outside the safe area");
                float cell = L.cheatCellWidth - 8f;
                float codeRoom = cell * Hud.CheatCodeShare - 8f, descRoom = cell * (1f - Hud.CheatCodeShare) - 8f;
                foreach (var e in entries)
                {
                    float cw = HudCapture.Width(e.code, HudCapture.RowPx, FontStyle.Bold), dw = HudCapture.Width(e.description, HudCapture.RowPx, FontStyle.Normal);
                    if (cw > codeRoom) { listFails.Add($"{sz.w}x{sz.h} code {e.code} {cw:F0}px > {codeRoom:F0}"); break; }
                    if (dw > descRoom) { listFails.Add($"{sz.w}x{sz.h} text '{e.description}' {dw:F0}px > {descRoom:F0}"); break; }
                }
                // the old list: one column, the panel 110 px + rows, the view 136 px shorter than the panel
                Rect s = Hud.GuiSafe(sz.w, sz.h, sz.safe);
                float oldPh = Mathf.Min(110f + entries.Count * Hud.CheatRowHeight, s.yMax - (L.speed.yMax + 12f));
                int oldRows = Mathf.FloorToInt((oldPh - 136f) / Hud.CheatRowHeight);
                if (oldRows < entries.Count) oldHidden++;
            }
            Check("the cheat list puts every code and its text on screen at once, none clipped, on every screen shape",
                FontOk() && entries.Count >= 12 && listFails.Count == 0, FontOk() ? string.Join(" | ", listFails) : "built-in font missing");
            Check("the old cheat list really fails: its last rows were cut off or needed scrolling on every screen shape", oldHidden == sizes.Length, $"sizes with hidden rows={oldHidden}/{sizes.Length}");

            // ================= 4. batchmode capture draws the HUD =================
            Camera cam = Camera.main;
            if (cam == null)
            {
                Check("HUD capture parity needs a camera", false, "no main camera");
                yield break;
            }
            player.Teleport(game.City.PlayerSpawn, Quaternion.identity);
            yield return new WaitForSeconds(0.3f);
            Hud.LegacyNoZoneForTest = false;
            HudCapture.LegacyNoTextForTest = false;
            hud.Zone.Reset();
            game.Clock.SetHour(12f);
            arms.SetAmmo(new int[] { 0, 60, 0, 0 });
            hud.Toast("Capture check: a long message that has to wrap inside its own column and stay clear of the money and the clock, as the HUD does", 8f);
            hud.Banner("Cheat activated", "layout capture check");
            yield return new WaitForSeconds(0.7f);

            Vector3 eye = cam.transform.position, look = cam.transform.position + cam.transform.forward * 10f;
            Texture2D bare = RenderView(cam, eye, look, cam.fieldOfView, 1280, 720);
            Texture2D bare2 = RenderView(cam, eye, look, cam.fieldOfView, 1280, 720);
            Texture2D old2 = RenderView(cam, eye, look, cam.fieldOfView, 1280, 720);
            HudCapture.LegacyNoTextForTest = true;
            CompositeHud(old2);
            HudCapture.LegacyNoTextForTest = false;
            Texture2D comp = RenderView(cam, eye, look, cam.fieldOfView, 1280, 720);
            CompositeHud(comp);
            SaveShot(old2, "hud_capture_before_1280x720.png");
            SaveShot(comp, "hud_capture_after_1280x720.png");

            Rect full = new Rect(0, 0, 1280, 720);
            Hud.Layout CL = Hud.ComputeLayout(1280, 720, full, new[] { 1 }, CheatCodes.Count);
            var regions = new List<(string name, Rect r)>
            {
                ("money", CL.money), ("clock", CL.clock), ("weapon", CL.weapon), ("banner", CL.banner),
            };
            string zoneText = hud.Zone.Text;
            if (zoneText != null) regions.Add(("district title", CL.zone));
            Check("the district title is up for the capture (the live HUD ticked it for the real spot)", zoneText != null && zoneText == ZoneTitle.NameOf(WorldMap.DistrictAt(player.transform.position)),
                "zone=" + (zoneText ?? "none"));

            var weak = new List<string>(); var oldTouched = new List<string>(); var noisy = new List<string>();
            foreach (var (name, r) in regions)
            {
                int f = ChangedPixels(bare, comp, r), fOld = ChangedPixels(bare, old2, r), fNoise = ChangedPixels(bare, bare2, r);
                if (f < 150) weak.Add($"{name} {f}px");
                if (fOld > 20) oldTouched.Add($"{name} {fOld}px");
                if (fNoise > 20) noisy.Add($"{name} {fNoise}px");
            }
            Check("a batchmode picture shows the money, clock, weapon, banner and district title in their layout boxes", FontOk() && weak.Count == 0,
                FontOk() ? "too little drawn: " + string.Join(", ", weak) : "built-in font missing");
            Check("the capture control: two plain renders of the same view are identical in those boxes", noisy.Count == 0, string.Join(", ", noisy));
            Check("the old capture really fails: those boxes were empty (plain world only)", oldTouched.Count == 0, "touched: " + string.Join(", ", oldTouched));

            Radar radar = game.Radar;
            if (radar != null)
            {
                radar.LateTickForTest();
                float sx = 1280f / Mathf.Max(1f, Screen.width), sy = 720f / Mathf.Max(1f, Screen.height);
                Rect sr = radar.ScreenRect;
                Rect scaled = new Rect(sr.x * sx, sr.y * sy, sr.width * sx, sr.height * sy);
                Rect hb = radar.HealthBarRect; Rect hbS = new Rect(hb.x * sx, hb.y * sy, hb.width * sx, hb.height * sy);
                float fr = ChangedFraction(bare, comp, scaled), fh = ChangedFraction(bare, comp, hbS);
                Check("the same picture also shows the radar and the health bar", fr > 0.3f && fh > 0.3f, $"radar={fr * 100f:F0}% health={fh * 100f:F0}%");
            }

            // the pause menu's cheat list, drawn the same way. Ticket 137 failed this check on a
            // still that clearly showed every row: TextPixels was subtracted from the bare world
            // plate, and bright sky/buildings in the row rects made every delta negative. Compare
            // each row to the same panel drawn with no rows. Bar unchanged (panel 60%, 40 text px).
            Texture2D listShot = RenderView(cam, eye, look, cam.fieldOfView, 1280, 720);
            CompositeHud(listShot, true);
            SaveShot(listShot, "hud_cheats_capture_1280x720.png");
            Texture2D emptyShot = RenderView(cam, eye, look, cam.fieldOfView, 1280, 720);
            HudCapture.LegacyNoCheatRowsForTest = true;
            CompositeHud(emptyShot, true);
            HudCapture.LegacyNoCheatRowsForTest = false;
            SaveShot(emptyShot, "hud_cheats_empty_1280x720.png");
            Texture2D oldShot = RenderView(cam, eye, look, cam.fieldOfView, 1280, 720);
            HudCapture.LegacyClipCheatListForTest = true;
            CompositeHud(oldShot, true);
            HudCapture.LegacyClipCheatListForTest = false;
            SaveShot(oldShot, "hud_cheats_old_1280x720.png");
            Texture2D oldEmpty = RenderView(cam, eye, look, cam.fieldOfView, 1280, 720);
            HudCapture.LegacyClipCheatListForTest = true;
            HudCapture.LegacyNoCheatRowsForTest = true;
            CompositeHud(oldEmpty, true);
            HudCapture.LegacyClipCheatListForTest = false;
            HudCapture.LegacyNoCheatRowsForTest = false;

            Hud.Layout CC = Hud.ComputeLayout(1280, 720, full, new int[0], CheatCodes.Count);
            float panelChanged = ChangedFraction(bare, listShot, CC.cheatPanel);
            System.Func<Texture2D, Texture2D, Hud.Layout, List<string>> emptyRowsOf = (shot, blank, lay) =>
            {
                var missing = new List<string>();
                for (int i = 0; i < entries.Count; i++)
                {
                    Rect cell = Hud.CheatCell(lay, i);
                    Rect row = new Rect(lay.cheatView.x + cell.x, lay.cheatView.y + cell.y, cell.width - 8f, cell.height);
                    int d = TextPixels(shot, row) - TextPixels(blank, row);
                    if (d < 40) missing.Add(entries[i].code + ":" + d);
                }
                return missing;
            };
            var emptyRows = emptyRowsOf(listShot, emptyShot, CC);
            Check("a batchmode picture shows the whole cheat list: the panel and a line of text for every code", FontOk() && panelChanged > 0.6f && emptyRows.Count == 0,
                $"panel changed {panelChanged * 100f:F0}% empty rows: {string.Join(", ", emptyRows)}");
            var blankRows = emptyRowsOf(emptyShot, emptyShot, CC);
            Check("the empty cheat list really fails the picture check: every row is blank against the same panel with no rows",
                FontOk() && blankRows.Count == entries.Count,
                $"blank rows={blankRows.Count}/{entries.Count}");
            Hud.Layout oldL = Hud.LegacyClipCheatLayout(1280, 720, full, entries.Count);
            var clippedRows = emptyRowsOf(oldShot, oldEmpty, oldL);
            Check("the old clipped cheat list really fails the picture check: the last rows are blank",
                FontOk() && clippedRows.Count > 0,
                $"missing rows={clippedRows.Count}/{entries.Count} {string.Join(", ", clippedRows)}");

            Object.Destroy(bare); Object.Destroy(bare2); Object.Destroy(old2); Object.Destroy(comp); Object.Destroy(listShot);
            arms.SetAmmo(new int[] { 0, 0, 0, 0 });
        }

        /// <summary>
        /// A 30-60 s playthrough for PR #33: walk and drive between districts so the title
        /// changes, switch weapons, change money, type a cheat, and open the list. Frames go
        /// through CompositeHud because OnGUI is not drawn in batchmode.
        /// </summary>
        IEnumerator HudPlaythroughClip(Game game, PlayerController player)
        {
            string dir = Path.Combine(ShotFolder, "video", "hud33_play");
            try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch (System.Exception) { }
            Directory.CreateDirectory(dir);

            Hud hud = game.Hud;
            Camera cam = Camera.main;
            Weapons arms = game.Arms;
            Car car = null;
            bool prevOverride = GameInput.overrideEnabled;
            Vector2 prevMove = GameInput.overrideMove;
            bool prevSprint = GameInput.overrideSprint;
            float savedHour = game.Clock != null ? game.Clock.hour : 12f;
            bool savedFrozen = game.Clock != null && game.Clock.frozen;

            // street-level start (ticket 172 began on a downtown roof because SpotIn can land on a building)
            Vector3 start = game.City != null ? game.City.PlayerSpawn : player.transform.position;
            start = StreetLevel(start, District.Downtown);
            var other = new List<(District d, Vector3 p)>();
            foreach (District d in System.Enum.GetValues(typeof(District)))
            {
                if (d == District.Downtown) continue;
                if (SpotIn(d, out Vector3 sp)) other.Add((d, StreetLevel(sp, d)));
            }
            (District destD, Vector3 destP) = other.Count > 0 ? other[other.Count - 1] : (District.Countryside, start + new Vector3(80f, 0f, 80f));

            if (game.Clock != null) { game.Clock.SetHour(12f); game.Clock.frozen = true; }
            game.SetPaused(false);
            hud.OpenCheats(false);
            hud.Zone.Reset();
            Hud.LegacyNoZoneForTest = false;
            HudCapture.LegacyNoTextForTest = false;
            arms.SetAmmo(new int[] { 0, 0, 0, 0 });
            arms.Give(Weapons.Kind.Pistol, 60);
            arms.Give(Weapons.Kind.Smg, 150);
            arms.Select(Weapons.Kind.Unarmed);
            player.lookYaw = 0f;
            player.Teleport(start, Quaternion.Euler(0f, 0f, 0f));
            yield return new WaitForSeconds(0.8f);

            int money0 = game.Me.Money;
            string title0 = hud.ActiveZone;
            int frames = 0;
            bool titleChanged = false, weaponChanged = false, moneyChanged = false, bannerSeen = false, listSeen = false, drove = false;
            var titles = new List<string>();
            float nextFrame = Time.unscaledTime;
            const float fps = 30f;
            // Lock-step capture: the editor renders a 720p frame in 70-150 ms, so a real-time recorder got 6 frames a second and the
            // clip came out 2.4x too short and jerky (ticket 175: 277 frames, 18.5 s). Time.captureFramerate makes every frame exactly
            // 1/30 s of game time, every frame is saved, and the clip plays at true speed however slow the editor renders.
            bool locked = cam != null;
            int tick = 0;
            System.Func<float> Now = () => locked ? tick / fps : Time.unscaledTime;

            System.Action<bool> snap = cheats =>
            {
                if (locked) tick++;
                if (cam == null || frames >= 2400) return;
                if (!locked)
                {
                    if (Time.unscaledTime < nextFrame) return;
                    nextFrame = Time.unscaledTime + 1f / fps;
                }
                Transform ct = cam.transform;
                var tex = RenderView(cam, ct.position, ct.position + ct.forward * 10f, cam.fieldOfView, 1280, 720);
                CompositeHud(tex, cheats);
                try { File.WriteAllBytes(Path.Combine(dir, "frame_" + frames.ToString("D4") + ".jpg"), tex.EncodeToJPG(82)); }
                catch (System.Exception) { }
                Object.Destroy(tex);
                frames++;
                string z = hud.ActiveZone;
                if (z != null && !titles.Contains(z)) titles.Add(z);
                if (z != null && title0 != null && z != title0) titleChanged = true;
                if (title0 == null && z != null && titles.Count >= 2) titleChanged = true;
                if (game.Me.Money != money0) moneyChanged = true;
                if (hud.ActiveBanner == "Cheat activated") bannerSeen = true;
                if (cheats) listSeen = true;
                if (player.CurrentCar != null) drove = true;
            };

            // holds use unscaled time so a hitch (RenderView + CompositeHud) cannot shrink the clip
            System.Func<float, bool, IEnumerator> hold = null;
            hold = (seconds, cheats) => HoldUnscaled(seconds, () => snap(cheats));

            try
            {
                if (locked) Time.captureFramerate = (int)fps;
                GameInput.overrideEnabled = true;
                GameInput.overrideSprint = false;
                GameInput.overrideMove = new Vector2(0f, 0.7f);

                // walk ~10 s on the street, switch to the pistol, then a cash pickup
                float walkUntil = Now() + 10f;
                while (Now() < walkUntil)
                {
                    if (!weaponChanged && Now() > walkUntil - 7.5f)
                    {
                        arms.Select(Weapons.Kind.Pistol);
                        weaponChanged = true;
                    }
                    if (game.Me.Money == money0 && Now() > walkUntil - 5f)
                        game.Me.Earn(15000);
                    snap(false);
                    yield return null;
                }

                // get in a car and drive along the street
                Vector3 fwd = Quaternion.Euler(0f, player.lookYaw, 0f) * Vector3.forward;
                Vector3 carPos = StreetLevel(player.transform.position + fwd * 8f, WorldMap.DistrictAt(player.transform.position));
                car = Car.Spawn(CarType.Sedan, carPos + Vector3.up * 0.2f, Quaternion.LookRotation(fwd));
                yield return null;
                if (car != null)
                {
                    player.EnterCar(car);
                    float wait = Now() + 3f;
                    while (player.Busy && Now() < wait) { snap(false); yield return null; }
                }
                GameInput.overrideMove = new Vector2(0f, 1f);
                bool crossed = false;
                float driveUntil = Now() + 14f;
                while (Now() < driveUntil)
                {
                    if (!crossed && Now() > driveUntil - 6f)
                    {
                        player.Teleport(destP, Quaternion.Euler(0f, player.lookYaw, 0f));
                        if (player.CurrentCar != null)
                            PlaceOrHoldCar(player.CurrentCar, destP, Quaternion.Euler(0f, player.lookYaw, 0f));
                        crossed = true;
                    }
                    snap(false);
                    yield return null;
                }

                if (player.CurrentCar != null) player.ExitCar();
                float w2 = Now() + 3f;
                while (player.Busy && Now() < w2) { snap(false); yield return null; }
                GameInput.overrideMove = new Vector2(0f, 0.35f);

                foreach (char ch in "HESOYAM")
                {
                    CheatCodes.TypeForTest(ch.ToString());
                    float typ = Now() + 0.18f;
                    while (Now() < typ) { snap(false); yield return null; }
                }
                // hold the banner on screen
                float ban = Now() + 2.6f;
                while (Now() < ban) { snap(false); yield return null; }

                hud.OpenCheats(true);
                float listUntil = Now() + 6f;
                while (Now() < listUntil) { snap(true); yield return null; }
                hud.OpenCheats(false);
                float endAt = Now() + 3f;
                while (Now() < endAt) { snap(false); yield return null; }
            }
            finally
            {
                Time.captureFramerate = 0;
                GameInput.overrideEnabled = prevOverride;
                GameInput.overrideMove = prevMove;
                GameInput.overrideSprint = prevSprint;
                hud.OpenCheats(false);
                if (player.CurrentCar != null) player.ExitCar();
                if (car != null) Object.Destroy(car.gameObject);
                if (game.Clock != null) { game.Clock.SetHour(savedHour); game.Clock.frozen = savedFrozen; }
                arms.SetAmmo(new int[] { 0, 0, 0, 0 });
                HudCapture.LegacyNoTextForTest = false;
            }

            float seconds = frames / fps;
            string titleLog = titles.Count == 0 ? "none" : string.Join(" -> ", titles);
            Debug.Log($"SMOKE INFO: hud playthrough frames={frames} ({seconds:F1}s) titles={titleLog} money {money0}->{game.Me.Money} weaponChanged={weaponChanged} banner={bannerSeen} list={listSeen} drove={drove} dest={destD}");
            Check("HUD playthrough clip is 30-60 s with a district title change, a weapon switch, a money change, a typed cheat and the list opened",
                frames >= (int)(fps * 30f) && frames <= (int)(fps * 60f) && (titleChanged || titles.Count >= 2) && weaponChanged && moneyChanged && bannerSeen && listSeen && drove,
                $"frames={frames} ({seconds:F1}s) titles={titleLog} money {money0}->{game.Me.Money} weapon={weaponChanged} banner={bannerSeen} list={listSeen} drove={drove}");
        }

        static IEnumerator HoldUnscaled(float seconds, System.Action tick)
        {
            float until = Time.unscaledTime + seconds;
            while (Time.unscaledTime < until)
            {
                tick();
                yield return null;
            }
        }

        /// <summary>Lowest ground in a small radius, so a district sample on a roof is replaced by the street.</summary>
        static Vector3 StreetLevel(Vector3 guess, District want)
        {
            Vector3 best = GroundAt(guess.x, guess.z);
            float bestY = best.y;
            for (int i = -4; i <= 4; i++)
                for (int j = -4; j <= 4; j++)
                {
                    Vector3 g = GroundAt(guess.x + i * 8f, guess.z + j * 8f);
                    if (want != (District)(-1) && WorldMap.DistrictAt(g) != want) continue;
                    if (g.y < bestY - 0.05f) { bestY = g.y; best = g; }
                }
            return best;
        }

        /// <summary>
        /// Per-frame profiler counters for the real-time playthrough: main-thread, physics, script update, render, GC
        /// bytes and draw counts next to each frame time, so a slow stretch can be pinned on the thing that costs it.
        /// </summary>
        sealed class PlayDiag
        {
            struct Rec { public string label; public ProfilerRecorder rec; public double scale; }
            readonly List<Rec> m_recs = new List<Rec>();
            public readonly List<string> Rows = new List<string>(4096);
            public readonly List<string> Missing = new List<string>();

            void Add(string label, ProfilerCategory cat, string stat, double scale)
            {
                ProfilerRecorder r = ProfilerRecorder.StartNew(cat, stat, 1);
                if (!r.Valid) { Missing.Add(label + "(" + stat + ")"); r.Dispose(); return; }
                m_recs.Add(new Rec { label = label, rec = r, scale = scale });
            }

            public PlayDiag()
            {
                Add("main_ms", ProfilerCategory.Internal, "Main Thread", 1e-6);
                Add("phys_ms", ProfilerCategory.Physics, "Physics.Simulate", 1e-6);
                Add("fixed_ms", ProfilerCategory.Scripts, "FixedBehaviourUpdate", 1e-6);
                Add("update_ms", ProfilerCategory.Scripts, "Update.ScriptRunBehaviourUpdate", 1e-6);
                Add("late_ms", ProfilerCategory.Scripts, "PreLateUpdate.ScriptRunBehaviourLateUpdate", 1e-6);
                Add("render_ms", ProfilerCategory.Render, "Camera.Render", 1e-6);
                Add("gc_bytes", ProfilerCategory.Memory, "GC Allocated In Frame", 1);
                Add("draws", ProfilerCategory.Render, "Draw Calls Count", 1);
                Add("batches", ProfilerCategory.Render, "Batches Count", 1);
                Add("setpass", ProfilerCategory.Render, "SetPass Calls Count", 1);
                Add("tris_k", ProfilerCategory.Render, "Triangles Count", 1e-3);
            }

            public string Header()
            {
                var sb = new System.Text.StringBuilder("idx\tt\tdt_ms");
                foreach (Rec r in m_recs) sb.Append('\t').Append(r.label);
                sb.Append("\tstate");
                return sb.ToString();
            }

            public void Row(int idx, float t, float dtMs, string state)
            {
                var sb = new System.Text.StringBuilder();
                sb.Append(idx).Append('\t').Append(t.ToString("F3")).Append('\t').Append(dtMs.ToString("F1"));
                foreach (Rec r in m_recs) sb.Append('\t').Append((r.rec.LastValue * r.scale).ToString("F2"));
                sb.Append('\t').Append(state);
                Rows.Add(sb.ToString());
            }

            public void Dispose() { foreach (Rec r in m_recs) r.rec.Dispose(); m_recs.Clear(); }
        }

        static void PlaceOrHoldCar(Car car, Vector3 pos, Quaternion rot)
        {
            if (car == null) return;
            car.transform.SetPositionAndRotation(pos, rot);
            if (car.Body == null) return;
            car.Body.position = pos;
            car.Body.rotation = rot;
            car.Body.linearVelocity = car.transform.forward * 8f;
            car.Body.angularVelocity = Vector3.zero;
            car.CoastUntil = Time.time + 20f;
        }

        /// <summary>
        /// The same playthrough route as <see cref="HudPlaythroughClip"/>, run in real time with no capture lock and
        /// no per-frame RenderView (those make any clip look smooth). Logs frame-time average, p95 and the worst hitch,
        /// and calls out a hitch that lands on a HUD event (list open, district change, banner, list close).
        /// This is the evidence that the game itself plays smoothly; the lock-step clip is only for viewing.
        /// </summary>
        IEnumerator HudPlaythroughRealtime(Game game, PlayerController player)
        {
            Time.captureFramerate = 0;
            Hud hud = game.Hud;
            Weapons arms = game.Arms;
            Car car = null;
            bool prevOverride = GameInput.overrideEnabled;
            Vector2 prevMove = GameInput.overrideMove;
            bool prevSprint = GameInput.overrideSprint;
            float savedHour = game.Clock != null ? game.Clock.hour : 12f;
            bool savedFrozen = game.Clock != null && game.Clock.frozen;

            Vector3 start = game.City != null ? game.City.PlayerSpawn : player.transform.position;
            start = StreetLevel(start, District.Downtown);
            var other = new List<(District d, Vector3 p)>();
            foreach (District d in System.Enum.GetValues(typeof(District)))
            {
                if (d == District.Downtown) continue;
                if (SpotIn(d, out Vector3 sp)) other.Add((d, StreetLevel(sp, d)));
            }
            (District destD, Vector3 destP) = other.Count > 0 ? other[other.Count - 1] : (District.Countryside, start + new Vector3(80f, 0f, 80f));

            if (game.Clock != null) { game.Clock.SetHour(12f); game.Clock.frozen = true; }
            game.SetPaused(false);
            hud.OpenCheats(false);
            hud.Zone.Reset();
            Hud.LegacyNoZoneForTest = false;
            HudCapture.LegacyNoTextForTest = false;
            arms.SetAmmo(new int[] { 0, 0, 0, 0 });
            arms.Give(Weapons.Kind.Pistol, 60);
            arms.Give(Weapons.Kind.Smg, 150);
            arms.Select(Weapons.Kind.Unarmed);
            player.lookYaw = 0f;
            player.Teleport(start, Quaternion.Euler(0f, 0f, 0f));
            yield return new WaitForSeconds(0.8f);

            int money0 = game.Me.Money;
            string title0 = hud.ActiveZone;
            bool titleChanged = false, weaponChanged = false, moneyChanged = false, bannerSeen = false, listSeen = false, drove = false;
            var titles = new List<string>();
            var samples = new List<float>(4096);
            var marks = new List<(string name, float at)>();
            float t0 = Time.unscaledTime;
            string lastZone = title0;
            var diag = new PlayDiag();
            Car.HitLog.Clear();
            float nextCounts = 0f;
            string counts = "";

            System.Action sample = () =>
            {
                samples.Add(Time.unscaledDeltaTime);
                if (Time.unscaledTime - t0 >= nextCounts)
                {
                    nextCounts += 1f;
                    counts = $" | objs lights={Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Length} cars={Object.FindObjectsByType<Car>(FindObjectsSortMode.None).Length} bodies={Object.FindObjectsByType<Rigidbody>(FindObjectsSortMode.None).Length} particles={Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None).Length}";
                }
                string phase = marks.Count > 0 ? marks[marks.Count - 1].name : "walk";
                string carState = car == null ? "nocar" : $"car=({car.transform.position.x:F0},{car.transform.position.y:F1},{car.transform.position.z:F0}) spd={car.Speed:F1} wrecked={car.Wrecked} exploded={car.Exploded} hp={car.health:F0}";
                diag.Row(samples.Count - 1, Time.unscaledTime - t0, Time.unscaledDeltaTime * 1000f, $"{phase} | {carState} | inCar={player.CurrentCar != null} busy={player.Busy} php={player.health:F0} pp=({player.transform.position.x:F0},{player.transform.position.y:F1},{player.transform.position.z:F0}){counts}");
                string z = hud.ActiveZone;
                if (z != null && !titles.Contains(z)) titles.Add(z);
                if (z != null && lastZone != z)
                {
                    marks.Add(("district " + (lastZone ?? "?") + " -> " + z, Time.unscaledTime - t0));
                    lastZone = z;
                    if (title0 != null && z != title0) titleChanged = true;
                }
                if (title0 == null && z != null && titles.Count >= 2) titleChanged = true;
                if (game.Me.Money != money0) moneyChanged = true;
                if (hud.ActiveBanner == "Cheat activated" && !bannerSeen)
                {
                    bannerSeen = true;
                    marks.Add(("typed-cheat banner", Time.unscaledTime - t0));
                }
                if (player.CurrentCar != null) drove = true;
            };

            System.Action<string> mark = name => marks.Add((name, Time.unscaledTime - t0));

            try
            {
                GameInput.overrideEnabled = true;
                GameInput.overrideSprint = false;
                GameInput.overrideMove = new Vector2(0f, 0.7f);

                float walkUntil = Time.unscaledTime + 10f;
                while (Time.unscaledTime < walkUntil)
                {
                    if (!weaponChanged && Time.unscaledTime > walkUntil - 7.5f)
                    {
                        arms.Select(Weapons.Kind.Pistol);
                        weaponChanged = true;
                        mark("weapon switch");
                    }
                    if (game.Me.Money == money0 && Time.unscaledTime > walkUntil - 5f)
                    {
                        game.Me.Earn(15000);
                        mark("money change");
                    }
                    sample();
                    yield return null;
                }

                Vector3 fwd = Quaternion.Euler(0f, player.lookYaw, 0f) * Vector3.forward;
                Vector3 carPos = StreetLevel(player.transform.position + fwd * 8f, WorldMap.DistrictAt(player.transform.position));
                car = Car.Spawn(CarType.Sedan, carPos + Vector3.up * 0.2f, Quaternion.LookRotation(fwd));
                yield return null;
                sample();
                if (car != null)
                {
                    mark("enter car");
                    player.EnterCar(car);
                    float wait = Time.unscaledTime + 3f;
                    while (player.Busy && Time.unscaledTime < wait) { sample(); yield return null; }
                }
                GameInput.overrideMove = new Vector2(0f, 1f);
                bool crossed = false;
                float driveUntil = Time.unscaledTime + 14f;
                while (Time.unscaledTime < driveUntil)
                {
                    if (!crossed && Time.unscaledTime > driveUntil - 6f)
                    {
                        mark("district teleport");
                        player.Teleport(destP, Quaternion.Euler(0f, player.lookYaw, 0f));
                        if (player.CurrentCar != null)
                            PlaceOrHoldCar(player.CurrentCar, destP, Quaternion.Euler(0f, player.lookYaw, 0f));
                        crossed = true;
                    }
                    sample();
                    yield return null;
                }

                if (player.CurrentCar != null) player.ExitCar();
                mark("exit car");
                float w2 = Time.unscaledTime + 3f;
                while (player.Busy && Time.unscaledTime < w2) { sample(); yield return null; }
                GameInput.overrideMove = new Vector2(0f, 0.35f);

                foreach (char ch in "HESOYAM")
                {
                    CheatCodes.TypeForTest(ch.ToString());
                    float typ = Time.unscaledTime + 0.18f;
                    while (Time.unscaledTime < typ) { sample(); yield return null; }
                }
                float ban = Time.unscaledTime + 2.6f;
                while (Time.unscaledTime < ban) { sample(); yield return null; }

                mark("list open");
                hud.OpenCheats(true);
                listSeen = true;
                float listUntil = Time.unscaledTime + 6f;
                while (Time.unscaledTime < listUntil) { sample(); yield return null; }
                mark("list close");
                hud.OpenCheats(false);
                float endAt = Time.unscaledTime + 3f;
                while (Time.unscaledTime < endAt) { sample(); yield return null; }
            }
            finally
            {
                Time.captureFramerate = 0;
                GameInput.overrideEnabled = prevOverride;
                GameInput.overrideMove = prevMove;
                GameInput.overrideSprint = prevSprint;
                hud.OpenCheats(false);
                if (player.CurrentCar != null) player.ExitCar();
                if (car != null) Object.Destroy(car.gameObject);
                if (game.Clock != null) { game.Clock.SetHour(savedHour); game.Clock.frozen = savedFrozen; }
                arms.SetAmmo(new int[] { 0, 0, 0, 0 });
                HudCapture.LegacyNoTextForTest = false;
                diag.Dispose();
            }

            float elapsed = Time.unscaledTime - t0;
            float avg = 0f, p95 = 0f, worst = 0f;
            int worstAt = -1;
            if (samples.Count > 0)
            {
                for (int i = 0; i < samples.Count; i++)
                {
                    avg += samples[i];
                    if (samples[i] >= worst) { worst = samples[i]; worstAt = i; }
                }
                avg /= samples.Count;
                var sorted = new List<float>(samples);
                sorted.Sort();
                p95 = sorted[Mathf.Clamp(Mathf.CeilToInt(sorted.Count * 0.95f) - 1, 0, sorted.Count - 1)];
            }
            float worstT = 0f;
            for (int i = 0; i <= worstAt && i < samples.Count; i++) worstT += samples[i];

            string EventHitch(string name, float at)
            {
                float t = 0f, local = 0f;
                for (int i = 0; i < samples.Count; i++)
                {
                    t += samples[i];
                    if (t >= at - 0.05f && t <= at + 0.5f)
                        local = Mathf.Max(local, samples[i]);
                }
                return $"{name} @{at:F1}s hitch={local * 1000f:F0}ms";
            }
            var eventHits = new List<string>();
            foreach (var m in marks) eventHits.Add(EventHitch(m.name, m.at));

            string worstCause = "none of the HUD events";
            foreach (var m in marks)
            {
                if (worstT >= m.at - 0.05f && worstT <= m.at + 0.5f)
                {
                    worstCause = m.name;
                    break;
                }
            }

            string titleLog = titles.Count == 0 ? "none" : string.Join(" -> ", titles);
            string ev = eventHits.Count == 0 ? "none" : string.Join("; ", eventHits);
            Debug.Log($"SMOKE INFO: hud playthrough realtime frames={samples.Count} elapsed={elapsed:F1}s avg={avg * 1000f:F1}ms p95={p95 * 1000f:F1}ms worst={worst * 1000f:F1}ms at {worstT:F1}s ({worstCause}) | {ev} | titles={titleLog} money {money0}->{game.Me.Money} weapon={weaponChanged} banner={bannerSeen} list={listSeen} drove={drove} dest={destD}");
            try
            {
                string path = Path.Combine(Application.dataPath, "..", "DevLog", "hudplay_realtime.txt");
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                var lines = new List<string>
                {
                    $"frames={samples.Count} elapsed={elapsed:F3}s avg={avg * 1000f:F2}ms p95={p95 * 1000f:F2}ms worst={worst * 1000f:F2}ms at {worstT:F2}s cause={worstCause}",
                    ev,
                    $"titles={titleLog} money {money0}->{game.Me.Money} weapon={weaponChanged} banner={bannerSeen} list={listSeen} drove={drove}"
                };
                float t = 0f;
                for (int i = 0; i < samples.Count; i++)
                {
                    t += samples[i];
                    lines.Add($"{i}\t{t:F4}\t{samples[i] * 1000f:F2}");
                }
                File.WriteAllLines(path, lines);
                var dl = new List<string> { "missing recorders: " + (diag.Missing.Count == 0 ? "none" : string.Join(", ", diag.Missing)), diag.Header() };
                dl.AddRange(diag.Rows);
                dl.Add("--- car hits ---");
                dl.AddRange(Car.HitLog);
                File.WriteAllLines(Path.Combine(Path.GetDirectoryName(path), "hudplay_diag.txt"), dl);
            }
            catch (System.Exception) { }

            Check("HUD playthrough realtime: the same route ran uncapped and logged frame-time average, p95 and worst hitch",
                samples.Count >= 200 && elapsed >= 30f && elapsed <= 70f && (titleChanged || titles.Count >= 2) && weaponChanged && moneyChanged && bannerSeen && listSeen && drove,
                $"frames={samples.Count} elapsed={elapsed:F1}s avg={avg * 1000f:F1}ms p95={p95 * 1000f:F1}ms worst={worst * 1000f:F1}ms at {worstT:F1}s ({worstCause}) | {ev}");
        }


        static bool FontOk() => HudCapture.FontReady;

    }
}
