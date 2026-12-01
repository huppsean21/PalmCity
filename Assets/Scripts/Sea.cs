using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// The sea as a volume, for swimming, wading and anything that floats. The sea surface sits at
    /// <see cref="Level"/> with a gentle swell; the beach on the strip island shelves down into it from the sand
    /// (dry to x = 780, the waterline at x = 830, waist-deep by 860, out of your depth past ~866). Everywhere off
    /// the islands is deep water. Swimming itself (player and people) belongs to the movement work: it asks
    /// <see cref="IsInWater"/>, <see cref="Depth"/> and <see cref="SurfaceHeight"/>.
    /// </summary>
    public static class Sea
    {
        /// <summary>The sea's resting surface (the top of the water in CityBuilder).</summary>
        public const float Level = -2f;
        public const float ShelfTop = 780f, Waterline = 830f, ShelfBottom = 900f;
        /// <summary>Beyond this the water is deeper than WadeDepth: out of your depth.</summary>
        public const float WadeLimit = 866f;
        /// <summary>Deeper than this, you swim instead of wading.</summary>
        public const float WadeDepth = 1.25f;
        /// <summary>The beach's z range.</summary>
        public const float BeachZMin = -1000f, BeachZMax = 1000f;
        /// <summary>Set by the movement work once players can swim: until then, deep water respawns the player.</summary>
        public static bool PlayerCanSwim;
        /// <summary>Swell height (metres, crest to mean) and speed.</summary>
        public const float SwellHeight = 0.08f;

        /// <summary>Height of the sea floor along the beach shelf at x (east-west).</summary>
        public static float FloorAt(float x)
        {
            if (x <= ShelfTop) return -0.05f;
            if (x <= Waterline) return Mathf.Lerp(-0.05f, Level, (x - ShelfTop) / (Waterline - ShelfTop));
            if (x <= 860f) return Mathf.Lerp(Level, -2.9f, (x - Waterline) / (860f - Waterline));
            return Mathf.Lerp(-2.9f, -4.6f, Mathf.Clamp01((x - 860f) / (ShelfBottom - 860f)));
        }

        static bool OnShelf(Vector3 p) => p.x > ShelfTop && p.x <= ShelfBottom && p.z > BeachZMin && p.z < BeachZMax;

        /// <summary>Height of the ground (or sea floor) under a point: the shelf on the beach, the top of the land
        /// elsewhere, and a deep sea floor off the islands.</summary>
        public static float GroundAt(Vector3 p)
        {
            if (OnShelf(p)) return FloorAt(p.x);
            return WorldMap.OnLand(p) ? (WorldMap.OnAnyRoad(p) ? 0f : -0.05f) : -12f;
        }

        /// <summary>The sea surface above a point right now, swell included.</summary>
        public static float SurfaceHeight(Vector3 p) => SurfaceHeight(p, Time.time);

        public static float SurfaceHeight(Vector3 p, float time)
            => Level + SwellHeight * Mathf.Sin(p.x * 0.12f - time * 1.3f) + SwellHeight * 0.5f * Mathf.Sin(p.z * 0.07f + time * 0.9f);

        /// <summary>True where there is water here: anywhere the sea floor lies below the surface.</summary>
        public static bool IsWater(Vector3 p) => GroundAt(p) < Level - 0.02f;

        /// <summary>True when a point (feet, say) is below the sea surface.</summary>
        public static bool IsInWater(Vector3 p) => IsWater(p) && p.y < SurfaceHeight(p);

        /// <summary>How deep the water is at a spot, surface to sea floor (zero on dry land).</summary>
        public static float Depth(Vector3 p) => Mathf.Max(0f, SurfaceHeight(p) - GroundAt(p));

        /// <summary>Shallow enough to stand: on the beach shelf and no deeper than WadeDepth.</summary>
        public static bool CanWade(Vector3 p) => OnShelf(p) && Depth(p) <= WadeDepth;

        public const int ShoreRes = 512;
        public const float ShoreMax = 60f;
        /// <summary>Distance to the nearest dry land in metres (0..ShoreMax), over the whole map, for the water shader.</summary>
        public static Texture2D ShoreTex { get; private set; }
        /// <summary>Water texels within 15 m of a shore after the last bake (surf and shallows go there).</summary>
        public static int ShoreTexels { get; private set; }

        /// <summary>
        /// Bakes a coarse distance-to-shore map (two-pass chamfer over a land mask) and hands it to the water shader,
        /// which turns it into turquoise shallows and bands of surf that roll in toward every beach and quay.
        /// </summary>
        public static void BakeShore()
        {
            const int N = ShoreRes;
            float size = WorldMap.Half * 2f + 200f, x0 = -size * 0.5f, cell = size / N;
            var d = new float[N * N];
            for (int j = 0; j < N; j++)
                for (int i = 0; i < N; i++)
                {
                    var p = new Vector3(x0 + (i + 0.5f) * cell, 0f, x0 + (j + 0.5f) * cell);
                    d[j * N + i] = GroundAt(p) >= Level - 0.02f ? 0f : 1e6f;
                }
            float a = cell, b = cell * 1.4142f;
            for (int j = 0; j < N; j++)
                for (int i = 0; i < N; i++)
                {
                    float v = d[j * N + i];
                    if (i > 0) v = Mathf.Min(v, d[j * N + i - 1] + a);
                    if (j > 0) v = Mathf.Min(v, d[(j - 1) * N + i] + a);
                    if (i > 0 && j > 0) v = Mathf.Min(v, d[(j - 1) * N + i - 1] + b);
                    if (i < N - 1 && j > 0) v = Mathf.Min(v, d[(j - 1) * N + i + 1] + b);
                    d[j * N + i] = v;
                }
            for (int j = N - 1; j >= 0; j--)
                for (int i = N - 1; i >= 0; i--)
                {
                    float v = d[j * N + i];
                    if (i < N - 1) v = Mathf.Min(v, d[j * N + i + 1] + a);
                    if (j < N - 1) v = Mathf.Min(v, d[(j + 1) * N + i] + a);
                    if (i < N - 1 && j < N - 1) v = Mathf.Min(v, d[(j + 1) * N + i + 1] + b);
                    if (i > 0 && j < N - 1) v = Mathf.Min(v, d[(j + 1) * N + i - 1] + b);
                    d[j * N + i] = v;
                }
            var tex = new Texture2D(N, N, TextureFormat.R8, false, true) { name = "Shore Distance", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[N * N];
            int near = 0;
            for (int k = 0; k < px.Length; k++)
            {
                // land texels read as half a cell out to sea so the surf hugs the actual edge after filtering
                float m = d[k] <= 0f ? 0f : d[k] - cell * 0.5f;
                if (d[k] > 0f && d[k] < 15f + cell) near++;
                px[k] = new Color32((byte)Mathf.RoundToInt(Mathf.Clamp01(m / ShoreMax) * 255f), 0, 0, 255);
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            ShoreTex = tex;
            ShoreTexels = near;
            Shader.SetGlobalTexture("_PcShoreTex", tex);
            Shader.SetGlobalVector("_PcShoreRect", new Vector4(x0, x0, 1f / size, ShoreMax));
        }

        /// <summary>The player has gone into water too deep to stand in (and can't swim yet).</summary>
        public static bool TooDeep(Vector3 feet) => feet.y < -1.6f && !PlayerCanSwim && !CanWade(feet);
    }
}
