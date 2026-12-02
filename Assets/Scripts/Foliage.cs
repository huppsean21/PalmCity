using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PalmCity
{
    /// <summary>
    /// Trees, palms and bushes built as real meshes: tapered, bent trunks with branches, and
    /// foliage made of many small cards carrying a cut-out leaf texture. A handful of variants
    /// are generated once and shared by every tree in the city.
    /// </summary>
    public static class Foliage
    {
        class Variant
        {
            public Mesh trunk, leaves;
            public float height;
        }

        class MeshData
        {
            public readonly List<Vector3> v = new List<Vector3>();
            public readonly List<Vector3> n = new List<Vector3>();
            public readonly List<Vector2> uv = new List<Vector2>();
            public readonly List<Color> c = new List<Color>();
            public readonly List<int> t = new List<int>();

            public int Add(Vector3 pos, Vector3 normal, Vector2 texcoord, Color color)
            {
                v.Add(pos); n.Add(normal); uv.Add(texcoord); c.Add(color);
                return v.Count - 1;
            }

            /// <summary>Adds a triangle, flipping it if needed so it faces the given direction.</summary>
            public void Tri(int a, int b, int d, Vector3 outward)
            {
                Vector3 face = Vector3.Cross(v[b] - v[a], v[d] - v[a]);
                if (Vector3.Dot(face, outward) >= 0f) { t.Add(a); t.Add(b); t.Add(d); }
                else { t.Add(a); t.Add(d); t.Add(b); }
            }

            public Mesh ToMesh(string name)
            {
                var mesh = new Mesh { name = name };
                if (v.Count > 65000)
                    mesh.indexFormat = IndexFormat.UInt32;
                mesh.SetVertices(v);
                mesh.SetNormals(n);
                mesh.SetUVs(0, uv);
                mesh.SetColors(c);
                mesh.SetTriangles(t, 0);
                mesh.RecalculateBounds();
                return mesh;
            }
        }

        static readonly List<Variant> s_trees = new List<Variant>();
        static readonly List<Variant> s_palms = new List<Variant>();
        static readonly List<Mesh> s_bushes = new List<Mesh>();
        static Material s_leafMat, s_frondMat, s_barkMat, s_palmBarkMat;

        public static bool PhotoLeaves { get; private set; }
        public static Shader GrassShader { get; private set; }
        public static Shader LeafShader { get; private set; }
        public static bool ShadersOk => GrassShader != null && LeafShader != null && GrassShader.isSupported && LeafShader.isSupported;
        public static int TreeVariants => s_trees.Count;

        public static void Reset()
        {
            s_trees.Clear();
            s_palms.Clear();
            s_bushes.Clear();
            s_leafMat = null;
            s_leafTints.Clear();
        }

        /// <summary>Leaf materials in a few greens (fresh, dark, olive, dusty), so neighbouring trees and bushes read as different plants.</summary>
        static readonly List<Material> s_leafTints = new List<Material>();
        public static int LeafTints => s_leafTints.Count;

        static Material LeafFor(Transform parent, Vector3 localPos)
        {
            if (s_leafTints.Count == 0)
                return s_leafMat;
            Vector3 w = parent != null ? parent.TransformPoint(localPos) : localPos;
            int h = Mathf.FloorToInt(w.x * 0.73f) * 73856093 ^ Mathf.FloorToInt(w.z * 0.73f) * 19349663;
            return s_leafTints[(h & 0x7fffffff) % s_leafTints.Count];
        }

        static float R(System.Random rng) => (float)rng.NextDouble();
        static float Range(System.Random rng, float a, float b) => a + (b - a) * (float)rng.NextDouble();

        static Vector3 RandomUnit(System.Random rng)
        {
            for (int i = 0; i < 20; i++)
            {
                var p = new Vector3(R(rng) * 2f - 1f, R(rng) * 2f - 1f, R(rng) * 2f - 1f);
                float m = p.sqrMagnitude;
                if (m > 0.01f && m <= 1f)
                    return p / Mathf.Sqrt(m);
            }
            return Vector3.up;
        }

        public static void LoadShaders()
        {
            if (GrassShader == null)
                GrassShader = Resources.Load<Shader>("Shaders/Grass");
            if (LeafShader == null)
                LeafShader = Resources.Load<Shader>("Shaders/Leaves");
        }

        static void Ensure()
        {
            if (s_leafMat != null)
                return;

            LoadShaders();
            Shader shader = LeafShader != null ? LeafShader : Shader.Find("Standard");

            // photographed leaves (ambientCG LeafSet022, CC0) cut into cluster cards and palm fronds; generated ones as a fallback
            Texture2D leafTex = Resources.Load<Texture2D>("Textures/Leaves"), frondTex = Resources.Load<Texture2D>("Textures/Frond");
            PhotoLeaves = leafTex != null && frondTex != null;
            if (leafTex != null) leafTex.mipMapBias = -0.5f;
            if (frondTex != null) frondTex.mipMapBias = -0.5f;
            s_leafMat = new Material(shader) { name = "Leaves", mainTexture = leafTex != null ? leafTex : LeafTexture(), enableInstancing = true };
            s_frondMat = new Material(shader) { name = "Fronds", mainTexture = frondTex != null ? frondTex : FrondTexture(), enableInstancing = true };
            if (s_leafMat.HasProperty("_Cutoff")) { s_leafMat.SetFloat("_Cutoff", 0.5f); s_frondMat.SetFloat("_Cutoff", 0.5f); }
            if (s_frondMat.HasProperty("_Color")) s_frondMat.SetColor("_Color", new Color(0.80f, 0.86f, 0.74f));   // fronds a little deeper green
            s_leafTints.Add(s_leafMat);
            foreach (Color tint in new[] { new Color(0.72f, 0.80f, 0.66f), new Color(1.05f, 1.0f, 0.78f), new Color(0.92f, 0.86f, 0.70f), new Color(0.80f, 0.95f, 0.85f) })
            {
                var m = new Material(s_leafMat) { name = "Leaves Tint" };
                if (m.HasProperty("_Color")) m.SetColor("_Color", tint);
                s_leafTints.Add(m);
            }
            s_barkMat = Prims.Mat(new Color(0.42f, 0.34f, 0.26f), Surface.Bark);
            s_palmBarkMat = Prims.Mat(new Color(0.56f, 0.48f, 0.38f), Surface.Bark);

            var rng = new System.Random(4242);
            for (int i = 0; i < 5; i++)
                s_trees.Add(BuildTree(rng));
            for (int i = 0; i < 3; i++)
                s_palms.Add(BuildPalm(rng));
            for (int i = 0; i < 3; i++)
            {
                var m = new MeshData();
                AddCanopy(m, rng, new Vector3(0f, 0.55f, 0f), new Vector3(0.95f, 0.6f, 0.95f), 44, 0.8f, null);
                s_bushes.Add(m.ToMesh("Bush"));
            }
            // a few other shapes: a low spreading shrub, a tall clump and a lumpy double bush
            var low = new MeshData();
            AddCanopy(low, rng, new Vector3(0f, 0.35f, 0f), new Vector3(1.35f, 0.38f, 1.0f), 50, 0.7f, null);
            s_bushes.Add(low.ToMesh("Bush Low"));
            var tall = new MeshData();
            AddCanopy(tall, rng, new Vector3(0f, 0.85f, 0f), new Vector3(0.6f, 0.9f, 0.6f), 40, 0.7f, null);
            s_bushes.Add(tall.ToMesh("Bush Tall"));
            var pair = new MeshData();
            AddCanopy(pair, rng, new Vector3(-0.45f, 0.5f, 0f), new Vector3(0.7f, 0.55f, 0.7f), 30, 0.75f, null);
            AddCanopy(pair, rng, new Vector3(0.5f, 0.4f, 0.2f), new Vector3(0.6f, 0.45f, 0.6f), 26, 0.7f, null);
            s_bushes.Add(pair.ToMesh("Bush Pair"));
        }

        // ---------------------------------------------------------------- textures

        static Texture2D LeafTexture()
        {
            const int size = 256;
            var rng = new System.Random(55);
            var px = new Color[size * size];
            var back = new Color(0.16f, 0.34f, 0.10f, 0f);   // green behind the cut-out avoids dark fringes
            for (int i = 0; i < px.Length; i++)
                px[i] = back;

            for (int leaf = 0; leaf < 34; leaf++)
            {
                float cx = Range(rng, 26f, size - 26f), cy = Range(rng, 26f, size - 26f);
                float angle = R(rng) * Mathf.PI * 2f;
                float len = Range(rng, 20f, 32f), wid = Range(rng, 7f, 11f);
                float g = Range(rng, 0.36f, 0.60f);
                var col = new Color(g * Range(rng, 0.45f, 0.72f), g, g * Range(rng, 0.18f, 0.32f));
                col = new Color(col.r * 1.10f + 0.03f, col.g * 0.80f, col.b * 1.15f + 0.01f);   // dusty olive, not cartoon green
                float ca = Mathf.Cos(angle), sa = Mathf.Sin(angle);

                int r = Mathf.CeilToInt(len) + 1;
                for (int y = (int)cy - r; y <= (int)cy + r; y++)
                {
                    for (int x = (int)cx - r; x <= (int)cx + r; x++)
                    {
                        if (x < 0 || y < 0 || x >= size || y >= size)
                            continue;

                        float dx = x - cx, dy = y - cy;
                        float along = (dx * ca + dy * sa) / len;
                        float acrossPx = -dx * sa + dy * ca;
                        float across = acrossPx / wid;
                        if (Mathf.Abs(along) >= 1f || Mathf.Abs(across) >= Mathf.Pow(1f - along * along, 0.7f))
                            continue;

                        float shade = 1f - 0.28f * Mathf.Abs(across);
                        if (Mathf.Abs(acrossPx) < 0.9f) shade *= 1.25f;                                   // midrib
                        else if (Mathf.Repeat(Mathf.Abs(along) * 6f + Mathf.Abs(across) * 0.9f, 1f) < 0.12f) shade *= 1.1f;   // veins
                        px[y * size + x] = new Color(col.r * shade, col.g * shade, col.b * shade, 1f);
                    }
                }
            }

            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "Generated Leaves" };
            tex.SetPixels(px);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Trilinear;
            tex.anisoLevel = 4;
            tex.mipMapBias = -0.7f;
            tex.Apply(true);
            return tex;
        }

        static Texture2D FrondTexture()
        {
            const int w = 64, h = 256;
            var px = new Color[w * h];

            for (int y = 0; y < h; y++)
            {
                float t = y / (float)(h - 1);
                float half = 0.5f * Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Clamp01(t * 0.96f + 0.03f)), 0.5f);

                for (int x = 0; x < w; x++)
                {
                    float d = Mathf.Abs(x / (float)(w - 1) - 0.5f);
                    Color c = new Color(0.14f, 0.34f, 0.10f, 0f);

                    if (d < 0.04f)
                    {
                        c = new Color(0.42f, 0.48f, 0.22f, 1f);   // stem
                    }
                    else if (d < half)
                    {
                        float s = t * 36f - d * 5.5f;             // leaflets slant away from the stem
                        if (Mathf.Repeat(s, 1f) < 0.62f)
                        {
                            float hash = Mathf.Repeat(Mathf.Sin(Mathf.Floor(s) * 12.9898f) * 43758.5453f, 1f);
                            float g = 0.40f + 0.16f * hash - 0.10f * d;
                            c = new Color(g * 0.62f, g * 0.86f, g * 0.30f, 1f);   // sun-bleached fronds
                        }
                    }

                    px[y * w + x] = c;
                }
            }

            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = "Generated Frond" };
            tex.SetPixels(px);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Trilinear;
            tex.anisoLevel = 4;
            tex.mipMapBias = -0.7f;
            tex.Apply(true);
            return tex;
        }

        // ---------------------------------------------------------------- meshes

        /// <summary>A tube that follows a path, with a radius at each point.</summary>
        static void AddTube(MeshData m, List<Vector3> path, List<float> radii, int sides)
        {
            int first = m.v.Count;
            float length = 0f;

            for (int i = 0; i < path.Count; i++)
            {
                Vector3 tangent = (path[Mathf.Min(i + 1, path.Count - 1)] - path[Mathf.Max(i - 1, 0)]).normalized;
                Vector3 right = Vector3.Cross(tangent, Vector3.forward);
                if (right.sqrMagnitude < 0.01f)
                    right = Vector3.Cross(tangent, Vector3.right);
                right.Normalize();
                Vector3 up = Vector3.Cross(right, tangent).normalized;

                if (i > 0)
                    length += Vector3.Distance(path[i], path[i - 1]);

                for (int j = 0; j <= sides; j++)
                {
                    float a = j / (float)sides * Mathf.PI * 2f;
                    Vector3 dir = right * Mathf.Cos(a) + up * Mathf.Sin(a);
                    m.Add(path[i] + dir * radii[i], dir, new Vector2(j / (float)sides * 2f, length * 0.5f), Color.white);
                }
            }

            int ring = sides + 1;
            for (int i = 0; i < path.Count - 1; i++)
            {
                for (int j = 0; j < sides; j++)
                {
                    int a = first + i * ring + j, b = a + 1, c = a + ring, d = c + 1;
                    Vector3 outward = m.n[a] + m.n[b];
                    m.Tri(a, c, b, outward);
                    m.Tri(b, c, d, outward);
                }
            }
        }

        /// <summary>A cloud of leaf cards filling a rounded shape, denser toward the outside.</summary>
        static void AddCanopy(MeshData m, System.Random rng, Vector3 centre, Vector3 radii, int cards, float cardSize, List<Vector3> tips)
        {
            for (int i = 0; i < cards; i++)
            {
                Vector3 dir = RandomUnit(rng);
                if (dir.y < -0.25f)
                {
                    dir.y *= 0.35f;   // flatter underneath
                    dir.Normalize();
                }

                float r = 0.42f + 0.58f * Mathf.Sqrt(R(rng));
                Vector3 pos = centre + Vector3.Scale(dir, radii) * r;

                // some foliage hugs the branch ends
                if (tips != null && tips.Count > 0 && i % 5 == 0)
                {
                    pos = tips[rng.Next(tips.Count)] + RandomUnit(rng) * 0.55f;
                    r = 0.75f;
                }

                float half = cardSize * Range(rng, 0.75f, 1.25f) * 0.5f;
                Quaternion rot = Quaternion.LookRotation((dir + RandomUnit(rng) * 0.7f).normalized, RandomUnit(rng));
                Vector3 fromCentre = (pos - centre).normalized;
                Vector3 normal = (fromCentre * 0.65f + Vector3.up * 0.35f).normalized;   // rounded shading, not flat cards
                var color = new Color(1f, Mathf.Lerp(0.58f, 1.05f, r) * Range(rng, 0.9f, 1.1f), 0f, 1f);

                int turn = rng.Next(4);
                Vector2[] corners = { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };

                int a = m.Add(pos + rot * new Vector3(-half, -half, 0f), normal, corners[turn % 4], color);
                int b = m.Add(pos + rot * new Vector3(half, -half, 0f), normal, corners[(turn + 1) % 4], color);
                int c = m.Add(pos + rot * new Vector3(half, half, 0f), normal, corners[(turn + 2) % 4], color);
                int d = m.Add(pos + rot * new Vector3(-half, half, 0f), normal, corners[(turn + 3) % 4], color);
                m.t.Add(a); m.t.Add(b); m.t.Add(c);
                m.t.Add(a); m.t.Add(c); m.t.Add(d);
            }
        }

        static Variant BuildTree(System.Random rng)
        {
            float height = Range(rng, 3.4f, 4.8f);
            var trunk = new MeshData();

            // trunk: slightly crooked, thinner toward the top, flared at the root
            var path = new List<Vector3>();
            var radii = new List<float>();
            Vector3 p = Vector3.zero;
            int steps = Mathf.CeilToInt(height / 0.5f);
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                path.Add(p);
                radii.Add(Mathf.Lerp(0.27f, 0.13f, t) + (i == 0 ? 0.10f : 0f));
                p += new Vector3(Range(rng, -0.07f, 0.07f), height / steps, Range(rng, -0.07f, 0.07f));
            }
            AddTube(trunk, path, radii, 8);

            // branches fan out from the upper trunk
            var tips = new List<Vector3>();
            int branches = 4 + rng.Next(3);
            for (int b = 0; b < branches; b++)
            {
                float t = Range(rng, 0.5f, 0.92f);
                int at = Mathf.Clamp(Mathf.RoundToInt(t * steps), 1, steps);
                float yaw = (b + R(rng) * 0.6f) / branches * Mathf.PI * 2f;
                float pitch = Range(rng, 28f, 58f) * Mathf.Deg2Rad;
                Vector3 dir = new Vector3(Mathf.Cos(yaw) * Mathf.Cos(pitch), Mathf.Sin(pitch), Mathf.Sin(yaw) * Mathf.Cos(pitch));
                float length = Range(rng, 1.5f, 2.6f);

                var bp = new List<Vector3>();
                var br = new List<float>();
                Vector3 q = path[at];
                for (int i = 0; i <= 3; i++)
                {
                    bp.Add(q);
                    br.Add(Mathf.Lerp(radii[at] * 0.62f, 0.035f, i / 3f));
                    q += (dir + Vector3.up * 0.12f * i).normalized * (length / 3f);
                }
                AddTube(trunk, bp, br, 5);
                tips.Add(bp[3]);
            }

            var leaves = new MeshData();
            Vector3 top = path[path.Count - 1];
            // an open, clumpy crown: a leaf mass at each branch end plus a smaller one on top, with sky showing between them
            foreach (Vector3 tip in tips)
            {
                var clump = new Vector3(Range(rng, 1.1f, 1.6f), Range(rng, 0.8f, 1.15f), Range(rng, 1.1f, 1.6f));
                AddCanopy(leaves, rng, tip + Vector3.up * 0.35f, clump, 46, 1.35f, null);
            }
            var crown = new Vector3(Range(rng, 1.3f, 1.8f), Range(rng, 1.0f, 1.4f), Range(rng, 1.3f, 1.8f));
            AddCanopy(leaves, rng, top + Vector3.up * 0.9f, crown, 54, 1.4f, tips);

            return new Variant { trunk = trunk.ToMesh("Tree Trunk"), leaves = leaves.ToMesh("Tree Leaves"), height = height };
        }

        static Variant BuildPalm(System.Random rng)
        {
            float height = Range(rng, 7f, 10f);
            var trunk = new MeshData();

            // a tall trunk that leans in a gentle curve
            float leanYaw = R(rng) * Mathf.PI * 2f;
            Vector3 lean = new Vector3(Mathf.Cos(leanYaw), 0f, Mathf.Sin(leanYaw)) * Range(rng, 0.6f, 1.7f);
            var path = new List<Vector3>();
            var radii = new List<float>();
            int steps = 14;
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                path.Add(new Vector3(0f, height * t, 0f) + lean * (t * t));
                radii.Add(Mathf.Lerp(0.24f, 0.16f, t) + (i == 0 ? 0.09f : 0f) + (i % 2 == 0 ? 0.012f : 0f));
            }
            AddTube(trunk, path, radii, 8);

            var fronds = new MeshData();
            Vector3 top = path[steps];
            int count = 17;   // the last four hang down as a dry skirt
            const int segments = 8;

            for (int f = 0; f < count; f++)
            {
                float yaw = (f + Range(rng, -0.25f, 0.25f)) / count * Mathf.PI * 2f;
                bool dry = f >= 13;
                float startPitch = dry ? -25f : f % 3 == 0 ? 68f : f % 3 == 1 ? 42f : 15f;   // tiers: upright, mid, drooping, dead
                float length = Range(rng, 3.3f, 4.3f) * (dry ? 0.7f : 1f);
                float brightness = Range(rng, 0.85f, 1.05f) * (f % 3 == 2 ? 0.8f : 1f) * (dry ? 0.55f : 1f);

                Vector3 outDir = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw));
                Vector3 side = new Vector3(-outDir.z, 0f, outDir.x);
                Vector3 pos = top;

                int prevL = -1, prevR = -1;
                for (int s = 0; s <= segments; s++)
                {
                    float t = s / (float)segments;
                    float pitch = (startPitch - t * (startPitch + 62f)) * Mathf.Deg2Rad;   // arches over and hangs down
                    Vector3 segDir = outDir * Mathf.Cos(pitch) + Vector3.up * Mathf.Sin(pitch);
                    float width = 1.3f * Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Clamp01(t * 0.95f + 0.04f)), 0.6f);

                    Vector3 normal = Vector3.Cross(side, segDir).normalized;
                    if (normal.y < 0f) normal = -normal;
                    normal = (normal + Vector3.up * 0.6f).normalized;

                    var color = new Color(t, brightness, 0f, 1f);   // tips move most in the wind
                    int l = fronds.Add(pos - side * width * 0.5f + Vector3.down * 0.12f * width, normal, new Vector2(0f, t), color);
                    int r = fronds.Add(pos + side * width * 0.5f + Vector3.down * 0.12f * width, normal, new Vector2(1f, t), color);

                    if (s > 0)
                    {
                        fronds.t.Add(prevL); fronds.t.Add(prevR); fronds.t.Add(r);
                        fronds.t.Add(prevL); fronds.t.Add(r); fronds.t.Add(l);
                    }
                    prevL = l; prevR = r;
                    pos += segDir * (length / segments);
                }
            }

            return new Variant { trunk = trunk.ToMesh("Palm Trunk"), leaves = fronds.ToMesh("Palm Fronds"), height = height };
        }

        // ---------------------------------------------------------------- placing

        static GameObject Place(string name, Transform parent, Vector3 localPos, float yaw, float scale, Mesh trunk, Material bark,
            Mesh leaves, Material leafMat, float colliderHeight, float colliderRadius)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = Vector3.one * scale;

            if (trunk != null)
            {
                go.AddComponent<MeshFilter>().sharedMesh = trunk;
                go.AddComponent<MeshRenderer>().sharedMaterial = bark;

                var capsule = go.AddComponent<CapsuleCollider>();
                capsule.direction = 1;
                capsule.height = colliderHeight;
                capsule.radius = colliderRadius;
                capsule.center = new Vector3(0f, colliderHeight * 0.5f, 0f);
            }

            var leafObject = new GameObject("Leaves");
            leafObject.transform.SetParent(go.transform, false);
            leafObject.AddComponent<MeshFilter>().sharedMesh = leaves;
            var renderer = leafObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = leafMat;
            renderer.shadowCastingMode = ShadowCastingMode.TwoSided;
            if (leaves != null) s_crowns.Add(new Crown { t = leafObject.transform, local = leaves.bounds });
            return go;
        }

        // ---------------------------------------------------------------- crowns (what the camera must not sit inside)
        // Bushes have no collider and tree crowns are above their trunk collider, so the camera's wall pull-in never saw
        // them: it could end up inside a bush with leaves filling the screen. Each leaf mesh is registered here with its
        // bounds so the camera can ask whether a spot is inside foliage.
        struct Crown { public Transform t; public Bounds local; }
        static readonly List<Crown> s_crowns = new List<Crown>();
        static Dictionary<long, List<int>> s_crownGrid;
        static int s_crownGridCount = -1;
        const float CrownCell = 12f;

        /// <summary>Foliage crowns registered so far (tests).</summary>
        public static int CrownCount => s_crowns.Count;

        static long CrownKey(int cx, int cz) => ((long)cx << 32) ^ (uint)cz;

        static void BuildCrownGrid()
        {
            s_crowns.RemoveAll(c => c.t == null);
            s_crownGrid = new Dictionary<long, List<int>>();
            for (int i = 0; i < s_crowns.Count; i++)
            {
                Vector3 w = s_crowns[i].t.position;
                long key = CrownKey(Mathf.FloorToInt(w.x / CrownCell), Mathf.FloorToInt(w.z / CrownCell));
                if (!s_crownGrid.TryGetValue(key, out List<int> list)) s_crownGrid[key] = list = new List<int>();
                list.Add(i);
            }
            s_crownGridCount = s_crowns.Count;
        }

        /// <summary>True if a camera at this world point would sit inside (or within its near clip of) a bush or tree crown.</summary>
        public static bool InCrown(Vector3 p, float margin = 0.5f)
        {
            if (s_crowns.Count == 0) return false;
            if (s_crownGrid == null || s_crownGridCount != s_crowns.Count) BuildCrownGrid();
            int cx = Mathf.FloorToInt(p.x / CrownCell), cz = Mathf.FloorToInt(p.z / CrownCell);
            for (int dx = -1; dx <= 1; dx++)
                for (int dz = -1; dz <= 1; dz++)
                {
                    if (!s_crownGrid.TryGetValue(CrownKey(cx + dx, cz + dz), out List<int> list)) continue;
                    foreach (int i in list)
                    {
                        Crown c = s_crowns[i];
                        if (c.t == null) continue;
                        Vector3 local = c.t.InverseTransformPoint(p);
                        // the leaf mesh is lumpy: the middle 80% of its width, all of its height, plus the lens's near clip
                        Bounds b = c.local;
                        Vector3 e = b.extents;
                        e.x *= 0.8f; e.z *= 0.8f;
                        b.extents = e;
                        b.Expand(margin / Mathf.Max(0.1f, c.t.lossyScale.x));
                        if (b.Contains(local)) return true;
                    }
                }
            return false;
        }

        /// <summary>
        /// How far along dir from "from" a camera can go before it would be inside foliage. Starts looking after "start"
        /// metres (the player standing in a hedge does not collapse the camera), and returns max if the way is clear.
        /// </summary>
        public static float CameraClearance(Vector3 from, Vector3 dir, float max, float start = 1.0f)
        {
            if (s_crowns.Count == 0) return max;
            for (float d = start; d <= max; d += 0.2f)
                if (InCrown(from + dir * d)) return Mathf.Max(start, d - 0.2f);
            return max;
        }

        public static GameObject CreateTree(Transform parent, Vector3 localPos, System.Random rng, float scale)
        {
            Ensure();
            Variant v = s_trees[rng.Next(s_trees.Count)];
            return Place("Tree", parent, localPos, R(rng) * 360f, scale * Range(rng, 0.85f, 1.2f),
                v.trunk, s_barkMat, v.leaves, LeafFor(parent, localPos), v.height, 0.26f);
        }

        public static GameObject CreatePalm(Transform parent, Vector3 localPos, System.Random rng)
        {
            Ensure();
            Variant v = s_palms[rng.Next(s_palms.Count)];
            return Place("Palm", parent, localPos, R(rng) * 360f, Range(rng, 0.85f, 1.1f),
                v.trunk, s_palmBarkMat, v.leaves, s_frondMat, v.height * 0.6f, 0.24f);
        }

        public static GameObject CreateBush(Transform parent, Vector3 localPos, System.Random rng)
        {
            Ensure();
            return Place("Bush", parent, localPos, R(rng) * 360f, Range(rng, 0.9f, 1.6f),
                null, null, s_bushes[rng.Next(s_bushes.Count)], LeafFor(parent, localPos + Vector3.one * 3.1f), 0f, 0f);
        }
    }

    /// <summary>
    /// Draws blades of grass over lawns and parks. Each instance is a small clump of blades;
    /// tens of thousands are drawn per frame with GPU instancing, and only near the camera.
    /// </summary>
    public class GrassRenderer : MonoBehaviour
    {
        struct Area
        {
            public Vector3 centre;
            public float sizeX, sizeZ, spacing, height;
        }

        class Cell
        {
            public Vector3 centre;
            public Matrix4x4[] matrices;
            public int count;
        }

        static readonly List<Area> s_areas = new List<Area>();

        public static GrassRenderer Instance { get; private set; }
        public float drawDistance = 85f;
        public int TotalClumps { get; private set; }
        public int CellsDrawn { get; private set; }

        readonly List<Cell> m_cells = new List<Cell>();
        Mesh m_clump;
        Material m_material;

        public static void Reset()
        {
            s_areas.Clear();
            s_excluded.Clear();
        }

        static readonly List<Rect> s_excluded = new List<Rect>();

        /// <summary>World x/z rectangles kept free of grass (pavements and buildings on park ground).</summary>
        public static void Exclude(Rect worldXZ) => s_excluded.Add(worldXZ);

        static bool Excluded(float x, float z)
        {
            foreach (Rect r in s_excluded)
                if (r.Contains(new Vector2(x, z)))
                    return true;
            return false;
        }

        /// <summary>Registers a rectangle of ground to cover in grass.</summary>
        public static void AddArea(Vector3 centre, float sizeX, float sizeZ, float spacing, float height)
        {
            s_areas.Add(new Area { centre = centre, sizeX = sizeX, sizeZ = sizeZ, spacing = spacing, height = height });
        }

        void Awake()
        {
            Instance = this;

            Foliage.LoadShaders();
            if (Foliage.GrassShader == null)
            {
                Debug.LogError("Grass shader missing");
                return;
            }

            m_material = new Material(Foliage.GrassShader) { name = "Grass", enableInstancing = true };
            m_clump = BuildClump();

            var rng = new System.Random(909);
            foreach (Area area in s_areas)
            {
                // a cell holds at most 30 x 30 clumps, under the limit for one instanced draw
                float cellSize = 30f * area.spacing;
                int nx = Mathf.CeilToInt(area.sizeX / cellSize), nz = Mathf.CeilToInt(area.sizeZ / cellSize);
                float x0 = area.centre.x - area.sizeX * 0.5f, z0 = area.centre.z - area.sizeZ * 0.5f;

                for (int cx = 0; cx < nx; cx++)
                {
                    for (int cz = 0; cz < nz; cz++)
                    {
                        var cell = new Cell { matrices = new Matrix4x4[900] };
                        float ox = x0 + cx * cellSize, oz = z0 + cz * cellSize;

                        for (int i = 0; i < 30; i++)
                        {
                            for (int j = 0; j < 30; j++)
                            {
                                float x = ox + (i + (float)rng.NextDouble()) * area.spacing;
                                float z = oz + (j + (float)rng.NextDouble()) * area.spacing;
                                if (x > x0 + area.sizeX || z > z0 + area.sizeZ)
                                    continue;

                                float wide = 0.8f + 0.5f * (float)rng.NextDouble();
                                float tall = area.height * (0.65f + 0.75f * (float)rng.NextDouble());
                                if (s_excluded.Count > 0 && Excluded(x, z))
                                    continue;
                                cell.matrices[cell.count++] = Matrix4x4.TRS(new Vector3(x, area.centre.y, z),
                                    Quaternion.Euler(0f, 360f * (float)rng.NextDouble(), 0f), new Vector3(wide, tall, wide));
                            }
                        }

                        if (cell.count == 0)
                            continue;

                        cell.centre = new Vector3(ox + cellSize * 0.5f, area.centre.y, oz + cellSize * 0.5f);
                        m_cells.Add(cell);
                        TotalClumps += cell.count;
                    }
                }
            }
        }

        /// <summary>One clump: several tapered blades leaning in different directions.</summary>
        static Mesh BuildClump()
        {
            var rng = new System.Random(31);
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            float[] levels = { 0f, 0.4f, 0.75f };

            for (int b = 0; b < 7; b++)
            {
                float yaw = (float)rng.NextDouble() * Mathf.PI * 2f;
                var leanDir = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw));
                var side = new Vector3(-leanDir.z, 0f, leanDir.x);
                var root = new Vector3(((float)rng.NextDouble() - 0.5f) * 0.3f, 0f, ((float)rng.NextDouble() - 0.5f) * 0.3f);
                float height = 0.30f + 0.28f * (float)rng.NextDouble();
                float lean = 0.06f + 0.16f * (float)rng.NextDouble();
                float width = 0.022f + 0.012f * (float)rng.NextDouble();

                int first = v.Count;
                foreach (float level in levels)
                {
                    Vector3 mid = root + Vector3.up * (height * level) + leanDir * (lean * level * level);
                    float half = width * (1f - level * 0.8f);
                    v.Add(mid - side * half); v.Add(mid + side * half);
                    n.Add(Vector3.up); n.Add(Vector3.up);          // lit like the ground, so blades never go black
                    uv.Add(new Vector2(0f, level)); uv.Add(new Vector2(1f, level));
                }
                v.Add(root + Vector3.up * height + leanDir * lean);
                n.Add(Vector3.up);
                uv.Add(new Vector2(0.5f, 1f));

                for (int q = 0; q < 2; q++)
                {
                    int a = first + q * 2;
                    t.Add(a); t.Add(a + 2); t.Add(a + 1);
                    t.Add(a + 1); t.Add(a + 2); t.Add(a + 3);
                }
                t.Add(first + 4); t.Add(first + 6); t.Add(first + 5);
            }

            var mesh = new Mesh { name = "Grass Clump" };
            mesh.SetVertices(v);
            mesh.SetNormals(n);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(t, 0);
            mesh.bounds = new Bounds(new Vector3(0f, 0.4f, 0f), new Vector3(1.2f, 1.2f, 1.2f));
            return mesh;
        }

        void LateUpdate()
        {
            CellsDrawn = 0;
            Camera cam = Camera.main;
            if (cam == null || m_material == null)
                return;

            Vector3 eye = cam.transform.position;
            float limit = drawDistance * drawDistance;

            foreach (Cell cell in m_cells)
            {
                Vector3 d = cell.centre - eye;
                d.y = 0f;
                if (d.sqrMagnitude > limit)
                    continue;

                Graphics.DrawMeshInstanced(m_clump, 0, m_material, cell.matrices, cell.count, null,
                    ShadowCastingMode.Off, true);
                CellsDrawn++;
            }
        }
    }
}
