using System.Collections.Generic;
using UnityEngine;

namespace PalmCity
{
    /// <summary>The docks and the beach strip.</summary>
    public static partial class WorldBuilder
    {
        static void Docks(StreetGrid g)
        {
            for (int bx = 0; bx < g.BlocksX; bx++)
                for (int bz = 0; bz < g.BlocksZ; bz++)
                {
                    Rect r = g.BlockRect(bx, bz);
                    Yard(r, g.curb, 7f, YardC, Surface.Asphalt);
                    BlockLamps(r, g.curb, false);
                    KerbClutter(r, g.curb, H(bx, bz, 5353), true, false);
                    Grime(r, g.curb, H(bx, bz, 6363), 4);
                    GroundDirt(r, g.curb, 7f, H(bx, bz, 6464));
                    if (bx > 0 && bz > 0 && bz % 2 == 0) Crossings(g, bx, bz);
                    Rect inner = Inset(r, 7f);
                    float y = g.curb;
                    int hash = H(bx, bz, 909);
                    if (bx == 2 && bz == 5)
                    {
                        Station(District.Docks, new Vector3(inner.center.x, y, inner.yMin + 11f), Vector3.back, 30f, new Vector3(inner.center.x, 0f, r.yMin - 3f));
                        Warehouse(Rect.MinMaxRect(inner.xMin, inner.yMin + 26f, inner.xMax, inner.yMax), y, hash);
                        continue;
                    }
                    if (bx == g.BlocksX - 1 && bz == 2)
                    {
                        Building(District.Docks, new Vector3(inner.xMax - 14f, y, inner.center.y), 22f, 30f, 10f, new Color(0.84f, 0.84f, 0.80f), Surface.Facade, CityBuilder.OfficeGlow, hash);
                        Grit.StoreSign(R, "Port", new Vector3(inner.xMax - 14f - 11.2f, y + 7.5f, inner.center.y), 10f, Vector3.left);
                        WorldMap.Brands.Add("Port");
                        Warehouse(Rect.MinMaxRect(inner.xMin, inner.yMin, inner.xMax - 32f, inner.yMax), y, hash, "Freight");
                        continue;
                    }
                    int kind = hash % 100;
                    if (kind < 45) Warehouse(inner, y, hash);
                    else if (kind < 75) ContainerYard(inner, y);
                    else if (kind < 87) Tanks(inner, y, hash);
                    else
                    {
                        Box("Truck Lot", new Vector3(inner.center.x, y + 0.012f, inner.center.y), new Vector3(inner.width, 0.02f, inner.height), AsphaltC, false, Surface.Asphalt, inner.width / 5f, inner.height / 5f);
                        for (int t = 0; t < 5; t++)
                            Trailer(new Vector3(inner.xMin + 12f + t * 22f, y, inner.center.y), Containers[(hash + t) % Containers.Length]);
                        Chain(new Vector3(inner.xMin, y, inner.yMin), new Vector3(inner.xMax, y, inner.yMin));
                    }
                }
            Backyards(g, 7f, 5, false, true);
            Quay();
        }

