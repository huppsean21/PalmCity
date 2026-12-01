using System.Collections.Generic;
using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// Real gym equipment models (CC0 "Gym and Fitness Studio" pack from 3dassets.dev, converted to OBJ under
    /// Resources/Models/Gym) placed in the Iron Pit Gym, with worn materials: every part gets a tiled scuff-and-grime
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
                        float g = 1f - 0.30f * Step(0.45f, 0.85f, grime) - 0.10f * fine + (scratch > 0.985f ? 0.10f : 0f);
                        g = Mathf.Clamp01(g);
                        px[y * N + x] = new Color(g, g * 0.985f, g * 0.96f, 1f);
                    }
                s_wear.SetPixels(px);
                s_wear.Apply(true);
                return s_wear;
            }
        }

        /// <summary>Worn rubber floor tiles: 1 m interlocking tiles with dark seams, fleck and scuffs. halfSize = the floor's half extents (m).</summary>
        /// <summary>A smooth threshold: 0 below a, 1 above b, eased between (GLSL smoothstep). Unity's Mathf.SmoothStep(a, b, t)
        /// is an interpolation from a to b instead, which made every tile 'seam' (0.008-0.022 everywhere): body18-20's floor
        /// was the base tone times about 0.23, so black with only the fleck showing.</summary>
        static float Step(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3f - 2f * t); }

        public static Material RubberFloor(Vector2 halfSize)
        {
            const int N = 512;   // two tiles across the texture
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, true) { name = "Gym Rubber Tiles", wrapMode = TextureWrapMode.Repeat, anisoLevel = 4 };
            var px = new Color[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float u = x / (float)N, v = y / (float)N;
                    float tu = Mathf.Repeat(u * 2f, 1f), tv = Mathf.Repeat(v * 2f, 1f);
                    float edge = Mathf.Min(Mathf.Min(tu, 1f - tu), Mathf.Min(tv, 1f - tv));
                    // a jigsaw-ish join: the seam wobbles a little
                    float wob = 0.006f * Mathf.Sin((tu + tv) * 6.283f * 6f);
                    float seam = Step(0.008f, 0.022f, edge + wob);   // ~2-4 cm joins: thick enough to survive mip-mapping at room distance
                    float fleck = TexNoise.Hash(x, y, 91) > 0.92f ? 0.09f : 0f;          // coloured EPDM fleck
                    float scuff = TexNoise.Fbm(u, v, 6, 4, 92);
                    float tileShade = 0.74f + 0.4f * TexNoise.Hash(Mathf.FloorToInt(u * 2f), Mathf.FloorToInt(v * 2f), 93);
                    float g = (0.40f + 0.07f * TexNoise.Fbm(u, v, 48, 2, 94)) * tileShade;   // charcoal, as gym rubber reads under tubes
                    float lip = Step(0.022f, 0.03f, edge + wob) * (1f - Step(0.03f, 0.045f, edge + wob));   // the raised, lighter edge beside each join
                    g += 0.07f * Step(0.55f, 0.8f, scuff);                  // chalky, worn patches
                    g = g * Mathf.Lerp(0.22f, 1f, seam) + fleck + 0.12f * lip;
                    px[y * N + x] = new Color(g * 0.98f, g, g * 1.04f, 1f);
                }
            tex.SetPixels(px); tex.Apply(true);
            var m = new Material(Shader.Find("Standard")) { name = "Gym Rubber Floor" };
            m.mainTexture = tex;
            m.mainTextureScale = new Vector2(halfSize.x, halfSize.y);   // box top face spans the floor: halfSize repeats = 1 m tiles
            m.SetFloat("_Glossiness", 0.28f);   // a little sheen so the tiles catch the tube light
            return m;
        }

        /// <summary>A vinyl training mat in a colour, with the wear texture.</summary>
        public static Material MatMaterial(Color c)
        {
            var m = new Material(Shader.Find("Standard")) { name = "Gym Training Mat" };
            m.color = c; m.mainTexture = Wear; m.mainTextureScale = new Vector2(1.5f, 0.8f);
            m.SetFloat("_Glossiness", 0.35f);
            return m;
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
