using UnityEngine;

namespace PalmCity
{
    /// <summary>The lived-in layer: spray-paint tags on hood and dock walls, plank fences and alleys behind the
    /// houses, yard junk (old couches, tyres, kettle grills, cars up on blocks), mailboxes, and the beach strip's
    /// boardwalk with food stands.</summary>
    public static partial class WorldBuilder
    {
        public static int GraffitiPlaced { get; private set; }
        public static int JunkPlaced { get; private set; }
        /// <summary>Shrubs and trees planted in suburban yards (hedge shrubs, foundation planting, back-yard trees), and lawns given grass blades.</summary>
        public static int YardPlants { get; private set; }
        public static int LawnAreas { get; private set; }
        static Material s_graffiti;
        /// <summary>Where each alley starts (west end, centre line), for the smoke test's look down one.</summary>
        public static readonly System.Collections.Generic.List<Vector3> Alleys = new System.Collections.Generic.List<Vector3>();

        /// <summary>Four invented tags in one see-through atlas (Resources/Textures/Graffiti.png, made for the game
        /// from OFL fonts; no real crews or gangs).</summary>
        static Material GraffitiMaterial
        {
            get
            {
                if (s_graffiti != null) return s_graffiti;
                Texture2D tex = Resources.Load<Texture2D>("Textures/Graffiti");
                s_graffiti = new Material(Shader.Find("Standard")) { name = "Graffiti", color = Color.white };
                if (tex != null)
                {
                    s_graffiti.mainTexture = tex;
                    s_graffiti.SetFloat("_Mode", 1f);
                    s_graffiti.SetFloat("_Cutoff", 0.4f);
                    s_graffiti.SetOverrideTag("RenderType", "TransparentCutout");
                    s_graffiti.EnableKeyword("_ALPHATEST_ON");
                    s_graffiti.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
                }
                s_graffiti.SetFloat("_Glossiness", 0.15f);
                return s_graffiti;
            }
        }

        /// <summary>A tag sprayed on a wall face: centre on the wall surface, outward the face's normal.</summary>
        static void Tag(Vector3 onWall, Vector3 outward, float width, int hash)
        {
            hash &= 0x7fffffff;
            width = Mathf.Clamp(width, 1.5f, 7f);
            Grit.Picture(R, "Graffiti", GraffitiMaterial, onWall + outward * 0.03f, width, width * 0.25f, outward, hash % 4, 1, 4);
            GraffitiPlaced++;
        }

        /// <summary>Tags on the lower walls of a box building (front, sides and back by turns).</summary>
        static void TagWalls(Vector3 basePos, float w, float d, int hash)
        {
            hash &= 0x7fffffff;
            Vector3[] faces = { Vector3.back, Vector3.right, Vector3.left, Vector3.forward };
            int n = 1 + hash % 2;
            for (int i = 0; i < n; i++)
            {
                Vector3 o = faces[(hash >> (i * 2 + 3)) % 4];
                float half = Mathf.Abs(o.x) > 0.5f ? w * 0.5f : d * 0.5f, span = Mathf.Abs(o.x) > 0.5f ? d : w;
                float along = (((hash >> (i * 4 + 6)) % 9) / 8f - 0.5f) * (span * 0.5f);
                Vector3 side = Mathf.Abs(o.x) > 0.5f ? Vector3.forward : Vector3.right;
                Tag(basePos + o * half + side * along + Vector3.up * (1.3f + 0.2f * ((hash >> 9) % 3)), o, Mathf.Min(span * 0.6f, 5.5f), hash >> (i + 1));
            }
        }

        /// <summary>A tall plank privacy fence between two points (boards, posts, a top rail).</summary>
        static void PlankFence(Vector3 a, Vector3 b, Color wood)
        {
            float len = Vector3.Distance(a, b);
            if (len < 1f) return;
            bool alongX = Mathf.Abs(b.x - a.x) > Mathf.Abs(b.z - a.z);
            Vector3 mid = (a + b) * 0.5f;
            Box("Plank Fence", mid + Vector3.up * 0.9f, alongX ? new Vector3(len, 1.8f, 0.05f) : new Vector3(0.05f, 1.8f, len), wood, true, Surface.Wood, len / 1.6f, 1.8f / 1.6f);
            Color dark = wood * 0.72f; dark.a = 1f;
            int posts = Mathf.Max(1, Mathf.RoundToInt(len / 2.4f));
            for (int i = 0; i <= posts; i++)
                Box("Fence Post", Vector3.Lerp(a, b, i / (float)posts) + Vector3.up * 0.95f, new Vector3(0.11f, 1.9f, 0.11f), dark, false, Surface.Wood, 0.1f, 1.2f);
            Box("Fence Cap", mid + Vector3.up * 1.82f, alongX ? new Vector3(len, 0.06f, 0.1f) : new Vector3(0.1f, 0.06f, len), dark, false, Surface.Paint);
        }

