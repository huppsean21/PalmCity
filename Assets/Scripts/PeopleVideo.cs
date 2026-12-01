using System.Collections;
using System.IO;
using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// Raw in-game footage for Michael: a third-person chase down a busy street, then a slow
    /// orbit of walking peds. Triggered by DevLog/people_video.request (deleted once consumed).
    /// Writes JPEG frames; a later ffmpeg/avconvert pass makes an iPhone-playable H.264 MP4.
    /// Honest footage of whatever meshes are in the build — including an MPFB body only if imported.
    /// </summary>
    public static class PeopleVideo
    {
        public const int Width = 1280;
        public const int Height = 720;
        public const int Fps = 30;
        public const float ChaseSeconds = 22f;
        public const float OrbitSeconds = 12f;

        public static string RequestPath => Path.Combine(Application.dataPath, "..", "DevLog", "people_video.request");
        public static string FrameFolder => Path.Combine(Application.dataPath, "..", "DevLog", "shots", "people", "video", "frames");
        public static int FramesWritten { get; private set; }
        public static string LastNote { get; private set; } = "";

        public static bool ConsumeRequest()
        {
#if UNITY_EDITOR
            if (File.Exists(RequestPath))
            {
                File.Delete(RequestPath);
                return true;
            }
#endif
            return false;
        }

        public static IEnumerator Record(Game game, PlayerController player)
        {
            FramesWritten = 0;
            LastNote = "";
            if (game == null || player == null || Camera.main == null)
            {
                LastNote = "no game/player/camera";
                yield break;
            }

            if (Directory.Exists(FrameFolder))
                Directory.Delete(FrameFolder, true);
            Directory.CreateDirectory(FrameFolder);
            Debug.Log("PEOPLE VIDEO start dir=" + FrameFolder);

            // Batchmode play does not fire WaitForEndOfFrame; also don't stall if timeScale was left at 0.
            Time.timeScale = 1f;
            Time.captureFramerate = Fps;
            AudioListener.volume = 1f;
            game.Clock.SetHour(14f);

            // A midtown sidewalk near spawn, where peds actually walk.
            Vector3 spawn = game.City != null ? game.City.PlayerSpawn : player.transform.position;
            Vector3 street = spawn + new Vector3(8f, 0f, 0f);
            player.Teleport(new Vector3(street.x, 0.3f, street.z), Quaternion.Euler(0f, 0f, 0f));
            if (game.Rig != null)
            {
                game.Rig.yaw = 0f;
                game.Rig.pitch = 12f;
                game.Rig.fixedDistance = 0f;
            }
            GameInput.overrideEnabled = true;
            GameInput.overrideMove = Vector2.zero;
            GameInput.overrideSprint = false;
            yield return new WaitForSecondsRealtime(1.0f);

            int chase = Mathf.RoundToInt(ChaseSeconds * Fps);
            int orbit = Mathf.RoundToInt(OrbitSeconds * Fps);
            var rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 2 };
            var tex = new Texture2D(Width, Height, TextureFormat.RGB24, false);

            // --- chase: walk, run, turn, walk ---
            for (int i = 0; i < chase; i++)
            {
                float t = i / (float)Fps;
                if (t < 6f)
                {
                    GameInput.overrideMove = new Vector2(0f, 1f);
                    GameInput.overrideSprint = false;
                }
                else if (t < 14f)
                {
                    GameInput.overrideMove = new Vector2(0f, 1f);
                    GameInput.overrideSprint = true;
                }
                else if (t < 18f)
                {
                    GameInput.overrideMove = new Vector2(0f, 1f);
                    GameInput.overrideSprint = false;
                    if (game.Rig != null)
                        game.Rig.yaw = Mathf.Lerp(0f, 90f, (t - 14f) / 4f);
                }
                else
                {
                    GameInput.overrideMove = new Vector2(0f, 1f);
                    GameInput.overrideSprint = false;
                }
                yield return null;
                Grab(Camera.main, rt, tex, i);
            }

            GameInput.overrideMove = Vector2.zero;
            GameInput.overrideSprint = false;

            // --- orbit 2-3 walking peds ---
            Pedestrian a = null, b = null, c = null;
            if (Pedestrians.Instance != null)
            {
                foreach (Pedestrian p in Pedestrians.Instance.All)
                {
                    if (p == null || p.Dead) continue;
                    if (a == null) a = p;
                    else if (b == null) b = p;
                    else if (c == null) { c = p; break; }
                }
            }
            Vector3 focus = player.transform.position + player.transform.forward * 4f + Vector3.up * 1.1f;
            int found = 0;
            if (a != null) { focus = a.transform.position; found++; }
            if (b != null) { focus = (focus + b.transform.position) * 0.5f; found++; }
            if (c != null) { focus = (focus * 2f + c.transform.position) / 3f; found++; }
            focus.y += 1.0f;
            LastNote = "orbit_peds=" + found + " (MPFB imported only if the mesh is in this build)";

            // Park the player so they don't walk through the orbit
            if (a != null)
                player.Teleport(a.transform.position + new Vector3(6f, 0.3f, 0f), Quaternion.identity);

            float radius = 4.6f;
            // Freeze the follow rig so LateUpdate does not yank the camera back to the player.
            if (game.Rig != null)
                game.Rig.enabled = false;
            for (int i = 0; i < orbit; i++)
            {
                float t = i / (float)orbit;
                float ang = t * 360f;
                if (a != null && b != null)
                {
                    Vector3 mid = (a.transform.position + b.transform.position) * 0.5f;
                    if (c != null) mid = (mid * 2f + c.transform.position) / 3f;
                    mid.y += 1.0f;
                    focus = mid;
                }
                else if (a != null)
                    focus = a.transform.position + Vector3.up * 1.1f;
                Vector3 pos = focus + new Vector3(Mathf.Sin(ang * Mathf.Deg2Rad) * radius, 1.35f, Mathf.Cos(ang * Mathf.Deg2Rad) * radius);
                yield return null;
                Camera cam = Camera.main;
                if (cam != null)
                {
                    cam.transform.position = pos;
                    cam.transform.LookAt(focus);
                }
                Grab(Camera.main, rt, tex, chase + i);
            }
            if (game.Rig != null)
                game.Rig.enabled = true;

            if (game.Rig != null)
                game.Rig.fixedDistance = 0f;
            Object.Destroy(rt);
            Object.Destroy(tex);
            Time.captureFramerate = 0;
            Debug.Log("PEOPLE VIDEO frames=" + FramesWritten + " dir=" + FrameFolder + " " + LastNote);
        }

        static void Grab(Camera cam, RenderTexture rt, Texture2D tex, int index)
        {
            if (cam == null) return;
            RenderTexture old = cam.targetTexture, oldActive = RenderTexture.active;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            tex.Apply();
            cam.targetTexture = old;
            RenderTexture.active = oldActive;
            string path = Path.Combine(FrameFolder, "f" + index.ToString("D4") + ".jpg");
            File.WriteAllBytes(path, tex.EncodeToJPG(78));
            FramesWritten++;
        }
    }
}
