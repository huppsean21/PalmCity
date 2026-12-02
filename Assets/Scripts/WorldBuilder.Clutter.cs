using UnityEngine;

namespace PalmCity
{
    /// <summary>Street furniture and lived-in mess for the outer districts: hydrants, benches, bins, newspaper
    /// boxes, bus stops, parking signs, wooden power poles with sagging wires, and dumpsters and trash in the back lots.</summary>
    public static partial class WorldBuilder
    {
        public static int ClutterPlaced { get; private set; }
        static readonly Color PoleC = new Color(0.36f, 0.27f, 0.19f), BinC = new Color(0.20f, 0.26f, 0.22f);
        static readonly Color[] NewsC = { new Color(0.12f, 0.30f, 0.62f), new Color(0.72f, 0.12f, 0.10f), new Color(0.86f, 0.74f, 0.14f), new Color(0.15f, 0.45f, 0.25f) };

        /// <summary>Furniture on a block's sidewalk ring, 2.3 m in from the kerb: clear of the palms (1.3 m) and of
        /// the line people walk (4.5 m). Bus stops on every third block; power poles along the north kerb.</summary>
        static void KerbClutter(Rect r, float curb, int hash, bool powerLines, bool busStops)
        {
            Transform root = new GameObject("Kerb Clutter").transform;
            root.SetParent(R, false);
            float zs = r.yMin + 2.3f, zn = r.yMax - 2.3f;
            float span = r.width - 20f;
            if (span < 10f) return;
            // hydrant, a bin and a newspaper box on the south side; a bench and a bin on the north
            StreetLife.Hydrant(root, new Vector3(r.xMin + 10f + span * ((hash & 255) / 255f), curb, zs), (hash >> 8) % 4 == 0 ? new Color(0.85f, 0.70f, 0.12f) : new Color(0.75f, 0.10f, 0.08f));
            Bin(root, new Vector3(r.xMin + 12f + span * 0.33f, curb, zs));
            Bin(root, new Vector3(r.xMax - 12f - span * 0.25f, curb, zn));
            if ((hash >> 10) % 3 != 0)
                NewsBox(root, new Vector3(r.xMin + 13.5f + span * 0.33f, curb, zs), NewsC[(hash >> 12) % NewsC.Length]);
            StreetLife.Bench(root, new Vector3(r.center.x + 6f, curb, zn - 0.2f), 180f);
            StreetLife.SignPost(root, new Vector3(r.xMin + 8f, curb, r.yMin + 1.6f), Color.white, new Color(0.75f, 0.1f, 0.08f), 180f);
            StreetLife.SignPost(root, new Vector3(r.xMax - 8f, curb, r.yMax - 1.6f), new Color(0.05f, 0.05f, 0.05f), Color.white, 0f);
            ClutterPlaced += 7;
            // lived-in mess: litter along both sidewalk lines, bags beside the bins
            StreetGrit.Along(root, new Vector3(r.xMin + 4f, curb, zs), new Vector3(r.xMax - 4f, curb, zs), hash * 31 + 7, 34);
            StreetGrit.Along(root, new Vector3(r.xMin + 4f, curb, zn), new Vector3(r.xMax - 4f, curb, zn), hash * 17 + 3, 26);
            if ((hash >> 5) % 3 != 0) StreetGrit.BagPile(root, new Vector3(r.xMin + 12f + span * 0.33f, curb, zs + 0.2f), hash + 11);
            if (busStops && (hash >> 14) % 3 == 0)
                BusStop(root, new Vector3(r.center.x - 10f, curb, r.yMin + 2.6f));
            if (powerLines)
            {
                Vector3 prev = Vector3.zero;
                bool first = true;
                for (float x = r.xMin + 3f; x <= r.xMax - 3f; x += Mathf.Max(18f, (r.width - 6f) / Mathf.Max(1, Mathf.RoundToInt((r.width - 6f) / 30f))))
                {
                    Vector3 top = new Vector3(x, curb + 8.6f, r.yMax - 0.8f);
                    GameObject pw = Prims.Make(PrimitiveType.Cylinder, "Power Pole", root, new Vector3(x, curb + 4.4f, r.yMax - 0.8f), new Vector3(0.24f, 4.4f, 0.24f), PoleC, true, Surface.Bark);
                    if ((hash + (int)x) % 3 != 0)
                    {
                        // flyers on the pole's street side, in a scale-free holder (the pole is scaled, so they hang off root)
                        Transform fh = new GameObject("Pole Flyers").transform; fh.SetParent(root, false);
                        fh.localPosition = new Vector3(x, curb, r.yMax - 0.8f); fh.localRotation = Quaternion.Euler(0f, 180f, 0f);
                        StreetGrit.PoleFlyers(fh, 0.12f, hash + (int)x * 5);
                    }
                    Prims.Box("Cross Arm", root, top, new Vector3(0.12f, 0.12f, 1.9f), PoleC, false, Surface.Bark);
                    if (!first)
                        for (int w = -1; w <= 1; w += 2)
                            StreetLife.Wire(root, prev + new Vector3(0f, 0.08f, w * 0.8f), top + new Vector3(0f, 0.08f, w * 0.8f), 0.6f);
                    prev = top; first = false;
                    ClutterPlaced++;
                }
            }
        }

