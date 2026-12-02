using System.Collections.Generic;
using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// Time of day. Moves the sun, tints the sky, haze and ambient light, and switches street
    /// lamps, lit windows and headlights on at dusk.
    /// </summary>
    public class DayNight : MonoBehaviour
    {
        public static DayNight Instance { get; private set; }

        /// <summary>Hour of the day, 0 to 24.</summary>
        public float hour = 10f;
        public float realMinutesPerDay = 24f;
        public bool frozen;

        public Light sun;
        public Material sky;

        /// <summary>0 in full daylight, 1 in full night.</summary>
        public float Night01 { get; private set; }
        /// <summary>Golden hour: 1 with the sun on the horizon, 0 by mid-morning and at night.</summary>
        public float Dusk01 { get; private set; }
        public bool LampsOn => Night01 > 0.45f;

        // smoggy, warm distance like San Andreas' Los Santos rather than clean sea air
        public static readonly Color DayHaze = new Color(0.78f, 0.75f, 0.66f);
        static readonly Color DuskHaze = new Color(0.95f, 0.55f, 0.28f);
        static readonly Color NightHaze = new Color(0.03f, 0.04f, 0.08f);

        float m_nextEnvironment, m_nextLampUpdate;
        Material m_clouds;

        /// <summary>A sheet of drifting cloud high over the island.</summary>
        public int CloudNoiseSize { get; private set; }
        /// <summary>Cumulus as camera-facing layered noise sprites on a dome (billowed heaps, no flat cuts). The ray-marched
        /// slab is kept as a fallback if the puff shader is missing (ticket 138: the slab tore into ribbons however it was tuned).</summary>
        public CloudPuffs Puffs { get; private set; }
        public bool VolumetricClouds => m_clouds != null && m_clouds.HasProperty("_Thickness") && m_clouds.shader.isSupported;

        /// <summary>True when the photo sky carries the baked cloud dome (the clouds are then drawn inside the sky itself).</summary>
        public bool HasDome
        {
            get
            {
                Material s = RenderSettings.skybox;
                return s != null && s.HasProperty("_DomeOn") && s.GetFloat("_DomeOn") > 0.5f && s.GetTexture("_CloudTex") != null;
            }
        }
        public Texture DomeTexture => HasDome ? RenderSettings.skybox.GetTexture("_CloudTex") : null;

        public void BuildClouds()
        {
            // the dome replaces both the puff sprites and the ray-marched slab (each rejected by eye); they only build if the dome texture is missing
            if (HasDome) return;
            if (Puffs == null)
                Puffs = CloudPuffs.Build(transform);
            Shader shader = Resources.Load<Shader>("Shaders/Clouds");
            if (shader == null || !shader.isSupported)
                return;

            // cloud noise, tiling: R = four-octave value-noise fBm (the big shapes), G = inverted cellular (Worley)
            // noise in two octaves (cauliflower billows that erode the edges crisply instead of smearing them)
            const int size = 256;
            var px = new Color[size * size];
            var rng = new System.Random(77);
            float[][] lattice = new float[4][];
            int[] cellsPer = { 8, 16, 32, 64 };
            for (int o = 0; o < 4; o++)
            {
                lattice[o] = new float[cellsPer[o] * cellsPer[o]];
                for (int k = 0; k < lattice[o].Length; k++) lattice[o][k] = (float)rng.NextDouble();
            }
            int[] worleyCells = { 8, 16 };
            var points = new Vector2[2][];
            for (int o = 0; o < 2; o++)
            {
                int n = worleyCells[o];
                points[o] = new Vector2[n * n];
                for (int k = 0; k < points[o].Length; k++) points[o][k] = new Vector2((float)rng.NextDouble(), (float)rng.NextDouble());
            }
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float fbm = 0f, amp = 0.5f, norm = 0f;
                    for (int o = 0; o < 4; o++)
                    {
                        int n = cellsPer[o];
                        float fx = x * n / (float)size, fy = y * n / (float)size;
                        int x0 = (int)fx, y0 = (int)fy;
                        float tx = Mathf.SmoothStep(0f, 1f, fx - x0), ty = Mathf.SmoothStep(0f, 1f, fy - y0);
                        float[] L = lattice[o];
                        float v00 = L[(y0 % n) * n + x0 % n], v10 = L[(y0 % n) * n + (x0 + 1) % n];
                        float v01 = L[((y0 + 1) % n) * n + x0 % n], v11 = L[((y0 + 1) % n) * n + (x0 + 1) % n];
                        fbm += amp * Mathf.Lerp(Mathf.Lerp(v00, v10, tx), Mathf.Lerp(v01, v11, tx), ty);
                        norm += amp; amp *= 0.5f;
                    }
                    fbm /= norm;
                    float worley = 0f;
                    for (int o = 0; o < 2; o++)
                    {
                        int n = worleyCells[o];
                        float fx = x * n / (float)size, fy = y * n / (float)size;
                        int cx = (int)fx, cy = (int)fy;
                        float best = 9f;
                        for (int dy = -1; dy <= 1; dy++)
                            for (int dx = -1; dx <= 1; dx++)
                            {
                                int ix = cx + dx, iy = cy + dy;
                                Vector2 pt = points[o][((iy % n + n) % n) * n + (ix % n + n) % n];
                                float ddx = ix + pt.x - fx, ddy = iy + pt.y - fy;
                                best = Mathf.Min(best, ddx * ddx + ddy * ddy);
                            }
                        worley += (o == 0 ? 0.65f : 0.35f) * (1f - Mathf.Clamp01(Mathf.Sqrt(best) * 1.15f));
                    }
                    px[y * size + x] = new Color(fbm, worley, 0f, 1f);
                }
            var noise = new Texture2D(size, size, TextureFormat.RGBA32, true, true) { name = "Cloud Noise" };
            noise.SetPixels(px);
            noise.wrapMode = TextureWrapMode.Repeat;
            noise.filterMode = FilterMode.Trilinear;
            noise.Apply(true);
            CloudNoiseSize = size;

            GameObject sheet = GameObject.CreatePrimitive(PrimitiveType.Plane);
            sheet.name = "Clouds";
            Destroy(sheet.GetComponent<Collider>());
            // the bottom of the volumetric slab (the shader marches 380-720 m from here), wide enough to reach the haze
            sheet.transform.position = new Vector3(0f, 380f, 0f);
            sheet.transform.localScale = new Vector3(1800f, 1f, 1800f);

            m_clouds = new Material(shader) { mainTexture = noise };
            var renderer = sheet.GetComponent<Renderer>();
            renderer.sharedMaterial = m_clouds;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.enabled = Puffs == null;   // puffs replace the slab; slab stays as the fallback
        }

        void Awake()
        {
            Instance = this;
            // night: a small fill and rim light on the player so your character always reads in the dark
            if (GetComponent<PlayerNightLight>() == null) gameObject.AddComponent<PlayerNightLight>();
        }

        void Start()
        {
            Apply();
        }

        public void SetHour(float h)
        {
            hour = Mathf.Repeat(h, 24f);
            m_nextEnvironment = 0f;
            m_nextLampUpdate = 0f;
            Apply();
        }

        public string ClockText
        {
            get
            {
                int minutes = Mathf.FloorToInt(hour * 60f) % 1440;
                return (minutes / 60).ToString("00") + ":" + (minutes % 60).ToString("00");
            }
        }

        void Update()
        {
            if (!frozen)
                hour = Mathf.Repeat(hour + Time.deltaTime * 24f / (realMinutesPerDay * 60f), 24f);
            Apply();
        }

        void Apply()
        {
            // sunrise at 6, sunset at 20
            float dayFraction = (hour - 6f) / 14f;
            bool isDay = dayFraction > 0f && dayFraction < 1f;
            float rawElevation = isDay ? Mathf.Sin(Mathf.PI * dayFraction) * 68f : -20f;
            // gap 10: a sun that climbs to 66 degrees makes short, grey, flat shadows. Above 28 degrees the climb slows to under half, so
            // mid-afternoon sits near 45 degrees (a 1.8 m person casts 1.8 m of shadow, not 0.8 m); sunrise, sunset and dusk are untouched
            float elevation = rawElevation > 28f ? 28f + (rawElevation - 28f) * 0.45f : rawElevation;
            // lower sun lights flat ground less (cos 45 vs cos 24): lift the key to keep the ground about as bright
            float keyLift = Mathf.Lerp(1f, 1.22f, Mathf.InverseLerp(28f, 68f, rawElevation));
            // warm afternoon: the key goes from white-gold at midday to honey between 13:00 and 17:00 (dusk still takes over from there)
            float honey = Mathf.SmoothStep(0f, 1f, 1f - Mathf.Abs(hour - 15f) / 3.5f);

            // night falls once the sun is down (not while it still lights the street), so golden hour gets its turn
            Night01 = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-5f, 8f, elevation));
            float dusk = isDay ? 1f - Mathf.InverseLerp(0f, 28f, elevation) : 0f;
            Dusk01 = dusk * (1f - Night01);

            if (sun != null)
            {
                if (isDay)
                {
                    float azimuth = Mathf.Lerp(-110f, 110f, dayFraction);
                    sun.transform.rotation = Quaternion.Euler(Mathf.Max(elevation, 1.5f), azimuth, 0f);
                    sun.color = Color.Lerp(new Color(1f, 0.46f, 0.20f), Color.Lerp(new Color(1f, 0.91f, 0.76f), new Color(1f, 0.80f, 0.55f), honey), Mathf.InverseLerp(2f, 34f, elevation));
                    sun.intensity = Mathf.Lerp(0.05f, 1.35f, Mathf.InverseLerp(0f, 12f, elevation)) * keyLift;
                }
                else
                {
                    // moonlight: dim, blue, from a fixed direction
                    sun.transform.rotation = Quaternion.Euler(52f, 35f, 0f);
                    sun.color = new Color(0.55f, 0.66f, 1f);
                    sun.intensity = 0.22f;   // readable moonlight: shapes and shadows show, as in San Andreas and GTA V nights
                }
            }

            if (sky != null && sky.HasProperty("_NightW"))
            {
                // photographed sky: blend the panoramas and turn them so their sun matches ours
                Vector3 toSun = sun != null ? -sun.transform.forward : Vector3.up;
                sky.SetFloat("_SunAng", Mathf.Atan2(toSun.z, toSun.x));
                sky.SetVector("_DomeSun", toSun);
                sky.SetFloat("_DomeHour", hour);   // the dome scrolls with the game clock (deterministic per hour)
                sky.SetFloat("_DuskW", Mathf.Clamp01(dusk * 1.3f) * (1f - Night01));
                sky.SetFloat("_NightW", Night01);
                sky.SetColor("_HorizonHaze", RenderSettings.fogColor);
            }
            else if (sky != null)
                sky.SetFloat("_Exposure", Mathf.Lerp(1.25f, 0.08f, Night01));

            Color haze = Color.Lerp(DayHaze, NightHaze, Night01);
            RenderSettings.fogColor = Color.Lerp(haze, DuskHaze, dusk * 0.8f * (1f - Night01));
            // wet roads reflect more, even at night (dry nights keep dimmer reflections)
            float wetRefl = Weather.Instance != null ? Weather.Instance.Wetness : 0f;
            RenderSettings.reflectionIntensity = Mathf.Lerp(Mathf.Lerp(1f, 0.4f, Night01), 1.15f, wetRefl);
            // nights are dark like the benchmark: the street is lit by lamps, signs and windows, not a bright ambient wash
            // (the night sky panorama is nearly black, so its ambient is scaled up or the shade goes pitch black and you
            // lose your own character; still far below daylight)
            RenderSettings.ambientIntensity = Mathf.Lerp(1.1f, 1.0f, Night01);

            StreetLights.SetOn(LampsOn);

            if (m_clouds != null)
            {
                Color day = new Color(1f, 1f, 1f, 0.92f);
                Color cloud = Color.Lerp(day, new Color(0.10f, 0.12f, 0.18f, 0.75f), Night01);
                m_clouds.SetColor("_Color", Color.Lerp(cloud, new Color(1f, 0.62f, 0.45f, 0.9f), dusk * 0.7f * (1f - Night01)));
            }

            if (Puffs != null)
            {
                Color puffTint = Color.Lerp(Color.white, new Color(0.12f, 0.14f, 0.22f, 0.85f), Night01);
                puffTint = Color.Lerp(puffTint, new Color(1f, 0.70f, 0.50f, 1f), dusk * 0.75f * (1f - Night01));
                Weather wx = Weather.Instance;
                Vector3 toSunDir = sun != null ? -sun.transform.forward : Vector3.up;
                float cloudiness = (wx != null ? wx.Cloud : 0f) + dusk * 0.45f * (1f - Night01);
                Puffs.SetLook(puffTint, cloudiness, wx != null ? wx.RainAmount : 0f, wx != null ? wx.StormAmount : 0f,
                    toSunDir, sun != null ? Color.Lerp(Color.white, sun.color, 0.6f) : Color.white);
            }

            // lit windows glow as it gets dark
            Color windowGlow = new Color(1f, 0.80f, 0.55f) * (1.1f * Mathf.InverseLerp(0.3f, 0.8f, Night01));
            float glowLevel = Mathf.InverseLerp(0.3f, 0.8f, Night01);
            foreach (Material mat in Prims.FacadeMaterials)
                mat.SetColor("_EmissionColor", Prims.GlowColor.TryGetValue(mat, out Color tint) ? tint * glowLevel : windowGlow);
            NightLights.SetLevel(Night01);

            float now = Time.unscaledTime;
            if (now >= m_nextEnvironment)
            {
                // re-reads the sky so ambient light and reflections follow the time of day
                m_nextEnvironment = now + 1.5f;
                DynamicGI.UpdateEnvironment();
            }

            if (now >= m_nextLampUpdate)
            {
                m_nextLampUpdate = now + 0.4f;
                Camera cam = Camera.main;
                if (cam != null)
                    StreetLights.UpdatePool(cam.transform.position);
            }
        }
    }

    /// <summary>
    /// Street lamps. Every lamp has a glowing bulb; only the lamps nearest the camera get a real
    /// light, taken from a small pool, so hundreds of lamps stay cheap to draw.
    /// </summary>
    public static class StreetLights
    {
        const int PoolSize = 10;
        static readonly List<Vector3> s_bulbs = new List<Vector3>();
        static readonly List<int> s_order = new List<int>();
        static readonly Color LampColor = new Color(1f, 0.80f, 0.52f);
        static readonly Color PoleColor = new Color(0.20f, 0.21f, 0.22f);

        static Material s_bulbMaterial;
        static Light[] s_pool;

        public static bool On { get; private set; }
        /// <summary>Where every lamp's bulb is (for the night visibility check).</summary>
        public static IReadOnlyList<Vector3> Bulbs => s_bulbs;
        public static int Count => s_bulbs.Count;

        public static int ActiveLights
        {
            get
            {
                int n = 0;
                if (s_pool != null)
                    foreach (Light l in s_pool)
                        if (l != null && l.enabled) n++;
                return n;
            }
        }

        public static void Reset()
        {
            s_bulbs.Clear();
            s_pool = null;
            s_bulbMaterial = null;
            On = false;
        }

        /// <summary>Builds one lamp post at a spot on the pavement, with its arm reaching toward the road.</summary>
        public static void Build(Transform parent, Vector3 localPos, Vector3 towardRoad)
        {
            if (s_bulbMaterial == null)
            {
                s_bulbMaterial = new Material(Prims.Mat(Color.white));
                s_bulbMaterial.color = new Color(0.9f, 0.88f, 0.8f);
                s_bulbMaterial.EnableKeyword("_EMISSION");
                s_bulbMaterial.SetColor("_EmissionColor", Color.black);
            }

            const float height = 7f;
            Transform lamp = new GameObject("Lamp").transform;
            lamp.SetParent(parent, false);
            lamp.localPosition = localPos;
            lamp.localRotation = Quaternion.LookRotation(towardRoad);

            Prims.Make(PrimitiveType.Cylinder, "Pole", lamp, new Vector3(0f, height * 0.5f, 0f),
                new Vector3(0.14f, height * 0.5f, 0.14f), PoleColor, true, Surface.Paint);
            Prims.Box("Arm", lamp, new Vector3(0f, height, 0.9f), new Vector3(0.1f, 0.1f, 1.9f), PoleColor, false, Surface.Paint);
            Prims.Box("Head", lamp, new Vector3(0f, height - 0.02f, 1.75f), new Vector3(0.36f, 0.14f, 0.7f), PoleColor, false, Surface.Paint);

            GameObject bulb = Prims.Box("Bulb", lamp, new Vector3(0f, height - 0.11f, 1.75f), new Vector3(0.26f, 0.05f, 0.56f), Color.white, false);
            bulb.GetComponent<Renderer>().sharedMaterial = s_bulbMaterial;

            s_bulbs.Add(bulb.transform.position);
            NightLights.AddLampPool(lamp, new Vector3(0f, height, 1.75f), 0.9f, localPos.y);
        }

        public static void SetOn(bool on)
        {
            if (on == On && s_pool != null)
                return;

            On = on;

            if (s_bulbMaterial != null)
                s_bulbMaterial.SetColor("_EmissionColor", on ? LampColor * 5f : Color.black);

            if (s_pool == null)
            {
                QualitySettings.pixelLightCount = PoolSize + 4;
                Transform root = new GameObject("Lamp Lights").transform;
                s_pool = new Light[PoolSize];
                for (int i = 0; i < PoolSize; i++)
                {
                    Light light = new GameObject("Lamp Light " + i).AddComponent<Light>();
                    light.transform.SetParent(root, false);
                    light.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                    light.type = LightType.Spot;
                    light.spotAngle = 150f;
                    light.innerSpotAngle = 25f;   // a smooth falloff from the centre, not a bright disc with an edge
                    light.range = 30f;
                    light.intensity = 1.4f;   // a real pool of light on the pavement under every nearby lamp, not a blown-out white patch (3.6 was)
                    light.color = LampColor;
                    light.shadows = i < 2 ? LightShadows.Soft : LightShadows.None;   // only the two nearest cast shadows
                    light.enabled = false;
                    s_pool[i] = light;
                }
            }

            if (!on)
                foreach (Light light in s_pool)
                    light.enabled = false;
        }

        /// <summary>Moves the pooled lights to the lamps closest to the camera.</summary>
        public static void UpdatePool(Vector3 focus)
        {
            if (!On || s_pool == null || s_bulbs.Count == 0)
                return;

            if (s_order.Count != s_bulbs.Count)
            {
                s_order.Clear();
                for (int i = 0; i < s_bulbs.Count; i++)
                    s_order.Add(i);
            }

            s_order.Sort((a, b) => (s_bulbs[a] - focus).sqrMagnitude.CompareTo((s_bulbs[b] - focus).sqrMagnitude));

            for (int i = 0; i < s_pool.Length; i++)
            {
                bool used = i < s_order.Count;
                s_pool[i].enabled = used;
                if (used)
                    s_pool[i].transform.position = s_bulbs[s_order[i]] + Vector3.down * 0.15f;
            }
        }
    }

    /// <summary>
    /// Traffic lights. All signals share six bulb materials, three for each direction of travel,
    /// so switching the whole city's lights means changing six colours.
    /// </summary>
    public class TrafficSignals : MonoBehaviour
    {
        public static int Count { get; private set; }
        public float greenSeconds = 14f, amberSeconds = 3f;

        static Material[] s_bulbs;   // [axis * 3 + (0 red, 1 amber, 2 green)]
        static readonly Color[] Lit = { new Color(1f, 0.08f, 0.05f), new Color(1f, 0.6f, 0.05f), new Color(0.1f, 1f, 0.35f) };
        static readonly Color[] Unlit = { new Color(0.22f, 0.04f, 0.04f), new Color(0.22f, 0.15f, 0.03f), new Color(0.03f, 0.2f, 0.08f) };

        /// <summary>Which colour each axis is showing: 0 red, 1 amber, 2 green.</summary>
        public static readonly int[] State = { 2, 0 };

        public static void Reset()
        {
            Count = 0;
            s_bulbs = null;
        }

        static void EnsureMaterials()
        {
            if (s_bulbs != null)
                return;
            s_bulbs = new Material[6];
            for (int i = 0; i < 6; i++)
            {
                s_bulbs[i] = new Material(Prims.Mat(Color.white)) { color = Unlit[i % 3] };
                s_bulbs[i].EnableKeyword("_EMISSION");
                s_bulbs[i].SetColor("_EmissionColor", Color.black);
            }
        }

        /// <summary>A signal on a pole at the kerb. axis 0 controls east-west traffic, 1 north-south.</summary>
        public static void Build(Transform parent, Vector3 localPos, float yaw, int axis)
        {
            EnsureMaterials();
            Color metal = new Color(0.16f, 0.17f, 0.18f);

            Transform root = new GameObject("Traffic Light").transform;
            root.SetParent(parent, false);
            root.localPosition = localPos;
            root.localRotation = Quaternion.Euler(0f, yaw, 0f);

            Prims.Make(PrimitiveType.Cylinder, "Pole", root, new Vector3(0f, 2.6f, 0f), new Vector3(0.14f, 2.6f, 0.14f), metal, true, Surface.Paint);
            Prims.Box("Arm", root, new Vector3(0f, 5.1f, 1.6f), new Vector3(0.1f, 0.1f, 3.2f), metal, false, Surface.Paint);
            Prims.Box("Head", root, new Vector3(0f, 4.7f, 3.0f), new Vector3(0.34f, 1.0f, 0.28f), new Color(0.08f, 0.08f, 0.08f), false);

            for (int i = 0; i < 3; i++)
            {
                GameObject bulb = Prims.Make(PrimitiveType.Sphere, "Bulb", root, new Vector3(0.16f, 5.0f - i * 0.3f, 3.0f),
                    new Vector3(0.1f, 0.22f, 0.22f), Color.white, false);
                bulb.GetComponent<Renderer>().sharedMaterial = s_bulbs[axis * 3 + i];
            }
            Count++;
        }

        void Update()
        {
            if (s_bulbs == null)
                return;

            // one axis runs green then amber while the other waits on red, then they swap
            float cycle = (greenSeconds + amberSeconds) * 2f;
            float t = Mathf.Repeat(Time.time, cycle);
            bool firstHalf = t < greenSeconds + amberSeconds;
            float local = firstHalf ? t : t - (greenSeconds + amberSeconds);
            int moving = local < greenSeconds ? 2 : 1;
            State[0] = firstHalf ? moving : 0;
            State[1] = firstHalf ? 0 : moving;

            for (int axis = 0; axis < 2; axis++)
            {
                for (int i = 0; i < 3; i++)
                {
                    bool on = State[axis] == i;
                    Material m = s_bulbs[axis * 3 + i];
                    m.color = on ? Lit[i] : Unlit[i];
                    m.SetColor("_EmissionColor", on ? Lit[i] * 3f : Color.black);
                }
            }
        }
    }
}
