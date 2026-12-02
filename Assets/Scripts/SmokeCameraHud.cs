using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
#endif

namespace PalmCity
{
    /// <summary>
    /// Playtest fixes: the camera no longer zooms in and out on its own (thin posts, people and triggers ignored, a
    /// pull-in with hysteresis, a smoothed sprint lens, LT aim with hysteresis), and the HUD keeps every message inside
    /// the safe area and clear of the money and clock, with the cheat list in its own scrolling panel.
    /// </summary>
    public partial class SmokeTest
    {
        struct CamTrace
        {
            public int distReversals, fovReversals, snaps;
            public float maxFovRate;
            public string Text => $"distReversals={distReversals} fovReversals={fovReversals} snaps={snaps} maxFovRate={maxFovRate:F0}deg/s";
        }

        /// <summary>Counts direction changes (with a minimum swing) in a series: zooming in and out again.</summary>
        static int Reversals(List<float> v, float swing)
        {
            if (v.Count < 3) return 0;
            int count = 0, dir = 0;
            float ext = v[0];
            for (int i = 1; i < v.Count; i++)
            {
                float x = v[i];
                if (dir == 0)
                {
                    if (x - ext >= swing) { dir = 1; ext = x; }
                    else if (ext - x >= swing) { dir = -1; ext = x; }
                }
                else if (dir > 0)
                {
                    if (x > ext) ext = x;
                    else if (ext - x >= swing) { count++; dir = -1; ext = x; }
                }
                else
                {
                    if (x < ext) ext = x;
                    else if (x - ext >= swing) { count++; dir = 1; ext = x; }
                }
            }
            return count;
        }

        static bool RectInside(Rect inner, Rect outer) =>
            inner.xMin >= outer.xMin - 0.5f && inner.yMin >= outer.yMin - 0.5f && inner.xMax <= outer.xMax + 0.5f && inner.yMax <= outer.yMax + 0.5f;

        static string RectJson(string name, Rect r, string text = null)
        {
            string t = text == null ? "null" : "\"" + text.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
            return $"{{\"name\":\"{name}\",\"x\":{r.x:F1},\"y\":{r.y:F1},\"w\":{r.width:F1},\"h\":{r.height:F1},\"text\":{t}}}";
        }

