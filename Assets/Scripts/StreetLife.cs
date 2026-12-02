using System.Collections.Generic;
using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// Street-level life: the strip of shops round the spawn park (so the barber, clothes shop and gun store sit in
    /// a row of real storefronts instead of alone on the grass), and the downtown clutter of pay phones, hydrants,
    /// signs, wooden utility poles with sagging overhead wires, trash and posters.
    /// Everything uses its own hashes, never the shared city random numbers, so the layout doesn't change.
    /// </summary>
    public static class StreetLife
    {
        public static int StripUnits { get; private set; }
        public static int StripProps { get; private set; }
        public static int PhoneBooths { get; private set; }
        public static int WireSpans { get; private set; }
        public static int Clutter { get; private set; }

        /// <summary>Park-local ground the shop strips cover (x min, x max, z min, z max): trees and grass stay off it.</summary>
        public static readonly float[,] StripArea =
        {
            { -28.6f, 28.6f, 16.4f, 25.4f }, { -28.6f, 15.2f, -25.4f, -16.4f },
        };

        public static void Reset()
        {
            StripUnits = StripProps = PhoneBooths = WireSpans = Clutter = 0;
        }

        static uint Hash(int a, int b, int c)
        {
            uint h = (uint)(a * 374761393 + b * 668265263 + c * 2246822519u);
            h = (h ^ (h >> 13)) * 1274126177u;
            return h ^ (h >> 16);
        }

        static float H01(uint h, int shift) => ((h >> shift) & 1023u) / 1023f;

        static readonly Color[] StripWalls =
        {
            new Color(0.80f, 0.72f, 0.58f), new Color(0.60f, 0.64f, 0.58f), new Color(0.74f, 0.55f, 0.45f), new Color(0.84f, 0.82f, 0.76f),
            new Color(0.55f, 0.58f, 0.63f), new Color(0.77f, 0.65f, 0.44f), new Color(0.66f, 0.52f, 0.50f), new Color(0.50f, 0.45f, 0.40f),
            new Color(0.70f, 0.70f, 0.66f), new Color(0.58f, 0.50f, 0.38f),
        };
        static readonly Color[] StripBrick = { new Color(0.78f, 0.62f, 0.55f), new Color(0.66f, 0.56f, 0.52f), new Color(0.86f, 0.80f, 0.72f) };
        static readonly Color Pavement = new Color(0.74f, 0.72f, 0.68f);
        static readonly Color Iron = new Color(0.13f, 0.13f, 0.14f);

        // ------------------------------------------------------------------ shop strips round the spawn park

        /// <summary>
        /// Rows of one- and two-storey shops along the north and south edges of the spawn park, in the gaps either
        /// side of the Lifestyle huts (which stay exactly where they are, with their triggers).
        /// </summary>
        public static void BuildParkStrips(Transform block, float curb)
        {
            // north row faces -z with its front at z = 20; the south row is the same layout turned round
            float[][] north = { new[] { -28.5f, -19.8f }, new[] { -12.2f, -3.4f }, new[] { 3.4f, 12.2f }, new[] { 19.8f, 28.5f } };
            float[][] south = { new[] { 19.8f, 28.5f }, new[] { 3.4f, 12.2f }, new[] { -14.8f, -3.4f } };   // in the turned row's own x
            for (int r = 0; r < 2; r++)
            {
                Transform row = new GameObject(r == 0 ? "Shop Strip North" : "Shop Strip South").transform;
                row.SetParent(block, false);
                row.localPosition = new Vector3(0f, curb, 0f);
                row.localRotation = Quaternion.Euler(0f, r == 0 ? 0f : 180f, 0f);
                float[][] segs = r == 0 ? north : south;
                for (int s = 0; s < segs.Length; s++)
                    Segment(row, segs[s][0], segs[s][1], r * 10 + s);

                // pavement along the whole front of the row, huts included
                float x0 = r == 0 ? -28.5f : -14.8f, x1 = 28.5f;
                Prims.Box("Shop Pavement", row, new Vector3((x0 + x1) * 0.5f, 0.025f, 18.3f), new Vector3(x1 - x0, 0.05f, 3.4f), Pavement, false, Surface.Concrete, (x1 - x0) / 3f, 1.2f);
                Prims.Box("Kerb Stone", row, new Vector3((x0 + x1) * 0.5f, 0.06f, 16.62f), new Vector3(x1 - x0, 0.12f, 0.25f), Pavement * 0.9f, false, Surface.Concrete, (x1 - x0) / 2f, 0.2f);
            }
        }

        static void Segment(Transform row, float a, float b, int seg)
        {
            // split the run into shop units 4-7 m wide
            var cuts = new List<float> { a };
            float x = a;
            int n = 0;
            while (b - x > 9f)
            {
                x += 4.2f + 2.8f * H01(Hash(seg, n, 17), 3);
                cuts.Add(x);
                n++;
            }
            if (b - x > 6.2f) cuts.Add((x + b) * 0.5f);
            cuts.Add(b);

            for (int i = 0; i + 1 < cuts.Count; i++)
                Unit(row, cuts[i], cuts[i + 1], Hash(seg, i, 91), seg * 16 + i);

            // pavement clutter in front of this run
            Furniture(row, a, b, Hash(seg, 7, 33));
        }

        static void Unit(Transform row, float x0, float x1, uint h, int id)
        {
            float w = x1 - x0, cx = (x0 + x1) * 0.5f;
            const float front = 20f, depth = 5f, cz = front + depth * 0.5f, shopH = 4.4f;
            bool twoStorey = H01(h, 2) < 0.45f;
            float height = twoStorey ? 7.4f + 0.8f * H01(h, 12) : 4.6f + 0.9f * H01(h, 12);
            Color wall = StripWalls[(int)(h % (uint)StripWalls.Length)];
            Color dark = wall * 0.72f; dark.a = 1f;

            // the shop floor sits back 0.5 m behind its pilasters and fascia, so the front has depth and shadow
            const float recess = 0.5f;
            float glassZ = front + recess - 0.03f;
            Prims.Box("Strip Unit", row, new Vector3(cx, shopH * 0.5f, cz + recess * 0.5f), new Vector3(w - 0.02f, shopH, depth - recess), wall, true, Surface.Stucco, w / 2.5f, 1.5f);
            if (twoStorey)
            {
                bool brick = H01(h, 22) < 0.4f;
                Surface skin = brick ? Surface.FacadeBrick : Surface.Facade;
                Color upperColor = brick ? StripBrick[(int)((h >> 5) % (uint)StripBrick.Length)] : wall;
                float upH = height - shopH;
                GameObject upper = Prims.Box("Strip Upper Floor", row, new Vector3(cx, shopH + upH * 0.5f, cz), new Vector3(w - 0.02f, upH, depth), upperColor, true, skin,
                    Mathf.Max(1f, Mathf.Round(w / 3.4f)) / Prims.FacadeWindows, Mathf.Max(1f, Mathf.Round(upH / 3.2f)) / Prims.FacadeWindows);
                CityBuilder.StyleFacade(upper, (int)(h >> 3), CityBuilder.OfficeGlow);
            }
            // parapet cap and cornice, at a different height on every unit so the roofline steps
            Prims.Box("Strip Parapet", row, new Vector3(cx, height + 0.3f, cz), new Vector3(w + 0.06f, 0.6f, depth + 0.1f), dark, false, Surface.Concrete, w / 3f, 0.3f);
            Prims.Box("Strip Ledge", row, new Vector3(cx, shopH + 0.1f, front - 0.08f), new Vector3(w, 0.2f, 0.2f), dark, false, Surface.Concrete, w / 3f, 0.2f);

            // pilasters at each end of the shop front
            for (int side = -1; side <= 1; side += 2)
                Prims.Box("Pilaster", row, new Vector3(cx + side * (w * 0.5f - 0.2f), shopH * 0.5f, front + recess * 0.5f - 0.03f), new Vector3(0.4f, shopH, recess + 0.06f), dark, true, Surface.Stucco, 0.3f, 1.5f);
            Prims.Box("Fascia", row, new Vector3(cx, 3.82f, front + recess * 0.5f - 0.02f), new Vector3(w - 0.02f, 1.16f, recess + 0.04f), new Color(dark.r * 0.85f, dark.g * 0.85f, dark.b * 0.85f), false, Surface.Stucco, w / 2.5f, 0.5f);

            int glow = (int)((h >> 9) % (uint)CityBuilder.ShopGlow.Length);
            bool closed = glow == CityBuilder.ShopGlow.Length - 1;
            float glassW = w - 0.8f;
            if (!closed)
            {
                GameObject glass = Prims.Box("Strip Shop Front", row, new Vector3(cx, 1.62f, glassZ), new Vector3(glassW, 3.0f, 0.06f), Color.white, false, Surface.Storefront,
                    Mathf.Max(1f, Mathf.Round(glassW / 4.2f)), 1f);
                CityBuilder.StyleFacade(glass, (int)(h >> 9) * 7, CityBuilder.ShopGlow, false);
                NightLights.AddSpill(row, new Vector3(cx, 0f, front - 2.1f), w, 4.2f, Vector3.back, CityBuilder.ShopGlow[glow]);
            }
            else
            {
                // a closed shop behind a roll-down shutter, plastered with posters
                Prims.Box("Shutter", row, new Vector3(cx, 1.62f, glassZ), new Vector3(glassW, 3.0f, 0.06f), new Color(0.46f, 0.46f, 0.44f), false, Surface.Concrete, glassW / 1.5f, 2f);
                for (int i = 0; i < 6; i++)
                    Prims.Box("Shutter Slat", row, new Vector3(cx, 0.4f + i * 0.5f, glassZ - 0.05f), new Vector3(glassW, 0.04f, 0.03f), new Color(0.32f, 0.32f, 0.31f), false);
                Material posters = Grit.SignMaterial("Posters", false);
                Grit.Picture(row, "Poster", posters, new Vector3(cx - glassW * 0.2f, 1.5f, front - 0.1f), 0.8f, 1.2f, Vector3.back, (int)(h % 8u), 4, 2);
                Grit.Picture(row, "Poster", posters, new Vector3(cx + glassW * 0.15f, 1.35f, front - 0.105f), 0.8f, 1.2f, Vector3.back, (int)((h >> 4) % 8u), 4, 2);
                StripProps += 2;
            }

            // sign above the window, and an awning on some
            if (!closed)
            {
                // window frame: kick plate, transom bar and mullions in front of the glass
                Color frame = new Color(0.16f, 0.16f, 0.17f);
                Prims.Box("Kick Plate", row, new Vector3(cx, 0.25f, glassZ - 0.04f), new Vector3(glassW, 0.5f, 0.05f), frame, false, Surface.Paint);
                Prims.Box("Transom", row, new Vector3(cx, 2.55f, glassZ - 0.04f), new Vector3(glassW, 0.07f, 0.05f), frame, false, Surface.Paint);
                int panes = Mathf.Max(2, Mathf.RoundToInt(glassW / 1.6f));
                for (int i = 1; i < panes; i++)
                    Prims.Box("Mullion", row, new Vector3(x0 + 0.4f + glassW * i / panes, 1.62f, glassZ - 0.04f), new Vector3(0.07f, 3.0f, 0.05f), frame, false, Surface.Paint);
                StripProps += 2 + panes;
            }

            float signW = Mathf.Min(glassW, 4.4f);
            Grit.ShopSign(row, new Vector3(cx, 3.84f, front - 0.05f), signW, Vector3.back, (int)((h >> 14) % (uint)Grit.ShopSignCount));
            if (!closed && H01(h, 18) < 0.6f)
            {
                Color awning = CityBuilder.Awnings[(int)((h >> 7) % (uint)CityBuilder.Awnings.Length)];
                GameObject aw = Prims.Box("Strip Awning", row, new Vector3(cx, 3.0f, front - 0.75f), new Vector3(glassW + 0.2f, 0.06f, 1.5f), awning, false, Surface.Awning, glassW / 1.2f, 1f);
                aw.transform.localRotation = Quaternion.Euler(-16f, 0f, 0f);
            }

            // something on the roof of most units
            if (H01(h, 26) < 0.6f)
                Prims.Box("Roof Unit", row, new Vector3(cx + (H01(h, 4) - 0.5f) * (w - 2f), height + 0.9f, cz + 0.8f), new Vector3(1.2f, 0.9f, 0.9f), new Color(0.62f, 0.62f, 0.60f), false, Surface.Paint);
            StripUnits++;
        }

        static void Furniture(Transform row, float a, float b, uint h)
        {
            float mid = (a + b) * 0.5f;
            // a bench and a bin
            float bx = a + 1.5f + (b - a - 3f) * H01(h, 2);
            Bench(row, new Vector3(bx, 0.05f, 17.4f), 180f);
            Prims.Make(PrimitiveType.Cylinder, "Bin", row, new Vector3(bx + 1.4f, 0.5f, 17.4f), new Vector3(0.5f, 0.45f, 0.5f), new Color(0.12f, 0.20f, 0.14f), false, Surface.Paint);
            StripProps += 2;

            // newspaper boxes against the shop front
            Color[] papers = { new Color(0.72f, 0.12f, 0.10f), new Color(0.12f, 0.25f, 0.62f), new Color(0.88f, 0.70f, 0.12f), new Color(0.15f, 0.45f, 0.25f) };
            float nx = a + 1.0f + ((b - a) * 0.5f - 2f) * H01(h, 12);
            int count = 2 + (int)(h % 2u);
            for (int i = 0; i < count; i++)
            {
                Prims.Box("Newspaper Box", row, new Vector3(nx + i * 0.58f, 0.6f, 19.35f), new Vector3(0.5f, 1.1f, 0.45f), papers[(int)((h >> (i * 2)) % 4u)], false, Surface.Paint);
                Prims.Box("Newspaper Window", row, new Vector3(nx + i * 0.58f, 0.85f, 19.12f), new Vector3(0.38f, 0.4f, 0.01f), new Color(0.75f, 0.8f, 0.85f), false, Surface.Glass);
                StripProps++;
            }

            // trash bags piled by a pilaster, and some loose litter
            float tx = (H01(h, 22) < 0.5f ? a + 0.6f : b - 0.6f);
            for (int i = 0; i < 3; i++)
            {
                float s = 0.42f + 0.2f * H01(h, i * 3 + 1);
                Prims.Make(PrimitiveType.Sphere, "Trash Bag", row, new Vector3(tx + (i - 1) * 0.35f, 0.05f + s * 0.38f, 19.4f - (i % 2) * 0.35f),
                    new Vector3(s, s * 0.78f, s), new Color(0.05f, 0.05f, 0.06f), false, Surface.Rubber);
            }
            for (int i = 0; i < 4; i++)
                Prims.Box("Litter", row, new Vector3(a + (b - a) * H01(Hash((int)h, i, 3), 2), 0.055f, 17.0f + 2.4f * H01(Hash((int)h, i, 5), 4)),
                    new Vector3(0.2f, 0.01f, 0.28f), new Color(0.85f, 0.83f, 0.78f), false);
            StripProps += 7;

            // a sandwich board outside one shop, and a pay phone on longer runs
            Transform board = new GameObject("Sandwich Board").transform;
            board.SetParent(row, false);
            board.localPosition = new Vector3(mid + (H01(h, 8) - 0.5f) * 2f, 0.05f, 18.6f);
            for (int s = -1; s <= 1; s += 2)
            {
                GameObject leaf = Prims.Box("Board", board, new Vector3(0f, 0.5f, s * 0.15f), new Vector3(0.6f, 1.0f, 0.03f), new Color(0.12f, 0.12f, 0.12f), false, Surface.Paint);
                leaf.transform.localRotation = Quaternion.Euler(s * 12f, 0f, 0f);
            }
            StripProps++;
            if (b - a > 8f)
                PhoneBooth(row, new Vector3(b - 0.75f, 0.05f, 19.45f), 0f);   // back to the wall, facing the pavement
        }

        internal static void Bench(Transform parent, Vector3 pos, float yaw)
        {
            Transform bench = new GameObject("Bench").transform;
            bench.SetParent(parent, false);
            bench.localPosition = pos;
            bench.localRotation = Quaternion.Euler(0f, yaw, 0f);
            Color wood = new Color(0.42f, 0.30f, 0.20f);
            Prims.Box("Seat", bench, new Vector3(0f, 0.45f, 0f), new Vector3(1.7f, 0.06f, 0.42f), wood, false);
            Prims.Box("Back", bench, new Vector3(0f, 0.75f, -0.2f), new Vector3(1.7f, 0.32f, 0.05f), wood, false);
            for (int s = -1; s <= 1; s += 2)
                Prims.Box("Leg", bench, new Vector3(s * 0.75f, 0.22f, 0f), new Vector3(0.07f, 0.44f, 0.44f), Iron, false);
        }

        // ------------------------------------------------------------------ downtown clutter

        /// <summary>A pay phone on a post with a steel hood, the way they stood on every LA corner.</summary>
        public static void PhoneBooth(Transform parent, Vector3 pos, float yaw)
        {
            Transform booth = new GameObject("Pay Phone").transform;
            booth.SetParent(parent, false);
            booth.localPosition = pos;
            booth.localRotation = Quaternion.Euler(0f, yaw, 0f);
            Color steel = new Color(0.58f, 0.60f, 0.62f), blue = new Color(0.14f, 0.24f, 0.50f);
            Prims.Box("Phone Post", booth, new Vector3(0f, 1.1f, 0.05f), new Vector3(0.12f, 2.2f, 0.12f), steel, false, Surface.Paint);
            Prims.Box("Phone Hood", booth, new Vector3(0f, 1.55f, -0.12f), new Vector3(0.75f, 0.9f, 0.5f), steel, false, Surface.Paint);
            Prims.Box("Phone Hood Inner", booth, new Vector3(0f, 1.5f, -0.2f), new Vector3(0.66f, 0.78f, 0.42f), new Color(0.22f, 0.22f, 0.23f), false);
            Prims.Box("Phone", booth, new Vector3(0f, 1.45f, -0.38f), new Vector3(0.24f, 0.42f, 0.1f), new Color(0.08f, 0.08f, 0.09f), false, Surface.Paint);
            Prims.Box("Phone Sign", booth, new Vector3(0f, 2.12f, -0.12f), new Vector3(0.75f, 0.2f, 0.52f), blue, false, Surface.Paint);
            Prims.Box("Phone Sign Text", booth, new Vector3(0f, 2.12f, -0.39f), new Vector3(0.5f, 0.07f, 0.01f), Color.white, false);
            PhoneBooths++;
        }

        internal static void Hydrant(Transform parent, Vector3 pos, Color body)
        {
            Transform hydrant = new GameObject("Hydrant").transform;
            hydrant.SetParent(parent, false);
            hydrant.localPosition = pos;
            Prims.Make(PrimitiveType.Cylinder, "Body", hydrant, new Vector3(0f, 0.3f, 0f), new Vector3(0.24f, 0.3f, 0.24f), body, false, Surface.Paint);
            Prims.Make(PrimitiveType.Sphere, "Cap", hydrant, new Vector3(0f, 0.62f, 0f), new Vector3(0.26f, 0.2f, 0.26f), body, false, Surface.Paint);
            Prims.Box("Outlet", hydrant, new Vector3(0f, 0.38f, 0f), new Vector3(0.42f, 0.12f, 0.12f), body, false, Surface.Paint);
        }

        internal static void SignPost(Transform parent, Vector3 pos, Color plate, Color mark, float yaw)
        {
            Transform sign = new GameObject("Traffic Sign").transform;
            sign.SetParent(parent, false);
            sign.localPosition = pos;
            sign.localRotation = Quaternion.Euler(0f, yaw, 0f);
            Color steel = new Color(0.55f, 0.57f, 0.60f);
            Prims.Make(PrimitiveType.Cylinder, "Pole", sign, new Vector3(0f, 1.25f, 0f), new Vector3(0.06f, 1.25f, 0.06f), steel, false);
            Prims.Box("Plate", sign, new Vector3(0f, 2.3f, -0.04f), new Vector3(0.5f, 0.62f, 0.02f), plate, false, Surface.Paint);
            Prims.Box("Mark", sign, new Vector3(0f, 2.3f, -0.055f), new Vector3(0.36f, 0.09f, 0.01f), mark, false);
        }

        /// <summary>
        /// Clutter for one city block (block-local, pavement top at y = curb): a pay phone, a second hydrant,
        /// parking signs, and a row of wooden utility poles along the north kerb carrying sagging wires across the roads.
        /// </summary>
        public static void BlockClutter(Transform block, int bx, int bz, int dist, float blockSize, float blockPitch, float curb)
        {
            float e = blockSize * 0.5f;
            uint h = Hash(bx, bz, 5150);
            Transform root = new GameObject("Street Clutter").transform;
            root.SetParent(block, false);

            if (dist <= 2)
            {
                // pay phone near a corner, a second hydrant, parking signs
                PhoneBooth(root, new Vector3(-e + 1.2f, curb, -(e - 6f - 3f * H01(h, 5))), 90f);
                Hydrant(root, new Vector3(e - 1.2f, curb, -e * 0.4f), H01(h, 9) < 0.7f ? new Color(0.75f, 0.10f, 0.08f) : new Color(0.85f, 0.70f, 0.12f));
                SignPost(root, new Vector3(-e + 0.6f, curb, -e * 0.2f), Color.white, new Color(0.75f, 0.1f, 0.08f), 90f);
                SignPost(root, new Vector3(e * 0.3f, curb, e - 0.6f), new Color(0.05f, 0.05f, 0.05f), Color.white, 180f);
                Clutter += 4;
            }

            // litter along both sidewalk lines (block-local, pavement top at curb)
            StreetGrit.Along(root, new Vector3(-e + 4f, curb, -e + 2.2f), new Vector3(e - 4f, curb, -e + 2.2f), (int)h + 1, 30);
            StreetGrit.Along(root, new Vector3(-e + 4f, curb, e - 2.2f), new Vector3(e - 4f, curb, e - 2.2f), (int)h + 2, 24);
            StreetGrit.Along(root, new Vector3(-e + 2.2f, curb, -e + 4f), new Vector3(-e + 2.2f, curb, e - 4f), (int)h + 3, 20);
            if (dist <= 3 && H01(h, 21) < 0.6f) StreetGrit.BagPile(root, new Vector3(e - 6f, curb, -(e - 2.4f)), (int)h + 4);

            // wooden utility poles every 15 m along the north kerb; wires span from pole to pole and across the road to the next block
            Color wood = new Color(0.30f, 0.24f, 0.18f);
            const float poleH = 8.6f;
            float z = e - 0.45f;
            float[] xs = { -26.25f, -11.25f, 3.75f, 18.75f };   // 15 m apart, block to block too
            foreach (float x in xs)
            {
                Transform pole = new GameObject("Utility Pole").transform;
                pole.SetParent(root, false);
                pole.localPosition = new Vector3(x, curb, z);
                Prims.Make(PrimitiveType.Cylinder, "Pole", pole, new Vector3(0f, poleH * 0.5f, 0f), new Vector3(0.24f, poleH * 0.5f, 0.24f), wood, false, Surface.Bark, 1f, 3f);
                if (dist <= 3 && ((int)h + (int)x) % 2 == 0)
                {
                    Transform fh = new GameObject("Pole Flyers").transform; fh.SetParent(pole, false);
                    fh.localRotation = Quaternion.Euler(0f, 180f, 0f);   // the pole's street side is -z here (the crossarms run along z)
                    StreetGrit.PoleFlyers(fh, 0.12f, (int)h + (int)x * 5);
                }
                Prims.Box("Crossarm", pole, new Vector3(0f, poleH - 0.4f, 0f), new Vector3(0.12f, 0.12f, 1.9f), wood, false);
                Prims.Box("Crossarm", pole, new Vector3(0f, poleH - 1.1f, 0f), new Vector3(0.12f, 0.12f, 1.4f), wood, false);
                if (((int)h + (int)x) % 3 == 0)
                    Prims.Make(PrimitiveType.Cylinder, "Transformer", pole, new Vector3(0f, poleH - 2.2f, 0.32f), new Vector3(0.5f, 0.45f, 0.5f), new Color(0.48f, 0.50f, 0.50f), false, Surface.Paint);
                Clutter++;
            }
            for (int i = 0; i < xs.Length; i++)
            {
                if (i + 1 == xs.Length && blockPitch <= 0f)
                    break;   // the edge of town: nothing to string the last wire to
                float x0 = xs[i], x1 = i + 1 < xs.Length ? xs[i + 1] : xs[0] + blockPitch;   // the last span crosses the road to the next block
                foreach (float off in new[] { -0.8f, 0f, 0.8f })
                    Wire(root, new Vector3(x0, curb + poleH - 0.35f, z + off), new Vector3(x1, curb + poleH - 0.35f, z + off), 0.03f * (x1 - x0));
                Wire(root, new Vector3(x0, curb + poleH - 1.05f, z - 0.55f), new Vector3(x1, curb + poleH - 1.05f, z - 0.55f), 0.04f * (x1 - x0));
                WireSpans++;
            }
            Grit.Cull(root, 0.004f);
        }

        static Material s_wire;

        /// <summary>A wire hung between two points, sagging in the middle (four straight pieces).</summary>
        internal static void Wire(Transform parent, Vector3 a, Vector3 b, float sag)
        {
            if (s_wire == null)
                s_wire = Prims.Mat(new Color(0.05f, 0.05f, 0.05f));
            const int pieces = 4;
            Vector3 prev = a;
            for (int i = 1; i <= pieces; i++)
            {
                float t = i / (float)pieces;
                Vector3 p = Vector3.Lerp(a, b, t) + Vector3.down * (sag * 4f * t * (1f - t));
                Vector3 d = p - prev;
                GameObject seg = GameObject.CreatePrimitive(PrimitiveType.Cube);
                seg.name = "Wire";
                Object.Destroy(seg.GetComponent<Collider>());
                seg.transform.SetParent(parent, false);
                seg.transform.localPosition = (prev + p) * 0.5f;
                seg.transform.localRotation = Quaternion.LookRotation(d);
                seg.transform.localScale = new Vector3(0.025f, 0.025f, d.magnitude);
                var r = seg.GetComponent<Renderer>();
                r.sharedMaterial = s_wire;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                prev = p;
            }
        }
    }
}
