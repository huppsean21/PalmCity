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
        public static int BeltGrass { get; private set; }
        public static int BeltShrubs { get; private set; }

        /// <summary>
        /// The benchmark's streets are framed by greenery: palm rows down the avenues, shade trees along the
        /// suburban pavements, and belts of trees where town meets open ground. This plants them after the districts
        /// are built, only where nothing else stands (houses, lamps, hydrants, parked cars) and never on a road.
        /// It has its own random stream so the rest of the map keeps its layout.
        /// </summary>
        static void Greenery(params StreetGrid[] grids)
        {
            AvenueTrees = TreeLineTrees = BeltGrass = BeltShrubs = 0;
            Physics.SyncTransforms();
            var rng = new System.Random(0x61eaf);
            var group = new GameObject("Greenery").transform;
            group.SetParent(R, false);

            foreach (StreetGrid g in grids)
            {
                if (g == null || !g.HasBlocks) continue;
                bool palms = g.district == District.Strip || g.district == District.Hood;
                float spacing = g.district == District.Strip ? 9f : g.district == District.Hood ? 11f : 14f;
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
                    for (float s = 0f; s < per; s += 6f)
                    {
                        if (rng.Next(100) < 18) continue;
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
                            {
                                TreeLineTrees++;
                                // undergrowth: long grass and a shrub or two round the trunk, so the belt reads as a thicket
                                if (k == 0 && BeltGrass < 500)
                                {
                                    GrassRenderer.AddArea(new Vector3(p.x, -0.03f, p.y), 9f, 9f, 0.6f, 0.5f);
                                    BeltGrass++;
                                }
                                if (rng.Next(100) < 55)
                                {
                                    Vector3 bp = new Vector3(p.x + VF(rng, -3f, 3f), 0f, p.y + VF(rng, -3f, 3f));
                                    if (WorldMap.OnLand(bp) && !WorldMap.OnAnyRoad(bp)) { Foliage.CreateBush(group, group.InverseTransformPoint(bp), rng); BeltShrubs++; }
                                }
                            }
                        }
                    }
                }
            }
            Debug.Log($"WORLD greenery avenue={AvenueTrees} treeLines={TreeLineTrees} grass={BeltGrass} shrubs={BeltShrubs}");
        }

        static void AvenueRow(Transform group, StreetGrid g, System.Random rng, Vector2 a, Vector2 b, float spacing, bool palms)
        {
            float len = Vector2.Distance(a, b);
            if (len < 4f) return;
            int n = Mathf.Max(1, Mathf.FloorToInt(len / spacing));
            float step = len / n;
            for (int i = 0; i <= n; i++)
            {
                if (rng.Next(100) < 12) continue;   // gaps, like real planting (dead trees, driveways)
                Vector2 p = Vector2.Lerp(a, b, len > 0f ? i * step / len : 0f);
                bool palm = palms ? rng.Next(100) < 85 : rng.Next(100) < 15;
                if (PlantAt(group, new Vector3(p.x, g.curb, p.y), rng, VF(rng, 0.9f, 1.15f), palm, 1.1f))
                {
                    AvenueTrees++;
                    // undergrowth around the trunk: the benchmark's avenues have shrubs and grass, not bare trunks on bare paving
                    if (rng.Next(100) < 70)
                    {
                        Vector3 bp = new Vector3(p.x + VF(rng, -1.4f, 1.4f), g.curb, p.y + VF(rng, -1.4f, 1.4f));
                        if (WorldMap.OnLand(bp) && !WorldMap.OnAnyRoad(bp)) { Foliage.CreateBush(group, group.InverseTransformPoint(bp), rng); BeltShrubs++; }
                    }
                    if (rng.Next(100) < 40 && BeltGrass < 800)
                    {
                        GrassRenderer.AddArea(new Vector3(p.x, g.curb - 0.05f, p.y), 3.2f, 3.2f, 0.45f, 0.4f);
                        BeltGrass++;
                    }
                }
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

        /// <summary>Cars parked along the kerbs (static, solid, drawn only nearby).</summary>
        public static int KerbCars { get; private set; }
        /// <summary>Kerbside repair scenes: a jack, a toolbox, a wheel off and an oil stain beside a parked car.</summary>
        public static int RepairScenes { get; private set; }

        /// <summary>
        /// The benchmark's streets are lined with parked cars; ours had a handful. This parks the game's own car
        /// roster nose to tail along both kerbs of every district street (gaps at the junctions and crossings),
        /// with now and then someone's half-finished repair job beside one. Own random stream; static, no physics body.
        /// </summary>
        static void ParkKerbCars(CityBuilder builder, params StreetGrid[] grids)
        {
            KerbCars = RepairScenes = 0;
            var rng = new System.Random(0xca75);
            var holder = new GameObject("Kerb Cars").transform;
            holder.SetParent(R, false);
            Physics.SyncTransforms();
            foreach (StreetGrid g in grids)
            {
                if (g == null || !g.HasBlocks || g.farm || g.highway) continue;
                int chance = g.district == District.Hood ? 50 : g.district == District.Strip ? 42 : g.district == District.Downtown ? 30 : g.district == District.Suburbs ? 34 : 24;
                float off = g.road * 0.5f - 1.3f;
                for (int pass = 0; pass < 2; pass++)
                {
                    float[] lines = pass == 0 ? g.xs : g.zs, cross = pass == 0 ? g.zs : g.xs;
                    for (int i = 0; i < lines.Length; i++)
                        for (int j = 0; j < cross.Length - 1; j++)
                            for (int side = -1; side <= 1; side += 2)
                            {
                                float a = cross[j] + g.road * 0.5f + 9f, b = cross[j + 1] - g.road * 0.5f - 9f;
                                for (float t = a; t + 5.2f < b; t += 6.4f)
                                {
                                    if (rng.Next(100) >= chance || KerbCars >= 900) continue;
                                    float along = t + 2.6f;
                                    // mid-block stays clear: police roadblocks park nose to nose across the road there
                                    if (Mathf.Abs(along - (cross[j] + cross[j + 1]) * 0.5f) < 8f) continue;
                                    Vector3 at = pass == 0 ? new Vector3(lines[i] + side * off, 0f, along) : new Vector3(along, 0f, lines[i] + side * off);
                                    if (!WorldMap.OnLand(at)) continue;
                                    bool clash = false;
                                    foreach (CityBuilder.SpawnPoint sp in builder.CarSpawns)
                                        if ((sp.position - at).sqrMagnitude < 49f) { clash = true; break; }
                                    if (clash) continue;
                                    // facing with the traffic on that side of the road
                                    Vector3 fwd = pass == 0 ? new Vector3(0f, 0f, side) : new Vector3(-side, 0f, 0f);
                                    Quaternion rot = Quaternion.LookRotation(fwd);
                                    if (Physics.CheckBox(at + Vector3.up * 1f, new Vector3(1.1f, 0.6f, 2.4f), rot, ~0, QueryTriggerInteraction.Ignore)) continue;
                                    int pick = rng.Next(10);
                                    CarType type = pick < 2 ? CarType.Sports : pick < 4 ? CarType.Truck : CarType.Sedan;
                                    Vector3 size = type == CarType.Sports ? new Vector3(2f, 0.55f, 4.3f) : type == CarType.Truck ? new Vector3(2.1f, 0.9f, 4.5f) : new Vector3(2f, 0.7f, 4.4f);
                                    var car = new GameObject("Kerb Car " + type).transform;
                                    car.SetParent(holder, false);
                                    car.position = at + Vector3.up * 0.4f;
                                    car.rotation = rot;
                                    CarModel.Build(car, type, Car.PaintAt(rng.Next(64)), size, out _, out _, out _, out _, out _, out _, rng.Next(0xffff));
                                    var box = car.gameObject.AddComponent<BoxCollider>();
                                    box.size = new Vector3(size.x, 1.3f, size.z);
                                    box.center = new Vector3(0f, 0.35f, 0f);
                                    if (rng.Next(100) < 7) { RepairScene(car, side, size); RepairScenes++; }
                                    Grit.Cull(car, 0.012f);
                                    KerbCars++;
                                }
                            }
                }
            }
            Physics.SyncTransforms();
            Debug.Log($"WORLD kerb cars={KerbCars} repairs={RepairScenes}");
        }

        /// <summary>A repair left half done on the kerb side: jack under the sill, a wheel off, toolbox, oil stain.</summary>
        static void RepairScene(Transform car, int side, Vector3 size)
        {
            var s = new GameObject("Repair").transform;
            s.SetParent(car, false);
            float kx = size.x * 0.5f + 0.55f;   // the pavement side is +x in the car's frame for side -1, -x for +1; use the street side for safety
            Prims.Box("Oil Stain", s, new Vector3(0f, -0.38f, 0.6f), new Vector3(1.4f, 0.01f, 1.8f), new Color(0.05f, 0.05f, 0.05f), false, Surface.Asphalt);
            Prims.Box("Jack", s, new Vector3(kx - 0.35f, -0.25f, 1.2f), new Vector3(0.3f, 0.25f, 0.6f), new Color(0.7f, 0.1f, 0.08f), false, Surface.Paint);
            Prims.Box("Toolbox", s, new Vector3(kx, -0.22f, -0.6f), new Vector3(0.5f, 0.3f, 0.25f), new Color(0.75f, 0.12f, 0.1f), false, Surface.Paint);
            Prims.Make(PrimitiveType.Cylinder, "Spare Wheel", s, new Vector3(kx + 0.1f, -0.05f, 0.1f), new Vector3(0.62f, 0.11f, 0.62f), new Color(0.06f, 0.06f, 0.07f), false, Surface.Rubber)
                .transform.localRotation = Quaternion.Euler(0f, 0f, 80f);
            Prims.Box("Rag", s, new Vector3(kx - 0.1f, -0.36f, -1.2f), new Vector3(0.35f, 0.02f, 0.3f), new Color(0.6f, 0.55f, 0.45f), false, Surface.Plain);
        }

        /// <summary>Patched asphalt and tar seams on the roads (the benchmark's roads are worn, not freshly laid).</summary>
        public static int RoadPatches { get; private set; }

        /// <summary>
        /// Years of repairs on every street and highway: rectangles of newer and older asphalt where trenches were
        /// filled, and black tar-sealed cracks wandering along the lane joints. Flat, no colliders; merged with the world.
        /// </summary>
        static void WearRoads()
        {
            RoadPatches = 0;
            var rng = new System.Random(0x7a77);
            foreach (WorldMap.Road r in WorldMap.Roads)
            {
                if (r.kind == WorldMap.Dirt) continue;
                Vector2 dir = r.b - r.a;
                float len = dir.magnitude;
                if (len < 8f) continue;
                dir /= len;
                Vector2 side = new Vector2(dir.y, -dir.x);
                float yaw = Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg;
                float top = (r.kind == WorldMap.Highway ? 0.035f : 0.022f) + 0.006f;
                int n = Mathf.Max(1, Mathf.RoundToInt(len / (r.kind == WorldMap.Highway ? 24f : 12f)));
                for (int k = 0; k < n; k++)
                {
                    Vector2 c = r.a + dir * VF(rng, 4f, len - 4f) + side * VF(rng, -(r.width * 0.5f - 1.2f), r.width * 0.5f - 1.2f);
                    var at = new Vector3(c.x, top, c.y);
                    if (!WorldMap.OnLand(at)) continue;
                    float g = VF(rng, 0.13f, 0.3f);
                    Color col = new Color(g, g * VF(rng, 0.97f, 1.01f), g * VF(rng, 0.96f, 1.03f));
                    float pl = VF(rng, 1.6f, 7f), pw = VF(rng, 1.2f, 3.6f);
                    GameObject patch = Prims.Box("Road Patch", R, at, new Vector3(pw, 0.004f, pl), col, false, Surface.Asphalt, pw / 4f, pl / 4f);
                    patch.transform.localRotation = Quaternion.Euler(0f, yaw + VF(rng, -3f, 3f), 0f);
                    patch.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    RoadPatches++;
                }
                // tar-sealed cracks along a lane joint, in short wandering pieces
                int seams = Mathf.RoundToInt(len / 28f);
                for (int k = 0; k < seams; k++)
                {
                    float lat = (rng.Next(2) == 0 ? -1f : 1f) * r.width * VF(rng, 0.15f, 0.35f);
                    float t0 = VF(rng, 3f, Mathf.Max(4f, len - 20f));
                    int pieces = 2 + rng.Next(4);
                    float ang = yaw;
                    for (int q = 0; q < pieces; q++)
                    {
                        float pl = VF(rng, 2f, 5f);
                        Vector2 c = r.a + dir * (t0 + q * pl * 0.95f) + side * (lat + VF(rng, -0.3f, 0.3f));
                        var at = new Vector3(c.x, top + 0.001f, c.y);
                        if (!WorldMap.OnLand(at)) continue;
                        ang += VF(rng, -14f, 14f);
                        GameObject seam = Prims.Box("Tar Seam", R, at, new Vector3(VF(rng, 0.07f, 0.16f), 0.004f, pl), new Color(0.035f, 0.035f, 0.04f), false, Surface.Asphalt, 0.2f, pl / 4f);
                        seam.transform.localRotation = Quaternion.Euler(0f, ang, 0f);
                        seam.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        RoadPatches++;
                    }
                }
            }
            Debug.Log($"WORLD road patches={RoadPatches}");
        }
    }
}