        IEnumerator CameraHudChecks(Game game, PlayerController player)
        {
            Hud hud = game.Hud;

            // ---- 1. HUD layout on 16:9, 16:10 and ultrawide, with and without a notch-style safe area ----
            var sizes = new (float w, float h, Rect safe)[]
            {
                (1280, 720, new Rect(0, 0, 1280, 720)), (1920, 1080, new Rect(0, 0, 1920, 1080)),
                (1440, 900, new Rect(0, 0, 1440, 900)), (1680, 1050, new Rect(0, 0, 1680, 1050)),
                (2560, 1080, new Rect(0, 0, 2560, 1080)), (3440, 1440, new Rect(0, 0, 3440, 1440)),
                (5120, 1440, new Rect(0, 0, 5120, 1440)), (1512, 982, new Rect(0, 0, 1512, 950)),
                (2560, 1080, new Rect(120, 0, 2320, 1080)),
            };
            string longText = CheatCodes.ListText;
            var layoutFails = new List<string>();
            int oldOverlaps = 0;
            foreach (var sz in sizes)
            {
                Rect probeSafe = Hud.ComputeLayout(sz.w, sz.h, sz.safe, new[] { 1 }, CheatCodes.Count).toasts[0];
                // about 11 px a character at the 20 pt bold message font
                int longLines = Mathf.CeilToInt(longText.Length * 11f / Mathf.Max(1f, probeSafe.width));
                Hud.Layout L = Hud.ComputeLayout(sz.w, sz.h, sz.safe, new[] { 1, longLines, 1, 2 }, CheatCodes.Count);
                var named = new List<(string, Rect)> { ("money", L.money), ("clock", L.clock), ("speed", L.speed), ("banner", L.banner), ("cheats", L.cheatPanel) };
                for (int i = 0; i < L.toasts.Length; i++) named.Add(("toast" + i, L.toasts[i]));
                foreach (var (n, r) in named)
                    if (!RectInside(r, L.safe)) layoutFails.Add($"{sz.w}x{sz.h} {n} outside safe area");
                foreach (var (n, r) in named)
                {
                    if (n == "money" || n == "clock" || n == "speed") continue;
                    if (r.Overlaps(L.money) || r.Overlaps(L.clock) || r.Overlaps(L.speed)) layoutFails.Add($"{sz.w}x{sz.h} {n} overlaps the money/clock/speed");
                }
                if (L.cheatPanel.height < Hud.CheatRowHeight * 5f) layoutFails.Add($"{sz.w}x{sz.h} cheat list too short ({L.cheatPanel.height:F0})");
                // the old layout, for comparison: a full-width message row across the money
                Rect oldToast = new Rect(0, 24, sz.w, 28), oldMoney = new Rect(sz.w - 420, 20, 400, 44);
                if (oldToast.Overlaps(oldMoney)) oldOverlaps++;
            }
            Check("HUD text stays inside the safe area and off the money and clock (16:9, 16:10, ultrawide, notch)", layoutFails.Count == 0,
                string.Join(" | ", layoutFails));
            Check("the old HUD layout fails the same check (messages ran across the money)", oldOverlaps == sizes.Length, "old overlaps=" + oldOverlaps);

            // ---- 2. the cheat list opens as a panel; a cheat shows a short centred "Cheat activated" that fades ----
            game.SetPaused(true);
            yield return null;
            int toastsBefore = 0; foreach (string t in hud.ToastTexts) toastsBefore++;
            hud.ActivateMenu(game, 2);
            yield return null;
            bool listToast = false; foreach (string t in hud.ToastTexts) if (t.Contains("HESOYAM")) listToast = true;
            bool opened = hud.CheatsOpen;
            hud.ActivateMenu(game, 2);
            bool closed = !hud.CheatsOpen;
            game.SetPaused(false);
            yield return null;
            Check("pause menu Cheat codes opens a list panel (no screen-wide message) and closes again", opened && closed && !listToast,
                $"opened={opened} closed={closed} listToast={listToast}");
            bool applied = CheatCodes.Apply("AFZLLQLL");
            string banner = hud.ActiveBanner;
            bool cheatToast = false; foreach (string t in hud.ToastTexts) if (t.StartsWith("Cheat activated")) cheatToast = true;
            float start = Time.unscaledTime;
            while (hud.ActiveBanner != null && Time.unscaledTime - start < 4f) yield return null;
            float lasted = Time.unscaledTime - start;
            Check("a cheat shows a short centred \"Cheat activated\" that fades in about 2 s", applied && banner == "Cheat activated" && !cheatToast && lasted > 1.6f && lasted < 2.4f,
                $"banner='{banner}' toast={cheatToast} lasted={lasted:F2}s");

            // layout pictures (rendered from these rects by Tools on the Mac): before and after, at 1280x720
            Camera cam = Camera.main;
            if (cam != null)
            {
                player.Teleport(game.City.PlayerSpawn, Quaternion.identity);
                yield return new WaitForSeconds(0.5f);
                Texture2D bg = RenderView(cam, cam.transform.position, cam.transform.position + cam.transform.forward * 10f, cam.fieldOfView, 1280, 720);
                SaveShot(bg, "hud_layout_bg_1280x720.png");
                Object.Destroy(bg);
                var sb = new StringBuilder();
                sb.Append("{\"w\":1280,\"h\":720,\"money\":\"$").Append(game.Me.Money.ToString("D8")).Append("\",\"clock\":\"").Append(game.Clock.ClockText).Append("\",");
                sb.Append("\"before\":[").Append(RectJson("money", new Rect(860, 20, 400, 44))).Append(",").Append(RectJson("clock", new Rect(860, 70, 400, 30)))
                  .Append(",").Append(RectJson("toast", new Rect(0, 24, 1280, 28), longText)).Append("],");
                Hud.Layout L = Hud.ComputeLayout(1280, 720, new Rect(0, 0, 1280, 720), new int[0], CheatCodes.Count);
                sb.Append("\"after\":[").Append(RectJson("money", L.money)).Append(",").Append(RectJson("clock", L.clock)).Append(",")
                  .Append(RectJson("cheats", L.cheatPanel)).Append(",").Append(RectJson("banner", L.banner, "Cheat activated")).Append("],\"cheats\":[");
                var entries = CheatCodes.Entries;
                for (int i = 0; i < entries.Count; i++)
                    sb.Append(i > 0 ? "," : "").Append("[\"").Append(entries[i].code).Append("\",\"").Append(entries[i].description).Append("\"]");
                sb.Append("]}");
                try { File.WriteAllText(Path.Combine(ShotFolder, "hud_layout.json"), sb.ToString()); } catch (System.Exception) { }
            }

            // ---- 3. the camera over a minute of walking, sprinting, aiming and driving: no zooming in and out ----
#if ENABLE_INPUT_SYSTEM
            InputSettings settings = InputSystem.settings;
            var oldBackground = settings.backgroundBehavior;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            Gamepad pad = InputSystem.AddDevice<Gamepad>("SmokeCameraPad");
            pad.MakeCurrent();
            GameInput.forcedPad = pad;
            GameInput.overrideEnabled = false;

            Vector3 origin = new Vector3(-2600f, 260f, 7800f);
            var props = new List<GameObject>();
            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "Smoke Camera Floor";
            floor.transform.position = origin + new Vector3(0f, -0.5f, 150f);
            floor.transform.localScale = new Vector3(120f, 1f, 420f);
            floor.GetComponent<Renderer>().sharedMaterial = Prims.Mat(new Color(0.32f, 0.33f, 0.3f));
            props.Add(floor);
            // the street furniture the camera used to snap to: lamp posts and palm trunks beside the path,
            // people (character controllers) and trigger volumes
            for (int i = 0; i < 40; i++)
            {
                var pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                pole.name = "Smoke Lamp Post";
                pole.transform.position = origin + new Vector3(i % 2 == 0 ? 0.9f : 1.3f, 2f, 4f + i * 4f);
                pole.transform.localScale = new Vector3(i % 3 == 0 ? 0.45f : 0.28f, 2f, i % 3 == 0 ? 0.45f : 0.28f);
                props.Add(pole);
                if (i % 5 == 2)
                {
                    var person = new GameObject("Smoke Bystander");
                    person.transform.position = origin + new Vector3(1.1f, 1f, 6f + i * 4f);
                    var cc = person.AddComponent<CharacterController>();
                    cc.height = 1.8f; cc.radius = 0.3f;
                    props.Add(person);
                }
                if (i % 7 == 3)
                {
                    var trig = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    trig.name = "Smoke Trigger";
                    trig.transform.position = origin + new Vector3(1.5f, 2f, 5f + i * 4f);
                    trig.transform.localScale = new Vector3(3f, 4f, 3f);
                    trig.GetComponent<Collider>().isTrigger = true;
                    trig.GetComponent<Renderer>().enabled = false;
                    props.Add(trig);
                }
            }
            // a roadside row of posts and palms for the drive
            for (int i = 0; i < 60; i++)
                for (int side = -1; side <= 1; side += 2)
                {
                    var p = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    p.name = "Smoke Road Post";
                    p.transform.position = origin + new Vector3(-30f + side * 3.4f, 2f, 10f + i * 5f);
                    p.transform.localScale = new Vector3(0.3f, 2f, 0.3f);
                    props.Add(p);
                }
            Physics.SyncTransforms();
            game.Arms.SetAmmo(new[] { 0, 200, 0, 0 });

            var traces = new CamTrace[2];
            for (int pass = 0; pass < 2; pass++)
            {
                CameraRig.LegacyForTest = pass == 0;
                string dir = Path.Combine(ShotFolder, "video", pass == 0 ? "cam_before" : "cam_after");
                try { Directory.CreateDirectory(dir); foreach (string f in Directory.GetFiles(dir, "frame_*.jpg")) File.Delete(f); } catch (System.Exception) { }
                int frame = 0;
                float nextFrame = 0f;
                var dist = new List<float>();
                var fov = new List<float>();
                float maxRate = 0f, lastFov = -1f;
                int snaps = 0;
                float lastDist = -1f;
                game.Me.ClearWanted();
                game.Heat.DismissAll();
                player.Teleport(origin + new Vector3(0f, 0.1f, 0f), Quaternion.identity);
                game.Rig.yaw = -15f;
                game.Rig.pitch = 12f;
                yield return new WaitForSeconds(1f);

                System.Action sample = () =>
                {
                    float d = game.Rig.CurrentDistance, f = game.Rig.Fov, dt = Mathf.Max(1e-4f, Time.unscaledDeltaTime);
                    if (lastDist >= 0f && lastDist - d > 0.5f) snaps++;
                    if (lastFov >= 0f) maxRate = Mathf.Max(maxRate, Mathf.Abs(f - lastFov) / dt);
                    lastDist = d; lastFov = f;
                    dist.Add(d); fov.Add(f);
                    if (cam != null && Time.time >= nextFrame && frame < 900)
                    {
                        nextFrame = Time.time + 1f / 15f;
                        Transform ct = cam.transform;
                        var tex = RenderView(cam, ct.position, ct.position + ct.forward * 10f, cam.fieldOfView, 960, 540);
                        try { File.WriteAllBytes(Path.Combine(dir, "frame_" + frame.ToString("D4") + ".jpg"), tex.EncodeToJPG(80)); } catch (System.Exception) { }
                        Object.Destroy(tex);
                        frame++;
                    }
                };
                Vector2 north = new Vector2(Mathf.Sin(15f * Mathf.Deg2Rad), Mathf.Cos(15f * Mathf.Deg2Rad));
                var rng = new System.Random(7);

                // walk (8 s), sprint by tapping B (8 s), walk aiming with LT resting about half way (7 s)
                for (float t = 0f; t < 8f; t += Time.deltaTime) { CamPad(pad, ls: north * 0.55f); yield return null; sample(); }
                for (float t = 0f; t < 8f; t += Time.deltaTime)
                {
                    var s = new GamepadState { leftStick = north };
                    if ((int)(t / 0.22f) % 2 == 0) s = s.WithButton(GamepadButton.East);
                    InputSystem.QueueStateEvent(pad, s);
                    yield return null; sample();
                }
                game.Arms.Select(Weapons.Kind.Pistol);
                for (float t = 0f; t < 7f; t += Time.deltaTime)
                {
                    float lt = 0.5f + ((float)rng.NextDouble() - 0.5f) * 0.14f + (t < 0.5f ? 0.1f : 0f);
                    CamPad(pad, lt: lt, ls: north * 0.45f);
                    yield return null; sample();
                }
                CamPad(pad);
                game.Arms.Select(Weapons.Kind.Unarmed);
                for (float t = 0f; t < 1.5f; t += Time.deltaTime) { yield return null; sample(); }

                // drive past the roadside posts with a gentle weave (25 s)
                Car car = Car.Spawn(VehicleClass.Sedan, origin + new Vector3(-30f, 0.4f, 4f), Quaternion.identity, 0);
                car.Locked = false;
                yield return new WaitForSeconds(0.4f);
                player.Teleport(car.ExitPosition, Quaternion.identity);
                yield return null;
                player.EnterCar(car);
                for (float t = 0f; t < 25f; t += Time.deltaTime)
                {
                    float steer = Mathf.Sin(t * 1.1f) * 0.35f;
                    float rt = car.Speed < 14f ? 0.8f : 0.1f;
                    // keep it between the posts
                    float off = car.transform.position.x - (origin.x - 30f);
                    steer = Mathf.Clamp(steer - off * 0.5f, -1f, 1f);
                    CamPad(pad, rt: rt, ls: new Vector2(steer, 0f));
                    yield return null; sample();
                }
                CamPad(pad);
                if (player.CurrentCar != null) player.ExitCar();
                yield return new WaitForSeconds(0.5f);
                Tidy(car);

                traces[pass] = new CamTrace
                {
                    distReversals = Reversals(dist, 0.3f),
                    fovReversals = Reversals(fov, 1.5f),
                    snaps = snaps,
                    maxFovRate = maxRate,
                };
                Debug.Log($"SMOKE INFO: camera {(pass == 0 ? "before" : "after")} {traces[pass].Text} frames={frame} samples={dist.Count}");
            }
            CameraRig.LegacyForTest = false;
            CamTrace after = traces[1], before = traces[0];
            Check("the camera holds steady over a minute of walking, sprinting (tapped B), aiming (LT half way) and driving past posts",
                after.distReversals <= 4 && after.fovReversals <= 4 && after.snaps <= 2, after.Text);
            Check("the old camera fails the same measure (it zoomed in and out)",
                before.distReversals > 4 || before.fovReversals > 4 || before.snaps > 2, before.Text);

            // a real wall still pulls the camera in (it must never see through walls)
            {
                player.Teleport(origin + new Vector3(20f, 0.1f, 0f), Quaternion.identity);
                game.Rig.yaw = 0f;
                yield return new WaitForSeconds(0.5f);
                var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                wall.transform.position = player.transform.position + new Vector3(0f, 2f, -3f);
                wall.transform.localScale = new Vector3(8f, 4f, 0.4f);
                props.Add(wall);
                Physics.SyncTransforms();
                yield return null;
                yield return null;
                float d = game.Rig.CurrentDistance;
                Check("a wall behind you still pulls the camera in front of it", d < 3.1f, "distance=" + d.ToString("F2"));
            }

            // bushes have no collider: the camera must still never sit inside one with leaves filling the screen
            {
                var bushRoot = new GameObject("Smoke Bush Wall");
                bushRoot.transform.position = origin + new Vector3(40f, 0f, 0f);
                props.Add(bushRoot);
                var brng = new System.Random(11);
                Vector3[] spots = { new Vector3(0f, 0f, -6f), new Vector3(-1f, 0f, -5.2f), new Vector3(1f, 0f, -6.8f),
                                    new Vector3(0f, 0f, -4.5f), new Vector3(-1.6f, 0f, -6.5f), new Vector3(1.6f, 0f, -5.5f) };
                foreach (Vector3 sp in spots) Foliage.CreateBush(bushRoot.transform, sp, brng);
                var leaves = new List<Renderer>(bushRoot.GetComponentsInChildren<Renderer>());
                player.Teleport(bushRoot.transform.position + new Vector3(0f, 0.1f, 0f), Quaternion.identity);
                game.Rig.yaw = 0f;
                game.Rig.pitch = -8f;   // low, so the lens sits at bush height
                yield return new WaitForSeconds(0.5f);
                System.Func<float> leafShare = () =>
                {
                    Transform ct = Camera.main.transform;
                    Vector3 eye = ct.position, at = ct.position + ct.forward * 10f;
                    Color[] with = RenderPixels(eye, at, 320, 180);
                    foreach (Renderer r in leaves) r.enabled = false;
                    Color[] without = RenderPixels(eye, at, 320, 180);
                    foreach (Renderer r in leaves) r.enabled = true;
                    int ch = 0;
                    for (int i = 0; i < with.Length; i++)
                    {
                        Color a = with[i], b = without[i];
                        if ((Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b)) / 3f > 0.05f) ch++;
                    }
                    return ch / (float)with.Length;
                };
                CameraRig.LegacyForTest = true;
                yield return new WaitForSeconds(1.5f);
                float oldShare = leafShare();
                bool oldInside = Foliage.InCrown(Camera.main.transform.position, 0.1f);
                if (cam != null)
                {
                    Transform ct = cam.transform;
                    var tex = RenderView(cam, ct.position, ct.position + ct.forward * 10f, cam.fieldOfView, 1600, 900);
                    SaveShot(tex, "foliage_before.png");
                    Object.Destroy(tex);
                }
                CameraRig.LegacyForTest = false;
                yield return new WaitForSeconds(2.5f);
                float newShare = leafShare();
                bool newInside = Foliage.InCrown(Camera.main.transform.position, 0.1f);
                float bd = game.Rig.CurrentDistance;
                if (cam != null)
                {
                    Transform ct = cam.transform;
                    var tex = RenderView(cam, ct.position, ct.position + ct.forward * 10f, cam.fieldOfView, 1600, 900);
                    SaveShot(tex, "foliage_after.png");
                    Object.Destroy(tex);
                }
                Debug.Log($"SMOKE INFO: camera in bushes before: leaves {oldShare:P0} of the screen, inside={oldInside}; after: {newShare:P0}, inside={newInside}, distance {bd:F2}");
                Check("the bush wall reproduces the bug: the old camera sits inside a crown or leaves cover over 40% of the screen",
                    oldInside || oldShare > 0.40f, $"old camera inside={oldInside} leaves={oldShare:P0}");
                Check("the camera never sits inside a bush: leaves cover at most 40% of the screen and the lens is outside every crown",
                    Foliage.CrownCount > 0 && newShare <= 0.40f && !newInside,
                    $"leaves {newShare:P0} inside={newInside} distance={bd:F2} (old camera: {oldShare:P0}, inside={oldInside})");
            }

