using System.Collections.Generic;
using UnityEngine;

namespace PalmCity
{
    /// <summary>Shared pieces: buildings, shops with their signs, police stations, houses, fences.</summary>
    public static partial class WorldBuilder
    {
        static GameObject Building(District d, Vector3 basePos, float w, float dd, float h, Color col, Surface skin, Color[] glows, int hash, bool parapet = true)
        {
            bool windows = skin == Surface.Facade || skin == Surface.FacadeBrick || skin == Surface.FacadeGlass;
            float tx = windows ? Mathf.Max(1f, Mathf.Round((w + dd) * 0.5f / 3.4f)) / Prims.FacadeWindows : (w + dd) * 0.5f / 4f;
            float ty = windows ? Mathf.Max(1f, Mathf.Round(h / 3.2f)) / Prims.FacadeWindows : h / 4f;
            GameObject go = Box("Building", basePos + Vector3.up * (h * 0.5f), new Vector3(w, h, dd), col, true, skin, tx, ty);
            if (glows != null && windows)
            {
                CityBuilder.StyleFacade(go, hash, glows);
                FacadeKit.Dress(R, basePos, w, dd, h, col, skin, hash, Vector3.back);
            }
            if (parapet)
                Box("Parapet", basePos + Vector3.up * (h + 0.2f), new Vector3(w + 0.3f, 0.4f, dd + 0.3f), ParapetC, false, Surface.Concrete, w / 4f, dd / 4f);
            if (parapet && h > 4f && w > 6f && dd > 6f)
                Rooftop(basePos + Vector3.up * h, w, dd, h, hash & 0x7fffffff);
            if ((d == District.Hood || d == District.Docks) && ((hash & 0x7fffffff) >> 2) % 3 != 0 && w > 5f && dd > 5f)
                TagWalls(basePos, w, dd, (hash & 0x7fffffff) >> 4);
            if (d != District.Suburbs && d != District.Airport && d != District.Countryside && w > 5f && dd > 5f)
                StreetGrit.DressStreetWalls(R, basePos, w, dd, Vector3.back, hash, d == District.Hood || d == District.Docks || d == District.Downtown || d == District.Strip);
            WorldMap.Count(d);
            return go;
        }

        static readonly Color[] SidingC = { new Color(0.93f, 0.91f, 0.84f), new Color(0.72f, 0.80f, 0.86f), new Color(0.80f, 0.86f, 0.74f), new Color(0.92f, 0.84f, 0.66f), new Color(0.86f, 0.76f, 0.72f), new Color(0.70f, 0.72f, 0.74f) };
        static readonly Color[] ShutterC = { new Color(0.16f, 0.24f, 0.18f), new Color(0.15f, 0.20f, 0.32f), new Color(0.35f, 0.12f, 0.10f), new Color(0.12f, 0.12f, 0.12f), new Color(0.95f, 0.95f, 0.92f) };
        static readonly Color[] DoorPaints = { new Color(0.45f, 0.10f, 0.08f), new Color(0.12f, 0.20f, 0.36f), new Color(0.15f, 0.30f, 0.20f), new Color(0.40f, 0.28f, 0.18f), new Color(0.92f, 0.92f, 0.90f), new Color(0.75f, 0.60f, 0.15f) };

        static readonly string[] Ads = { "Sign_Burger", "Sign_Pizza", "Sign_Chicken2", "Sign_Gym", "Sign_Clothes", "Sign_Hotel3", "Posters" };