        static void Warehouse(Rect inner, float y, int hash, string sign = null)
        {
            float w = inner.width - 4f, d = Mathf.Min(inner.height - 8f, 60f), h = 9f + hash % 6;
            if (w < 8f || d < 8f) return;
            Vector3 b = new Vector3(inner.center.x, y, inner.yMin + d * 0.5f + 2f);
            Building(District.Docks, b, w, d, h, Corrugated[hash % Corrugated.Length], Surface.Paint, null, hash);
            int doors = Mathf.Max(2, Mathf.FloorToInt(w / 14f));
            for (int i = 0; i < doors; i++)
            {
                float x = inner.xMin + 2f + (i + 0.5f) * w / doors;
                Box("Roll Door", new Vector3(x, y + 2.2f, b.z - d * 0.5f - 0.05f), new Vector3(4.2f, 4.4f, 0.1f), new Color(0.48f, 0.48f, 0.47f), false, Surface.Paint);
                Box("Loading Dock", new Vector3(x, y + 0.6f, b.z - d * 0.5f - 1.4f), new Vector3(5.4f, 1.2f, 2.8f), ConcreteC, true, Surface.Concrete);
            }
            for (int v = 0; v < 3; v++)
                Cyl("Roof Vent", b + new Vector3((v - 1) * w * 0.3f, h + 0.6f, 0f), new Vector3(1.2f, 0.6f, 1.2f), MetalC);
            // break up the big flat sheds: a dark concrete base, a painted band and a clerestory strip of windows
            // under the eaves, downpipes at the corners, a man door, wall lamps and a stack of pallets
            Color band = Corrugated[(hash + 2) % Corrugated.Length] * 0.7f; band.a = 1f;
            Box("Wall Base", b + new Vector3(0f, 0.6f, 0f), new Vector3(w + 0.12f, 1.2f, d + 0.12f), new Color(0.42f, 0.41f, 0.39f), false, Surface.Concrete, w / 4f, 0.3f);
            Box("Wall Band", b + new Vector3(0f, h - 1.6f, 0f), new Vector3(w + 0.1f, 0.7f, d + 0.1f), band, false, Surface.Paint);
            Box("Clerestory", b + new Vector3(0f, h - 2.8f, 0f), new Vector3(w + 0.08f, 0.9f, d + 0.08f), GlassC, false, Surface.Glass, w / 3f, 1f);
            for (int c = 0; c < 4; c++)
                Box("Downpipe", b + new Vector3((c % 2 - 0.5f) * (w + 0.2f), h * 0.5f, (c / 2 - 0.5f) * (d + 0.2f)), new Vector3(0.18f, h, 0.18f), MetalC, false, Surface.Paint);
            Box("Man Door", new Vector3(inner.xMin + 2f + w - 3f, y + 1.1f, b.z - d * 0.5f - 0.06f), new Vector3(1.1f, 2.2f, 0.1f), DoorC, false);
            for (int i = 0; i <= doors; i++)
                Box("Wall Lamp", new Vector3(inner.xMin + 2f + i * w / doors, y + 5.2f, b.z - d * 0.5f - 0.2f), new Vector3(0.5f, 0.25f, 0.35f), new Color(0.15f, 0.15f, 0.15f), false, Surface.Paint);
            Vector3 pal = new Vector3(inner.xMin + 3.5f, y, b.z - d * 0.5f - 1.0f);
            int pallets = 2 + hash % 5;
            for (int i = 0; i < pallets; i++)
                Box("Pallet", pal + new Vector3(0f, 0.08f + i * 0.16f, 0f), new Vector3(1.2f, 0.14f, 1.0f), new Color(0.58f, 0.46f, 0.32f), false, Surface.Paint);
            if (sign != null)
            {
                Grit.StoreSign(R, sign, new Vector3(b.x, y + h - 2f, b.z - d * 0.5f - 0.15f), 12f, Vector3.back);
                WorldMap.Brands.Add(sign);
            }
        }

        static void ContainerYard(Rect inner, float y)
        {
            Box("Yard", new Vector3(inner.center.x, y + 0.012f, inner.center.y), new Vector3(inner.width, 0.02f, inner.height), AsphaltC, false, Surface.Asphalt, inner.width / 5f, inner.height / 5f);
            for (float z = inner.yMin + 4f; z < inner.yMax - 4f; z += 6.5f)
                for (float x = inner.xMin + 8f; x < inner.xMax - 7f; x += 13.5f)
                {
                    int stack = 1 + I(4);
                    for (int s = 0; s < stack; s++)
                        Box("Container", new Vector3(x, y + 1.3f + s * 2.6f, z), new Vector3(12.2f, 2.58f, 2.44f), Containers[I(Containers.Length)], s == 0, Surface.Paint, 3f, 1f);
                }
            Chain(new Vector3(inner.xMin, y, inner.yMin - 1f), new Vector3(inner.xMax, y, inner.yMin - 1f));
        }

