using System.Collections.Generic;
using UnityEngine;

namespace PalmCity
{
    /// <summary>Roads, bridges and highway lamps, drawn from the street grids.</summary>
    public static partial class WorldBuilder
    {
        struct Seg { public Vector2 a, b; public float w; public int kind; public bool draw; public bool alongX; }
        static readonly List<Seg> s_segs = new List<Seg>();

        static void RoadsFor(StreetGrid g, bool skip = false, bool skipX0 = false, bool skipZ0 = false, bool skipZLast = false, int[] skipXs = null)
        {
            int kind = g.highway ? WorldMap.Highway : g.farm ? WorldMap.Dirt : WorldMap.Street;
            if (g.Nz >= 2)
                for (int i = 0; i < g.Nx; i++)
                {
                    bool draw = !skip && !(skipX0 && i == 0) && !(skipXs != null && System.Array.IndexOf(skipXs, i) >= 0);
                    AddSeg(g, new Vector2(g.xs[i], g.zs[0]), new Vector2(g.xs[i], g.zs[g.Nz - 1]), kind, draw, false);
                }
            if (g.Nx >= 2)
                for (int j = 0; j < g.Nz; j++)
                {
                    bool draw = !skip && !(skipZ0 && j == 0) && !(skipZLast && j == g.Nz - 1);
                    AddSeg(g, new Vector2(g.xs[0], g.zs[j]), new Vector2(g.xs[g.Nx - 1], g.zs[j]), kind, draw, true);
                }
        }

        static void AddSeg(StreetGrid g, Vector2 a, Vector2 b, int kind, bool draw, bool alongX)
        {
            s_segs.Add(new Seg { a = a, b = b, w = g.road, kind = kind, draw = draw, alongX = alongX });
            WorldMap.AddRoad(a.x, a.y, b.x, b.y, g.road, kind, g.name);
        }

        static void DrawRoads()
        {
            // the airport drop-off, off the grid
            WorldMap.AddRoad(-150f, -1462f, 350f, -1462f, 8f, WorldMap.Street, "Terminal");
            s_segs.Add(new Seg { a = new Vector2(-150f, -1462f), b = new Vector2(350f, -1462f), w = 8f, kind = WorldMap.Street, draw = true, alongX = true });

            foreach (Seg s in s_segs)
            {
                if (!s.draw) continue;
                float len = Vector2.Distance(s.a, s.b) + (s.kind == WorldMap.Highway ? 0f : s.w);
                Vector2 mid = (s.a + s.b) * 0.5f;
                // crossing roads sit a centimetre apart so the junctions don't flicker
                float top = s.kind == WorldMap.Highway ? 0.035f : s.kind == WorldMap.Dirt ? (s.alongX ? 0.014f : 0.008f) : (s.alongX ? 0.022f : 0.012f);
                Vector3 pos = new Vector3(mid.x, top - 0.02f, mid.y);
                if (s.kind == WorldMap.Dirt)
                {
                    Vector3 size = s.alongX ? new Vector3(len, 0.04f, s.w) : new Vector3(s.w, 0.04f, len);
                    Box("Dirt Road", pos, size, DirtC, false, Surface.Sand, size.x / 6f, size.z / 6f);
                }
                else
                {
                    GameObject road = Box(s.kind == WorldMap.Highway ? "Highway" : "Road", pos, new Vector3(s.w, 0.04f, len), Color.white, false, Surface.Road, 1f, len / 12f);
                    if (s.alongX) road.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
                }
                BridgeUnder(s);
                if (s.kind == WorldMap.Highway)
                    HighwayLamps(s);
            }
        }

        /// <summary>Where a road runs over water: a concrete deck on piers, with rails and lamps.</summary>
        static void BridgeUnder(Seg s)
        {
            Vector2 dir = (s.b - s.a).normalized;
            float len = Vector2.Distance(s.a, s.b);
            float start = -1f;
            for (float d = 0f; d <= len + 0.01f; d += 4f)
            {
                Vector2 p = s.a + dir * Mathf.Min(d, len);
                bool water = !WorldMap.OnLand(new Vector3(p.x, 0f, p.y));
                if (water && start < 0f) start = d;
                if ((!water || d + 4f > len) && start >= 0f)
                {
                    float end = water ? len : d;
                    Deck(s, dir, Mathf.Max(0f, start - 12f), Mathf.Min(len, end + 12f));
                    start = -1f;
                }
            }
        }

        static void Deck(Seg s, Vector2 dir, float d0, float d1)
        {
            float len = d1 - d0;
            if (len < 8f) return;
            Vector2 mid = s.a + dir * ((d0 + d1) * 0.5f);
            Vector3 c = new Vector3(mid.x, -0.7f, mid.y);
            Vector3 across = s.alongX ? Vector3.forward : Vector3.right;
            Vector3 along = s.alongX ? Vector3.right : Vector3.forward;
            float w = s.w + 3f;
            Box("Bridge Deck", c, s.alongX ? new Vector3(len, 1.4f, w) : new Vector3(w, 1.4f, len), ConcreteC, true, Surface.Concrete, len / 4f, 1f);
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 rc = c + across * side * (w * 0.5f - 0.25f) + Vector3.up * 1.15f;
                Box("Bridge Rail", rc, s.alongX ? new Vector3(len, 0.9f, 0.4f) : new Vector3(0.4f, 0.9f, len), RailC, true, Surface.Concrete, len / 4f, 1f);
                Box("Bridge Rail Top", rc + Vector3.up * 0.5f, s.alongX ? new Vector3(len, 0.1f, 0.12f) : new Vector3(0.12f, 0.1f, len), MetalC, false, Surface.Paint);
            }
            for (float d = 20f; d < len - 10f; d += 45f)
            {
                Vector3 p = c + along * (d - len * 0.5f);
                foreach (int side in new[] { -1, 1 })
                    Cyl("Bridge Pier", p + across * side * (w * 0.3f) + Vector3.down * 6f, new Vector3(2.4f, 5.3f, 2.4f), ConcreteC, false, Surface.Concrete);
            }
            for (float d = 30f; d < len - 10f; d += 70f)
                StreetLights.Build(R, c + along * (d - len * 0.5f) + across * (w * 0.5f - 0.7f) + Vector3.up * 0.7f, -across);
            WorldMap.Bridges++;
        }

        static void HighwayLamps(Seg s)
        {
            Vector2 dir = (s.b - s.a).normalized;
            float len = Vector2.Distance(s.a, s.b);
            Vector3 across = s.alongX ? Vector3.forward : Vector3.right;
            for (float d = 40f; d < len - 20f; d += 90f)
            {
                Vector2 p = s.a + dir * d;
                Vector3 at = new Vector3(p.x, 0f, p.y) + across * (s.w * 0.5f + 1.2f);
                if (!WorldMap.OnLand(at) || WorldMap.OnAnyRoad(at)) continue;
                StreetLights.Build(R, at, -across);
            }
        }
    }
}
