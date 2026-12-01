using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// Raw in-game footage of the world for Michael, ~60 s at 30 fps, 1280x720, written as JPG frames that a
    /// later ffmpeg pass turns into an iPhone-playable H.264 MP4. Triggered by DevLog/world_video.request
    /// (deleted once consumed). Five shots, no cuts within a shot, nothing staged beyond the camera path:
    ///   1. a lagging chase camera behind a roster car driving down the downtown street with the most shopfronts,
    ///   2. a sunset pan from the sun over the sea round to the skyline (glare from PostFX as it renders),
    ///   3. a dolly from the street into a parking garage and up to the second deck,
    ///   4. the same street at night, lamps and windows lighting the road,
    ///   5. the same street in a storm, wet-road reflections and rain.
    /// Time.captureFramerate is fixed at 30 so traffic and people move at real speed in the clip.
    /// </summary>
    public static class WorldVideo
    {
        public const int Width = 1280, Height = 720, Fps = 30;
        public const float DriveSeconds = 14f, SunsetSeconds = 12f, GarageSeconds = 10f, NightSeconds = 12f, RainSeconds = 12f;

        public static string RequestPath => Path.Combine(Application.dataPath, "..", "DevLog", "world_video.request");
        public static string FrameFolder => Path.Combine(Application.dataPath, "..", "DevLog", "shots", "world", "video", "frames");
        public static int FramesWritten { get; private set; }

        public static bool ConsumeRequest()
        {
#if UNITY_EDITOR
            if (File.Exists(RequestPath)) { File.Delete(RequestPath); return true; }
#endif
            return false;
        }

        public static IEnumerator Record(Game game, PlayerController player)
        {
            FramesWritten = 0;
            Camera cam = Camera.main;
            if (game == null || player == null || cam == null) { Debug.Log("WORLD VIDEO skipped: no game/player/camera"); yield break; }
            if (Directory.Exists(FrameFolder)) Directory.Delete(FrameFolder, true);
            Directory.CreateDirectory(FrameFolder);

            var rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            var tex = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            bool rigWas = game.Rig != null && game.Rig.enabled;
            if (game.Rig != null) game.Rig.enabled = false;
            GameInput.overrideEnabled = true;
            GameInput.overrideMove = Vector2.zero;
            Time.captureFramerate = Fps;
            int frame = 0;
            string notes = "";

            // ---------- 1. drive past the shopfronts ----------
            int bestCount = DriveStreet(out Vector3 centre, out Vector3 facing, out Vector3 along, out Vector3 lane);
            notes += $"shop runs on street={bestCount} ";
            WeatherKind wasWeather = Weather.Instance != null ? Weather.Instance.Current : WeatherKind.Clear;
            game.Clock.SetHour(16.5f);
            if (Weather.Instance != null) Weather.Instance.Set(WeatherKind.Clear, true);
            player.Teleport(centre + facing * 3f + Vector3.up * 0.3f, Quaternion.LookRotation(-along));
            for (var e = DriveShot(cam, lane, along, facing, DriveSeconds, rt, tex, () => frame++); e.MoveNext();)
                yield return e.Current;

            // ---------- 2. sunset over the sea, round to the skyline ----------
            float sunsetHour = 18.5f;
            for (float h = 16f; h < 21.5f; h += 0.1f)
            {
                game.Clock.SetHour(h);
                Light s = RenderSettings.sun;
                if (s != null && -s.transform.forward.y < 0.12f) { sunsetHour = h; break; }
            }
            game.Clock.SetHour(sunsetHour);
            Vector3 sunEye = new Vector3(60f, 30f, -700f);
            player.Teleport(new Vector3(60f, 0.3f, -660f), Quaternion.identity);
            for (int w = 0; w < 10; w++) yield return null;
            Light sun = RenderSettings.sun;
            Vector3 toSun = sun != null ? -sun.transform.forward : new Vector3(-1f, 0.1f, 0f);
            Vector3 sunFlat = new Vector3(toSun.x, 0f, toSun.z).normalized;
            Vector3 cityFlat = new Vector3(-sunEye.x, 0f, -sunEye.z).normalized;
            notes += $"sunset hour={sunsetHour:F1} sun height={toSun.y:F2} ";
            int sunFrames = Mathf.RoundToInt(SunsetSeconds * Fps);
            float maxFlare = 0f;
            for (int i = 0; i < sunFrames; i++)
            {
                float t = Mathf.SmoothStep(0f, 1f, i / (float)sunFrames);
                Vector3 dir = Vector3.Slerp(sunFlat, cityFlat, t);
                Vector3 eye = sunEye + cityFlat * (t * 40f);
                float lift = Mathf.Lerp(-8f, 22f, t);   // the sea and sun first, the towers last
                yield return null;   // WaitForEndOfFrame never fires in -batchmode; we render by hand anyway
                Grab(cam, eye, eye + dir * 100f + Vector3.up * lift, rt, tex, frame++);
                if (PostFX.Instance != null) maxFlare = Mathf.Max(maxFlare, PostFX.Instance.LastSunFlare);
            }
            notes += $"max flare={maxFlare:F2} ";

            // ---------- 3. into a garage ----------
            if (CityBuilder.GarageSpots.Count >= 2)
            {
                game.Clock.SetHour(17.2f);
                Vector3 outside = CityBuilder.GarageSpots[0], inside = CityBuilder.GarageSpots[1];
                Vector3 groundInside = new Vector3(inside.x, outside.y, inside.z);
                Vector3 entrance = Vector3.Lerp(outside, groundInside, 0.55f);
                player.Teleport(new Vector3(outside.x, 0.3f, outside.z), Quaternion.identity);
                for (int w = 0; w < 10; w++) yield return null;
                int gFrames = Mathf.RoundToInt(GarageSeconds * Fps);
                Vector3 toStreet = new Vector3(outside.x - inside.x, 0f, outside.z - inside.z).normalized;
                for (int i = 0; i < gFrames; i++)
                {
                    float t = i / (float)gFrames;
                    Vector3 eye, look;
                    if (t < 0.45f)
                    {
                        float u = Mathf.SmoothStep(0f, 1f, t / 0.45f);
                        eye = Vector3.Lerp(outside, entrance, u);
                        look = Vector3.Lerp(inside + Vector3.up * 2f, groundInside, u);
                    }
                    else
                    {
                        float u = Mathf.SmoothStep(0f, 1f, (t - 0.45f) / 0.55f);
                        eye = Vector3.Lerp(entrance, inside - toStreet * 4f, u);
                        // turn round toward the street-side rails, where the cars are parked nose-in
                        // and end nearly level, over the parked cars and out across the street (it used to end on the floor)
                        Vector3 fwd = Vector3.Slerp(-toStreet, (toStreet + Vector3.down * 0.07f).normalized, u);
                        look = eye + fwd * 24f;
                    }
                    yield return null;   // WaitForEndOfFrame never fires in -batchmode; we render by hand anyway
                    Grab(cam, eye, look, rt, tex, frame++);
                }
            }
            else notes += "no garage ";

            // ---------- 4. the same street at night ----------
            game.Clock.SetHour(21.5f);
            if (Weather.Instance != null) Weather.Instance.Set(WeatherKind.Clear, true);
            player.Teleport(centre + facing * 3f + Vector3.up * 0.3f, Quaternion.LookRotation(-along));
            for (var e = DriveShot(cam, lane, along, facing, NightSeconds, rt, tex, () => frame++); e.MoveNext();)
                yield return e.Current;

            // ---------- 5. the same street in a storm, wet-road reflections and rain ----------
            game.Clock.SetHour(18.2f);
            if (Weather.Instance != null) Weather.Instance.Set(WeatherKind.Storm, true);
            player.Teleport(centre + facing * 3f + Vector3.up * 0.3f, Quaternion.LookRotation(-along));
            for (var e = DriveShot(cam, lane, along, facing, RainSeconds, rt, tex, () => frame++); e.MoveNext();)
                yield return e.Current;
            if (Weather.Instance != null) Weather.Instance.Set(wasWeather, true);

            Time.captureFramerate = 0;
            GameInput.overrideEnabled = false;
            if (game.Rig != null) game.Rig.enabled = rigWas;
            UnityEngine.Object.Destroy(rt);
            UnityEngine.Object.Destroy(tex);
            Debug.Log($"WORLD VIDEO frames={FramesWritten} dir={FrameFolder} {notes}");
        }

        /// <summary>The street the drive shot uses: the shop run with the most other runs on the same face line within
        /// 90 m. lane is the near lane (pavement then road), driving with the shops on the right.</summary>
        public static int DriveStreet(out Vector3 centre, out Vector3 facing, out Vector3 along, out Vector3 lane)
        {
            centre = Vector3.zero; facing = Vector3.back;
            int bestCount = -1;
            for (int i = 0; i < StorefrontKit.FrontCentres.Count; i++)
            {
                Vector3 c = StorefrontKit.FrontCentres[i], f = StorefrontKit.FrontFacings[i];
                if (c.magnitude > 400f) continue;
                int n = 0;
                for (int j = 0; j < StorefrontKit.FrontCentres.Count; j++)
                {
                    Vector3 d = StorefrontKit.FrontCentres[j] - c;
                    if (Vector3.Dot(StorefrontKit.FrontFacings[j], f) > 0.9f && Mathf.Abs(Vector3.Dot(d, f)) < 2f && d.magnitude < 90f) n++;
                }
                if (n > bestCount) { bestCount = n; centre = c; facing = f; }
            }
            along = Vector3.Cross(Vector3.up, facing).normalized;
            lane = centre + facing * 8.5f;
            lane.y = 0f;
            return bestCount;
        }

        /// <summary>The drive shot's chase camera at t (0..1) along the street: eye and look point.</summary>
        public static void DriveCamera(Vector3 lane, Vector3 along, Vector3 facing, float t, out Vector3 carPos, out Vector3 eye, out Vector3 look)
        {
            carPos = lane + along * Mathf.Lerp(-75f, 75f, t);
            float swing = Mathf.Sin(t * Mathf.PI) * 22f;
            Vector3 back = Quaternion.AngleAxis(-swing, Vector3.up) * along;
            eye = carPos - back * 7f + Vector3.up * 2.6f;
            look = carPos + along * 6f + Vector3.up * 1.2f - facing * (swing * 0.12f);
        }

        /// <summary>A lagging chase cam for the drive shots: follows the wanted rig with a ~0.22 s spring, plus a
        /// little bounce, so the camera doesn't lock to the car or snap when it swings toward the shops.</summary>
        public static void ChaseStep(Vector3 wantEye, Vector3 wantLook, ref Vector3 eye, ref Vector3 look, ref bool first, float t)
        {
            if (first) { eye = wantEye; look = wantLook; first = false; }
            else
            {
                float k = 1f - Mathf.Exp(-Time.deltaTime / 0.22f);
                eye = Vector3.Lerp(eye, wantEye, k);
                look = Vector3.Lerp(look, wantLook, k);
            }
            eye += Vector3.up * (Mathf.Sin(t * 46f) * 0.035f);
        }

        /// <summary>One drive down the street in the current weather and hour: a roster sports car and the lagging chase cam.</summary>
        static IEnumerator DriveShot(Camera cam, Vector3 lane, Vector3 along, Vector3 facing, float seconds,
            RenderTexture rt, Texture2D tex, System.Func<int> nextFrame)
        {
            var carT = new GameObject("Video Car").transform;
            carT.position = lane - along * 75f + Vector3.up * 0.03f;
            CarModel.Build(carT, CarType.Sports, Car.PaintAt(3), new Vector3(2f, 0.55f, 4.3f), out _, out _, out _, out _, out _, out _, 1);
            for (int w = 0; w < 20; w++) yield return null;
            int n = Mathf.RoundToInt(seconds * Fps);
            Vector3 eye = Vector3.zero, look = Vector3.zero;
            bool first = true;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)n;
                DriveCamera(lane, along, facing, t, out Vector3 carPos, out Vector3 wantEye, out Vector3 wantLook);
                carT.SetPositionAndRotation(carPos + Vector3.up * 0.03f, Quaternion.LookRotation(along));
                ChaseStep(wantEye, wantLook, ref eye, ref look, ref first, t);
                yield return null;
                Grab(cam, eye, look, rt, tex, nextFrame());
            }
            UnityEngine.Object.Destroy(carT.gameObject);
        }

        static void Grab(Camera cam, Vector3 eye, Vector3 look, RenderTexture rt, Texture2D tex, int index)
        {
            Vector3 oldPos = cam.transform.position;
            cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(look - eye));
            RenderTexture old = cam.targetTexture, oldActive = RenderTexture.active;
            float oldFog = RenderSettings.fogDensity;
            RenderSettings.fogDensity = oldFog * Weather.AltitudeFog(eye.y) / Weather.AltitudeFog(Mathf.Max(0.5f, oldPos.y));
            cam.targetTexture = rt;
            cam.Render();
            RenderSettings.fogDensity = oldFog;
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            tex.Apply();
            cam.targetTexture = old;
            RenderTexture.active = oldActive;
            File.WriteAllBytes(Path.Combine(FrameFolder, "f" + index.ToString("D4") + ".jpg"), tex.EncodeToJPG(88));
            FramesWritten++;
        }
    }
}
