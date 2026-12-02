using System.Collections.Generic;
using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// The sky's cumulus, drawn the way San Andreas does it: camera-facing impostor puffs. Every puff is a quad carrying a
    /// procedurally generated, self-shaded cloud sprite (a cauliflower heap, billowed all around, no flat cuts, lit tops
    /// over a darker belly, a thin silver rim), placed in irregular heaps on a high dome around the camera. All textures are generated here; nothing is imported.
    /// </summary>
    public class CloudPuffs : MonoBehaviour
    {
        public const int TileW = 256, TileH = 256, Variants = 4;
        const float Aspect = 1f;          // square tile: a heap, not a wide pancake
        const float DomeRadius = 1900f;

        public int PuffCount { get; private set; }
        public int ClusterCount { get; private set; }
        /// <summary>Mean brightness of the sprite's upper third minus its lower third (inside the cloud): the baked shading.</summary>
        public float BakedShading { get; private set; }
        public Material Material { get; private set; }
        public float VisibleShare { get; private set; }

        struct Puff { public Vector3 dir; public float radius, width, height, draw, bright, haze; public int variant; }
        readonly List<Puff> m_puffs = new List<Puff>();
        MeshRenderer m_renderer;
        float m_lastCover = -1f, m_lastDark = -1f;

        public static CloudPuffs Build(Transform parent)
        {
            Shader shader = Resources.Load<Shader>("Shaders/CloudPuff");
            if (shader == null || !shader.isSupported)
                return null;
            var go = new GameObject("Cloud Puffs");
            go.transform.SetParent(parent, false);
            var puffs = go.AddComponent<CloudPuffs>();
            puffs.Create(shader);
            return puffs;
        }

        void Create(Shader shader)
        {
            Texture2D atlas = BuildAtlas(out float shading);
            BakedShading = shading;
            Material = new Material(shader) { mainTexture = atlas, name = "Cloud Puff" };
            Place();
            var mf = gameObject.AddComponent<MeshFilter>();
            mf.sharedMesh = BuildMesh();
            m_renderer = gameObject.AddComponent<MeshRenderer>();
            m_renderer.sharedMaterial = Material;
            m_renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            m_renderer.receiveShadows = false;
            m_renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            m_renderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        }

        // ---------------------------------------------------------------- the sprites

        static float Hash(int ix, int iy, int seed)
        {
            uint h = unchecked((uint)(ix * 374761393 + iy * 668265263 + seed * 1442695041));
            h = unchecked((h ^ (h >> 13)) * 1274126177u);
            return ((h ^ (h >> 16)) & 0xFFFFFF) / 16777215f;
        }

        static float ValueNoise(float u, float v, int per, int seed)
        {
            float x = u * per, y = v * per;
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy);
            int xa = ((x0 % per) + per) % per, xb = (xa + 1) % per, ya = ((y0 % per) + per) % per, yb = (ya + 1) % per;
            float a = Hash(xa, ya, seed), b = Hash(xb, ya, seed), c = Hash(xa, yb, seed), d = Hash(xb, yb, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        static float Fbm(float u, float v, int per, int octaves, int seed)
        {
            float s = 0f, a = 0.5f, t = 0f;
            for (int i = 0; i < octaves; i++) { s += ValueNoise(u, v, per, seed + i * 31) * a; t += a; a *= 0.5f; per *= 2; }
            return s / t;
        }

        struct Lobe { public float x, y, r; }

        /// <summary>One cumulus sprite: a cauliflower heap of lobes, billowed on every side (no straight cut on the top
        /// or the base). Ticket 171's wide 512x192 tiles with a hard base ramp read as paper half-domes hung in a V.</summary>
        static void PaintPuff(Color[] atlas, int atlasW, int ox, int oy, int seed, out float topLum, out float baseLum)
        {
            var rng = new System.Random(seed);
            float R(float lo, float hi) { return lo + (float)rng.NextDouble() * (hi - lo); }
            var lobes = new List<Lobe>();
            // core mass
            int nCore = rng.Next(8, 12);
            for (int i = 0; i < nCore; i++)
            {
                float ang = R(0f, 6.283f), dist = R(0f, 0.28f);
                lobes.Add(new Lobe { x = Mathf.Cos(ang) * dist, y = 0.42f + Mathf.Sin(ang) * dist * 0.55f, r = R(0.20f, 0.34f) });
            }
            // upper billows (the cauliflower top)
            int nTop = rng.Next(10, 16);
            for (int i = 0; i < nTop; i++)
            {
                float ang = R(-0.2f, 3.34f), dist = R(0.12f, 0.46f);
                lobes.Add(new Lobe { x = Mathf.Cos(ang) * dist * 0.85f, y = 0.52f + Mathf.Abs(Mathf.Sin(ang)) * dist * 0.55f, r = R(0.12f, 0.22f) });
            }
            // side and lower billows, hanging past the core so the base is scalloped, not a knife-cut
            int nLow = rng.Next(10, 15);
            for (int i = 0; i < nLow; i++)
            {
                float ang = R(3.0f, 6.5f), dist = R(0.10f, 0.44f);
                lobes.Add(new Lobe { x = Mathf.Cos(ang) * dist * 0.9f, y = 0.30f + Mathf.Sin(ang) * dist * 0.35f, r = R(0.11f, 0.20f) });
            }

            Vector3 L = new Vector3(0f, 0.82f, 0.57f).normalized;
            Color lit = new Color(1f, 0.985f, 0.95f), dark = new Color(0.46f, 0.52f, 0.62f);
            float topSum = 0f, baseSum = 0f; int topN = 0, baseN = 0;
            int nLobes = lobes.Count;
            for (int py = 0; py < TileH; py++)
                for (int px = 0; px < TileW; px++)
                {
                    float X = ((px + 0.5f) / TileW * 2f - 1f) * Aspect;
                    float Y = (TileH - py - 0.5f) / TileH;
                    float f3 = 0f, wDiff = 0f, wH = 0f, wSum = 0f;
                    for (int k = 0; k < nLobes; k++)
                    {
                        Lobe lb = lobes[k];
                        float dx = X - lb.x, dy = Y - lb.y;
                        float d2 = dx * dx + dy * dy + 1e-5f;
                        float q = lb.r * lb.r / d2;
                        float w = q * q * q;
                        f3 += w;
                        float z = Mathf.Sqrt(Mathf.Max(0f, lb.r * lb.r - d2)) / lb.r;
                        float nx = dx / lb.r, ny = dy / lb.r * 0.8f;
                        float nl = Mathf.Sqrt(nx * nx + ny * ny + z * z) + 1e-6f;
                        float diff = Mathf.Clamp01((ny * L.y + z * L.z) / nl);
                        wDiff += w * diff; wH += w * Mathf.Clamp(ny, -1f, 1f); wSum += w;
                    }
                    float f = Mathf.Pow(f3, 1f / 3f);
                    float u = (px + 0.5f) / TileW, v = (py + 0.5f) / TileH;
                    f *= 1f + 0.55f * (Fbm(u, v, 18, 5, seed * 13 + 3) - 0.5f);
                    // soft coverage field: 0.5 sits on the silhouette (f ~ 1); the shader sharpens it to one pixel
                    float cover = Mathf.Clamp01((f - 0.82f) / 0.36f);
                    // a little lift off the bottom of the tile, wrinkled so it is not a straight edge
                    float baseNoise = Fbm(u * 1.4f, 0.02f, 12, 3, seed * 7 + 5);
                    cover *= Mathf.SmoothStep(0f, 1f, (Y - 0.02f + 0.05f * (baseNoise - 0.5f)) / 0.10f);

                    float diffuse = wDiff / Mathf.Max(wSum, 1e-6f);
                    float ly = wH / Mathf.Max(wSum, 1e-6f);
                    float globalLight = Mathf.Clamp01(0.28f + 0.85f * Mathf.Pow(Mathf.Clamp01(Y / 0.70f), 0.8f));
                    diffuse = 0.5f * diffuse + 0.5f * globalLight;
                    float shade = 0.10f + 0.90f * Mathf.Pow(diffuse, 1.15f);
                    shade *= 0.48f + 0.52f * Mathf.Pow(Mathf.Clamp01(Y / 0.65f), 0.7f);
                    shade *= 0.88f + 0.12f * Mathf.Clamp01(ly * 0.5f + 0.5f);
                    float depth = Mathf.Clamp(f - 1f, 0f, 1.5f) / 1.5f;
                    shade = Mathf.Clamp01(0.9f * shade + 0.10f * Mathf.Sqrt(depth));
                    Color c = Color.Lerp(dark, lit, shade);
                    float rim = Mathf.Pow(Mathf.Clamp01(1f - (f - 1f) / 0.22f), 1.5f) * (0.35f + 0.65f * Mathf.Clamp01(Y / 0.5f));
                    c = Color.Lerp(c, new Color(1f, 1f, 0.99f), 0.85f * rim);
                    c.a = cover;
                    atlas[(oy + py) * atlasW + ox + px] = c;

                    if (f > 1.02f)
                    {
                        float lum = c.r * 0.2126f + c.g * 0.7152f + c.b * 0.0722f;
                        if (Y > 0.58f) { topSum += lum; topN++; }
                        else if (Y < 0.32f) { baseSum += lum; baseN++; }
                    }
                }
            topLum = topN > 0 ? topSum / topN : 0f;
            baseLum = baseN > 0 ? baseSum / baseN : 0f;
        }

        static Texture2D BuildAtlas(out float shading)
        {
            const int cols = 2;
            int w = TileW * cols, h = TileH * (Variants / cols);
            var px = new Color[w * h];
            for (int i = 0; i < px.Length; i++) px[i] = new Color(1f, 1f, 1f, 0f);
            float top = 0f, bot = 0f;
            for (int v = 0; v < Variants; v++)
            {
                PaintPuff(px, w, (v % cols) * TileW, (v / cols) * TileH, 300 + v, out float t, out float b);
                top += t; bot += b;
            }
            shading = (top - bot) / Variants;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = "Cloud Puff Atlas" };
            tex.SetPixels(px);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Trilinear;
            tex.anisoLevel = 4;
            tex.Apply(true);
            return tex;
        }

        // ---------------------------------------------------------------- the sky

        /// <summary>Irregular heaps on a dome: golden-angle azimuths (not a regular ring, which read as bunting), mixed
        /// elevations, each cluster a stack of overlapping puffs rather than a single flat sprite.</summary>
        void Place()
        {
            var rng = new System.Random(4242);
            float R(float lo, float hi) { return lo + (float)rng.NextDouble() * (hi - lo); }
            const int clusters = 24;
            ClusterCount = clusters;
            for (int c = 0; c < clusters; c++)
            {
                float az = (c * 137.508f + R(-14f, 14f)) % 360f;   // golden angle, jittered
                if (az < 0f) az += 360f;
                float u = R(0f, 1f);
                float el = u < 0.38f ? R(10f, 22f) : u < 0.84f ? R(24f, 46f) : R(48f, 62f);
                int n = 5 + rng.Next(8);
                float baseWidth = Mathf.Lerp(28f, 16f, Mathf.InverseLerp(10f, 62f, el));
                for (int i = 0; i < n; i++)
                {
                    float a = az + (i == 0 ? 0f : R(-9f, 9f));
                    float e = Mathf.Clamp(el + (i == 0 ? 0f : R(-5f, 8f)), 8f, 66f);
                    float radius = DomeRadius + R(-260f, 260f);
                    float widthDeg = baseWidth * R(0.55f, 1.15f) * (i == 0 ? 1f : R(0.55f, 0.9f));
                    float width = radius * 2f * Mathf.Tan(widthDeg * 0.5f * Mathf.Deg2Rad);
                    float height = width * R(0.75f, 1.15f);   // heaps, not wide strips
                    float elr = e * Mathf.Deg2Rad, azr = a * Mathf.Deg2Rad;
                    Vector3 dir = new Vector3(Mathf.Cos(elr) * Mathf.Sin(azr), Mathf.Sin(elr), Mathf.Cos(elr) * Mathf.Cos(azr));
                    m_puffs.Add(new Puff
                    {
                        dir = dir,
                        radius = radius,
                        width = width,
                        height = height,
                        draw = R(0.02f, 0.35f),
                        bright = R(0.88f, 1.08f),
                        haze = R(0.7f, 1.15f),
                        variant = rng.Next(Variants)
                    });
                }
            }
            PuffCount = m_puffs.Count;
        }

        Mesh BuildMesh()
        {
            int n = m_puffs.Count;
            var verts = new Vector3[n * 4]; var uv0 = new Vector4[n * 4]; var uv1 = new Vector2[n * 4]; var col = new Color[n * 4];
            var tris = new int[n * 6];
            for (int i = 0; i < n; i++)
            {
                Puff p = m_puffs[i];
                Vector3 centre = p.dir * p.radius;
                int tx = p.variant % 2, ty = p.variant / 2;
                for (int k = 0; k < 4; k++)
                {
                    float lx = (k & 1), ly = (k >> 1);
                    verts[i * 4 + k] = centre;
                    uv0[i * 4 + k] = new Vector4((tx + lx) * 0.5f, (ty + ly) * 0.5f, lx, ly);
                    uv1[i * 4 + k] = new Vector2((lx - 0.5f) * p.width, (ly - 0.35f) * p.height);
                    col[i * 4 + k] = new Color(p.draw, p.bright, p.haze, 1f);
                }
                int b = i * 4;
                tris[i * 6 + 0] = b; tris[i * 6 + 1] = b + 2; tris[i * 6 + 2] = b + 1;
                tris[i * 6 + 3] = b + 1; tris[i * 6 + 4] = b + 2; tris[i * 6 + 5] = b + 3;
            }
            var mesh = new Mesh { name = "Cloud Puffs", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.vertices = verts; mesh.SetUVs(0, new List<Vector4>(uv0)); mesh.SetUVs(1, new List<Vector2>(uv1)); mesh.colors = col; mesh.triangles = tris;
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(1e6f, 1e6f, 1e6f));
            return mesh;
        }

        // ---------------------------------------------------------------- per frame

        /// <summary>Colour, weather and the sun's direction. Called by the clock whenever it re-lights the world.</summary>
        public void SetLook(Color tint, float cloudiness, float rain, float storm, Vector3 toSun, Color sunTint)
        {
            if (Material == null) return;
            // clear sky shows about half the puffs; overcast shows all of them and darker
            float cover = Mathf.Lerp(0.50f, 1.1f, Mathf.Clamp01(cloudiness));
            float dark = Mathf.Clamp01(0.55f * cloudiness + 0.25f * rain + 0.45f * storm);
            if (!Mathf.Approximately(cover, m_lastCover)) { Material.SetFloat("_Cover", cover); m_lastCover = cover; }
            if (!Mathf.Approximately(dark, m_lastDark)) { Material.SetFloat("_Dark", dark); m_lastDark = dark; }
            Material.SetColor("_Color", tint);
            Material.SetVector("_SunDir", new Vector4(toSun.x, toSun.y, toSun.z, 0f));
            Material.SetColor("_SunTint", sunTint);
            VisibleShare = Mathf.Clamp01((cover) );
        }
    }
}
