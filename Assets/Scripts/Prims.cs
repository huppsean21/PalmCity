using System.Collections.Generic;
using UnityEngine;

namespace PalmCity
{
    /// <summary>Kinds of surface. Each has its own material settings and, for most, a generated texture.</summary>
    public enum Surface { Plain, Asphalt, Concrete, Grass, Sand, Facade, Bark, Water, Paint, Glass, Rubber, FacadeGlass, Storefront, RoofTile, Road, Crosswalk, FacadeBrick, Awning, Stucco, Wood, Siding }

    /// <summary>
    /// Helpers for building the world out of simple shapes. Textures are made in code, and each
    /// surface sets how shiny and reflective it is, so glass, paint and water catch the sky.
    /// </summary>
    public static class Prims
    {
        static readonly Dictionary<(Color, Surface), Material> s_materials = new Dictionary<(Color, Surface), Material>();
        static readonly Dictionary<Surface, Texture2D> s_textures = new Dictionary<Surface, Texture2D>();
        static readonly Dictionary<Material, Surface> s_surfaceOf = new Dictionary<Material, Surface>();

        /// <summary>The kind of surface a generated material shows (for footstep sounds). False for materials made elsewhere.</summary>
        public static bool SurfaceOf(Material mat, out Surface surface)
        {
            surface = Surface.Plain;
            return mat != null && s_surfaceOf.TryGetValue(mat, out surface);
        }
        static readonly int s_mainTexSt = Shader.PropertyToID("_MainTex_ST");
        static Texture2D s_facadeGloss, s_facadeGlow;
        static readonly System.Collections.Generic.Dictionary<Surface, Texture2D> s_parallax = new System.Collections.Generic.Dictionary<Surface, Texture2D>();
        /// <summary>Materials that got a parallax height map (window reveals with depth).</summary>
        public static int ParallaxMaterials { get; private set; }

        /// <summary>Every building material, so the time of day can make their windows glow.</summary>
        public static readonly List<Material> FacadeMaterials = new List<Material>();

        /// <summary>
        /// Night glow colour per building material, for materials that should not use the default warm window light:
        /// cool fluorescent offices, dim flats, bright shop fronts, closed shops, saturated neon.
        /// </summary>
        public static readonly Dictionary<Material, Color> GlowColor = new Dictionary<Material, Color>();
        static readonly Dictionary<(Material, Color), Material> s_glowVariants = new Dictionary<(Material, Color), Material>();

        /// <summary>Every glow copy and the material it was copied from (variant, source), for the surface-identity check.</summary>
        public static IEnumerable<KeyValuePair<Material, Material>> GlowCopies
        {
            get { foreach (var kv in s_glowVariants) yield return new KeyValuePair<Material, Material>(kv.Value, kv.Key.Item1); }
        }

        /// <summary>A copy of a glowing building material that lights up in its own colour after dark.</summary>
        public static Material GlowVariant(Material source, Color glow)
        {
            if (source == null)
                return null;
            if (s_glowVariants.TryGetValue((source, glow), out Material m) && m != null)
                return m;
            m = new Material(source) { name = source.name + " glow " + s_glowVariants.Count };
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", Color.black);
            // the glow copy is the same surface as its source: without this every styled facade (houses, walk-ups, towers) lost its
            // surface identity, so SurfaceOf failed for it and footsteps and the brick probe never saw a real wall (55 small pieces only)
            RegisterCopy(m, source);
            FacadeMaterials.Add(m);
            GlowColor[m] = glow;
            s_glowVariants[(source, glow)] = m;
            return m;
        }
        static readonly Dictionary<Surface, Texture2D> s_gloss = new Dictionary<Surface, Texture2D>();
        static readonly Dictionary<Surface, Texture2D> s_glow = new Dictionary<Surface, Texture2D>();

        /// <summary>Forgets everything from a previous play session.</summary>
        public static void Reset()
        {
            s_materials.Clear();
            s_textures.Clear();
            s_wetTextures.Clear();
            FacadeMaterials.Clear();
            GlowColor.Clear();
            s_glowVariants.Clear();
            s_gloss.Clear();
            s_glow.Clear();
            s_normal.Clear();
            s_facadeGloss = null;
            s_facadeGlow = null;
            RealSurfaces.Clear();
            WetMaterials.Clear();
            BeadMaterials.Clear();
        }

        /// <summary>Surfaces drawn with a real photographed texture from Assets/Resources/Textures (CC0, see CREDITS.md).</summary>
        public static readonly HashSet<Surface> RealSurfaces = new HashSet<Surface>();

        /// <summary>Ground materials that darken and turn shiny when it rains: the material, its dry smoothness and its dry colour.</summary>
        public static readonly List<(Material mat, float smooth, Color color)> WetMaterials = new List<(Material, float, Color)>();
        static readonly Dictionary<Surface, Texture2D> s_wetTextures = new Dictionary<Surface, Texture2D>();

        /// <summary>The generated dry albedo (road, crossing, asphalt, and the other tiled surfaces).</summary>
        public static Texture2D DryTexture(Surface surface) => GetTexture(surface);

