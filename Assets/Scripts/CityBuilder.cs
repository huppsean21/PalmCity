using System.Collections.Generic;
using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// Builds the island city from code: beach, water, a grid of roads, pastel buildings and
    /// palm trees. The same seed always produces the same city, which online play relies on.
    /// </summary>
    public class CityBuilder
    {
        public const int Blocks = 9;   // round 8: a bigger downtown (was 7); odd, so road centres stay at +-37, +-111 ...
        public const float BlockSize = 60f;
        public const float RoadWidth = 14f;
        public const float CurbHeight = 0.2f;
        public const float BeachWidth = 70f;

        public static float CitySize => Blocks * BlockSize + (Blocks + 1) * RoadWidth;

        public struct SpawnPoint
        {
            public Vector3 position;
            public Quaternion rotation;
        }

        public Vector3 PlayerSpawn { get; private set; }
        public readonly List<SpawnPoint> CarSpawns = new List<SpawnPoint>();
        public readonly List<Vector3> HouseDoors = new List<Vector3>();
        public static int TreeCount { get; private set; }
        /// <summary>Which downtown tower silhouettes were built (1 wedding cake, 2 diamond top, 3 octagon).</summary>
        public static readonly HashSet<int> TowerFormsUsed = new HashSet<int>();
        int m_seed;

        static readonly Color Leaf = new Color(0.20f, 0.44f, 0.16f);
        static readonly Color LeafLight = new Color(0.30f, 0.52f, 0.20f);
        // dry, sun-bleached grass and dusty paving: the photographed textures carry the detail, these only tint them
        static readonly Color Lawn = new Color(0.80f, 0.80f, 0.60f);

        static readonly Color Asphalt = new Color(0.27f, 0.27f, 0.28f);
        static readonly Color Sidewalk = new Color(0.80f, 0.78f, 0.73f);
        static readonly Color Sand = new Color(0.90f, 0.82f, 0.66f);
        static readonly Color Water = new Color(0.04f, 0.22f, 0.30f);
        static readonly Color Grass = new Color(0.42f, 0.60f, 0.32f);   // the Grass.jpg photo is bleached (mean 0.79,0.81,0.62), so the old 0.74,0.78,0.56 tint gave a flat mustard lawn; this lands near 0.33,0.49,0.20: park green
        static readonly Color Line = new Color(0.90f, 0.74f, 0.20f);
        static readonly Color Trunk = new Color(0.52f, 0.42f, 0.30f);
        static readonly Color Frond = new Color(0.16f, 0.44f, 0.14f);
        static readonly Color RoofColor = new Color(0.50f, 0.49f, 0.47f);

        // sun-faded stucco: dusty creams, tans, clay and a few washed-out pastels, the colours of early-90s Los Angeles
        static readonly Color[] Walls =
        {
            new Color(0.86f, 0.82f, 0.72f), new Color(0.80f, 0.74f, 0.62f), new Color(0.74f, 0.73f, 0.70f),
            new Color(0.84f, 0.70f, 0.60f), new Color(0.66f, 0.72f, 0.66f), new Color(0.86f, 0.78f, 0.58f),
            new Color(0.68f, 0.70f, 0.74f), new Color(0.78f, 0.62f, 0.50f), new Color(0.82f, 0.80f, 0.74f),
        };

        /// <summary>Old brick: a few colours close to white so the brick's own red shows through.</summary>
        static readonly Color[] BrickTints =
        {
            new Color(0.95f, 0.92f, 0.88f), new Color(0.82f, 0.80f, 0.78f), new Color(0.98f, 0.86f, 0.76f),
            new Color(0.76f, 0.66f, 0.60f), new Color(0.90f, 0.80f, 0.70f), new Color(0.70f, 0.70f, 0.72f),
        };

        /// <summary>World position of the south-west corner of block (bx, bz).</summary>
        public static Vector3 BlockOrigin(int bx, int bz)
        {
            float half = CitySize * 0.5f;
            return new Vector3(-half + RoadWidth + bx * (BlockSize + RoadWidth), 0f,
                -half + RoadWidth + bz * (BlockSize + RoadWidth));
        }

        /// <summary>Centre line of road number i (0..Blocks), along either axis.</summary>
        public static float RoadCentre(int i)
        {
            return -CitySize * 0.5f + RoadWidth * 0.5f + i * (BlockSize + RoadWidth);
        }

        public Transform Build(int seed)
        {
            CityKit.Reset();
            Grit.Reset();
            StreetGrit.Reset();
            HouseStyle.Reset();
            m_seed = seed;
            DetailCount = 0;
            var rng = new System.Random(seed);
            Transform root = new GameObject("City").transform;
            TreeCount = 0;
            TowerFormsUsed.Clear();
            StreetLights.Reset();
            NightLights.Reset();
            StreetLife.Reset();
            StyledFacades = 0;
            CoreTowers = TallTowers = Plazas = Garages = Landmarks = SlimTowers = ConcreteTowers = GarageCars = TowerBands = 0;
            StorefrontKit.ResetCounts();
            FacadeKit.ResetCounts();
            PlazaSpots.Clear(); GarageSpots.Clear();
            TallestTower = 0f;
            Foliage.Reset();
            GrassRenderer.Reset();
            RoadNet.Reset();
            var core = new StreetGrid { name = "Downtown", district = District.Downtown, road = RoadWidth, curb = CurbHeight, signals = true,
                parkBx = Blocks / 2, parkBz = Blocks / 2, xs = new float[Blocks + 1], zs = new float[Blocks + 1] };
            for (int i = 0; i <= Blocks; i++) { core.xs[i] = RoadCentre(i); core.zs[i] = RoadCentre(i); }
            RoadNet.Add(core);
            TrafficSignals.Reset();

            float size = CitySize;
            float island = size + BeachWidth * 2f;

            // water, beach, asphalt base (top of asphalt is y = 0)
            GameObject sea = Prims.Box("Water", root, new Vector3(0f, -2.5f, 0f), new Vector3(10000f, 1f, 10000f), Water, false, Surface.Water);
            Shader waterShader = Resources.Load<Shader>("Shaders/Water");
            if (waterShader != null && waterShader.isSupported)
                sea.GetComponent<Renderer>().sharedMaterial = new Material(waterShader) { name = "Sea", color = Water };
            // what a swimmer sees looking up: a rippling teal mirror with Snell's window of sky above him
            // (the sea block's own faces are not drawn from inside or below)
            Shader underShader = Resources.Load<Shader>("Shaders/WaterUnder");
            if (underShader != null && underShader.isSupported)
            {
                GameObject under = GameObject.CreatePrimitive(PrimitiveType.Quad);
                under.name = "Water Underside";
                if (Application.isPlaying) Object.Destroy(under.GetComponent<Collider>()); else Object.DestroyImmediate(under.GetComponent<Collider>());
                under.transform.SetParent(sea.transform.parent, false);
                under.transform.position = new Vector3(0f, PalmCity.Water.SeaLevel - 0.005f, 0f);
                under.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
                under.transform.localScale = new Vector3(4000f, 4000f, 1f);
                var ur = under.GetComponent<MeshRenderer>();
                ur.sharedMaterial = new Material(underShader) { name = "Sea Underside" };
                ur.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                ur.receiveShadows = false;
            }
            GameObject beach = Prims.Box("Beach", root, new Vector3(0f, -1.05f, 0f), new Vector3(island, 2f, island), Sand, true, Surface.Sand, island / 6f, island / 6f);
            Scenery.DressBeach(root, beach, island, Sand);
            Scenery.PlantBeach(root, size, island, seed);
            Prims.Box("Asphalt", root, new Vector3(0f, -0.5f, 0f), new Vector3(size, 1f, size), Asphalt, true, Surface.Asphalt, size / 5f, size / 5f);

            // dry hills across the water fade into the smog (own random numbers)
            Scenery.BuildHills(root, seed, 2050f, 3400f, 2.4f, true);

            BuildRoads(root);

            int mid = Blocks / 2;

            for (int bx = 0; bx < Blocks; bx++)
            {
                for (int bz = 0; bz < Blocks; bz++)
                {
                    Vector3 origin = BlockOrigin(bx, bz);
                    Vector3 centre = origin + new Vector3(BlockSize * 0.5f, 0f, BlockSize * 0.5f);

                    Transform block = new GameObject($"Block {bx},{bz}").transform;
                    block.SetParent(root, false);
                    block.position = centre;

                    bool park = (bx == mid && bz == mid) || rng.Next(100) < 8;

                    Prims.Box("Sidewalk", block, new Vector3(0f, CurbHeight * 0.5f, 0f),
                        new Vector3(BlockSize, CurbHeight, BlockSize), park ? Grass : Sidewalk, true,
                        park ? Surface.Grass : Surface.Concrete, BlockSize / (park ? 5f : 4f), BlockSize / (park ? 5f : 4f));

                    int dist = Tier(Mathf.Max(Mathf.Abs(bx - mid), Mathf.Abs(bz - mid)));

                    if (park)
                    {
                        BuildPark(block, rng);
                        if (bx == mid && bz == mid)
                            StreetLife.BuildParkStrips(block, CurbHeight);
                    }
                    else
                    {
                        // homes on the edge of town sit on lawns
                        if (dist >= 3)
                            Prims.Box("Lawn", block, new Vector3(0f, CurbHeight + 0.01f, 0f),
                                new Vector3(BlockSize - 9f, 0.02f, BlockSize - 9f), Lawn, false, Surface.Grass, 10f, 10f);
                        if (dist >= 3)
                            GrassRenderer.AddArea(block.position + Vector3.up * (CurbHeight + 0.02f), BlockSize - 9.5f, BlockSize - 9.5f, 0.5f, 0.38f);

                        BuildBuildings(block, rng, bx, bz, mid);
                        BuildStreetTrees(block, rng, dist);
                    }

                    BuildPalms(block, rng);
                    BuildLamps(block);
                    BuildFurniture(block, rng, park, dist);
                    BuildStreetDetail(block, bx, bz, park, dist);
                    StreetLife.BlockClutter(block, bx, bz, park ? 99 : dist, BlockSize, bx < Blocks - 1 ? BlockSize + RoadWidth : 0f, CurbHeight);
                    // small things cast no shadows and are not drawn from far away: it keeps the game fast
                    Transform detail = block.Find("Street Detail");
                    if (detail != null)
                    {
                        Renderer[] small = detail.GetComponentsInChildren<Renderer>();
                        foreach (Renderer r in small)
                            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        LODGroup lod = detail.gameObject.AddComponent<LODGroup>();
                        lod.SetLODs(new[] { new LOD(0.35f, small) });
                        lod.RecalculateBounds();
                    }
                }
            }

            // the central park is where players start
            PlayerSpawn = new Vector3(0f, CurbHeight + 0.1f, 0f);

            // parked cars along the roads, on the right-hand lane
            for (int i = 0; i <= Blocks; i++)
            {
                float c = RoadCentre(i);
                for (int b = 0; b < Blocks; b++)
                {
                    if (rng.Next(100) >= 45)
                        continue;

                    float along = BlockOrigin(b, 0).x + BlockSize * (0.25f + 0.5f * (float)rng.NextDouble());
                    bool alongX = rng.Next(2) == 0;
                    CarSpawns.Add(alongX
                        // tight to the kerb (0.36 of the road from its centre), so a parked car never pokes into the driving lane
                        ? new SpawnPoint { position = new Vector3(along, 0.1f, c - RoadWidth * 0.36f), rotation = Quaternion.Euler(0f, 90f, 0f) }
                        : new SpawnPoint { position = new Vector3(c + RoadWidth * 0.36f, 0.1f, along), rotation = Quaternion.identity });
                }
            }

            // one car right next to the spawn park
            CarSpawns.Insert(0, new SpawnPoint
            {
                position = new Vector3(0f, 0.1f, -BlockSize * 0.5f - RoadWidth * 0.3f),
                rotation = Quaternion.Euler(0f, 90f, 0f),
            });

            // the rest of the map: districts, bridges and the highway loop round the old city
            WorldBuilder.Build(root, seed, this);
            Sea.BakeShore();   // after every island and road exists: the water shader reads it for shallows and surf
            // feature/movement's swimming reads the water through these providers: plug in feature/world's sea
            // (its shelf and island shores), and tell the world the player can swim (no more deep-water respawn)
            PalmCity.Water.SurfaceProvider = p => Sea.IsWater(p) ? Sea.Level : (float?)null;
            PalmCity.Water.BedProvider = Sea.GroundAt;
            Sea.PlayerCanSwim = true;

            return root;
        }

        /// <summary>Marked road surfaces between junctions, and zebra crossings at every junction.</summary>
        void BuildRoads(Transform root)
        {
            Transform roads = new GameObject("Roads").transform;
            roads.SetParent(root, false);
            float tile = BlockSize / 12f;   // one dash and one gap every 12 metres

            for (int i = 0; i <= Blocks; i++)
            {
                float c = RoadCentre(i);
                for (int b = 0; b < Blocks; b++)
                {
                    float along = BlockOrigin(b, 0).x + BlockSize * 0.5f;

                    // a road running east-west: the texture's length must follow x, so the strip is turned
                    Prims.Box("Road", roads, new Vector3(along, 0.011f, c), new Vector3(RoadWidth, 0.02f, BlockSize),
                        Color.white, false, Surface.Road, 1f, tile).transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
                    Prims.Box("Road", roads, new Vector3(c, 0.011f, along), new Vector3(RoadWidth, 0.02f, BlockSize),
                        Color.white, false, Surface.Road, 1f, tile);
                }
            }

            // crossings sit just outside each junction, on every arm that leads to a block
            float stripes = (RoadWidth - 1.6f) / 1.1f;
            float offset = RoadWidth * 0.5f + 2.2f;
            for (int i = 0; i <= Blocks; i++)
            {
                for (int j = 0; j <= Blocks; j++)
                {
                    float x = RoadCentre(i), z = RoadCentre(j);
                    var size = new Vector3(3f, 0.02f, RoadWidth - 1.6f);

                    if (i < Blocks) Prims.Box("Crossing", roads, new Vector3(x + offset, 0.016f, z), size, Color.white, false, Surface.Crosswalk, 1f, stripes);
                    if (i > 0) Prims.Box("Crossing", roads, new Vector3(x - offset, 0.016f, z), size, Color.white, false, Surface.Crosswalk, 1f, stripes);
                    if (j < Blocks) Prims.Box("Crossing", roads, new Vector3(x, 0.016f, z + offset), size, Color.white, false, Surface.Crosswalk, 1f, stripes)
                        .transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
                    if (j > 0) Prims.Box("Crossing", roads, new Vector3(x, 0.016f, z - offset), size, Color.white, false, Surface.Crosswalk, 1f, stripes)
                        .transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
                }
            }
        }

        internal static readonly Color[] Awnings =
        {
            new Color(0.56f, 0.16f, 0.14f), new Color(0.16f, 0.36f, 0.36f), new Color(0.70f, 0.56f, 0.22f),
            new Color(0.18f, 0.22f, 0.34f), new Color(0.20f, 0.34f, 0.22f), new Color(0.78f, 0.76f, 0.70f),
        };

        static readonly Color[] ConcreteTints =
        {
            new Color(0.80f, 0.74f, 0.62f), new Color(0.72f, 0.70f, 0.66f), new Color(0.84f, 0.78f, 0.66f),
            new Color(0.62f, 0.62f, 0.60f), new Color(0.76f, 0.68f, 0.56f), new Color(0.68f, 0.66f, 0.62f),
        };

        static readonly Color[] GlassTints =
        {
            new Color(0.80f, 0.92f, 1.00f), new Color(0.78f, 1.00f, 0.92f), new Color(1.00f, 0.90f, 0.74f), new Color(0.90f, 0.92f, 0.96f),
            new Color(0.70f, 0.78f, 0.84f), new Color(0.86f, 0.86f, 0.80f), new Color(0.62f, 0.70f, 0.70f),
        };

        /// <summary>A roof that slopes on all four sides, with tile coordinates in metres.</summary>
        internal static Mesh HipRoofMesh(float w, float d, float rise, float overhang) => HipRoof(w, d, rise, overhang);

        static Mesh HipRoof(float w, float d, float rise, float overhang)
        {
            // built with the ridge along x; the caller turns it when the house is deeper than it is wide
            float a = w * 0.5f + overhang, b = d * 0.5f + overhang;
            float ridge = Mathf.Max(0.01f, a - b);
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            const float tileSize = 2.4f;

            void Face(params Vector3[] pts)
            {
                Vector3 normal = Vector3.Cross(pts[1] - pts[0], pts[2] - pts[0]).normalized;
                bool flip = normal.y < 0f;
                if (flip) normal = -normal;

                Vector3 eave = (pts[1] - pts[0]).normalized;
                int first = v.Count;
                foreach (Vector3 p in pts)
                {
                    Vector3 rel = p - pts[0];
                    float along = Vector3.Dot(rel, eave);
                    float up = (rel - eave * along).magnitude;
                    v.Add(p); n.Add(normal); uv.Add(new Vector2(along / tileSize, up / tileSize));
                }
                for (int i = 1; i < pts.Length - 1; i++)
                {
                    if (flip) { t.Add(first); t.Add(first + i + 1); t.Add(first + i); }
                    else { t.Add(first); t.Add(first + i); t.Add(first + i + 1); }
                }
            }

            var r0 = new Vector3(-ridge, rise, 0f);
            var r1 = new Vector3(ridge, rise, 0f);
            Face(new Vector3(-a, 0f, -b), new Vector3(a, 0f, -b), r1, r0);
            Face(new Vector3(a, 0f, b), new Vector3(-a, 0f, b), r0, r1);
            Face(new Vector3(a, 0f, -b), new Vector3(a, 0f, b), r1);
            Face(new Vector3(-a, 0f, b), new Vector3(-a, 0f, -b), r0);

            var mesh = new Mesh { name = "Hip Roof" };
            mesh.SetVertices(v);
            mesh.SetNormals(n);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(t, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        void RoofClutter(Transform block, System.Random rng, float cx, float top, float cz, float w, float d, float h)
        {
            Color metal = new Color(0.62f, 0.63f, 0.64f);
            int units = 1 + rng.Next(3);
            for (int i = 0; i < units; i++)
            {
                float ux = cx + ((float)rng.NextDouble() - 0.5f) * (w - 3f), uz = cz + ((float)rng.NextDouble() - 0.5f) * (d - 3f);
                Prims.Box("AC Unit", block, new Vector3(ux, top + 0.6f, uz), new Vector3(1.8f, 1.1f, 1.2f), metal, false, Surface.Paint);
            }

            if (h > 14f)
                Prims.Box("Stairhead", block, new Vector3(cx + w * 0.22f, top + 1.5f, cz - d * 0.2f), new Vector3(3.2f, 2.9f, 2.6f), RoofColor, false, Surface.Concrete, 1f, 1f);

            if (h > 42f)
            {
                float mast = 7f + 6f * (float)rng.NextDouble();
                Prims.Make(PrimitiveType.Cylinder, "Mast", block, new Vector3(cx - w * 0.2f, top + mast * 0.5f, cz + d * 0.2f),
                    new Vector3(0.12f, mast * 0.5f, 0.12f), metal, false, Surface.Paint);
            }
        }

        void BuildBuildings(Transform block, System.Random rng, int bx, int bz, int mid)
        {
            // distance from the centre decides what gets built: towers, mid-rise, then houses
            int raw = Mathf.Max(Mathf.Abs(bx - mid), Mathf.Abs(bz - mid));
            int dist = Tier(raw);
            // a few landmark towers in the inner ring: one broad tower filling the whole block, the tallest in town (Los Santos style)
            bool landmark = raw == 1 && HouseStyle.Hash(bx, bz, 321) % 2u == 0u;
            float maxHeight = dist <= 1 ? 74f : dist == 2 ? 28f : 6.8f;
            float minHeight = dist <= 1 ? 26f : dist == 2 ? 10f : 3.4f;

            float margin = 5f;
            float lot = (BlockSize - margin * 2f) * 0.5f;
            float baseY = CurbHeight;

            for (int ix = 0; ix < 2; ix++)
            {
                for (int iz = 0; iz < 2; iz++)
                {
                    bool isLandmark = landmark && ix == 0 && iz == 0;
                    if (landmark && !isLandmark) continue;       // the landmark covers the whole block
                    if (!isLandmark && rng.Next(100) < 12)
                    {
                        // empty lot: bare dirt behind plywood hoarding covered in posters (own random numbers, so the rest of the city is unchanged)
                        Grit.EmptyLot(block, new Vector3(-BlockSize * 0.5f + margin + lot * (ix + 0.5f), baseY, -BlockSize * 0.5f + margin + lot * (iz + 0.5f)),
                            lot - 1f, ix == 0 ? -1 : 1, iz == 0 ? -1 : 1, bx * 101 + bz * 37 + ix * 7 + iz * 3);
                        continue;
                    }

                    bool house = dist >= 3;
                    // the high-rise core breathes: some lots are open plazas, some are multi-storey car parks (decided from the lot)
                    if (!house && dist <= 1 && !isLandmark)
                    {
                        uint use = HouseStyle.Hash(bx * 2 + ix, bz * 2 + iz, 5150) % 100u;
                        Vector3 lc = new Vector3(-BlockSize * 0.5f + margin + lot * (ix + 0.5f), baseY, -BlockSize * 0.5f + margin + lot * (iz + 0.5f));
                        if (use < 9u) { Plaza(block, lc, lot, (int)HouseStyle.Hash(bx, bz, 77 + ix * 2 + iz)); continue; }
                        if (use < 22u) { Garage(block, lc, lot, iz == 0 ? -1f : 1f, (int)HouseStyle.Hash(bx, bz, 99 + ix * 2 + iz)); continue; }
                    }
                    float w = house ? 10f + 5f * (float)rng.NextDouble() : lot * (0.7f + 0.25f * (float)rng.NextDouble());
                    float d = house ? 9f + 5f * (float)rng.NextDouble() : lot * (0.7f + 0.25f * (float)rng.NextDouble());
                    float h = minHeight + (maxHeight - minHeight) * (float)rng.NextDouble();
                    // a real skyline: the downtown towers stretched by a factor from the lot (no extra random numbers,
                    // so everything else in the city comes out the same)
                    float cxOverride = float.NaN;
                    if (dist <= 1)
                    {
                        // Los Santos downtown: a compact cluster of chunky 100-200 m towers, tallest in the middle, a few
                        // wide landmarks; no needles (a tower is never more than ~6 times as tall as it is wide)
                        float f1 = (HouseStyle.Hash(bx * 2 + ix, bz * 2 + iz, 9191) % 1000u) / 1000f;
                        float f2 = (HouseStyle.Hash(bx * 2 + ix, bz * 2 + iz, 9292) % 1000u) / 1000f;
                        w = lot * (0.86f + 0.12f * f1);
                        d = lot * (0.86f + 0.12f * f2);
                        if (isLandmark)
                        {
                            w = lot * 2f * (0.80f + 0.08f * f2);
                            d = lot * 2f * (0.78f + 0.08f * f1);
                            h = 185f + 38f * f1;
                            cxOverride = 0f;
                            Landmarks++;
                        }
                        else
                        {
                            float lo = raw == 0 ? 110f : raw == 1 ? 95f : 55f, hi = raw <= 1 ? 175f : 130f;
                            h = Mathf.Min(lo + (hi - lo) * f1 * f1 * 0.6f + (hi - lo) * f2 * 0.4f, 6.0f * Mathf.Min(w, d));
                        }
                    }
                    Color color = Walls[rng.Next(Walls.Length)];

                    float cx = float.IsNaN(cxOverride) ? -BlockSize * 0.5f + margin + lot * (ix + 0.5f) : cxOverride;
                    float cz = float.IsNaN(cxOverride) ? -BlockSize * 0.5f + margin + lot * (iz + 0.5f) : 0f;
                    float doorSide = iz == 0 ? -1f : 1f;
                    float doorZ = cz + doorSide * d * 0.5f;

                    if (house)
                    {
                        // a downloaded house model if there is one for this lot, facing the nearer street
                        Color tint = rng.Next(100) < 70 ? Color.white : new Color(0.56f, 0.62f, 0.74f);
                        string kitHouse = "City/Suburban/building-type-" + (char)('a' + Mathf.Abs(bx * 7 + bz * 13 + ix * 3 + iz * 5) % 21);
                        // every lot its own: a palette no neighbour has, a kit model or a built house, its own yard
                        int gx = bx * 2 + ix, gz = bz * 2 + iz;
                        uint style = HouseStyle.Hash(gx, gz, m_seed * 31 + 7);
                        bool built = style % 100u < 35u;
                        Vector3 lotCentre = new Vector3(cx, baseY, cz);
                        HouseStyle.Lot look = HouseStyle.Choose(gx, gz, built ? "built" : kitHouse, built, m_seed, block.position + lotCentre, doorSide);
                        if (built)
                        {
                            Vector3 builtSize = HouseStyle.BuildHouse(block, look, lotCentre, w, d, doorSide, style);
                            HouseStyle.DressYard(block, look, lotCentre, lot, builtSize, doorSide, style >> 3);
                            HouseDoors.Add(block.position + new Vector3(cx, baseY, cz + doorSide * (d * 0.5f + 1.5f)));
                            continue;
                        }
                        GameObject kitGo = CityKit.Place(block, kitHouse, lotCentre, w + 3f, d + 3f, doorSide > 0f ? 0f : 180f, out Vector3 kitSize);
                        if (kitGo != null)
                        {
                            // taller or squatter than the stock model, repainted in this lot's palette
                            float stretch = 0.92f + 0.12f * ((style >> 20) % 4u);
                            Vector3 ks = kitGo.transform.localScale;
                            kitGo.transform.localScale = new Vector3(ks.x, ks.y * stretch, ks.z);
                            HouseStyle.PaintKit(kitGo, look);
                            HouseStyle.DressYard(block, look, lotCentre, lot, kitSize, doorSide, style >> 3);
                            HouseDoors.Add(block.position + new Vector3(cx, baseY, cz + doorSide * (kitSize.z * 0.5f + 1.2f)));
                            continue;
                        }

                        // otherwise: a one or two storey home with a tiled roof and a porch
                        GameObject walls = Prims.Box("House", block, new Vector3(cx, baseY + h * 0.5f, cz), new Vector3(w, h, d), color, true,
                            Surface.Facade, Mathf.Max(2f, Mathf.Round((w + d) * 0.5f / 3.4f)) / Prims.FacadeWindows,
                            Mathf.Max(1f, Mathf.Round(h / 3.2f)) / Prims.FacadeWindows);
                        walls.isStatic = true;

                        bool turned = d > w;
                        float rise = 0.42f * Mathf.Min(w, d) * 0.5f + 0.6f;
                        GameObject roof = MeshBuilder.Part("Roof", block, HipRoof(turned ? d : w, turned ? w : d, rise, 0.7f),
                            Prims.Mat(tint, Surface.RoofTile), new Vector3(cx, baseY + h, cz));
                        if (turned)
                            roof.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);

                        Prims.Box("Door", block, new Vector3(cx, baseY + 1.1f, doorZ), new Vector3(1.1f, 2.2f, 0.16f), new Color(0.30f, 0.20f, 0.14f), false);
                        Prims.Box("Porch", block, new Vector3(cx, baseY + 0.1f, doorZ + doorSide * 0.9f), new Vector3(3f, 0.2f, 1.8f), Sidewalk, false, Surface.Concrete, 1f, 1f);
                        Prims.Box("Porch Roof", block, new Vector3(cx, baseY + 2.6f, doorZ + doorSide * 0.9f), new Vector3(3.4f, 0.14f, 2.1f), color, false);
                        for (int post = -1; post <= 1; post += 2)
                            Prims.Box("Post", block, new Vector3(cx + post * 1.5f, baseY + 1.3f, doorZ + doorSide * 1.7f), new Vector3(0.14f, 2.6f, 0.14f), Color.white, false);

                        HouseDoors.Add(block.position + new Vector3(cx, baseY, doorZ + doorSide * 1.5f));
                        continue;
                    }

                    bool glassTower = dist <= 1 && rng.Next(100) < 50;
                    Surface skin = glassTower ? Surface.FacadeGlass : Surface.Facade;
                    if (glassTower)
                        color = GlassTints[rng.Next(GlassTints.Length)];
                    // about a third of the older blocks are brick (decided from the lot, not the shared random numbers)
                    int lotHash = Mathf.Abs(bx * 73 + bz * 151 + ix * 31 + iz * 17);
                    if (!glassTower && lotHash % 3 == 0)
                    {
                        skin = Surface.FacadeBrick;
                        color = BrickTints[lotHash % BrickTints.Length];
                    }
                    // Los Santos downtown is mostly tan and grey concrete with some glass, not a wall of blue glass
                    // (decided from the lot after the shared random numbers are drawn, so the rest of the city is unchanged)
                    bool concrete = false;
                    uint mixHash = HouseStyle.Hash(bx * 2 + ix, bz * 2 + iz, 4747) % 100u;
                    if (dist <= 1 && skin != Surface.FacadeBrick && mixHash < 45u)
                    {
                        concrete = true;
                        glassTower = false;
                        skin = Surface.Facade;
                        color = ConcreteTints[(int)(mixHash % (uint)ConcreteTints.Length)];
                        ConcreteTowers++;
                    }
                    // never the same skin and colour as a neighbouring building
                    color = HouseStyle.DistinctBuilding(bx * 2 + ix, bz * 2 + iz, skin, color,
                        skin == Surface.FacadeGlass ? GlassTints : skin == Surface.FacadeBrick ? BrickTints : concrete ? ConcreteTints : Walls);

                    // tall buildings step in part-way up
                    bool stepped = h > 34f;
                    float lowerH = stepped ? h * (0.55f + 0.15f * (float)rng.NextDouble()) : h;

                    float TileX(float width) => glassTower ? Mathf.Max(1f, Mathf.Round(width / 1.7f)) / 4f
                        : Mathf.Max(1f, Mathf.Round(width / 3.4f)) / Prims.FacadeWindows;
                    float TileY(float height) => glassTower ? Mathf.Max(1f, Mathf.Round(height / 3.4f)) / 4f
                        : Mathf.Max(1f, Mathf.Round(height / 3.2f)) / Prims.FacadeWindows;

                    // Blender shopfronts with a real interior on the street side of downtown and midtown lots: the tower body
                    // starts above the shop storey and a solid core fills the ground floor behind the shops
                    float streetSide = iz == 0 ? -1f : 1f;
                    bool shopLot = dist <= 2 && w >= 9f && d >= 12f && lowerH > 8f && StorefrontKit.Loaded > 0;
                    const float shopH = 4.2f;
                    GameObject body = shopLot
                        ? Prims.Box("Building", block, new Vector3(cx, baseY + shopH + (lowerH - shopH) * 0.5f, cz), new Vector3(w, lowerH - shopH, d),
                            color, true, skin, TileX((w + d) * 0.5f), TileY(lowerH - shopH))
                        : Prims.Box("Building", block, new Vector3(cx, baseY + lowerH * 0.5f, cz), new Vector3(w, lowerH, d),
                            color, true, skin, TileX((w + d) * 0.5f), TileY(lowerH));
                    if (shopLot)
                    {
                        float coreD = d - StorefrontKit.InteriorDepth;
                        Prims.Box("Ground Core", block, new Vector3(cx, baseY + shopH * 0.5f, cz - streetSide * StorefrontKit.InteriorDepth * 0.5f),
                            new Vector3(w, shopH, coreD), Shade(color, 0.9f), true, Surface.Concrete, 2f, 1f);
                    }
                    body.isStatic = true;
                    int lightHash = (int)(HouseStyle.Hash(bx * 2 + ix, bz * 2 + iz, 4242) & 0x7fffffff);   // well mixed, unlike lotHash
                    StyleFacade(body, lightHash, glassTower ? GlassGlow : OfficeGlow);
                    // ledges, window AC units, a drainpipe, a dirty plinth (not over the shopfronts) and sometimes a wall ad
                    FacadeKit.Dress(block, new Vector3(cx, baseY + (shopLot ? shopH : 0f), cz), w, d, lowerH - (shopLot ? shopH : 0f), color, skin,
                        lightHash, new Vector3(0f, 0f, streetSide), !shopLot);
                    if (!glassTower)
                        StreetGrit.DressStreetWalls(block, new Vector3(cx, baseY, cz), w, d, new Vector3(0f, 0f, streetSide), lightHash, true);
                    Prims.Box("Parapet", block, new Vector3(cx, baseY + lowerH + 0.3f, cz), new Vector3(w + 0.8f, 0.6f, d + 0.8f), RoofColor, false, Surface.Asphalt, 4f, 4f);
                    if (!glassTower)
                    {
                        // a cornice band under the parapet, in a darker or paler shade per building
                        float shade = 0.62f + 0.12f * (lotHash % 4);
                        Prims.Box("Cornice", block, new Vector3(cx, baseY + lowerH - 0.25f, cz), new Vector3(w + 0.5f, 0.5f, d + 0.5f), color * shade, false, Surface.Concrete, 4f, 0.5f);
                    }

                    float top = baseY + lowerH + 0.6f;
                    float topW = w, topD = d;

                    // downtown skyline variety (from the lot, no shared random numbers): plain setback, a wedding-cake of
                    // three tiers, a diamond top turned 45 degrees, or an eight-sided upper tower
                    int form = dist <= 1 && stepped && h > 60f && !isLandmark ? (int)(HouseStyle.Hash(bx * 2 + ix, bz * 2 + iz, 8383) % 4u) : 0;
                    // the narrowest part each form would leave; no form may make a needle (same rule as the plain towers)
                    float formMin = form == 1 ? Mathf.Min(w, d) * 0.74f : form == 2 ? Mathf.Min(w, d) * 0.7f : form == 3 ? Mathf.Min(w, d) * 0.8f : Mathf.Min(w, d);
                    if (form != 0 && h / formMin > 7.2f) form = 0;
                    float slimMin = form == 0 ? -1f : formMin;
                    float ccx = cx, ccz = cz;
                    if (stepped && form == 0)
                    {
                        // downtown towers step in less, so the upper floors stay chunky from afar (no pencil tops)
                        float inset = dist <= 1 ? 0.84f : 0.72f;
                        topW = w * inset; topD = d * inset;
                        float upperH = h - lowerH;
                        GameObject upper = Prims.Box("Upper Floors", block, new Vector3(cx, baseY + lowerH + upperH * 0.5f, cz), new Vector3(topW, upperH, topD),
                            color, true, skin, TileX((topW + topD) * 0.5f), TileY(upperH));
                        StyleFacade(upper, lightHash >> 4, glassTower ? GlassGlow : OfficeGlow);
                        Prims.Box("Parapet", block, new Vector3(cx, baseY + h + 0.3f, cz), new Vector3(topW + 0.8f, 0.6f, topD + 0.8f), RoofColor, false, Surface.Asphalt, 4f, 4f);
                        top = baseY + h + 0.6f;
                    }
                    else if (stepped)
                    {
                        TowerFormsUsed.Add(form);
                        float upperH = h - lowerH;
                        if (form == 1)
                        {
                            // wedding cake: two more setbacks, each tier a little narrower and in a paler shade
                            float midH = upperH * 0.55f;
                            float w1 = w * 0.86f, d1 = d * 0.86f, w2 = w * 0.74f, d2 = d * 0.74f;
                            GameObject t1 = Prims.Box("Upper Floors", block, new Vector3(cx, baseY + lowerH + midH * 0.5f, cz), new Vector3(w1, midH, d1),
                                color, true, skin, TileX((w1 + d1) * 0.5f), TileY(midH));
                            StyleFacade(t1, lightHash >> 4, glassTower ? GlassGlow : OfficeGlow);
                            Prims.Box("Parapet", block, new Vector3(cx, baseY + lowerH + midH + 0.3f, cz), new Vector3(w1 + 0.8f, 0.6f, d1 + 0.8f), RoofColor, false, Surface.Asphalt, 4f, 4f);
                            float topH = upperH - midH;
                            GameObject t2 = Prims.Box("Top Floors", block, new Vector3(cx, baseY + lowerH + midH + topH * 0.5f, cz), new Vector3(w2, topH, d2),
                                Shade(color, 1.07f), true, skin, TileX((w2 + d2) * 0.5f), TileY(topH));
                            StyleFacade(t2, lightHash >> 8, glassTower ? GlassGlow : OfficeGlow);
                            topW = w2; topD = d2;
                        }
                        else if (form == 2)
                        {
                            // diamond top: the upper floors turned 45 degrees on the square base
                            float side = Mathf.Min(w, d) * 0.7f;
                            GameObject up = Prims.Box("Upper Floors", block, new Vector3(cx, baseY + lowerH + upperH * 0.5f, cz), new Vector3(side, upperH, side),
                                color, true, skin, TileX(side), TileY(upperH));
                            up.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
                            StyleFacade(up, lightHash >> 4, glassTower ? GlassGlow : OfficeGlow);
                            GameObject par = Prims.Box("Parapet", block, new Vector3(cx, baseY + h + 0.3f, cz), new Vector3(side + 0.8f, 0.6f, side + 0.8f), RoofColor, false, Surface.Asphalt, 4f, 4f);
                            par.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
                            topW = topD = side * 0.7f;   // what fits inside the turned square, for the crown and roof clutter
                        }
                        else
                        {
                            // octagon: a square and the same square turned 45 degrees, giving an eight-sided upper tower
                            float side = Mathf.Min(w, d) * 0.8f;
                            for (int k = 0; k < 2; k++)
                            {
                                GameObject oct = Prims.Box("Upper Floors", block, new Vector3(cx, baseY + lowerH + upperH * 0.5f, cz), new Vector3(side, upperH, side),
                                    color, true, skin, TileX(side * 0.6f), TileY(upperH));
                                oct.transform.localRotation = Quaternion.Euler(0f, k * 45f, 0f);
                                StyleFacade(oct, lightHash >> (4 + k), glassTower ? GlassGlow : OfficeGlow);
                                GameObject par = Prims.Box("Parapet", block, new Vector3(cx, baseY + h + 0.3f, cz), new Vector3(side + 0.6f, 0.6f, side + 0.6f), RoofColor, false, Surface.Asphalt, 4f, 4f);
                                par.transform.localRotation = Quaternion.Euler(0f, k * 45f, 0f);
                            }
                            topW = topD = side;
                        }
                        top = baseY + h + 0.6f;
                    }

                    // downtown towers: floor-group bands up the whole height, so the faces are not one flat window grid
                    // (concrete and brick get projecting ledges, glass gets dark spandrel bands and slim fins)
                    if (dist <= 1 && h > 40f)
                    {
                        float every = 12.8f + 3.2f * (HouseStyle.Hash(bx * 2 + ix, bz * 2 + iz, 5353) % 2u);
                        for (float by = every; by < h - 4f; by += every)
                        {
                            if (form != 0 && by > lowerH - 2f) break;   // the shaped tops carry their own lines
                            bool upperPart = stepped && by > lowerH;
                            float bw = upperPart ? topW : w, bd = upperPart ? topD : d;
                            if (glassTower)
                                Prims.Box("Spandrel", block, new Vector3(cx, baseY + by, cz), new Vector3(bw + 0.12f, 1.1f, bd + 0.12f),
                                    new Color(0.14f, 0.16f, 0.19f), false, Surface.Glass);
                            else
                                Prims.Box("Floor Ledge", block, new Vector3(cx, baseY + by, cz), new Vector3(bw + 0.5f, 0.35f, bd + 0.5f),
                                    Shade(color, 0.78f), false, Surface.Concrete, 4f, 0.5f);
                            TowerBands++;
                        }
                        if (glassTower)
                        {
                            // vertical fins at the corners and mid-faces catch the light and give the glass some relief
                            // start above the shop storey so the fins do not sit inside the shopfront side walls (they z-fought: 20 pairs)
                            float fh2 = stepped ? lowerH : h;
                            float finBase = shopLot ? shopH : 0f;
                            float finH = fh2 - finBase;
                            if (finH > 2f)
                            {
                                for (int fx = -1; fx <= 1; fx++)
                                    for (int fz = -1; fz <= 1; fz += 2)
                                    {
                                        Prims.Box("Fin", block, new Vector3(cx + fx * w * 0.5f, baseY + finBase + finH * 0.5f, cz + fz * (d * 0.5f + 0.15f)), new Vector3(0.35f, finH, 0.3f),
                                            new Color(0.55f, 0.58f, 0.62f), false, Surface.Paint);
                                        Prims.Box("Fin", block, new Vector3(cx + fz * (w * 0.5f + 0.15f), baseY + finBase + finH * 0.5f, cz + fx * d * 0.5f), new Vector3(0.3f, finH, 0.35f),
                                            new Color(0.55f, 0.58f, 0.62f), false, Surface.Paint);
                                    }
                            }
                        }
                    }
                    if (dist <= 1 && h > 60f)
                        top = Crown(block, ccx, top, ccz, topW, topD, h, color, skin, (int)(HouseStyle.Hash(bx * 2 + ix, bz * 2 + iz, 6161) & 0x7fffffff));
                    if (dist <= 1)
                    {
                        CoreTowers++;
                        if (top - baseY > 100f) TallTowers++;
                        TallestTower = Mathf.Max(TallestTower, top - baseY);
                        // slim = a needle at the base, or a pencil top above the setback
                        if (h / Mathf.Min(w, d) > 7f || h / (slimMin > 0f ? slimMin : Mathf.Min(topW, topD)) > 7.5f) SlimTowers++;
                    }
                    RoofClutter(block, rng, ccx, top, ccz, topW, topD, h);
                    if (!glassTower)
                        Grit.WallUnits(block, new Vector3(cx, baseY, cz), w, d, lowerH, lotHash);
                    Grit.BackAlley(block, new Vector3(cx, baseY, cz), w, d, ix == 0 ? -1 : 1, lotHash);

                    // street level: shop fronts with awnings
                    float bays = Mathf.Max(2f, Mathf.Round((w + d) * 0.5f / 4.5f));
                    // with Blender shopfronts the flat shop band only wraps the other three sides
                    float cut = shopLot ? StorefrontKit.InteriorDepth + 0.55f : 0f;   // its front face sits 0.3 m behind the ground core's (they used to share a plane and z-fight)
                    GameObject shops = Prims.Box("Shops", block, new Vector3(cx, baseY + 2.1f, cz - streetSide * cut * 0.5f), new Vector3(w + 0.5f, 4.2f, d + 0.5f - cut),
                        Color.white, false, Surface.Storefront, bays, 1f);
                    if (shopLot)
                        StorefrontKit.Place(block, new Vector3(cx, baseY, cz + streetSide * (d * 0.5f + 0.25f)), new Vector3(0f, 0f, streetSide), w + 0.5f, shopH,
                            (int)HouseStyle.Hash(bx * 2 + ix, bz * 2 + iz, 7171));
                    int shopLight = StyleFacade(shops, lightHash >> 9, ShopGlow, false);
                    if (shopLight != ShopGlow.Length - 1)   // the last one is a closed-up shop: no light on the pavement
                    {
                        float street = iz == 0 ? -1f : 1f;   // the side facing the road
                        NightLights.AddSpill(block, new Vector3(cx, baseY, cz + street * (d * 0.5f + 2.4f)), w + 1f, 4.6f, new Vector3(0f, 0f, street), ShopGlow[shopLight]);
                    }
                    // a ledge above the shops, and one further up to break the wall
                    Color trim = color * 0.82f;
                    trim.a = 1f;
                    Prims.Box("Ledge", block, new Vector3(cx, baseY + 4.32f, cz), new Vector3(w + 0.9f, 0.26f, d + 0.9f), trim, false);
                    if (!glassTower && lowerH > 16f)
                        Prims.Box("Ledge", block, new Vector3(cx, baseY + lowerH * 0.62f, cz), new Vector3(w + 0.5f, 0.22f, d + 0.5f), trim, false);

                    // balconies up the front and back of some apartment blocks
                    if (!glassTower && dist == 2 && rng.Next(100) < 55)
                    {
                        int floors = Mathf.FloorToInt(lowerH / 3.2f);
                        for (int f = 2; f < floors; f++)
                        {
                            for (int side = -1; side <= 1; side += 2)
                            {
                                float balconyZ = cz + side * (d * 0.5f + 0.55f);
                                Prims.Box("Balcony", block, new Vector3(cx, baseY + f * 3.2f - 0.1f, balconyZ), new Vector3(w * 0.84f, 0.12f, 1.1f), trim, false);
                                Prims.Box("Railing", block, new Vector3(cx, baseY + f * 3.2f + 0.48f, balconyZ + side * 0.52f), new Vector3(w * 0.84f, 1.0f, 0.05f),
                                    new Color(0.16f, 0.17f, 0.18f), false, Surface.Glass);
                            }
                        }
                    }

                    Color awning = Awnings[rng.Next(Awnings.Length)];
                    for (int side = -1; side <= 1; side += 2)
                    {
                        // a real shop sign (parody names) instead of a coloured block; same random numbers as before
                        float signX = cx + (float)(rng.NextDouble() - 0.5) * w * 0.3f;
                        int pick = rng.Next(Awnings.Length);
                        float signW = Mathf.Min(w * 0.42f, 5.2f);
                        if (shopLot && side == streetSide) continue;   // the Blender shopfront carries its own painted sign
                        Grit.ShopSign(block, new Vector3(signX, baseY + 3.85f, cz + side * (d * 0.5f + 0.31f)), signW, new Vector3(0f, 0f, side),
                            (pick + lotHash + (side > 0 ? 3 : 0)) % Grit.ShopSignCount);
                    }
                    for (int side = -1; side <= 1; side += 2)
                    {
                        if (shopLot && side == streetSide) continue;   // and its own awning
                        GameObject shade = Prims.Box("Awning", block, new Vector3(cx, baseY + 3.15f, cz + side * (d * 0.5f + 0.95f)),
                            new Vector3(w * 0.86f, 0.1f, 1.6f), awning, false, Surface.Awning, Mathf.Round(w * 0.86f / 1.2f), 1f);
                        shade.transform.localRotation = Quaternion.Euler(side * -14f, 0f, 0f);
                    }
                }
            }
        }

        /// <summary>Downtown rings by distance from the centre block: 0 the centre, 1 the high-rise core (now two
        /// blocks deep all round), 2 mid-rise, 3 the houses on the edge of town.</summary>
        static int Tier(int dist) => dist <= 2 ? Mathf.Min(dist, 1) : dist - 1;

        public static int CoreTowers { get; private set; }
        public static int TallTowers { get; private set; }
        public static float TallestTower { get; private set; }
        public static int Plazas { get; private set; }
        public static int Landmarks { get; private set; }
        public static int SlimTowers { get; private set; }
        public static int ConcreteTowers { get; private set; }
        public static int GarageCars { get; private set; }
        public static int TowerBands { get; private set; }
        public static int Garages { get; private set; }

        public static readonly List<Vector3> PlazaSpots = new List<Vector3>(), GarageSpots = new List<Vector3>();
        static Color Shade(Color c, float f) => new Color(c.r * f, c.g * f, c.b * f, 1f);

        static readonly Color RailSteel = new Color(0.42f, 0.44f, 0.46f);
        static readonly Color PlazaPaving = new Color(0.86f, 0.82f, 0.74f), GarageConcrete = new Color(0.66f, 0.65f, 0.62f);

        /// <summary>A tall tower's top, so the skyline isn't a row of flat boxes: a third setback, a stepped crown
        /// with a spire, a helipad, or a lit crown band with twin masts. Returns the new roof height.</summary>
        float Crown(Transform block, float cx, float top, float cz, float w, float d, float h, Color color, Surface skin, int hash)
        {
            Color metal = new Color(0.62f, 0.63f, 0.64f);
            switch (hash % 4)
            {
                case 0:
                {
                    float th = h * (0.12f + 0.06f * ((hash >> 3) % 4));
                    float tw = w * 0.62f, td = d * 0.62f;
                    Prims.Box("Tower Top", block, new Vector3(cx, top + th * 0.5f, cz), new Vector3(tw, th, td), color, true, skin,
                        Mathf.Max(1f, Mathf.Round((tw + td) * 0.5f / 3.4f)) / Prims.FacadeWindows, Mathf.Max(1f, Mathf.Round(th / 3.2f)) / Prims.FacadeWindows);
                    Prims.Box("Parapet", block, new Vector3(cx, top + th + 0.3f, cz), new Vector3(tw + 0.6f, 0.6f, td + 0.6f), RoofColor, false, Surface.Asphalt, 2f, 2f);
                    return top + th + 0.6f;
                }
                case 1:
                {
                    float y = top;
                    for (int k = 0; k < 3; k++)
                    {
                        float f = 0.8f - k * 0.2f, sh = 2.6f;
                        Prims.Box("Crown Step", block, new Vector3(cx, y + sh * 0.5f, cz), new Vector3(w * f, sh, d * f), Shade(color, 0.9f + 0.05f * k), false, Surface.Concrete, 2f, 1f);
                        y += sh;
                    }
                    float spire = 10f + (hash >> 4) % 14;
                    Prims.Make(PrimitiveType.Cylinder, "Spire", block, new Vector3(cx, y + spire * 0.5f, cz), new Vector3(0.5f, spire * 0.5f, 0.5f), metal, false, Surface.Paint);
                    return y + spire;
                }
                case 2:
                {
                    Prims.Make(PrimitiveType.Cylinder, "Helipad", block, new Vector3(cx, top + 0.9f, cz), new Vector3(Mathf.Min(w, d) * 0.8f, 0.15f, Mathf.Min(w, d) * 0.8f),
                        new Color(0.22f, 0.22f, 0.23f), false, Surface.Asphalt);
                    Prims.Make(PrimitiveType.Cylinder, "Helipad Ring", block, new Vector3(cx, top + 0.92f, cz), new Vector3(Mathf.Min(w, d) * 0.5f, 0.15f, Mathf.Min(w, d) * 0.5f),
                        new Color(0.85f, 0.75f, 0.2f), false, Surface.Paint);
                    Prims.Make(PrimitiveType.Cylinder, "Helipad Centre", block, new Vector3(cx, top + 0.94f, cz), new Vector3(Mathf.Min(w, d) * 0.44f, 0.15f, Mathf.Min(w, d) * 0.44f),
                        new Color(0.22f, 0.22f, 0.23f), false, Surface.Asphalt);
                    for (int c = 0; c < 4; c++)
                        Prims.Box("Helipad Strut", block, new Vector3(cx + ((c % 2) - 0.5f) * w * 0.5f, top + 0.45f, cz + ((c / 2) - 0.5f) * d * 0.5f), new Vector3(0.4f, 0.9f, 0.4f), metal, false, Surface.Paint);
                    return top + 1f;
                }
                default:
                {
                    Prims.Box("Crown Band", block, new Vector3(cx, top + 1.6f, cz), new Vector3(w + 0.2f, 3.2f, d + 0.2f), Shade(color, 1.08f), false, Surface.FacadeGlass, 4f, 1f);
                    for (int s = -1; s <= 1; s += 2)
                    {
                        float mast = 14f + (hash >> 5) % 10;
                        Prims.Make(PrimitiveType.Cylinder, "Mast", block, new Vector3(cx + s * w * 0.25f, top + 3.2f + mast * 0.5f, cz), new Vector3(0.3f, mast * 0.5f, 0.3f), metal, false, Surface.Paint);
                    }
                    return top + 3.2f;
                }
            }
        }

        /// <summary>An open downtown plaza: pale paving, a fountain, planters with trees, benches and a sculpture.</summary>
        void Plaza(Transform block, Vector3 c, float lot, int hash)
        {
            hash &= 0x7fffffff;
            var rng = new System.Random(hash);
            Prims.Box("Plaza", block, c + Vector3.up * 0.04f, new Vector3(lot, 0.08f, lot), PlazaPaving, true, Surface.Concrete, lot / 3f, lot / 3f);
            Prims.Make(PrimitiveType.Cylinder, "Fountain Basin", block, c + Vector3.up * 0.45f, new Vector3(7f, 0.4f, 7f), new Color(0.74f, 0.72f, 0.68f), true, Surface.Concrete);
            Prims.Make(PrimitiveType.Cylinder, "Fountain Water", block, c + Vector3.up * 0.82f, new Vector3(6.3f, 0.04f, 6.3f), new Color(0.18f, 0.36f, 0.44f), false, Surface.Water);
            Prims.Make(PrimitiveType.Cylinder, "Fountain Column", block, c + Vector3.up * 1.6f, new Vector3(0.8f, 1.2f, 0.8f), new Color(0.78f, 0.76f, 0.72f), true, Surface.Concrete);
            for (int k = 0; k < 4; k++)
            {
                Vector3 pc = c + new Vector3(((k % 2) - 0.5f) * (lot - 6f), 0f, ((k / 2) - 0.5f) * (lot - 6f));
                Prims.Box("Planter", block, pc + Vector3.up * 0.45f, new Vector3(3.2f, 0.9f, 3.2f), new Color(0.62f, 0.60f, 0.56f), true, Surface.Concrete);
                BuildTree(block, pc + Vector3.up * 0.9f, rng, 0.8f);
                Bench(block, c + new Vector3(((k % 2) - 0.5f) * 9f, 0f, ((k / 2) - 0.5f) * 9f), k * 90f + 45f);
            }
            if (hash % 2 == 0)
            {
                // an abstract sculpture by the fountain: three tilted slabs
                for (int k = 0; k < 3; k++)
                {
                    GameObject slab = Prims.Box("Sculpture", block, c + new Vector3(lot * 0.28f, 1.8f + k * 0.3f, -lot * 0.28f), new Vector3(0.6f, 3.6f - k * 0.6f, 1.6f),
                        new Color(0.55f, 0.32f, 0.20f), true, Surface.Paint);
                    slab.transform.localRotation = Quaternion.Euler(0f, k * 40f, 8f * (k - 1));
                }
            }
            Plazas++;
            PlazaSpots.Add(block.TransformPoint(c));
        }

        /// <summary>A multi-storey car park: open concrete decks on columns, low walls with the floors showing through,
        /// a ramp, a few parked cars, and a P sign flat on the wall by the entrance.</summary>
        void Garage(Transform block, Vector3 c, float lot, float streetSide, int hash)
        {
            hash &= 0x7fffffff;
            int levels = 4 + hash % 4;
            // tall open storeys (3.6 m) so the parked cars on the upper decks show through from the street
            float w = lot - 1f, d = lot - 1f, fh = 3.6f;
            for (int l = 0; l <= levels; l++)
            {
                float y = c.y + l * fh;
                Prims.Box("Garage Deck", block, new Vector3(c.x, y + 0.2f, c.z), new Vector3(w, 0.4f, d), GarageConcrete, true, Surface.Concrete, w / 4f, d / 4f);
                if (l == 0) continue;
                // the low wall round each deck (the floors show through the gaps)
                for (int s = -1; s <= 1; s += 2)
                {
                    // SA-style edge: a short concrete kerb with steel rails and posts above it, open between the rails
                    Prims.Box("Garage Kerb", block, new Vector3(c.x, y + 0.52f, c.z + s * (d * 0.5f - 0.15f)), new Vector3(w, 0.25f, 0.3f), Shade(GarageConcrete, 0.95f), true, Surface.Concrete, w / 4f, 0.3f);
                    Prims.Box("Garage Kerb", block, new Vector3(c.x + s * (w * 0.5f - 0.15f), y + 0.52f, c.z), new Vector3(0.3f, 0.25f, d), Shade(GarageConcrete, 0.95f), true, Surface.Concrete, d / 4f, 0.3f);
                    for (int r = 0; r < 2; r++)
                    {
                        float ry = y + 0.95f + r * 0.4f;
                        Prims.Box("Garage Rail", block, new Vector3(c.x, ry, c.z + s * (d * 0.5f - 0.15f)), new Vector3(w, 0.08f, 0.08f), RailSteel, true, Surface.Paint, 1f, 1f);
                        Prims.Box("Garage Rail", block, new Vector3(c.x + s * (w * 0.5f - 0.15f), ry, c.z), new Vector3(0.08f, 0.08f, d), RailSteel, true, Surface.Paint, 1f, 1f);
                    }
                    int posts = Mathf.Max(2, Mathf.RoundToInt(w / 3f));
                    for (int pi = 0; pi <= posts; pi++)
                    {
                        float t = -0.5f + pi / (float)posts;
                        Prims.Box("Garage Post", block, new Vector3(c.x + t * (w - 0.3f), y + 1.0f, c.z + s * (d * 0.5f - 0.15f)), new Vector3(0.08f, 0.75f, 0.08f), RailSteel, false, Surface.Paint, 1f, 1f);
                        Prims.Box("Garage Post", block, new Vector3(c.x + s * (w * 0.5f - 0.15f), y + 1.0f, c.z + t * (d - 0.3f)), new Vector3(0.08f, 0.75f, 0.08f), RailSteel, false, Surface.Paint, 1f, 1f);
                    }
                }
            }
            for (int ix = 0; ix < 4; ix++)
                for (int iz = 0; iz < 4; iz++)
                {
                    if (ix != 0 && ix != 3 && iz != 0 && iz != 3) continue;
                    float x = c.x - w * 0.5f + 0.4f + ix * (w - 0.8f) / 3f, z = c.z - d * 0.5f + 0.4f + iz * (d - 0.8f) / 3f;
                    Prims.Box("Garage Column", block, new Vector3(x, c.y + levels * fh * 0.5f, z), new Vector3(0.6f, levels * fh, 0.6f), Shade(GarageConcrete, 0.9f), true, Surface.Concrete, 0.3f, levels);
                }
            // the ramp up the middle
            // the ramps along the back, so the street side is free for a row of cars parked nose-in at the rails
            for (int l = 0; l < levels; l++)
            {
                float rx = c.x + ((l % 2 == 0) ? -1f : 1f) * w * 0.18f;
                GameObject ramp = Prims.Box("Garage Ramp", block, new Vector3(rx, c.y + l * fh + fh * 0.5f + 0.2f, c.z - streetSide * (d * 0.5f - 2.6f)),
                    new Vector3(11f, 0.3f, 3.6f), Shade(GarageConcrete, 0.85f), true, Surface.Concrete, 3f, 1f);
                ramp.transform.localRotation = Quaternion.Euler(0f, 0f, ((l % 2 == 0) ? 1f : -1f) * Mathf.Atan2(fh, 11f) * Mathf.Rad2Deg);
            }
            // parked cars on the decks
            for (int l = 0; l < levels; l++)
                for (int k = 0; k < 4; k++)
                {
                    if (((hash >> ((l * 4 + k) % 28)) & 3) == 0) continue;   // about three bays in four taken
                    float x = c.x - w * 0.5f + 3f + k * (w - 6f) / 3f, y = c.y + l * fh + 0.4f;
                    // the game's own car roster (downloaded models where present), nose-in at the street-side rails
                    float zc = c.z + streetSide * (d * 0.5f - 2.7f);
                    int pick = (hash >> (l + k)) & 7;
                    CarType type = pick < 1 ? CarType.Sports : pick < 2 ? CarType.Truck : CarType.Sedan;
                    Vector3 size = type == CarType.Sports ? new Vector3(2f, 0.55f, 4.3f) : type == CarType.Truck ? new Vector3(2.1f, 0.9f, 4.5f) : new Vector3(2f, 0.7f, 4.4f);
                    var parked = new GameObject("Garage Car " + type).transform;
                    parked.SetParent(block, false);
                    parked.localPosition = new Vector3(x, y, zc);
                    parked.localRotation = Quaternion.LookRotation(new Vector3(0f, 0f, streetSide));
                    CarModel.Build(parked, type, Car.PaintAt(hash + l * 5 + k), size, out _, out _, out _, out _, out _, out _, (hash + l + k) & 0xffff);
                    GarageCars++;
                }
            // P sign flat on the street-side wall of the first deck, and a dark entrance
            float face = c.z + streetSide * (d * 0.5f + 0.02f);
            Prims.Box("Garage Sign", block, new Vector3(c.x + w * 0.3f, c.y + fh + 0.1f, face), new Vector3(2.4f, 2.4f, 0.12f), new Color(0.12f, 0.3f, 0.7f), false, Surface.Paint);
            Prims.Box("Garage Sign P", block, new Vector3(c.x + w * 0.3f, c.y + fh + 0.1f, face + streetSide * 0.07f), new Vector3(0.5f, 1.6f, 0.04f), Color.white, false, Surface.Paint);
            Prims.Box("Garage Sign P", block, new Vector3(c.x + w * 0.3f + 0.35f, c.y + fh + 0.55f, face + streetSide * 0.07f), new Vector3(0.7f, 0.7f, 0.04f), Color.white, false, Surface.Paint);
            Garages++;
            // a view from the street: across the road from the sign side, looking at the decks
            GarageSpots.Add(block.TransformPoint(new Vector3(c.x - 8f, c.y + 1.8f, c.z + streetSide * (d * 0.5f + 16f))));
            GarageSpots.Add(block.TransformPoint(new Vector3(c.x, c.y + 7f, c.z)));
        }

        void Bench(Transform block, Vector3 pos, float yaw)
        {
            Color wood = new Color(0.45f, 0.30f, 0.18f), iron = new Color(0.12f, 0.12f, 0.13f);
            Transform bench = new GameObject("Bench").transform;
            bench.SetParent(block, false);
            bench.localPosition = pos;
            bench.localRotation = Quaternion.Euler(0f, yaw, 0f);
            Hangouts.Add(Hangouts.Kind.Bench, bench.position, bench.forward, 1.7f);
            Prims.Box("Seat", bench, new Vector3(0f, 0.45f, 0f), new Vector3(1.7f, 0.07f, 0.46f), wood, false);
            Prims.Box("Back", bench, new Vector3(0f, 0.78f, -0.22f), new Vector3(1.7f, 0.42f, 0.06f), wood, false);
            Prims.Box("Leg", bench, new Vector3(-0.7f, 0.22f, 0f), new Vector3(0.07f, 0.44f, 0.44f), iron, false);
            Prims.Box("Leg", bench, new Vector3(0.7f, 0.22f, 0f), new Vector3(0.07f, 0.44f, 0.44f), iron, false);
        }

        /// <summary>Benches, bins, hydrants and traffic lights.</summary>
        // after-dark light per building, so a street isn't one wall of identical warm windows
        internal static readonly Color[] OfficeGlow =
        {
            new Color(1.10f, 0.88f, 0.60f), new Color(0.80f, 0.94f, 1.08f), new Color(0.55f, 0.42f, 0.28f),
            new Color(1.35f, 1.05f, 0.70f), new Color(0.85f, 1.02f, 0.88f), new Color(0.32f, 0.26f, 0.18f),
        };
        static readonly Color[] GlassGlow =
        {
            new Color(0.70f, 0.86f, 1.05f), new Color(1.0f, 0.86f, 0.62f), new Color(0.45f, 0.55f, 0.70f), new Color(0.85f, 1.0f, 0.95f),
        };
        internal static readonly Color[] ShopGlow =
        {
            new Color(1.55f, 1.22f, 0.82f), new Color(1.0f, 1.12f, 1.25f), new Color(0.80f, 0.56f, 0.32f), new Color(1.30f, 1.05f, 0.78f),
            new Color(1.15f, 0.62f, 0.45f), new Color(0.10f, 0.08f, 0.06f),
        };
        static MaterialPropertyBlock s_facadeBlock;
        static readonly int s_mainTexSt = Shader.PropertyToID("_MainTex_ST");
        public static int StyledFacades { get; private set; }

        /// <summary>
        /// Gives one building its own night light colour and shifts its facade texture by whole windows,
        /// so lit windows don't line up from building to building. Returns which glow it picked.
        /// </summary>
        internal static int StyleFacade(GameObject go, int hash, Color[] glows, bool shiftWindows = true)
        {
            hash &= 0x7fffffff;
            int pick = (hash / 7) % glows.Length;
            var r = go.GetComponent<Renderer>();
            if (r == null || !Prims.FacadeMaterials.Contains(r.sharedMaterial))
                return pick;
            r.sharedMaterial = Prims.GlowVariant(r.sharedMaterial, glows[pick]);
            if (!shiftWindows)   // shop fronts repeat one whole bay per tile: shifting would cut doors in half
            {
                StyledFacades++;
                return pick;
            }
            if (s_facadeBlock == null) s_facadeBlock = new MaterialPropertyBlock();
            r.GetPropertyBlock(s_facadeBlock);
            Vector4 st = s_facadeBlock.GetVector(s_mainTexSt);
            if (st.x == 0f && st.y == 0f) st = new Vector4(1f, 1f, 0f, 0f);
            st.z += ((hash >> 3) % Prims.FacadeWindows) / (float)Prims.FacadeWindows;
            st.w += ((hash >> 6) % Prims.FacadeWindows) / (float)Prims.FacadeWindows;
            s_facadeBlock.SetVector(s_mainTexSt, st);
            r.SetPropertyBlock(s_facadeBlock);
            StyledFacades++;
            return pick;
        }

        void BuildFurniture(Transform block, System.Random rng, bool park, int dist)
        {
            float e = BlockSize * 0.5f;

            // signals on two opposite corners, one for each direction of travel
            TrafficSignals.Build(block, new Vector3(e - 0.7f, CurbHeight, e - 0.7f), 90f, 0);
            TrafficSignals.Build(block, new Vector3(-e + 0.7f, CurbHeight, -e + 0.7f), 180f, 1);

            // gap 10: the downtown walk was a blank pavement; parking meters, a mail box and rubbish dress every inner block's kerb
            if (!park && dist < 3) BuildKerbDressing(block, e);

            if (dist >= 3 && !park)
                return;

            float inset = e - 3.4f;
            for (int side = -1; side <= 1; side += 2)
            {
                float bx = (float)(rng.NextDouble() * 2.0 - 1.0) * 14f;
                if (Mathf.Abs(bx) < 4f) bx += 6f;   // clear of the lamp post
                Bench(block, new Vector3(bx, CurbHeight, side * inset), side > 0 ? 0f : 180f);
                Prims.Make(PrimitiveType.Cylinder, "Bin", block, new Vector3(bx + 1.5f, CurbHeight + 0.45f, side * inset),
                    new Vector3(0.5f, 0.45f, 0.5f), new Color(0.10f, 0.26f, 0.16f), false, Surface.Paint);
            }

            Transform hydrant = new GameObject("Hydrant").transform;
            hydrant.SetParent(block, false);
            hydrant.localPosition = new Vector3(-e + 1.2f, CurbHeight, e * 0.45f);
            Color red = new Color(0.75f, 0.10f, 0.08f);
            Prims.Make(PrimitiveType.Cylinder, "Body", hydrant, new Vector3(0f, 0.3f, 0f), new Vector3(0.24f, 0.3f, 0.24f), red, false, Surface.Paint);
            Prims.Make(PrimitiveType.Sphere, "Cap", hydrant, new Vector3(0f, 0.62f, 0f), new Vector3(0.26f, 0.2f, 0.26f), red, false, Surface.Paint);
            Prims.Box("Outlet", hydrant, new Vector3(0f, 0.38f, 0f), new Vector3(0.42f, 0.12f, 0.12f), red, false, Surface.Paint);
        }

        /// <summary>Parking meters in a row along both kerbs, a mail box and a pile of rubbish bags: small, cheap and what makes a kerb read as a street.</summary>
        void BuildKerbDressing(Transform block, float e)
        {
            var kr = new System.Random(((int)Mathf.Round(block.position.x) * 73856093) ^ ((int)Mathf.Round(block.position.z) * 19349663));
            float kerbLine = e - 1.2f;
            Color steel = new Color(0.34f, 0.36f, 0.40f);
            foreach (int side in new[] { -1, 1 })
                foreach (float mx in new[] { -21f, -10.5f, 10.5f, 21f })
                {
                    Transform meter = new GameObject("Parking Meter").transform;
                    meter.SetParent(block, false);
                    meter.localPosition = new Vector3(mx + (float)(kr.NextDouble() - 0.5) * 1.2f, CurbHeight, side * kerbLine);
                    Prims.Make(PrimitiveType.Cylinder, "Pole", meter, new Vector3(0f, 0.55f, 0f), new Vector3(0.05f, 0.55f, 0.05f), steel, false, Surface.Paint);
                    Prims.Box("Head", meter, new Vector3(0f, 1.2f, 0f), new Vector3(0.16f, 0.30f, 0.11f), steel, false, Surface.Paint);
                    Prims.Box("Dial", meter, new Vector3(0f, 1.24f, -side * 0.06f), new Vector3(0.10f, 0.12f, 0.01f), new Color(0.06f, 0.07f, 0.08f), false, Surface.Glass);
                }

            // a US-blue mail box on one corner of the block, rubbish bags by the other
            float mailSide = kr.Next(2) == 0 ? -1f : 1f;
            Transform mail = new GameObject("Mail Box").transform;
            mail.SetParent(block, false);
            mail.localPosition = new Vector3(-e + 5.5f + (float)kr.NextDouble() * 3f, CurbHeight, mailSide * kerbLine);
            Color blue = new Color(0.10f, 0.22f, 0.52f);
            Prims.Box("Legs", mail, new Vector3(0f, 0.22f, 0f), new Vector3(0.40f, 0.44f, 0.30f), steel * 0.7f, false, Surface.Paint);
            Prims.Box("Body", mail, new Vector3(0f, 0.74f, 0f), new Vector3(0.58f, 0.62f, 0.48f), blue, false, Surface.Paint);
            Prims.Make(PrimitiveType.Cylinder, "Lid", mail, new Vector3(0f, 1.05f, 0f), new Vector3(0.56f, 0.24f, 0.56f), blue, false, Surface.Paint).transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            Prims.Box("Slot", mail, new Vector3(0f, 0.86f, -mailSide * 0.245f), new Vector3(0.36f, 0.04f, 0.01f), new Color(0.03f, 0.03f, 0.05f), false, Surface.Plain);

            Transform rubbish = new GameObject("Rubbish Bags").transform;
            rubbish.SetParent(block, false);
            rubbish.localPosition = new Vector3(e - 6f - (float)kr.NextDouble() * 4f, CurbHeight, -mailSide * (kerbLine + 0.2f));
            for (int i = 0; i < 3 + kr.Next(2); i++)
            {
                float g = 0.04f + (float)kr.NextDouble() * 0.07f;
                GameObject bag = Prims.Make(PrimitiveType.Sphere, "Bag", rubbish,
                    new Vector3(((float)kr.NextDouble() - 0.5f) * 0.9f, 0.22f + 0.1f * (i / 3), ((float)kr.NextDouble() - 0.5f) * 0.5f),
                    new Vector3(0.55f, 0.46f, 0.55f), new Color(g, g, g * 1.1f), false, Surface.Rubber);
                bag.transform.localRotation = Quaternion.Euler(0f, (float)kr.NextDouble() * 360f, 0f);
            }
        }

        /// <summary>One lamp post in the middle of each side of the block, at the kerb.</summary>
        void BuildLamps(Transform block)
        {
            float e = BlockSize * 0.5f - 0.9f;
            StreetLights.Build(block, new Vector3(0f, CurbHeight, -e), Vector3.back);
            StreetLights.Build(block, new Vector3(0f, CurbHeight, e), Vector3.forward);
            StreetLights.Build(block, new Vector3(-e, CurbHeight, 0f), Vector3.left);
            StreetLights.Build(block, new Vector3(e, CurbHeight, 0f), Vector3.right);
        }

        void BuildTree(Transform parent, Vector3 localPos, System.Random rng, float scale = 1f)
        {
            Foliage.CreateTree(parent, localPos, rng, scale);
            TreeCount++;
        }

        void BuildBush(Transform parent, Vector3 localPos, System.Random rng)
        {
            Foliage.CreateBush(parent, localPos, rng);
        }

        /// <summary>Trees, bushes and tufts of long grass. The middle is kept clear for the player to start in.</summary>
        public static int DetailCount { get; private set; }

        /// <summary>
        /// The small things that make a street read as a street: drains, manhole covers, street-name signs,
        /// parking meters, newspaper boxes, planters, bus shelters, mailboxes. None of them block movement.
        /// </summary>
        void BuildStreetDetail(Transform block, int bx, int bz, bool park, int dist)
        {
            var rng = new System.Random(9000 + bx * 31 + bz * 17);
            float e = BlockSize * 0.5f, y = CurbHeight;
            Transform root = new GameObject("Street Detail").transform;
            root.SetParent(block, false);
            Color iron = new Color(0.13f, 0.13f, 0.14f), steel = new Color(0.55f, 0.57f, 0.60f), signGreen = new Color(0.05f, 0.36f, 0.20f);

            // storm drains in the gutter, manhole covers in the road
            for (int side = -1; side <= 1; side += 2)
            {
                Prims.Box("Drain", root, new Vector3(side * 13f, 0.02f, -e - 0.32f), new Vector3(1.3f, 0.04f, 0.42f), iron, false);
                Prims.Box("Drain Slot", root, new Vector3(side * 13f, y * 0.5f, -e - 0.02f), new Vector3(1.1f, y * 0.7f, 0.06f), Color.black, false);
                Prims.Box("Drain", root, new Vector3(-e - 0.32f, 0.02f, side * 13f), new Vector3(0.42f, 0.04f, 1.3f), iron, false);
            }
            Prims.Make(PrimitiveType.Cylinder, "Manhole", root, new Vector3(-9f + rng.Next(18), 0.012f, -e - 4.4f), new Vector3(0.95f, 0.012f, 0.95f), iron, false);
            Prims.Make(PrimitiveType.Cylinder, "Manhole Rim", root, new Vector3(-e - 4.4f, 0.010f, -9f + rng.Next(18)), new Vector3(1.05f, 0.010f, 1.05f), new Color(0.2f, 0.2f, 0.21f), false);
            DetailCount += 8;

            // street-name sign on one corner
            Transform sign = new GameObject("Street Sign").transform;
            sign.SetParent(root, false);
            sign.localPosition = new Vector3(-e + 0.8f, y, e - 0.8f);
            Prims.Make(PrimitiveType.Cylinder, "Pole", sign, new Vector3(0f, 1.6f, 0f), new Vector3(0.07f, 1.6f, 0.07f), steel, false);
            Prims.Box("Plate", sign, new Vector3(0f, 3.05f, 0f), new Vector3(1.1f, 0.24f, 0.03f), signGreen, false, Surface.Paint);
            Prims.Box("Plate", sign, new Vector3(0f, 2.78f, 0f), new Vector3(0.03f, 0.24f, 1.1f), signGreen, false, Surface.Paint);
            Prims.Box("Lettering", sign, new Vector3(0f, 3.05f, 0f), new Vector3(0.8f, 0.09f, 0.035f), Color.white, false);
            Prims.Box("Lettering", sign, new Vector3(0f, 2.78f, 0f), new Vector3(0.035f, 0.09f, 0.8f), Color.white, false);
            DetailCount++;

            if (park)
                return;

            if (dist <= 2)
            {
                // parking meters along the kerb
                for (int side = -1; side <= 1; side += 2)
                {
                    foreach (float x in new[] { -20f, -8f, 8f, 20f })
                    {
                        Transform meter = new GameObject("Parking Meter").transform;
                        meter.SetParent(root, false);
                        meter.localPosition = new Vector3(x, y, side * (e - 0.55f));
                        Prims.Make(PrimitiveType.Cylinder, "Post", meter, new Vector3(0f, 0.55f, 0f), new Vector3(0.06f, 0.55f, 0.06f), steel, false);
                        Prims.Box("Head", meter, new Vector3(0f, 1.25f, 0f), new Vector3(0.18f, 0.32f, 0.14f), new Color(0.22f, 0.24f, 0.27f), false, Surface.Paint);
                        Prims.Box("Window", meter, new Vector3(0f, 1.32f, -side * 0.075f), new Vector3(0.12f, 0.1f, 0.01f), new Color(0.6f, 0.75f, 0.7f), false, Surface.Glass);
                        DetailCount++;
                    }
                }

                // newspaper boxes in a row
                Color[] papers = { new Color(0.75f, 0.1f, 0.1f), new Color(0.1f, 0.25f, 0.65f), new Color(0.9f, 0.7f, 0.1f) };
                float nx = e - 6f - rng.Next(6);
                for (int i = 0; i < 3; i++)
                {
                    Prims.Box("Newspaper Box", root, new Vector3(nx - i * 0.6f, y + 0.55f, -e + 1.55f), new Vector3(0.5f, 1.1f, 0.45f), papers[i], false, Surface.Paint);
                    Prims.Box("Newspaper Window", root, new Vector3(nx - i * 0.6f, y + 0.8f, -e + 1.32f), new Vector3(0.38f, 0.4f, 0.01f), new Color(0.75f, 0.8f, 0.85f), false, Surface.Glass);
                    DetailCount++;
                }

                // planters by the kerb
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 p = new Vector3(side * (4f + rng.Next(3)), y, e - 1.5f);
                    Prims.Box("Planter", root, p + Vector3.up * 0.28f, new Vector3(1.6f, 0.56f, 0.7f), new Color(0.72f, 0.70f, 0.66f), false, Surface.Concrete, 1f, 0.5f);
                    Prims.Box("Soil", root, p + Vector3.up * 0.57f, new Vector3(1.44f, 0.02f, 0.54f), new Color(0.2f, 0.14f, 0.09f), false);
                    for (int k = -1; k <= 1; k++)
                        Prims.Make(PrimitiveType.Sphere, "Shrub", root, p + new Vector3(k * 0.45f, 0.8f + 0.05f * ((k + 2) % 2), 0f), new Vector3(0.6f, 0.55f, 0.55f),
                            new Color(0.16f + 0.05f * k, 0.42f + 0.06f * k, 0.14f), false, Surface.Grass, 2f, 2f);
                    DetailCount++;
                }

                // a bus shelter on some blocks
                if ((bx * 3 + bz * 5) % 4 == 0)
                {
                    Transform shelter = new GameObject("Bus Shelter").transform;
                    shelter.SetParent(root, false);
                    shelter.localPosition = new Vector3(-13f, y, -e + 1.7f);
                    Hangouts.Add(Hangouts.Kind.BusStop, shelter.TransformPoint(new Vector3(0f, 0f, -0.42f)), -shelter.forward, 2.6f);   // the shelter faces local -z (back glass at +z)
                    Color frame = new Color(0.16f, 0.17f, 0.19f);
                    foreach (float px in new[] { -1.9f, 1.9f })
                        Prims.Box("Post", shelter, new Vector3(px, 1.25f, 0.6f), new Vector3(0.08f, 2.5f, 0.08f), frame, false);
                    Prims.Box("Roof", shelter, new Vector3(0f, 2.55f, 0.1f), new Vector3(4.2f, 0.08f, 1.5f), frame, false, Surface.Paint);
                    Prims.Box("Back Glass", shelter, new Vector3(0f, 1.3f, 0.62f), new Vector3(3.7f, 2.0f, 0.03f), CarModel.GlassColor, false, Surface.Glass);
                    Prims.Box("Side Glass", shelter, new Vector3(1.9f, 1.3f, 0.1f), new Vector3(0.03f, 2.0f, 1.0f), CarModel.GlassColor, false, Surface.Glass);
                    Prims.Box("Poster", shelter, new Vector3(-1.9f, 1.3f, 0.1f), new Vector3(0.06f, 1.7f, 1.0f), new Color(0.9f, 0.35f, 0.5f), false, Surface.Paint);
                    Prims.Box("Seat", shelter, new Vector3(0f, 0.5f, 0.38f), new Vector3(2.6f, 0.06f, 0.4f), new Color(0.5f, 0.33f, 0.2f), false);
                    Prims.Make(PrimitiveType.Cylinder, "Stop Pole", shelter, new Vector3(2.8f, 1.4f, -0.5f), new Vector3(0.06f, 1.4f, 0.06f), steel, false);
                    Prims.Make(PrimitiveType.Cylinder, "Stop Sign", shelter, new Vector3(2.8f, 2.6f, -0.5f), new Vector3(0.5f, 0.02f, 0.5f), new Color(0.1f, 0.3f, 0.7f), false, Surface.Paint)
                        .transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    DetailCount++;
                }
            }
            else
            {
                // mailboxes at the kerb in the neighbourhoods
                for (int side = -1; side <= 1; side += 2)
                {
                    foreach (float x in new[] { -17f, 17f })
                    {
                        Transform box = new GameObject("Mailbox").transform;
                        box.SetParent(root, false);
                        box.localPosition = new Vector3(x + side, y, side * (e - 0.9f));
                        Prims.Box("Post", box, new Vector3(0f, 0.5f, 0f), new Vector3(0.09f, 1.0f, 0.09f), new Color(0.45f, 0.32f, 0.2f), false);
                        Prims.Box("Box", box, new Vector3(0f, 1.08f, 0f), new Vector3(0.22f, 0.2f, 0.45f), rng.Next(2) == 0 ? new Color(0.12f, 0.12f, 0.13f) : new Color(0.8f, 0.8f, 0.78f), false, Surface.Paint);
                        Prims.Box("Flag", box, new Vector3(0.12f, 1.16f, 0.1f), new Vector3(0.015f, 0.12f, 0.05f), new Color(0.8f, 0.1f, 0.1f), false);
                        DetailCount++;
                    }
                }
            }
        }

        // park ground kept free for the gym, burger stand, barber, clothes shop and spray garage (x min, x max, z min, z max)
        static readonly float[,] s_reserved =
        {
            { -13.5f, -4f, -6.5f, 6.5f }, { 4.5f, 13.5f, -6.5f, 6.5f }, { -21f, -11f, 16f, 27f }, { 11f, 21f, 16f, 27f }, { 15.5f, 30f, -23.5f, -12.5f }, { -21f, -11f, -27f, -16f },
        };

        static bool Reserved(Vector3 p)
        {
            if (Mathf.Abs(p.x) < 3f)
                return true;
            for (int i = 0; i < StreetLife.StripArea.GetLength(0); i++)
            {
                if (p.x > StreetLife.StripArea[i, 0] && p.x < StreetLife.StripArea[i, 1] && p.z > StreetLife.StripArea[i, 2] && p.z < StreetLife.StripArea[i, 3])
                    return true;
            }
            for (int i = 0; i < s_reserved.GetLength(0); i++)
            {
                if (p.x > s_reserved[i, 0] && p.x < s_reserved[i, 1] && p.z > s_reserved[i, 2] && p.z < s_reserved[i, 3])
                    return true;
            }
            return false;
        }

        /// <summary>Swings a planting spot around the park centre until it is clear of the shops.</summary>
        static Vector3 ClearOfShops(Vector3 p)
        {
            for (int i = 0; i < 12 && Reserved(p); i++)
                p = Quaternion.Euler(0f, 30f, 0f) * p;
            float e = BlockSize * 0.5f - 2f;
            p.x = Mathf.Clamp(p.x, -e, e);
            p.z = Mathf.Clamp(p.z, -e, e);
            return p;
        }

        void BuildPark(Transform block, System.Random rng)
        {
            float e = BlockSize * 0.5f - 5f;

            for (int i = 0; i < 14; i++)
            {
                Vector3 p = new Vector3(((float)rng.NextDouble() * 2f - 1f) * e, CurbHeight, ((float)rng.NextDouble() * 2f - 1f) * e);
                // keep the middle and a north-south path through it clear
                if (p.magnitude < 9f || Mathf.Abs(p.x) < 3f)
                    continue;
                p = ClearOfShops(p);
                BuildTree(block, p, rng, 1.15f);
            }

            for (int i = 0; i < 12; i++)
            {
                Vector3 p = new Vector3(((float)rng.NextDouble() * 2f - 1f) * e, CurbHeight, ((float)rng.NextDouble() * 2f - 1f) * e);
                p = ClearOfShops(p);
                if (p.magnitude >= 6f)
                    BuildBush(block, p, rng);
            }

            // long grass over the whole park
            GrassRenderer.AddArea(block.position + Vector3.up * CurbHeight, BlockSize - 1.5f, BlockSize - 1.5f, 0.34f, 0.7f);
            if (block.position.sqrMagnitude < 1f)   // the spawn park: no grass through the shop strips or their pavement
                for (int i = 0; i < StreetLife.StripArea.GetLength(0); i++)
                    GrassRenderer.Exclude(new Rect(block.position.x + StreetLife.StripArea[i, 0], block.position.z + StreetLife.StripArea[i, 2] - 0.4f,
                        StreetLife.StripArea[i, 1] - StreetLife.StripArea[i, 0], StreetLife.StripArea[i, 3] - StreetLife.StripArea[i, 2] + 0.4f));
        }

        /// <summary>Shade trees along the pavement, more of them away from downtown.</summary>
        void BuildStreetTrees(Transform block, System.Random rng, int dist)
        {
            float e = BlockSize * 0.5f - 2.2f;
            float q = BlockSize * 0.25f;
            int chance = dist <= 1 ? 30 : dist == 2 ? 50 : 70;

            Vector3[] spots =
            {
                new Vector3(-q, CurbHeight, -e), new Vector3(q, CurbHeight, -e), new Vector3(-q, CurbHeight, e), new Vector3(q, CurbHeight, e),
                new Vector3(-e, CurbHeight, -q), new Vector3(-e, CurbHeight, q), new Vector3(e, CurbHeight, -q), new Vector3(e, CurbHeight, q),
            };

            foreach (Vector3 spot in spots)
            {
                if (rng.Next(100) < chance)
                    BuildTree(block, spot, rng, 0.85f);
            }

            if (dist >= 3)
            {
                for (int i = 0; i < 6; i++)
                    BuildBush(block, new Vector3(((float)rng.NextDouble() * 2f - 1f) * (e - 4f), CurbHeight, ((float)rng.NextDouble() * 2f - 1f) * (e - 4f)), rng);
            }
        }

        void BuildPalms(Transform block, System.Random rng)
        {
            float e = BlockSize * 0.5f - 2f;
            Vector3[] corners = { new Vector3(-e, 0, -e), new Vector3(e, 0, -e), new Vector3(-e, 0, e), new Vector3(e, 0, e) };

            foreach (Vector3 corner in corners)
            {
                if (rng.Next(100) < 25)
                    continue;

                Foliage.CreatePalm(block, corner + new Vector3(0f, CurbHeight, 0f), rng);
            }
        }
    }
}
