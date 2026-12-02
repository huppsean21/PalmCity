using UnityEngine;

namespace PalmCity
{
    public enum WeatherKind { Clear, Cloudy, Rain, Fog, HeatHaze, Storm }

    /// <summary>
    /// Dynamic weather that cycles on its own: clear, cloudy, rain, fog, heat haze and thunderstorms.
    /// Runs after the clock each frame and adjusts its sun, haze and sky; wets the roads; drives cheap
    /// camera-following rain, lightning flashes and thunder.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public class Weather : MonoBehaviour
    {
        public static Weather Instance { get; private set; }

        public WeatherKind Current { get; private set; } = WeatherKind.Clear;
        public bool autoCycle = true;
        /// <summary>Seconds between changes when cycling on its own.</summary>
        public Vector2 holdSeconds = new Vector2(150f, 330f);
        /// <summary>How quickly the sky moves toward the new weather (per second).</summary>
        public float changeRate = 0.06f;
        /// <summary>Normal smog haze density (exponential squared fog).</summary>
        public float baseFog = 0.001f;

        /// <summary>Haze thins with height: the ground-level murk stays, but from a plane or a rooftop the far city
        /// and the mountains stay readable instead of washing out (fog density is scaled by this).</summary>
        /// <summary>How far you can see (m) through the current exponential-squared fog until 5% of the scene shows (ATM-05).</summary>
        public static float ViewRange() => RenderSettings.fogDensity > 1e-5f ? 1.73f / RenderSettings.fogDensity : 99999f;

        public static float AltitudeFog(float y) => Mathf.Lerp(1f, 0.3f, Mathf.InverseLerp(15f, 250f, y));

        // smoothed state, 0..1
        public float Cloud { get; private set; }
        public float RainAmount { get; private set; }
        public float FogAmount { get; private set; }
        public float Haze { get; private set; }
        public float StormAmount { get; private set; }
        public float Wetness { get; private set; }
        /// <summary>How strongly raindrops bead on car paint and glass right now (0 dry, 1 soaked).</summary>
        public float BeadLevel { get; private set; }
        /// <summary>The grade Weather last set on the post effects (exposure and saturation multipliers).</summary>
        public float MoodExposure { get; private set; } = 1f;
        public float MoodSaturation { get; private set; } = 1f;
        public float Flash { get; private set; }
        /// <summary>The live reflection probe that makes wet roads and cars mirror the street (null until it first rains).</summary>
        public ReflectionProbe WetProbe { get; private set; }
        public int WetProbeRenders { get; private set; }
        float m_nextProbe;
        /// <summary>Sun intensity after this frame's weather (read in LateUpdate order).</summary>
        public float SunAfterWeather { get; private set; }
        float m_skyExposure = -1f;
        Material m_sky;
        public int LightningStrikes { get; private set; }
        public int RainParticles => (m_rain != null ? m_rain.particleCount : 0) + (m_sheets != null ? m_sheets.particleCount : 0);
        /// <summary>When set, rain falls around this instead of the main camera (pictures from fixed spots).</summary>
        public Transform rainAnchor;

        ParticleSystem m_rain, m_sheets;
        AudioSource m_rainLoop, m_thunderSource;
        AudioClip m_thunder;
        float m_nextChange, m_nextStrike, m_thunderAt = -1f, m_flashStart = -10f;
        System.Random m_rng = new System.Random(1986);

        /// <summary>
        /// Wet streets mirror the city like the benchmark: while the roads are wet a low-res realtime reflection
        /// probe follows the camera and re-renders a face at a time, so glossy wet asphalt and car paint pick up the
        /// buildings, lit windows, signs and sky around them instead of only the static skybox.
        /// </summary>
        void UpdateWetReflections()
        {
            bool want = Wetness > 0.05f;
            if (want && WetProbe == null)
            {
                var go = new GameObject("WetReflections");
                go.transform.SetParent(transform, false);
                var probe = go.AddComponent<ReflectionProbe>();
                probe.mode = UnityEngine.Rendering.ReflectionProbeMode.Realtime;
                probe.refreshMode = UnityEngine.Rendering.ReflectionProbeRefreshMode.ViaScripting;
                probe.timeSlicingMode = UnityEngine.Rendering.ReflectionProbeTimeSlicingMode.NoTimeSlicing;
                probe.resolution = 128;
                probe.size = new Vector3(3000f, 3000f, 3000f);
                probe.importance = 10;
                probe.farClipPlane = 700f;
                probe.shadowDistance = 0f;
                probe.hdr = true;
                probe.boxProjection = false;
                WetProbe = probe;
            }
            if (WetProbe == null) return;
            WetProbe.enabled = want;
            // (the clock raises RenderSettings.reflectionIntensity with Wetness, so it holds all frame)
            if (!want) return;
            Camera cam = Camera.main;
            if (cam != null)
                WetProbe.transform.position = cam.transform.position + Vector3.up * 0.5f;
            WetProbe.intensity = Mathf.Lerp(0.6f, 1.25f, Wetness);
            if (Time.unscaledTime >= m_nextProbe)
            {
                m_nextProbe = Time.unscaledTime + 0.2f;
                WetProbe.RenderProbe();
                WetProbeRenders++;
            }
        }

        void Awake()
        {
            Instance = this;
            m_nextChange = Time.time + 90f;
            BuildRain();
            BuildSounds();
        }

        /// <summary>Changes the weather; instant skips the slow blend (used by tests and saves).</summary>
        public void Set(WeatherKind kind, bool instant = false)
        {
            Current = kind;
            m_nextChange = Time.time + Mathf.Lerp(holdSeconds.x, holdSeconds.y, (float)m_rng.NextDouble());
            m_nextStrike = Time.time + 1.5f;
            if (instant)
            {
                Targets(kind, out float c, out float r, out float f, out float h, out float s);
                Cloud = c; RainAmount = r; FogAmount = f; Haze = h; StormAmount = s;
                Wetness = r > 0f ? 1f : 0f;
            }
        }

        /// <summary>Makes a lightning strike now (tests, and the storm itself).</summary>
        public void Strike()
        {
            m_flashStart = Time.time;
            LightningStrikes++;
            m_thunderAt = Time.time + 0.4f + 2.2f * (float)m_rng.NextDouble();
        }

        static void Targets(WeatherKind k, out float cloud, out float rain, out float fog, out float haze, out float storm)
        {
            cloud = rain = fog = haze = storm = 0f;
            switch (k)
            {
                case WeatherKind.Cloudy: cloud = 0.75f; break;
                case WeatherKind.Rain: cloud = 0.95f; rain = 0.7f; break;
                case WeatherKind.Fog: cloud = 0.6f; fog = 1f; break;
                case WeatherKind.HeatHaze: haze = 1f; break;
                case WeatherKind.Storm: cloud = 1f; rain = 1f; storm = 1f; break;
            }
        }

        void Update()
        {
            if (autoCycle && Time.time >= m_nextChange && !SmokeTest.IsRequested)
            {
                // clear and hazy days are the most common, storms the rarest
                int r = m_rng.Next(100);
                Set(r < 34 ? WeatherKind.Clear : r < 52 ? WeatherKind.Cloudy : r < 66 ? WeatherKind.HeatHaze
                    : r < 80 ? WeatherKind.Rain : r < 90 ? WeatherKind.Fog : WeatherKind.Storm);
            }

            Targets(Current, out float tc, out float tr, out float tf, out float th, out float ts);
            float step = changeRate * Time.deltaTime;
            Cloud = Mathf.MoveTowards(Cloud, tc, step);
            RainAmount = Mathf.MoveTowards(RainAmount, tr, step * 1.5f);
            FogAmount = Mathf.MoveTowards(FogAmount, tf, step);
            Haze = Mathf.MoveTowards(Haze, th, step);
            StormAmount = Mathf.MoveTowards(StormAmount, ts, step);
            // roads soak up quickly and dry slowly
            Wetness = RainAmount > 0.05f ? Mathf.MoveTowards(Wetness, 1f, Time.deltaTime / 20f) : Mathf.MoveTowards(Wetness, 0f, Time.deltaTime / 90f);

            if (StormAmount > 0.5f && Time.time >= m_nextStrike)
            {
                Strike();
                m_nextStrike = Time.time + 5f + 10f * (float)m_rng.NextDouble();
            }
            if (m_thunderAt > 0f && Time.time >= m_thunderAt)
            {
                m_thunderAt = -1f;
                if (m_thunderSource != null && m_thunder != null)
                {
                    m_thunderSource.pitch = 0.8f + 0.4f * (float)m_rng.NextDouble();
                    m_thunderSource.PlayOneShot(m_thunder, 0.9f);
                }
            }

            // a flash flickers twice over a quarter of a second
            float t = Time.time - m_flashStart;
            Flash = t < 0f || t > 0.35f ? 0f : (t < 0.06f ? 1f : t < 0.12f ? 0.25f : t < 0.18f ? 0.8f : Mathf.Lerp(0.8f, 0f, (t - 0.18f) / 0.17f));
        }

        void LateUpdate()
        {
            DayNight clock = DayNight.Instance;
            Light sun = clock != null ? clock.sun : RenderSettings.sun;
            float night = clock != null ? clock.Night01 : 0f;

            if (sun != null)
            {
                sun.intensity *= 1f - 0.78f * Cloud;
                sun.shadowStrength = Mathf.Lerp(0.85f, 0.25f, Cloud);
                if (Flash > 0f)
                {
                    sun.intensity += Flash * 2.2f;
                    sun.color = Color.Lerp(sun.color, new Color(0.78f, 0.84f, 1f), Flash);
                }
                SunAfterWeather = sun.intensity;
            }

            // haze: smog by default, grey under cloud and rain, thick in fog, a hot pale shimmer on haze days
            Color fog = RenderSettings.fogColor;
            Color dayGrey = Color.Lerp(new Color(0.56f, 0.58f, 0.60f), new Color(0.40f, 0.42f, 0.45f), RainAmount);
            dayGrey = Color.Lerp(dayGrey, new Color(0.24f, 0.25f, 0.28f), StormAmount);                    // storms close in dark
            Color grey = Color.Lerp(dayGrey, new Color(0.04f, 0.045f, 0.06f), night);
            fog = Color.Lerp(fog, grey, Mathf.Max(Cloud * 0.7f, FogAmount));
            fog = Color.Lerp(fog, new Color(0.86f, 0.80f, 0.66f), Haze * 0.5f * (1f - night));
            RenderSettings.fogColor = fog + new Color(0.5f, 0.55f, 0.65f) * (Flash * 0.4f);
            Camera eye = Camera.main;
            RenderSettings.fogDensity = baseFog * (1f + 0.8f * Cloud + 1.6f * RainAmount + 15f * FogAmount + 0.5f * Haze)
                * AltitudeFog(eye != null ? eye.transform.position.y : 0f);
            RenderSettings.ambientIntensity *= (1f - 0.25f * Cloud) * (1f - 0.2f * RainAmount - 0.25f * StormAmount);
            RenderSettings.ambientIntensity += Flash * 1.5f;

            Material sky = RenderSettings.skybox;
            if (sky != null && sky.HasProperty("_Cloud"))
            {
                sky.SetFloat("_Cloud", Mathf.Max(Cloud, FogAmount));
                if (sky.HasProperty("_Exposure"))
                {
                    // the photo sky's exposure is set once when it is built, so scale from that, never compound
                    if (m_skyExposure < 0f || m_sky != sky) { m_sky = sky; m_skyExposure = sky.GetFloat("_Exposure"); }
                    sky.SetFloat("_Exposure", m_skyExposure * (1f - 0.40f * RainAmount - 0.30f * StormAmount));
                }
                sky.SetFloat("_Flash", Flash);
                sky.SetFloat("_HazeAmount", 0.35f + 0.5f * FogAmount + 0.25f * Haze);
                sky.SetColor("_HorizonHaze", RenderSettings.fogColor);
            }

            foreach (var (mat, smooth, color) in Prims.WetMaterials)
            {
                if (mat == null) continue;
                mat.SetFloat("_Glossiness", Mathf.Lerp(smooth, 0.9f, Wetness));
                mat.color = color * Mathf.Lerp(1f, 0.62f, Wetness);
            }

            UpdateWetReflections();

            // rain beads on car paint and glass: they build up while it rains, slide slowly down, and dry off after
            float beads = Mathf.Clamp01(Wetness * 1.2f) * Mathf.Lerp(0.55f, 1f, RainAmount);
            BeadLevel = beads;
            bool beadOn = beads > 0.02f;
            float slide = Time.time * 0.012f;
            foreach (Material mat in Prims.BeadMaterials)
            {
                if (mat == null) continue;
                if (beadOn != mat.IsKeywordEnabled("_DETAIL_MULX2"))
                {
                    if (beadOn) mat.EnableKeyword("_DETAIL_MULX2"); else mat.DisableKeyword("_DETAIL_MULX2");
                }
                if (!beadOn) continue;
                mat.SetFloat("_DetailNormalMapScale", beads * 1.1f);
                mat.SetTextureOffset("_DetailAlbedoMap", new Vector2(0f, slide));
            }

            PostFX fx = PostFX.Instance;
            if (fx != null)
            {
                fx.heatHaze = Haze * (1f - night);
                fx.wetReflections = Mathf.Clamp01(Wetness * 1.1f);
                fx.lensDrops = Mathf.Clamp01(RainAmount * 0.5f + StormAmount * 0.25f);   // a few drops on the lens in rain, more in storms
                // the mood grade, as in the benchmark: warm clear days, golden dusk with cool shadows, dark blue nights where
                // only the lamps and windows glow, and grey, desaturated, darker storms
                float dusk = clock != null ? clock.Dusk01 : 0f;
                float wet = Mathf.Max(RainAmount, StormAmount);
                Color gain = new Color(1.03f, 1.0f, 0.95f);
                // strong amber: noon is already a little warm from the LUT (r/b ~ 1.16), and a downtown street at
                // sunset is mostly in shadow, so a mild gain never beats noon by the 0.25 the check requires
                gain = Color.Lerp(gain, new Color(1.48f, 0.92f, 0.48f), dusk);
                gain = Color.Lerp(gain, new Color(0.72f, 0.84f, 1.10f), night);
                gain = Color.Lerp(gain, new Color(0.86f, 0.91f, 0.97f), wet * (1f - night * 0.5f));
                Color lift = new Color(0f, 0.004f, 0.012f);
                lift = Color.Lerp(lift, new Color(0.05f, 0.018f, 0f), dusk);   // amber shadows at golden hour (blue lift cancelled the warmth)
                lift = Color.Lerp(lift, new Color(0f, 0.012f, 0.035f), night);
                fx.moodGain = gain;
                fx.moodLift = lift;
                fx.moodExposure = Mathf.Lerp(1f, 0.62f, night) * Mathf.Lerp(1f, 0.82f, wet) * Mathf.Lerp(1f, 0.92f, FogAmount);
                fx.moodSaturation = Mathf.Lerp(1.02f, 0.78f, night) * Mathf.Lerp(1f, 0.55f, wet) * Mathf.Lerp(1f, 1.08f, dusk * (1f - wet));
                MoodExposure = fx.moodExposure;
                MoodSaturation = fx.moodSaturation;
            }

            // rain follows the camera: a box of falling streaks just above it
            Camera cam = Camera.main;
            if (m_rain != null)
            {
                Transform anchor = rainAnchor != null ? rainAnchor : (cam != null ? cam.transform : null);
                if (anchor != null)
                    m_rain.transform.position = anchor.position + Vector3.up * 12f + anchor.forward * 8f;
                var emission = m_rain.emission;
                emission.rateOverTime = 5200f * RainAmount;
                if (m_sheets != null && anchor != null)
                {
                    m_sheets.transform.position = anchor.position + Vector3.up * 24f + anchor.forward * 30f;
                    var se = m_sheets.emission;
                    se.rateOverTime = 1800f * RainAmount;
                }
            }
            if (m_rainLoop != null)
            {
                m_rainLoop.volume = 0.5f * RainAmount;
                if (RainAmount > 0.01f && !m_rainLoop.isPlaying) m_rainLoop.Play();
                else if (RainAmount <= 0.01f && m_rainLoop.isPlaying) m_rainLoop.Stop();
            }
        }

        /// <summary>Pictures and checks: show or hide the falling rain (both layers) without stopping the weather.</summary>
        public void SetRainVisible(bool on)
        {
            foreach (ParticleSystem ps in new[] { m_rain, m_sheets })
                if (ps != null) ps.GetComponent<ParticleSystemRenderer>().enabled = on;
        }

        void BuildRain()
        {
            // near layer: fine bright streaks in a 44 m box around the camera; far layer ("sheets"): long, wide, faint streaks over
            // 150 m that read as curtains of rain across the street instead of a few thin lines
            m_rain = MakeRainLayer("Rain", 44f, 0.9f, new Vector2(0.05f, 0.09f), 0.75f, 0.07f, 6000);
            m_sheets = MakeRainLayer("Rain Sheets", 150f, 1.5f, new Vector2(0.22f, 0.40f), 0.14f, 0.16f, 3000);
        }

        ParticleSystem MakeRainLayer(string name, float box, float life, Vector2 size, float alpha, float stretch, int max)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.duration = 1f;
            main.startLifetime = life;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
            main.startColor = new Color(0.78f, 0.80f, 0.85f, alpha);
            main.maxParticles = max;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 0f;
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(1.2f);
            vel.y = new ParticleSystem.MinMaxCurve(-24f);
            vel.z = new ParticleSystem.MinMaxCurve(0.6f);
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(box, 1f, box);
            var emission = ps.emission;
            emission.rateOverTime = 0f;

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = stretch;
            r.lengthScale = 1f;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            Shader shader = Shader.Find("Legacy Shaders/Particles/Alpha Blended") ?? Shader.Find("Particles/Standard Unlit") ?? Shader.Find("Sprites/Default");
            var tex = new Texture2D(4, 32, TextureFormat.RGBA32, false) { name = "Rain Streak", wrapMode = TextureWrapMode.Clamp };
            var px = new Color[4 * 32];
            for (int y = 0; y < 32; y++)
                for (int x = 0; x < 4; x++)
                    px[y * 4 + x] = new Color(1f, 1f, 1f, Mathf.Sin(Mathf.PI * y / 31f) * (x == 1 || x == 2 ? 1f : 0.35f));
            tex.SetPixels(px);
            tex.Apply();
            r.sharedMaterial = new Material(shader) { mainTexture = tex, name = name };
            if (r.sharedMaterial.HasProperty("_TintColor"))
                r.sharedMaterial.SetColor("_TintColor", new Color(0.5f, 0.5f, 0.5f, 0.5f));
            ps.Play();
            return ps;
        }