        /// <summary>A gravel alley down the middle of a block, x-wise, with plank and chain-link fences either
        /// side (some boards missing), and now and then a car up on blocks or a dumpster in it.</summary>
        static void Alley(Rect inner, float y, int hash)
        {
            hash &= 0x7fffffff;
            float zc = inner.center.y, half = 1.8f;
            Alleys.Add(new Vector3(inner.xMin - 5f, y, zc));
            Box("Alley", new Vector3(inner.center.x, y + 0.014f, zc), new Vector3(inner.width + 14f, 0.02f, half * 2f), new Color(0.33f, 0.31f, 0.28f), false, Surface.Asphalt, inner.width / 5f, 1f);
            Color[] woods = { new Color(0.50f, 0.40f, 0.30f), new Color(0.42f, 0.36f, 0.30f), new Color(0.58f, 0.50f, 0.40f) };
            for (int s = -1; s <= 1; s += 2)
            {
                float z = zc + s * (half + 0.1f);
                float x = inner.xMin + 1f;
                int k = 0;
                while (x < inner.xMax - 2f)
                {
                    float run = Mathf.Min(inner.xMax - 1f - x, 6f + ((hash >> (k % 12)) % 6));
                    if (((hash >> (k + s + 2)) & 3) == 0) Chain(new Vector3(x, y, z), new Vector3(x + run, y, z));
                    else if (((hash >> (k + s + 4)) & 7) != 0) PlankFence(new Vector3(x, y, z), new Vector3(x + run, y, z), woods[(hash + k) % woods.Length]);
                    if (((hash >> (k + 1)) % 5) == 0) Tag(new Vector3(x + run * 0.5f, y + 0.9f, z - s * 0.03f), new Vector3(0f, 0f, -s), Mathf.Min(run * 0.7f, 4f), hash + k * 7);
                    x += run + 1.4f;   // a gap: a gate or a missing panel
                    k++;
                }
            }
            DirtStrip(new Vector3(inner.center.x, y + 0.026f, zc - half), inner.width + 14f, half, 0f, hash);
            DirtStrip(new Vector3(inner.center.x, y + 0.026f, zc + half), inner.width + 14f, half, 180f, hash + 1);
            for (int i = 0; i < 4; i++)
                Decal(new Vector3(inner.xMin + 4f + ((hash >> i) % 9) / 8f * (inner.width - 8f), y + 0.03f + i * 0.0005f, zc + ((i % 2) - 0.5f) * 1.4f),
                    i == 0 ? 3 : (i == 1 ? 1 : 2), i == 0 ? 2.6f : 2f, (hash >> (i * 3)) % 360);
            if (hash % 3 == 0) CarOnBlocks(new Vector3(inner.xMin + inner.width * 0.3f, y, zc + 0.3f), hash);
            if (hash % 4 == 1) Dumpster(new Vector3(inner.xMax - 6f, y, zc), hash);
        }

        static readonly Color[] RustC = { new Color(0.45f, 0.24f, 0.14f), new Color(0.30f, 0.34f, 0.40f), new Color(0.55f, 0.50f, 0.36f), new Color(0.22f, 0.30f, 0.24f) };

