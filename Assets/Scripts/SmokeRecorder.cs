using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace PalmCity
{
    /// <summary>
    /// Development video capture: renders the main camera after everything else has moved this frame and writes a
    /// numbered JPEG, with game time locked to the capture rate so the footage plays at real speed whatever the
    /// machine manages. Turned on by the smoke test's "video" run; frames go to DevLog/video.
    /// </summary>
    [DefaultExecutionOrder(10000)]
    public class SmokeRecorder : MonoBehaviour
    {
        public int width = 960, height = 540, fps = 30;
        /// <summary>Folder under DevLog the frames go to (a reel can record several clips, one folder each).</summary>
        public string folder = "video";
        /// <summary>True: do NOT lock game time (no Time.captureFramerate). Every rendered frame is read back asynchronously as raw RGBA
        /// (f00000.rgba...) with its real timestamp in times.txt (frame index, seconds since Begin, game frame ms), so the clip plays
        /// at the speed the machine really ran and a hitch is visible. Overhead: one extra render of the camera per frame.</summary>
        public bool realTime;
        public int Frames { get; private set; }
        public bool Recording { get; private set; }
        /// <summary>Milliseconds the last capture (render, read-back, JPEG) took: recording overhead, not game cost.</summary>
        public float LastCaptureMs { get; private set; }
        /// <summary>Real-time mode: mean and worst main-thread cost of a capture (render + request) in ms, for the report.</summary>
        public float MeanCaptureMs => m_capCount > 0 ? m_capSum / m_capCount : 0f;
        public float MaxCaptureMs { get; private set; }
        float m_capSum; int m_capCount;
        readonly System.Diagnostics.Stopwatch m_watch = new System.Diagnostics.Stopwatch();
        string m_dir;
        RenderTexture m_rt;
        Texture2D m_tex;
        double m_t0;
        Camera m_cam; RenderTexture m_camWas; SmokeRtTap m_tap;
        readonly System.Text.StringBuilder m_times = new System.Text.StringBuilder();

        public void Begin()
        {
            m_dir = Path.Combine(Application.dataPath, "..", "DevLog", folder);
            Directory.CreateDirectory(m_dir);
            foreach (string f in Directory.GetFiles(m_dir, "f*.jpg")) File.Delete(f);
            if (m_rt != null) m_rt.Release();
            // real time: no MSAA (an async read-back of an unresolved multisampled target comes back as torn blocks)
            m_rt = new RenderTexture(width, height, 24) { antiAliasing = realTime ? 1 : 2 };
            m_tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            if (realTime)
            {
                foreach (string f in Directory.GetFiles(m_dir, "f*.rgba")) File.Delete(f);
                m_times.Clear(); m_capSum = 0f; m_capCount = 0; MaxCaptureMs = 0f;
                m_t0 = Time.realtimeSinceStartupAsDouble;
                // the game's own camera draws into the target (one render per frame, not a second one for the recording)
                m_cam = Camera.main;
                if (m_cam != null)
                {
                    m_camWas = m_cam.targetTexture;
                    m_cam.targetTexture = m_rt;
                    m_tap = m_cam.gameObject.AddComponent<SmokeRtTap>();
                    m_tap.recorder = this;
                }
            }
            else Time.captureFramerate = fps;
            Frames = 0;
            Recording = true;
        }

        public void End()
        {
            Recording = false;
            if (realTime)
            {
                if (m_tap != null) Destroy(m_tap);
                if (m_cam != null) m_cam.targetTexture = m_camWas;
                m_tap = null; m_cam = null;
                AsyncGPUReadback.WaitAllRequests();
                File.WriteAllText(Path.Combine(m_dir, "times.txt"), $"# {width}x{height} rgba; frame, real seconds since start, game frame ms\n" + m_times);
            }
            else Time.captureFramerate = 0;
        }

        /// <summary>Real-time mode, called after the game camera has drawn this frame into the target: stamps and reads it back.</summary>
        public void Tap()
        {
            if (!Recording || !realTime) return;
            m_watch.Restart();
            int idx = Frames++;
            m_times.Append(idx).Append(' ').Append((Time.realtimeSinceStartupAsDouble - m_t0).ToString("F4")).Append(' ').Append((Time.unscaledDeltaTime * 1000f).ToString("F2")).Append('\n');
            string path = Path.Combine(m_dir, $"f{idx:D5}.rgba");
            AsyncGPUReadback.Request(m_rt, 0, TextureFormat.RGBA32, req =>
            {
                if (req.hasError) { Debug.Log($"SMOKE INFO: rt readback error frame {idx}"); return; }
                File.WriteAllBytes(path, req.GetData<byte>().ToArray());
            });
            LastCaptureMs = (float)m_watch.Elapsed.TotalMilliseconds;
            m_capSum += LastCaptureMs; m_capCount++; MaxCaptureMs = Mathf.Max(MaxCaptureMs, LastCaptureMs);
        }

        void LateUpdate()
        {
            if (!Recording) return;
            if (realTime) return;   // real time: the camera draws into the target itself and SmokeRtTap calls Tap() after the draw
            Camera cam = Camera.main;
            if (cam == null) return;
            m_watch.Restart();
            RenderTexture was = cam.targetTexture;
            cam.targetTexture = m_rt;
            cam.Render();
            cam.targetTexture = was;
            RenderTexture.active = m_rt;
            m_tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            m_tex.Apply();
            RenderTexture.active = null;
            File.WriteAllBytes(Path.Combine(m_dir, $"f{Frames:D5}.jpg"), m_tex.EncodeToJPG(88));
            Frames++;
            LastCaptureMs = (float)m_watch.Elapsed.TotalMilliseconds;
        }
    }
}
