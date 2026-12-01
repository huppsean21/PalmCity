using System.Collections.Generic;
using UnityEngine;

namespace PalmCity
{
    public static partial class WorldBuilder
    {
        /// <summary>Trees and palms planted in rows along the pavements of the mainland districts and the strip.</summary>
        public static int AvenueTrees { get; private set; }
        /// <summary>Trees in the belts that frame the districts (edges of town, along the highways, between lots).</summary>
        public static int TreeLineTrees { get; private set; }

        /// <summary>
        /// The benchmark's streets are framed by greenery: palm rows down the avenues, shade trees along the
        /// suburban pavements, and belts of trees where town meets open ground. This plants them after the districts
        /// are built, only where nothing else stands (houses, lamps, hydrants, parked cars) and never on a road.
        /// It has its own random stream so the rest of the map keeps its layout.
        /// </summary>
        static void Greenery(params StreetGrid[] grids)
        {
            AvenueTrees = TreeLineTrees = 0;
            Physics.SyncTransforms();
            var rng = new System.Random(0x61eaf);
            var group = new GameObject("Greenery").transform;
            group.SetParent(R, false);

            foreach (StreetGrid g in grids)
            {
                if (g == null || !g.HasBlocks) continue;
                bool palms = g.district == District.Strip || g.district == District.Hood;
                float spacing = g.district == District.Strip ? 12f : g.district == District.Hood ? 16f : 20f;
                for (int bx = 0; bx < g.BlocksX; bx++)
                    for (int bz = 0; bz < g.BlocksZ; bz++)
                    {
                        if (bx == g.parkBx && bz == g.parkBz) continue;
                        Rect b = g.BlockRect(bx, bz);
                        float inset = 1.5f;
                        // the four pavements of the block, kept clear of the corners where people cross
                        AvenueRow(group, g, rng, new Vector2(b.xMin + 7f, b.yMin + inset), new Vector2(b.xMax - 7f, b.yMin + inset), spacing, palms);
                        AvenueRow(group, g, rng, new Vector2(b.xMin + 7f, b.yMax - inset), new Vector2(b.xMax - 7f, b.yMax - inset), spacing, palms);
                        AvenueRow(group, g, rng, new Vector2(b.xMin + inset, b.yMin + 7f), new Vector2(b.xMin + inset, b.yMax - 7f), spacing, palms);
                        AvenueRow(group, g, rng, new Vector2(b.xMax - inset, b.yMin + 7f), new Vector2(b.xMax - inset, b.yMax - 7f), spacing, palms);
                    }

                // a belt of trees round the outside of the district, in clumps with gaps, like the benchmark's tree lines
                if (g.district == District.Suburbs || g.district == District.Hood || g.district == District.Countryside)
                {
                    Rect r = g.Bounds;
                    float per = 2f * (r.width + r.height);
                    for (float s = 0f; s < per; s += 9f)
                    {
                        if (rng.Next(100) < 30) continue;
                        Vector2 edge, outward;
                        if (s < r.width) { edge = new Vector2(r.xMin + s, r.yMin); outward = Vector2.down; }
                        else if (s < r.width + r.height) { edge = new Vector2(r.xMax, r.yMin + s - r.width); outward = Vector2.right; }
                        else if (s < 2f * r.width + r.height) { edge = new Vector2(r.xMax - (s - r.width - r.height), r.yMax); outward = Vector2.up; }
                        else { edge = new Vector2(r.xMin, r.yMax - (s - 2f * r.width - r.height)); outward = Vector2.left; }
                        int n = 1 + rng.Next(3);
                        for (int k = 0; k < n; k++)
                        {
                            Vector2 p = edge + outward * VF(rng, 9f, 34f) + new Vector2(VF(rng, -4f, 4f), VF(rng, -4f, 4f));
                            if (PlantAt(group, new Vector3(p.x, 0f, p.y), rng, g.district == District.Countryside ? 1.25f : VF(rng, 0.95f, 1.35f), false, 2.2f))
                                TreeLineTrees++;
                        }
                    }
                }
            }
            Debug.Log($"WORLD greenery avenue={AvenueTrees} treeLines={TreeLineTrees}");
        }

        static void AvenueRow(Transform group, StreetGrid g, System.Random rng, Vector2 a, Vector2 b, float spacing, bool palms)
        {
            float len = Vector2.Distance(a, b);
            if (len < 4f) return;
            int n = Mathf.Max(1, Mathf.FloorToInt(len / spacing));
            float step = len / n;
            for (int i = 0; i <= n; i++)
            {
                if (rng.Next(100) < 20) continue;   // gaps, like real planting (dead trees, driveways)
                Vector2 p = Vector2.Lerp(a, b, len > 0f ? i * step / len : 0f);
                bool palm = palms ? rng.Next(100) < 85 : rng.Next(100) < 15;
                if (PlantAt(group, new Vector3(p.x, g.curb, p.y), rng, VF(rng, 0.9f, 1.15f), palm, 1.1f))
                    AvenueTrees++;
            }
        }

        static readonly Collider[] s_greenHits = new Collider[8];

        /// <summary>Plants one tree or palm if the spot is on land, off the roads and clear of anything standing there.</summary>
        static bool PlantAt(Transform group, Vector3 p, System.Random rng, float scale, bool palm, float clear)
        {
            if (!WorldMap.OnLand(p) || WorldMap.OnAnyRoad(p)) return false;
            // find the ground; reject roofs, walls, water and steep slopes
            if (!Physics.Raycast(new Vector3(p.x, p.y + 60f, p.z), Vector3.down, out RaycastHit hit, 120f, ~0, QueryTriggerInteraction.Ignore))
                return false;
            if (hit.normal.y < 0.85f || hit.point.y > p.y + 0.6f || hit.point.y < p.y - 3f) return false;
            Vector3 at = new Vector3(p.x, hit.point.y, p.z);
            // anything standing within reach (a house, lamp, hydrant, parked car, another tree) keeps the spot clear
            int n = Physics.OverlapSphereNonAlloc(at + Vector3.up * (clear + 0.4f), clear, s_greenHits, ~0, QueryTriggerInteraction.Ignore);
            if (n > 0) return false;
            GameObject tree = palm ? Foliage.CreatePalm(group, group.InverseTransformPoint(at), rng)
                                   : Foliage.CreateTree(group, group.InverseTransformPoint(at), rng, scale);
            Physics.SyncTransforms();
            return tree != null;
        }
    }
}
