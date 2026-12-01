using System.Collections.Generic;
using UnityEngine;

namespace PalmCity
{
    public enum District { Downtown, Strip, Suburbs, Hood, Docks, Airport, Countryside }

    /// <summary>
    /// The layout of the whole map: the old city is downtown in the middle, with the beach strip island to the east,
    /// the mainland to the west (suburbs, the hood and the docks), the airport island to the south and farmland to
    /// the north, joined by bridges and a highway loop. Everything here is plain data, so the smoke test can check it.
    /// </summary>
    public static class WorldMap
    {
        /// <summary>Half the width of the playable square, water included (3.8 km across).</summary>
        public const float Half = 1900f;

        public struct Area { public District district; public Rect rect; }
        public struct Road { public Vector2 a, b; public float width; public int kind; public string name; }
        public const int Street = 0, Highway = 1, Dirt = 2;

        public static readonly List<Area> Districts = new List<Area>();
        public static readonly List<Rect> Land = new List<Rect>();
        public static readonly List<Road> Roads = new List<Road>();
        public static readonly List<Vector3> Safehouses = new List<Vector3>();
        /// <summary>Police stations: where squad cars pull out from (one per district).</summary>
        public static readonly List<Vector3> Stations = new List<Vector3>();
        public static readonly List<District> StationDistricts = new List<District>();
        public static readonly List<string> Brands = new List<string>();
        public static readonly Dictionary<District, int> Buildings = new Dictionary<District, int>();
        public static int Bridges, Crossings;

        public static float CoreHalf => CityBuilder.CitySize * 0.5f + CityBuilder.BeachWidth;

        public static void Reset()
        {
            Districts.Clear(); Land.Clear(); Roads.Clear(); Safehouses.Clear(); Stations.Clear(); StationDistricts.Clear(); Brands.Clear(); Buildings.Clear();
            Bridges = 0; Crossings = 0;
            foreach (District d in System.Enum.GetValues(typeof(District)))
                Buildings[d] = 0;
        }

        public static void Count(District d, int n = 1) => Buildings[d] = Buildings[d] + n;

        public static Rect R(float x0, float z0, float x1, float z1) => Rect.MinMaxRect(x0, z0, x1, z1);

        public static void AddRoad(float ax, float az, float bx, float bz, float width, int kind, string name)
        {
            Roads.Add(new Road { a = new Vector2(ax, az), b = new Vector2(bx, bz), width = width, kind = kind, name = name });
        }

        /// <summary>The road's footprint (axis-aligned, as every road on the map is).</summary>
        public static Rect Footprint(Road r)
        {
            float h = r.width * 0.5f;
            return Rect.MinMaxRect(Mathf.Min(r.a.x, r.b.x) - h, Mathf.Min(r.a.y, r.b.y) - h,
                Mathf.Max(r.a.x, r.b.x) + h, Mathf.Max(r.a.y, r.b.y) + h);
        }

        public static bool OnLand(Vector3 p)
        {
            var q = new Vector2(p.x, p.z);
            if (Mathf.Abs(p.x) < CoreHalf && Mathf.Abs(p.z) < CoreHalf)
                return true;
            foreach (Rect r in Land)
                if (r.Contains(q))
                    return true;
            return false;
        }

        public static bool OnAnyRoad(Vector3 p)
        {
            var q = new Vector2(p.x, p.z);
            foreach (Road r in Roads)
                if (Footprint(r).Contains(q)) return true;
            return false;
        }

        /// <summary>Where the beach volleyball nets stand on the strip's sand.</summary>
        /// <summary>Beach towels under the umbrellas, where sunbathers lie.</summary>
        public static readonly List<Vector3> Towels = new List<Vector3>();
        public static readonly float[] Volleyball = { -620f, -120f, 380f };

        public static bool InBounds(Vector3 p) => Mathf.Abs(p.x) < Half && Mathf.Abs(p.z) < Half;

        public static District DistrictAt(Vector3 p)
        {
            var q = new Vector2(p.x, p.z);
            foreach (Area a in Districts)
                if (a.rect.Contains(q))
                    return a.district;
            return District.Downtown;
        }

        /// <summary>How many roads can be reached by driving from the road nearest the given spot.</summary>
        public static int Reachable(Vector3 from, out int total, out string firstUnreached)
        {
            total = Roads.Count;
            firstUnreached = "";
            if (total == 0)
                return 0;
            var rects = new Rect[total];
            int start = 0;
            float best = float.MaxValue;
            var q = new Vector2(from.x, from.z);
            for (int i = 0; i < total; i++)
            {
                rects[i] = Footprint(Roads[i]);
                Rect r = rects[i];
                float dx = Mathf.Max(r.xMin - q.x, 0f, q.x - r.xMax), dz = Mathf.Max(r.yMin - q.y, 0f, q.y - r.yMax);
                float d = dx * dx + dz * dz;
                if (d < best) { best = d; start = i; }
            }
            var seen = new bool[total];
            var queue = new Queue<int>();
            queue.Enqueue(start);
            seen[start] = true;
            int count = 1;
            while (queue.Count > 0)
            {
                int i = queue.Dequeue();
                Rect a = rects[i];
                Rect grown = Rect.MinMaxRect(a.xMin - 0.5f, a.yMin - 0.5f, a.xMax + 0.5f, a.yMax + 0.5f);
                for (int j = 0; j < total; j++)
                    if (!seen[j] && grown.Overlaps(rects[j]))
                    {
                        seen[j] = true;
                        count++;
                        queue.Enqueue(j);
                    }
            }
            for (int i = 0; i < total; i++)
                if (!seen[i]) { firstUnreached = Roads[i].name + " " + Roads[i].a + "-" + Roads[i].b; break; }
            return count;
        }
    }
}