        /// <summary>An old sedan body up on cinder blocks, a wheel off and lying flat beside it.</summary>
        static void CarOnBlocks(Vector3 at, int hash)
        {
            Color body = RustC[hash % RustC.Length];
            Box("Junk Car", at + Vector3.up * 0.95f, new Vector3(4.4f, 0.75f, 1.8f), body, true, Surface.Paint);
            Box("Junk Car Cabin", at + new Vector3(-0.2f, 1.62f, 0f), new Vector3(2.3f, 0.6f, 1.62f), body * 0.9f, false, Surface.Paint);
            Box("Junk Car Glass", at + new Vector3(-0.2f, 1.62f, 0f), new Vector3(2.1f, 0.5f, 1.66f), new Color(0.12f, 0.14f, 0.15f), false, Surface.Glass);
            for (int c = 0; c < 4; c++)
                Box("Cinder Block", at + new Vector3((c % 2 - 0.5f) * 2.8f, 0.28f, (c / 2 - 0.5f) * 1.4f), new Vector3(0.4f, 0.56f, 0.2f), new Color(0.55f, 0.55f, 0.52f), false, Surface.Concrete);
            Prims.Make(PrimitiveType.Cylinder, "Old Tyre", R, at + new Vector3(2.9f, 0.12f, 0.6f), new Vector3(0.68f, 0.12f, 0.68f), new Color(0.06f, 0.06f, 0.06f), false, Surface.Rubber);
            JunkPlaced++;
        }

        /// <summary>Side-yard junk by a hood house: a sagging couch, a stack of tyres, a kettle grill, or a shopping cart.</summary>
        static void YardJunk(Vector3 at, int hash)
        {
            hash &= 0x7fffffff;
            switch (hash % 4)
            {
                case 0:
                    Color c = new[] { new Color(0.45f, 0.30f, 0.22f), new Color(0.30f, 0.38f, 0.30f), new Color(0.55f, 0.48f, 0.38f) }[(hash >> 2) % 3];
                    Box("Old Couch Seat", at + Vector3.up * 0.25f, new Vector3(0.85f, 0.45f, 1.9f), c, false, Surface.Paint);
                    Box("Old Couch Back", at + new Vector3(0.36f, 0.6f, 0f), new Vector3(0.22f, 0.8f, 1.9f), c * 0.9f, false, Surface.Paint);
                    for (int s = -1; s <= 1; s += 2)
                        Box("Old Couch Arm", at + new Vector3(0f, 0.45f, s * 0.95f), new Vector3(0.85f, 0.5f, 0.2f), c * 0.85f, false, Surface.Paint);
                    break;
                case 1:
                    int n = 2 + (hash >> 2) % 3;
                    for (int i = 0; i < n; i++)
                        Prims.Make(PrimitiveType.Cylinder, "Old Tyre", R, at + new Vector3(0.05f * (i % 2), 0.12f + i * 0.24f, 0f), new Vector3(0.68f, 0.12f, 0.68f), new Color(0.06f, 0.06f, 0.06f), false, Surface.Rubber);
                    break;
                case 2:
                    Prims.Make(PrimitiveType.Sphere, "Grill", R, at + Vector3.up * 0.8f, new Vector3(0.6f, 0.45f, 0.6f), new Color(0.08f, 0.08f, 0.08f), false, Surface.Paint);
                    for (int l = 0; l < 3; l++)
                    {
                        float a = l * 2.094f;
                        Box("Grill Leg", at + new Vector3(Mathf.Cos(a) * 0.2f, 0.32f, Mathf.Sin(a) * 0.2f), new Vector3(0.04f, 0.65f, 0.04f), MetalC, false, Surface.Paint);
                    }
                    Box("Lawn Chair", at + new Vector3(0.9f, 0.4f, 0.4f), new Vector3(0.55f, 0.08f, 0.55f), new Color(0.85f, 0.85f, 0.8f), false, Surface.Paint);
                    break;
                default:
                    Box("Shopping Cart", at + Vector3.up * 0.7f, new Vector3(0.55f, 0.45f, 0.9f), MetalC, false, Surface.Paint);
                    Box("Cart Base", at + Vector3.up * 0.2f, new Vector3(0.45f, 0.05f, 0.8f), MetalC, false, Surface.Paint);
                    break;
            }
            JunkPlaced++;
        }

        public static int GrimePlaced { get; private set; }
        public static readonly System.Collections.Generic.List<Vector3> CrackSpots = new System.Collections.Generic.List<Vector3>();
        static Material s_grime, s_puddle;
        static MaterialPropertyBlock s_grimeBlock;

        static Material GrimeMat(bool wet)
        {
            if (wet ? s_puddle != null : s_grime != null) return wet ? s_puddle : s_grime;
            Texture2D tex = Resources.Load<Texture2D>("Textures/Grime");
            var m = new Material(Shader.Find("Standard")) { name = wet ? "Puddle" : "Grime", color = Color.white };
            if (tex != null)
            {
                m.mainTexture = tex;
                m.SetFloat("_Mode", 1f);
                m.SetFloat("_Cutoff", 0.4f);
                m.SetOverrideTag("RenderType", "TransparentCutout");
                m.EnableKeyword("_ALPHATEST_ON");
                m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
            }
            m.SetFloat("_Glossiness", wet ? 0.93f : 0.12f);
            m.SetFloat("_Metallic", wet ? 0.35f : 0f);
            if (wet) s_puddle = m; else s_grime = m;
            return m;
        }