        static void Tanks(Rect inner, float y, int hash)
        {
            for (int i = 0; i < 4; i++)
            {
                Vector3 c = new Vector3(inner.xMin + inner.width * (0.25f + 0.5f * (i % 2)), y, inner.yMin + inner.height * (0.28f + 0.44f * (i / 2)));
                float r = Mathf.Min(inner.width, inner.height) * 0.18f, h = 10f + (hash >> i) % 5;
                Cyl("Tank", c + Vector3.up * h * 0.5f, new Vector3(r * 2f, h * 0.5f, r * 2f), new Color(0.86f, 0.86f, 0.84f), true, Surface.Paint);
                Box("Tank Stair", c + new Vector3(r + 0.4f, h * 0.5f, 0f), new Vector3(0.6f, h, 0.8f), MetalC, false, Surface.Paint);
            }
            WorldMap.Count(District.Docks, 4);
            Chain(new Vector3(inner.xMin, y, inner.yMin - 1f), new Vector3(inner.xMax, y, inner.yMin - 1f));
        }

        static void Trailer(Vector3 at, Color col)
        {
            Box("Trailer", at + Vector3.up * 2.4f, new Vector3(2.5f, 2.8f, 13f), col, true, Surface.Paint, 1f, 3f);
            Box("Trailer Chassis", at + Vector3.up * 0.8f, new Vector3(2.3f, 0.4f, 13f), new Color(0.15f, 0.15f, 0.15f), false);
        }

        /// <summary>The quay along the channel: gantry cranes, stacks waiting to load, two piers and a moored ship.</summary>
        static void Quay()
        {
            Box("Quay", new Vector3(-592f, -0.47f, -905f), new Vector3(100f, 1f, 1070f), ConcreteC, true, Surface.Concrete, 25f, 260f);
            for (float z = -1400f; z < -400f; z += 12f)
                Cyl("Bollard", new Vector3(-543f, 0.35f, z), new Vector3(0.5f, 0.35f, 0.5f), new Color(0.2f, 0.2f, 0.2f));
            Color craneC = new Color(0.86f, 0.62f, 0.12f);
            foreach (float z in new[] { -1300f, -1080f, -860f, -640f })
            {
                foreach (int lx in new[] { -1, 1 })
                    foreach (int lz in new[] { -1, 1 })
                        Box("Crane Leg", new Vector3(-562f + lx * 9f, 16f, z + lz * 7f), new Vector3(1.4f, 32f, 1.4f), craneC, true, Surface.Paint);
                Box("Crane Beam", new Vector3(-548f, 33f, z), new Vector3(70f, 2.4f, 3f), craneC, false, Surface.Paint);
                Box("Crane Cab", new Vector3(-540f, 30.5f, z), new Vector3(4f, 3f, 3.4f), new Color(0.9f, 0.9f, 0.88f), false, Surface.Paint);
                Box("Crane Machinery", new Vector3(-575f, 35.5f, z), new Vector3(10f, 3f, 6f), craneC, false, Surface.Paint);
                for (int s = 0; s < 3; s++)
                    for (int c = 0; c < 4; c++)
                        Box("Container", new Vector3(-600f - s * 13.5f, 1.32f + c * 2.6f, z + 70f), new Vector3(12.2f, 2.58f, 2.44f), Containers[I(Containers.Length)], c == 0, Surface.Paint, 3f, 1f);
                WorldMap.Count(District.Docks);
            }
            foreach (float z in new[] { -450f, -600f })
            {
                Box("Pier", new Vector3(-505f, -0.6f, z), new Vector3(70f, 1.2f, 22f), ConcreteC, true, Surface.Concrete, 17f, 5f);
                for (float x = -530f; x <= -475f; x += 18f)
                    foreach (int s in new[] { -1, 1 })
                        Cyl("Pier Pile", new Vector3(x, -5f, z + s * 9f), new Vector3(1.2f, 4.4f, 1.2f), ConcreteC, false, Surface.Concrete);
            }
            // a container ship at the quay
            Vector3 ship = new Vector3(-516f, 0f, -1000f);
            Box("Ship Hull", ship + Vector3.up * 1f, new Vector3(22f, 14f, 150f), new Color(0.45f, 0.16f, 0.14f), true, Surface.Paint, 1f, 10f);
            Box("Ship Deck", ship + Vector3.up * 8.1f, new Vector3(21f, 0.3f, 148f), new Color(0.34f, 0.36f, 0.34f), false, Surface.Paint);
            Box("Ship Bridge", ship + new Vector3(0f, 16f, 62f), new Vector3(18f, 15f, 12f), new Color(0.92f, 0.92f, 0.9f), false, Surface.Facade, 1.5f, 1.2f);
            Cyl("Ship Funnel", ship + new Vector3(0f, 27f, 68f), new Vector3(4f, 4f, 4f), new Color(0.15f, 0.25f, 0.5f));
            for (float z = -60f; z < 52f; z += 13f)
                for (int x = -1; x <= 1; x++)
                {
                    int stack = 1 + I(3);
                    for (int c = 0; c < stack; c++)
                        Box("Container", ship + new Vector3(x * 6f, 9.6f + c * 2.6f, z), new Vector3(2.44f, 2.58f, 12.2f), Containers[I(Containers.Length)], false, Surface.Paint, 1f, 3f);
                }
        }

