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
        public float saturation = 0.96f;
        public float contrast = 1.04f;
        /// <summary>How much of the San Andreas colour grade (a generated 32x32x32 LUT) is applied, 0..1.</summary>
        public float grade = 1f;
        /// <summary>Shimmer in the distance on hot days, 0..1 (set by the weather).</summary>
        public float heatHaze;
        public Texture2D Lut { get; private set; }
        public float vignette = 0.35f;
        /// <summary>Contact shadows: how far they reach (metres) and how dark they get.</summary>
        public bool ambientOcclusion = true;
        public float aoRadius = 0.65f;
        public float aoStrength = 1.4f;
        public float sharpen = 0.3f;
        public float grain = 0.012f;
        public bool AoRunning { get; private set; }
        /// <summary>How many frames have had contact shadows drawn into them (proof the effect really ran).</summary>
        public int AoFrames { get; private set; }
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
            Lut = BuildGradeLut();
            m_camera = GetComponent<Camera>();
            m_camera.allowHDR = true;
            m_camera.depthTextureMode |= DepthTextureMode.Depth;   // needed for contact shadows
#if UNITY_EDITOR
            string debug = System.IO.Path.Combine(Application.dataPath, "..", "DevLog", "ao.request");
            if (System.IO.File.Exists(debug)) { System.IO.File.Delete(debug); showOnlyAo = true; }
