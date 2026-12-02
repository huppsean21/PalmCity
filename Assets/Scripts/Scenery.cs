using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// Far-off scenery: a ring of dry hills across the water, so the distance fades into smoggy ridgelines
    /// like the hills behind Los Santos instead of an empty horizon. One mesh, no collider, no shadows.
    /// </summary>
    public static class Scenery
    {
        public static GameObject Hills { get; private set; }

        public static GameObject BuildHills(Transform parent, int seed, float inner = 620f, float outer = 1500f, float heightScale = 1f, bool square = false)
        {
            int segments = square ? 640 : 320;
            const int rings = 28;
            var rng = new System.Random(seed + 77);
            float ox = (float)rng.NextDouble() * 100f, oy = (float)rng.NextDouble() * 100f;
            var verts = new Vector3[(segments + 1) * (rings + 1)];
            var uvs = new Vector2[verts.Length];
            var colors = new Color[verts.Length];
            for (int s = 0; s <= segments; s++)
            {
                float a = s / (float)segments * Mathf.PI * 2f;
                float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                // some stretches are low so the open sea shows between ranges
                float range = Mathf.Clamp01(Mathf.PerlinNoise(ox + ca * 1.6f, oy + sa * 1.6f) * 1.9f - 0.45f);
                for (int r = 0; r <= rings; r++)
                {
                    float t = r / (float)rings;
                    // round the old island; square round the whole map, so the corners are as far off as the sides
                    float radius = Mathf.Lerp(inner, outer, t) / (square ? Mathf.Max(Mathf.Abs(ca), Mathf.Abs(sa)) : 1f);
                    float x = ca * radius, z = sa * radius;
                    float ridge = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t * 1.25f));                      // rises from the shore, falls away behind
                    float n = Mathf.PerlinNoise(ox + x * 0.004f, oy + z * 0.004f) * 0.65f
                            + Mathf.PerlinNoise(ox + x * 0.013f, oy + z * 0.013f) * 0.25f
                            + Mathf.PerlinNoise(ox + x * 0.04f, oy + z * 0.04f) * 0.10f;
                    float h = -6f + ridge * (20f + 210f * range * n) * heightScale;
                    if (r == 0) h = -6f;
                    int i = s * (rings + 1) + r;
                    verts[i] = new Vector3(x, h, z);
                    uvs[i] = new Vector2(x / 60f, z / 60f);
                    // greener in the folds low down, bleached and rocky up top
                    float up = Mathf.Clamp01(h / (160f * heightScale));
                    colors[i] = Color.Lerp(new Color(0.62f, 0.62f, 0.46f), new Color(0.80f, 0.72f, 0.58f), up);
                }
            }
            var tris = new int[segments * rings * 6];
            int k = 0;
            for (int s = 0; s < segments; s++)
                for (int r = 0; r < rings; r++)
                {
                    int a0 = s * (rings + 1) + r, a1 = a0 + 1, b0 = a0 + rings + 1, b1 = b0 + 1;
                    tris[k++] = a0; tris[k++] = a1; tris[k++] = b0;
                    tris[k++] = b0; tris[k++] = a1; tris[k++] = b1;
                }
            var mesh = new Mesh { name = "Distant Hills" };
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.colors = colors;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            Hills = new GameObject("Distant Hills");
            Hills.transform.SetParent(parent, false);
            Hills.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = Hills.AddComponent<MeshRenderer>();
            var hillMat = Prims.CopyOf(Prims.Mat(new Color(0.70f, 0.66f, 0.52f), Surface.Grass), "Hills");
            AddMacro(hillMat, 0.06f);
            // far mountains get a thinner haze of their own, so the ridgelines still show through the smog
            Shader far = Resources.Load<Shader>("Shaders/FarHills");
            if (square && far != null && far.isSupported)
            {
                Texture main = hillMat.mainTexture;
                Vector2 tiling = hillMat.mainTextureScale;
                Material src = hillMat;
                hillMat = new Material(far) { name = "Far Hills", color = Color.white };
                hillMat.mainTexture = main;
                hillMat.mainTextureScale = tiling;
                hillMat.SetTexture("_DetailAlbedoMap", MacroTexture);
                hillMat.SetFloat("_HazeScale", 0.33f);
                Prims.RegisterCopy(hillMat, src);
            }
            mr.sharedMaterial = hillMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return Hills;
        }
    

        static Texture2D macro;

        /// <summary>
        /// Big soft patches of dry scrub, darker dirt and bleached sand, laid over a ground material as a
        /// Standard-shader detail map on the raw mesh UVs, so wide ground stops reading as one flat colour
        /// and the photo texture's repeat is broken up from the air. 0.5 grey is neutral (detail x2).
        /// </summary>
        public static Texture2D MacroTexture
        {
            get
            {
                if (macro != null) return macro;
                const int n = 256;
                macro = new Texture2D(n, n, TextureFormat.RGB24, true) { name = "Ground Macro", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 2 };
                var px = new Color[n * n];
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float u = x / (float)n, v = y / (float)n;
                        float a = Tile(u, v, 4, 11) * 0.6f + Tile(u, v, 9, 23) * 0.3f + Tile(u, v, 23, 5) * 0.1f;
                        float b = Tile(u, v, 6, 41) * 0.7f + Tile(u, v, 17, 3) * 0.3f;
                        Color c = new Color(0.5f, 0.5f, 0.5f);
                        float scrub = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 0.75f, a));          // dry brush
                        float dirt = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.58f, 0.78f, b));           // trodden darker dirt
                        float pale = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.40f, 0.22f, a));           // bleached
                        c = Color.Lerp(c, new Color(0.36f, 0.38f, 0.27f), scrub * 0.85f);
                        c = Color.Lerp(c, new Color(0.40f, 0.36f, 0.30f), dirt * 0.6f);
                        c = Color.Lerp(c, new Color(0.56f, 0.55f, 0.52f), pale * 0.6f);
                        px[y * n + x] = c;
                    }
                macro.SetPixels(px);
                macro.Apply(true);
                return macro;
            }
        }

        // smooth value noise that wraps every 1 unit of uv
        static float Tile(float u, float v, int cells, int seed)
        {
            float x = u * cells, y = v * cells;
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy);
            float h(int i, int j) => TexNoise.Hash(((i % cells) + cells) % cells, ((j % cells) + cells) % cells, seed);
            return Mathf.Lerp(Mathf.Lerp(h(x0, y0), h(x0 + 1, y0), fx), Mathf.Lerp(h(x0, y0 + 1), h(x0 + 1, y0 + 1), fx), fy);
        }

        public static void AddMacro(Material m, float tiling)
        {
            if (m == null || !m.HasProperty("_DetailAlbedoMap")) return;
            m.SetTexture("_DetailAlbedoMap", MacroTexture);
            m.SetTextureScale("_DetailAlbedoMap", new Vector2(tiling, tiling));
            m.SetFloat("_UVSec", 0f);
            m.EnableKeyword("_DETAIL_MULX2");
        }

        /// <summary>
        /// The beach: its own material with the macro patches, and a band of darker damp sand at the waterline.
        /// </summary>
        public static void DressBeach(Transform parent, GameObject beach, float island, Color sand)
        {
            var r = beach.GetComponent<Renderer>();
            var m = Prims.CopyOf(r.sharedMaterial, "Beach Sand");
            AddMacro(m, 3f);
            r.sharedMaterial = m;

            Color damp = new Color(sand.r * 0.58f, sand.g * 0.54f, sand.b * 0.48f);
            Material dampMat = null;
            const float w = 14f;
            float h = island / 2f - w / 2f;
            for (int i = 0; i < 4; i++)
            {
                bool alongX = i < 2;
                float sgn = i % 2 == 0 ? 1f : -1f;
                Vector3 pos = alongX ? new Vector3(0f, -0.04f, sgn * h) : new Vector3(sgn * h, -0.04f, 0f);
                Vector3 size = alongX ? new Vector3(island, 0.02f, w) : new Vector3(w, 0.02f, island - 2f * w);
                var strip = Prims.Box("Damp Sand", parent, pos, size, damp, false, Surface.Sand, size.x / 6f, size.z / 6f);
                var sr = strip.GetComponent<Renderer>();
                if (dampMat == null) { dampMat = Prims.CopyOf(sr.sharedMaterial, "Damp Sand"); AddMacro(dampMat, 2f); }
                sr.sharedMaterial = dampMat;
                sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        public static int BeachPlants { get; private set; }

        /// <summary>
        /// Clumps of palms and dry scrub out on the sand between the city and the water, so the beach reads as
        /// coast rather than an empty slab from the air. Own random numbers; nothing else in the layout moves.
        /// </summary>
        public static void PlantBeach(Transform parent, float citySize, float island, int seed)
        {
            BeachPlants = 0;
            var rng = new System.Random(seed + 4242);
            var holder = new GameObject("Beach Plants").transform;
            holder.SetParent(parent, false);
            float inner = citySize / 2f + 8f, outer = island / 2f - 18f;
            for (int c = 0; c < 70; c++)
            {
                // a clump centre somewhere in the beach band, on any of the four sides
                int side = rng.Next(4);
                float along = Mathf.Lerp(-outer, outer, (float)rng.NextDouble());
                float across = Mathf.Lerp(inner, outer, (float)rng.NextDouble());
                Vector3 centre = side switch
                {
                    0 => new Vector3(along, 0f, across),
                    1 => new Vector3(along, 0f, -across),
                    2 => new Vector3(across, 0f, along),
                    _ => new Vector3(-across, 0f, along),
                };
                bool palms = rng.NextDouble() < 0.45;
                int n = palms ? rng.Next(2, 5) : rng.Next(3, 8);
                var clump = new GameObject(palms ? "Palm Clump" : "Scrub").transform;
                clump.SetParent(holder, false);
                for (int i = 0; i < n; i++)
                {
                    Vector3 p = centre + new Vector3((float)rng.NextDouble() * 10f - 5f, -0.05f, (float)rng.NextDouble() * 10f - 5f);
                    if (Mathf.Abs(p.x) < inner && Mathf.Abs(p.z) < inner) continue;
                    if (Mathf.Abs(p.x) > outer || Mathf.Abs(p.z) > outer) continue;
                    if (palms) Foliage.CreatePalm(clump, p, rng);
                    else Foliage.CreateBush(clump, p, rng);
                    BeachPlants++;
                }
                Grit.Cull(clump, 0.012f);
            }
        }
    }
}
