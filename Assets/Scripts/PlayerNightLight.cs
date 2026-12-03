using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// The "character light" open-world games use at night (GTA V, San Andreas' PS2 lighting): a soft fill from the
    /// camera side and a cool rim from behind, small and local, so your own character always reads against a dark
    /// street. It fades in with the night and does nothing by day.
    /// </summary>
    public class PlayerNightLight : MonoBehaviour
    {
        public static PlayerNightLight Instance { get; private set; }
        public float fillIntensity = 1.7f, rimIntensity = 1.55f;   // 2.2/2.0 broke the dark-road 'shaded, not a white blob' step (0.687 > 0.65; 1.85 sat at 0.640): the light is at its ceiling, so the 00:00 rain-field contrast comes from a tighter reflection halo (PostFX), not from more light
        Light m_fill, m_rim;
        PlayerController m_player;
        float m_findAt, m_level;

        /// <summary>How strongly the character light is on, 0 by day to 1 at night.</summary>
        public float Level => m_level;

        void Awake()
        {
            Instance = this;
            m_fill = Make("Player Fill Light", new Color(1f, 0.93f, 0.84f), 4.6f);
            m_rim = Make("Player Rim Light", new Color(0.62f, 0.74f, 1f), 3.4f);
        }

        Light Make(string name, Color colour, float range)
        {
            var light = new GameObject(name).AddComponent<Light>();
            light.transform.SetParent(transform, false);
            light.type = LightType.Point;
            light.color = colour;
            light.range = range;
            light.shadows = LightShadows.None;
            light.renderMode = LightRenderMode.ForcePixel;
            light.enabled = false;
            return light;
        }

        void LateUpdate()
        {
            if (m_player == null && Time.unscaledTime >= m_findAt)
            {
                m_findAt = Time.unscaledTime + 1f;
                m_player = Object.FindFirstObjectByType<PlayerController>();
            }
            DayNight clock = DayNight.Instance;
            Camera cam = Camera.main;
            m_level = clock != null ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 0.85f, clock.Night01)) : 0f;
            // dark rain and storm days need it too (the sky is dim, the road is wet and black): up to 70% of the night level
            Weather w = Weather.Instance;
            if (w != null) m_level = Mathf.Max(m_level, 0.7f * Mathf.Max(w.RainAmount, w.StormAmount, 0.6f * w.Cloud));
            bool on = m_level > 0.01f && m_player != null && cam != null && m_player.gameObject.activeInHierarchy;
            m_fill.enabled = on; m_rim.enabled = on;
            if (!on) return;

            Vector3 chest = m_player.transform.position + Vector3.up * 1.15f;
            Vector3 toCam = cam.transform.position - chest; toCam.y = 0f;
            toCam = toCam.sqrMagnitude > 0.01f ? toCam.normalized : -m_player.transform.forward;
            Vector3 side = Vector3.Cross(Vector3.up, toCam);
            m_fill.transform.position = chest + toCam * 1.9f + side * 0.9f + Vector3.up * 0.45f;   // further off and wider: a softer, even wash with a lit side and a shaded side, not a hot spot on the chest
            m_rim.transform.position = chest - toCam * 1.1f - side * 0.3f + Vector3.up * 0.9f;
            // under a street lamp the lamp already lights the character: ease the fill off so it does not blow out to white
            float nearLamp = 1e9f;
            foreach (Vector3 q in StreetLights.Bulbs)
            {
                float dx = q.x - chest.x, dz = q.z - chest.z, d2 = dx * dx + dz * dz;
                if (d2 < nearLamp) nearLamp = d2;
            }
            float lampEase = Mathf.Lerp(0.45f, 1f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(3f, 14f, Mathf.Sqrt(nearLamp))));
            m_fill.intensity = fillIntensity * m_level * lampEase;
            m_rim.intensity = rimIntensity * m_level * lampEase;
        }
    }
}