        /// <summary>A flat decal on the ground from the grime atlas: 0 cracks, 1 oil stain, 2 litter, 3 puddle.</summary>
        static void Decal(Vector3 at, int kind, float size, float yaw)
        {
            GameObject q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = kind == 3 ? "Puddle" : "Grime";
            Object.Destroy(q.GetComponent<Collider>());
            q.transform.SetParent(R, false);
            q.transform.localPosition = at;
            q.transform.localRotation = Quaternion.Euler(90f, yaw, 0f);
            q.transform.localScale = new Vector3(size, size, 1f);
            var r = q.GetComponent<Renderer>();
            r.sharedMaterial = GrimeMat(kind == 3);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (s_grimeBlock == null) s_grimeBlock = new MaterialPropertyBlock();
            s_grimeBlock.Clear();
            s_grimeBlock.SetVector("_MainTex_ST", new Vector4(0.5f, 0.5f, (kind % 2) * 0.5f, kind < 2 ? 0.5f : 0f));
            r.SetPropertyBlock(s_grimeBlock);
            if (kind == 0 && at.y > 0.1f && CrackSpots.Count < 4000) CrackSpots.Add(at);
            GrimePlaced++;
        }

        /// <summary>Wear on and around a block: cracks and litter on the pavement ring, oil stains, cracks and a
        /// puddle on the road beside it.</summary>
        // ---- the grubby base: multiply strips that dirty pavements, gutters and alleys between the decals ----
        public static int DirtStrips { get; private set; }
        public static int DirtBlocks { get; private set; }
        static Material s_dirt;
        static MaterialPropertyBlock s_dirtBlock;

        public static bool DirtShaderOk => DirtMat() != null && s_dirt.shader.name == "PalmCity/GroundGrime" && s_dirt.shader.isSupported;
        public static bool StreakShaderOk => StreakMat() != null && s_streaks.shader.name == "PalmCity/GroundGrime" && Resources.Load<Texture2D>("Textures/Streaks") != null;

        static Material s_streaks;

        static Material DirtMat() => GrimeMultiply(ref s_dirt, "Dirt");
        static Material StreakMat() => GrimeMultiply(ref s_streaks, "Streaks");

        static Material GrimeMultiply(ref Material cache, string texName)
        {
            if (cache != null) return cache;
            Shader sh = Resources.Load<Shader>("Shaders/GroundGrime");
            Texture2D tex = Resources.Load<Texture2D>("Textures/" + texName);
            if (sh == null || tex == null) return null;
            tex.wrapModeU = TextureWrapMode.Repeat;
            tex.wrapModeV = TextureWrapMode.Clamp;
            cache = new Material(sh) { name = texName, mainTexture = tex };
            return cache;
        }

        /// <summary>A dirt strip lying flat: centred on its dirty edge's midpoint pushed in by half its width,
        /// yaw turns it so the dirty edge (v = 0) faces the kerb or wall it hugs.</summary>
        static void DirtStrip(Vector3 edgeMid, float length, float width, float yaw, int hash)
        {
            Material m = DirtMat();
            if (m == null || length < 1f) return;
            GameObject q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = "Dirt";
            Object.Destroy(q.GetComponent<Collider>());
            q.transform.SetParent(R, false);
            Quaternion rot = Quaternion.Euler(90f, yaw, 0f);
            q.transform.localPosition = edgeMid + rot * Vector3.up * (width * 0.5f);
            q.transform.localRotation = rot;
            q.transform.localScale = new Vector3(length, width, 1f);
            var r = q.GetComponent<Renderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            if (s_dirtBlock == null) s_dirtBlock = new MaterialPropertyBlock();
            s_dirtBlock.Clear();
            // the texture repeats every 9 m along the strip; a per-strip offset so neighbours don't match
            s_dirtBlock.SetVector("_MainTex_ST", new Vector4(length / 9f, 1f, ((hash & 0x7fffffff) % 97) / 97f, 0f));
            r.SetPropertyBlock(s_dirtBlock);
            DirtStrips++;
        }