        /// <summary>Roof clutter: AC condensers, a vent, sometimes a water tank on legs, an antenna, and on taller
        /// buildings now and then a billboard on a steel frame facing the street.</summary>
        static void Rooftop(Vector3 top, float w, float dd, float h, int hash)
        {
            Color unit = new Color(0.68f, 0.67f, 0.63f);
            int acs = 1 + hash % 3;
            for (int i = 0; i < acs; i++)
            {
                float ox = (((hash >> (i * 3)) % 7) / 6f - 0.5f) * (w - 3f), oz = (((hash >> (i * 3 + 9)) % 7) / 6f - 0.5f) * (dd - 3f);
                Box("Roof AC", top + new Vector3(ox, 0.55f, oz), new Vector3(1.6f, 1.1f, 1.2f), unit, false, Surface.Paint);
                Box("Roof AC Fan", top + new Vector3(ox, 1.12f, oz), new Vector3(1.1f, 0.04f, 0.9f), new Color(0.2f, 0.2f, 0.2f), false);
            }
            Box("Roof Vent", top + new Vector3(-w * 0.3f, 0.4f, dd * 0.25f), new Vector3(0.8f, 0.8f, 0.8f), MetalC, false, Surface.Paint);
            if ((hash >> 7) % 3 == 0)
            {
                Vector3 t = top + new Vector3(w * 0.25f, 0f, -dd * 0.2f);
                Cyl("Roof Tank", t + Vector3.up * 3.1f, new Vector3(2.6f, 1.2f, 2.6f), new Color(0.46f, 0.36f, 0.28f), false, Surface.Paint);
                for (int l = 0; l < 4; l++)
                    Box("Roof Tank Leg", t + new Vector3((l % 2 - 0.5f) * 1.8f, 0.95f, (l / 2 - 0.5f) * 1.8f), new Vector3(0.12f, 1.9f, 0.12f), MetalC, false, Surface.Paint);
            }
            if ((hash >> 9) % 2 == 0)
                Cyl("Antenna", top + new Vector3(-w * 0.2f, 2.5f, -dd * 0.3f), new Vector3(0.08f, 2.5f, 0.08f), MetalC, false, Surface.Paint);
            if (h > 9f && w > 12f && (hash >> 11) % 5 == 0)
            {
                // the face toward the longer street side: south (-z) by default
                Vector3 b = top + new Vector3(0f, 0f, -dd * 0.5f + 1.2f);
                for (int s = -1; s <= 1; s += 2)
                    Box("Billboard Post", b + new Vector3(s * 3.4f, 2.2f, 0.4f), new Vector3(0.25f, 4.4f, 0.25f), new Color(0.3f, 0.3f, 0.32f), false, Surface.Paint);
                Box("Billboard Back", b + new Vector3(0f, 5.2f, 0.12f), new Vector3(9f, 3.8f, 0.2f), new Color(0.25f, 0.25f, 0.27f), false, Surface.Paint);
                Box("Billboard Walk", b + new Vector3(0f, 3.2f, -0.5f), new Vector3(9f, 0.08f, 0.8f), new Color(0.3f, 0.3f, 0.32f), false, Surface.Paint);
                Grit.Picture(R, "Billboard", Grit.SignMaterial(Ads[(hash >> 13) % Ads.Length], true), b + new Vector3(0f, 5.2f, -0.01f), 8.6f, 3.4f, Vector3.back);
            }
        }

        static Vector3 Dim(Vector3 o, float width, float h, float depth) => Mathf.Abs(o.x) > 0.5f ? new Vector3(depth, h, width) : new Vector3(width, h, depth);

        /// <summary>A shop: walls, a glass front, a fascia with its sign on the face of the building, and light spilling out at night.</summary>
        static void Shell(District d, string sign, Vector3 basePos, Vector3 o, float width, float depth, float h, Color wall, int hash, int shopCell = -1)
        {
            hash &= 0x7fffffff;
            Vector3 size = Dim(o, width, h, depth);
            Building(d, basePos, size.x, size.z, h, wall, Surface.Stucco, null, hash);
            Vector3 front = basePos + o * (depth * 0.5f);
            GameObject glass = Box("Shop Front", front + o * 0.04f + Vector3.up * 1.6f, Dim(o, width - 1.2f, 3.0f, 0.1f), Color.white, false, Surface.Storefront,
                Mathf.Max(1f, Mathf.Round(width / 4f)), 1f);
            int glow = CityBuilder.StyleFacade(glass, hash, CityBuilder.ShopGlow, false);
            Box("Fascia", front + o * 0.16f + Vector3.up * 3.75f, Dim(o, width, 1.5f, 0.3f), CityBuilder.Awnings[hash % CityBuilder.Awnings.Length], false, Surface.Paint);
            Vector3 at = front + o * 0.33f + Vector3.up * 3.75f;
            if (sign != null)
            {
                Grit.StoreSign(R, sign, at, Mathf.Min(width - 1.6f, 6.5f), o);
                WorldMap.Brands.Add(sign);
            }
            else
                Grit.ShopSign(R, at, Mathf.Min(width - 1.6f, 6f), o, shopCell >= 0 ? shopCell % 8 : hash % 8);
            Vector3 spill = front + o * 2.2f;
            spill.y = basePos.y + 0.03f;
            NightLights.AddSpill(R, spill, width - 2f, 3.2f, o, CityBuilder.ShopGlow[glow]);
        }

