using System.Collections.Generic;
using UnityEngine;

namespace PalmCity
{
    /// <summary>The hood and the suburbs.</summary>
    public static partial class WorldBuilder
    {
        static void Hood(StreetGrid g)
        {
            // the chains and the safehouse go on these blocks
            var brands = new Dictionary<int, string> { { 7, "Food" }, { 19, "Barber" }, { 31, "Guns" }, { 44, "Burger" }, { 56, "Spray" }, { 23, "Safehouse" }, { 61, "Pizza" } };
            int k = 0;
            for (int bx = 0; bx < g.BlocksX; bx++)
                for (int bz = 0; bz < g.BlocksZ; bz++, k++)
                {
                    Rect r = g.BlockRect(bx, bz);
                    Yard(r, g.curb, 7f, ScrubC, Surface.Grass);
                    BlockLamps(r, g.curb, true);
                    KerbPalms(r, g.curb, H(bx, bz, 4141), 16f, 2);
                    KerbClutter(r, g.curb, H(bx, bz, 5151), true, true);
                    Grime(r, g.curb, H(bx, bz, 6161), 5);
                    GroundDirt(r, g.curb, 7f, H(bx, bz, 6262));
                    if (bx > 0 && bz > 0) Crossings(g, bx, bz);
                    Rect inner = Inset(r, 7f);
                    float y = g.curb;
                    int hash = H(bx, bz, 707);
                    if (bx == 5 && bz == 4)
                    {
                        Station(District.Hood, new Vector3(inner.center.x, y, inner.yMin + 10f), Vector3.back, 30f, new Vector3(inner.center.x, 0f, r.yMin - 3f));
                        HoodHouses(Rect.MinMaxRect(inner.xMin, inner.yMin + 24f, inner.xMax, inner.yMax), y, hash, false);
                        continue;
                    }
                    if (brands.TryGetValue(k, out string brand))
                    {
                        if (brand == "Safehouse")
                            Safehouse(District.Hood, new Vector3(inner.xMin + 9f, y, inner.yMin + 7f), Vector3.back);
                        else if (brand == "Spray")
                            SprayShop(District.Hood, new Vector3(inner.xMin + 10f, y, inner.yMin + 8f), Vector3.back, hash);
                        else
                            Shell(District.Hood, brand, new Vector3(inner.xMin + 9f, y, inner.yMin + 7f), Vector3.back, 16f, 14f, 5f, HouseStyle.Walls[hash % 6].color, hash);
                        Shell(District.Hood, null, new Vector3(inner.xMin + 29f, y, inner.yMin + 6f), Vector3.back, 14f, 12f, 4.6f, HouseStyle.Walls[(hash >> 3) % 6].color, hash >> 2);
                        HoodHouses(Rect.MinMaxRect(inner.xMin, inner.yMin + 18f, inner.xMax, inner.yMax), y, hash, false);
                        continue;
                    }
                    int kind = hash % 100;
                    if (kind < 52) HoodHouses(inner, y, hash, true);
                    else if (kind < 78) Apartments(inner, y, hash);
                    else if (kind < 90)
                    {
                        for (int s = 0; s < 3; s++)
                            Shell(District.Hood, null, new Vector3(inner.xMin + 8f + s * 15f, y, inner.yMin + 6f), Vector3.back, 14f, 12f, 4.6f,
                                HouseStyle.Walls[(hash >> s) % HouseStyle.Walls.Length].color, hash + s * 13, (hash + s) % 8);
                        Grit.EmptyLot(R, new Vector3(inner.center.x, y, inner.yMax - 12f), Mathf.Min(22f, inner.height - 18f), 1, 1, hash);
                    }
                    else Court(inner, y, hash);
                }
            Backyards(g, 7f, 8, true, true);
        }

