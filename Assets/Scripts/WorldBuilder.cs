using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PalmCity
{
    /// <summary>
    /// Builds the map around the old city (which becomes downtown): the beach strip island to the east, the
    /// mainland to the west with the suburbs, the hood and the docks, the airport island to the south and
    /// farmland to the north, all joined by bridges and a highway loop, with far mountains all round.
    /// Every district registers a street grid (see RoadNet) so traffic, crowds and the police work there too.
    /// Its own random numbers, so the old city comes out exactly as before. Afterwards the fixed parts are
    /// merged into one mesh per material per 250 m square, so the whole map draws in a few hundred batches.
    /// </summary>
    public static partial class WorldBuilder
    {
        static Transform R;
        static System.Random s_rng;
        public static Transform Root => R;
        public static int MergedFrom { get; private set; }
        public static int MergedInto { get; private set; }

        static readonly Color AsphaltC = new Color(0.27f, 0.27f, 0.28f), WalkC = new Color(0.78f, 0.76f, 0.71f), SandC = new Color(0.80f, 0.71f, 0.55f);
        static readonly Color LawnC = new Color(0.60f, 0.68f, 0.44f), DryC = new Color(0.78f, 0.72f, 0.50f), DirtC = new Color(0.60f, 0.50f, 0.38f), YardC = new Color(0.40f, 0.39f, 0.37f), ScrubC = new Color(0.55f, 0.53f, 0.40f);
        static readonly Color ConcreteC = new Color(0.70f, 0.69f, 0.66f), RailC = new Color(0.74f, 0.74f, 0.72f), ParapetC = new Color(0.62f, 0.60f, 0.56f);
        static readonly Color GlassC = new Color(0.22f, 0.28f, 0.32f), DoorC = new Color(0.30f, 0.20f, 0.14f), MetalC = new Color(0.55f, 0.56f, 0.56f);
        static readonly Color[] Pastels =
        {
            new Color(0.95f, 0.74f, 0.80f), new Color(0.70f, 0.90f, 0.84f), new Color(0.97f, 0.92f, 0.78f), new Color(0.66f, 0.86f, 0.92f),
            new Color(0.84f, 0.76f, 0.92f), new Color(0.96f, 0.96f, 0.93f), new Color(0.98f, 0.82f, 0.62f),
        };
        static readonly Color[] Corrugated =
        {
            new Color(0.52f, 0.58f, 0.62f), new Color(0.62f, 0.40f, 0.30f), new Color(0.82f, 0.78f, 0.68f), new Color(0.42f, 0.52f, 0.44f), new Color(0.70f, 0.70f, 0.70f),
        };
        static readonly Color[] Containers =
        {
            new Color(0.70f, 0.20f, 0.16f), new Color(0.16f, 0.36f, 0.62f), new Color(0.20f, 0.50f, 0.30f), new Color(0.85f, 0.60f, 0.18f),
            new Color(0.55f, 0.55f, 0.56f), new Color(0.45f, 0.28f, 0.20f), new Color(0.90f, 0.90f, 0.88f),
        };
        static readonly Color[] Crops =
        {
            new Color(0.46f, 0.58f, 0.30f), new Color(0.86f, 0.76f, 0.45f), new Color(0.56f, 0.44f, 0.32f), new Color(0.62f, 0.66f, 0.36f),
        };

        static float F() => (float)s_rng.NextDouble();
        static float F(float a, float b) => a + (b - a) * (float)s_rng.NextDouble();
        static int I(int n) => s_rng.Next(n);
        static float VF(System.Random r, float a, float b) => a + (b - a) * (float)r.NextDouble();
        static int H(int a, int b, int c) => (int)(HouseStyle.Hash(a, b, c) & 0x7fffffff);

        static GameObject Box(string n, Vector3 c, Vector3 s, Color col, bool coll = false, Surface surf = Surface.Plain, float tx = 1f, float ty = 1f)
            => Prims.Box(n, R, c, s, col, coll, surf, tx, ty);
        static GameObject Cyl(string n, Vector3 c, Vector3 s, Color col, bool coll = false, Surface surf = Surface.Paint)
            => Prims.Make(PrimitiveType.Cylinder, n, R, c, s, col, coll, surf);

        public static Transform Build(Transform city, int seed, CityBuilder builder)
        {
            WorldMap.Reset();
            R = new GameObject("World").transform;
            R.SetParent(city, false);
            s_rng = new System.Random(seed * 7 + 1986);
            s_roofs.Clear();
            s_segs.Clear();
            MergedFrom = MergedInto = 0;
            YardPlants = LawnAreas = 0;
            GraffitiPlaced = JunkPlaced = GrimePlaced = DirtStrips = DirtBlocks = 0;
            WallsGrimed = WallGrimeQuads = 0;
            GrimedWallSpots.Clear();
            CrackSpots.Clear();
            Alleys.Clear();

            Districts();
            Lands();
            StreetGrid hood = Grid("Hood", District.Hood, -1500f, -362f, -560f, 350f, 60f, 46f, 12f, 0.85f, 0.8f);
            hood.gang = true;
            StreetGrid suburbs = Grid("Suburbs", District.Suburbs, -1500f, 338f, -560f, 1430f, 120f, 56f, 12f, 0.6f, 0.65f);
            StreetGrid docks = Grid("Docks", District.Docks, -1500f, -1460f, -640f, -350f, 100f, 72f, 12f, 0.4f, 0.5f);
            var strip = RoadNet.Add(new StreetGrid { name = "Beach Strip", district = District.Strip, road = 12f, people = 1.15f, cars = 1.1f,
                xs = new[] { 532f, 600f, 694f }, zs = StreetGrid.Lines(-1000f, 1000f, 188f, 12f) });
            var airport = RoadNet.Add(new StreetGrid { name = "Airport", district = District.Airport, road = 12f, people = 0.45f, cars = 0.5f,
                xs = new[] { -400f, 37f, 400f, 680f }, zs = new[] { -1450f, -1100f, -850f, -730f } });
            var farm = RoadNet.Add(new StreetGrid { name = "Countryside", district = District.Countryside, road = 8f, curb = 0f, walkInset = 2.5f,
                people = 0.12f, cars = 0.3f, farm = true, xs = new[] { -1500f, -1200f, -700f, -200f, 300f, 600f }, zs = new[] { 1420f, 1650f, 1850f } });
            Highways();

            RoadsFor(RoadNet.Core, skip: true);
            RoadsFor(hood, skipX0: true);
            RoadsFor(suburbs, skipX0: true, skipZ0: true, skipZLast: true);
            RoadsFor(docks, skipX0: true, skipZ0: true, skipZLast: true);
            RoadsFor(strip, skipXs: new[] { 1 });
            RoadsFor(airport, skipZ0: true, skipXs: new[] { 1 });
            RoadsFor(farm, skipZ0: true);
            foreach (StreetGrid g in RoadNet.Grids)
                if (g.highway) RoadsFor(g);
            DrawRoads();

            Hood(hood);
            Suburbs(suburbs);
            Docks(docks);
            Strip(strip);
            Airport(airport);
            Countryside(farm);
            DowntownStation();
            ParkedCars(builder);
            WallGrime();
            Greenery(hood, suburbs, strip, farm, docks);
            ParkKerbCars(builder, hood, suburbs, strip, docks);   // downtown keeps its kerbs clear for the police chase routes
            WearRoads();

            Merge(R, 250f);
            Debug.Log($"WORLD districts={WorldMap.Districts.Count} grids={RoadNet.Grids.Count} roads={WorldMap.Roads.Count} bridges={WorldMap.Bridges} " +
                $"stations={WorldMap.Stations.Count} brands={string.Join(",", WorldMap.Brands)} merged {MergedFrom}->{MergedInto}");
            return R;
        }

        static void Districts()
        {
            void A(District d, float x0, float z0, float x1, float z1) => WorldMap.Districts.Add(new WorldMap.Area { district = d, rect = WorldMap.R(x0, z0, x1, z1) });
            float c = WorldMap.CoreHalf;
            A(District.Downtown, -c, -c, c, c);
            A(District.Strip, 520f, -1000f, 900f, 1000f);
            A(District.Hood, -1500f, -362f, -540f, 344f);
            A(District.Suburbs, -1500f, 344f, -540f, 1410f);
            A(District.Docks, -1500f, -1500f, -470f, -362f);
            A(District.Airport, -420f, -1700f, 700f, -720f);
            A(District.Countryside, -1850f, 1410f, 900f, 1880f);
            A(District.Countryside, -1850f, -1500f, -1500f, 1410f);
        }

        static void Lands()
        {
            Land(WorldMap.R(-1850f, -1500f, -540f, 1360f), DryC, Surface.Grass);
            Land(WorldMap.R(-1850f, 1340f, 900f, 1880f), DryC, Surface.Grass);
            Land(WorldMap.R(-420f, -1700f, 700f, -720f), DryC, Surface.Grass);
            Land(WorldMap.R(520f, -1000f, 780f, 1000f), AsphaltC, Surface.Asphalt, WorldMap.R(534f, -986f, 700f, 986f));
            BeachShelf();
        }

        /// <summary>An island: a sand shore all round, district ground on top (top at y = 0).</summary>
        static void Land(Rect r, Color ground, Surface surface, Rect? inner = null)
        {
            WorldMap.Land.Add(r);
            Box("Shore", new Vector3(r.center.x, -1.05f, r.center.y), new Vector3(r.width, 2f, r.height), SandC, true, Surface.Sand, r.width / 6f, r.height / 6f);
            Rect g = inner ?? Rect.MinMaxRect(r.xMin + 14f, r.yMin + 14f, r.xMax - 14f, r.yMax - 14f);
            GameObject top = Box("Ground", new Vector3(g.center.x, -0.5f, g.center.y), new Vector3(g.width, 1f, g.height), ground, true, surface, g.width / 6f, g.height / 6f);
            var m = new Material(top.GetComponent<Renderer>().sharedMaterial) { name = "Ground " + surface };
            Scenery.AddMacro(m, 0.04f);
            top.GetComponent<Renderer>().sharedMaterial = m;
        }

        /// <summary>The strip's beach runs gently down into the sea, so people can wade and swim off it.</summary>
        static void BeachShelf()
        {
            var mesh = new Mesh { name = "Beach Shelf" };
            const int n = 24;
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            for (int i = 0; i <= n; i++)
            {
                float x = Mathf.Lerp(Sea.ShelfTop, Sea.ShelfBottom, i / (float)n);
                float y = Sea.FloorAt(x);
                v.Add(new Vector3(x, y, -1000f)); v.Add(new Vector3(x, y, 1000f));
                uv.Add(new Vector2(x / 6f, -1000f / 6f)); uv.Add(new Vector2(x / 6f, 1000f / 6f));
                if (i < n) { int a = i * 2; t.AddRange(new[] { a, a + 1, a + 2, a + 2, a + 1, a + 3 }); }
            }
            mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(t, 0);
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            GameObject shelf = MeshBuilder.Part("Beach Shelf", R, mesh, Prims.Mat(SandC, Surface.Sand), Vector3.zero);
            shelf.AddComponent<MeshCollider>().sharedMesh = mesh;
            WorldMap.Land.Add(Rect.MinMaxRect(Sea.ShelfTop - 1f, -1000f, Sea.WadeLimit, 1000f));
        }

        static StreetGrid Grid(string name, District d, float x0, float z0, float x1, float z1, float bw, float bd, float road, float people, float cars)
        {
            return RoadNet.Add(new StreetGrid { name = name, district = d, road = road, people = people, cars = cars,
                xs = StreetGrid.Lines(x0, x1, bw, road), zs = StreetGrid.Lines(z0, z1, bd, road) });
        }

        static void Highways()
        {
            void Hw(string n, float[] xs, float[] zs) => RoadNet.Add(new StreetGrid { name = n, district = District.Downtown, road = 20f, curb = 0f, highway = true,
                people = 0f, cars = 0.6f, xs = xs, zs = zs });
            float e = CityBuilder.CitySize * 0.5f - 7f;   // the old city's outer road (259 m with 7 blocks, 333 m with 9)
            Hw("East Bridge", new[] { e, 600f }, new[] { 37f });
            Hw("Strip Highway", new[] { 600f }, new[] { -1450f, 1420f });
            Hw("North Highway", new[] { -1500f, 600f }, new[] { 1420f });
            Hw("West Highway", new[] { -1500f }, new[] { -1450f, 1420f });
            Hw("South Highway", new[] { -1500f, 600f }, new[] { -1450f });
            Hw("Airport Highway", new[] { 37f }, new[] { -1450f, -e });
            Hw("North Bridge", new[] { -37f }, new[] { e, 1420f });
            Hw("West Bridge", new[] { -566f, -e }, new[] { 37f });
        }
    }
}