        /// <summary>A wet remap of the dry albedo: dark tarmac lifts toward a mid-grey, bright paint dulls to worn wet white.
        /// Scaling mat.color cannot do this (it crushes the 0.185 tarmac to black and leaves the 0.80 stripes as a harsh zebra).</summary>
        public static Texture2D WetTexture(Surface surface)
        {
            if (s_wetTextures.TryGetValue(surface, out Texture2D wet) && wet != null) return wet;
            Texture2D dry = GetTexture(surface);
            if (dry == null) return null;
            Color[] px = dry.GetPixels();
            for (int i = 0; i < px.Length; i++)
            {
                Color c = px[i];
                float L = c.r * 0.2126f + c.g * 0.7152f + c.b * 0.0722f;
                float wetL;
                if (surface == Surface.Crosswalk || surface == Surface.Road)
                {
                    // Compress paint and tarmac together so worn stripe edges retain their coverage.
                    float paint = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.23f, 0.80f, L));
                    wetL = Mathf.Lerp(L, Mathf.Lerp(0.23f, 0.34f, paint), 0.90f);
                }
                else if (surface == Surface.Asphalt)
                    wetL = Mathf.Lerp(L, 0.24f, 0.70f);              // pale lots toward wet mid-grey
                else
                    wetL = L;
                px[i] = new Color(wetL * 0.98f, wetL, wetL * 1.04f, c.a);
            }
            wet = Finish(new Texture2D(dry.width, dry.height, TextureFormat.RGB24, true), px, "Wet " + surface);
            wet.wrapMode = dry.wrapMode;
            s_wetTextures[surface] = wet;
            return wet;
        }

        public static bool HasWetAlbedo(Surface surface) =>
            surface == Surface.Road || surface == Surface.Crosswalk || surface == Surface.Asphalt;

        /// <summary>Car paint and glass: rain beads up on them (a detail normal map Weather fades in and slides downward).</summary>
        public static readonly List<Material> BeadMaterials = new List<Material>();
        static Texture2D s_beads;

        /// <summary>Tiling normal map of raindrops: round beads of many sizes, a few running trails, flat wet film between.</summary>
        public static Texture2D RainBeads
        {
            get
            {
                if (s_beads != null) return s_beads;
                const int size = 256;
                var h = new float[size * size];
                var rng = new System.Random(4242);
                for (int b = 0; b < 520; b++)
                {
                    float cx = (float)rng.NextDouble() * size, cy = (float)rng.NextDouble() * size;
                    float r = 1.2f + (float)System.Math.Pow(rng.NextDouble(), 2.2) * 6.5f;
                    bool trail = rng.NextDouble() < 0.12;
                    float len = trail ? 10f + (float)rng.NextDouble() * 40f : 0f;
                    int x0 = Mathf.FloorToInt(cx - r - 1), x1 = Mathf.CeilToInt(cx + r + 1);
                    int y0 = Mathf.FloorToInt(cy - r - 1), y1 = Mathf.CeilToInt(cy + r + len + 1);
                    for (int y = y0; y <= y1; y++)
                        for (int x = x0; x <= x1; x++)
                        {
                            float dx = x - cx, dy = y - cy;
                            float v;
                            if (trail && dy > 0f && dy < len) { float w = r * 0.45f * (1f - dy / len); v = w > 0.3f ? Mathf.Sqrt(Mathf.Max(0f, 1f - dx * dx / (w * w))) * 0.35f : 0f; }
                            else { float d2 = (dx * dx + dy * dy) / (r * r); v = d2 < 1f ? Mathf.Sqrt(1f - d2) : 0f; }
                            int i = ((y % size + size) % size) * size + ((x % size + size) % size);
                            h[i] = Mathf.Max(h[i], v * Mathf.Min(1f, r / 4f));
                        }
                }
                s_beads = MakeNormal(h, size, 3.2f, "Generated Rain Beads");
                return s_beads;
            }
        }

        /// <summary>
        /// Loads the photographed version of a surface if the project has one: Textures/Name (colour),
        /// Name_n (normal), and for buildings Name_g (metal and gloss) and Name_e (which windows light up).
        /// </summary>
        static bool LoadReal(Surface surface)
        {
            Texture2D tex = Resources.Load<Texture2D>("Textures/" + surface);
            if (tex == null)
                return false;
            s_textures[surface] = tex;
            Texture2D normal = Resources.Load<Texture2D>("Textures/" + surface + "_n");
            if (normal != null) s_normal[surface] = normal;
            Texture2D gloss = Resources.Load<Texture2D>("Textures/" + surface + "_g");
            Texture2D glow = Resources.Load<Texture2D>("Textures/" + surface + "_e");
            if (gloss != null && glow != null)
            {
                s_gloss[surface] = gloss;
                s_glow[surface] = glow;
            }
            // window reveals: a height map (walls high, glass low) drives parallax so windows sit back in the wall
            Texture2D height = Resources.Load<Texture2D>("Textures/" + surface + "_h");
            if (height != null)
                s_parallax[surface] = height;
            RealSurfaces.Add(surface);
            return true;
        }
        static MaterialPropertyBlock s_block;
        static Shader s_shader;

        /// <summary>Windows per side in one repeat of the facade texture.</summary>
        public const int FacadeWindows = 4;

        static Shader GetShader()
        {
            if (s_shader == null)
                s_shader = Shader.Find("Standard");
            if (s_shader == null)
                s_shader = Shader.Find("Universal Render Pipeline/Lit");
            if (s_shader == null)
                s_shader = Shader.Find("Sprites/Default");
            return s_shader;
        }

        static bool HasTexture(Surface surface)
        {
            return surface == Surface.Asphalt || surface == Surface.Concrete || surface == Surface.Grass
                || surface == Surface.Sand || surface == Surface.Facade || surface == Surface.Bark || IsExtra(surface)
                || surface == Surface.FacadeBrick || surface == Surface.Awning || surface == Surface.Stucco || surface == Surface.Wood || surface == Surface.Siding;
        }

        static Texture2D Finish(Texture2D tex, Color[] pixels, string name)
        {
            tex.name = name;
            tex.SetPixels(pixels);
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.filterMode = FilterMode.Trilinear;
            tex.anisoLevel = 8;
            tex.Apply(true);
            return tex;
        }

        static bool IsExtra(Surface surface)
        {
            return surface == Surface.FacadeGlass || surface == Surface.Storefront || surface == Surface.RoofTile
                || surface == Surface.Road || surface == Surface.Crosswalk;
        }

        /// <summary>Road markings, crossings, roof tiles, glass towers and shop fronts.</summary>
        static void BuildExtra(Surface surface)
        {
            int size = surface == Surface.Road ? 512 : (surface == Surface.Crosswalk || surface == Surface.RoofTile) ? 256 : 128;
            int seed = 500 + (int)surface;
            float[] height = (surface == Surface.Road || surface == Surface.Crosswalk || surface == Surface.RoofTile) ? new float[size * size] : null;
            float bump = 0f;
            var rng = new System.Random(500 + (int)surface);
            var albedo = new Color[size * size];
            bool shiny = surface == Surface.FacadeGlass || surface == Surface.Storefront;
            Color[] gloss = shiny ? new Color[size * size] : null;
            Color[] glow = shiny ? new Color[size * size] : null;

            var cellRandom = new float[16];
            for (int i = 0; i < 16; i++)
                cellRandom[i] = (float)rng.NextDouble();

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size, v = (y + 0.5f) / size;
                    float n = (float)rng.NextDouble();
                    Color c;
                    float metallic = 0f, smooth = 0.2f;
                    Color lit = Color.black;

                    switch (surface)
                    {
                        case Surface.Road:
                        {
                            // four lanes across; v runs along the road
                            float grain = TexNoise.Fbm(u, v, 96, 2, seed + 1);
                            float g = 0.185f + 0.05f * TexNoise.Fbm(u, v, 4, 4, seed) + 0.05f * (grain - 0.5f) + 0.03f * (n - 0.5f);
                            float lane = Mathf.Abs(Mathf.Repeat(u * 4f, 1f) - 0.5f);
                            g *= 1f - 0.12f * Smooth(0.10f, 0f, Mathf.Abs(lane - 0.2f));              // tyre tracks
                            if (n > 0.985f) g *= 1.3f;                                                 // pale stones
                            bool crack = Mathf.Abs(TexNoise.Fbm(u, v, 7, 4, seed + 2) - 0.5f) < 0.006f && TexNoise.Fbm(u, v, 3, 2, seed + 3) > 0.5f;
                            if (crack) g *= 0.45f;
                            float patch = TexNoise.Fbm(u, v, 3, 2, seed + 4);
                            if (patch > 0.72f) g *= 0.82f;                                             // darker repair patches
                            g *= 1f - 0.18f * Smooth(0.66f, 0.88f, TexNoise.Fbm(u, v, 6, 3, seed + 5)); // oil
                            c = new Color(g, g, g * 1.02f);
                            height[y * size + x] = grain * 0.6f + n * 0.4f - (crack ? 1.5f : 0f);
                            bump = 2.2f;

                            bool worn = n < 0.10f || TexNoise.Fbm(u, v, 28, 3, seed + 6) < 0.34f;
                            bool edge = (u > 0.035f && u < 0.050f) || (u > 0.950f && u < 0.965f);
                            bool dash = ((u > 0.2465f && u < 0.2535f) || (u > 0.7465f && u < 0.7535f)) && v < 0.45f;
                            bool centre = (u > 0.486f && u < 0.494f) || (u > 0.506f && u < 0.514f);
                            if (!worn && (edge || dash)) c = new Color(0.82f, 0.82f, 0.80f);
                            else if (!worn && centre) c = new Color(0.80f, 0.62f, 0.12f);
                            break;
                        }
                        case Surface.Crosswalk:
                        {
                            float grain = TexNoise.Fbm(u, v, 64, 2, seed + 1);
                            float g = 0.185f + 0.05f * TexNoise.Fbm(u, v, 4, 4, seed) + 0.05f * (grain - 0.5f) + 0.03f * (n - 0.5f);
                            bool painted = v < 0.55f && n > 0.08f && TexNoise.Fbm(u, v, 20, 3, seed + 6) > 0.3f;
                            if (painted) g = 0.80f + 0.06f * grain;
                            c = new Color(g, g, g);
                            height[y * size + x] = grain * 0.6f + n * 0.4f + (painted ? 0.3f : 0f);
                            bump = 2.2f;
                            break;
                        }
                        case Surface.RoofTile:
                        {
                            int row = y / 32;
                            float shifted = x + (row % 2) * 16;
                            int col = (int)(shifted / 32f);
                            float fy = (y % 32) / 32f, fx = Mathf.Repeat(shifted, 32f) / 32f;
                            float r = Mathf.Repeat(Mathf.Sin(row * 12.9898f + col * 78.233f) * 43758.5453f, 1f);
                            float shade = 1f - 0.35f * fy;                         // each tile is shaded by the one above
                            if (fx < 0.07f) shade *= 0.8f;
                            shade *= 0.9f + 0.2f * (TexNoise.Fbm(u, v, 48, 2, seed + 1) - 0.5f) + 0.06f * (n - 0.5f);   // fired-clay mottling
                            c = new Color((0.66f + 0.12f * r) * shade, (0.34f + 0.07f * r) * shade, (0.22f + 0.05f * r) * shade);
                            float moss = Smooth(0.62f, 0.85f, TexNoise.Fbm(u, v, 5, 3, seed + 2));                       // weathering
                            c = Color.Lerp(c, new Color(0.30f, 0.33f, 0.24f) * shade, moss * 0.45f);
                            height[y * size + x] = (1f - fy) * 1.2f + Mathf.Sin(fx * Mathf.PI) * 0.8f;
                            bump = 1.6f;
                            break;
                        }
                        case Surface.FacadeGlass:
                        {
                            int cell = size / 4;
                            int cx = x % cell, cy = y % cell;
                            float r = cellRandom[(y / cell) * 4 + x / cell];
                            if (cx < 2 || cy < 2)
                            {
                                c = new Color(0.55f, 0.57f, 0.60f); metallic = 0.6f; smooth = 0.7f;   // mullions
                            }
                            else if (cy < 8)
                            {
                                c = new Color(0.24f, 0.29f, 0.35f); metallic = 0.7f; smooth = 0.85f;  // floor band
                            }
                            else
                            {
                                float up = cy / (float)cell;
                                c = new Color(0.26f + 0.08f * r, 0.36f + 0.08f * r + 0.05f * up, 0.46f + 0.10f * r + 0.07f * up);
                                metallic = 0.92f; smooth = 0.96f;
                                lit = r > 0.80f ? new Color(0.72f, 0.66f, 0.52f) : r > 0.62f ? new Color(0.16f, 0.16f, 0.14f) : Color.black;   // most offices dark at night
                            }
                            break;
                        }
                        default: // Storefront: one bay with a kick plate, a big window with a door, and a sign band
                        {
                            bool frame = u < 0.03f || u > 0.97f || (v > 0.74f && v < 0.77f) || (v > 0.10f && v < 0.125f)
                                || (Mathf.Abs(u - 0.40f) < 0.012f && v < 0.62f) || (Mathf.Abs(u - 0.60f) < 0.012f && v < 0.62f)
                                || (u > 0.40f && u < 0.60f && Mathf.Abs(v - 0.62f) < 0.012f);
                            if (v < 0.10f)
                            {
                                float g = 0.32f + 0.05f * n;
                                c = new Color(g, g, g);
                            }
                            else if (v > 0.77f)
                            {
                                // painted sign band, weathered: dusty off-white with rain streaks running down from the top
                                float streak = Mathf.PerlinNoise(u * 38f, 3.1f) * Mathf.InverseLerp(0.77f, 1f, v);
                                float g = 0.60f + 0.05f * n - 0.12f * streak;
                                c = new Color(g, g * 0.97f, g * 0.90f); smooth = 0.2f;
                            }
                            else if (frame)
                            {
                                c = new Color(0.20f, 0.20f, 0.21f); metallic = 0.6f; smooth = 0.6f;
                            }
                            else
                            {
                                c = new Color(0.20f + 0.04f * v, 0.25f + 0.04f * v, 0.31f + 0.05f * v);
                                metallic = 0.9f; smooth = 0.95f;
                                float shelf = Mathf.Repeat(v * 6f, 1f) < 0.14f ? 0.45f : 1f;   // shelves inside the shop
                                // ceiling lights inside: bright near the top of the glass, dim toward the floor
                                float fall = Mathf.Lerp(0.22f, 0.55f, Mathf.InverseLerp(0.12f, 0.74f, v));
                                lit = new Color(1f, 0.86f, 0.62f) * (fall * shelf);
                            }
                            break;
                        }
                    }

                    albedo[y * size + x] = c;
                    if (shiny)
                    {
                        gloss[y * size + x] = new Color(metallic, 0f, 0f, smooth);
                        glow[y * size + x] = lit;
                    }
                }
            }

            s_textures[surface] = Finish(new Texture2D(size, size, TextureFormat.RGB24, true), albedo, "Generated " + surface);
            if (height != null)
                s_normal[surface] = MakeNormal(height, size, bump, "Generated " + surface + " Normal");
            if (shiny)
            {
                s_gloss[surface] = Finish(new Texture2D(size, size, TextureFormat.RGBA32, true, true), gloss, "Generated " + surface + " Gloss");
                s_glow[surface] = Finish(new Texture2D(size, size, TextureFormat.RGB24, true), glow, "Generated " + surface + " Glow");
            }
        }

        static void BuildFacade()
        {
            const int size = 256;
            int cell = size / FacadeWindows;
            var rng = new System.Random(321);
            var albedo = new Color[size * size];
            var gloss = new Color[size * size];   // red = metallic, alpha = smoothness
            var glow = new Color[size * size];    // which windows light up at night
            var relief = new float[size * size];

            // each window gets its own look: dark glass, a drawn blind, or a lit room
            var kind = new int[FacadeWindows * FacadeWindows];
            for (int i = 0; i < kind.Length; i++)
            {
                int r = rng.Next(100);
                kind[i] = r < 62 ? 0 : r < 88 ? 1 : 2;
            }

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int cx = x % cell, cy = y % cell;
                    int k = kind[(y / cell) * FacadeWindows + (x / cell)];
                    float n = (float)rng.NextDouble();

                    bool window = cx >= 14 && cx < 50 && cy >= 16 && cy < 50;
                    Color c;
                    float metallic, smooth;

                    if (window)
                    {
                        bool frame = cx < 16 || cx >= 48 || cy < 18 || cy >= 48 || cx == 31 || cx == 32;
                        if (frame)
                        {
                            c = new Color(0.34f, 0.34f, 0.35f);
                            metallic = 0.5f; smooth = 0.6f;
                        }
                        else if (k == 1 && cy > 26)
                        {
                            float v = 0.70f + 0.06f * ((cy / 3) % 2);        // slats of a blind
                            c = new Color(v, v * 0.97f, v * 0.9f);
                            metallic = 0.2f; smooth = 0.75f;
                        }
                        else
                        {
                            float up = (cy - 16) / 34f;
                            c = k == 2 ? new Color(0.42f, 0.37f, 0.26f) : new Color(0.20f + 0.06f * up, 0.26f + 0.07f * up, 0.34f + 0.09f * up);
                            metallic = 0.85f; smooth = 0.93f;
                        }
                    }
                    else
                    {
                        float fu = (x + 0.5f) / size, fv = (y + 0.5f) / size;
                        float v = 0.90f + 0.12f * (TexNoise.Fbm(fu, fv, 48, 3, 77) - 0.5f) + 0.05f * (n - 0.5f);   // rendered wall
                        v *= 1f - 0.10f * Smooth(0.58f, 0.85f, TexNoise.Fbm(fu, fv, 3, 3, 79));                    // big stains
                        if (cx >= 14 && cx < 50 && cy < 12)
                            v *= 1f - 0.16f * (cy / 12f) * TexNoise.Value(fu, fv, 96, 4, 78);                      // rain streaks under each sill
                        if (cx < 1) v *= 0.9f;                                                                      // panel joint
                        relief[y * size + x] = 0.6f + 0.25f * TexNoise.Fbm(fu, fv, 64, 2, 80) + (cy >= 12 && cy < 16 && cx >= 12 && cx < 52 ? 0.5f : 0f);
                        if (cy >= 12 && cy < 16 && cx >= 12 && cx < 52) v *= 0.82f;   // sill
                        if (cy < 2) v *= 0.86f;                                        // floor line
                        if (cy >= 12 && cy < 14 && cx > 20 && cx < 44 && n > 0.5f) v *= 0.9f;   // weather streak
                        c = new Color(v, v, v);
                        metallic = 0f; smooth = 0.12f;
                    }

                    bool pane = window && metallic > 0.6f || (window && k == 1 && cy > 26 && cx >= 16 && cx < 48);
                    glow[y * size + x] = !pane ? Color.black
                        : k == 2 ? Color.white
                        : k == 1 ? new Color(0.45f, 0.42f, 0.36f)
                        : Color.black;

                    if (window)
                        relief[y * size + x] = metallic > 0.6f ? 0f : 0.35f;   // glass sits back from its frame

                    albedo[y * size + x] = c;
                    gloss[y * size + x] = new Color(metallic, 0f, 0f, smooth);
                }
            }

            s_normal[Surface.Facade] = MakeNormal(relief, size, 2.5f, "Generated Facade Normal");
            // the same relief as a height map: the glass sits visibly back in its reveal when seen at an angle (parallax)
            var height = new Color[size * size];
            for (int i = 0; i < height.Length; i++) { float hv = Mathf.Clamp01(relief[i]); height[i] = new Color(hv, hv, hv); }
            s_parallax[Surface.Facade] = Finish(new Texture2D(size, size, TextureFormat.RGB24, true, true), height, "Generated Facade Height");
            s_textures[Surface.Facade] = Finish(new Texture2D(size, size, TextureFormat.RGB24, true), albedo, "Generated Facade");
            s_facadeGloss = Finish(new Texture2D(size, size, TextureFormat.RGBA32, true, true), gloss, "Generated Facade Gloss");
            s_facadeGlow = Finish(new Texture2D(size, size, TextureFormat.RGB24, true), glow, "Generated Facade Glow");
            s_gloss[Surface.Facade] = s_facadeGloss;
            s_glow[Surface.Facade] = s_facadeGlow;
        }

        static Texture2D GetTexture(Surface surface)
        {
            if (!HasTexture(surface))
                return null;
            if (s_textures.TryGetValue(surface, out Texture2D tex) && tex != null)
                return tex;
            if (LoadReal(surface))
                return s_textures[surface];
            if (surface == Surface.FacadeBrick || surface == Surface.Awning || surface == Surface.Stucco)
            {
                // no photographed version in this build: borrow the generated wall
                Texture2D wall = GetTexture(Surface.Facade);
                s_textures[surface] = wall;
                if (s_normal.TryGetValue(Surface.Facade, out Texture2D n)) s_normal[surface] = n;
                if (surface == Surface.FacadeBrick) { s_gloss[surface] = s_gloss[Surface.Facade]; s_glow[surface] = s_glow[Surface.Facade]; }
                return wall;
            }

            if (surface == Surface.Facade)
            {
                BuildFacade();
                return s_textures[surface];
            }

            if (IsExtra(surface))
            {
                BuildExtra(surface);
                return s_textures[surface];
            }

            BuildGround(surface);
            return s_textures[surface];
        }

        static readonly Dictionary<Surface, Texture2D> s_normal = new Dictionary<Surface, Texture2D>();

        static float Smooth(float a, float b, float x) { x = Mathf.Clamp01((x - a) / (b - a)); return x * x * (3f - 2f * x); }

        /// <summary>Turns a height field into a tiling normal map, so flat surfaces catch the light like rough ones.</summary>
        static Texture2D MakeNormal(float[] height, int size, float strength, string name)
        {
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                int yu = (y + 1) % size, yd = (y + size - 1) % size;
                for (int x = 0; x < size; x++)
                {
                    int xr = (x + 1) % size, xl = (x + size - 1) % size;
                    float dx = (height[y * size + xr] - height[y * size + xl]) * strength;
                    float dy = (height[yu * size + x] - height[yd * size + x]) * strength;
                    Vector3 n = new Vector3(-dx, -dy, 1f).normalized;
                    pixels[y * size + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
                }
            }
            return Finish(new Texture2D(size, size, TextureFormat.RGBA32, true, true), pixels, name);
        }

        /// <summary>Asphalt, paving, lawn, sand and bark: layered noise with cracks, joints, stains, ripples and ridges.</summary>
        static void BuildGround(Surface surface)
        {
            int size = surface == Surface.Bark ? 256 : 512;
            int seed = 100 + (int)surface;
            var albedo = new Color[size * size];
            var height = new float[size * size];
            float strength = 2f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size, v = (y + 0.5f) / size;
                    float speck = TexNoise.Hash(x, y, seed);
                    Color c;
                    float h;

                    switch (surface)
                    {
                        case Surface.Asphalt:
                        {
                            float patch = TexNoise.Fbm(u, v, 4, 4, seed), grain = TexNoise.Fbm(u, v, 64, 2, seed + 1);
                            float g = 0.78f + 0.14f * patch + 0.12f * (grain - 0.5f);
                            if (speck > 0.985f) g += 0.18f; else if (speck < 0.03f) g -= 0.14f;      // pale and dark stones
                            bool crack = Mathf.Abs(TexNoise.Fbm(u, v, 6, 4, seed + 2) - 0.5f) < 0.008f && TexNoise.Fbm(u, v, 3, 2, seed + 3) > 0.45f;
                            if (crack) g *= 0.5f;
                            g *= 1f - 0.2f * Smooth(0.62f, 0.85f, TexNoise.Fbm(u, v, 5, 3, seed + 4));   // oil stains
                            c = new Color(g, g, g);
                            h = grain * 0.6f + speck * 0.5f - (crack ? 1.5f : 0f);
                            strength = 2.2f;
                            break;
                        }
                        case Surface.Concrete:
                        {
                            float px = u * 4f, py = v * 4f;
                            int ix = (int)px, iy = (int)py;
                            float fx = px - ix, fy = py - iy;
                            float joint = Mathf.Min(Mathf.Min(fx, 1f - fx), Mathf.Min(fy, 1f - fy));
                            float g = 0.86f + 0.10f * TexNoise.Hash(ix, iy, seed + 5)                 // every slab its own tone
                                + 0.10f * (TexNoise.Fbm(u, v, 32, 3, seed) - 0.5f) + 0.05f * (speck - 0.5f);
                            g *= 1f - 0.14f * Smooth(0.55f, 0.8f, TexNoise.Fbm(u, v, 5, 3, seed + 2)); // stains
                            bool crack = Mathf.Abs(TexNoise.Fbm(u, v, 5, 4, seed + 6) - 0.5f) < 0.006f && TexNoise.Fbm(u, v, 2, 2, seed + 7) > 0.55f;
                            if (crack) g *= 0.6f;
                            if (joint < 0.012f) g *= 0.6f; else if (joint < 0.03f) g *= 0.86f;
                            if (speck > 0.996f) g *= 0.7f;                                            // gum spots
                            c = new Color(g, g, g * 0.985f);
                            h = (joint < 0.012f ? -1.4f : 0f) - (crack ? 1f : 0f) + 0.4f * TexNoise.Fbm(u, v, 64, 2, seed + 8) + 0.2f * speck;
                            strength = 2.5f;
                            break;
                        }
                        case Surface.Grass:
                        {
                            float big = TexNoise.Fbm(u, v, 3, 3, seed), mid = TexNoise.Fbm(u, v, 16, 3, seed + 1);
                            float blades = TexNoise.Value(u, v, 160, 28, seed + 2) * 0.6f + TexNoise.Value(u, v, 40, 200, seed + 3) * 0.4f;
                            float g = 0.62f + 0.18f * big + 0.14f * (mid - 0.5f) + 0.26f * (blades - 0.5f);
                            float dry = Smooth(0.6f, 0.85f, TexNoise.Fbm(u, v, 5, 3, seed + 4));
                            c = new Color(g * (0.82f + 0.2f * dry), g, g * (0.68f - 0.2f * dry));
                            if (speck > 0.993f) c = new Color(c.r * 0.7f, c.g * 0.85f, c.b * 0.7f);   // clover
                            else if (speck < 0.004f) c = new Color(g * 0.8f, g * 0.66f, g * 0.45f);    // bare earth
                            h = blades;
                            strength = 1.6f;
                            break;
                        }
                        case Surface.Sand:
                        {
                            float warp = TexNoise.Fbm(u, v, 4, 3, seed) * 2.2f;
                            float ripple = Mathf.Sin((v * 22f + warp) * Mathf.PI * 2f) * 0.5f + 0.5f;
                            float g = 0.85f + 0.08f * ripple + 0.07f * (TexNoise.Fbm(u, v, 48, 2, seed + 1) - 0.5f) + 0.06f * (speck - 0.5f);
                            g *= 1f - 0.10f * Smooth(0.58f, 0.85f, TexNoise.Fbm(u, v, 3, 3, seed + 2));  // damp patches
                            if (speck > 0.997f) g = 1f; else if (speck < 0.003f) g *= 0.6f;              // shells and pebbles
                            c = new Color(g, g * 0.985f, g * 0.93f);
                            h = ripple * 0.8f + speck * 0.25f;
                            strength = 3f;
                            break;
                        }
                        default: // Bark
                        {
                            float ridge = Mathf.Pow(Mathf.Abs(TexNoise.Value(u, v, 14, 3, seed) * 2f - 1f), 0.6f);
                            float fine = TexNoise.Value(u, v, 60, 12, seed + 1);
                            float g = 0.52f + 0.42f * ridge + 0.12f * (fine - 0.5f);
                            c = new Color(g, g * 0.98f, g * 0.95f);
                            h = ridge + 0.3f * fine;
                            strength = 5f;
                            break;
                        }
                    }

                    albedo[y * size + x] = c;
                    height[y * size + x] = h;
                }
            }

            s_textures[surface] = Finish(new Texture2D(size, size, TextureFormat.RGB24, true), albedo, "Generated " + surface);
            s_normal[surface] = MakeNormal(height, size, strength, "Generated " + surface + " Normal");
        }

        public static int MacroMottleMaterials { get; private set; }
        static Texture2D s_mottleGrass, s_mottleBrick;

        /// <summary>A tileable 128 px mottle for the detail albedo slot: 0.5 grey leaves the colour alone, a tint shifts it.</summary>
        static Texture2D MacroMottleMap(bool grass)
        {
            ref Texture2D slot = ref (grass ? ref s_mottleGrass : ref s_mottleBrick);
            if (slot != null) return slot;
            const int size = 128;
            var px = new Color[size * size];
            // grass: rank-normalise the three noise fields so patch shares are fixed (about 30% lush, 25% dry, 10% worn) whatever the noise
            // distribution is (the first version assumed one and every lawn came out a single dry colour)
            float[] rankA = null, rankB = null, rankW = null;
            if (grass)
            {
                float[] fa = new float[size * size], fb = new float[size * size], fw = new float[size * size];
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float u = x / (float)size, v = y / (float)size;
                        fa[y * size + x] = TexNoise.Fbm(u, v, 3, 4, 11); fb[y * size + x] = TexNoise.Fbm(u, v, 5, 3, 23); fw[y * size + x] = TexNoise.Fbm(u, v, 6, 2, 37);
                    }
                float[] Rank(float[] f)
                {
                    int n = f.Length; var idx = new int[n]; for (int i = 0; i < n; i++) idx[i] = i;
                    System.Array.Sort(idx, (i, j) => f[i].CompareTo(f[j]));
                    var r = new float[n]; for (int i = 0; i < n; i++) r[idx[i]] = i / (float)(n - 1);
                    return r;
                }
                rankA = Rank(fa); rankB = Rank(fb); rankW = Rank(fw);
            }
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size, v = y / (float)size;
                    float a = TexNoise.Fbm(u, v, 3, 4, grass ? 11 : 41), b = TexNoise.Fbm(u, v, 5, 3, grass ? 23 : 53);
                    if (grass)
                    {
                        // lush (deeper, bluer green), dry (yellower, lighter but still clearly green) and worn (paler, thinner) patches. The detail
                        // map multiplies albedo x2, so 0.5 x m is a multiplier m. The first version swung red +40% / blue -40% in the dry
                        // patches: every lawn came out mustard yellow. Dry must stay green (green over red above 1.05).
                        // stronger patches so block (g-r) spreads >= 0.05 (186 measured 0.013 with the mild multipliers).
                        // Dry stays green: with the park tint (0.42, 0.60, 0.32), dry g/r stays above 1.15 (inClass needs 1.05).
                        float lush = Mathf.SmoothStep(0.40f, 0.18f, rankA[y * size + x]), dry = Mathf.SmoothStep(0.66f, 0.88f, rankB[y * size + x]), worn = Mathf.SmoothStep(0.84f, 0.96f, rankW[y * size + x]);
                        float mr = 1f - 0.30f * lush + 0.16f * dry + 0.10f * worn;
                        float mg = 1f + 0.14f * lush - 0.04f * dry + 0.02f * worn;
                        float mb = 1f - 0.12f * lush - 0.22f * dry - 0.06f * worn;
                        float r = 0.5f * mr, g = 0.5f * mg, bl = 0.5f * mb;
                        px[y * size + x] = new Color(r, g, bl);
                    }
                    else
                    {
                        // sun-bleached wall (lighter, warmer), sooty streaks (darker, long vertical runs) and re-pointed patches
                        float bleach = Mathf.SmoothStep(0.55f, 0.75f, a);
                        float soot = Mathf.SmoothStep(0.55f, 0.80f, TexNoise.Value(u, v, 6, 2, 61)) * Mathf.SmoothStep(0.35f, 0.65f, b);
                        float patch = Mathf.SmoothStep(0.72f, 0.80f, TexNoise.Fbm(u, v, 4, 2, 71));
                        float l = 0.5f + 0.13f * bleach - 0.20f * soot + 0.07f * patch - 0.04f * (a - 0.5f);
                        px[y * size + x] = new Color(l + 0.03f * bleach, l, l - 0.04f * bleach - 0.02f * patch);
                    }
                }
            var tex = new Texture2D(size, size, TextureFormat.RGB24, true) { name = grass ? "Turf Mottle" : "Brick Mottle" };
            tex.SetPixels(px);
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.filterMode = FilterMode.Trilinear;
            tex.Apply(true);
            slot = tex;
            return tex;
        }

        public static Material Mat(Color color, Surface surface = Surface.Plain)
        {
            if (s_materials.TryGetValue((color, surface), out Material mat) && mat != null)
                return mat;

            mat = new Material(GetShader());
            mat.color = color;
            Texture2D tex = GetTexture(surface);
            if (tex != null)
                mat.mainTexture = tex;

            // how shiny and how mirror-like each surface is
            float smooth = 0.3f, metallic = 0f;
            switch (surface)
            {
                case Surface.Asphalt: smooth = 0.28f; break;
                case Surface.Concrete: smooth = 0.15f; break;
                case Surface.Grass: smooth = 0.05f; break;
                case Surface.Sand: smooth = 0.1f; break;
                case Surface.Bark: smooth = 0.1f; break;
                case Surface.Water: smooth = 0.94f; metallic = 0.1f; break;
                case Surface.Paint: smooth = 0.86f; metallic = 0.45f; break;
                case Surface.Glass: smooth = 0.96f; metallic = 0.9f; break;
                case Surface.Rubber: smooth = 0.25f; break;
                case Surface.Road: smooth = 0.32f; break;
                case Surface.Crosswalk: smooth = 0.30f; break;
                case Surface.RoofTile: smooth = 0.22f; break;
                case Surface.Awning: smooth = 0.08f; break;
                case Surface.Stucco: smooth = 0.12f; break;
                case Surface.Wood: smooth = 0.14f; break;
                case Surface.Siding: smooth = 0.3f; break;
            }

            if (mat.HasProperty("_Glossiness"))
                mat.SetFloat("_Glossiness", smooth);
            if (mat.HasProperty("_Smoothness"))
                mat.SetFloat("_Smoothness", smooth);
            if (mat.HasProperty("_Metallic"))
                mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_EnvironmentReflections"))
                mat.SetFloat("_EnvironmentReflections", 1f);

            if (s_gloss.TryGetValue(surface, out Texture2D glossMap) && glossMap != null && mat.HasProperty("_MetallicGlossMap"))
            {
                mat.SetTexture("_MetallicGlossMap", glossMap);
                mat.SetFloat("_GlossMapScale", 1f);
                mat.EnableKeyword("_METALLICGLOSSMAP");

                if (mat.HasProperty("_EmissionMap"))
                {
                    mat.SetTexture("_EmissionMap", s_glow[surface]);
                    mat.SetColor("_EmissionColor", Color.black);
                    mat.EnableKeyword("_EMISSION");
                    FacadeMaterials.Add(mat);
                }
            }

            if (s_normal.TryGetValue(surface, out Texture2D normalMap) && normalMap != null && mat.HasProperty("_BumpMap"))
            {
                mat.SetTexture("_BumpMap", normalMap);
                mat.SetFloat("_BumpScale", 1f);
                mat.EnableKeyword("_NORMALMAP");
            }

            if (s_parallax.TryGetValue(surface, out Texture2D heightMap) && heightMap != null && mat.HasProperty("_ParallaxMap"))
            {
                mat.SetTexture("_ParallaxMap", heightMap);
                mat.SetFloat("_Parallax", 0.016f);   // ~0.2 m deep reveals at the usual 13 m tile
                mat.EnableKeyword("_PARALLAXMAP");
                ParallaxMaterials++;
            }

            if ((surface == Surface.Paint || surface == Surface.Glass) && mat.HasProperty("_DetailNormalMap"))
            {
                mat.SetTexture("_DetailNormalMap", RainBeads);
                mat.SetFloat("_DetailNormalMapScale", 0f);
                mat.SetTextureScale("_DetailAlbedoMap", new Vector2(4f, 4f));
                BeadMaterials.Add(mat);
            }

            // gap 10: turf and brick repeat a small tile, so a big lawn or wall read as wallpaper. A large, low-contrast mottle (a detail
            // map that multiplies the albedo, 0.5 = unchanged) stretches over the whole face, so the repeat is hidden by patches of
            // lush, dry and worn grass and by sun-bleached, sooty and re-pointed brick
            if ((surface == Surface.Grass || surface == Surface.FacadeBrick) && mat.HasProperty("_DetailAlbedoMap"))
            {
                mat.SetTexture("_DetailAlbedoMap", MacroMottleMap(surface == Surface.Grass));
                // grass: one tile of the mottle every 24 m (a UV unit is ~6 m), so the patches are metres across and a lawn view crosses several of them.
                // At 3 the tile repeated every 2 m: the patches were smaller than a screen block and averaged out to one even green (std 0.031).
                mat.SetTextureScale("_DetailAlbedoMap", surface == Surface.Grass ? new Vector2(0.25f, 0.25f) : new Vector2(2f, 2f));
                mat.EnableKeyword("_DETAIL_MULX2");
                MacroMottleMaterials++;
            }

            mat.enableInstancing = true;
            if (IsWetSurface(surface))
                WetMaterials.Add((mat, smooth, mat.color));
            s_materials[(color, surface)] = mat;
            s_surfaceOf[mat] = surface;
            return mat;
        }

        /// <summary>Ground that darkens and turns shiny in the rain (asphalt, road, crosswalk, concrete, sand).</summary>
        public static bool IsWetSurface(Surface surface) =>
            surface == Surface.Asphalt || surface == Surface.Road || surface == Surface.Crosswalk || surface == Surface.Concrete || surface == Surface.Sand;

        /// <summary>
        /// A runtime copy of a generated material (macro ground, dressed beach, hills). The copy is
        /// registered so SurfaceOf and the rain wet-list still apply; an unregistered copy used to stay
        /// dry and pale in the rain because Weather only walks WetMaterials.
        /// </summary>
        public static Material CopyOf(Material source, string name)
        {
            var m = new Material(source) { name = name };
            if (source != null) m.enableInstancing = source.enableInstancing;
            RegisterCopy(m, source);
            return m;
        }

        /// <summary>Puts a runtime material copy on the same surface as <paramref name="source"/>, and on the wet list when that surface gets wet.</summary>
        public static void RegisterCopy(Material copy, Material source)
        {
            if (copy == null) return;
            if (source != null && s_surfaceOf.TryGetValue(source, out Surface surface))
                RegisterCopy(copy, surface);
        }

        public static void RegisterCopy(Material copy, Surface surface)
        {
            if (copy == null) return;
            s_surfaceOf[copy] = surface;
            if (!IsWetSurface(surface)) return;
            for (int i = 0; i < WetMaterials.Count; i++)
                if (WetMaterials[i].mat == copy) return;
            float smooth = 0.3f;
            if (copy.HasProperty("_Glossiness")) smooth = copy.GetFloat("_Glossiness");
            else if (copy.HasProperty("_Smoothness")) smooth = copy.GetFloat("_Smoothness");
            WetMaterials.Add((copy, smooth, copy.color));
        }

        public static GameObject Make(PrimitiveType type, string name, Transform parent, Vector3 localPos,
            Vector3 scale, Color color, bool collider = true, Surface surface = Surface.Plain,
            float tileX = 1f, float tileY = 1f)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;

            Renderer renderer = go.GetComponent<Renderer>();
            renderer.sharedMaterial = Mat(color, surface);

            // texture repeats are set per object, so objects of any size can share one material
            if (HasTexture(surface) && (tileX != 1f || tileY != 1f))
            {
                if (s_block == null)
                    s_block = new MaterialPropertyBlock();
                s_block.Clear();
                s_block.SetVector(s_mainTexSt, new Vector4(tileX, tileY, 0f, 0f));
                renderer.SetPropertyBlock(s_block);
            }

            if (!collider)
            {
                Collider c = go.GetComponent<Collider>();
                if (c != null)
                    Object.Destroy(c);
            }

            return go;
        }

        public static GameObject Box(string name, Transform parent, Vector3 localPos, Vector3 scale, Color color,
            bool collider = true, Surface surface = Surface.Plain, float tileX = 1f, float tileY = 1f)
        {
            return Make(PrimitiveType.Cube, name, parent, localPos, scale, color, collider, surface, tileX, tileY);
        }
    }

    /// <summary>Repeatable noise that tiles, for generated textures.</summary>
    public static class TexNoise
    {
        public static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xFFFFFF) / 16777215f;
            }
        }

        /// <summary>Smooth noise, 0..1, repeating every periodX cells across and periodY cells up over the 0..1 square.</summary>
        public static float Value(float u, float v, int periodX, int periodY, int seed)
        {
            float x = u * periodX, y = v * periodY;
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            int xa = ((x0 % periodX) + periodX) % periodX, xb = (xa + 1) % periodX;
            int ya = ((y0 % periodY) + periodY) % periodY, yb = (ya + 1) % periodY;
            float a = Hash(xa, ya, seed), b = Hash(xb, ya, seed), c = Hash(xa, yb, seed), d = Hash(xb, yb, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        /// <summary>Several layers of noise, each twice as fine and half as strong as the last. 0..1.</summary>
        public static float Fbm(float u, float v, int period, int octaves, int seed)
        {
            float sum = 0f, amp = 0.5f, total = 0f;
            for (int i = 0; i < octaves; i++)
            {
                sum += Value(u, v, period, period, seed + i * 31) * amp;
                total += amp;
                amp *= 0.5f;
                period *= 2;
            }
            return sum / total;
        }
    }
}