        void BuildSounds()
        {
            const int rate = 22050;
            var rng = new System.Random(7);
            // rain: soft filtered noise, two seconds, loops
            var rain = new float[rate * 2];
            float lp = 0f;
            for (int i = 0; i < rain.Length; i++)
            {
                float n = (float)rng.NextDouble() * 2f - 1f;
                lp += (n - lp) * 0.35f;
                rain[i] = lp * 0.5f + n * 0.08f * ((rng.Next(400) == 0) ? 4f : 1f);
            }
            for (int i = 0; i < 2000; i++)   // cross-fade the loop point
            {
                float t = i / 2000f;
                rain[i] = rain[i] * t + rain[rain.Length - 2000 + i] * (1f - t);
            }
            var rainClip = AudioClip.Create("Rain", rain.Length, 1, rate, false);
            rainClip.SetData(rain, 0);
            m_rainLoop = gameObject.AddComponent<AudioSource>();
            m_rainLoop.clip = rainClip;
            m_rainLoop.loop = true;
            m_rainLoop.volume = 0f;
            m_rainLoop.spatialBlend = 0f;

            // thunder: a crack, then low rolling rumble that dies away over four seconds
            var thunder = new float[rate * 4];
            float b = 0f, b2 = 0f;
            for (int i = 0; i < thunder.Length; i++)
            {
                float t = i / (float)rate;
                float n = (float)rng.NextDouble() * 2f - 1f;
                b += (n - b) * 0.02f;
                b2 += (b - b2) * 0.05f;
                float roll = 0.6f + 0.4f * Mathf.Sin(t * 7.3f) * Mathf.Sin(t * 2.1f);
                float env = Mathf.Exp(-t * 0.9f) * roll;
                float crack = t < 0.25f ? n * Mathf.Exp(-t * 18f) * 0.6f : 0f;
                thunder[i] = Mathf.Clamp(b2 * 9f * env + crack, -1f, 1f);
            }
            m_thunder = AudioClip.Create("Thunder", thunder.Length, 1, rate, false);
            m_thunder.SetData(thunder, 0);
            m_thunderSource = gameObject.AddComponent<AudioSource>();
            m_thunderSource.spatialBlend = 0f;
        }
    }
}
