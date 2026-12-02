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
        /// <summary>The sky's cumulus: camera-facing procedural puffs (San Andreas style). The ray-marched slab below is kept in
        /// code but switched off while these are in use (ticket 138 showed it tearing into ribbons however it was tuned).</summary>
        public CloudPuffs Puffs { get; private set; }
        public bool VolumetricClouds => m_clouds != null && m_clouds.HasProperty("_Thickness") && m_clouds.shader.isSupported;

        public void BuildClouds()
        {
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
            renderer.enabled = Puffs == null;   // the puffs replace the slab; the slab stays as the fallback if their shader is missing
        }

        void Awake()
        {
            Instance = this;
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
            // sunrise at 6, sunset at 20. The sun's height carries on below the horizon (a continuous curve), so dusk, night,
            // the lamps and the moon all ease in: the old version snapped to "night" at exactly 20:00 and the whole picture
            // jumped by a quarter in one second (the ATM-06 check caught it)
            float dayFraction = (hour - 6f) / 14f;
            float elevation = Mathf.Max(-20f, Mathf.Sin(Mathf.PI * dayFraction) * 68f);

            Night01 = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-5f, 8f, elevation));
            float dusk = Mathf.Clamp01(1f - Mathf.InverseLerp(0f, 28f, elevation));
            Dusk01 = dusk * (1f - Night01);

            if (sun != null)
            {
                float azimuth = Mathf.Lerp(-110f, 110f, Mathf.Clamp01(dayFraction));
                Quaternion sunRot = Quaternion.Euler(Mathf.Max(elevation, 1.5f), azimuth, 0f);
                Color sunCol = Color.Lerp(new Color(1f, 0.46f, 0.20f), new Color(1f, 0.91f, 0.76f), Mathf.InverseLerp(2f, 34f, elevation));
                // the sun dims over 14 degrees ending just below the horizon (the sky still lights the street as it sets), so the
                // last minutes before the moon takes over fade at half the old rate instead of racing to zero
                float sunInt = Mathf.Lerp(0.05f, 1.35f, Mathf.InverseLerp(-2f, 12f, elevation));
                // moonlight: dim, blue, from a fixed direction; the sun hands over to it as it sinks from 1.5 degrees to -5
                float moon = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.5f, -5f, elevation));
                sun.transform.rotation = Quaternion.Slerp(sunRot, Quaternion.Euler(52f, 35f, 0f), moon);
                sun.color = Color.Lerp(sunCol, new Color(0.55f, 0.66f, 1f), moon);
                sun.intensity = Mathf.Lerp(sunInt, 0.16f, moon);
            }

            if (sky != null && sky.HasProperty("_NightW"))
            {
                // photographed sky: blend the panoramas and turn them so their sun matches ours
                Vector3 toSun = sun != null ? -sun.transform.forward : Vector3.up;
                sky.SetFloat("_SunAng", Mathf.Atan2(toSun.z, toSun.x));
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
            // golden hour keeps its contrast: with the sun low the shade is lit by a dimmer sky, so the long shadows read
            RenderSettings.ambientIntensity = Mathf.Lerp(1.1f, 0.8f, Night01) * (1f - 0.28f * Dusk01);

            // the lamps fade up over dusk instead of snapping on (a snap at Night01 0.45 was the evening's biggest brightness step)
            float lampLevel = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.25f, 0.65f, Night01));
            StreetLights.SetOn(lampLevel > 0.001f);
            StreetLights.SetLevel(lampLevel);
            StreetLights.SetFarLevel(Mathf.Clamp01(Night01 * 1.6f));

            if (m_clouds != null)
            {
                Color day = new Color(1f, 1f, 1f, 0.92f);
                Color cloud = Color.Lerp(day, new Color(0.10f, 0.12f, 0.18f, 0.75f), Night01);
                m_clouds.SetColor("_Color", Color.Lerp(cloud, new Color(1f, 0.62f, 0.45f, 0.9f), dusk * 0.7f * (1f - Night01)));
            }

            if (Puffs != null)
            {
                Color puffTint = Color.Lerp(Color.white, new Color(0.12f, 0.14f, 0.22f, 0.85f), Night01);
                puffTint = Color.Lerp(puffTint, new Color(1f, 0.66f, 0.48f, 1f), dusk * 0.75f * (1f - Night01));
                Weather wx = Weather.Instance;
                Vector3 toSunDir = sun != null ? -sun.transform.forward : Vector3.up;
                Puffs.SetLook(puffTint, wx != null ? wx.Cloud : 0f, wx != null ? wx.RainAmount : 0f, wx != null ? wx.StormAmount : 0f,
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
                m_nextEnvironment = now + 0.5f;   // often enough that the evening sky's light never steps visibly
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
            s_farGo = null; s_farMat = null;
            On = false;
        }

        // ---- far lamps: every lamp drawn as a glowing point between 90 and 450 m, so avenues stay readable at night ----
        static GameObject s_farGo;
        static Material s_farMat;
        /// <summary>How many lamps the far-light layer draws (0 until the first night).</summary>
        public static int FarLamps => s_farGo != null && s_farGo.activeSelf ? s_bulbs.Count : 0;
        /// <summary>For pictures and checks: the far-light object (null before the first night).</summary>
        public static GameObject FarLampObject => s_farGo;

        static void BuildFarLamps()
        {
            Shader sh = Shader.Find("PalmCity/FarLamps");
            if (sh == null || s_bulbs.Count == 0)
                return;
            int n = s_bulbs.Count;
            var verts = new Vector3[n * 4];
            var uvs = new Vector2[n * 4];
            var tris = new int[n * 6];
            for (int i = 0; i < n; i++)
            {
                for (int k = 0; k < 4; k++)
                {
                    verts[i * 4 + k] = s_bulbs[i];
                    uvs[i * 4 + k] = new Vector2(k & 1, k >> 1);
                }
                int v = i * 4, t = i * 6;
                tris[t] = v; tris[t + 1] = v + 2; tris[t + 2] = v + 1;
                tris[t + 3] = v + 1; tris[t + 4] = v + 2; tris[t + 5] = v + 3;
            }
            var mesh = new Mesh { name = "Far Lamps", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.vertices = verts; mesh.uv = uvs; mesh.triangles = tris;
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(20000f, 2000f, 20000f));
            s_farMat = new Material(sh) { name = "Far Lamps" };
            s_farMat.SetColor("_Color", LampColor);
            s_farGo = new GameObject("Far Lamps");
            s_farGo.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer mr = s_farGo.AddComponent<MeshRenderer>();
            mr.sharedMaterial = s_farMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        /// <summary>How many lamps stand between min and max metres of a point (flat distance).</summary>
        public static int BulbsBetween(Vector3 from, float min, float max)
        {
            int n = 0;
            foreach (Vector3 b in s_bulbs)
            {
                float d = Vector2.Distance(new Vector2(b.x, b.z), new Vector2(from.x, from.z));
                if (d >= min && d <= max) n++;
            }
            return n;
        }

        /// <summary>Fades the far-light layer with the dark (0 day, 1 night).</summary>
        public static void SetFarLevel(float level)
        {
            if (s_farGo == null && level > 0.01f)
                BuildFarLamps();
            if (s_farGo == null)
                return;
            s_farGo.SetActive(level > 0.01f);
            if (s_farMat != null)
                s_farMat.SetFloat("_Level", level);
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
            s_level = -1f;   // the next SetLevel re-applies the brightness after a switch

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
                    light.spotAngle = 140f;
                    light.innerSpotAngle = 70f;
                    light.range = 26f;
                    light.intensity = 3.2f;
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

        static float s_level = -1f;

        /// <summary>How bright the lamps are, 0 (off) to 1 (full night): bulbs and pooled lights fade together.</summary>
        public static void SetLevel(float level)
        {
            level = Mathf.Clamp01(level);
            if (Mathf.Abs(level - s_level) < 0.002f) return;
            s_level = level;
            if (s_bulbMaterial != null)
                s_bulbMaterial.SetColor("_EmissionColor", LampColor * (5f * level));
            if (s_pool != null)
                foreach (Light light in s_pool)
                    light.intensity = 3.2f * level;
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