        /// <summary>SA-style grubby ground round a block: the pavement ring darker at the kerb and at the walls and
        /// patchy between, and the road gutters dark along the kerb where dirt and oil collect.</summary>
        static void GroundDirt(Rect r, float curb, float ring, int hash)
        {
            float half = ring * 0.5f, py = curb + 0.008f, gy = 0.03f, gw = 2.2f;
            Rect inner = Inset(r, ring);
            // pavement: kerb half (dirty at the kerb) and wall half (dirty at the yard/wall edge) on each side
            DirtStrip(new Vector3(r.center.x, py, r.yMin), r.width, half, 0f, hash);
            DirtStrip(new Vector3(r.center.x, py, inner.yMin), r.width, half, 180f, hash + 1);
            DirtStrip(new Vector3(r.center.x, py, r.yMax), r.width, half, 180f, hash + 2);
            DirtStrip(new Vector3(r.center.x, py, inner.yMax), r.width, half, 0f, hash + 3);
            DirtStrip(new Vector3(r.xMin, py, inner.center.y), inner.height, half, 90f, hash + 4);
            DirtStrip(new Vector3(inner.xMin, py, inner.center.y), inner.height, half, -90f, hash + 5);
            DirtStrip(new Vector3(r.xMax, py, inner.center.y), inner.height, half, -90f, hash + 6);
            DirtStrip(new Vector3(inner.xMax, py, inner.center.y), inner.height, half, 90f, hash + 7);
            // gutters: from the kerb face out into the road
            DirtStrip(new Vector3(r.center.x, gy, r.yMin), r.width, gw, 180f, hash + 8);
            DirtStrip(new Vector3(r.center.x, gy, r.yMax), r.width, gw, 0f, hash + 9);
            DirtStrip(new Vector3(r.xMin, gy, r.center.y), r.height, gw, -90f, hash + 10);
            DirtStrip(new Vector3(r.xMax, gy, r.center.y), r.height, gw, 90f, hash + 11);
            DirtBlocks++;
        }

        // ---- wall grime: SA-style dirty bases, rain streaks and stained patches on hood and dock buildings ----
        public static int WallsGrimed { get; private set; }
        public static int WallGrimeQuads { get; private set; }
        public static readonly System.Collections.Generic.List<Vector3> GrimedWallSpots = new System.Collections.Generic.List<Vector3>();

        static void WallQuad(Material m, Vector3 centre, float yaw, float length, float height, float uTiles, int hash)
        {
            GameObject q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = "Wall Grime";
            Object.Destroy(q.GetComponent<Collider>());
            q.transform.SetParent(R, false);
            q.transform.localPosition = centre;
            q.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            q.transform.localScale = new Vector3(length, height, 1f);
            var r = q.GetComponent<Renderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            if (s_dirtBlock == null) s_dirtBlock = new MaterialPropertyBlock();
            s_dirtBlock.Clear();
            s_dirtBlock.SetVector("_MainTex_ST", new Vector4(uTiles, 1f, ((hash & 0x7fffffff) % 89) / 89f, 0f));
            r.SetPropertyBlock(s_dirtBlock);
            WallGrimeQuads++;
        }

        static bool InHoodOrDocks(Vector3 p) =>
            (p.x > -1500f && p.x < -560f && p.z > -362f && p.z < 350f) || (p.x > -1500f && p.x < -640f && p.z > -1460f && p.z < -350f);

