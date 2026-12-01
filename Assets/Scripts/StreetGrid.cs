using System.Collections.Generic;
using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// One district's streets: road centre lines across and along, with blocks between them. Traffic drives
    /// junction to junction on it, people walk the pavements round its blocks and cross at the corners, and
    /// the police route along it. The old city is the first grid; each district adds its own, and every
    /// highway and bridge is a grid one road wide (two junctions, one at each end).
    /// </summary>
    public class StreetGrid
    {
        public string name;
        public District district;
        public float[] xs, zs;
        public float road = 12f, curb = 0.2f;
        /// <summary>How far in from the kerb people walk.</summary>
        public float walkInset = 4.5f;
        /// <summary>Crowds and traffic here compared with mid-city on the same setting.</summary>
        public float people = 1f, cars = 1f;
        /// <summary>The hood: gang members on the corners. Farmland: farm trucks.</summary>
        public bool gang, farm;
        /// <summary>Traffic lights at the junctions (the old city only; elsewhere drivers slow and go).</summary>
        public bool signals;
        /// <summary>A highway or bridge: one road, no blocks, nobody on foot.</summary>
        public bool highway;
        public int parkBx = -1, parkBz = -1;

        public int Nx => xs.Length;
        public int Nz => zs.Length;
        public int BlocksX => Nx - 1;
        public int BlocksZ => Nz - 1;
        public bool HasBlocks => !highway && BlocksX > 0 && BlocksZ > 0;

        public Vector3 Node(int i, int j) => new Vector3(xs[i], 0f, zs[j]);
        public bool Valid(int i, int j) => i >= 0 && j >= 0 && i < Nx && j < Nz;

        public Rect Bounds => Rect.MinMaxRect(xs[0] - road * 0.5f, zs[0] - road * 0.5f, xs[Nx - 1] + road * 0.5f, zs[Nz - 1] + road * 0.5f);

        public Vector3 BlockCentre(int bx, int bz) => new Vector3((xs[bx] + xs[bx + 1]) * 0.5f, 0f, (zs[bz] + zs[bz + 1]) * 0.5f);
        /// <summary>Half the size of a block's pavement (kerb to kerb).</summary>
        public Vector2 BlockHalf(int bx, int bz) => new Vector2((xs[bx + 1] - xs[bx] - road) * 0.5f, (zs[bz + 1] - zs[bz] - road) * 0.5f);
        public Rect BlockRect(int bx, int bz)
        {
            Vector3 c = BlockCentre(bx, bz);
            Vector2 h = BlockHalf(bx, bz);
            return Rect.MinMaxRect(c.x - h.x, c.z - h.y, c.x + h.x, c.z + h.y);
        }

        static int Nearest(float[] lines, float v)
        {
            int best = 0;
            for (int i = 1; i < lines.Length; i++)
                if (Mathf.Abs(lines[i] - v) < Mathf.Abs(lines[best] - v)) best = i;
            return best;
        }
        public int NearestI(float x) => Nearest(xs, x);
        public int NearestJ(float z) => Nearest(zs, z);

        static int Cell(float[] lines, float v)
        {
            for (int i = 0; i < lines.Length - 1; i++)
                if (v < lines[i + 1]) return i;
            return Mathf.Max(0, lines.Length - 2);
        }
        public int BlockX(float x) => Cell(xs, x);
        public int BlockZ(float z) => Cell(zs, z);

        /// <summary>True on a block's pavement (up the kerb), false on a road or outside the grid.</summary>
        public bool OnBlock(Vector3 p)
        {
            if (!HasBlocks || !Bounds.Contains(new Vector2(p.x, p.z)))
                return false;
            float h = road * 0.5f;
            foreach (float x in xs) if (Mathf.Abs(p.x - x) < h) return false;
            foreach (float z in zs) if (Mathf.Abs(p.z - z) < h) return false;
            return true;
        }

        /// <summary>How far a point is from the grid (zero inside it).</summary>
        public float Distance(Vector3 p)
        {
            Rect r = Bounds;
            float dx = Mathf.Max(r.xMin - p.x, 0f, p.x - r.xMax), dz = Mathf.Max(r.yMin - p.z, 0f, p.z - r.yMax);
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>Evenly spaced road lines from min to max, with the outer roads' edges on the bounds.</summary>
        public static float[] Lines(float min, float max, float block, float road)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt((max - min - road) / (block + road)));
            float pitch = (max - min - road) / n;
            var lines = new float[n + 1];
            for (int i = 0; i <= n; i++)
                lines[i] = min + road * 0.5f + i * pitch;
            return lines;
        }
    }

    /// <summary>Every street grid on the map, the old city first.</summary>
    public static class RoadNet
    {
        public static readonly List<StreetGrid> Grids = new List<StreetGrid>();
        public static StreetGrid Core => Grids.Count > 0 ? Grids[0] : null;

        public static void Reset() => Grids.Clear();
        public static StreetGrid Add(StreetGrid g) { Grids.Add(g); return g; }

        /// <summary>The grid a point is in or nearest to; with blocks only, it skips highways and bridges.
        /// Inside two (where they meet), the one with blocks wins.</summary>
        public static StreetGrid Nearest(Vector3 p, bool withBlocks = false)
        {
            StreetGrid best = null;
            float bestD = float.MaxValue;
            foreach (StreetGrid g in Grids)
            {
                if (withBlocks && !g.HasBlocks)
                    continue;
                float d = g.Distance(p) + (g.HasBlocks ? 0f : 0.01f);
                if (d < bestD) { bestD = d; best = g; }
            }
            return best;
        }

        /// <summary>Grids with any road within reach of a point.</summary>
        public static void Within(Vector3 p, float reach, List<StreetGrid> into)
        {
            into.Clear();
            foreach (StreetGrid g in Grids)
                if (g.Distance(p) < reach) into.Add(g);
        }

        public static StreetGrid For(District d)
        {
            foreach (StreetGrid g in Grids)
                if (g.district == d && g.HasBlocks) return g;
            return null;
        }
    }
}
