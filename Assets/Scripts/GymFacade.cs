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
            bool brick = s == Surface.FacadeBrick;
            GameObject go = Prims.Box(name, p, new Vector3((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, (z0 + z1) * 0.5f), new Vector3(x1 - x0, y1 - y0, z1 - z0), c, col, brick ? Surface.Plain : s, tx, ty);
            if (brick)
            {
                Renderer r = go.GetComponent<Renderer>();
                r.sharedMaterial = BrickMaterial();
                float w = Mathf.Max(x1 - x0, z1 - z0), h = y1 - y0;
                var mpb = new MaterialPropertyBlock();
                mpb.SetVector("_MainTex_ST", new Vector4(Mathf.Max(0.25f, w / 1.72f), Mathf.Max(0.25f, h / 1.04f), 0f, 0f));
                r.SetPropertyBlock(mpb);
            }
            return go;
        }

        static Material s_brick;
        /// <summary>Plain red-brown brick in running bond, drawn here: 8 bricks by 16 courses (1.72 m by 1.04 m of wall), with mortar, per-brick tone and wear.</summary>
        static Material BrickMaterial()
        {
            if (s_brick != null) return s_brick;
            const int n = 256, bw = 32, bh = 16;
            var tex = new Texture2D(n, n, TextureFormat.RGB24, true) { name = "Gym Brick", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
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
                    Color brick = Color.Lerp(new Color(0.55f, 0.27f, 0.20f), new Color(0.70f, 0.38f, 0.28f), tone);
                    brick *= 0.88f + 0.18f * grain;
                    if (TexNoise.Hash(bx, row, 29) > 0.93f) brick = Color.Lerp(brick, new Color(0.34f, 0.17f, 0.14f), 0.7f);   // an overburnt one
                    Color mort = new Color(0.62f, 0.60f, 0.56f) * (0.85f + 0.2f * grain);
                    px[y * n + x] = mortar ? mort : brick;
                }
            tex.SetPixels(px);
            tex.Apply(true);
            s_brick = new Material(Prims.Mat(Color.white, Surface.Concrete)) { name = "Gym Brick" };
            s_brick.mainTexture = tex;
            s_brick.color = Color.white;
            return s_brick;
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
            B("Canopy", ex, xe + c, xe + c + 1.6f, 2.62f, 2.70f, -2.1f, 2.1f, Steel, Surface.Paint);
            B("Canopy Fascia", ex, xe + c + 1.6f, xe + c + 1.68f, 2.55f, 2.78f, -2.1f, 2.1f, Red, Surface.Paint);
            foreach (float s in new[] { -1f, 1f })
            {
                Prims.Make(PrimitiveType.Cylinder, "Canopy Post", ex, new Vector3(xe + c + 1.5f, 1.3f, s * 1.95f), new Vector3(0.07f, 1.31f, 0.07f), Steel, false);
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
                Prims.Make(PrimitiveType.Cylinder, "Bollard", ex, new Vector3(xe + 2.7f, 0.45f, z), new Vector3(0.16f, 0.45f, 0.16f), new Color(0.9f, 0.76f, 0.1f), true, Surface.Paint);
                B("Bollard Band", ex, xe + 2.7f - 0.085f, xe + 2.7f + 0.085f, 0.62f, 0.7f, z - 0.085f, z + 0.085f, Color.black, Surface.Paint);
            }
            for (int i = 0; i < 4; i++)
                Prims.Make(PrimitiveType.Cylinder, "Bike Rack Loop", ex, new Vector3(xe + 1.4f, 0.4f, -5.2f + i * 0.5f), new Vector3(0.05f, 0.4f, 0.05f), new Color(0.7f, 0.72f, 0.74f), false, Surface.Paint);
            B("Bike Rack Rail", ex, xe + 1.4f - 0.03f, xe + 1.4f + 0.03f, 0.78f, 0.82f, -5.25f, -3.75f, new Color(0.7f, 0.72f, 0.74f), Surface.Paint);
            GameObject bin = Prims.Make(PrimitiveType.Cylinder, "Litter Bin", ex, new Vector3(xe + 0.9f, 0.45f, 5.6f), new Vector3(0.45f, 0.45f, 0.45f), new Color(0.14f, 0.36f, 0.22f), true, Surface.Paint);
            B("Litter Bin Lid", ex, xe + 0.9f - 0.24f, xe + 0.9f + 0.24f, 0.9f, 0.95f, 5.6f - 0.24f, 5.6f + 0.24f, Steel, Surface.Paint);

            // ---------- the car park to the south: asphalt, painted bays, wheel stops, a sign and a lamp post ----------
            float lz0 = -hz - 2.6f, lz1 = lz0 - 7.2f;   // from the gym's south side outward
            B("Car Park", ex, -hx - 1.0f, hx + 1.0f, 0f, 0.04f, lz1, lz0, new Color(0.17f, 0.17f, 0.18f), Surface.Asphalt, false, 3f, 3f);
            B("Car Park Kerb", ex, -hx - 1.0f, hx + 1.0f, 0f, 0.1f, lz0, lz0 + 0.14f, Cap, Surface.Concrete, false, 6f, 0.2f);
            B("Car Park Entry", ex, hx - 2.0f, hx + 1.0f, 0f, 0.04f, lz0, -hz - 0.4f, new Color(0.17f, 0.17f, 0.18f), Surface.Asphalt, false, 1f, 1f);
            for (int i = 0; i <= 4; i++)
            {
                float x = -hx + 0.4f + i * 2.2f;
                B("Bay Line", ex, x - 0.05f, x + 0.05f, 0.045f, 0.055f, lz1 + 0.5f, lz0 - 0.6f, Paint, Surface.Paint);
            }
            B("Bay Line Back", ex, -hx + 0.35f, -hx + 0.45f + 4 * 2.2f, 0.045f, 0.055f, lz1 + 0.5f, lz1 + 0.6f, Paint, Surface.Paint);
            for (int i = 0; i < 4; i++)
            {
                float x = -hx + 0.4f + i * 2.2f + 1.1f;
                B("Wheel Stop", ex, x - 0.55f, x + 0.55f, 0.04f, 0.15f, lz1 + 0.7f, lz1 + 0.95f, new Color(0.56f, 0.55f, 0.53f), Surface.Concrete, true);
                Bays++;
            }
            B("Disabled Bay Mark", ex, -hx + 1.1f, -hx + 1.7f, 0.046f, 0.056f, lz1 + 1.6f, lz1 + 2.2f, new Color(0.15f, 0.35f, 0.8f), Surface.Paint);
            // a pole sign: GYM PARKING (the lettering is the name sign's own picture style, plain panel here)
            Prims.Make(PrimitiveType.Cylinder, "Car Park Sign Post", ex, new Vector3(hx + 0.6f, 1.2f, lz0 - 0.4f), new Vector3(0.06f, 1.2f, 0.06f), Steel, false);
            GameObject ps = B("Car Park Sign", ex, hx + 0.6f - 0.35f, hx + 0.6f + 0.35f, 2.0f, 2.7f, lz0 - 0.46f, lz0 - 0.4f, new Color(0.12f, 0.30f, 0.65f), Surface.Paint);
            B("Car Park Sign P", ex, hx + 0.6f - 0.09f, hx + 0.6f + 0.09f, 2.12f, 2.58f, lz0 - 0.47f, lz0 - 0.455f, Color.white, Surface.Paint);
            B("Car Park Sign P", ex, hx + 0.6f - 0.09f, hx + 0.6f + 0.2f, 2.38f, 2.58f, lz0 - 0.47f, lz0 - 0.455f, Color.white, Surface.Paint);
            // lamp post
            Prims.Make(PrimitiveType.Cylinder, "Car Park Lamp Post", ex, new Vector3(-hx - 0.6f, 2.6f, lz1 + 0.4f), new Vector3(0.12f, 2.6f, 0.12f), Steel, true, Surface.Paint);
            B("Car Park Lamp Arm", ex, -hx - 0.6f, -hx + 0.4f, 5.15f, 5.2f, lz1 + 0.35f, lz1 + 0.45f, Steel, Surface.Paint);
            GameObject lh = B("Car Park Lamp", ex, -hx + 0.2f, -hx + 0.6f, 5.08f, 5.15f, lz1 + 0.3f, lz1 + 0.5f, Color.white, Surface.Plain);
            lh.GetComponent<Renderer>().sharedMaterial = Emissive(new Color(1f, 0.85f, 0.55f), 2.4f);
            lights.AddEmissive(lh.GetComponent<Renderer>(), new Color(1f, 0.85f, 0.55f));
            Light pl = AddLight(ex, new Vector3(-hx + 0.4f, 5.0f, lz1 + 0.4f), LightType.Spot, 12f, 2.4f, new Color(1f, 0.85f, 0.55f), 110f);
            pl.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            lights.Register(pl);
            // a dumpster at the back of the lot
            B("Dumpster", ex, hx - 1.4f, hx - 0.1f, 0f, 1.1f, lz1 + 0.5f, lz1 + 1.9f, new Color(0.12f, 0.30f, 0.20f), Surface.Paint, true);
            B("Dumpster Lid", ex, hx - 1.45f, hx - 0.05f, 1.1f, 1.16f, lz1 + 0.45f, lz1 + 1.95f, Steel, Surface.Paint);
            lights.Done();
        }

        /// <summary>The ground the gym's forecourt and car park cover, as world-space rectangles (no grass through them).</summary>
        public static Rect[] GrassFree(Vector3 gymWorld)
        {
            float hx = Lifestyle.GymHalfX, hz = Lifestyle.GymHalfZ;
            return new[]
            {
                new Rect(gymWorld.x - hx - 0.6f, gymWorld.z - hz - 0.6f, hx * 2f + 0.6f + 4.2f, hz * 2f + 1.2f),
                new Rect(gymWorld.x - hx - 1.2f, gymWorld.z - hz - 9.9f, hx * 2f + 2.4f, 9.9f - 0.3f),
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