        /// <summary>Every solid building box in the hood and docks gets weathering on its four faces: rain streaks
        /// hanging from the roofline and sills with stained patches (full height), and a dirty band at the base.</summary>
        static void WallGrime()
        {
            Material streak = StreakMat(), dirt = DirtMat();
            if (streak == null || dirt == null) return;
            var bodies = new System.Collections.Generic.List<Renderer>();
            foreach (Transform t in R)
            {
                var mr = t.GetComponent<MeshRenderer>();
                if (mr == null || t.GetComponent<BoxCollider>() == null) continue;
                Bounds b = mr.bounds;
                if (b.size.y < 2.6f || b.size.x < 4f || b.size.z < 4f || b.min.y > 0.6f) continue;
                float yaw = t.eulerAngles.y % 90f;
                if (yaw > 1f && yaw < 89f) continue;                 // only square-on boxes: their bounds are their faces
                if (!InHoodOrDocks(b.center)) continue;
                string n = t.name;
                if (n.StartsWith("Yard") || n.StartsWith("Sidewalk") || n.StartsWith("Road") || n.Contains("Roof") || n.Contains("Glass")) continue;
                bodies.Add(mr);
            }
            foreach (Renderer mr in bodies)
            {
                Bounds b = mr.bounds;
                int hash = Mix(Mathf.RoundToInt(b.center.x * 7f) * 92821 + Mathf.RoundToInt(b.center.z * 3f));
                float baseY = Mathf.Max(b.min.y, 0f), h = b.max.y - baseY;
                for (int f = 0; f < 4; f++)
                {
                    bool alongX = f < 2;
                    float len = alongX ? b.size.x : b.size.z;
                    float off = 0.035f;
                    Vector3 c = b.center;
                    float yaw;
                    if (f == 0) { c.z = b.min.z - off; yaw = 0f; }
                    else if (f == 1) { c.z = b.max.z + off; yaw = 180f; }
                    else if (f == 2) { c.x = b.min.x - off; yaw = 90f; }
                    else { c.x = b.max.x + off; yaw = -90f; }
                    Vector3 local = R.InverseTransformPoint(new Vector3(c.x, baseY, c.z));
                    // streaks over the full height; a dirty base band (darker at the ground, ~25% of a storey up)
                    WallQuad(streak, local + Vector3.up * (h * 0.5f), yaw, len, h, len / 11f, hash + f);
                    WallQuad(dirt, local + Vector3.up * 0.7f, yaw, len, 1.4f, len / 9f, hash + f + 17);
                    if (GrimedWallSpots.Count < 2000 && f == 0) GrimedWallSpots.Add(new Vector3(c.x, baseY, c.z));
                }
                WallsGrimed++;
            }
        }

        static int Mix(int x)
        {
            unchecked
            {
                uint u = (uint)x;
                u ^= u >> 16; u *= 0x7feb352dU; u ^= u >> 15; u *= 0x846ca68bU; u ^= u >> 16;
                return (int)(u & 0x7fffffff);
            }
        }

        static void Grime(Rect r, float curb, int hash, int amount)
        {
            hash &= 0x7fffffff;
            // walk the pavement ring every ~6 m on all four sides so the wear is spread
            // like SA's pavements (a stain or crack every few slabs), not a few random blots
            int spot = 0;
            for (int side = 0; side < 4; side++)
            {
                bool alongX = side < 2;
                float a0 = alongX ? r.xMin + 3f : r.yMin + 3f, a1 = alongX ? r.xMax - 3f : r.yMax - 3f;
                for (float a = a0; a <= a1; a += 5f, spot++)
                {
                    int h = Mix(hash + spot * 7919);
                    if (h % 10 >= amount + 1) continue;            // 5 -> 60% of spots, 4 -> 50%
                    float along = a + ((h >> 4) % 100) / 100f * 3f;
                    // wear gathers where feet, bins and drips do: along the kerb and along the wall edge, less mid-pavement
                    int band = (h >> 11) % 10;
                    float inset = band < 4 ? 0.8f + ((h >> 23) % 5) * 0.3f          // kerb side
                                : band < 8 ? 7f - 0.8f - ((h >> 23) % 5) * 0.3f     // wall/yard side
                                : 2.6f + ((h >> 23) % 5) * 0.4f;                     // the middle
                    float x = alongX ? along : (side == 2 ? r.xMin + inset : r.xMax - inset);
                    float z = alongX ? (side == 0 ? r.yMin + inset : r.yMax - inset) : along;
                    int roll = (h >> 15) % 10;
                    int kind = roll < 3 ? 0 : (roll < 8 ? 1 : 2);
                    float size = (kind == 0 ? 3.2f : kind == 1 ? 2.6f : 2.4f) + ((h >> 19) % 10) * (kind == 1 ? 0.22f : 0.14f);
                    Decal(new Vector3(x, curb + 0.02f + (spot % 8) * 0.0006f, z), kind, size, (h >> 7) % 360);
                }
            }
            // on the road just off the south kerb (the lane cars park and drip in)
            float rz = r.yMin - 2.6f;
            Decal(new Vector3(Mathf.Lerp(r.xMin + 4f, r.xMax - 4f, (hash % 101) / 100f), 0.052f, rz), 1, 3.2f, hash % 360);
            Decal(new Vector3(Mathf.Lerp(r.xMin + 4f, r.xMax - 4f, ((hash >> 7) % 101) / 100f), 0.054f, rz - 2f), 0, 4f, (hash >> 3) % 360);
            if (hash % 2 == 0)
                Decal(new Vector3(Mathf.Lerp(r.xMin + 4f, r.xMax - 4f, ((hash >> 11) % 101) / 100f), 0.056f, r.yMin - 1.4f), 3, 3.2f, (hash >> 5) % 360);
        }

