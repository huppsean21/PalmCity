using System.Collections.Generic;
using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// Real gym equipment models (CC0 "Gym and Fitness Studio" pack from 3dassets.dev, converted to OBJ under
    /// Resources/Models/Gym) placed in the Iron Grotto, with worn materials: every part gets a tiled scuff-and-grime
    /// texture over its own colour, so the kit looks used, like San Andreas's gyms, not showroom-new.
    /// Material names carry the source colour and finish: m{i}_{name}_r{rough}_k{metal}_c{rrggbb}.
    /// </summary>
    public static class GymKit
    {
        public static int Placed { get; private set; }
        public static int Missing { get; private set; }
        static readonly Dictionary<string, Material> s_mats = new Dictionary<string, Material>();
        static Texture2D s_wear;

        /// <summary>The scuffed, grimy greyscale the equipment colours sit on (white with dark blotches and scratches).</summary>
        public static Texture2D Wear
        {
            get
            {
                if (s_wear != null) return s_wear;
                const int N = 256;
                s_wear = new Texture2D(N, N, TextureFormat.RGBA32, true) { name = "Gym Wear", wrapMode = TextureWrapMode.Repeat };
                var px = new Color[N * N];
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        float u = x / (float)N, v = y / (float)N;
                        float grime = TexNoise.Fbm(u, v, 4, 4, 71);          // broad dirty patches
                        float fine = TexNoise.Fbm(u, v, 32, 2, 72);          // grain
                        float scratch = Mathf.Abs(Mathf.Sin((u * 9f + v * 2.5f + TexNoise.Value(u, v, 8, 8, 73) * 1.5f) * 31f));
                        float g = 1f - 0.30f * Mathf.SmoothStep(0.45f, 0.85f, grime) - 0.10f * fine + (scratch > 0.985f ? 0.10f : 0f);
                        g = Mathf.Clamp01(g);
                        px[y * N + x] = new Color(g, g * 0.985f, g * 0.96f, 1f);
                    }
                s_wear.SetPixels(px);
                s_wear.Apply(true);
                return s_wear;
            }
        }

        static Material MatFor(string name)
        {
            if (s_mats.TryGetValue(name, out Material m)) return m;
            Color c = new Color(0.6f, 0.6f, 0.6f); float rough = 0.6f, metal = 0f;
            foreach (string part in name.Split('_'))
            {
                if (part.Length == 7 && part[0] == 'c' && ColorUtility.TryParseHtmlString("#" + part.Substring(1), out Color cc)) c = cc;
                else if (part.Length == 3 && part[0] == 'r' && int.TryParse(part.Substring(1), out int r)) rough = r / 99f;
                else if (part.Length == 3 && part[0] == 'k' && int.TryParse(part.Substring(1), out int k)) metal = k / 99f;
            }
            bool glass = name.Contains("glass"), screen = name.Contains("screen");
            m = new Material(Shader.Find("Standard")) { name = "Gym " + name, enableInstancing = true };
            m.color = c;
            m.mainTexture = Wear;
            m.mainTextureScale = new Vector2(0.8f, 0.8f);
            // a little rougher than new: handled chrome and vinyl, chalky rubber
            m.SetFloat("_Glossiness", Mathf.Clamp01((1f - rough) * 0.85f));
            m.SetFloat("_Metallic", metal);
            if (screen)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", new Color(0.15f, 0.45f, 0.6f) * 1.2f);
            }
            if (glass)
            {
                m.SetFloat("_Mode", 3f); m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.One);
                m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha); m.SetInt("_ZWrite", 0);
                m.EnableKeyword("_ALPHAPREMULTIPLY_ON"); m.renderQueue = 3000; m.color = new Color(c.r, c.g, c.b, 0.35f);
            }
            s_mats[name] = m;
            return m;
        }

        /// <summary>Places a model (file name without "Gym_") in parent space, facing yaw; a box collider round it if solid.</summary>
        public static Transform Put(string model, Transform parent, Vector3 pos, float yaw, float scale = 1f, bool solid = true)
        {
            GameObject src = Resources.Load<GameObject>("Models/Gym/Gym_" + model);
            if (src == null) { Missing++; Debug.LogWarning("GymKit: missing model " + model); return null; }
            GameObject go = Object.Instantiate(src, parent, false);
            go.name = "Kit " + model;
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = Vector3.one * scale;
            Bounds b = new Bounds(); bool any = false;
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
            {
                Material[] ms = r.sharedMaterials;
                for (int i = 0; i < ms.Length; i++) ms[i] = MatFor(ms[i] != null ? ms[i].name : "x");
                r.sharedMaterials = ms;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
            if (solid && any)
            {
                var col = go.AddComponent<BoxCollider>();
                col.center = go.transform.InverseTransformPoint(b.center);
                Vector3 s = go.transform.InverseTransformVector(b.size);
                col.size = new Vector3(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z));
            }
            Placed++;
            return go.transform;
        }

        /// <summary>Hides a built-in primitive stand-in (renderer only: its collider and any anchors stay).</summary>
        public static void Hide(Transform t)
        {
            if (t == null) return;
            foreach (Renderer r in t.GetComponentsInChildren<Renderer>()) r.enabled = false;
        }
    }
}