        static void Strip(StreetGrid g)
        {
            string[] hotels = { "Hotel1", "Hotel2", "Hotel3", "Hotel4" };
            int hk = 0;
            for (int bz = 0; bz < g.BlocksZ; bz++)
            {
                // the hotel side, facing the strip
                Rect r = g.BlockRect(0, bz);
                Yard(r, g.curb, 7f, LawnC, Surface.Grass);
                BlockLamps(r, g.curb, true);
                KerbClutter(r, g.curb, H(bz, 0, 5454), false, true);
                if (bz > 0) Crossings(g, 1, bz);
                Rect inner = Inset(r, 7f);
                float y = g.curb;
                float z = inner.yMin;
                while (z < inner.yMax - 30f)
                {
                    int hh = H(bz, (int)z, 1212);
                    float w = Mathf.Min(inner.yMax - z, 38f + hh % 30), d = Mathf.Min(inner.width, 26f + (hh >> 5) % 14);
                    float h = (hh >> 9) % 3 == 0 ? 14f + (hh >> 11) % 12 : 22f + (hh >> 11) % 30;
                    if ((hh >> 9) % 4 == 1 && inner.width >= 34f)
                        Motel(inner, y, z, w, Pastels[hh % Pastels.Length], hotels[hk++ % hotels.Length], hh);
                    else
                        Hotel(new Vector3(inner.xMax - d * 0.5f, y, z + w * 0.5f), d, w, h, Pastels[hh % Pastels.Length], hotels[hk++ % hotels.Length], hh);
                    if (z + w + 10f < inner.yMax)
                        Foliage.CreatePalm(R, new Vector3(r.xMax - 2f, y, z + w + 4f), s_rng);
                    z += w + 8f + (hh >> 14) % 10;
                }

                // the beach side: cafes and clubs facing the strip, car parks, palms
                Rect e = g.BlockRect(1, bz);
                Pavement(e, g.curb, WalkC, Surface.Concrete);
                KerbPalms(e, g.curb, H(bz, 7, 4343), 14f, 1);
                KerbClutter(e, g.curb, H(bz, 1, 5454), false, true);
                BlockLamps(e, g.curb, false);
                Rect ei = Inset(e, 7f);
                int eh = H(bz, 1, 1313);
                string brand = bz == 3 ? "Food" : bz == 6 ? "Burger" : null;
                if (bz == 5)
                    Station(District.Strip, new Vector3(ei.xMin + 10f, y, ei.center.y - 30f), Vector3.left, 30f, new Vector3(e.xMin - 3f, 0f, ei.center.y - 30f));
                else if (bz == 8)
                    Safehouse(District.Strip, new Vector3(ei.xMin + 6f, y, ei.center.y - 30f), Vector3.left);
                else
                    Shell(District.Strip, brand, new Vector3(ei.xMin + 7f, y, ei.center.y - 30f), Vector3.left, 18f, 14f, 5.5f, Pastels[eh % Pastels.Length], eh);
                Shell(District.Strip, null, new Vector3(ei.xMin + 7f, y, ei.center.y + 34f), Vector3.left, 16f, 14f, 5f, Pastels[(eh >> 3) % Pastels.Length], eh >> 2);
                Box("Car Park", new Vector3(ei.center.x + 14f, y + 0.012f, ei.center.y), new Vector3(ei.width - 28f, 0.02f, ei.height - 20f), AsphaltC, false, Surface.Asphalt, 6f, 20f);
                for (float pz = ei.yMin + 6f; pz < ei.yMax - 4f; pz += 22f)
                    Foliage.CreatePalm(R, new Vector3(e.xMin + 2f, y, pz), s_rng);
                // a palm-lined plaza with planters between the shops and the car park, and palms along the beach road
                for (float pz = ei.yMin + 4f; pz < ei.yMax - 2f; pz += 11f)
                {
                    if (Mathf.Abs(pz - (ei.center.y - 30f)) < 10f || Mathf.Abs(pz - (ei.center.y + 34f)) < 9f) continue;
                    Box("Planter", new Vector3(ei.xMin + 21f, y + 0.3f, pz), new Vector3(2.2f, 0.6f, 2.2f), new Color(0.75f, 0.72f, 0.66f), true, Surface.Concrete);
                    Foliage.CreatePalm(R, new Vector3(ei.xMin + 21f, y + 0.6f, pz), s_rng);
                }
                for (float pz = e.yMin + 5f; pz < e.yMax - 3f; pz += 16f)
                    Foliage.CreatePalm(R, new Vector3(e.xMax - 1.3f, y, pz), s_rng);
            }
            Beach();
        }

