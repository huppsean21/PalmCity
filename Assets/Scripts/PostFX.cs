using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// Whole-picture finishing effects on the camera: bloom, film-style tone mapping, colour
    /// and contrast, and a soft vignette. Switches itself off if the shader is unavailable.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class PostFX : MonoBehaviour
    {
        public static PostFX Instance { get; private set; }

        public float threshold = 1.05f;
        public float intensity = 0.55f;
        public float exposure = 1.30f;
        public float saturation = 1.04f;
        public float contrast = 1.02f;
        public float vignette = 0.35f;
        /// <summary>Contact shadows: how far they reach (metres) and how dark they get.</summary>
        public bool ambientOcclusion = true;
        public float aoRadius = 0.65f;
        public float aoStrength = 1.15f;
        public float sharpen = 0.3f;
        public float grain = 0.012f;
        public bool AoRunning { get; private set; }
        /// <summary>Development view: draw only the contact shadows.</summary>
        public bool showOnlyAo;

        const int Levels = 5;
        Material m_material;
        Camera m_camera;
        readonly RenderTexture[] m_chain = new RenderTexture[Levels];

        public bool Active => enabled && m_material != null;

        void Awake()
        {
            Instance = this;

            Shader shader = Resources.Load<Shader>("Shaders/PostFX");
            if (shader == null || !shader.isSupported)
            {
                Debug.LogWarning("Post-processing shader unavailable; effects are off");
                enabled = false;
                return;
            }

            m_material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            m_camera = GetComponent<Camera>();
            m_camera.allowHDR = true;
            m_camera.depthTextureMode |= DepthTextureMode.Depth;   // needed for contact shadows
#if UNITY_EDITOR
            string debug = System.IO.Path.Combine(Application.dataPath, "..", "DevLog", "ao.request");
            if (System.IO.File.Exists(debug)) { System.IO.File.Delete(debug); showOnlyAo = true; }
#endif
        }

        void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
            if (m_material == null)
            {
                Graphics.Blit(source, destination);
                return;
            }

            m_material.SetFloat("_Threshold", threshold);
            m_material.SetFloat("_Intensity", intensity);
            m_material.SetFloat("_Exposure", exposure);
            m_material.SetFloat("_Saturation", saturation);
            m_material.SetFloat("_Contrast", contrast);
            m_material.SetFloat("_Vignette", vignette);

            m_material.SetFloat("_Sharpen", sharpen);
            m_material.SetFloat("_Grain", grain);

            // contact shadows at half size, softened, then multiplied into the picture
            RenderTexture ao = null;
            // not under water: there the depth-based shading read the water's underside, seen almost edge-on just above
            // the lens, as a corner and drew a dark band across the top of the picture (and the fog hides contact shadows anyway)
            float? sea = Water.Surface(transform.position);
            bool underwater = sea.HasValue && transform.position.y < sea.Value - 0.03f;
            AoRunning = ambientOcclusion && !underwater && SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.Depth);
            if (AoRunning)
            {
                Matrix4x4 p = m_camera.projectionMatrix;
                m_material.SetVector("_ProjInfo", new Vector4(1f / p.m00, 1f / p.m11, 0f, 0f));
                m_material.SetFloat("_AoRadius", aoRadius);
                m_material.SetFloat("_AoStrength", aoStrength);
                ao = RenderTexture.GetTemporary(source.width / 2, source.height / 2, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
                RenderTexture soft = RenderTexture.GetTemporary(ao.width, ao.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
                ao.filterMode = soft.filterMode = FilterMode.Bilinear;
                Graphics.Blit(source, ao, m_material, 4);
                Graphics.Blit(ao, soft, m_material, 1);
                Graphics.Blit(soft, ao, m_material, 1);
                RenderTexture.ReleaseTemporary(soft);
                m_material.SetTexture("_AoTex", ao);
            }
            m_material.SetFloat("_AoOn", AoRunning ? (showOnlyAo ? 2f : 1f) : 0f);

            // bright areas are shrunk step by step, then added back up, which spreads them into a glow
            int w = source.width / 2, h = source.height / 2;
            for (int i = 0; i < Levels; i++)
            {
                m_chain[i] = RenderTexture.GetTemporary(Mathf.Max(2, w), Mathf.Max(2, h), 0, source.format);
                m_chain[i].filterMode = FilterMode.Bilinear;
                Graphics.Blit(i == 0 ? source : m_chain[i - 1], m_chain[i], m_material, i == 0 ? 0 : 1);
                w /= 2; h /= 2;
            }

            for (int i = Levels - 2; i >= 0; i--)
                Graphics.Blit(m_chain[i + 1], m_chain[i], m_material, 2);

            m_material.SetTexture("_BloomTex", m_chain[0]);
            Graphics.Blit(source, destination, m_material, 3);
            if (ao != null)
                RenderTexture.ReleaseTemporary(ao);

            for (int i = 0; i < Levels; i++)
            {
                RenderTexture.ReleaseTemporary(m_chain[i]);
                m_chain[i] = null;
            }
        }
    }
}
