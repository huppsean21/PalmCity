using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PalmCity
{
    /// <summary>
    /// The cheap half of night lighting: additive pools of light on the pavement under every street lamp,
    /// headlight throws and lamp faces on every car, and red tail lights. Only the few lamps nearest the
    /// camera get a real Light (StreetLights); these fake the rest so whole streets read as lit after dark.
    /// </summary>
    public static class NightLights
    {
        static Material s_lampPool, s_lampPoolWalk, s_headPool, s_headLamp, s_tailLamp;
        static readonly List<GameObject> s_objects = new List<GameObject>();   // switched off by day (not just their renderers: car LOD code toggles those)
        static float s_level = -1f;

        public static int LampPools { get; private set; }
        public static int CarsLit { get; private set; }
        public static float Level => Mathf.Max(0f, s_level);
        public static bool ShaderOk => Pool(ref s_lampPool, new Color(1f, 0.74f, 0.42f), 0f) != null && s_lampPool.shader.name == "PalmCity/LightPool";

        public static void Reset()
        {
            s_lampPool = s_lampPoolWalk = s_headPool = s_headLamp = s_tailLamp = null;
            s_objects.Clear();
            s_level = -1f;
            LampPools = 0;
            CarsLit = 0;
            Spills = 0;
            s_spills.Clear();
        }

        static Material Pool(ref Material m, Color color, float shape)
        {
            if (m != null)
                return m;
            Shader shader = Resources.Load<Shader>("Shaders/LightPool");
            if (shader == null || !shader.isSupported)
                return null;
            m = new Material(shader) { name = "Light Pool", enableInstancing = true };
            m.SetColor("_Color", color);
            m.SetFloat("_Shape", shape);
            m.SetFloat("_Intensity", 0f);
            return m;
        }

        static Material Lamp(ref Material m, Color color)
        {
            if (m != null)
                return m;
            m = new Material(Prims.Mat(color)) { name = "Car Lamp " + color };
            m.color = color;
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", Color.black);
            return m;
        }

        static GameObject Quad(string name, Transform parent, Vector3 pos, Quaternion rot, Vector3 scale, Material mat)
        {
            GameObject q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = name;
            Object.Destroy(q.GetComponent<Collider>());
            q.transform.SetParent(parent, false);
            q.transform.localPosition = pos;
            q.transform.localRotation = rot;
            q.transform.localScale = scale;
            var r = q.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return q;
        }

        /// <summary>
        /// A warm pool under a lamp head: one quad at road level, and one at pavement level that stops at the kerb
        /// (lamp-local: the lamp stands on the pavement, its arm reaching +z over the road; kerbZ is where the pavement ends).
        /// </summary>
        public static void AddLampPool(Transform lamp, Vector3 headLocal, float kerbZ, float curb)
        {
            const float size = 16f;
            Material road = Pool(ref s_lampPool, new Color(1f, 0.74f, 0.42f), 0f);
            if (road == null)
                return;
            if (s_lampPoolWalk == null)
            {
                s_lampPoolWalk = new Material(road) { name = "Light Pool Pavement" };
                s_lampPoolWalk.SetFloat("_ClipV", 0.5f + (kerbZ - headLocal.z) / size);
            }
            var rot = Quaternion.Euler(90f, 0f, 0f);
            foreach (GameObject q in new[]
            {
                Quad("Lamp Pool", lamp, new Vector3(headLocal.x, 0.03f - curb, headLocal.z), rot, new Vector3(size, size, 1f), road),
                Quad("Lamp Pool Pavement", lamp, new Vector3(headLocal.x, 0.03f, headLocal.z), rot, new Vector3(size, size, 1f), s_lampPoolWalk),
            })
            {
                q.SetActive(s_level > 0.01f);
                s_objects.Add(q);
            }
            LampPools++;
        }

        static readonly Dictionary<Color, Material> s_spills = new Dictionary<Color, Material>();
        public static int Spills { get; private set; }

        /// <summary>Light from a lit shop window falling on the pavement in front of it (parent-local, flat on the ground at pos.y).</summary>
        public static void AddSpill(Transform parent, Vector3 pos, float width, float depth, Vector3 outward, Color glow)
        {
            if (!s_spills.TryGetValue(glow, out Material m) || m == null)
            {
                Material none = null;
                Material basePool = Pool(ref none, new Color(Mathf.Min(1f, glow.r * 0.7f), Mathf.Min(1f, glow.g * 0.7f), Mathf.Min(1f, glow.b * 0.7f)), 0f);
                if (basePool == null)
                    return;
                m = basePool;
                m.name = "Shop Spill";
                s_spills[glow] = m;
            }
            GameObject q = Quad("Shop Spill", parent, pos + Vector3.up * 0.03f, Quaternion.LookRotation(Vector3.down, outward), new Vector3(width, depth, 1f), m);
            q.SetActive(s_level > 0.01f);
            s_objects.Add(q);
            Spills++;
        }

        /// <summary>Head and tail lamps and a headlight throw on the road ahead of a car (car-local, size = body box).</summary>
        /// <param name="alwaysOn">traffic keeps its lights on after dark; a parked car's lights are switched by the car itself (on while someone drives it)</param>
        public static GameObject AddCar(Transform car, Vector3 size, bool alwaysOn = true)
        {
            Material pool = Pool(ref s_headPool, new Color(1f, 0.93f, 0.78f), 1f);
            if (pool == null)
                return null;
            Material head = Lamp(ref s_headLamp, new Color(1f, 0.97f, 0.9f));
            Material tail = Lamp(ref s_tailLamp, new Color(0.7f, 0.05f, 0.04f));
            // the real front and back of the model, from its meshes' bounds in the car's own space
            float front = size.z * 0.5f, back = -size.z * 0.5f, hx = size.x * 0.5f;
            bool any = false;
            foreach (MeshFilter mf in car.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null) continue;
                Bounds b = mf.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 c = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    Vector3 l = car.InverseTransformPoint(mf.transform.TransformPoint(c));
                    if (!any) { front = l.z; back = l.z; hx = Mathf.Abs(l.x); any = true; }
                    front = Mathf.Max(front, l.z); back = Mathf.Min(back, l.z); hx = Mathf.Max(hx, Mathf.Abs(l.x));
                }
            }
            hx = Mathf.Min(hx, size.x * 0.6f);
            float hz = front;
            Transform root = new GameObject("Night Lights").transform;
            root.SetParent(car, false);
            root.gameObject.SetActive(alwaysOn && s_level > 0.01f);
            if (alwaysOn)
                s_objects.Add(root.gameObject);
            for (int side = -1; side <= 1; side += 2)
            {
                Quad("Headlamp", root, new Vector3(side * hx * 0.66f, 0.72f, hz + 0.02f), Quaternion.Euler(0f, 180f, 0f), new Vector3(0.30f, 0.13f, 1f), head);
                Quad("Tail Lamp", root, new Vector3(side * hx * 0.70f, 0.85f, back - 0.03f), Quaternion.identity, new Vector3(0.26f, 0.12f, 1f), tail);
            }
            Quad("Headlight Throw", root, new Vector3(0f, 0.05f, hz + 8.5f), Quaternion.Euler(90f, 0f, 0f), new Vector3(6f, 17f, 1f), pool);
            CarsLit++;
            return root.gameObject;
        }

        /// <summary>Called by the day/night cycle every frame with how dark it is (0 day .. 1 night).</summary>
        public static void SetLevel(float night)
        {
            float level = Mathf.Clamp01(Mathf.InverseLerp(0.35f, 0.8f, night));
            if (Mathf.Abs(level - s_level) < 0.01f)
                return;
            bool wasOn = s_level > 0.01f, on = level > 0.01f;
            s_level = level;
            if (s_lampPool != null) s_lampPool.SetFloat("_Intensity", 0.42f * level);
            if (s_lampPoolWalk != null) s_lampPoolWalk.SetFloat("_Intensity", 0.42f * level);
            if (s_headPool != null) s_headPool.SetFloat("_Intensity", 0.75f * level);
            foreach (Material m in s_spills.Values)
                if (m != null) m.SetFloat("_Intensity", 0.6f * level);
            if (s_headLamp != null) s_headLamp.SetColor("_EmissionColor", new Color(1f, 0.95f, 0.85f) * (4f * level));
            if (s_tailLamp != null) s_tailLamp.SetColor("_EmissionColor", new Color(1f, 0.05f, 0.03f) * (2.5f * level));
            if (wasOn != on)
            {
                s_objects.RemoveAll(o => o == null);
                foreach (GameObject o in s_objects)
                    o.SetActive(on);
            }
        }
    }
}
