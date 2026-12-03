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
        // exp2 fog: 63% of the way to haze at 1/density metres. 0.0028 puts the far avenue and downtown towers into a thick warm-brown smog from ~200 m (San Andreas style: half hazed at ~300 m, 80% at 600 m); 0.0021 was too mild in ticket 213, 0.001 left them crisp to 600 m
        public float baseFog = 0.0028f;

        /// <summary>Haze thins with height: the ground-level murk stays, but from a plane or a rooftop the far city
        /// and the mountains stay readable instead of washing out (fog density is scaled by this).</summary>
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
        int m_probeRenderId = -1;
        /// <summary>Sun intensity after this frame's weather (read in LateUpdate order).</summary>
        public float SunAfterWeather { get; private set; }
        float m_skyExposure = -1f;
        Material m_sky;
        public int LightningStrikes { get; private set; }
        public int RainParticles => m_rain != null ? m_rain.particleCount : 0;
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
                probe.timeSlicingMode = UnityEngine.Rendering.ReflectionProbeTimeSlicingMode.IndividualFaces;
                probe.resolution = 128;
                probe.size = new Vector3(3000f, 3000f, 3000f);
                probe.importance = 10;
                probe.farClipPlane = 700f;
                probe.shadowDistance = 0f;
                probe.hdr = true;
                probe.boxProjection = false;
                WetProbe = probe;
                m_probeRenderId = -1;
            }
            if (WetProbe == null) return;
            if (m_probeRenderId >= 0 && WetProbe.IsFinishedRendering(m_probeRenderId))
                m_probeRenderId = -1;
            // Let an in-flight capture finish if the rain stops. A dry street should
            // get no light from the wet probe while its last faces are rendering.
            WetProbe.enabled = want || m_probeRenderId >= 0;
            if (!want) WetProbe.intensity = 0f;
            // (the clock raises RenderSettings.reflectionIntensity with Wetness, so it holds all frame)
            if (!want) return;
            // the probe sees the same rain sky as the player: when the sky is dimmed for rain, so is what the ground mirrors
            DayNight dn = DayNight.Instance;
            float dayness = 1f - (dn != null ? dn.Night01 : 0f);
            float skyDim = Mathf.Lerp(1f, Mathf.Clamp01(1f - 0.42f * RainAmount - 0.25f * StormAmount), dayness);
            WetProbe.intensity = Mathf.Lerp(0.6f, 1.0f, Wetness) * skyDim;   // 1.25 turned open wet ground into a white mirror of the sky at 17:00
            if (Time.unscaledTime < m_nextProbe || m_probeRenderId >= 0) return;

            // Keep all six faces at the same street position as the camera moves.
            Camera cam = Camera.main;
            if (cam != null)
                WetProbe.transform.position = cam.transform.position + Vector3.up * 0.5f;
            m_nextProbe = Time.unscaledTime + 0.2f;
            m_probeRenderId = WetProbe.RenderProbe();
            if (m_probeRenderId >= 0) WetProbeRenders++;
        }

        void Awake()
        {
            Instance = this;
            m_nextChange = Time.time + 90f;
            BuildRain();
            BuildSheets();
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

        int m_appliedFrame = -1;
        void LateUpdate() { EnsureApplied(); }

        /// <summary>Runs this frame's weather pass (sun, ambient, fog, sky, wet materials, mood grade, rain) once. World.Update resets the sun, ambient and fog colour every
        /// frame and this pass puts the weather on top, in LateUpdate. A caller that renders in the middle of a frame (the smoke test's coroutine resumes between the two,
        /// and the stills showed World's cream fog and a full sun in every storm while the sky dome had the grey haze) calls this first. Safe to call any number of times a frame.</summary>
        public void EnsureApplied()
        {
            if (m_appliedFrame == Time.frameCount) return;
            m_appliedFrame = Time.frameCount;
            ApplyWeather();
        }

        void ApplyWeather()
        {
            DayNight clock = DayNight.Instance;
            Light sun = clock != null ? clock.sun : RenderSettings.sun;
            float night = clock != null ? clock.Night01 : 0f;

            if (sun != null)
            {
                sun.intensity *= 1f - 0.55f * Cloud;   // overcast still lights the street (the sky is the light), it just has no hard sun
                // walls17 storm still read as a sunny day under a pale sky (sunlit facades): a storm has almost no direct sun, and what there is is cold and grey
                sun.intensity *= 1f - 0.65f * StormAmount;
                sun.color = Color.Lerp(sun.color, new Color(0.60f, 0.66f, 0.76f), 0.75f * StormAmount);
                sun.shadowStrength = Mathf.Lerp(0.85f, 0.25f, Cloud) * (1f - 0.85f * StormAmount);   // a storm has no hard shadows (SA: flat, low contrast)
                if (Flash > 0f)
                {
                    sun.intensity += Flash * 2.2f;
                    sun.color = Color.Lerp(sun.color, new Color(0.78f, 0.84f, 1f), Flash);
                }
                SunAfterWeather = sun.intensity;
            }

            // haze: smog by default, grey under cloud and rain, thick in fog, a hot pale shimmer on haze days
            Color fog = RenderSettings.fogColor;
            Color dayGrey = Color.Lerp(new Color(0.56f, 0.58f, 0.60f), new Color(0.50f, 0.52f, 0.56f), RainAmount);
            dayGrey = Color.Lerp(dayGrey, new Color(0.42f, 0.44f, 0.48f), StormAmount);                    // mid-grey mist you can see into (0.34 was a dark close-in, no depth)
            Color grey = Color.Lerp(dayGrey, new Color(0.055f, 0.065f, 0.09f), night);   // night mist keeps a faint blue glow, not black
            fog = Color.Lerp(fog, grey, Mathf.Max(Cloud * (0.7f + 0.3f * StormAmount), FogAmount));   // a storm's haze is all grey: walls19 still showed 30% cream smog colour in the distance
            fog = Color.Lerp(fog, new Color(0.86f, 0.80f, 0.66f), Haze * 0.5f * (1f - night));
            RenderSettings.fogColor = fog + new Color(0.5f, 0.55f, 0.65f) * (Flash * 0.4f);
            Camera eye = Camera.main;
            float goldenHour = clock != null ? clock.Dusk01 : 0f;   // low sun through smog: the distance thickens and glows at dawn and dusk
            RenderSettings.fogDensity = baseFog * (1f + 0.8f * Cloud + 1.6f * RainAmount + 2.6f * StormAmount + 4.5f * FogAmount + 0.5f * Haze) * (1f + 0.45f * goldenHour)
                * AltitudeFog(eye != null ? eye.transform.position.y : 0f);
            // under cloud the sky is the main light: ambient stays up (and a little over) where the hard sun was dimmed
            float Night01Now = night;
            RenderSettings.ambientIntensity *= (1f + 0.12f * Cloud * (1f - Night01Now)) * (1f + 0.34f * RainAmount * (1f - Night01Now)) * (1f - 0.18f * StormAmount);   // mid-point of 0.30 (too dark) and 0.10 (walls30 a touch light)
            RenderSettings.ambientIntensity += Flash * 1.5f;

            Material sky = RenderSettings.skybox;
            if (sky != null && sky.HasProperty("_Cloud"))
            {
                // dusk on a clear day still gets a bank of cloud (the benchmark dusk has a dark cloudy sky, not a clear peach wash);
                // rain and storm close the sky over to a heavy grey sheet
                float duskW = clock != null ? clock.Dusk01 : 0f;
                // the dome now carries the dusk bank, so only real overcast and fog swap in the grey panorama
                sky.SetFloat("_Cloud", Mathf.Max(Cloud, FogAmount));
                // dome: fair weather 38% cover, up to a full sheet under cloud, rain and storm; storms and rain darken it
                float sheet = Mathf.Max(Cloud, FogAmount * 0.8f, RainAmount * 0.9f, StormAmount);
                if (sky.HasProperty("_DomeCover"))
                {
                    sky.SetFloat("_DomeCover", Mathf.Clamp01(0.38f + 0.62f * sheet));
                    // rain already dims the sky through _Exposure below, so the dome's own darkening of a rain sheet was a second dimming: it halved the
                    // ambient and sky reflection on wet roads (17:00 rain road 0.201 -> 0.126). Rain keeps a grey sheet; storms stay dark.
                    sky.SetFloat("_DomeDark", Mathf.Clamp01(Mathf.Max(StormAmount * 0.95f, RainAmount * 0.32f, Cloud * 0.35f)));
                }
                if (sky.HasProperty("_Exposure"))
                {
                    // the photo sky's exposure is set once when it is built, so scale from that, never compound.
                    // A storm is rain 1 AND storm 1, and the two used to ADD (1 - 0.55 - 0.42 = 0.03): the whole storm sky rendered 0-15 of 255, the black hole in the
                    // storm still. They overlap now: rain alone 0.45 at full, a storm 0.58.
                    if (m_skyExposure < 0f || m_sky != sky) { m_sky = sky; m_skyExposure = sky.GetFloat("_Exposure"); }
                    sky.SetFloat("_Exposure", m_skyExposure * (1f - 0.45f * Mathf.Max(RainAmount, 0.76f * StormAmount)) * (1f - 0.16f * duskW * (1f - night)));
                }
                sky.SetFloat("_Flash", Flash);
                sky.SetFloat("_HazeAmount", 0.55f + 0.4f * FogAmount + 0.25f * Haze + 0.30f * StormAmount);   // storm: the dome itself hazes so the distance has depth, not a clear grey wall
                sky.SetColor("_HorizonHaze", RenderSettings.fogColor);
            }

            // ticket 118: 17:00 rain on the open pale lot was still a white mirror (frame 0.827, contrast 0.059). A flat 0.62
            // multiply leaves a 0.85 cream plaza near-white. Cap wet albedo by day so pale ground becomes wet-dark (~0.32)
            // while already-dark asphalt (the 17:00 lit street that already looks right) only takes the usual wetDark multiply.
            float dayWet = Mathf.Max(RainAmount, StormAmount) * (1f - night);
            float wetDark = Mathf.Lerp(0.70f, 0.86f, dayWet);   // wet asphalt is a medium grey with a sheen, not black (San Andreas rain roads read ~0.25-0.30). 219 at 0.68 still rendered the road near black (0.124 / 0.133), so by day a wet road only loses ~14% of its dry albedo; pale lots still take paleCap
            float paleCap = Mathf.Lerp(1f, 0.26f, dayWet);   // 0.32 + sheen read 0.39-0.45 on a rain road (SA wet mid-grey is ~0.21-0.25)
            foreach (var (mat, smooth, color) in Prims.WetMaterials)
            {
                if (mat == null) continue;
                float lum = color.r * 0.2126f + color.g * 0.7152f + color.b * 0.0722f;
                // a near-black road tile (lum ~0.04) must not be darkened further by day: wet asphalt keeps its albedo and gains a sheen, and the 17:00 rain road was
                // rendering ~0.13 (a San Andreas rain road is a readable medium grey). Only dark materials get the lift; pale ones still take wetDark and paleCap.
                // ticket 222 VISGROUND: the road is the 'Road' slab, a 0.52 tint over a dark photo, so lum alone never identified it; asphalt, road and crosswalk surfaces are
                // named here. By day they keep their dry albedo in the rain (the wet look comes from gloss and the mirror pass, not from a black tile).
                bool roadLike = lum < 0.08f || (Prims.SurfaceOf(mat, out Surface wsf) && (wsf == Surface.Road || wsf == Surface.Asphalt || wsf == Surface.Crosswalk));
                bool wallLike = Prims.SurfaceOf(mat, out Surface wsf2) && (wsf2 == Surface.Facade || wsf2 == Surface.FacadeBrick || wsf2 == Surface.Stucco);
                float wetF = roadLike ? Mathf.Lerp(wetDark, 1.0f, dayWet) : wetDark;
                float target = Mathf.Min(lum * wetF, paleCap);
                // walls8 17:00 rain: the road read brown-black. Wet asphalt in San Andreas is a neutral-to-cool medium grey, so by day a near-black road tile is lifted toward ~0.085
                // (not past it: pale ground keeps paleCap) and the warm cast of the dry tile is taken out of it.
                if (roadLike && lum < 0.11f) target = Mathf.Max(target, Mathf.Lerp(lum, 0.11f + 0.12f * StormAmount, dayWet));   // a storm street is lit by a third of the light, so its albedo floor is higher to read SA's wet mid-grey (walls26: 0.05-0.09)
                // the road slab is a 0.52 tint over a dark photo, so the 0.085 floor never touched it: it still rendered near black beside a medium-grey San Andreas wet road (look_walls12).
                // Lift its albedo by half by day, never past what the tint can hold.
                // look_walls14: lifting crosswalk paint and the intersection pad by 1.9 blew them to pale concrete in the storm still (and the storm frame went brighter than 0.9 x noon); paint is left alone,
                // and the lift is 1.6 and fades in a storm (a storm road is darker than a rain road).
                bool isPaint = Prims.SurfaceOf(mat, out Surface lsf) && lsf == Surface.Crosswalk;
                bool wetAlbedo = Prims.SurfaceOf(mat, out Surface wsf3) && Prims.HasWetAlbedo(wsf3);
                if (roadLike && lum >= 0.11f && !isPaint && !wetAlbedo)
                {
                    float room = 1f / Mathf.Max(color.r, Mathf.Max(color.g, color.b));
                    float liftW = dayWet;
                    target = Mathf.Max(target, lum * Mathf.Min(Mathf.Lerp(1f, 1.6f, liftW), room));
                    target = Mathf.Min(target, paleCap);
                }
                // linear: a dark material loses wetDark of its albedo, like any other. The old Max(0.05, lum) divisor darkened anything under 0.05 super-linearly (the road tile
                // 'Merged' sat at lum 0.020 in the 17:00 rain, near black), which is what the road bars were reading.
                if (isPaint && !wetAlbedo) target = Mathf.Min(target, lum * Mathf.Lerp(1f, 0.55f, dayWet));   // worn wet paint (the wet texture carries this when one is bound)
                // a wet-albedo texture already has mid-grey tarmac and worn paint; scaling mat.color would crush it to a black/white zebra again
                float scale = wetAlbedo ? 1f : Mathf.Lerp(1f, target / Mathf.Max(0.002f, lum), Wetness);
                bool useWetTexture = wetAlbedo && dayWet > 0.05f;
                if (wetAlbedo && mat.HasProperty("_MainTex"))
                {
                    Texture2D albedo = useWetTexture ? Prims.WetTexture(wsf3) : Prims.DryTexture(wsf3);
                    if (albedo != null && mat.mainTexture != albedo)
                        mat.mainTexture = albedo;
                }
                // pale lots also take less gloss so they do not mirror the overcast sky as a white sheet; dark asphalt keeps 0.78
                float pale = Mathf.Clamp01((lum - 0.28f) / 0.40f);
                // walls8: wet walls at 0.72 mirrored the reflection probe as vertical bands/streaks on the left facade; a rain-dark wall is satin (0.45), the street keeps its mirror from the SSR pass
                float wetGloss = Mathf.Lerp(0.9f, Mathf.Lerp(roadLike ? 0.28f : (wallLike ? 0.45f : 0.72f), 0.55f, pale), dayWet);   // 0.08 flattened the SSR mirror (road change 0.014 < 0.02 in ticket 227) and bought no road luma: the 0.28 of ticket 225 keeps the visible reflections   // a rain road by day is a satin asphalt (gloss falls to 0.08 at full rain, 0.34 at 0.7): ticket 223 VISGROUND, gloss 0 lifted the 17:00 road 0.135 -> 0.155 and 0.144 -> 0.181, because the probe it reflects is a dark street. The visible mirror comes from the SSR pass, not from gloss
                mat.SetFloat("_Glossiness", Mathf.Lerp(smooth, wetGloss, Wetness));
                Color wetColor = color * scale;
                // The wet texture supplies the asphalt tone. Keep part of the dry tint
                // so unpainted junctions retain their grain without turning pale in the rain.
                if (useWetTexture)
                    wetColor = Color.Lerp(wetColor, new Color(1f, 1f, 1f, wetColor.a), 0.55f * dayWet * Wetness);
                if (roadLike && dayWet > 0f)
                {
                    float wl = wetColor.r * 0.2126f + wetColor.g * 0.7152f + wetColor.b * 0.0722f;
                    Color cool = new Color(wl * 0.97f, wl * 1.0f, wl * 1.05f, wetColor.a);   // neutral-cool grey: rain takes the brown out of the asphalt
                    wetColor = Color.Lerp(wetColor, cool, 0.65f * dayWet * Wetness);
                }
                mat.color = wetColor;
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
                // the mood grade, as in the benchmark: warm clear days, golden dusk with cool shadows, dark blue nights where
                // only the lamps and windows glow, and grey, desaturated, darker storms
                float dusk = clock != null ? clock.Dusk01 : 0f;
                float wet = Mathf.Max(RainAmount, StormAmount);
                Color gain = new Color(1.03f, 1.0f, 0.95f);
                // strong amber: noon is already a little warm from the LUT (r/b ~ 1.16), and a downtown street at
                // sunset is mostly in shadow, so a mild gain never beats noon by the 0.25 the check requires
                // afternoon amber (14:00 street was r/b 1.25, San Andreas afternoons are honey): builds from 11:00, full 14:00-16:30, hands over to dusk
                float hrNow = clock != null ? clock.hour : 12f;
                float afternoon = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(11f, 14f, hrNow)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(16.5f, 18.5f, hrNow)));
                gain = Color.Lerp(gain, new Color(1.20f, 0.98f, 0.77f), afternoon);
                // San Andreas dusk: warm light on what the sun still touches, cool blue-grey in the shade. 1.48/0.92/0.48 tinted the whole frame orange (walls8); r/b stays ~2
                gain = Color.Lerp(gain, new Color(1.34f, 0.95f, 0.60f), dusk);
                gain = Color.Lerp(gain, new Color(0.72f, 0.84f, 1.10f), night);
                gain = Color.Lerp(gain, new Color(0.86f, 0.91f, 0.97f), wet * (1f - night * 0.5f));
                gain = Color.Lerp(gain, new Color(0.80f, 0.88f, 1.0f), StormAmount * (1f - night));   // storm: cold, no cream facades
                Color lift = new Color(0f, 0.004f, 0.012f);
                lift = Color.Lerp(lift, new Color(0.012f, 0.030f, 0.075f), dusk);   // cool blue-grey shadows at golden hour, the warmth stays in the lit surfaces and the horizon
                lift = Color.Lerp(lift, new Color(0.008f, 0.02f, 0.05f), night);   // moonlit blue shadows, not black
                { Color wsk = RenderSettings.fogColor * 0.95f; Shader.SetGlobalVector("_PCWetSky", new Vector4(wsk.r, wsk.g, wsk.b, 1f - night)); }   // w = daylight: no sky sheen on a night street (the lamps come through the screen-space hits)
                fx.moodGain = gain;
                fx.moodLift = lift;
                // rain grade: 0.91 by day made the whole 17:00 rain street ~6% too dark (road 0.136 against a readable 0.14+); a grey wet day dims by about 3%
                fx.moodExposure = Mathf.Lerp(1f, 0.68f, night) * Mathf.Lerp(1f, 0.99f - 0.005f * (1f - night), wet) * Mathf.Lerp(1f, 0.84f, StormAmount) * Mathf.Lerp(1f, 0.95f, FogAmount) * (1f + 0.22f * wet * night);   // mid-point of 0.80 (dark) and 0.88 (walls30)dy, never murky
                fx.moodSaturation = Mathf.Lerp(1.02f, 0.78f, night) * Mathf.Lerp(1f, 0.55f, wet) * Mathf.Lerp(1f, 0.80f, StormAmount) * Mathf.Lerp(1f, 1.0f, dusk * (1f - wet));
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
                emission.rateOverTime = 2600f * RainAmount * (1f + 0.6f * StormAmount);   // storm: heavier sheets
                KillRainNearCamera(cam);
                if (RainAmount < 0.01f && m_rain.particleCount > 0) m_rain.Clear();
            }
            if (m_sheets != null)
            {
                Transform anchor = rainAnchor != null ? rainAnchor : (cam != null ? cam.transform : null);
                if (anchor != null)
                    m_sheets.transform.position = anchor.position + Vector3.up * 14f + anchor.forward * 70f;
                var se = m_sheets.emission;
                se.rateOverTime = 400f * Mathf.Max(StormAmount, 0.50f * RainAmount) * (1f - 0.8f * night);   // walls30 storm still had no visible curtains
                KillNear(m_sheets, cam, 22f);   // keep mid-street curtains (35 m hid the sheets in the storm still)
                if (RainAmount < 0.01f && StormAmount < 0.01f && m_sheets.particleCount > 0) m_sheets.Clear();   // clear weather: nothing left hanging in the air
            }
            if (m_rainLoop != null)
            {
                m_rainLoop.volume = 0.5f * RainAmount;
                if (RainAmount > 0.01f && !m_rainLoop.isPlaying) m_rainLoop.Play();
                else if (RainAmount <= 0.01f && m_rainLoop.isPlaying) m_rainLoop.Stop();
            }
        }

        ParticleSystem.Particle[] m_rainBuf;
        /// <summary>Drops closer than 4 m to the lens are removed: a falling streak a hand's breadth from the camera is a huge white diagonal.</summary>
        ParticleSystem.Particle[] m_sheetBuf;
        /// <summary>Removes particles of a system closer than radius to the lens (a big sheet beside the camera is a white wall).</summary>
        void KillNear(ParticleSystem ps, Camera cam, float radius)
        {
            if (cam == null || ps == null) return;
            int n = ps.particleCount;
            if (n <= 0) return;
            if (m_sheetBuf == null || m_sheetBuf.Length < ps.main.maxParticles) m_sheetBuf = new ParticleSystem.Particle[ps.main.maxParticles];
            n = ps.GetParticles(m_sheetBuf);
            Vector3 cp = cam.transform.position; float r2 = radius * radius; bool changed = false;
            for (int i = 0; i < n; i++)
                if ((m_sheetBuf[i].position - cp).sqrMagnitude < r2) { m_sheetBuf[i].remainingLifetime = 0f; m_sheetBuf[i].startSize = 0f; changed = true; }
            if (changed) ps.SetParticles(m_sheetBuf, n);
        }

        /// <summary>Distant rain: big, faint, slow-falling grey curtains 25-150 m out (the benchmark storm has rain you can see across the street, not only near drops).</summary>
        void BuildSheets()
        {
            var go = new GameObject("RainSheets");
            go.transform.SetParent(transform, false);
            m_sheets = go.AddComponent<ParticleSystem>();
            m_sheets.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = m_sheets.main;
            main.loop = true; main.duration = 1f; main.startLifetime = 1.1f; main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(7f, 13f);   // curtains, not threads: a 1 m streak 100 m away is a hard white hairline
            main.startColor = new Color(0.62f, 0.65f, 0.70f, 0.20f);   // walls30: 0.11 was invisible against the grey storm sky
            main.maxParticles = 1400;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 0f;
            var vel = m_sheets.velocityOverLifetime;
            vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(1.0f); vel.y = new ParticleSystem.MinMaxCurve(-26f); vel.z = new ParticleSystem.MinMaxCurve(0.5f);
            var shape = m_sheets.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(150f, 1f, 150f);
            var emission = m_sheets.emission;
            emission.rateOverTime = 0f;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 1.4f; r.lengthScale = 1f;
            r.maxParticleSize = 0.6f;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            Shader shader = Shader.Find("Legacy Shaders/Particles/Alpha Blended") ?? Shader.Find("Particles/Standard Unlit") ?? Shader.Find("Sprites/Default");
            var tex = new Texture2D(8, 32, TextureFormat.RGBA32, false) { name = "Rain Sheet", wrapMode = TextureWrapMode.Clamp };
            var px = new Color[8 * 32];
            for (int y = 0; y < 32; y++)
                for (int x = 0; x < 8; x++)
                    px[y * 8 + x] = new Color(1f, 1f, 1f, Mathf.Sin(Mathf.PI * y / 31f) * Mathf.Sin(Mathf.PI * (x + 0.5f) / 8f));
            tex.SetPixels(px); tex.Apply();
            r.sharedMaterial = new Material(shader) { mainTexture = tex, name = "RainSheet" };
            if (r.sharedMaterial.HasProperty("_TintColor")) r.sharedMaterial.SetColor("_TintColor", new Color(0.5f, 0.5f, 0.5f, 0.5f));
            m_sheets.Play();
        }

        void KillRainNearCamera(Camera cam)
        {
            if (cam == null || m_rain == null || RainAmount < 0.01f) return;
            int n = m_rain.particleCount;
            if (n <= 0) return;
            if (m_rainBuf == null || m_rainBuf.Length < m_rain.main.maxParticles) m_rainBuf = new ParticleSystem.Particle[m_rain.main.maxParticles];
            n = m_rain.GetParticles(m_rainBuf);
            Vector3 cp = cam.transform.position;
            bool changed = false;
            for (int i = 0; i < n; i++)
            {
                if ((m_rainBuf[i].position - cp).sqrMagnitude < 16f)
                {
                    m_rainBuf[i].remainingLifetime = 0f;
                    m_rainBuf[i].startSize = 0f;
                    changed = true;
                }
            }
            if (changed) m_rain.SetParticles(m_rainBuf, n);
        }

        void BuildRain()
        {
            var go = new GameObject("Rain");
            go.transform.SetParent(transform, false);
            m_rain = go.AddComponent<ParticleSystem>();
            m_rain.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = m_rain.main;
            main.loop = true;
            main.duration = 1f;
            main.startLifetime = 0.9f;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.045f, 0.07f);
            main.startColor = new Color(0.78f, 0.80f, 0.85f, 0.55f);
            main.maxParticles = 4200;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 0f;
            var vel = m_rain.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(1.2f);
            vel.y = new ParticleSystem.MinMaxCurve(-24f);
            vel.z = new ParticleSystem.MinMaxCurve(0.6f);
            var shape = m_rain.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(44f, 1f, 44f);
            var emission = m_rain.emission;
            emission.rateOverTime = 0f;

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.05f;
            r.maxParticleSize = 0.02f;   // walls17: one drop passing in front of the lens was stretched across a quarter of the screen (a long white diagonal); no drop may cover more than 2% of the view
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
            r.sharedMaterial = new Material(shader) { mainTexture = tex, name = "Rain" };
            if (r.sharedMaterial.HasProperty("_TintColor"))
                r.sharedMaterial.SetColor("_TintColor", new Color(0.5f, 0.5f, 0.5f, 0.5f));
            m_rain.Play();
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