        /// <summary>A police station: offices with a sign over the door; squad cars pull out onto the road in front.</summary>
        static void Station(District d, Vector3 basePos, Vector3 o, float width, Vector3 roadPoint)
        {
            float depth = 20f, h = 8f;
            Vector3 size = Dim(o, width, h, depth);
            Building(d, basePos, size.x, size.z, h, new Color(0.80f, 0.78f, 0.72f), Surface.Facade, CityBuilder.OfficeGlow, (int)Mathf.Abs(basePos.x * 7f + basePos.z));
            Vector3 front = basePos + o * (depth * 0.5f);
            Grit.StoreSign(R, "Police", front + o * 0.2f + Vector3.up * 5.2f, 8f, o);
            Box("Station Steps", front + o * 1.2f + Vector3.up * 0.1f, Dim(o, 6f, 0.2f, 2.4f), ConcreteC, false, Surface.Concrete);
            Vector3 side = Vector3.Cross(Vector3.up, o);
            Cyl("Flag Pole", front + o * 3f + side * (width * 0.5f - 1.5f) + Vector3.up * 4.5f, new Vector3(0.12f, 4.5f, 0.12f), MetalC);
            WorldMap.Stations.Add(new Vector3(roadPoint.x, 0.1f, roadPoint.z));
            WorldMap.StationDistricts.Add(d);
            WorldMap.Brands.Add("Police");
        }

        static void Pavement(Rect r, float curb, Color col, Surface s)
        {
            if (curb <= 0f) return;
            Box("Sidewalk", new Vector3(r.center.x, curb * 0.5f, r.center.y), new Vector3(r.width, curb, r.height), col, true, s, r.width / 4f, r.height / 4f);
        }

        /// <summary>A block raised to kerb height: a paved ring of sidewalk round the edge (where people walk) and yards
        /// of earth or grass inside, so the gaps between buildings read as ground rather than one concrete slab.</summary>
        static void Yard(Rect r, float curb, float ring, Color inside, Surface s)
        {
            if (curb <= 0f) return;
            Rect inner = Inset(r, ring);
            Pavement(Rect.MinMaxRect(r.xMin, r.yMin, r.xMax, inner.yMin), curb, WalkC, Surface.Concrete);
            Pavement(Rect.MinMaxRect(r.xMin, inner.yMax, r.xMax, r.yMax), curb, WalkC, Surface.Concrete);
            Pavement(Rect.MinMaxRect(r.xMin, inner.yMin, inner.xMin, inner.yMax), curb, WalkC, Surface.Concrete);
            Pavement(Rect.MinMaxRect(inner.xMax, inner.yMin, r.xMax, inner.yMax), curb, WalkC, Surface.Concrete);
            Box("Yard", new Vector3(inner.center.x, curb * 0.5f, inner.center.y), new Vector3(inner.width, curb, inner.height), inside, true, s, inner.width / 6f, inner.height / 6f);
        }

