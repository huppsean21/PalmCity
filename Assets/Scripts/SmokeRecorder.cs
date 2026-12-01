using System.IO;
using UnityEngine;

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
        public int Frames { get; private set; }
        public bool Recording { get; private set; }
        /// <summary>Milliseconds the last capture (render, read-back, JPEG) took: recording overhead, not game cost.</summary>
        public float LastCaptureMs { get; private set; }
        readonly System.Diagnostics.Stopwatch m_watch = new System.Diagnostics.Stopwatch();
        string m_dir;
        RenderTexture m_rt;
        Texture2D m_tex;

        public void Begin()
        {
            m_dir = Path.Combine(Application.dataPath, "..", "DevLog", folder);
            Directory.CreateDirectory(m_dir);
            foreach (string f in Directory.GetFiles(m_dir, "f*.jpg")) File.Delete(f);
            if (m_rt != null) m_rt.Release();
            m_rt = new RenderTexture(width, height, 24) { antiAliasing = 2 };
            m_tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            Time.captureFramerate = fps;
            Frames = 0;
            Recording = true;
        }

        public void End()
        {
            Recording = false;
            Time.captureFramerate = 0;
        }

        void LateUpdate()
        {
            if (!Recording) return;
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