#endif
        }

        /// <summary>
        /// The colour grade, baked into a 32 x 32 x 32 lookup strip (1024 x 32): warm brown shadows, slightly
        /// yellowed highlights, a gentle S curve and softer colour, the late-afternoon smog look of San Andreas.
        /// </summary>
        public static Texture2D BuildGradeLut()
        {
            const int n = 32;
            var tex = new Texture2D(n * n, n, TextureFormat.RGBA32, false, true) { name = "Grade LUT", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, anisoLevel = 0 };
            var px = new Color[n * n * n];
            for (int b = 0; b < n; b++)
                for (int g = 0; g < n; g++)
                    for (int r = 0; r < n; r++)
                    {
                        var c = new Vector3(r / (n - 1f), g / (n - 1f), b / (n - 1f));
                        float l = 0.2126f * c.x + 0.7152f * c.y + 0.0722f * c.z;
                        // softer colour, greens and blues more than warm tones
                        float warm = Mathf.Clamp01((c.x - c.z) * 2f + 0.5f);
                        float keep = Mathf.Lerp(0.70f, 0.88f, warm);
                        c = new Vector3(l, l, l) + (c - new Vector3(l, l, l)) * keep;
                        // lift the shadows toward brown, push highlights a little yellow
                        float shadow = 1f - Mathf.Clamp01(l * 2.2f);
                        c += new Vector3(0.030f, 0.020f, 0.004f) * shadow;
                        c = Vector3.Scale(c, Vector3.Lerp(Vector3.one, new Vector3(1.03f, 1.0f, 0.90f), Mathf.Clamp01(l * 1.4f)));
                        // gentle S curve
                        c = new Vector3(S(c.x), S(c.y), S(c.z));
                        px[g * n * n + b * n + r] = new Color(Mathf.Clamp01(c.x), Mathf.Clamp01(c.y), Mathf.Clamp01(c.z), 1f);
                    }
            tex.SetPixels(px);
            tex.Apply(false);
            return tex;
        }

        static float S(float x)
        {
            x = Mathf.Clamp01(x);
            float s = x * x * (3f - 2f * x);
            return Mathf.Lerp(x, s, 0.25f);
        }

        public float sunFlare = 1f;
        /// <summary>Strength of the light shafts that fall between buildings when the sun is on screen (0 = off).</summary>
        public float godRays = 0.32f;
        /// <summary>Rain on the lens, 0 (none) to 1 (soaked): round drops that bend the picture. Weather sets it.</summary>
        public float lensDrops;
        /// <summary>The time-of-day and weather grade Weather sets each frame: gain tint and exposure, shadow lift and saturation.</summary>
        public Color moodGain = Color.white;
        /// <summary>Wet-street screen-space reflections (Weather sets this from how wet the roads are).</summary>
        public float wetReflections;
        /// <summary>Street height the reflections treat as the mirror plane.</summary>
        public float StreetLevel = 0.1f;
        /// <summary>When 0 or more, used instead of wetReflections (the smoke test compares on and off).</summary>
        public float wetReflectionsOverride = -1f;
        public bool WetSsrRan { get; private set; }
        public float moodExposure = 1f;
        public Color moodLift = Color.clear;
        public float moodSaturation = 1f;
        /// <summary>How much sun flare the last frame drew (0 = sun off screen, below the horizon or dim).</summary>
        public float LastSunFlare { get; private set; }

        // the sun's place on screen and how strong its glare is; the shader checks the depth buffer for occlusion
        void SetSun()
        {
            Light sun = RenderSettings.sun;
            float strength = 0f;
            Vector3 vp = Vector3.zero;
            if (sun != null && sun.enabled && sunFlare > 0f)
            {
                Vector3 toSun = -sun.transform.forward;
                vp = m_camera.WorldToViewportPoint(m_camera.transform.position + toSun * 1000f);
                float above = Mathf.Clamp01(toSun.y * 6f);                                     // fades as it sets
                float onScreen = vp.z > 0f ? Mathf.Clamp01(1.3f - 2.2f * Mathf.Max(Mathf.Abs(vp.x - 0.5f), Mathf.Abs(vp.y - 0.5f))) : 0f;
                strength = sunFlare * above * onScreen * Mathf.Clamp01(sun.intensity) * (1f - 0.8f * Mathf.Clamp01(RenderSettings.fogDensity * 300f));
            }
            LastSunFlare = strength;
            m_material.SetVector("_Sun", new Vector4(vp.x, vp.y, strength, m_camera.aspect));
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
            m_material.SetTexture("_LutTex", Lut);
            m_material.SetFloat("_Grade", grade);
            m_material.SetFloat("_HeatHaze", heatHaze);
            m_material.SetFloat("_Grain", grain);
            m_material.SetFloat("_GodRays", godRays);
            m_material.SetFloat("_LensDrops", lensDrops);
            m_material.SetVector("_MoodGain", new Vector4(moodGain.r, moodGain.g, moodGain.b, moodExposure));
            m_material.SetVector("_MoodLift", new Vector4(moodLift.r, moodLift.g, moodLift.b, moodSaturation));
            SetSun();

            {
                Matrix4x4 pm = m_camera.projectionMatrix;
                m_material.SetVector("_ProjInfo", new Vector4(1f / pm.m00, 1f / pm.m11, 0f, 0f));
            }
            // wet streets mirror the city: screen-space reflections on the ground, before the glow and the grade
            RenderTexture wet = null;
            float wetAmount = wetReflectionsOverride >= 0f ? wetReflectionsOverride : wetReflections;
            WetSsrRan = false;
            if (wetAmount > 0.02f)
            {
                Vector3 up = m_camera.worldToCameraMatrix.MultiplyVector(Vector3.up);
                m_material.SetVector("_UpView", new Vector4(up.x, up.y, -up.z, 0f));
                m_material.SetMatrix("_CamToWorld", m_camera.cameraToWorldMatrix);
                m_material.SetVector("_WetSSR", new Vector4(wetAmount, m_camera.transform.position.y - StreetLevel, Time.time, 0f));
                wet = RenderTexture.GetTemporary(source.width, source.height, 0, source.format);
                Graphics.Blit(source, wet, m_material, 5);
                source = wet;
                WetSsrRan = true;
            }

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
                AoFrames++;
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
            if (wet != null)
                RenderTexture.ReleaseTemporary(wet);

            for (int i = 0; i < Levels; i++)
            {
                RenderTexture.ReleaseTemporary(m_chain[i]);
                m_chain[i] = null;
            }
        }
    }
}