        /// <summary>Palms along a block's kerbs (the LA street-palm look), clear of the corners and the crossings.</summary>
        static void KerbPalms(Rect r, float y, int hash, float spacing, int keepOneIn)
        {
            int k = 0;
            foreach (float z in new[] { r.yMin + 1.3f, r.yMax - 1.3f })
                for (float x = r.xMin + 9f; x < r.xMax - 9f; x += spacing, k++)
                    if (H(hash, k, 4242) % keepOneIn == 0 && Mathf.Abs(x - r.center.x) > 2.5f)
                        Foliage.CreatePalm(R, new Vector3(x, y, z), s_rng);
            foreach (float x in new[] { r.xMin + 1.3f, r.xMax - 1.3f })
                for (float z = r.yMin + 9f; z < r.yMax - 9f; z += spacing, k++)
                    if (H(hash, k, 4242) % keepOneIn == 0)
                        Foliage.CreatePalm(R, new Vector3(x, y, z), s_rng);
        }

        static void Lawn(Rect r, float y)
        {
            Box("Lawn", new Vector3(r.center.x, y + 0.005f, r.center.y), new Vector3(r.width, 0.01f, r.height), LawnC, false, Surface.Grass, r.width / 5f, r.height / 5f);
        }

        /// <summary>Lamps at the middle of a block's south kerb (and north, on busy streets), and zebra crossings at its corners.</summary>
        static void BlockLamps(Rect r, float curb, bool both)
        {
            StreetLights.Build(R, new Vector3(r.center.x, curb, r.yMin + 0.9f), Vector3.back);
            if (both)
                StreetLights.Build(R, new Vector3(r.center.x + 8f, curb, r.yMax - 0.9f), Vector3.forward);
        }

        /// <summary>Zebra crossings over the road at a block's south-west corner, where people cross.</summary>
        static void Crossings(StreetGrid g, int bx, int bz)
        {
            Rect r = g.BlockRect(bx, bz);
            float inset = g.walkInset;
            // across the road to the west (people walk along z at x = r.xMin + inset) and to the south
            Vector3 west = new Vector3(r.xMin - g.road * 0.5f, 0.03f, r.yMin + inset);
            Vector3 south = new Vector3(r.xMin + inset, 0.03f, r.yMin - g.road * 0.5f);
            // bars run with the traffic, a metre apart across the road
            for (float o = -g.road * 0.5f + 1f; o <= g.road * 0.5f - 1f; o += 1f)
            {
                Box("Crossing", west + new Vector3(o, 0f, 0f), new Vector3(0.5f, 0.01f, 3f), Color.white, false);
                Box("Crossing", south + new Vector3(0f, 0f, o), new Vector3(3f, 0.01f, 0.5f), Color.white, false);
            }
            WorldMap.Crossings++;
        }

        static Rect Inset(Rect r, float m) => Rect.MinMaxRect(r.xMin + m, r.yMin + m, r.xMax - m, r.yMax - m);

        static readonly Dictionary<int, Mesh> s_roofs = new Dictionary<int, Mesh>();
        static Mesh Roof(float w, float d, float rise)
        {
            int key = Mathf.RoundToInt(w * 2f) * 100000 + Mathf.RoundToInt(d * 2f) * 100 + Mathf.RoundToInt(rise * 4f);
            if (!s_roofs.TryGetValue(key, out Mesh m))
                s_roofs[key] = m = CityBuilder.HipRoofMesh(Mathf.Round(w * 2f) / 2f, Mathf.Round(d * 2f) / 2f, Mathf.Round(rise * 4f) / 4f, 0.6f);
            return m;
        }

