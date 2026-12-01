using System.Collections.Generic;
using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// Makes every house its own: a wall palette (muted stucco, brick, wood siding or paint), a roof colour and a
    /// trim colour per lot, a different height, and its own yard dressing (fence or wall, driveway and garage,
    /// porch, AC unit, bins, mailbox). Some lots get a built house instead of a kit model, with its own window
    /// layout. Everything comes from the lot's position and the city seed, never the shared random numbers, so
    /// the rest of the city does not move. Neighbouring lots never share the same model, palette and roof.
    /// </summary>
    public static class HouseStyle
    {
        public enum WallKind { Stucco, Brick, Siding, Paint }

        public struct WallPaint
        {
            public string name; public Color color; public WallKind kind;
            public WallPaint(string n, float r, float g, float b, WallKind k) { name = n; color = new Color(r, g, b); kind = k; }
        }

        public static readonly WallPaint[] Walls =
        {
            new WallPaint("sand stucco", 0.80f, 0.74f, 0.62f, WallKind.Stucco),
            new WallPaint("adobe stucco", 0.74f, 0.64f, 0.53f, WallKind.Stucco),
            new WallPaint("bone stucco", 0.84f, 0.80f, 0.71f, WallKind.Stucco),
            new WallPaint("tan stucco", 0.69f, 0.61f, 0.49f, WallKind.Stucco),
            new WallPaint("salmon stucco", 0.78f, 0.62f, 0.52f, WallKind.Stucco),
            new WallPaint("sage stucco", 0.64f, 0.66f, 0.58f, WallKind.Stucco),
            new WallPaint("red brick", 0.56f, 0.34f, 0.27f, WallKind.Brick),
            new WallPaint("tan brick", 0.66f, 0.50f, 0.38f, WallKind.Brick),
            new WallPaint("dark brick", 0.46f, 0.31f, 0.27f, WallKind.Brick),
            new WallPaint("blue-grey siding", 0.60f, 0.65f, 0.66f, WallKind.Siding),
            new WallPaint("olive siding", 0.57f, 0.59f, 0.48f, WallKind.Siding),
            new WallPaint("greige siding", 0.70f, 0.66f, 0.58f, WallKind.Siding),
            new WallPaint("stained wood", 0.50f, 0.42f, 0.34f, WallKind.Siding),
            new WallPaint("faded blue paint", 0.60f, 0.67f, 0.73f, WallKind.Paint),
            new WallPaint("faded mustard paint", 0.80f, 0.71f, 0.49f, WallKind.Paint),
            new WallPaint("faded rose paint", 0.71f, 0.56f, 0.53f, WallKind.Paint),
            new WallPaint("faded mint paint", 0.60f, 0.67f, 0.58f, WallKind.Paint),
            new WallPaint("dirty white paint", 0.84f, 0.82f, 0.78f, WallKind.Paint),
        };

        public static readonly Color[] Roofs =
        {
            new Color(0.42f, 0.38f, 0.34f),   // brown shingle
            new Color(0.34f, 0.34f, 0.34f),   // grey shingle
            new Color(0.60f, 0.36f, 0.28f),   // terracotta
            new Color(0.25f, 0.25f, 0.27f),   // dark asphalt
            new Color(0.50f, 0.46f, 0.40f),   // weathered tan
            new Color(0.40f, 0.44f, 0.46f),   // slate
        };

        public static readonly Color[] Trims =
        {
            new Color(0.86f, 0.84f, 0.78f), new Color(0.30f, 0.26f, 0.22f), new Color(0.60f, 0.58f, 0.54f),
            new Color(0.68f, 0.60f, 0.46f), new Color(0.36f, 0.40f, 0.38f),
        };

        public struct Lot { public int gx, gz; public string model; public int wall, roof, trim; public bool built; public Vector3 position; public float doorSide; }
        public static readonly List<Lot> Lots = new List<Lot>();
        static readonly Dictionary<long, Lot> s_byCell = new Dictionary<long, Lot>();
        public static int Dressings { get; private set; }

        static readonly Dictionary<string, Texture2D> s_tex = new Dictionary<string, Texture2D>();
        static readonly Dictionary<(Material, string), Material> s_mats = new Dictionary<(Material, string), Material>();
        static Color[] s_base;
        static int s_baseW, s_baseH;

        public static void Reset()
        {
            Lots.Clear();
            Buildings.Clear();
            s_byCell.Clear();
            Dressings = 0;
            s_mats.Clear();
            s_chain = null;
            ChainLinks = 0;
        }

        static Material s_chain;
        static MaterialPropertyBlock s_chainBlock;
        public static int ChainLinks { get; private set; }

        /// <summary>Galvanised wire mesh (Resources/Textures/ChainLink, made by Tools/build_foliage.py): Standard shader in cut-out mode, so you see through it.</summary>
        public static Material ChainMaterial
        {
            get
            {
                if (s_chain != null)
                    return s_chain;
                Texture2D tex = Resources.Load<Texture2D>("Textures/ChainLink");
                s_chain = new Material(Shader.Find("Standard")) { name = "Chain Link", color = new Color(0.78f, 0.79f, 0.80f) };
                if (tex != null)
                {
                    s_chain.mainTexture = tex;
                    s_chain.SetFloat("_Mode", 1f);
                    s_chain.SetFloat("_Cutoff", 0.45f);
                    s_chain.SetOverrideTag("RenderType", "TransparentCutout");
                    s_chain.EnableKeyword("_ALPHATEST_ON");
                    s_chain.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
                }
                s_chain.SetFloat("_Metallic", 0.55f);
                s_chain.SetFloat("_Glossiness", 0.45f);
                s_chain.enableInstancing = true;
                return s_chain;
            }
        }

        public static bool ChainIsCutout => ChainMaterial.IsKeywordEnabled("_ALPHATEST_ON") && ChainMaterial.mainTexture != null;

        static void ChainFence(Transform yard, float s0, float s1, float z)
        {
            float len = s1 - s0, mid = (s0 + s1) * 0.5f;
            Color post = new Color(0.55f, 0.56f, 0.56f);
            var mesh = Prims.Box("Chain Link", yard, new Vector3(mid, 0.62f, z), new Vector3(len, 1.15f, 0.01f), Color.white, false);
            var r = mesh.GetComponent<Renderer>();
            r.sharedMaterial = ChainMaterial;
            if (s_chainBlock == null) s_chainBlock = new MaterialPropertyBlock();
            s_chainBlock.Clear();
            s_chainBlock.SetVector("_MainTex_ST", new Vector4(len / 0.9f, 1.15f / 0.9f, 0f, 0f));   // a 0.9 m repeat of the diamond mesh
            r.SetPropertyBlock(s_chainBlock);
            Prims.Box("Fence Top Rail", yard, new Vector3(mid, 1.22f, z), new Vector3(len, 0.05f, 0.05f), post, false, Surface.Paint);
            for (float x = s0; x <= s1 + 0.01f; x += Mathf.Max(0.5f, len / Mathf.Max(1f, Mathf.Round(len / 2.4f))))
                Prims.Box("Fence Post", yard, new Vector3(x, 0.64f, z), new Vector3(0.06f, 1.28f, 0.06f), post, false, Surface.Paint);
            ChainLinks++;
        }

        static long Key(int gx, int gz) => ((long)gx << 32) ^ (uint)gz;

        public static uint Hash(int a, int b, int c)
        {
            unchecked
            {
                uint h = (uint)(a * 73856093) ^ (uint)(b * 19349663) ^ (uint)(c * 83492791);
                h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
                return h;
            }
        }

        static bool Same(Lot a, Lot b) => a.model == b.model && a.wall == b.wall && a.roof == b.roof;

        /// <summary>Picks a palette for a lot that no neighbour already has (wall and full combo both differ).</summary>
        public static Lot Choose(int gx, int gz, string model, bool built, int seed, Vector3 position, float doorSide)
        {
            uint h = Hash(gx * 7 + 3, gz * 13 + 5, seed);
            var lot = new Lot { gx = gx, gz = gz, model = model, built = built, position = position, doorSide = doorSide,
                wall = (int)(h % (uint)Walls.Length), roof = (int)((h >> 8) % (uint)Roofs.Length), trim = (int)((h >> 16) % (uint)Trims.Length) };
            for (int tries = 0; tries < Walls.Length * Roofs.Length; tries++)
            {
                bool clash = false;
                for (int dx = -1; dx <= 1 && !clash; dx++)
                    for (int dz = -1; dz <= 1 && !clash; dz++)
                    {
                        if (dx == 0 && dz == 0) continue;
                        if (s_byCell.TryGetValue(Key(gx + dx, gz + dz), out Lot n) && (n.wall == lot.wall || Same(n, lot)))
                            clash = true;
                    }
                if (!clash) break;
                lot.wall = (lot.wall + 5) % Walls.Length;           // 5 is coprime with 18, so every paint gets a turn
                if (tries % Walls.Length == Walls.Length - 1) lot.roof = (lot.roof + 1) % Roofs.Length;
            }
            Lots.Add(lot);
            s_byCell[Key(gx, gz)] = lot;
            return lot;
        }

        public struct Building { public int gx, gz; public Surface skin; public Color color; }
        public static readonly List<Building> Buildings = new List<Building>();

        /// <summary>Returns the colour, or the next one in the palette, so no neighbouring building has the same skin and colour.</summary>
        public static Color DistinctBuilding(int gx, int gz, Surface skin, Color color, Color[] palette)
        {
            int start = System.Array.IndexOf(palette, color);
            for (int t = 0; t <= palette.Length; t++)
            {
                Color c = start < 0 ? color : palette[(start + t) % palette.Length];
                bool clash = false;
                foreach (Building b in Buildings)
                    if (Mathf.Abs(b.gx - gx) <= 1 && Mathf.Abs(b.gz - gz) <= 1 && b.skin == skin && b.color == c) { clash = true; break; }
                if (!clash || start < 0) { color = c; break; }
            }
            Buildings.Add(new Building { gx = gx, gz = gz, skin = skin, color = color });
            return color;
        }

        // ---- kit models: repaint the shared colour atlas per palette ----

        static bool LoadBase()
        {
            if (s_base != null) return true;
            var bytes = Resources.Load<TextAsset>("Palettes/SuburbanColormap");
            if (bytes == null) return false;
            var t = new Texture2D(2, 2, TextureFormat.RGB24, false);
            if (!t.LoadImage(bytes.bytes)) return false;
            s_base = t.GetPixels();
            s_baseW = t.width; s_baseH = t.height;
            Object.Destroy(t);
            return true;
        }

        // the Kenney atlas is 8 x 4 swatches of 64 x 128 (top row black). Which ones are walls, roofs and trim:
        // walls are the pale creams, roofs the two (formerly mint) shingle swatches, trim the near-white and light grey.
        static int SwatchClass(int sx, int syFromTop)
        {
            if ((sx == 0 && syFromTop == 1) || (sx == 1 && syFromTop == 3)) return 2;       // roof
            if ((sx == 3 && syFromTop == 2) || (sx == 7 && syFromTop == 2) || (sx == 6 && syFromTop == 2)) return 1; // walls
            if ((sx == 5 && syFromTop == 1) || (sx == 2 && syFromTop == 2)) return 3;       // trim
            return 0;
        }

        static Texture2D Variant(Lot lot)
        {
            string key = lot.wall + "/" + lot.roof + "/" + lot.trim;
            if (s_tex.TryGetValue(key, out Texture2D tex) && tex != null) return tex;
            if (!LoadBase()) return null;
            var px = new Color[s_base.Length];
            Color wall = Walls[lot.wall].color, roof = Roofs[lot.roof], trim = Trims[lot.trim];
            var rng = new System.Random(lot.wall * 131 + lot.roof * 17 + lot.trim);
            int sw = s_baseW / 8, sh = s_baseH / 4;
            for (int y = 0; y < s_baseH; y++)
                for (int x = 0; x < s_baseW; x++)
                {
                    int i = y * s_baseW + x;
                    Color c = s_base[i];
                    int cls = SwatchClass(x / sw, 3 - y / sh);                 // texture rows run bottom-up
                    if (cls != 0)
                    {
                        Color target = cls == 1 ? wall : cls == 2 ? roof : trim;
                        float lum = c.grayscale;
                        float refLum = cls == 1 ? 0.88f : cls == 2 ? 0.42f : 0.74f;
                        c = target * Mathf.Clamp(lum / refLum, 0.55f, 1.15f);
                    }
                    // weathering: every face samples a slightly different shade, so walls look sun-worn and dirty
                    float grime = 1f - 0.07f * (float)rng.NextDouble();
                    px[i] = new Color(c.r * grime, c.g * grime, c.b * grime, 1f);
                }
            tex = new Texture2D(s_baseW, s_baseH, TextureFormat.RGB24, true) { name = "Colormap " + key, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels(px);
            tex.Apply(true, true);
            s_tex[key] = tex;
            return tex;
        }

        public static void PaintKit(GameObject house, Lot lot)
        {
            Texture2D tex = Variant(lot);
            if (tex == null) return;
            string key = tex.name;
            foreach (Renderer r in house.GetComponentsInChildren<Renderer>())
            {
                Material[] mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    Material m = mats[i];
                    if (m == null || m.mainTexture == null || !m.mainTexture.name.ToLower().Contains("colormap")) continue;
                    if (!s_mats.TryGetValue((m, key), out Material v))
                    {
                        v = new Material(m) { name = m.name + " " + key, mainTexture = tex };
                        s_mats[(m, key)] = v;
                    }
                    mats[i] = v;
                }
                r.sharedMaterials = mats;
            }
        }

        // ---- built houses: own walls, windows and roof ----

        /// <summary>A one or two storey house with its own window layout, trim, hip roof and porch.</summary>
        public static Vector3 BuildHouse(Transform block, Lot lot, Vector3 centre, float w, float d, float doorSide, uint h)
        {
            WallPaint paint = Walls[lot.wall];
            Surface skin = paint.kind == WallKind.Brick ? Surface.FacadeBrick : Surface.Stucco;
            int floors = (h & 3) == 0 ? 2 : 1;
            float floorH = 3.0f + 0.3f * ((h >> 3) & 1);
            float height = floors * floorH + 0.3f;
            Color trim = Trims[lot.trim];

            var house = new GameObject("Built House").transform;
            house.SetParent(block, false);
            house.localPosition = centre;
            GameObject walls = Prims.Box("House", house, new Vector3(0f, height * 0.5f, 0f), new Vector3(w, height, d), paint.color, true, skin,
                Mathf.Max(1f, w / 4f), Mathf.Max(1f, height / 4f));
            walls.isStatic = true;
            if (paint.kind == WallKind.Siding)
            {
                // lap siding: thin horizontal boards proud of the wall on the front and back
                for (float y = 0.35f; y < height - 0.2f; y += 0.32f)
                    for (int side = -1; side <= 1; side += 2)
                        Prims.Box("Siding", house, new Vector3(0f, y, side * (d * 0.5f + 0.02f)), new Vector3(w, 0.05f, 0.04f), paint.color * 0.86f, false);
            }
            // a plinth and a band of trim at each floor
            Prims.Box("Plinth", house, new Vector3(0f, 0.25f, 0f), new Vector3(w + 0.12f, 0.5f, d + 0.12f), paint.color * 0.7f, false, Surface.Concrete, 2f, 1f);
            for (int f = 1; f <= floors; f++)
                Prims.Box("Trim", house, new Vector3(0f, f * floorH + 0.15f, 0f), new Vector3(w + 0.16f, 0.18f, d + 0.16f), trim, false);

            // windows: count, size and spacing differ per house
            int perFloor = 2 + (int)((h >> 5) % 3u);
            float winW = 0.9f + 0.25f * ((h >> 7) % 3u), winH = 1.1f + 0.2f * ((h >> 9) % 3u);
            Material glass = Prims.Mat(new Color(0.16f, 0.19f, 0.22f), Surface.Glass);
            for (int f = 0; f < floors; f++)
            {
                float wy = f * floorH + 1.55f;
                for (int side = -1; side <= 1; side += 2)
                    for (int i = 0; i < perFloor; i++)
                    {
                        float wx = (i + 0.5f) / perFloor * w - w * 0.5f;
                        if (f == 0 && side == (int)doorSide && Mathf.Abs(wx) < 1.2f) continue;     // leave room for the door
                        float z = side * (d * 0.5f + 0.04f);
                        var pane = Prims.Box("Window", house, new Vector3(wx, wy, z), new Vector3(winW, winH, 0.04f), Color.white, false);
                        pane.GetComponent<Renderer>().sharedMaterial = glass;
                        Prims.Box("Sill", house, new Vector3(wx, wy - winH * 0.5f - 0.06f, z + side * 0.04f), new Vector3(winW + 0.25f, 0.1f, 0.14f), trim, false);
                        Prims.Box("Head", house, new Vector3(wx, wy + winH * 0.5f + 0.05f, z + side * 0.02f), new Vector3(winW + 0.16f, 0.1f, 0.08f), trim, false);
                    }
                // side windows
                for (int side = -1; side <= 1; side += 2)
                {
                    var pane = Prims.Box("Window", house, new Vector3(side * (w * 0.5f + 0.04f), wy, 0f), new Vector3(0.04f, winH, winW), Color.white, false);
                    pane.GetComponent<Renderer>().sharedMaterial = glass;
                }
            }
            float doorZ = doorSide * (d * 0.5f + 0.05f);
            Prims.Box("Door", house, new Vector3(0f, 1.1f, doorZ), new Vector3(1.05f, 2.2f, 0.08f), Trims[(lot.trim + 1) % Trims.Length] * 0.7f, false);

            // roof: a hip roof, flat with a parapet on stucco boxes now and then
            bool flat = paint.kind == WallKind.Stucco && ((h >> 11) & 3) == 0;
            if (flat)
            {
                Prims.Box("Parapet", house, new Vector3(0f, height + 0.3f, 0f), new Vector3(w + 0.3f, 0.6f, d + 0.3f), paint.color * 0.9f, false, Surface.Stucco, 2f, 1f);
                Prims.Box("Flat Roof", house, new Vector3(0f, height + 0.35f, 0f), new Vector3(w - 0.2f, 0.6f, d - 0.2f), Roofs[lot.roof], false, Surface.Asphalt, 2f, 2f);
            }
            else
            {
                bool turned = d > w;
                float rise = (0.30f + 0.08f * ((h >> 13) % 3u)) * Mathf.Min(w, d) * 0.5f + 0.5f;
                GameObject roof = MeshBuilder.Part("Roof", house, CityBuilder.HipRoofMesh(turned ? d : w, turned ? w : d, rise, 0.6f),
                    Prims.Mat(Roofs[lot.roof], Surface.RoofTile), new Vector3(0f, height, 0f));
                if (turned) roof.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            }

            // porch on about half
            if (((h >> 15) & 1) == 0)
            {
                float pz = doorSide * (d * 0.5f + 1.0f);
                Prims.Box("Porch", house, new Vector3(0f, 0.12f, pz), new Vector3(3.6f, 0.24f, 2.0f), new Color(0.62f, 0.60f, 0.56f), false, Surface.Concrete, 1f, 1f);
                Prims.Box("Porch Roof", house, new Vector3(0f, 2.65f, pz), new Vector3(4.0f, 0.14f, 2.3f), trim, false);
                for (int post = -1; post <= 1; post += 2)
                    Prims.Box("Post", house, new Vector3(post * 1.75f, 1.35f, pz + doorSide * 0.9f), new Vector3(0.14f, 2.6f, 0.14f), trim, false);
            }
            return new Vector3(w, height, d);
        }

        // ---- the yard ----

        static void Cut(List<Vector2> runs, float a, float b)
        {
            for (int i = runs.Count - 1; i >= 0; i--)
            {
                Vector2 r = runs[i];
                if (b <= r.x || a >= r.y) continue;
                runs.RemoveAt(i);
                if (a > r.x) runs.Add(new Vector2(r.x, a));
                if (b < r.y) runs.Add(new Vector2(b, r.y));
            }
        }

        /// <summary>Fence or block wall along the street, a driveway with a garage or carport, an AC unit, bins and a mailbox.</summary>
        public static void DressYard(Transform block, Lot lot, Vector3 centre, float lotSize, Vector3 houseSize, float doorSide, uint h)
        {
            var yard = new GameObject("Yard").transform;
            yard.SetParent(block, false);
            yard.localPosition = centre;
            float half = lotSize * 0.5f - 0.6f;
            float frontZ = doorSide * half;
            Color trim = Trims[lot.trim];
            int fence = (int)(h % 4u);   // 0 picket, 1 block wall, 2 chain link, 3 none
            float gateHalf = 1.6f;
            float driveX = ((h >> 4) & 1) == 0 ? -1f : 1f;
            float driveCentre = driveX * (houseSize.x * 0.5f + 2.0f);
            bool driveFits = Mathf.Abs(driveCentre) + 1.6f < half;
            if (!driveFits) driveCentre = driveX * (half - 1.8f);

            if (fence != 3)
            {
                // the street edge, minus the front path and the driveway
                var runs = new List<Vector2> { new Vector2(-half, half) };
                Cut(runs, -gateHalf, gateHalf);
                Cut(runs, driveCentre - 1.7f, driveCentre + 1.7f);
                foreach (Vector2 run in runs)
                {
                    float s0 = run.x, s1 = run.y, len = s1 - s0, mid = (s0 + s1) * 0.5f;
                    if (len < 0.4f) continue;
                    switch (fence)
                    {
                        case 0:
                            Prims.Box("Fence Rail", yard, new Vector3(mid, 0.75f, frontZ), new Vector3(len, 0.08f, 0.05f), trim, false);
                            for (float x = s0 + 0.1f; x < s1; x += 0.34f)
                                Prims.Box("Picket", yard, new Vector3(x, 0.5f, frontZ), new Vector3(0.09f, 1.0f, 0.04f), trim, false);
                            break;
                        case 1:
                            Prims.Box("Yard Wall", yard, new Vector3(mid, 0.55f, frontZ), new Vector3(len, 1.1f, 0.25f), Walls[lot.wall].color * 0.82f, true, Surface.Stucco, len / 2f, 0.5f);
                            break;
                        default:
                            ChainFence(yard, s0, s1, frontZ);
                            break;
                    }
                }
            }

            // driveway slab from the street to a garage or carport beside the house
            float driveLen = Mathf.Max(3f, half - houseSize.z * 0.25f);
            float driveZ = doorSide * (half - driveLen * 0.5f);
            Prims.Box("Driveway", yard, new Vector3(driveCentre, 0.03f, driveZ), new Vector3(3.2f, 0.06f, driveLen), new Color(0.66f, 0.64f, 0.60f), false, Surface.Concrete, 1f, driveLen / 3f);
            float garageZ = doorSide * (half - driveLen) ;
            int garage = (int)((h >> 6) % 3u);   // 0 garage, 1 carport, 2 nothing
            if (garage == 0 && driveFits)
            {
                Prims.Box("Garage", yard, new Vector3(driveCentre, 1.4f, garageZ - doorSide * 2.6f), new Vector3(3.6f, 2.8f, 5.2f), Walls[lot.wall].color, true, Surface.Stucco, 1f, 1f);
                Prims.Box("Garage Door", yard, new Vector3(driveCentre, 1.1f, garageZ + doorSide * 0.02f), new Vector3(2.8f, 2.2f, 0.06f), trim * 0.9f, false, Surface.Paint);
                Prims.Box("Garage Roof", yard, new Vector3(driveCentre, 2.86f, garageZ - doorSide * 2.6f), new Vector3(3.9f, 0.14f, 5.5f), Roofs[lot.roof], false, Surface.Asphalt, 1f, 1f);
            }
            else if (garage == 1)
            {
                Prims.Box("Carport Roof", yard, new Vector3(driveCentre, 2.5f, garageZ - doorSide * 1.5f), new Vector3(3.4f, 0.1f, 4.0f), new Color(0.55f, 0.55f, 0.53f), false, Surface.Paint);
                for (int px = -1; px <= 1; px += 2)
                    for (int pz = -1; pz <= 1; pz += 2)
                        Prims.Box("Carport Post", yard, new Vector3(driveCentre + px * 1.55f, 1.25f, garageZ - doorSide * 1.5f + pz * 1.8f), new Vector3(0.1f, 2.5f, 0.1f), new Color(0.5f, 0.5f, 0.5f), false, Surface.Paint);
            }

            // AC unit on the side wall, bins by the drive, a mailbox at the kerb
            float side = -driveX;
            Color metal = new Color(0.60f, 0.61f, 0.60f);
            Prims.Box("AC Unit", yard, new Vector3(side * (houseSize.x * 0.5f + 0.45f), 0.45f, ((h >> 9) & 1) == 0 ? 0f : -doorSide * houseSize.z * 0.25f), new Vector3(0.8f, 0.9f, 0.8f), metal, false, Surface.Paint);
            Color bin = ((h >> 10) & 1) == 0 ? new Color(0.18f, 0.26f, 0.20f) : new Color(0.22f, 0.22f, 0.24f);
            for (int b = 0; b < 1 + (int)((h >> 11) & 1); b++)
                Prims.Box("Bin", yard, new Vector3(driveCentre + driveX * (1.9f + b * 0.7f), 0.5f, doorSide * (half - 1.2f)), new Vector3(0.6f, 1.0f, 0.7f), bin, false, Surface.Rubber);
            Prims.Box("Mailbox Post", yard, new Vector3(gateHalf + 0.5f, 0.55f, doorSide * (half + 0.3f)), new Vector3(0.08f, 1.1f, 0.08f), new Color(0.35f, 0.3f, 0.25f), false);
            Prims.Box("Mailbox", yard, new Vector3(gateHalf + 0.5f, 1.15f, doorSide * (half + 0.3f)), new Vector3(0.25f, 0.25f, 0.45f), ((h >> 12) & 1) == 0 ? new Color(0.25f, 0.28f, 0.30f) : trim, false, Surface.Paint);
            Dressings++;
            Grit.Cull(yard, 0.015f);
        }
    }
}