            // thin posts (lamp posts, sign poles, palm trunks) never pull the camera in, so one standing between the lens and
            // the player must be hidden, not left filling the screen; and it must come back once the view is clear
            {
                // a clear stretch of the smoke floor, past the roadside posts and off the pad's edge
                // (origin+(60,0,0) is the +X rim: ticket 123's stills had no post, old coverage 0.3/0.0/0.1 %)
                player.Teleport(origin + new Vector3(-40f, 0.1f, 280f), Quaternion.identity);
                game.Rig.yaw = 0f;
                game.Rig.pitch = 12f;
                yield return new WaitForSeconds(1.0f);
                // a real lamp-post pole, a sign pole and a palm trunk, as the city builds them (width = the primitive's scale)
                (string name, float width, float height)[] kinds = { ("lamp post", 0.14f, 7f), ("sign pole", 0.06f, 2.5f), ("palm trunk", 0.24f, 6f) };
                string detail = "";
                bool oldCovers = true, newClear = true, comesBack = true;
                foreach (var kind in kinds)
                {
                    // Charcoal, on the SAME ray the still uses (the follow camera's forward), close
                    // enough that even a 0.06 m sign pole covers 3%+. Ticket 136 stills were on the
                    // open pad but had no test pole: placeOnView aimed at the chest while RenderView
                    // and postShare used camera.forward, and Mathf.Clamp(dMax, 0.35, span*0.25) is
                    // undefined when the upper bound is below 0.35 (a close lens). Also use Plain
                    // not Paint: the visible roadside posts are default/plain, a metallic Paint
                    // pole may not show in batchmode the same way. 3% / 0.5% thresholds unchanged.
                    Camera shot = cam != null ? cam : Camera.main;
                    System.Action<GameObject> placeOnView = go =>
                    {
                        if (shot == null) return;
                        Transform ct = shot.transform;
                        Vector3 eye = ct.position;
                        Vector3 fwd = ct.forward;
                        Vector3 aim = player.transform.position + Vector3.up * 1.6f;
                        float span = Vector3.Dot(aim - eye, fwd);
                        float vfov = shot.fieldOfView;
                        float aspect = Mathf.Max(0.1f, shot.aspect);
                        float hfov = Camera.VerticalToHorizontalFieldOfView(vfov, aspect);
                        // d such that width / (2 d tan(hfov/2)) * ~0.85 height share >= 4 % (margin over 3 %)
                        float dMax = kind.width * 0.85f / (0.04f * 2f * Mathf.Tan(hfov * 0.5f * Mathf.Deg2Rad));
                        float dMin = Mathf.Max(0.5f, shot.nearClipPlane + 0.3f);
                        float dHi = Mathf.Max(dMin + 0.05f, Mathf.Min(1.2f, Mathf.Max(0.01f, span) * 0.4f));
                        float d = Mathf.Clamp(dMax, dMin, dHi);
                        go.transform.position = eye + fwd * d;
                        Physics.SyncTransforms();
                    };
                    System.Action<GameObject, string> logPost = (go, when) =>
                    {
                        if (shot == null || go == null) return;
                        Renderer r = go.GetComponent<Renderer>();
                        Vector3 eye = shot.transform.position, fwd = shot.transform.forward;
                        Vector3 pos = go.transform.position;
                        Vector3 vp = shot.WorldToViewportPoint(pos);
                        Vector3 toPlayer = player.transform.position + Vector3.up * 1.6f - eye;
                        float along = Vector3.Dot(pos - eye, fwd);
                        float off = Vector3.Cross(pos - eye, fwd).magnitude;
                        string shader = r != null && r.sharedMaterial != null && r.sharedMaterial.shader != null
                            ? r.sharedMaterial.shader.name : "none";
                        Debug.Log($"SMOKE INFO: thinpost {kind.name} {when} pos={pos} active={go.activeInHierarchy} renderer={(r != null && r.enabled)} layer={LayerMask.LayerToName(go.layer)} shader={shader} viewport={vp} alongFwd={along:F2} offRay={off:F3} cam={shot.name} near={shot.nearClipPlane:F2} eye={eye} player={player.transform.position}");
                    };
                    GameObject post = Prims.Make(PrimitiveType.Cylinder, "Smoke " + kind.name, null,
                        player.transform.position + Vector3.up * (kind.height * 0.5f),
                        new Vector3(kind.width, kind.height * 0.5f, kind.width),
                        new Color(0.16f, 0.14f, 0.12f), true, Surface.Plain);
                    props.Add(post);
                    Renderer pr = post.GetComponent<Renderer>();
                    placeOnView(post);
                    logPost(post, "spawn");
                    System.Func<float> postShare = () =>
                    {
                        Camera c2 = shot != null ? shot : Camera.main;
                        if (c2 == null) return 0f;
                        Vector3 eye = c2.transform.position, look = eye + c2.transform.forward * 10f;
                        Color[] seen = RenderPixels(eye, look, 320, 180);
                        bool was = pr.enabled;
                        pr.enabled = false;
                        Color[] without = RenderPixels(eye, look, 320, 180);
                        pr.enabled = was;
                        int ch = 0;
                        for (int i = 0; i < seen.Length; i++)
                        {
                            Color a = seen[i], b = without[i];
                            if ((Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b)) / 3f > 0.05f) ch++;
                        }
                        return ch / (float)seen.Length;
                    };
                    CameraRig.LegacyForTest = true;
                    yield return new WaitForSeconds(0.6f);
                    placeOnView(post);
                    yield return null;
                    logPost(post, "before-measure");
                    float oldShare = postShare();
                    Debug.Log($"SMOKE INFO: thinpost {kind.name} oldShare={oldShare:P2} renderer={pr.enabled}");
                    if (shot != null && kind.name == "lamp post")
                    {
                        Transform c3 = shot.transform;
                        var tex = RenderView(shot, c3.position, c3.position + c3.forward * 10f, shot.fieldOfView, 1600, 900);
                        SaveShot(tex, "thinpost_before.png");
                        Object.Destroy(tex);
                    }
                    CameraRig.LegacyForTest = false;
                    yield return new WaitForSeconds(0.6f);
                    placeOnView(post);
                    yield return new WaitForSeconds(0.3f); // one HideThinPosts pass on the new line
                    logPost(post, "after-hide");
                    float newShare = postShare();
                    int hidden = game.Rig.HiddenPosts;
                    Debug.Log($"SMOKE INFO: thinpost {kind.name} newShare={newShare:P2} thisEnabled={pr.enabled} HiddenPosts={hidden}");
                    if (shot != null && kind.name == "lamp post")
                    {
                        Transform c3 = shot.transform;
                        var tex = RenderView(shot, c3.position, c3.position + c3.forward * 10f, shot.fieldOfView, 1600, 900);
                        SaveShot(tex, "thinpost_after.png");
                        Object.Destroy(tex);
                    }
                    // turn the view away: the post is shown again (nothing stays hidden for good)
                    game.Rig.yaw += 90f;
                    yield return new WaitForSeconds(1.5f);
                    bool back = pr.enabled;
                    game.Rig.yaw -= 90f;
                    yield return new WaitForSeconds(1.0f);
                    bool thisHidden = !pr.enabled;
                    oldCovers &= oldShare >= 0.03f;
                    newClear &= newShare <= 0.005f && thisHidden;
                    comesBack &= back;
                    detail += $" [{kind.name}: old camera {oldShare:P1} of the screen, now {newShare:P1}, thisPostHidden={thisHidden}, shown again={back}]";
                    Destroy(post);
                    yield return null;
                }
                Check("posts in the way reproduce the bug: with the old camera a lamp post, sign pole or palm trunk at the lens covers 3% or more of the screen",
                    oldCovers, detail);
                Check("a thin post between the lens and the player is hidden (no more than 0.5% of the screen) and shown again when the view clears",
                    newClear && comesBack, detail);
            }