        /// <summary>An art-deco beach hotel: pastel walls, white bands round every other floor, a fin over the
        /// door and the name on the facade, outlined in neon.</summary>
        static void Hotel(Vector3 basePos, float d, float w, float h, Color col, string sign, int hash)
        {
            Building(District.Strip, basePos, d, w, h, col, Surface.Facade, CityBuilder.OfficeGlow, hash);
            Color band = new Color(0.96f, 0.96f, 0.94f);
            for (float y = 6.4f; y < h - 1f; y += 6.4f)
                Box("Deco Band", basePos + Vector3.up * y, new Vector3(d + 0.7f, 0.35f, w + 0.7f), band, false, Surface.Concrete);
            Vector3 front = basePos + Vector3.right * (d * 0.5f);
            Box("Deco Fin", front + new Vector3(0.6f, h * 0.5f + 3f, 0f), new Vector3(1.2f, h + 6f, 3.2f), band, false, Surface.Concrete);
            Box("Canopy", front + new Vector3(2.2f, 3.4f, 0f), new Vector3(4.4f, 0.3f, 9f), Pastels[(hash >> 3) % Pastels.Length], false, Surface.Paint);
            Grit.StoreSign(R, sign, front + new Vector3(0.25f, 4.6f, w * 0.25f + 2f), 8f, Vector3.right);
            // no two alike: a stepped crown, a rounded deco corner, or a neon stripe up the fin
            switch (hash % 3)
            {
                case 0:
                    Box("Setback", basePos + Vector3.up * (h + 2.5f), new Vector3(d * 0.6f, 5f, w * 0.45f), col, true, Surface.Stucco);
                    Box("Setback Band", basePos + Vector3.up * (h + 5.1f), new Vector3(d * 0.6f + 0.4f, 0.3f, w * 0.45f + 0.4f), band, false, Surface.Concrete);
                    break;
                case 1:
                    Cyl("Deco Corner", basePos + new Vector3(d * 0.5f, h * 0.5f, w * 0.5f), new Vector3(5f, h * 0.5f, 5f), col, true, Surface.Stucco);
                    break;
                default:
                    Grit.NeonFrame(R, front + new Vector3(1.25f, h * 0.5f + 3f, 0f), 2.6f, h + 4f, Vector3.right, hash >> 2);
                    break;
            }
            float topW = Mathf.Min(w * 0.5f - 4f, 16f);
            Vector3 top = front + new Vector3(0.25f, h - 2.4f, -w * 0.25f);
            Grit.StoreSign(R, sign, top, topW, Vector3.right);
            Grit.NeonFrame(R, top, topW, topW / 5f, Vector3.right, hash);
            WorldMap.Brands.Add(sign);
        }