        /// <summary>A family house: walls in one of the house paints, windows, a door facing the street and a hip or flat roof.</summary>
        static void House(District dist, Vector3 basePos, float w, float d, float h, float doorSide, int wallIndex, int hash, bool hip)
        {
            hash &= 0x7fffffff;
            var paint = HouseStyle.Walls[wallIndex % HouseStyle.Walls.Length];
            bool brick = paint.kind == HouseStyle.WallKind.Brick;
            bool sub = dist == District.Suburbs && !brick;
            // suburban walls: about half in painted clapboard siding, the rest stucco
            bool siding = sub && (hash >> 2) % 2 == 0;
            Surface skin = brick ? Surface.FacadeBrick : siding ? Surface.Siding : Surface.Stucco;
            Color wallC = paint.color;
            if (sub)
                wallC = siding ? Color.Lerp(SidingC[(hash >> 7) % SidingC.Length], Color.white, 0.1f)
                    : Color.Lerp(paint.color, Pastels[(hash >> 3) % Pastels.Length], 0.55f);
            GameObject body = Box("House", basePos + Vector3.up * (h * 0.5f), new Vector3(w, h, d), wallC, true, skin,
                brick ? Mathf.Max(2f, Mathf.Round((w + d) * 0.5f / 3.4f)) / Prims.FacadeWindows : siding ? (w + d) * 0.5f / 4f : (w + d) / 8f,
                brick ? Mathf.Max(1f, Mathf.Round(h / 3.2f)) / Prims.FacadeWindows : siding ? h / 4f : h / 4f);
            if (brick)
                CityBuilder.StyleFacade(body, hash, CityBuilder.OfficeGlow);
            Color trim = HouseStyle.Trims[hash % HouseStyle.Trims.Length];
            int floors = h > 5f ? 2 : 1;
            if (!brick)
            {
                for (int f = 0; f < floors; f++)
                    for (int s = -1; s <= 1; s += 2)
                        foreach (float side in new[] { -1f, 1f })
                        {
                            Vector3 wp = basePos + new Vector3(s * w * 0.28f, 1.6f + f * 2.9f, side * (d * 0.5f + 0.03f));
                            Box("Window Frame", wp - new Vector3(0f, 0f, side * 0.01f), new Vector3(1.62f, 1.42f, 0.05f), trim, false, Surface.Paint);
                            Box("Window", wp + new Vector3(0f, 0f, side * 0.01f), new Vector3(1.4f, 1.2f, 0.06f), GlassC, false, Surface.Glass);
                            Box("Window Bar", wp + new Vector3(0f, 0f, side * 0.04f), new Vector3(0.06f, 1.2f, 0.02f), trim, false, Surface.Paint);
                            Box("Window Trim", wp + new Vector3(0f, -0.66f, side * 0.02f), new Vector3(1.7f, 0.12f, 0.1f), trim, false, Surface.Paint);
                            if (sub)
                            {
                                // a deeper sill, a head trim, and louvred shutters on most houses
                                Box("Window Sill", wp + new Vector3(0f, -0.74f, side * 0.08f), new Vector3(1.9f, 0.08f, 0.2f), trim, false, Surface.Paint);
                                Box("Window Head", wp + new Vector3(0f, 0.78f, side * 0.04f), new Vector3(1.85f, 0.14f, 0.1f), trim, false, Surface.Paint);
                                if (hash % 3 != 0)
                                    for (int sh = -1; sh <= 1; sh += 2)
                                        Box("Shutter", wp + new Vector3(sh * 1.08f, 0f, side * 0.03f), new Vector3(0.5f, 1.4f, 0.05f), ShutterC[(hash >> 9) % ShutterC.Length], false, Surface.Siding, 0.14f, 0.36f);
                            }
                        }
                // a window in each end wall too
                for (int f = 0; f < floors; f++)
                    for (int s = -1; s <= 1; s += 2)
                    {
                        Vector3 wp = basePos + new Vector3(s * (w * 0.5f + 0.03f), 1.6f + f * 2.9f, 0f);
                        Box("Window Frame", wp - new Vector3(s * 0.01f, 0f, 0f), new Vector3(0.05f, 1.42f, 1.42f), trim, false, Surface.Paint);
                        Box("Window", wp + new Vector3(s * 0.01f, 0f, 0f), new Vector3(0.06f, 1.2f, 1.2f), GlassC, false, Surface.Glass);
                    }
            }
            Box("Door", basePos + new Vector3(0f, 1.1f, doorSide * (d * 0.5f + 0.05f)), new Vector3(1.1f, 2.2f, 0.12f), sub ? DoorPaints[(hash >> 11) % DoorPaints.Length] : DoorC, false, sub ? Surface.Paint : Surface.Plain);
            if (sub)
            {
                Box("Door Frame", basePos + new Vector3(0f, 1.15f, doorSide * (d * 0.5f + 0.03f)), new Vector3(1.45f, 2.45f, 0.08f), trim, false, Surface.Paint);
                Box("Door Knob", basePos + new Vector3(0.38f, 1.05f, doorSide * (d * 0.5f + 0.13f)), new Vector3(0.07f, 0.07f, 0.06f), new Color(0.8f, 0.68f, 0.3f), false, Surface.Paint);
                Box("Door Light", basePos + new Vector3(0.95f, 2.0f, doorSide * (d * 0.5f + 0.1f)), new Vector3(0.18f, 0.3f, 0.14f), new Color(0.12f, 0.12f, 0.12f), false, Surface.Paint);
            }
            // suburban shapes: some houses push a single-storey front room (a bay) out toward the street
            bool bay = dist == District.Suburbs && hip && (hash >> 6) % 5 < 2 && w > 9f;
            if (bay)
            {
                float ww = w * 0.38f, bd = 2.8f, bh = 3.2f;
                Vector3 bc = basePos + new Vector3(-w * 0.27f, 0f, doorSide * (d * 0.5f + bd * 0.5f));
                Box("House Bay", bc + Vector3.up * (bh * 0.5f), new Vector3(ww, bh, bd), wallC, true, skin, (ww + bd) / 8f, bh / 4f);
                Vector3 wp = bc + new Vector3(0f, 1.6f, doorSide * (bd * 0.5f + 0.03f));
                Box("Window Frame", wp - new Vector3(0f, 0f, doorSide * 0.01f), new Vector3(ww * 0.6f + 0.22f, 1.42f, 0.05f), trim, false, Surface.Paint);
                Box("Window", wp + new Vector3(0f, 0f, doorSide * 0.01f), new Vector3(ww * 0.6f, 1.2f, 0.06f), GlassC, false, Surface.Glass);
                Box("Eaves", bc + Vector3.up * (bh + 0.06f), new Vector3(ww + 0.9f, 0.14f, bd + 0.9f), trim, false, Surface.Paint);
                MeshBuilder.Part("Roof", R, Roof(ww, bd, 0.6f * bd * 0.5f + 0.4f), Prims.Mat(HouseStyle.Roofs[(hash >> 4) % HouseStyle.Roofs.Length], Surface.RoofTile), bc + Vector3.up * bh);
            }
            Box("Step", basePos + new Vector3(0f, 0.08f, doorSide * (d * 0.5f + 0.7f)), new Vector3(2.2f, 0.16f, 1.2f), ConcreteC, false, Surface.Concrete);
            if ((dist == District.Hood && hash % 3 != 0) || (dist == District.Suburbs && hash % 2 == 0 && !bay))
            {
                // a front porch: deck, two posts, a little roof, a rail (and a chair on some)
                float pw = Mathf.Min(w - 1f, 5.5f), pz = doorSide * (d * 0.5f + 1.1f);
                Color wood = new Color(0.52f, 0.42f, 0.32f);
                Box("Porch", basePos + new Vector3(0f, 0.2f, pz), new Vector3(pw, 0.4f, 2.2f), wood, false, Surface.Wood, pw / 1.6f, 1.4f);
                for (int s = -1; s <= 1; s += 2)
                    Box("Porch Post", basePos + new Vector3(s * (pw * 0.5f - 0.15f), 1.5f, pz + doorSide * 0.95f), new Vector3(0.16f, 2.6f, 0.16f), trim, false, Surface.Paint);
                Box("Porch Roof", basePos + new Vector3(0f, 2.85f, pz + doorSide * 0.1f), new Vector3(pw + 0.4f, 0.14f, 2.6f), trim, false, Surface.Paint);
                Box("Porch Rail", basePos + new Vector3(pw * 0.3f, 0.9f, pz + doorSide * 0.95f), new Vector3(pw * 0.35f, 0.08f, 0.08f), trim, false, Surface.Paint);
                if (hash % 5 == 0)
                    Box("Porch Chair", basePos + new Vector3(-pw * 0.3f, 0.75f, pz), new Vector3(0.6f, 0.7f, 0.6f), new Color(0.75f, 0.75f, 0.72f), false, Surface.Paint);
            }
            Color roofCol = HouseStyle.Roofs[(hash >> 4) % HouseStyle.Roofs.Length];
            if (dist == District.Hood && hash % 4 == 1)
                TagWalls(basePos, w, d, hash >> 5);
            if (dist == District.Hood || dist == District.Docks)
                StreetGrit.DressStreetWalls(R, basePos, w, d, Vector3.back, hash, false);
            if (hip)
            {
                // the soffit under the overhang, so from the street the roof sits on the walls instead of
                // floating (the slopes are one-sided and vanish when seen from below the eave line)
                Box("Eaves", basePos + Vector3.up * (h + 0.06f), new Vector3(w + 1.2f, 0.14f, d + 1.2f), trim, false, Surface.Paint);
                Box("Fascia Board", basePos + Vector3.up * (h + 0.2f), new Vector3(w + 1.25f, 0.16f, d + 1.25f), Color.Lerp(trim, Color.white, 0.4f), false, Surface.Paint);
                if (sub)
                {
                    // gutters along both eaves and a downpipe at two corners
                    Color gut = Color.Lerp(trim, Color.white, 0.6f);
                    for (int g = -1; g <= 1; g += 2)
                        Box("Gutter", basePos + new Vector3(0f, h + 0.18f, g * (d * 0.5f + 0.68f)), new Vector3(w + 1.3f, 0.14f, 0.14f), gut, false, Surface.Paint);
                    for (int g = -1; g <= 1; g += 2)
                    {
                        Box("Downpipe", basePos + new Vector3(g * (w * 0.5f + 0.08f), h * 0.5f, g * (d * 0.5f + 0.08f)), new Vector3(0.1f, h, 0.1f), gut, false, Surface.Paint);
                        Box("Downpipe Elbow", basePos + new Vector3(g * (w * 0.5f + 0.08f), h + 0.1f, g * (d * 0.5f + 0.38f)), new Vector3(0.1f, 0.1f, 0.6f), gut, false, Surface.Paint);
                    }
                }
                bool turned = d > w;
                // suburban roofs pitch steeper so they read from the pavement
                float rise = (dist == District.Suburbs ? 0.62f : 0.42f) * Mathf.Min(w, d) * 0.5f + 0.6f;
                if (dist == District.Suburbs && hash % 3 == 0)
                {
                    Vector3 ch = basePos + new Vector3(w * 0.3f, h + rise * 0.5f + 0.6f, d * 0.12f);
                    Box("Chimney", ch, new Vector3(0.95f, rise + 1.2f, 0.95f), new Color(0.55f, 0.32f, 0.24f), false, Surface.FacadeBrick, 0.3f, 0.6f);
                    Box("Chimney Cap", ch + Vector3.up * (rise * 0.5f + 0.65f), new Vector3(1.15f, 0.12f, 1.15f), ConcreteC, false, Surface.Concrete);
                }
                GameObject roof = MeshBuilder.Part("Roof", R, Roof(turned ? d : w, turned ? w : d, rise), Prims.Mat(roofCol, Surface.RoofTile), basePos + Vector3.up * h);
                if (turned) roof.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            }
            else
                Box("Parapet", basePos + Vector3.up * (h + 0.2f), new Vector3(w + 0.2f, 0.4f, d + 0.2f), trim, false, Surface.Concrete);
            WorldMap.Count(dist);
        }