        static void Bin(Transform root, Vector3 at)
        {
            Prims.Make(PrimitiveType.Cylinder, "Trash Can", root, at + Vector3.up * 0.45f, new Vector3(0.55f, 0.45f, 0.55f), BinC, false, Surface.Paint);
            Prims.Make(PrimitiveType.Cylinder, "Trash Can Lid", root, at + Vector3.up * 0.92f, new Vector3(0.6f, 0.03f, 0.6f), new Color(0.1f, 0.1f, 0.1f), false, Surface.Paint);
        }

        static void NewsBox(Transform root, Vector3 at, Color c)
        {
            Prims.Box("News Box", root, at + Vector3.up * 0.55f, new Vector3(0.5f, 0.75f, 0.45f), c, false, Surface.Paint);
            Prims.Box("News Box Window", root, at + new Vector3(0f, 0.72f, -0.231f), new Vector3(0.36f, 0.26f, 0.01f), new Color(0.75f, 0.78f, 0.80f), false, Surface.Glass);
            Prims.Box("News Box Legs", root, at + Vector3.up * 0.09f, new Vector3(0.4f, 0.18f, 0.35f), new Color(0.12f, 0.12f, 0.12f), false);
        }

        /// <summary>A bus shelter: posts, a roof, a back panel carrying an ad, and a bench, facing the road.</summary>
        static void BusStop(Transform root, Vector3 at)
        {
            Color steel = new Color(0.55f, 0.57f, 0.60f);
            for (int s = -1; s <= 1; s += 2)
                Prims.Box("Shelter Post", root, at + new Vector3(s * 1.7f, 1.2f, 0.5f), new Vector3(0.08f, 2.4f, 0.08f), steel, false, Surface.Paint);
            Prims.Box("Shelter Roof", root, at + new Vector3(0f, 2.45f, 0.1f), new Vector3(3.8f, 0.08f, 1.5f), steel, false, Surface.Paint);
            Prims.Box("Shelter Back", root, at + new Vector3(0f, 1.3f, 0.75f), new Vector3(3.4f, 1.9f, 0.05f), new Color(0.62f, 0.70f, 0.74f), false, Surface.Glass);
            Prims.Box("Shelter Ad", root, at + new Vector3(1.0f, 1.3f, 0.72f), new Vector3(1.2f, 1.6f, 0.02f), NewsC[(int)(Mathf.Abs(at.x) % NewsC.Length)], false);
            StreetLife.Bench(root, at + new Vector3(-0.6f, 0f, 0.35f), 180f);
            Prims.Box("Bus Stop Sign", root, at + new Vector3(-2.2f, 2.4f, -0.2f), new Vector3(0.05f, 0.5f, 0.5f), new Color(0.15f, 0.35f, 0.70f), false, Surface.Paint);
            Prims.Make(PrimitiveType.Cylinder, "Bus Stop Pole", root, at + new Vector3(-2.2f, 1.2f, -0.2f), new Vector3(0.06f, 1.2f, 0.06f), steel, false);
            ClutterPlaced += 6;
        }

        /// <summary>A dumpster with trash bags around it (and a stray tyre), for back lots and alleys.</summary>
        static void Dumpster(Vector3 at, int hash)
        {
            Color bin = hash % 2 == 0 ? new Color(0.14f, 0.24f, 0.17f) : new Color(0.18f, 0.22f, 0.30f);
            Box("Dumpster", at + Vector3.up * 0.6f, new Vector3(1.9f, 1.2f, 1.1f), bin, true, Surface.Paint);
            Box("Dumpster Lid", at + Vector3.up * 1.23f, new Vector3(1.96f, 0.06f, 1.16f), new Color(0.08f, 0.08f, 0.08f), false, Surface.Paint);
            int bags = 2 + hash % 4;
            for (int i = 0; i < bags; i++)
            {
                float s = 0.45f + 0.06f * ((hash >> i) % 4);
                Prims.Make(PrimitiveType.Sphere, "Trash Bag", R, at + new Vector3(-1.2f + i * 0.5f, s * 0.4f, 0.9f + 0.2f * (i % 2)), new Vector3(s, s * 0.8f, s), new Color(0.05f, 0.05f, 0.06f), false, Surface.Rubber);
            }
            if (hash % 3 == 0)
                Prims.Make(PrimitiveType.Cylinder, "Old Tyre", R, at + new Vector3(1.4f, 0.12f, 0.8f), new Vector3(0.7f, 0.12f, 0.7f), new Color(0.06f, 0.06f, 0.06f), false, Surface.Rubber);
            ClutterPlaced += 2 + bags;
        }
    }
}