        /// <summary>A two-storey motel set back behind its car park: an open walkway with a rail along the upper
        /// floor, a row of doors and windows on both floors, an ice-machine alcove, and a pole sign in neon by the road.</summary>
        static void Motel(Rect inner, float y, float z, float w, Color col, string sign, int hash)
        {
            float d = 12f, h = 6.6f;
            Vector3 b = new Vector3(inner.xMin + 3f + d * 0.5f, y, z + w * 0.5f);
            Building(District.Strip, b, d, w, h, col, Surface.Stucco, null, hash);
            float fx = b.x + d * 0.5f;
            Color trim = new Color(0.95f, 0.95f, 0.92f);
            Box("Motel Walkway", new Vector3(fx + 1f, y + 3.3f, b.z), new Vector3(2f, 0.2f, w), trim, false, Surface.Concrete);
            Box("Motel Rail", new Vector3(fx + 1.95f, y + 4.3f, b.z), new Vector3(0.06f, 0.06f, w), MetalC, false, Surface.Paint);
            for (float pz = b.z - w * 0.5f + 1f; pz <= b.z + w * 0.5f - 1f; pz += 4f)
                Box("Motel Post", new Vector3(fx + 1.95f, y + 2.2f, pz), new Vector3(0.12f, 4.4f, 0.12f), trim, false, Surface.Paint);
            Color door = Pastels[(hash >> 4) % Pastels.Length] * 0.7f; door.a = 1f;
            for (int f = 0; f < 2; f++)
                for (float pz = b.z - w * 0.5f + 2.5f; pz < b.z + w * 0.5f - 2f; pz += 4f)
                {
                    Box("Motel Door", new Vector3(fx + 0.04f, y + 1.05f + f * 3.4f, pz), new Vector3(0.06f, 2.1f, 1f), door, false, Surface.Paint);
                    Box("Motel Window", new Vector3(fx + 0.04f, y + 1.5f + f * 3.4f, pz + 1.6f), new Vector3(0.06f, 1f, 1.4f), GlassC, false, Surface.Glass);
                }
            Box("Motel Lot", new Vector3((fx + inner.xMax) * 0.5f, y + 0.012f, b.z), new Vector3(inner.xMax - fx, 0.02f, w), AsphaltC, false, Surface.Asphalt, 4f, w / 5f);
            for (float pz = b.z - w * 0.5f + 3f; pz < b.z + w * 0.5f; pz += 3f)
                Box("Bay Line", new Vector3(fx + 8f, y + 0.03f, pz), new Vector3(5f, 0.01f, 0.12f), Color.white, false);
            // the pole sign: a solid panel on a pole, the sign and a neon frame on its road face
            Vector3 pole = new Vector3(inner.xMax - 1.5f, y, b.z - w * 0.5f + 4f);
            Cyl("Motel Pole", pole + Vector3.up * 4f, new Vector3(0.4f, 4f, 0.4f), MetalC, true, Surface.Paint);
            Box("Motel Sign Panel", pole + new Vector3(0f, 8.6f, 0f), new Vector3(0.5f, 2.4f, 8f), new Color(0.15f, 0.15f, 0.17f), true, Surface.Paint);
            Grit.StoreSign(R, sign, pole + new Vector3(0.33f, 8.6f, 0f), 7f, Vector3.right);
            Grit.NeonFrame(R, pole + new Vector3(0.33f, 8.6f, 0f), 7.4f, 2f, Vector3.right, hash);
            WorldMap.Brands.Add(sign);
        }