        /// <summary>A run of see-through chain-link fence between two points on one axis.</summary>
        static void Chain(Vector3 a, Vector3 b)
        {
            float len = Vector3.Distance(a, b);
            if (len < 1f) return;
            bool alongX = Mathf.Abs(b.x - a.x) > Mathf.Abs(b.z - a.z);
            Vector3 mid = (a + b) * 0.5f;
            GameObject mesh = Box("Chain Link", mid + Vector3.up * 0.95f, alongX ? new Vector3(len, 1.8f, 0.01f) : new Vector3(0.01f, 1.8f, len), Color.white, false);
            var r = mesh.GetComponent<Renderer>();
            r.sharedMaterial = HouseStyle.ChainMaterial;
            var block = new MaterialPropertyBlock();
            block.SetVector("_MainTex_ST", new Vector4(len / 0.9f, 1.8f / 0.9f, 0f, 0f));
            r.SetPropertyBlock(block);
            Box("Fence Rail", mid + Vector3.up * 1.88f, alongX ? new Vector3(len, 0.05f, 0.05f) : new Vector3(0.05f, 0.05f, len), MetalC, false, Surface.Paint);
            int posts = Mathf.Max(1, Mathf.RoundToInt(len / 2.6f));
            for (int i = 0; i <= posts; i++)
                Box("Fence Post", Vector3.Lerp(a, b, i / (float)posts) + Vector3.up * 0.95f, new Vector3(0.07f, 1.9f, 0.07f), MetalC, false, Surface.Paint);
        }

