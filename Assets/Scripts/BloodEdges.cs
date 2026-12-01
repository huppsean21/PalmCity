using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// GTA V-style damage on screen: each hit the player takes sends blood in from the screen edges (more for a
    /// bigger hit), fading over a couple of seconds; badly hurt, a faint pulse stays at the edges until healed.
    /// Runs after the post effects on the main camera.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class BloodEdges : MonoBehaviour
    {
        public const float PerHealth = 1f / 35f, FadePerSecond = 0.45f, LowHealthShare = 0.3f;
        Material m_mat;
        float m_lastHealth = -1f, m_hit;
        /// <summary>How much blood is on screen now, 0..1 (tests).</summary>
        public float Amount { get; private set; }

        void Update()
        {
            PlayerController p = Game.Instance != null ? Game.Instance.Player : null;
            if (p == null) { Amount = 0f; return; }
            float h = p.health;
            if (m_lastHealth >= 0f && h < m_lastHealth - 0.01f) m_hit = Mathf.Min(1f, m_hit + (m_lastHealth - h) * PerHealth);
            if (h > m_lastHealth + 20f) m_hit = Mathf.Min(m_hit, 0.3f);   // healed or respawned: wipe most of it
            m_lastHealth = h;
            m_hit = Mathf.MoveTowards(m_hit, 0f, FadePerSecond * Time.deltaTime);
            float low = h > 0f && h < p.maxHealth * LowHealthShare ? 0.22f + 0.08f * Mathf.Sin(Time.time * 5f) : 0f;
            Amount = Mathf.Max(m_hit, low);
        }

        void OnRenderImage(RenderTexture src, RenderTexture dst)
        {
            if (Amount < 0.005f) { Graphics.Blit(src, dst); return; }
            if (m_mat == null)
            {
                Shader sh = Resources.Load<Shader>("Shaders/BloodEdges");
                if (sh == null || !sh.isSupported) { Graphics.Blit(src, dst); return; }
                m_mat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
            }
            m_mat.SetFloat("_Amount", Amount);
            Graphics.Blit(src, dst, m_mat);
        }
    }
}