        static void Beach()
        {
            Boardwalk(700.5f, 706.5f, -985f, 985f);
            // palms, umbrellas with towels, lifeguard towers and volleyball nets on the sand
            for (int i = 0; i < 90; i++)
                Foliage.CreatePalm(R, new Vector3(F(704f, 748f), 0f, F(-980f, 980f)), s_rng);
            Color[] cloth = { new Color(0.9f, 0.2f, 0.2f), new Color(0.2f, 0.5f, 0.9f), new Color(0.95f, 0.8f, 0.2f), new Color(0.2f, 0.7f, 0.5f), Color.white };
            WorldMap.Towels.Clear();
            for (int i = 0; i < 80; i++)
            {
                Vector3 p = new Vector3(F(752f, 785f), 0f, F(-960f, 960f));
                p.y = Sea.GroundAt(p);
                Cyl("Umbrella Pole", p + Vector3.up * 1.2f, new Vector3(0.06f, 1.2f, 0.06f), Color.white);
                // a canvas umbrella: a shallow eight-panel cone, not a flat disc
                Color canvas = cloth[I(cloth.Length)];
                MeshBuilder.Part("Umbrella", R, Roof(2.7f, 2.7f, 0.6f), Prims.Mat(canvas, Surface.Awning), p + Vector3.up * 2.05f);
                Cyl("Umbrella Underside", p + Vector3.up * 2.04f, new Vector3(3.6f, 0.01f, 3.6f), Color.Lerp(canvas, Color.black, 0.2f), false, Surface.Awning);
                Vector3 towel = p + new Vector3(1.4f, 0f, 0f);
                towel.y = Sea.GroundAt(towel);
                Box("Towel", towel + Vector3.up * 0.015f, new Vector3(0.9f, 0.02f, 1.9f), cloth[I(cloth.Length)], false, Surface.Awning);
                WorldMap.Towels.Add(towel);
            }
            for (float z = -900f; z <= 900f; z += 225f)
            {
                Vector3 p = new Vector3(770f, 0f, z);
                p.y = Sea.GroundAt(p);
                foreach (int lx in new[] { -1, 1 })
                    foreach (int lz in new[] { -1, 1 })
                        Box("Tower Leg", p + new Vector3(lx * 1f, 1.2f, lz * 1f), new Vector3(0.15f, 2.4f, 0.15f), Color.white, false);
                Box("Lifeguard Hut", p + Vector3.up * 3.4f, new Vector3(2.8f, 2f, 2.8f), new Color(0.95f, 0.85f, 0.3f), false, Surface.Paint);
                Box("Hut Roof", p + Vector3.up * 4.55f, new Vector3(3.4f, 0.3f, 3.4f), new Color(0.9f, 0.25f, 0.2f), false, Surface.Paint);
                GameObject ramp = Box("Tower Ramp", p + new Vector3(-2.6f, 1.2f, 0f), new Vector3(4f, 0.12f, 1f), Color.white, false);
                ramp.transform.localRotation = Quaternion.Euler(0f, 0f, -35f);
            }
            foreach (float z in WorldMap.Volleyball)
            {
                Vector3 p = new Vector3(730f, 0f, z);
                p.y = Sea.GroundAt(p);
                foreach (int s in new[] { -1, 1 })
                    Cyl("Net Pole", p + new Vector3(0f, 1.2f, s * 4.5f), new Vector3(0.08f, 1.2f, 0.08f), Color.white);
                Box("Net", p + Vector3.up * 2.1f, new Vector3(0.02f, 0.9f, 9f), new Color(0.15f, 0.15f, 0.15f), false);
            }
        }
    }
}