        static void WoodFence(Vector3 a, Vector3 b)
        {
            float len = Vector3.Distance(a, b);
            if (len < 1f) return;
            bool alongX = Mathf.Abs(b.x - a.x) > Mathf.Abs(b.z - a.z);
            Vector3 mid = (a + b) * 0.5f;
            Color wood = new Color(0.55f, 0.45f, 0.34f);
            foreach (float y in new[] { 0.5f, 1.0f })
                Box("Fence Rail", mid + Vector3.up * y, alongX ? new Vector3(len, 0.1f, 0.06f) : new Vector3(0.06f, 0.1f, len), wood, false, Surface.Wood, len / 1.6f, 0.1f);
            int posts = Mathf.Max(1, Mathf.RoundToInt(len / 3f));
            for (int i = 0; i <= posts; i++)
                Box("Fence Post", Vector3.Lerp(a, b, i / (float)posts) + Vector3.up * 0.6f, new Vector3(0.12f, 1.2f, 0.12f), wood, false, Surface.Wood, 0.1f, 0.75f);
        }

        static void SprayShop(District d, Vector3 basePos, Vector3 o, int hash)
        {
            float width = 18f, depth = 14f, h = 6f;
            Vector3 size = Dim(o, width, h, depth);
            Building(d, basePos, size.x, size.z, h, new Color(0.82f, 0.80f, 0.74f), Surface.Stucco, null, hash);
            Vector3 front = basePos + o * (depth * 0.5f);
            Box("Spray Door", front + o * 0.05f + Vector3.up * 2.2f, Dim(o, 8f, 4.4f, 0.1f), new Color(0.35f, 0.36f, 0.38f), false, Surface.Paint);
            Grit.StoreSign(R, "Spray", front + o * 0.2f + Vector3.up * 5.0f, 7f, o);
            WorldMap.Brands.Add("Spray");
        }

        static void Safehouse(District d, Vector3 basePos, Vector3 o)
        {
            float width = 14f, depth = 12f, h = 6.2f;
            Vector3 size = Dim(o, width, h, depth);
            Building(d, basePos, size.x, size.z, h, new Color(0.72f, 0.66f, 0.56f), Surface.Stucco, null, 4);
            Vector3 front = basePos + o * (depth * 0.5f);
            Vector3 side = Vector3.Cross(Vector3.up, o);
            Box("Garage Door", front + o * 0.05f + side * 3f + Vector3.up * 1.4f, Dim(o, 4.2f, 2.8f, 0.1f), new Color(0.6f, 0.6f, 0.62f), false, Surface.Paint);
            Box("Door", front + o * 0.06f - side * 3.5f + Vector3.up * 1.1f, Dim(o, 1.1f, 2.2f, 0.1f), DoorC, false);
            Grit.StoreSign(R, "Safehouse", front + o * 0.2f + Vector3.up * 3.8f, 6f, o);
            WorldMap.Safehouses.Add(front + o * 2.5f + Vector3.up * 0.1f);
            WorldMap.Brands.Add("Safehouse");
        }
    }
}
