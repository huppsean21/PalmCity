using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// The lived-in mess of a 90s LA sidewalk: crumpled paper, newspaper pages, cups, bottles, plastic bags blown against the kerb,
    /// bags piled beside bins, and flyers stapled to utility poles. All procedural, no colliders (the world Merge folds them into one
    /// mesh per material per square), placed from a seed so every run is the same.
    /// </summary>
    public static class StreetGrit
    {
        public static int Placed { get; private set; }
        public static int Flyers { get; private set; }
        public static int BagPiles { get; private set; }

        static readonly Color[] Paper = { new Color(0.72f, 0.70f, 0.64f), new Color(0.60f, 0.58f, 0.53f), new Color(0.78f, 0.76f, 0.70f), new Color(0.55f, 0.52f, 0.46f) };
        static readonly Color[] Flyer = { new Color(0.85f, 0.78f, 0.25f), new Color(0.80f, 0.30f, 0.25f), new Color(0.35f, 0.55f, 0.80f), new Color(0.88f, 0.86f, 0.80f), new Color(0.30f, 0.62f, 0.40f) };

        /// <summary>Litter strewn along a sidewalk line a to b (pavement top at a.y), up to 1.4 m either side of it, denser near the line's ends (corners).</summary>
        public static void Along(Transform root, Vector3 a, Vector3 b, int seed, int count)
        {
            var rng = new System.Random(seed);
            Transform t = new GameObject("Street Grit").transform;
            t.SetParent(root, false);
            Vector3 dir = b - a; float len = dir.magnitude; if (len < 1f) return;
            dir /= len; Vector3 side = new Vector3(-dir.z, 0f, dir.x);
            for (int i = 0; i < count; i++)
            {
                float u = (float)rng.NextDouble(); if (rng.NextDouble() < 0.4) u = u < 0.5f ? u * u : 1f - (1f - u) * (1f - u);   // pile up at the corners
                Vector3 p = a + dir * (u * len) + side * ((float)rng.NextDouble() * 2.8f - 1.4f);
                float yaw = (float)rng.NextDouble() * 360f;
                int kind = rng.Next(100);
                if (kind < 34)        // crumpled paper / wrapper
                    Piece(PrimitiveType.Cube, "Litter Paper", t, p + Vector3.up * 0.04f, new Vector3(0.10f + 0.05f * (float)rng.NextDouble(), 0.07f, 0.09f + 0.05f * (float)rng.NextDouble()),
                        Paper[rng.Next(Paper.Length)], yaw, 25f * (float)rng.NextDouble(), 25f * (float)rng.NextDouble());
                else if (kind < 56)   // a flat newspaper page
                    Piece(PrimitiveType.Cube, "Litter Newspaper", t, p + Vector3.up * 0.006f, new Vector3(0.36f, 0.008f, 0.26f), Paper[rng.Next(Paper.Length)] * 1.05f, yaw, 0f, 0f);
                else if (kind < 70)   // cup
                    Piece(PrimitiveType.Cylinder, "Litter Cup", t, p + Vector3.up * 0.06f, new Vector3(0.075f, 0.06f, 0.075f),
                        rng.NextDouble() < 0.5 ? new Color(0.80f, 0.15f, 0.12f) : new Color(0.88f, 0.86f, 0.80f), yaw, rng.NextDouble() < 0.5 ? 90f : 0f, 0f);
                else if (kind < 82)   // bottle on its side
                    Piece(PrimitiveType.Cylinder, "Litter Bottle", t, p + Vector3.up * 0.04f, new Vector3(0.07f, 0.11f, 0.07f),
                        rng.NextDouble() < 0.5 ? new Color(0.35f, 0.22f, 0.10f) : new Color(0.22f, 0.40f, 0.22f), yaw, 90f, 0f);
                else if (kind < 94)   // plastic bag, flattened and half full of air
                    Piece(PrimitiveType.Cube, "Litter Bag", t, p + Vector3.up * 0.03f, new Vector3(0.34f, 0.05f, 0.26f),
                        rng.NextDouble() < 0.6 ? new Color(0.78f, 0.78f, 0.76f) : new Color(0.10f, 0.10f, 0.11f), yaw, 6f * (float)rng.NextDouble(), 6f * (float)rng.NextDouble());
                else                  // a dark stain of spilled something
                    Piece(PrimitiveType.Cylinder, "Litter Spill", t, p + Vector3.up * 0.004f, new Vector3(0.45f + 0.4f * (float)rng.NextDouble(), 0.002f, 0.35f + 0.3f * (float)rng.NextDouble()),
                        new Color(0.16f, 0.14f, 0.12f), yaw, 0f, 0f);
            }
        }

        static void Piece(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Color col, float yaw, float pitch, float roll)
        {
            GameObject g = Prims.Make(type, name, parent, pos, scale, col, false, Surface.Plain);
            g.transform.localRotation = Quaternion.Euler(pitch, yaw, roll);
            Placed++;
        }

        /// <summary>Two or three black bin bags slumped against a bin, one split open with paper spilling out.</summary>
        public static void BagPile(Transform root, Vector3 at, int seed)
        {
            var rng = new System.Random(seed);
            int n = 2 + rng.Next(2);
            for (int i = 0; i < n; i++)
            {
                Vector3 p = at + new Vector3((float)rng.NextDouble() * 0.9f - 0.45f, 0f, 0.55f + (float)rng.NextDouble() * 0.5f) ;
                Piece(PrimitiveType.Sphere, "Bin Bag", root, p + Vector3.up * 0.20f, new Vector3(0.52f, 0.40f, 0.48f), rng.NextDouble() < 0.8 ? new Color(0.07f, 0.07f, 0.08f) : new Color(0.10f, 0.12f, 0.20f), (float)rng.NextDouble() * 360f, 0f, 0f);
                Piece(PrimitiveType.Sphere, "Bin Bag Knot", root, p + Vector3.up * 0.42f, new Vector3(0.12f, 0.1f, 0.12f), new Color(0.07f, 0.07f, 0.08f), 0f, 0f, 0f);
            }
            for (int i = 0; i < 4; i++)
                Piece(PrimitiveType.Cube, "Spilled Paper", root, at + new Vector3((float)rng.NextDouble() * 1.4f - 0.7f, 0.05f, 0.3f + (float)rng.NextDouble() * 0.9f), new Vector3(0.12f, 0.06f, 0.1f), Paper[rng.Next(Paper.Length)], (float)rng.NextDouble() * 360f, 20f, 15f);
            BagPiles++;
        }

        /// <summary>A flyer or gig poster stapled to a pole (pole local space: 1.3 to 1.9 m up, facing -z, the street side).</summary>
        public static void PoleFlyers(Transform pole, float radius, int seed)
        {
            var rng = new System.Random(seed);
            int n = 1 + rng.Next(3);
            for (int i = 0; i < n; i++)
            {
                float y = 1.3f + 0.6f * (float)rng.NextDouble() + i * 0.05f;
                float ang = ((float)rng.NextDouble() - 0.5f) * 1.8f;   // around the street-facing side
                Vector3 p = new Vector3(Mathf.Sin(ang) * (radius + 0.004f), y, -Mathf.Cos(ang) * (radius + 0.004f));
                GameObject f = Prims.Box("Pole Flyer", pole, p, new Vector3(0.20f + 0.06f * (float)rng.NextDouble(), 0.27f + 0.06f * (float)rng.NextDouble(), 0.006f), Flyer[rng.Next(Flyer.Length)] * (0.7f + 0.3f * (float)rng.NextDouble()), false, Surface.Plain);
                f.transform.localRotation = Quaternion.Euler(0f, ang * Mathf.Rad2Deg, 8f * ((float)rng.NextDouble() - 0.5f));
                Flyers++;
                Placed++;
            }
        }
    }
}