        /// <summary>Trees and bushes in whatever ground a block has left over (only where nothing is built), so yards
        /// read as overgrown back lots rather than empty lawns.</summary>
        static void Backyards(StreetGrid g, float ring, int tries, bool plants, bool dumpsters)
        {
            Physics.SyncTransforms();
            for (int bx = 0; bx < g.BlocksX; bx++)
                for (int bz = 0; bz < g.BlocksZ; bz++)
                {
                    Rect inner = Inset(g.BlockRect(bx, bz), ring + 1.5f);
                    for (int t = 0; t < tries; t++)
                    {
                        Vector3 p = new Vector3(F(inner.xMin, inner.xMax), g.curb, F(inner.yMin, inner.yMax));
                        if (Physics.CheckBox(p + Vector3.up * 2.2f, new Vector3(2.2f, 1.9f, 2.2f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
                            continue;
                        int pick = I(8);
                        if (dumpsters && (pick < 2 || !plants)) Dumpster(p, H(bx * 31 + t, bz, 6161));
                        else if (!plants) continue;
                        else if (pick < 4) Foliage.CreateTree(R, p, s_rng, F(0.8f, 1.15f));
                        else Foliage.CreateBush(R, p, s_rng);
                    }
                }
        }

        static void HoodHouses(Rect inner, float y, int hash, bool backRow)
        {
            int n = Mathf.Max(1, Mathf.FloorToInt(inner.width / 13f));
            float lot = inner.width / n;
            int wall = hash % HouseStyle.Walls.Length;
            for (int row = 0; row < (backRow ? 2 : 1); row++)
            {
                float doorSide = backRow && row == 0 ? -1f : 1f;
                for (int i = 0; i < n; i++)
                {
                    int lh = H((int)inner.x + i, (int)inner.y + row, 99);
                    wall = (wall + 1 + lh % (HouseStyle.Walls.Length - 1)) % HouseStyle.Walls.Length;   // never the neighbour's paint
                    float w = Mathf.Min(lot - 3f, 8.5f + (lh % 20) / 10f), dd = 8f + ((lh >> 5) % 20) / 10f;
                    float h = (lh >> 9) % 10 < 7 ? 3.4f : 6.2f;
                    float cx = inner.xMin + lot * (i + 0.5f);
                    float cz = doorSide < 0f ? inner.yMin + 3f + dd * 0.5f : inner.yMax - 3f - dd * 0.5f;
                    House(District.Hood, new Vector3(cx, y, cz), w, dd, h, doorSide, wall, lh, (lh >> 12) % 100 < 55);
                    float fz = doorSide < 0f ? inner.yMin - 1f : inner.yMax + 1f;
                    if (lot - w > 3.4f && (lh >> 18) % 3 != 0)
                        YardJunk(new Vector3(cx + w * 0.5f + (lot - w) * 0.25f, y, cz + doorSide * 1.5f), lh >> 3);
                    if ((lh >> 14) % 3 != 0)
                        Chain(new Vector3(cx - lot * 0.5f + 0.3f, y, fz), new Vector3(cx - 1.2f, y, fz));
                    if ((lh >> 16) % 5 == 0)
                        Foliage.CreatePalm(R, new Vector3(cx + lot * 0.35f, y, fz + (doorSide < 0f ? 1.5f : -1.5f)), s_rng);
                }
            }
            if (backRow && inner.height >= 28f)
                Alley(inner, y, hash >> 2);
        }

        /// <summary>Brick walk-ups with fire escapes zigzagging down the front.</summary>
        static void Apartments(Rect inner, float y, int hash)
        {
            float w = inner.width * 0.5f - 3f, d = Mathf.Min(inner.height - 6f, 18f);
            for (int s = 0; s < 2; s++)
            {
                int bh = H((int)inner.x, s, 313);
                float h = (bh % 3 + 3) * 3.2f;
                Color brick = HouseStyle.Walls[6 + (bh >> 3) % 3].color;
                Vector3 b = new Vector3(inner.xMin + w * 0.5f + s * (w + 6f), y, inner.yMin + d * 0.5f);
                Building(District.Hood, b, w, d, h, brick, Surface.FacadeBrick, CityBuilder.OfficeGlow, bh);
                float fx = b.x + w * 0.22f, fz = b.z - d * 0.5f - 0.7f;
                Color iron = new Color(0.18f, 0.18f, 0.19f);
                int level = 0;
                for (float fy = 3.2f; fy < h - 0.5f; fy += 3.2f, level++)
                {
                    Box("Fire Escape", new Vector3(fx, y + fy, fz), new Vector3(3.4f, 0.08f, 1.3f), iron, false, Surface.Paint);
                    Box("Fire Escape Rail", new Vector3(fx, y + fy + 0.5f, fz - 0.62f), new Vector3(3.4f, 0.05f, 0.05f), iron, false, Surface.Paint);
                    GameObject stair = Box("Fire Escape Stair", new Vector3(fx, y + fy - 1.6f, fz), new Vector3(3.6f, 0.06f, 0.7f), iron, false, Surface.Paint);
                    stair.transform.localRotation = Quaternion.Euler(0f, 0f, (level % 2 == 0 ? 1f : -1f) * 42f);
                }
                if (bh % 2 == 0)
                {
                    Cyl("Water Tank", b + new Vector3(-w * 0.25f, h + 2.4f, 0f), new Vector3(3f, 1.4f, 3f), new Color(0.46f, 0.36f, 0.28f), false, Surface.Paint);
                    for (int l = 0; l < 4; l++)
                        Box("Tank Leg", b + new Vector3(-w * 0.25f + (l % 2 - 0.5f) * 2f, h + 0.5f, (l / 2 - 0.5f) * 2f), new Vector3(0.12f, 1f, 0.12f), MetalC, false, Surface.Paint);
                }
            }
            Chain(new Vector3(inner.xMin, y, inner.yMax), new Vector3(inner.xMax, y, inner.yMax));
        }

        /// <summary>A fenced basketball court with a corner store beside it.</summary>
        static void Court(Rect inner, float y, int hash)
        {
            Vector3 c = new Vector3(inner.xMin + 16f, y, inner.center.y);
            Box("Court", c + Vector3.up * 0.01f, new Vector3(28f, 0.02f, 16f), new Color(0.32f, 0.34f, 0.36f), false, Surface.Asphalt, 5f, 3f);
            Box("Court Line", c + Vector3.up * 0.025f, new Vector3(0.12f, 0.01f, 15f), Color.white, false);
            foreach (int s in new[] { -1, 1 })
            {
                Vector3 p = c + new Vector3(s * 13f, 0f, 0f);
                Cyl("Hoop Pole", p + Vector3.up * 1.6f, new Vector3(0.14f, 1.6f, 0.14f), MetalC);
                Box("Backboard", p + new Vector3(-s * 0.3f, 3.3f, 0f), new Vector3(0.06f, 1.1f, 1.8f), Color.white, false);
                Cyl("Hoop", p + new Vector3(-s * 0.8f, 3.05f, 0f), new Vector3(0.46f, 0.01f, 0.46f), new Color(0.9f, 0.35f, 0.1f));
            }
            Chain(new Vector3(c.x - 15f, y, c.z - 9f), new Vector3(c.x + 15f, y, c.z - 9f));
            Chain(new Vector3(c.x - 15f, y, c.z + 9f), new Vector3(c.x + 15f, y, c.z + 9f));
            Chain(new Vector3(c.x - 15f, y, c.z - 9f), new Vector3(c.x - 15f, y, c.z + 9f));
            Shell(District.Hood, null, new Vector3(inner.xMax - 9f, y, inner.yMin + 6f), Vector3.back, 15f, 12f, 4.6f, HouseStyle.Walls[hash % 6].color, hash, 0);
        }

        static void Suburbs(StreetGrid g)
        {
            for (int bx = 0; bx < g.BlocksX; bx++)
                for (int bz = 0; bz < g.BlocksZ; bz++)
                {
                    Rect r = g.BlockRect(bx, bz);
                    Pavement(r, g.curb, WalkC, Surface.Concrete);
                    Rect inner = Inset(r, 6.5f);
                    float y = g.curb;
                    Lawn(inner, y);
                    BlockLamps(r, y, false);
                    KerbClutter(r, y, H(bx, bz, 5252), true, (bx + bz) % 2 == 0);
                    if (bx > 0 && bz > 0 && (bx + bz) % 2 == 0) Crossings(g, bx, bz);
                    int hash = H(bx, bz, 808);
                    if (bx == 2 && bz == 3)
                    {
                        // the strip mall: pizza, the gym, clothes, a pay-and-spray at the end
                        Box("Car Park", new Vector3(inner.center.x, y + 0.012f, inner.yMin + 9f), new Vector3(inner.width, 0.02f, 16f), AsphaltC, false, Surface.Asphalt, inner.width / 5f, 3f);
                        string[] units = { "Pizza", "Gym", "Clothes" };
                        for (int u = 0; u < 3; u++)
                            Shell(District.Suburbs, units[u], new Vector3(inner.xMin + 11f + u * 21f, y, inner.yMin + 26f), Vector3.back, 20f, 18f, 6f, Pastels[(hash + u) % Pastels.Length], hash + u);
                        SprayShop(District.Suburbs, new Vector3(inner.xMin + 11f + 3 * 21f + 2f, y, inner.yMin + 26f), Vector3.back, hash);
                        continue;
                    }
                    if (bx == 4 && bz == 7)
                    {
                        Station(District.Suburbs, new Vector3(inner.center.x, y, inner.yMin + 11f), Vector3.back, 34f, new Vector3(inner.center.x, 0f, r.yMin - 3f));
                        continue;
                    }
                    bool safe = bx == 1 && bz == 9;
                    if (safe)
                        Safehouse(District.Suburbs, new Vector3(inner.xMin + 10f, y, inner.yMin + 8f), Vector3.back);
                    if (!safe && hash % 13 == 0)
                    {
                        for (int t = 0; t < 10; t++)
                            Foliage.CreateTree(R, new Vector3(F(inner.xMin + 4f, inner.xMax - 4f), y, F(inner.yMin + 4f, inner.yMax - 4f)), s_rng, 1f);
                        continue;
                    }
                    SuburbRow(inner, y, -1f, hash, safe);
                    SuburbRow(inner, y, 1f, hash >> 3, false);
                }
        }

        static void SuburbRow(Rect inner, float y, float doorSide, int hash, bool skipFirst)
        {
            int n = Mathf.Max(1, Mathf.FloorToInt(inner.width / 20f));
            float lot = inner.width / n;
            int wall = hash % HouseStyle.Walls.Length;
            for (int i = skipFirst ? 1 : 0; i < n; i++)
            {
                int lh = H((int)(inner.x + i * 31), (int)(inner.y * doorSide), 55);
                wall = (wall + 1 + lh % (HouseStyle.Walls.Length - 1)) % HouseStyle.Walls.Length;
                float w = Mathf.Min(lot - 7f, 11f + (lh % 40) / 10f), d = Mathf.Min(9f + ((lh >> 6) % 30) / 10f, inner.height * 0.5f - 7f);
                float h = (lh >> 11) % 10 < 7 ? 3.4f : 6.2f;
                float cx = inner.xMin + lot * (i + 0.5f) - 2f;
                float cz = doorSide < 0f ? inner.yMin + 6f + d * 0.5f : inner.yMax - 6f - d * 0.5f;
                House(District.Suburbs, new Vector3(cx, y, cz), w, d, h, doorSide, wall, lh, true);
                float gx = cx + w * 0.5f + 2.6f;
                if ((lh >> 13) % 10 < 8)
                {
                    Box("Garage", new Vector3(gx, y + 1.5f, cz), new Vector3(5f, 3f, 6.5f), HouseStyle.Walls[wall].color, true, Surface.Stucco, 1.2f, 0.8f);
                    Box("Garage Door", new Vector3(gx, y + 1.2f, cz + doorSide * 3.27f), new Vector3(4f, 2.3f, 0.06f), new Color(0.86f, 0.85f, 0.8f), false, Surface.Paint);
                    // sectional door: panel seams, a trim frame and a light over it
                    for (int pnl = 1; pnl < 4; pnl++)
                        Box("Garage Seam", new Vector3(gx, y + 0.05f + pnl * 0.575f, cz + doorSide * 3.31f), new Vector3(4f, 0.04f, 0.02f), new Color(0.6f, 0.6f, 0.57f), false, Surface.Paint);
                    Box("Garage Frame", new Vector3(gx, y + 1.25f, cz + doorSide * 3.26f), new Vector3(4.4f, 2.6f, 0.04f), new Color(0.95f, 0.95f, 0.92f), false, Surface.Paint);
                    Box("Garage Light", new Vector3(gx + 2.35f, y + 2.5f, cz + doorSide * 3.32f), new Vector3(0.16f, 0.26f, 0.12f), new Color(0.12f, 0.12f, 0.12f), false, Surface.Paint);
                }
                // the drive down to the kerb
                float edge = doorSide < 0f ? inner.yMin - 6.5f : inner.yMax + 6.5f;
                float near = cz + doorSide * 3.3f;
                Box("Driveway", new Vector3(gx, y + 0.012f, (near + edge) * 0.5f), new Vector3(3.6f, 0.02f, Mathf.Abs(edge - near)), ConcreteC, false, Surface.Concrete, 1f, Mathf.Abs(edge - near) / 4f);
                // planting has its own random stream, so it never shifts the rest of the map's layout
                var veg = new System.Random((int)(lh & 0x7fffffff) ^ 0x5eed);
                if ((lh >> 23) % 2 == 0)
                {
                    // a trimmed hedge along the front of the lot, broken by the front walk and the drive
                    float hz = doorSide < 0f ? inner.yMin + 0.6f : inner.yMax - 0.6f;
                    Color leaf = new Color(0.22f, 0.36f, 0.16f);
                    foreach (var (h0, h1) in new[] { (cx - lot * 0.5f + 0.8f, cx - 1.2f), (cx + 1.2f, gx - 2.2f) })
                        if (h1 - h0 > 1f)
                        {
                            // a dark woody core with leafy shrubs grown over it, so the hedge has a ragged, living top
                            Box("Hedge", new Vector3((h0 + h1) * 0.5f, y + 0.42f, hz), new Vector3(h1 - h0, 0.84f, 0.6f), leaf * 0.7f, false, Surface.Grass, (h1 - h0) / 2f, 0.5f);
                            for (float hx = h0 + 0.5f; hx < h1 - 0.3f; hx += 1.5f)
                            {
                                GameObject hb = Foliage.CreateBush(R, new Vector3(hx, y - 0.15f, hz), veg);
                                hb.transform.localScale = Vector3.one * VF(veg, 0.85f, 1.05f);
                                foreach (Renderer rr in hb.GetComponentsInChildren<Renderer>()) rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                                YardPlants++;
                            }
                        }
                }
                Mailbox(new Vector3(gx + 2.3f, y, edge - doorSide * 1.5f), new[] { new Color(0.15f, 0.15f, 0.16f), Color.white, new Color(0.2f, 0.3f, 0.55f), new Color(0.5f, 0.15f, 0.1f) }[(lh >> 21) % 4]);
                JunkPlaced++;
                Vector3 yard = new Vector3(cx - w * 0.5f - 1.5f, y, cz + doorSide * (d * 0.5f + 2.5f));
                if ((lh >> 15) % 10 < 6) Foliage.CreateTree(R, yard, s_rng, 0.9f);
                else if ((lh >> 15) % 10 < 8) Foliage.CreatePalm(R, yard, s_rng);
                if ((lh >> 17) % 4 == 0)
                    Foliage.CreateBush(R, new Vector3(cx + 2.5f, y, cz + doorSide * (d * 0.5f + 1.2f)), s_rng);
                // foundation planting along the front wall either side of the door, a lawn of real grass blades, and often a
                // second tree out back: GTA V suburbs are green, not bare boxes on flat lawns
                for (int side = -1; side <= 1; side += 2)
                {
                    int nb = 1 + (int)((lh >> (25 + side + 1)) % 3u);
                    for (int k = 0; k < nb; k++)
                    {
                        float bx = cx + side * (1.6f + k * 1.4f + VF(veg, 0f, 0.3f));
                        if (Mathf.Abs(bx - cx) > w * 0.5f - 0.6f) break;
                        GameObject fb = Foliage.CreateBush(R, new Vector3(bx, y, cz + doorSide * (d * 0.5f + 0.8f)), veg);
                        fb.transform.localScale = Vector3.one * VF(veg, 0.7f, 1.1f);
                        YardPlants++;
                    }
                }
                {
                    float frontZ = cz + doorSide * (d * 0.5f), lotEdge = doorSide < 0f ? inner.yMin : inner.yMax;
                    float lawnD = Mathf.Abs(lotEdge - frontZ) - 1.6f;
                    if (lawnD > 2f)
                    {
                        Vector3 lawn = new Vector3(cx - 1.5f, y + 0.02f, (frontZ + lotEdge) * 0.5f);
                        GrassRenderer.AddArea(R.TransformPoint(lawn), w - 2f, lawnD, 0.55f, 0.3f);
                        LawnAreas++;
                    }
                }
                if ((lh >> 9) % 10 < 6)
                {
                    Foliage.CreateTree(R, new Vector3(cx + VF(veg, -w * 0.4f, w * 0.4f), y, cz - doorSide * (d * 0.5f + VF(veg, 3f, 6f))), veg, VF(veg, 0.9f, 1.25f));
                    YardPlants++;
                }
                if ((lh >> 19) % 3 == 0)
                    WoodFence(new Vector3(cx - lot * 0.5f + 2f, y, cz - doorSide * (d * 0.5f + 1f)), new Vector3(cx - lot * 0.5f + 2f, y, doorSide < 0f ? inner.center.y - 0.5f : inner.center.y + 0.5f));
            }
        }
    }
}