        /// <summary>A kerbside mailbox on a post at the end of a drive.</summary>
        static void Mailbox(Vector3 at, Color c)
        {
            Box("Mailbox Post", at + Vector3.up * 0.55f, new Vector3(0.1f, 1.1f, 0.1f), new Color(0.35f, 0.28f, 0.2f), false, Surface.Paint);
            Box("Mailbox", at + Vector3.up * 1.17f, new Vector3(0.26f, 0.24f, 0.5f), c, false, Surface.Paint);
            Box("Mailbox Flag", at + new Vector3(0.14f, 1.27f, 0.1f), new Vector3(0.02f, 0.16f, 0.06f), new Color(0.8f, 0.1f, 0.08f), false, Surface.Paint);
        }

        /// <summary>The beach boardwalk along the top of the sand: planks, rails on the sand side, food stands
        /// with striped awnings every so often.</summary>
        static void Boardwalk(float x0, float x1, float z0, float z1)
        {
            Color plank = new Color(0.80f, 0.66f, 0.50f);
            float xc = (x0 + x1) * 0.5f, w = x1 - x0;
            for (float z = z0; z < z1; z += 100f)
            {
                float len = Mathf.Min(100f, z1 - z);
                Box("Boardwalk", new Vector3(xc, 0.06f, z + len * 0.5f), new Vector3(w, 0.12f, len), plank, false, Surface.Wood, w / 1.6f, len / 1.6f);
                for (float p = z; p < z + len; p += 4f)
                    Box("Boardwalk Post", new Vector3(x1 - 0.1f, 0.55f, p), new Vector3(0.12f, 1f, 0.12f), plank * 0.8f, false, Surface.Wood, 0.1f, 0.6f);
                Box("Boardwalk Rail", new Vector3(x1 - 0.1f, 1.02f, z + len * 0.5f), new Vector3(0.1f, 0.08f, len), plank * 0.8f, false, Surface.Wood, 0.1f, len / 1.6f);
            }
            Color[] stripes = { new Color(0.9f, 0.2f, 0.2f), new Color(0.2f, 0.5f, 0.9f), new Color(0.95f, 0.75f, 0.15f), new Color(0.2f, 0.65f, 0.45f) };
            int k = 0;
            for (float z = z0 + 60f; z < z1 - 20f; z += 140f, k++)
            {
                Vector3 at = new Vector3(x0 + 1.8f, 0.12f, z);
                Box("Food Stand", at + Vector3.up * 1.2f, new Vector3(2.4f, 2.4f, 3.4f), new Color(0.93f, 0.92f, 0.88f), true, Surface.Paint);
                Box("Food Stand Counter", at + new Vector3(1.3f, 1.05f, 0f), new Vector3(0.3f, 0.08f, 3.2f), new Color(0.6f, 0.5f, 0.4f), false, Surface.Paint);
                Box("Food Stand Window", at + new Vector3(1.21f, 1.6f, 0f), new Vector3(0.02f, 0.9f, 2.6f), new Color(0.1f, 0.1f, 0.1f), false);
                for (int s = 0; s < 4; s++)
                    Box("Food Stand Awning", at + new Vector3(1.8f, 2.55f, -1.275f + s * 0.85f), new Vector3(1.4f, 0.06f, 0.85f), s % 2 == 0 ? stripes[k % stripes.Length] : Color.white, false, Surface.Paint);
                Prims.Make(PrimitiveType.Cylinder, "Stand Umbrella Pole", R, at + new Vector3(3.6f, 1.1f, 2.4f), new Vector3(0.06f, 1.1f, 0.06f), Color.white, false);
                Box("Picnic Table", at + new Vector3(3.6f, 0.75f, 2.4f), new Vector3(1.4f, 0.06f, 0.8f), new Color(0.55f, 0.45f, 0.35f), false, Surface.Paint);
                JunkPlaced++;
            }
        }
    }
}
