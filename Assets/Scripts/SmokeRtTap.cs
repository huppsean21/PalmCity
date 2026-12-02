using UnityEngine;

namespace PalmCity
{
    /// <summary>On the main camera while the real-time recorder runs: after the camera has drawn the game's own frame into the
    /// recorder's target, hands that frame over for read-back (no second render, so the game runs at its own pace).</summary>
    public class SmokeRtTap : MonoBehaviour
    {
        public SmokeRecorder recorder;
        void OnPostRender() { if (recorder != null) recorder.Tap(); }
    }
}