            yield return StartCoroutine(WallClipChecks(game, player, origin, props));

            foreach (GameObject g in props) if (g != null) Destroy(g);
            GameInput.forcedPad = null;
            InputSystem.RemoveDevice(pad);
            settings.backgroundBehavior = oldBackground;
            GameInput.overrideEnabled = true;
            game.Arms.SetAmmo(null);
#endif
            player.Teleport(game.City.PlayerSpawn, Quaternion.identity);
            yield return new WaitForSeconds(0.3f);
        }


        sealed class WallResult { public bool inside, blocked; public float distance, lift, minDist = 99f; public int reversals; }

        /// <summary>A solid the camera must stay out of: not a trigger, a body, a person or a pole.</summary>
        static bool WallLike(Collider c, PlayerController player)
        {
            if (c == null || c.isTrigger || c.attachedRigidbody != null || c is CharacterController) return false;
            if (player != null && c.transform.IsChildOf(player.transform)) return false;
            if (c.name == "Smoke Camera Floor") return false;
            Vector3 e = c.bounds.extents;
            return Mathf.Max(e.x, e.z) >= CameraRig.ThinObstacle;
        }

        static void SampleWall(PlayerController player, WallResult r)
        {
            Transform ct = Camera.main.transform;
            Vector3 lens = ct.position, head = player.transform.position + Vector3.up * 1.6f;
            r.inside = false; r.blocked = false;
            foreach (Collider c in Physics.OverlapSphere(lens, 0.1f, ~0, QueryTriggerInteraction.Ignore))
                if (WallLike(c, player)) r.inside = true;
            Vector3 to = head - lens;
            if (to.magnitude > 0.05f)
                foreach (RaycastHit h in Physics.RaycastAll(lens, to.normalized, to.magnitude, ~0, QueryTriggerInteraction.Ignore))
                    if (WallLike(h.collider, player)) r.blocked = true;
        }

        /// <summary>One wall scenario: the player stands with a wall behind them; the lens must stay out of it and see the player.</summary>
        IEnumerator WallScenario(Game game, PlayerController player, Vector3 at, Vector3 wallOffset, Vector3 wallScale, bool legacy,
            float settle, WallResult res, List<GameObject> props, bool sweep = false)
        {
            player.Teleport(at, Quaternion.identity);
            game.Rig.yaw = 0f;
            game.Rig.pitch = 14f;
            CameraRig.LegacyWallForTest = legacy;
            yield return new WaitForSeconds(0.7f);
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = "Smoke Wall Clip";
            wall.transform.position = player.transform.position + wallOffset;
            wall.transform.localScale = wallScale;
            props.Add(wall);
            Physics.SyncTransforms();
            yield return new WaitForSeconds(settle);
            SampleWall(player, res);
            res.distance = game.Rig.CurrentDistance;
            res.lift = game.Rig.Lift;
            res.minDist = res.distance;
            if (sweep)
            {
                float dir = 0f, refd = res.distance;
                for (float t = 0f; t < 3f; t += Time.deltaTime)
                {
                    game.Rig.yaw = Mathf.Sin(t / 3f * Mathf.PI * 2f) * 30f;
                    yield return null;
                    float d = game.Rig.CurrentDistance;
                    res.minDist = Mathf.Min(res.minDist, d);
                    if (d - refd > 0.15f) { if (dir < 0f) res.reversals++; dir = 1f; refd = d; }
                    else if (refd - d > 0.15f) { if (dir > 0f) res.reversals++; dir = -1f; refd = d; }
                    else if ((dir > 0f && d > refd) || (dir < 0f && d < refd)) refd = d;
                }
                game.Rig.yaw = 0f;
                yield return new WaitForSeconds(0.5f);
            }
            Destroy(wall);
            props.Remove(wall);
            CameraRig.LegacyWallForTest = false;
            yield return null;
        }

        IEnumerator WallClipChecks(Game game, PlayerController player, Vector3 origin, List<GameObject> props)
        {
            Vector3 a = origin + new Vector3(-30f, 0.1f, -30f), b = origin + new Vector3(-45f, 0.1f, -30f), c = origin + new Vector3(-30f, 0.1f, -45f);
            var oldSlab = new WallResult(); var newSlab = new WallResult();
            var oldThin = new WallResult(); var newThin = new WallResult();
            var oldRoom = new WallResult(); var newRoom = new WallResult();
            // P2-3: pinned against a thick concrete wall (the lens used to land inside it)
            yield return WallScenario(game, player, a, new Vector3(0f, 2f, -1.15f), new Vector3(8f, 4f, 1.2f), true, 1.2f, oldSlab, props);
            yield return WallScenario(game, player, a, new Vector3(0f, 2f, -1.15f), new Vector3(8f, 4f, 1.2f), false, 1.2f, newSlab, props);
            Check("the old pull-in leaves the lens inside a concrete wall the player stands against (the Wasted-in-a-wall bug)",
                oldSlab.inside || oldSlab.blocked, $"inside={oldSlab.inside} blocked={oldSlab.blocked} distance={oldSlab.distance:F2}");
            Check("the lens never ends up inside a concrete wall the player stands against, and keeps a clear line to the head",
                !newSlab.inside && !newSlab.blocked, $"inside={newSlab.inside} blocked={newSlab.blocked} distance={newSlab.distance:F2} lift={newSlab.lift:F0}");
            // a thin wall closer than the cast's radius: the SphereCast starts inside it, reports distance 0 and the old code skipped it
            yield return WallScenario(game, player, b, new Vector3(0f, 2f, -0.4f), new Vector3(8f, 4f, 0.3f), true, 1.2f, oldThin, props);
            yield return WallScenario(game, player, b, new Vector3(0f, 2f, -0.4f), new Vector3(8f, 4f, 0.3f), false, 1.2f, newThin, props);
            Check("the old pull-in puts the lens behind a thin wall the player is touching (the cast starts inside it)",
                oldThin.inside || oldThin.blocked, $"inside={oldThin.inside} blocked={oldThin.blocked} distance={oldThin.distance:F2}");
            Check("a wall the cast starts inside never ends up between the lens and the player",
                !newThin.inside && !newThin.blocked, $"inside={newThin.inside} blocked={newThin.blocked} distance={newThin.distance:F2}");
            // look-around: a wall 1.9 m behind used to squeeze the lens to 1.6 m (and pump while looking about); now it rises over the shoulder
            yield return WallScenario(game, player, c, new Vector3(0f, 2f, -2.1f), new Vector3(8f, 4f, 0.4f), true, 1.2f, oldRoom, props);
            yield return WallScenario(game, player, c, new Vector3(0f, 2f, -2.1f), new Vector3(8f, 4f, 0.4f), false, 2.0f, newRoom, props, true);
            Check("the old pull-in squeezes the lens under 2 m with a wall 1.9 m behind", oldRoom.distance < 2.0f, $"distance={oldRoom.distance:F2}");
            Check("with a wall 1.9 m behind, the camera rises over the shoulder and keeps 2 m or more, without the wall in the lens",
                newRoom.distance >= 2.0f && !newRoom.inside && !newRoom.blocked, $"distance={newRoom.distance:F2} lift={newRoom.lift:F0} inside={newRoom.inside} blocked={newRoom.blocked}");
            Check("looking round with a wall behind keeps 1.9 m or more and does not pump (4 reversals at most)",
                newRoom.minDist >= 1.9f && newRoom.reversals <= 4, $"min={newRoom.minDist:F2} reversals={newRoom.reversals}");

            // a respawn teleports the player: the pulled-in distance from the old spot must not carry over
            float oldBack = 0f, newBack = 0f;
            for (int pass = 0; pass < 2; pass++)
            {
                // the old camera stays in the legacy wall path for the whole pass (settle + teleport),
                // so m_pulled is actually squeezed before the jump; the flag used to be flipped only
                // at the teleport, and the reset still ran under LegacyWallForTest, so both passes
                // read 6 m (ticket 123).
                CameraRig.LegacyWallForTest = pass == 0;
                player.Teleport(a, Quaternion.identity);
                game.Rig.yaw = 0f; game.Rig.pitch = 14f;
                yield return new WaitForSeconds(0.5f);
                var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                wall.transform.position = player.transform.position + new Vector3(0f, 2f, -1.15f);
                wall.transform.localScale = new Vector3(8f, 4f, 1.2f);
                props.Add(wall);
                Physics.SyncTransforms();
                yield return new WaitForSeconds(0.8f);
                player.Teleport(origin + new Vector3(-30f, 0.1f, 60f), Quaternion.identity);
                yield return new WaitForSeconds(0.4f);
                float d = game.Rig.CurrentDistance;
                if (pass == 0) oldBack = d; else newBack = d;
                CameraRig.LegacyWallForTest = false;
                Destroy(wall); props.Remove(wall);
                yield return null;
            }
            Check("the old camera is still squeezed in 0.4 s after a respawn teleport to open ground", oldBack < 3f, $"distance={oldBack:F2}");
            Check("0.4 s after a respawn teleport to open ground the camera is back out (no pulled-in distance carried over)", newBack >= 4.5f, $"distance={newBack:F2}");
            player.Teleport(origin + new Vector3(0f, 0.1f, 0f), Quaternion.identity);
            yield return new WaitForSeconds(0.3f);
        }

#if ENABLE_INPUT_SYSTEM
        /// <summary>Writes triggers and sticks into any pad layout.</summary>
        static void CamPad(Gamepad pad, float lt = 0f, float rt = 0f, Vector2 ls = default, Vector2 rs = default)
        {
            using (StateEvent.From(pad, out InputEventPtr ev))
            {
                pad.leftTrigger.WriteValueIntoEvent(lt, ev);
                pad.rightTrigger.WriteValueIntoEvent(rt, ev);
                pad.leftStick.WriteValueIntoEvent(ls, ev);
                pad.rightStick.WriteValueIntoEvent(rs, ev);
                pad.buttonEast.WriteValueIntoEvent(0f, ev);
                InputSystem.QueueEvent(ev);
            }
        }
#endif
    }
}
