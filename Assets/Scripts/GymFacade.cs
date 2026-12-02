using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// The Iron Pit Gym from outside: a brick building with a plinth, pilasters and a coped parapet, a glazed
    /// storefront (two ribbon windows either side of the entrance, steel mullions, concrete sills), a steel canopy over
    /// the door with downlights, the name board framed in neon and lit by two gooseneck lamps, wall lamps, a paved
    /// forecourt with bollards, a bike rack and a bin, and a small car park to the south with painted bays, wheel
    /// stops, a sign and a lamp post. Everything is built here from boxes, cylinders and the game's own generated
    /// surfaces: no imported art. Lamps come on when it is dark (<see cref="GymFacadeLights"/>).
    /// </summary>
    public static class GymFacade
    {
        public const float WindowZ0 = 1.8f, WindowZ1 = 4.8f, SillY = 1.4f, HeadY = 2.6f;
        public static int Windows { get; private set; }
        public static int Bays { get; private set; }
        public static int Lamps { get; private set; }

        static readonly Color Brick = new Color(0.62f, 0.34f, 0.27f), Plinth = new Color(0.30f, 0.30f, 0.31f), Steel = new Color(0.16f, 0.17f, 0.18f),
            Cap = new Color(0.55f, 0.54f, 0.52f), Red = new Color(0.72f, 0.14f, 0.10f), Paint = new Color(0.86f, 0.86f, 0.84f);

        /// <summary>A box from its extents (local x, y, z ranges). Brick gets the gym's own generated brick, tiled to the face.</summary>
        static GameObject B(string name, Transform p, float x0, float x1, float y0, float y1, float z0, float z1, Color c, Surface s = Surface.Plain, bool col = false, float tx = 1f, float ty = 1f)
        {
            if (s == Surface.FacadeBrick)
            {
                // the dirt that rain splashes up a wall: the bottom metre and a bit of every brick face is grimy
                const float splitY = 1.4f;
                if (y1 <= splitY + 0.05f) return BrickPiece(name, p, x0, x1, y0, y1, z0, z1, c, col, true);
                if (y0 < splitY - 0.2f)
                {
                    BrickPiece(name, p, x0, x1, y0, splitY, z0, z1, c, col, true);
                    return BrickPiece(name, p, x0, x1, splitY, y1, z0, z1, c, col, false);
                }
                return BrickPiece(name, p, x0, x1, y0, y1, z0, z1, c, col, false);
            }
            return Prims.Box(name, p, new Vector3((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, (z0 + z1) * 0.5f), new Vector3(x1 - x0, y1 - y0, z1 - z0), c, col, s, tx, ty);
        }

        /// <summary>One brick-faced box: each piece starts its brick at a different place in the pattern, so no two walls repeat.</summary>
        static GameObject BrickPiece(string name, Transform p, float x0, float x1, float y0, float y1, float z0, float z1, Color c, bool col, bool grime)
        {
            GameObject go = Prims.Box(name, p, new Vector3((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, (z0 + z1) * 0.5f), new Vector3(x1 - x0, y1 - y0, z1 - z0), c, col, Surface.Plain, 1f, 1f);
            Renderer r = go.GetComponent<Renderer>();
            r.sharedMaterial = BrickMaterial(grime);
            float w = Mathf.Max(x1 - x0, z1 - z0), h = y1 - y0;
            int ix = Mathf.RoundToInt(x0 * 37f + z0 * 53f), iy = Mathf.RoundToInt(y0 * 29f);
            float offU = TexNoise.Hash(ix, iy, 61);
            // courses line up between neighbours: the vertical offset moves in whole courses; the grime band always starts at the ground
            float offV = grime ? 0f : Mathf.Floor(TexNoise.Hash(ix, iy, 67) * 32f) / 32f;
            var mpb = new MaterialPropertyBlock();
            mpb.SetVector("_MainTex_ST", new Vector4(Mathf.Max(0.25f, w / BrickTileW), Mathf.Max(0.12f, h / BrickTileH), offU, offV));
            r.SetPropertyBlock(mpb);
            return go;
        }

        const float BrickTileW = 3.44f, BrickTileH = 2.08f;   // a tile of the brick texture: 16 bricks across, 32 courses up

        static Material s_brick, s_brickGrime;
        /// <summary>
        /// Red-brown brick in running bond, drawn here: 16 bricks by 32 courses (3.44 m by 2.08 m of wall) with mortar, a
        /// lit top edge and a shaded bottom edge on every brick, per-brick tone, burnt and pale ones, soot patches, and
        /// efflorescence streaks. The grime version darkens towards the ground: rain-splashed dirt, a damp band and moss.
        /// </summary>
        static Material BrickMaterial(bool grime)
        {
            if (grime ? s_brickGrime != null : s_brick != null) return grime ? s_brickGrime : s_brick;
            const int n = 512, bw = 32, bh = 16;
            var tex = new Texture2D(n, n, TextureFormat.RGB24, true) { name = grime ? "Gym Brick Grime" : "Gym Brick", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear, anisoLevel = 4 };
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    int row = y / bh, off = (row % 2) * (bw / 2);
                    int bx = ((x + off) % n) / bw;
                    int lx = (x + off) % bw, ly = y % bh;
                    bool mortar = lx < 2 || ly < 2;
                    float tone = TexNoise.Hash(bx, row, 11);
                    float grain = TexNoise.Hash(x, y, 5);
                    Color brick = Color.Lerp(new Color(0.50f, 0.24f, 0.18f), new Color(0.72f, 0.40f, 0.29f), tone);
                    float second = TexNoise.Hash(bx, row, 29);
                    if (second > 0.94f) brick = Color.Lerp(brick, new Color(0.30f, 0.15f, 0.13f), 0.75f);          // overburnt
                    else if (second < 0.05f) brick = Color.Lerp(brick, new Color(0.78f, 0.55f, 0.42f), 0.6f);      // underfired, pale
                    brick *= 0.86f + 0.2f * grain;
                    // each brick is slightly proud: light on its top edge, dark on its lower edge
                    if (!mortar && ly >= bh - 3) brick *= 1.10f;
                    else if (!mortar && ly <= 3) brick *= 0.84f;
                    if (!mortar && (lx == 2 || lx >= bw - 2)) brick *= 0.93f;
                    Color mort = new Color(0.60f, 0.58f, 0.54f) * (0.82f + 0.22f * TexNoise.Hash(x / 2, y / 2, 17));
                    Color col = mortar ? mort : brick;
                    // soot and weathering over the whole wall: broad soft patches, and pale salt streaks under some bricks
                    float blotch = Mathf.Clamp01(TexNoise.Hash(x / 24, y / 24, 3) * 1.6f - 0.55f);
                    col = Color.Lerp(col, col * 0.62f, blotch * 0.55f);
                    if (TexNoise.Hash(x / 3, bx, 41) > 0.985f && ly < bh / 2) col = Color.Lerp(col, new Color(0.82f, 0.80f, 0.76f), 0.35f);
                    if (grime)
                    {
                        // y runs up from the ground over the first metre (a metre is half the texture height here)
                        float up = y / (n * 0.5f);   // 0 at the ground, 1 at one metre
                        float rise = Mathf.Clamp01(1f - up);
                        float splash = rise * rise;                                   // thickest at the ground, fading quickly
                        float edge = TexNoise.Hash(x / 6, 0, 53);                     // ragged top edge of the splash
                        splash = Mathf.Clamp01(splash * (0.6f + 0.9f * edge) + (up < 0.18f ? 0.35f : 0f));
                        Color dirt = new Color(0.20f, 0.17f, 0.14f);
                        col = Color.Lerp(col, dirt, splash * 0.78f);
                        // a damp green-black band right at the foot, with moss in the mortar
                        if (up < 0.1f && TexNoise.Hash(x / 5, y / 5, 71) > 0.55f) col = Color.Lerp(col, new Color(0.15f, 0.23f, 0.12f), 0.6f * (1f - up * 10f));
                        // vertical runs of water stain over the lower brick
                        if (TexNoise.Hash(x / 4, 0, 83) > 0.8f) col *= 1f - 0.22f * rise;
                    }
                    px[y * n + x] = col;
                }
            tex.SetPixels(px);
            tex.Apply(true);
            Material m = new Material(Prims.Mat(Color.white, Surface.Concrete)) { name = grime ? "Gym Brick Grime" : "Gym Brick" };
            m.mainTexture = tex;
            m.color = Color.white;
            if (grime) s_brickGrime = m; else s_brick = m;
            return m;
        }

        static Material Emissive(Color c, float k)
        {
            Material m = new Material(Shader.Find("Standard")) { name = "Gym Lamp" };
            m.color = Color.Lerp(c, Color.white, 0.5f);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", c * k);
            return m;
        }

        static Light AddLight(Transform parent, Vector3 at, LightType type, float range, float intensity, Color color, float angle = 60f)
        {
            var go = new GameObject("Gym Facade Light");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            Light l = go.AddComponent<Light>();
            l.type = type; l.range = range; l.intensity = intensity; l.color = color; l.shadows = LightShadows.None;
            if (type == LightType.Spot) l.spotAngle = angle;
            l.enabled = false;   // GymFacadeLights switches them on in the dark
            Lamps++;
            return l;
        }

        public static void Build(Transform gym)
        {
            float hx = Lifestyle.GymHalfX, hz = Lifestyle.GymHalfZ, h = Lifestyle.GymWallHeight;
            Windows = Bays = Lamps = 0;
            Transform ex = new GameObject("Gym Exterior").transform;
            ex.SetParent(gym, false);
            var lights = ex.gameObject.AddComponent<GymFacadeLights>();
            float xe = hx + 0.1f;   // the wall's outer face

            // ---------- brick cladding on the four outer faces, over a concrete plinth ----------
            const float c = 0.1f;
            // east (the front), round the entrance and the two windows
            foreach (float s in new[] { -1f, 1f })
            {
                float a = Mathf.Min(s * 1.0f, s * 6.3f), b = Mathf.Max(s * 1.0f, s * 6.3f);
                B("Wall Plinth East", ex, xe, xe + c + 0.06f, 0f, 0.4f, a, b, Plinth, Surface.Concrete, true, 2f, 0.3f);
                float p0 = Mathf.Min(s * 1.0f, s * WindowZ0), p1 = Mathf.Max(s * 1.0f, s * WindowZ0);
                float q0 = Mathf.Min(s * WindowZ1, s * 6.3f), q1 = Mathf.Max(s * WindowZ1, s * 6.3f);
                float w0 = Mathf.Min(s * WindowZ0, s * WindowZ1), w1 = Mathf.Max(s * WindowZ0, s * WindowZ1);
                B("Wall Cladding East Pier", ex, xe, xe + c, 0.4f, h, p0, p1, Brick, Surface.FacadeBrick, true, 0.4f, 3f);
                B("Wall Cladding East Pier", ex, xe, xe + c, 0.4f, h, q0, q1, Brick, Surface.FacadeBrick, true, 0.8f, 3f);
                B("Wall Cladding East Spandrel", ex, xe, xe + c, 0.4f, SillY, w0, w1, Brick, Surface.FacadeBrick, true, 2f, 1f);
                B("Wall Cladding East Header", ex, xe, xe + c, HeadY, h, w0, w1, Brick, Surface.FacadeBrick, true, 2f, 1.5f);
            }
            B("Wall Cladding East Lintel", ex, xe, xe + c, Lifestyle.GymDoorHeight, h, -1.0f, 1.0f, Brick, Surface.FacadeBrick, true, 1.4f, 1f);
            // the other three faces
            B("Wall Plinth West", ex, -xe - c - 0.06f, -xe, 0f, 0.4f, -hz - 0.1f, hz + 0.1f, Plinth, Surface.Concrete, true, 6f, 0.3f);
            B("Wall Cladding West", ex, -xe - c, -xe, 0.4f, h, -hz - 0.1f, hz + 0.1f, Brick, Surface.FacadeBrick, true, 6f, 3f);
            foreach (float s in new[] { -1f, 1f })
            {
                float z0 = s > 0 ? hz + 0.1f : -hz - 0.1f - c, z1 = z0 + c;
                B("Wall Plinth " + (s > 0 ? "North" : "South"), ex, -xe - c, xe + c, 0f, 0.4f, s > 0 ? z0 : z0 - 0.06f, s > 0 ? z1 + 0.06f : z1, Plinth, Surface.Concrete, true, 6f, 0.3f);
                B("Wall Cladding " + (s > 0 ? "North" : "South"), ex, -xe - c, xe + c, 0.4f, h, z0, z1, Brick, Surface.FacadeBrick, true, 6f, 3f);
                // pilasters every 2.5 m break up the long walls
                for (int i = -2; i <= 2; i++)
                    B("Pilaster", ex, i * 2.4f - 0.14f, i * 2.4f + 0.14f, 0.4f, h, s > 0 ? z1 : z0 - 0.07f, s > 0 ? z1 + 0.07f : z0, Cap, Surface.Concrete, false, 1f, 3f);
            }
            for (int i = -2; i <= 2; i++)
                B("Pilaster", ex, -xe - c - 0.07f, -xe - c, 0.4f, h, i * 2.4f - 0.14f, i * 2.4f + 0.14f, Cap, Surface.Concrete, false, 1f, 3f);
            // a stone band under the roof edge, and the coped parapet above it
            B("Cornice", ex, -xe - c - 0.12f, xe + c + 0.16f, h - 0.1f, h + 0.08f, -hz - 0.28f, hz + 0.28f, Cap, Surface.Concrete, false, 6f, 0.3f);
            float py0 = h + 0.2f, py1 = h + 0.7f, pw = 0.22f;
            B("Parapet East", ex, xe + c + 0.16f - pw, xe + c + 0.16f, py0, py1, -hz - 0.28f, hz + 0.28f, Brick, Surface.FacadeBrick, false, 4f, 0.5f);
            B("Parapet West", ex, -xe - c - 0.12f, -xe - c - 0.12f + pw, py0, py1, -hz - 0.28f, hz + 0.28f, Brick, Surface.FacadeBrick, false, 4f, 0.5f);
            B("Parapet North", ex, -xe - c - 0.12f, xe + c + 0.16f, py0, py1, hz + 0.28f - pw, hz + 0.28f, Brick, Surface.FacadeBrick, false, 6f, 0.5f);
            B("Parapet South", ex, -xe - c - 0.12f, xe + c + 0.16f, py0, py1, -hz - 0.28f, -hz - 0.28f + pw, Brick, Surface.FacadeBrick, false, 6f, 0.5f);
            B("Parapet Coping", ex, xe + c + 0.16f - pw - 0.04f, xe + c + 0.2f, py1, py1 + 0.07f, -hz - 0.32f, hz + 0.32f, Cap, Surface.Concrete, false, 4f, 0.2f);
            // rooftop air handlers behind the parapet
            for (int i = -1; i <= 1; i += 2)
            {
                B("Roof Air Unit", ex, -2.4f, -0.8f, h + 0.2f, h + 1.1f, i * 2.2f - 0.7f, i * 2.2f + 0.7f, new Color(0.62f, 0.64f, 0.66f), Surface.Paint, false);
                Prims.Make(PrimitiveType.Cylinder, "Roof Fan", ex, new Vector3(-1.6f, h + 1.15f, i * 2.2f), new Vector3(0.9f, 0.03f, 0.9f), Steel, false);
            }

            // ---------- the storefront: ribbon windows with steel frames and concrete sills ----------
            foreach (float s in new[] { -1f, 1f })
            {
                float zc = s * (WindowZ0 + WindowZ1) * 0.5f, len = WindowZ1 - WindowZ0, hy = (SillY + HeadY) * 0.5f, wh = HeadY - SillY;
                // the glass is part of the wall (named Wall..., so it stops you like one) but you see the gym through it
                GameObject pane = Prims.Box("Wall East Window", ex, new Vector3(hx, hy, zc), new Vector3(0.05f, wh, len), Color.white, true, Surface.Plain);
                pane.GetComponent<Renderer>().sharedMaterial = StorefrontKit.Glass;
                Windows++;
                B("Window Frame Top", ex, xe + 0.0f, xe + c + 0.05f, HeadY - 0.07f, HeadY, zc - len * 0.5f, zc + len * 0.5f, Steel, Surface.Paint);
                B("Window Frame Bottom", ex, xe + 0.0f, xe + c + 0.05f, SillY, SillY + 0.07f, zc - len * 0.5f, zc + len * 0.5f, Steel, Surface.Paint);
                for (int m = -1; m <= 1; m++)
                    B("Window Mullion", ex, xe + 0.0f, xe + c + 0.05f, SillY, HeadY, zc + m * len * 0.5f - 0.035f, zc + m * len * 0.5f + 0.035f, Steel, Surface.Paint);
                B("Window Transom", ex, xe + 0.0f, xe + c + 0.04f, hy + 0.2f, hy + 0.25f, zc - len * 0.5f, zc + len * 0.5f, Steel, Surface.Paint);
                B("Window Sill", ex, xe, xe + c + 0.26f, SillY - 0.08f, SillY, zc - len * 0.5f - 0.12f, zc + len * 0.5f + 0.12f, Cap, Surface.Concrete, false, 2f, 0.2f);
                B("Window Lintel", ex, xe, xe + c + 0.1f, HeadY, HeadY + 0.1f, zc - len * 0.5f - 0.12f, zc + len * 0.5f + 0.12f, Cap, Surface.Concrete, false, 2f, 0.2f);
            }
            // the entrance: steel door frame with a stone surround
            B("Entrance Surround", ex, xe, xe + c + 0.1f, 0.4f, Lifestyle.GymDoorHeight + 0.06f, -1.12f, -1.0f, Cap, Surface.Concrete);
            B("Entrance Surround", ex, xe, xe + c + 0.1f, 0.4f, Lifestyle.GymDoorHeight + 0.06f, 1.0f, 1.12f, Cap, Surface.Concrete);
            B("Entrance Surround", ex, xe, xe + c + 0.1f, Lifestyle.GymDoorHeight, Lifestyle.GymDoorHeight + 0.1f, -1.12f, 1.12f, Cap, Surface.Concrete);

            // ---------- canopy over the door, with downlights ----------
            Material steelMat = GymProps.Metal("Gym Steel", new Color(0.17f, 0.18f, 0.20f), 0.7f, 0.5f);
            Material redMat = GymProps.Metal("Gym Canopy Red", Red, 0.15f, 0.7f);
            Material galv = GymProps.Metal("Gym Galvanised", new Color(0.70f, 0.72f, 0.74f), 0.85f, 0.55f);
            Material yellowMat = GymProps.Metal("Gym Bollard Yellow", new Color(0.93f, 0.74f, 0.08f), 0.2f, 0.65f);
            Material blackMat = GymProps.Metal("Gym Rubber Black", new Color(0.05f, 0.05f, 0.05f), 0f, 0.3f);
            GymProps.Part("Canopy", ex, GymProps.BevelBox(new Vector3(1.6f, 0.08f, 4.2f), 0.025f), steelMat, new Vector3(xe + c + 0.8f, 2.66f, 0f), Quaternion.identity);
            GymProps.Part("Canopy Fascia", ex, GymProps.BevelBox(new Vector3(0.08f, 0.23f, 4.2f), 0.025f), redMat, new Vector3(xe + c + 1.64f, 2.665f, 0f), Quaternion.identity);
            foreach (float s in new[] { -1f, 1f })
            {
                // a turned steel post on a bolted base plate, with a collar and a bracket under the canopy
                Vector3 postAt = new Vector3(xe + c + 1.5f, 0.05f, s * 1.95f);
                GymProps.Part("Canopy Post Plate", ex, GymProps.BevelBox(new Vector3(0.28f, 0.03f, 0.28f), 0.008f), steelMat, new Vector3(postAt.x, 0.065f, postAt.z), Quaternion.identity);
                for (int bx = -1; bx <= 1; bx += 2) for (int bz = -1; bz <= 1; bz += 2)
                    GymProps.Part("Canopy Post Bolt", ex, GymProps.Lathe("gym bolt", new[] { (0f, 0f), (0.016f, 0f), (0.016f, 0.014f), (0.01f, 0.02f), (0f, 0.02f) }, 6), galv, new Vector3(postAt.x + bx * 0.1f, 0.08f, postAt.z + bz * 0.1f), Quaternion.identity);
                GymProps.Part("Canopy Post", ex, GymProps.Lathe("gym canopy post", new[] { (0.0f, 0f), (0.085f, 0f), (0.085f, 0.03f), (0.06f, 0.07f), (0.05f, 0.12f), (0.05f, 0.18f), (0.058f, 0.19f), (0.058f, 0.215f), (0.05f, 0.225f), (0.05f, 2.45f), (0.058f, 2.46f), (0.058f, 2.5f), (0.0f, 2.5f) }, 20), steelMat, new Vector3(postAt.x, 0.08f, postAt.z), Quaternion.identity);
                GymProps.Part("Canopy Post Bracket", ex, GymProps.BevelBox(new Vector3(0.16f, 0.12f, 0.16f), 0.025f), steelMat, new Vector3(postAt.x, 2.57f, postAt.z), Quaternion.identity);
                GameObject tie = B("Canopy Tie", ex, xe + c, xe + c + 1.5f, 2.62f, 2.66f, s * 1.95f - 0.02f, s * 1.95f + 0.02f, Steel, Surface.Paint);
                GameObject lamp = Prims.Make(PrimitiveType.Cylinder, "Canopy Downlight", ex, new Vector3(xe + c + 0.8f, 2.61f, s * 0.7f), new Vector3(0.26f, 0.015f, 0.26f), Color.white, false);
                lamp.GetComponent<Renderer>().sharedMaterial = Emissive(new Color(1f, 0.86f, 0.62f), 2.2f);
                lights.AddEmissive(lamp.GetComponent<Renderer>(), new Color(1f, 0.86f, 0.62f));
            }
            lights.Register(AddLight(ex, new Vector3(xe + c + 1.0f, 2.3f, 0f), LightType.Point, 6.5f, 1.4f, new Color(1f, 0.86f, 0.62f)));

            // ---------- the name board: neon frame and two gooseneck lamps ----------
            float sx = hx + 0.3f, sy = 3.3f;
            Grit.NeonFrame(ex, new Vector3(sx, sy, 0f), 5.2f, 1.04f, Vector3.right, 3);
            foreach (float s in new[] { -1f, 1f })
            {
                float zc = s * 2.0f;
                B("Name Board Lamp Arm", ex, xe + c, xe + c + 0.78f, h - 0.2f, h - 0.17f, zc - 0.02f, zc + 0.02f, Steel, Surface.Paint);
                GameObject head = Prims.Make(PrimitiveType.Cylinder, "Name Board Lamp", ex, new Vector3(xe + c + 0.72f, h - 0.3f, zc), new Vector3(0.22f, 0.07f, 0.22f), Color.white, false);
                head.transform.localRotation = Quaternion.Euler(0f, 0f, 22f);
                head.GetComponent<Renderer>().sharedMaterial = Emissive(new Color(1f, 0.92f, 0.75f), 2.6f);
                lights.AddEmissive(head.GetComponent<Renderer>(), new Color(1f, 0.92f, 0.75f));
                Light sp = AddLight(ex, new Vector3(xe + c + 0.72f, h - 0.32f, zc), LightType.Spot, 6f, 3.2f, new Color(1f, 0.92f, 0.75f), 80f);
                sp.transform.localRotation = Quaternion.LookRotation(new Vector3(sx - 0.1f - (xe + c + 0.72f), sy - 0.2f - (h - 0.32f), -zc * 0.35f));
                lights.Register(sp);
            }
            // wall lamps at the corners
            foreach (float s in new[] { -1f, 1f })
            {
                GameObject wl = B("Wall Lamp", ex, xe + c, xe + c + 0.22f, 3.3f, 3.5f, s * 5.8f - 0.1f, s * 5.8f + 0.1f, Steel, Surface.Paint);
                GameObject glow = Prims.Make(PrimitiveType.Sphere, "Wall Lamp Glass", ex, new Vector3(xe + c + 0.2f, 3.4f, s * 5.8f), new Vector3(0.2f, 0.2f, 0.2f), Color.white, false);
                glow.GetComponent<Renderer>().sharedMaterial = Emissive(new Color(1f, 0.82f, 0.55f), 2.0f);
                lights.AddEmissive(glow.GetComponent<Renderer>(), new Color(1f, 0.82f, 0.55f));
                lights.Register(AddLight(ex, new Vector3(xe + c + 0.4f, 3.3f, s * 5.8f), LightType.Point, 5f, 0.9f, new Color(1f, 0.82f, 0.55f)));
            }

            // ---------- side and back: a fire exit, a drainpipe, a condenser, a wall lamp ----------
            B("Fire Exit Door", ex, -2.6f, -1.6f, 0.4f, 2.5f, -hz - 0.2f - 0.04f, -hz - 0.2f, new Color(0.18f, 0.40f, 0.26f), Surface.Paint, true);
            GameObject exit = B("Fire Exit Sign", ex, -2.35f, -1.85f, 2.62f, 2.82f, -hz - 0.2f - 0.05f, -hz - 0.2f, Color.white, Surface.Plain);
            exit.GetComponent<Renderer>().sharedMaterial = Emissive(new Color(0.2f, 1f, 0.4f), 1.6f);
            lights.AddEmissive(exit.GetComponent<Renderer>(), new Color(0.2f, 1f, 0.4f));
            foreach (float s in new[] { -1f, 1f })
                Prims.Make(PrimitiveType.Cylinder, "Drainpipe", ex, new Vector3(s * (hx + 0.28f), h * 0.5f, hz + 0.3f), new Vector3(0.09f, h * 0.5f, 0.09f), Steel, false);
            B("Condenser Unit", ex, 2.0f, 3.3f, 0f, 0.9f, hz + 0.2f, hz + 0.9f, new Color(0.7f, 0.72f, 0.74f), Surface.Paint, true);
            Prims.Make(PrimitiveType.Cylinder, "Condenser Fan", ex, new Vector3(2.65f, 0.92f, hz + 0.55f), new Vector3(0.55f, 0.02f, 0.55f), Steel, false);

            // ---------- the forecourt: paving, bollards, a bike rack, a bin ----------
            B("Forecourt", ex, xe + c + 0.04f, xe + 3.6f, 0f, 0.05f, -6.6f, 6.6f, new Color(0.60f, 0.59f, 0.57f), Surface.Concrete, false, 5f, 8f);
            B("Forecourt Kerb", ex, xe + 3.6f, xe + 3.76f, 0f, 0.12f, -6.6f, 6.6f, Cap, Surface.Concrete, false, 8f, 0.2f);
            foreach (float z in new[] { -3.2f, 3.2f })
            {
                // a steel bollard: flared foot, a dome top, and two black bands
                GameObject bol = GymProps.Part("Bollard", ex, GymProps.Lathe("gym bollard", new[] { (0.0f, 0f), (0.12f, 0f), (0.12f, 0.02f), (0.095f, 0.05f), (0.078f, 0.1f), (0.075f, 0.15f), (0.075f, 0.9f), (0.07f, 0.95f), (0.055f, 0.99f), (0.03f, 1.015f), (0.0f, 1.02f) }, 24),
                    yellowMat, new Vector3(xe + 2.7f, 0.05f, z), Quaternion.identity);
                var cc = bol.AddComponent<CapsuleCollider>(); cc.radius = 0.09f; cc.height = 1.0f; cc.center = new Vector3(0f, 0.5f, 0f);
                foreach (float by in new[] { 0.66f, 0.78f })
                    GymProps.Part("Bollard Band", bol.transform, GymProps.Lathe("gym bollard band", new[] { (0.0f, 0f), (0.081f, 0f), (0.081f, 0.07f), (0.0f, 0.07f) }, 24), blackMat, new Vector3(0f, by, 0f), Quaternion.identity);
            }
            // a bike rack: four inverted-U galvanised loops, bent from tube, each bolted to the paving
            var loop = new System.Collections.Generic.List<Vector3>();
            float rackW = 0.34f, rackH = 0.78f, rackR = 0.17f;
            loop.Add(new Vector3(0f, 0f, -rackW)); loop.Add(new Vector3(0f, rackH - rackR - 0.2f, -rackW)); loop.Add(new Vector3(0f, rackH - rackR, -rackW));
            for (int i = 1; i <= 8; i++) { float a = i / 8f * Mathf.PI * 0.5f; loop.Add(new Vector3(0f, rackH - rackR + Mathf.Sin(a) * rackR, -rackW + rackR - Mathf.Cos(a) * rackR)); }
            for (int i = 1; i <= 8; i++) { float a = i / 8f * Mathf.PI * 0.5f; loop.Add(new Vector3(0f, rackH - rackR + Mathf.Cos(a) * rackR, rackW - rackR + Mathf.Sin(a) * rackR)); }
            loop.Add(new Vector3(0f, rackH - rackR - 0.2f, rackW)); loop.Add(new Vector3(0f, 0f, rackW));
            Mesh rackMesh = GymProps.Tube("gym bike loop", loop.ToArray(), 0.025f, 12);
            for (int i = 0; i < 4; i++)
            {
                GymProps.Part("Bike Rack Loop", ex, rackMesh, galv, new Vector3(xe + 1.4f, 0.05f, -5.4f + i * 0.78f), Quaternion.identity);
                for (int sd = -1; sd <= 1; sd += 2)
                    GymProps.Part("Bike Rack Foot", ex, GymProps.BevelBox(new Vector3(0.1f, 0.012f, 0.1f), 0.004f), steelMat, new Vector3(xe + 1.4f, 0.056f, -5.4f + i * 0.78f + sd * rackW), Quaternion.identity);
            }
            GameObject bin = Prims.Make(PrimitiveType.Cylinder, "Litter Bin", ex, new Vector3(xe + 0.9f, 0.45f, 5.6f), new Vector3(0.45f, 0.45f, 0.45f), new Color(0.14f, 0.36f, 0.22f), true, Surface.Paint);
            B("Litter Bin Lid", ex, xe + 0.9f - 0.24f, xe + 0.9f + 0.24f, 0.9f, 0.95f, 5.6f - 0.24f, 5.6f + 0.24f, Steel, Surface.Paint);

            // ---------- the car park to the south: its own tarmac lot, kerbed all round, with painted bays, parked cars, a sign and a lamp ----------
            float lz0 = -hz - 2.6f, lz1 = lz0 - 7.2f;   // from the gym's south side outward
            float lx0 = -hx - 1.4f, lx1 = hx + 1.4f;     // the lot's west and east edges
            float bayW = 2.6f, bx0 = -2f * bayW;          // four bays, 2.6 m each, centred on the gym
            const float lotTop = 0.06f;
            Color tar = new Color(0.62f, 0.62f, 0.64f);   // the tar texture is dark already; this tints it
            // one unique texture covers the whole lot and the entry (no 4 m tile)
            s_lotX0 = lx0; s_lotX1 = lx1; s_lotZ0 = lz1 - 0.3f; s_lotZ1 = -hz - 0.4f;
            Material kerbMat = GymProps.Concrete("Gym Kerb", new Color(0.72f, 0.71f, 0.69f));
            Material stopMat = GymProps.Concrete("Gym Wheel Stop", new Color(0.64f, 0.63f, 0.60f));
            LotPiece("Car Park", ex, lx0, lx1, lz1 - 0.3f, lz0, tar);
            LotPiece("Car Park Entry", ex, hx - 1.8f, lx1, lz0 - 0.01f, -hz - 0.4f, tar);
            // a concrete walk between the gym's south wall and the lot, and a kerb right round the tarmac (the entry is left open)
            B("Car Park Walk", ex, lx0, hx - 1.8f, 0f, 0.05f, lz0, -hz - 0.1f, new Color(0.74f, 0.73f, 0.71f), Surface.Concrete, true, (hx - 1.8f - lx0) / 2.2f, 1.1f);
            float kb = 0.18f, kh = 0.15f;
            GymProps.Part("Car Park Kerb", ex, GymProps.BevelBox(new Vector3(hx - 1.8f - lx0, kh, kb), 0.03f), kerbMat, new Vector3((lx0 + hx - 1.8f) * 0.5f, kh * 0.5f, lz0 + kb * 0.5f), Quaternion.identity);
            GymProps.Part("Car Park Kerb West", ex, GymProps.BevelBox(new Vector3(kb, kh, lz0 - lz1 + 0.3f + kb), 0.03f), kerbMat, new Vector3(lx0 - kb * 0.5f, kh * 0.5f, (lz0 + lz1 - 0.3f) * 0.5f), Quaternion.identity);
            float eastLen = (-hz - 0.4f) - (lz1 - 0.3f - kb);
            GymProps.Part("Car Park Kerb East", ex, GymProps.BevelBox(new Vector3(kb, kh, eastLen), 0.03f), kerbMat, new Vector3(lx1 + kb * 0.5f, kh * 0.5f, (lz1 - 0.3f - kb + (-hz - 0.4f)) * 0.5f), Quaternion.identity);
            GymProps.Part("Car Park Kerb South", ex, GymProps.BevelBox(new Vector3(lx1 - lx0 + 2f * kb, kh, kb), 0.03f), kerbMat, new Vector3((lx0 + lx1) * 0.5f, kh * 0.5f, lz1 - 0.3f - kb * 0.5f), Quaternion.identity);
            // tar-sealed repairs and a drain, so the surface is not one flat grey
            B("Tar Seam", ex, lx0 + 0.3f, lx1 - 0.3f, lotTop, lotTop + 0.004f, lz0 - 3.35f, lz0 - 3.31f, new Color(0.05f, 0.05f, 0.055f), Surface.Plain);
            B("Tar Seam", ex, -1.6f, -1.56f, lotTop, lotTop + 0.004f, lz1 + 0.8f, lz0 - 0.6f, new Color(0.05f, 0.05f, 0.055f), Surface.Plain);
            B("Drain Grate", ex, 2.2f, 2.8f, lotTop, lotTop + 0.012f, lz0 - 3.7f, lz0 - 3.2f, new Color(0.10f, 0.10f, 0.11f), Surface.Paint);
            for (int i = 0; i < 5; i++)
                B("Drain Slot", ex, 2.28f + i * 0.11f, 2.34f + i * 0.11f, lotTop + 0.012f, lotTop + 0.016f, lz0 - 3.65f, lz0 - 3.25f, new Color(0.01f, 0.01f, 0.01f), Surface.Plain);
            // painted bays: a line between each, a back line, a stop line at the aisle
            for (int i = 0; i <= 4; i++)
            {
                float x = bx0 + i * bayW;
                B("Bay Line", ex, x - 0.05f, x + 0.05f, lotTop, lotTop + 0.006f, lz1 + 0.5f, lz0 - 0.6f, Paint, Surface.Paint);
            }
            B("Bay Line Back", ex, bx0 - 0.05f, bx0 + 4 * bayW + 0.05f, lotTop, lotTop + 0.006f, lz1 + 0.5f, lz1 + 0.6f, Paint, Surface.Paint);
            for (int i = 0; i < 4; i++)
            {
                float x = bx0 + i * bayW + bayW * 0.5f;
                B("Wheel Stop", ex, x - 0.6f, x + 0.6f, lotTop, lotTop + 0.1f, lz1 + 0.7f, lz1 + 0.95f, new Color(0.56f, 0.55f, 0.53f), Surface.Concrete, true);
                Bays++;
            }
            // the disabled bay by the entrance: a blue ground panel and a white wheelchair-style mark
            float dx = bx0 + 3 * bayW + bayW * 0.5f;
            GameObject dmark = B("Disabled Bay Mark", ex, dx - 0.55f, dx + 0.55f, lotTop, lotTop + 0.01f, lz1 + 2.5f, lz1 + 3.9f, Color.white, Surface.Paint);
            dmark.GetComponent<Renderer>().sharedMaterial = DisabledBayMaterial();
            // a pole sign: GYM PARKING (the lettering is the name sign's own picture style, plain panel here)
            float spx = hx + 0.6f, spz = lz0 - 0.4f;
            GymProps.Part("Car Park Sign Post", ex, GymProps.Lathe("gym sign post", new[] { (0.0f, 0f), (0.07f, 0f), (0.07f, 0.04f), (0.035f, 0.07f), (0.03f, 2.6f), (0.036f, 2.64f), (0.0f, 2.66f) }, 14), steelMat, new Vector3(spx, 0f, spz), Quaternion.identity);
            GymProps.Part("Car Park Sign", ex, GymProps.BevelBox(new Vector3(0.7f, 0.7f, 0.04f), 0.012f), GymProps.Metal("Gym Sign Blue", new Color(0.12f, 0.30f, 0.65f), 0.2f, 0.6f), new Vector3(spx, 2.35f, spz - 0.06f), Quaternion.identity);
            B("Car Park Sign P", ex, spx - 0.09f, spx + 0.09f, 2.12f, 2.58f, spz - 0.09f, spz - 0.085f, Color.white, Surface.Paint);
            B("Car Park Sign P", ex, spx - 0.09f, spx + 0.2f, 2.38f, 2.58f, spz - 0.09f, spz - 0.085f, Color.white, Surface.Paint);
            // lamp post: a tapered steel pole on a flared base, with a bent arm and a shaded lamp
            float lpx = lx0 + 0.45f, lpz = lz1 + 0.6f;
            GameObject lpost = GymProps.Part("Car Park Lamp Post", ex, GymProps.Lathe("gym lamp post", new[] { (0.0f, 0f), (0.17f, 0f), (0.17f, 0.12f), (0.10f, 0.25f), (0.07f, 0.4f), (0.055f, 5.1f), (0.07f, 5.15f), (0.0f, 5.15f) }, 18), steelMat, new Vector3(lpx, 0f, lpz), Quaternion.identity);
            var pcol = lpost.AddComponent<CapsuleCollider>(); pcol.radius = 0.09f; pcol.height = 5.1f; pcol.center = new Vector3(0f, 2.55f, 0f);
            GymProps.Part("Car Park Lamp Arm", ex, GymProps.BevelBox(new Vector3(1.1f, 0.07f, 0.08f), 0.02f), steelMat, new Vector3(lpx + 0.5f, 5.12f, lpz), Quaternion.identity);
            GymProps.Part("Car Park Lamp Hood", ex, GymProps.BevelBox(new Vector3(0.5f, 0.07f, 0.28f), 0.025f), steelMat, new Vector3(lpx + 1.0f, 5.16f, lpz), Quaternion.identity);
            GameObject lh = B("Car Park Lamp", ex, lpx + 0.78f, lpx + 1.22f, 5.1f, 5.12f, lpz - 0.12f, lpz + 0.12f, Color.white, Surface.Plain);
            lh.GetComponent<Renderer>().sharedMaterial = Emissive(new Color(1f, 0.85f, 0.55f), 2.4f);
            lights.AddEmissive(lh.GetComponent<Renderer>(), new Color(1f, 0.85f, 0.55f));
            Light pl = AddLight(ex, new Vector3(lpx + 1.0f, 5.0f, lpz), LightType.Spot, 12f, 2.4f, new Color(1f, 0.85f, 0.55f), 110f);
            pl.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            lights.Register(pl);
            // a dumpster beside the last bay at the back of the lot: a bevelled steel body with a hinged lid
            float dux = lx1 - 0.75f, duz = lz1 + 1.4f;
            Material dumpMat = GymProps.Metal("Gym Dumpster Green", new Color(0.10f, 0.28f, 0.18f), 0.3f, 0.45f);
            GameObject dump = GymProps.Part("Dumpster", ex, GymProps.BevelBox(new Vector3(0.95f, 1.1f, 1.6f), 0.04f), dumpMat, new Vector3(dux, 0.12f + 0.55f, duz), Quaternion.identity);
            dump.AddComponent<BoxCollider>();
            GymProps.Part("Dumpster Lid", ex, GymProps.BevelBox(new Vector3(1.0f, 0.06f, 1.66f), 0.02f), steelMat, new Vector3(dux, 1.25f, duz), Quaternion.Euler(0f, 0f, 4f));
            foreach (float wz in new[] { -0.6f, 0.6f }) foreach (float wx in new[] { -0.36f, 0.36f })
                GymProps.Part("Dumpster Wheel", ex, GymProps.Lathe("gym dumpster wheel", new[] { (0.0f, -0.045f), (0.06f, -0.045f), (0.06f, 0.045f), (0.0f, 0.045f) }, 10), blackMat, new Vector3(dux + wx, 0.075f, duz + wz), Quaternion.Euler(0f, 0f, 90f));
            lights.Done();
        }

        static float s_lotX0, s_lotX1, s_lotZ0, s_lotZ1;

        /// <summary>A slab of the lot's own tar. One unique texture covers the whole lot and the entry, mapped in local x,z, so nothing repeats from above.</summary>
        static GameObject LotPiece(string name, Transform p, float x0, float x1, float z0, float z1, Color tint)
        {
            GameObject go = Prims.Box(name, p, new Vector3((x0 + x1) * 0.5f, 0.03f, (z0 + z1) * 0.5f), new Vector3(x1 - x0, 0.06f, z1 - z0), tint, true, Surface.Plain, 1f, 1f);
            Renderer r = go.GetComponent<Renderer>();
            r.sharedMaterial = LotMaterial();
            float w = s_lotX1 - s_lotX0, d = s_lotZ1 - s_lotZ0;
            var mpb = new MaterialPropertyBlock();
            mpb.SetVector("_MainTex_ST", new Vector4((x1 - x0) / w, (z1 - z0) / d, (x0 - s_lotX0) / w, (z0 - s_lotZ0) / d));
            r.SetPropertyBlock(mpb);
            return go;
        }

        static Material s_lot;
        /// <summary>
        /// Worn car-park tar covering the whole lot once (clamped, not a repeating tile): coarse stone chips, large irregular
        /// weathered regions, unique repair patches, hairline cracks and oil drips. Nothing in it repeats every 4 m.
        /// </summary>
        static Material LotMaterial()
        {
            if (s_lot != null) return s_lot;
            const int n = 1024;
            var tex = new Texture2D(n, n, TextureFormat.RGB24, true) { name = "Gym Car Park Tar", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, anisoLevel = 4 };
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n, v = (y + 0.5f) / n;
                    float chip = TexNoise.Hash(x, y, 7);
                    float coarse = TexNoise.Hash(x / 2, y / 2, 13);
                    float vlu = 0.27f + 0.09f * chip + 0.05f * coarse;
                    if (chip > 0.97f) vlu += 0.11f;                                          // pale stone chips
                    // macro variation: a few large, irregular weathered regions across the whole lot (not a grid of cells)
                    float macro = TexNoise.Fbm(u, v, 3, 4, 19);
                    vlu *= 0.78f + 0.44f * macro;
                    float soft = TexNoise.Fbm(u, v, 11, 3, 23);
                    vlu *= 0.90f + 0.18f * soft;
                    px[y * n + x] = new Color(vlu, vlu, vlu * 1.04f);
                }
            // unique repair patches (irregular blobs, not on a grid, not wrapping)
            for (int p = 0; p < 14; p++)
            {
                float ox = (0.08f + TexNoise.Hash(p, 1, 29) * 0.84f) * n, oy = (0.08f + TexNoise.Hash(p, 2, 29) * 0.84f) * n;
                float rx = 28f + TexNoise.Hash(p, 3, 29) * 90f, ry = 22f + TexNoise.Hash(p, 4, 29) * 70f;
                bool dark = TexNoise.Hash(p, 5, 29) < 0.45f;
                Color dest = dark ? new Color(0.10f, 0.10f, 0.11f) : new Color(0.42f, 0.42f, 0.44f);
                for (int y = -(int)ry - 2; y <= (int)ry + 2; y++)
                    for (int x = -(int)rx - 2; x <= (int)rx + 2; x++)
                    {
                        int ix = (int)ox + x, iy = (int)oy + y;
                        if ((uint)ix >= n || (uint)iy >= n) continue;
                        float e = (x / rx) * (x / rx) + (y / ry) * (y / ry);
                        // ragged edge, so patches are not clean ellipses
                        e += 0.25f * (TexNoise.Hash(ix / 3, iy / 3, 31 + p) - 0.5f);
                        if (e > 1f) continue;
                        px[iy * n + ix] = Color.Lerp(px[iy * n + ix], dest, (1f - e) * (dark ? 0.7f : 0.45f));
                    }
            }
            // hairline cracks, unique, they stop at the edge (no wrap)
            for (int c = 0; c < 8; c++)
            {
                float cx = TexNoise.Hash(c, 1, 31) * n, cy = TexNoise.Hash(c, 2, 31) * n, ang = TexNoise.Hash(c, 3, 31) * 6.28f;
                int steps = 80 + (int)(TexNoise.Hash(c, 4, 31) * 200f);
                for (int step = 0; step < steps; step++)
                {
                    ang += (TexNoise.Hash(c, step, 37) - 0.5f) * 0.5f;
                    cx += Mathf.Cos(ang) * 1.6f; cy += Mathf.Sin(ang) * 1.6f;
                    int ix = (int)cx, iy = (int)cy;
                    if ((uint)ix >= n || (uint)iy >= n) break;
                    px[iy * n + ix] *= 0.35f;
                    if (step % 3 == 0 && ix + 1 < n) px[iy * n + ix + 1] *= 0.6f;
                }
            }
            // oil drips: soft dark blobs, unique, no wrap
            for (int o = 0; o < 11; o++)
            {
                float ox = (0.1f + TexNoise.Hash(o, 5, 41) * 0.8f) * n, oy = (0.1f + TexNoise.Hash(o, 6, 41) * 0.8f) * n;
                float rad = 12f + TexNoise.Hash(o, 7, 41) * 28f;
                for (int y = -(int)rad - 4; y <= (int)rad + 4; y++)
                    for (int x = -(int)rad - 4; x <= (int)rad + 4; x++)
                    {
                        float d = Mathf.Sqrt(x * x + y * y) / rad;
                        if (d > 1.15f) continue;
                        int ix = (int)ox + x, iy = (int)oy + y;
                        if ((uint)ix >= n || (uint)iy >= n) continue;
                        float k = d < 1f ? (1f - d * d) * 0.55f : 0f;
                        px[iy * n + ix] = Color.Lerp(px[iy * n + ix], new Color(0.07f, 0.07f, 0.08f), k);
                    }
            }
            tex.SetPixels(px);
            tex.Apply(true);
            s_lot = new Material(Prims.Mat(Color.white, Surface.Asphalt)) { name = "Gym Car Park Tar" };
            s_lot.mainTexture = tex;
            s_lot.color = Color.white;
            s_lot.mainTexture.wrapMode = TextureWrapMode.Clamp;
            return s_lot;
        }

        static Material s_disabledBay;
        /// <summary>A painted disabled-bay decal: a blue field with a white wheelchair-style stencil, drawn here (not a trademarked logo).</summary>
        static Material DisabledBayMaterial()
        {
            if (s_disabledBay != null) return s_disabledBay;
            const int n = 256;
            var tex = new Texture2D(n, n, TextureFormat.RGB24, true) { name = "Gym Disabled Bay", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color[n * n];
            Color blue = new Color(0.10f, 0.28f, 0.78f), white = new Color(0.95f, 0.95f, 0.96f);
            for (int i = 0; i < px.Length; i++) px[i] = blue;
            // a simple original stencil: head, seated body, a large wheel, a footrest and an arm, all painted white
            void Disk(float cx, float cy, float r)
            {
                int x0 = Mathf.Max(0, (int)(cx - r) - 1), x1 = Mathf.Min(n - 1, (int)(cx + r) + 1);
                int y0 = Mathf.Max(0, (int)(cy - r) - 1), y1 = Mathf.Min(n - 1, (int)(cy + r) + 1);
                float r2 = r * r;
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                        if ((x - cx) * (x - cx) + (y - cy) * (y - cy) <= r2) px[y * n + x] = white;
            }
            void Ring(float cx, float cy, float ro, float ri)
            {
                int x0 = Mathf.Max(0, (int)(cx - ro) - 1), x1 = Mathf.Min(n - 1, (int)(cx + ro) + 1);
                int y0 = Mathf.Max(0, (int)(cy - ro) - 1), y1 = Mathf.Min(n - 1, (int)(cy + ro) + 1);
                float ro2 = ro * ro, ri2 = ri * ri;
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        float d = (x - cx) * (x - cx) + (y - cy) * (y - cy);
                        if (d <= ro2 && d >= ri2) px[y * n + x] = white;
                    }
            }
            void Capsule(float x0, float y0, float x1, float y1, float r)
            {
                float dx = x1 - x0, dy = y1 - y0, len = Mathf.Sqrt(dx * dx + dy * dy);
                if (len < 1e-3f) { Disk(x0, y0, r); return; }
                dx /= len; dy /= len;
                int xa = Mathf.Max(0, (int)(Mathf.Min(x0, x1) - r) - 1), xb = Mathf.Min(n - 1, (int)(Mathf.Max(x0, x1) + r) + 1);
                int ya = Mathf.Max(0, (int)(Mathf.Min(y0, y1) - r) - 1), yb = Mathf.Min(n - 1, (int)(Mathf.Max(y0, y1) + r) + 1);
                for (int y = ya; y <= yb; y++)
                    for (int x = xa; x <= xb; x++)
                    {
                        float t = Mathf.Clamp(((x - x0) * dx + (y - y0) * dy) / len, 0f, 1f);
                        float px_ = x0 + dx * t * len, py_ = y0 + dy * t * len;
                        if ((x - px_) * (x - px_) + (y - py_) * (y - py_) <= r * r) px[y * n + x] = white;
                    }
            }
            // the figure sits facing right, wheel on the left, as a painted stencil reads on the ground
            Disk(128, 200, 22);                    // head
            Capsule(128, 178, 128, 118, 16);       // torso
            Capsule(128, 155, 190, 148, 11);       // arm forward
            Capsule(190, 148, 210, 130, 8);        // hand / grip
            Capsule(128, 118, 175, 70, 12);        // thigh
            Capsule(175, 70, 200, 70, 9);          // shin / footrest
            Ring(118, 100, 62, 48);                // large wheel
            Disk(200, 62, 10);                     // small front wheel
            tex.SetPixels(px);
            tex.Apply(true);
            s_disabledBay = new Material(Prims.Mat(Color.white, Surface.Paint)) { name = "Gym Disabled Bay" };
            s_disabledBay.mainTexture = tex;
            s_disabledBay.color = Color.white;
            return s_disabledBay;
        }

        public static int CarsParked;
        /// <summary>Parks three cars from the nineties in the car park's first bays: a compact, a pickup and a saloon, nose to the wheel stops.</summary>
        public static void ParkCars(Transform gym)
        {
            CarsParked = 0;
            float hx = Lifestyle.GymHalfX, hz = Lifestyle.GymHalfZ;
            float lz0 = -hz - 2.6f, lz1 = lz0 - 7.2f, bayW = 2.6f, bx0 = -2f * bayW;
            // (bay, class, model, paint index, half length, a little slew so no two sit square)
            var plan = new (int bay, VehicleClass cls, string model, int paint, float half, float yaw)[]
            {
                (0, VehicleClass.Compact, "Pipsqueak", 7, 1.9f, 1.5f),
                (1, VehicleClass.Pickup, "Bisonte", 11, 2.7f, -1f),
                (2, VehicleClass.Sedan, "Mariner", 1, 2.35f, 2f),
            };
            foreach (var c in plan)
            {
                Vector3 local = new Vector3(bx0 + c.bay * bayW + bayW * 0.5f, 0.06f, lz1 + 1.1f + c.half);
                Car car = Car.Spawn(c.cls, gym.TransformPoint(local), gym.rotation * Quaternion.Euler(0f, 180f + c.yaw, 0f), c.paint, c.model);
                if (car != null) { car.name = "Gym Car Park " + car.name; CarsParked++; }
            }
        }

        /// <summary>The ground the gym's forecourt and car park cover, as world-space rectangles (no grass through them).</summary>
        public static Rect[] GrassFree(Vector3 gymWorld)
        {
            float hx = Lifestyle.GymHalfX, hz = Lifestyle.GymHalfZ;
            return new[]
            {
                new Rect(gymWorld.x - hx - 0.6f, gymWorld.z - hz - 0.6f, hx * 2f + 0.6f + 4.2f, hz * 2f + 1.2f),
                new Rect(gymWorld.x - hx - 2.0f, gymWorld.z - hz - 10.6f, hx * 2f + 4.0f, 10.6f - 0.3f),   // the car park, its walk and kerbs
            };
        }
    }

    /// <summary>Switches the gym's outdoor lamps (spots on the name board, canopy and wall lamps, the car park lamp) on when it is dark.</summary>
    public class GymFacadeLights : MonoBehaviour
    {
        readonly System.Collections.Generic.List<Light> m_lights = new System.Collections.Generic.List<Light>();
        readonly System.Collections.Generic.List<(Renderer r, Color c)> m_glow = new System.Collections.Generic.List<(Renderer, Color)>();
        public bool On { get; private set; }
        public int Count => m_lights.Count;

        public void Register(Light l) { if (l != null) m_lights.Add(l); }
        public void AddEmissive(Renderer r, Color c) { if (r != null) m_glow.Add((r, c)); }
        public void Done() { Apply(false); }
        /// <summary>Tests: lamps on or off for one picture (the next Update puts them back by the time of day).</summary>
        public void Force(bool on) { Apply(on); }

        void Apply(bool on)
        {
            On = on;
            foreach (Light l in m_lights) if (l != null) l.enabled = on;
            foreach (var (r, c) in m_glow)
                if (r != null && r.sharedMaterial != null) r.sharedMaterial.SetColor("_EmissionColor", c * (on ? 2.4f : 0.15f));
        }

        void Update()
        {
            Game g = Game.Instance;
            if (g == null || g.Clock == null || g.Player == null) return;
            float hour = Mathf.Repeat(g.Clock.hour, 24f);
            bool dark = hour < 6.3f || hour > 17.8f || (Weather.Instance != null && Weather.Instance.Current == WeatherKind.Storm);
            bool near = (g.Player.transform.position - transform.position).sqrMagnitude < 90f * 90f;
            if ((dark && near) != On) Apply(dark && near);
        }
    }
}
