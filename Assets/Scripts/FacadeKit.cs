using System.Collections.Generic;
using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// Relief and wear on the flat box facades of mid-rises and offices, as on the 90s blocks in the benchmark video:
    /// a dirty plinth at the base, string-course ledges every few floors, window AC units hanging off the street faces,
    /// a drainpipe down one corner and now and then a big painted wall ad on a blank side. Everything is decided from
    /// the building's hash (never the shared random numbers), so the city layout is unchanged. The parts use their own
    /// material copies, so a check can hide exactly these parts and see how much they change the picture.
    /// </summary>
    public static class FacadeKit
    {
        public const float Floor = 3.2f;
        public static int Dressed { get; private set; }
        public static int Ledges { get; private set; }
        public static int AcUnits { get; private set; }
        public static int WallAds { get; private set; }
        public static int Pipes { get; private set; }
        /// <summary>Every material the facade parts use (copies, shared with nothing else).</summary>
        public static readonly HashSet<Material> Materials = new HashSet<Material>();
        static readonly Dictionary<(int, int, int, Surface), Material> s_mats = new Dictionary<(int, int, int, Surface), Material>();

        static readonly string[] WallAdSigns = { "Sign_Burger", "Sign_Pizza", "Sign_Chicken2", "Sign_Gym", "Sign_Clothes", "Sign_Hotel1", "Sign_Barber", "Posters" };

        public static void ResetCounts() { Dressed = Ledges = AcUnits = WallAds = Pipes = 0; }

        static Material Own(Color c, Surface s)
        {
            var key = (Mathf.RoundToInt(c.r * 16f), Mathf.RoundToInt(c.g * 16f), Mathf.RoundToInt(c.b * 16f), s);
            if (s_mats.TryGetValue(key, out Material m) && m != null) return m;
            Color q = new Color(key.Item1 / 16f, key.Item2 / 16f, key.Item3 / 16f, 1f);
            m = new Material(Prims.Mat(q, s)) { name = $"Facade Detail {s} {key.Item1},{key.Item2},{key.Item3}" };
            m.enableInstancing = true;
            s_mats[key] = m;
            Materials.Add(m);
            return m;
        }

        static GameObject Part(string name, Transform parent, Vector3 pos, Vector3 size, Color col, Surface s, float tx = 1f, float ty = 1f)
        {
            GameObject go = Prims.Box(name, parent, pos, size, col, false, s, tx, ty);
            go.GetComponent<Renderer>().sharedMaterial = Own(col, s);
            go.isStatic = true;
            return go;
        }

        static uint H(int hash, int salt) => HouseStyle.Hash(hash, salt, 9191);

        /// <summary>Dresses one box building: basePos is the centre of its footprint at the bottom of the dressed part
        /// (local to parent), bodyH its height. plinth=false where shopfronts sit at street level. streetFace is the
        /// outward normal of the main street face (local, axis-aligned).</summary>
        public static void Dress(Transform parent, Vector3 basePos, float w, float d, float bodyH, Color col, Surface skin, int hash,
            Vector3 streetFace, bool plinth = true, float firstFloor = 0f)
        {
            if (bodyH < 3.5f || w < 5f || d < 5f) return;
            hash &= 0x7fffffff;
            bool glass = skin == Surface.FacadeGlass;
            Dressed++;

            Color dark = col * 0.52f; dark.a = 1f;
            if (plinth)
                Part("Facade Plinth", parent, basePos + Vector3.up * 0.8f, new Vector3(w + 0.24f, 1.6f, d + 0.24f), dark, Surface.Concrete, (w + d) / 4f, 0.4f);

            if (!glass)
            {
                // string courses: every 1-3 floors, in a paler or darker shade of the wall
                int every = 1 + (int)(H(hash, 1) % 3u);
                float shade = (H(hash, 2) % 2u) == 0 ? 0.72f : 1.18f;
                Color ledge = new Color(Mathf.Clamp01(col.r * shade), Mathf.Clamp01(col.g * shade), Mathf.Clamp01(col.b * shade), 1f);
                int n = 0;
                for (float y = firstFloor + Floor * every; y < bodyH - 1.2f && n < 9; y += Floor * every, n++)
                    Part("Facade Ledge", parent, basePos + Vector3.up * (y - 0.17f), new Vector3(w + 0.55f, 0.34f, d + 0.55f), ledge, Surface.Concrete, (w + d) / 4f, 0.2f);
                Ledges += n;

                // window AC units on the street face and one side: about one window in eight, never on the ground floor
                Color metal = new Color(0.74f, 0.72f, 0.66f);
                Vector3 side = (H(hash, 3) % 2u) == 0 ? Vector3.right : Vector3.left;
                int placed = 0;
                foreach (Vector3 o in new[] { streetFace, side })
                {
                    bool alongX = Mathf.Abs(o.z) > 0.5f;
                    float span = alongX ? w : d, half = alongX ? d * 0.5f : w * 0.5f;
                    Vector3 axis = alongX ? Vector3.right : Vector3.forward;
                    int cols = Mathf.Max(1, Mathf.RoundToInt(span / 3.4f));
                    int floors = Mathf.FloorToInt((bodyH - firstFloor) / Floor);
                    for (int f = 1; f < floors && placed < 14; f++)
                        for (int c = 0; c < cols && placed < 14; c++)
                        {
                            if (H(hash, 100 + f * 37 + c * 11 + (alongX ? 0 : 5000)) % 5u != 0u) continue;
                            float x = ((c + 0.5f) / cols - 0.5f) * span;
                            Vector3 p = basePos + axis * x + o * (half + 0.33f) + Vector3.up * (firstFloor + f * Floor + 0.55f);
                            Vector3 size = alongX ? new Vector3(0.9f, 0.6f, 0.66f) : new Vector3(0.66f, 0.6f, 0.9f);
                            Part("Window AC", parent, p, size, metal, Surface.Paint);
                            placed++;
                        }
                }
                AcUnits += placed;

                // a drainpipe down one corner
                float sx = (H(hash, 4) % 2u) == 0 ? 1f : -1f;
                Part("Drainpipe", parent, basePos + new Vector3(sx * (w * 0.5f + 0.1f), bodyH * 0.5f, streetFace.z * (d * 0.5f - 0.35f) + streetFace.x * 0f),
                    new Vector3(0.16f, bodyH, 0.16f), new Color(0.32f, 0.31f, 0.29f), Surface.Paint);
                Pipes++;

                // a painted wall ad on a blank side wall, high up, on about one building in four
                if (bodyH >= 9f && (H(hash, 5) % 4u) == 0u)
                {
                    bool sideAlongX = Mathf.Abs(side.z) > 0.5f;
                    float span = sideAlongX ? w : d, half = sideAlongX ? d * 0.5f : w * 0.5f;
                    float aw = Mathf.Min(span * 0.62f, 9f), ah = aw * 0.42f;
                    if (aw >= 4f)
                    {
                        string sign = WallAdSigns[(int)(H(hash, 6) % (uint)WallAdSigns.Length)];
                        Vector3 at = basePos + side * (half + 0.06f) + Vector3.up * Mathf.Min(bodyH - ah * 0.5f - 1f, firstFloor + bodyH * 0.6f);
                        Grit.Picture(parent, "Wall Ad", Grit.SignMaterial(sign, false), at, aw, ah, side);
                        WallAds++;
                    }
                }
            }
        }
    }
}
