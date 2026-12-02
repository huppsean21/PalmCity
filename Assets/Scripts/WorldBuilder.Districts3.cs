using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PalmCity
{
    /// <summary>The airport, the countryside, downtown's precinct, parked cars, and merging meshes.</summary>
    public static partial class WorldBuilder
    {
        static void Airport(StreetGrid g)
        {
            for (int bx = 0; bx < g.BlocksX; bx++)
                for (int bz = 0; bz < g.BlocksZ; bz++)
                {
                    Rect r = g.BlockRect(bx, bz);
                    Yard(r, g.curb, 7f, ScrubC, Surface.Grass);
                    BlockLamps(r, g.curb, false);
                    KerbClutter(r, g.curb, H(bx, bz, 5555), false, true);
                    Rect inner = Inset(r, 7f);
                    float y = g.curb;
                    int hash = H(bx, bz, 1414);
                    if (bx == 0)
                    {
                        Warehouse(Rect.MinMaxRect(inner.xMin, inner.yMin, inner.xMax, inner.yMin + Mathf.Min(inner.height, 90f)), y, hash);
                        if (inner.height > 100f)
                            for (int t = 0; t < 8; t++)
                                Foliage.CreateTree(R, new Vector3(F(inner.xMin, inner.xMax), y, F(inner.yMin + 95f, inner.yMax)), s_rng, 1f);
                    }
                    else if (bx == 1 && bz == 0)
                    {
                        Box("Rental Lot", new Vector3(inner.center.x, y + 0.012f, inner.center.y), new Vector3(inner.width, 0.02f, inner.height), AsphaltC, false, Surface.Asphalt, inner.width / 5f, inner.height / 5f);
                        Station(District.Airport, new Vector3(inner.xMin + 18f, y, inner.yMin + 11f), Vector3.back, 30f, new Vector3(inner.xMin + 18f, 0f, r.yMin - 3f));
                        for (float x = inner.xMin + 40f; x < inner.xMax - 4f; x += 3.2f)
                            Box("Bay Line", new Vector3(x, y + 0.025f, inner.center.y), new Vector3(0.12f, 0.01f, 5f), Color.white, false);
                    }
                    else if (bx == 2 && bz == 0)
                    {
                        Hotel(new Vector3(inner.xMin + 15f, y, inner.center.y), 26f, Mathf.Min(inner.height, 60f), 12f, Pastels[hash % Pastels.Length], "Hotel4", hash);
                        Shell(District.Airport, "Burger", new Vector3(inner.xMax - 10f, y, inner.yMin + 7f), Vector3.back, 16f, 12f, 5f, new Color(0.9f, 0.86f, 0.78f), hash);
                    }
                    else
                        Warehouse(inner, y, hash);
                }

            // the airfield, south of the highway
            float apron = -1550f;
            Box("Runway", new Vector3(150f, 0.02f, -1640f), new Vector3(1040f, 0.04f, 45f), new Color(0.24f, 0.24f, 0.25f), false, Surface.Asphalt, 200f, 9f);
            for (float x = -340f; x < 640f; x += 30f)
                Box("Runway Stripe", new Vector3(x, 0.045f, -1640f), new Vector3(15f, 0.01f, 0.9f), Color.white, false);
            foreach (float x in new[] { -360f, 660f })
                for (int s = -4; s <= 4; s++)
                    Box("Threshold", new Vector3(x, 0.045f, -1640f + s * 4.4f), new Vector3(20f, 0.01f, 1.8f), Color.white, false);
            Box("Taxiway", new Vector3(150f, 0.018f, -1592f), new Vector3(1000f, 0.036f, 20f), new Color(0.27f, 0.27f, 0.28f), false, Surface.Asphalt, 200f, 4f);
            Box("Apron", new Vector3(100f, 0.016f, apron), new Vector3(560f, 0.032f, 60f), ConcreteC, false, Surface.Concrete, 140f, 15f);
            Box("Drop Off Kerb", new Vector3(100f, 0.1f, -1469f), new Vector3(500f, 0.2f, 3f), WalkC, true, Surface.Concrete, 125f, 1f);
            Building(District.Airport, new Vector3(100f, 0f, -1494f), 500f, 46f, 14f, new Color(0.62f, 0.72f, 0.78f), Surface.FacadeGlass, CityBuilder.OfficeGlow, 77);
            Box("Terminal Canopy", new Vector3(100f, 6.5f, -1468f), new Vector3(480f, 0.5f, 6f), new Color(0.9f, 0.9f, 0.88f), false, Surface.Concrete);
            Grit.StoreSign(R, "Airport", new Vector3(100f, 10.5f, -1470.8f), 20f, Vector3.forward);
            WorldMap.Brands.Add("Airport");
            Cyl("Control Tower", new Vector3(480f, 17f, -1500f), new Vector3(6f, 17f, 6f), ConcreteC, true, Surface.Concrete);
            Box("Tower Cab", new Vector3(480f, 36f, -1500f), new Vector3(11f, 4f, 11f), GlassC, false, Surface.Glass);
            Box("Tower Roof", new Vector3(480f, 38.3f, -1500f), new Vector3(12f, 0.6f, 12f), ConcreteC, false, Surface.Concrete);
            WorldMap.Count(District.Airport);
            for (int i = 0; i < 3; i++)
            {
                Vector3 b = new Vector3(-360f + i * 62f, 0f, -1520f);
                Building(District.Airport, b, 56f, 50f, 15f, Corrugated[i % Corrugated.Length], Surface.Paint, null, i);
                Box("Hangar Door", b + new Vector3(0f, 6.5f, -25.1f), new Vector3(44f, 13f, 0.2f), new Color(0.5f, 0.52f, 0.54f), false, Surface.Paint);
            }
            foreach (float x in new[] { -20f, 160f, 330f })
            {
                Plane(new Vector3(x, 0f, apron - 6f));
                // a jet bridge from the terminal out to the plane's front door
                Box("Jet Bridge", new Vector3(x - 4.5f, 4.6f, -1527f), new Vector3(3.2f, 3f, 16f), new Color(0.72f, 0.74f, 0.76f), false, Surface.Paint);
                Box("Jet Bridge Leg", new Vector3(x - 4.5f, 1.6f, -1532f), new Vector3(0.6f, 3.2f, 0.6f), MetalC, false, Surface.Paint);
                Box("Baggage Cart", new Vector3(x + 9f, 0.6f, apron + 10f), new Vector3(2.2f, 1.2f, 3.4f), new Color(0.85f, 0.65f, 0.1f), false, Surface.Paint);
                Box("Fuel Truck", new Vector3(x - 14f, 1.4f, apron + 4f), new Vector3(2.6f, 2.8f, 8f), Color.white, false, Surface.Paint);
            }
            // glass terminal: mullions down the street face and the airside face
            for (float x = -146f; x <= 346f; x += 6f)
                foreach (float z in new[] { -1470.9f, -1517.1f })
                    Box("Mullion", new Vector3(x, 7f, z), new Vector3(0.25f, 14f, 0.3f), new Color(0.82f, 0.84f, 0.86f), false, Surface.Paint);
            Box("Terminal Roof Band", new Vector3(100f, 14.3f, -1494f), new Vector3(504f, 0.8f, 50f), new Color(0.86f, 0.86f, 0.84f), false, Surface.Concrete);
            // runway edges, taxiway centre line, a tower mast
            foreach (float z in new[] { -1618.5f, -1661.5f })
                Box("Runway Edge", new Vector3(150f, 0.045f, z), new Vector3(1030f, 0.01f, 0.7f), Color.white, false);
            Box("Taxiway Line", new Vector3(150f, 0.04f, -1592f), new Vector3(990f, 0.01f, 0.35f), new Color(0.95f, 0.78f, 0.1f), false);
            for (float x = -320f; x < 620f; x += 120f)
                Box("Holding Mark", new Vector3(x, 0.04f, -1604f), new Vector3(8f, 0.01f, 0.5f), new Color(0.95f, 0.78f, 0.1f), false);
            Cyl("Tower Mast", new Vector3(480f, 42f, -1500f), new Vector3(0.3f, 3.5f, 0.3f), MetalC, false, Surface.Paint);
            Chain(new Vector3(-400f, 0f, -1612f), new Vector3(690f, 0f, -1612f));
        }

        static void Plane(Vector3 at)
        {
            Color white = new Color(0.94f, 0.94f, 0.94f), stripe = new Color(0.12f, 0.3f, 0.62f);
            GameObject body = Cyl("Fuselage", at + Vector3.up * 4f, new Vector3(4f, 19f, 4f), white, true);
            body.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            Prims.Make(PrimitiveType.Sphere, "Nose", R, at + new Vector3(0f, 4f, 19f), new Vector3(4f, 4f, 5f), white, false, Surface.Paint);
            Box("Window Line", at + new Vector3(0f, 4.6f, 0f), new Vector3(4.05f, 0.4f, 32f), stripe, false, Surface.Paint);
            Box("Wing", at + new Vector3(0f, 2.8f, 1f), new Vector3(34f, 0.4f, 6f), white, false, Surface.Paint);
            Box("Tail Fin", at + new Vector3(0f, 8.5f, -17f), new Vector3(0.4f, 7f, 5f), stripe, false, Surface.Paint);
            Box("Tail Plane", at + new Vector3(0f, 5f, -17.5f), new Vector3(12f, 0.3f, 3.5f), white, false, Surface.Paint);
            foreach (int s in new[] { -1, 1 })
            {
                GameObject eng = Cyl("Engine", at + new Vector3(s * 7f, 1.9f, 2.5f), new Vector3(2f, 1.8f, 2f), new Color(0.7f, 0.7f, 0.72f));
                eng.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            }
            Box("Gear", at + new Vector3(0f, 1f, 0f), new Vector3(3f, 2f, 1f), new Color(0.2f, 0.2f, 0.2f), false);
        }

        static void Countryside(StreetGrid g)
        {
            for (int bx = 0; bx < g.BlocksX; bx++)
                for (int bz = 0; bz < g.BlocksZ; bz++)
                {
                    Rect r = g.BlockRect(bx, bz);
                    int hash = H(bx, bz, 1515);
                    Rect inner = Inset(r, 6f);
                    int strips = 3 + hash % 3;
                    float sw = inner.width / strips;
                    for (int s = 0; s < strips; s++)
                    {
                        Rect f = Rect.MinMaxRect(inner.xMin + s * sw + 2f, inner.yMin + 2f, inner.xMin + (s + 1) * sw - 2f, inner.yMax - 2f);
                        if (s == 0) f.yMin += 70f;
                        if (bz == 0 && (bx == 1 || bx == 3) && s == strips - 1) f.yMin += 30f;
                        Field(f, Crops[(hash + s * 7) % Crops.Length]);
                    }
                    Farmstead(new Vector3(inner.xMin + Mathf.Max(sw * 0.5f, 30f), 0f, inner.yMin + 34f), hash);
                    WoodFence(new Vector3(inner.xMin, 0f, inner.yMin - 2f), new Vector3(inner.xMax, 0f, inner.yMin - 2f));
                    if (bx == 1 && bz == 0)
                        Shell(District.Countryside, "Feed", new Vector3(inner.xMax - 14f, 0f, inner.yMin + 10f), Vector3.back, 22f, 16f, 6f, new Color(0.62f, 0.30f, 0.24f), hash);
                    if (bx == 3 && bz == 0)
                        Station(District.Countryside, new Vector3(inner.xMax - 16f, 0f, inner.yMin + 11f), Vector3.back, 26f, new Vector3(inner.xMax - 16f, 0f, r.yMin - 3f));
                    for (int t = 0; t < 6; t++)
                        Foliage.CreateTree(R, new Vector3(inner.xMax - 3f, 0f, F(inner.yMin + 40f, inner.yMax)), s_rng, 1.2f);
                }
            // scrub west of the highway
            for (int i = 0; i < 140; i++)
            {
                Vector3 p = new Vector3(F(-1830f, -1520f), 0f, F(-1480f, 1860f));
                if (I(3) == 0) Foliage.CreateTree(R, p, s_rng, F(0.8f, 1.3f)); else Foliage.CreateBush(R, p, s_rng);
            }
        }

        static void Field(Rect f, Color crop)
        {
            if (f.width < 6f || f.height < 6f) return;
            bool plowed = crop.g < 0.5f;
            Box("Field", new Vector3(f.center.x, 0.01f, f.center.y), new Vector3(f.width, 0.02f, f.height), crop, false, plowed ? Surface.Sand : Surface.Grass, f.width / 5f, f.height / 5f);
            Color row = new Color(Mathf.Round(crop.r * 0.78f * 20f) / 20f, Mathf.Round(crop.g * 0.78f * 20f) / 20f, Mathf.Round(crop.b * 0.78f * 20f) / 20f);
            for (float x = f.xMin + 1.5f; x < f.xMax - 1f; x += 3f)
                Box("Crop Row", new Vector3(x, 0.08f, f.center.y), new Vector3(0.9f, 0.14f, f.height - 2f), row, false, plowed ? Surface.Sand : Surface.Grass, 1f, f.height / 5f);
            if (crop.r > 0.8f)
                for (int b = 0; b < 8; b++)
                {
                    GameObject bale = Cyl("Hay Bale", new Vector3(F(f.xMin + 3f, f.xMax - 3f), 0.75f, F(f.yMin + 3f, f.yMax - 3f)), new Vector3(1.5f, 0.6f, 1.5f), new Color(0.82f, 0.70f, 0.40f), true, Surface.Grass);
                    bale.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                }
        }

        static void Farmstead(Vector3 c, int hash)
        {
            Building(District.Countryside, c + new Vector3(-12f, 0f, 0f), 14f, 22f, 8f, new Color(0.56f, 0.18f, 0.14f), Surface.Paint, null, hash, false);
            GameObject roof = MeshBuilder.Part("Barn Roof", R, Roof(22f, 14f, 4.5f), Prims.Mat(new Color(0.30f, 0.30f, 0.32f), Surface.RoofTile), c + new Vector3(-12f, 8f, 0f));
            roof.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            Box("Barn Door", c + new Vector3(-12f, 2.5f, -11.05f), new Vector3(5f, 5f, 0.1f), new Color(0.9f, 0.88f, 0.84f), false, Surface.Paint);
            Cyl("Silo", c + new Vector3(2f, 9f, 6f), new Vector3(5f, 9f, 5f), new Color(0.78f, 0.78f, 0.76f), true, Surface.Paint);
            Prims.Make(PrimitiveType.Sphere, "Silo Cap", R, c + new Vector3(2f, 18f, 6f), new Vector3(5f, 2.5f, 5f), new Color(0.62f, 0.62f, 0.64f), false, Surface.Paint);
            House(District.Countryside, c + new Vector3(16f, 0f, -4f), 11f, 9f, 6.2f, -1f, 9 + hash % 9, hash, true);
            for (int t = 0; t < 4; t++)
                Foliage.CreateTree(R, c + new Vector3(F(8f, 26f), 0f, F(6f, 14f)), s_rng, 1.1f);
        }

        /// <summary>Downtown's precinct, on the waterfront by the east bridge.</summary>
        static void DowntownStation()
        {
            float x = CityBuilder.CitySize * 0.5f + 34f;
            Box("Precinct Lot", new Vector3(x, -0.02f, -90f), new Vector3(56f, 0.06f, 50f), AsphaltC, true, Surface.Asphalt, 11f, 10f);
            Station(District.Downtown, new Vector3(x + 10f, 0.01f, -90f), Vector3.left, 30f, new Vector3(CityBuilder.RoadCentre(CityBuilder.Blocks), 0f, -90f));
        }

        static void ParkedCars(CityBuilder builder)
        {
            // a few parked in every district (out in the country they come up as pickups and trucks too)
            foreach (StreetGrid g in RoadNet.Grids)
            {
                if (!g.HasBlocks || g == RoadNet.Core) continue;
                // parked along the kerbs, both sides, clear of the travel lanes (1.8 m off the centre line); out on
                // the narrow farm roads only a few, as before
                int count = g.farm ? 4 : Mathf.Min(30, g.BlocksX * g.BlocksZ);
                for (int n = 0; n < count; n++)
                {
                    int i = I(g.Nx), j = I(g.Nz - 1);
                    float z = Mathf.Lerp(g.zs[j], g.zs[j + 1], F(0.3f, 0.7f));
                    bool east = g.farm || I(2) == 0;
                    var at = new Vector3(g.xs[i] + (east ? 1f : -1f) * (g.road * 0.5f - 1.6f), 0.1f, z);
                    builder.CarSpawns.Add(new CityBuilder.SpawnPoint { position = at, rotation = east ? Quaternion.identity : Quaternion.Euler(0f, 180f, 0f) });
                }
            }
        }

        static readonly int s_st = Shader.PropertyToID("_MainTex_ST");

        /// <summary>
        /// Merges the fixed parts under root into one mesh per material per square (texture repeats baked into
        /// the UVs), keeping every collider where it was. Signs, lamp bulbs, light pools and neon stay separate.
        /// A merged square stops drawing once it is tiny on screen (far into the haze).
        /// </summary>
        // Merge destroys every fixed part's renderer and keeps its collider, so "what surface is under this ray" can no longer be read
        // off the collider's own renderer (night visibility found no asphalt or open ground anywhere because of that). The merged
        // part's material is remembered per collider here.
        static readonly Dictionary<Collider, Material> s_colliderMaterial = new Dictionary<Collider, Material>();

        public static IEnumerable<KeyValuePair<Collider, Material>> MergedParts => s_colliderMaterial;

        /// <summary>The material a collider's part was drawn with: its own renderer if it still has one, else the one it had before Merge.</summary>
        public static bool MaterialOfCollider(Collider c, out Material mat)
        {
            mat = null;
            if (c == null) return false;
            Renderer r = c.GetComponent<Renderer>() ?? c.GetComponentInParent<Renderer>();
            if (r != null && r.sharedMaterial != null) { mat = r.sharedMaterial; return true; }
            return s_colliderMaterial.TryGetValue(c, out mat) && mat != null;
        }

        public static void Merge(Transform root, float cell)
        {
            s_colliderMaterial.Clear();
            var groups = new Dictionary<(int, int, Material, ShadowCastingMode), List<CombineInstance>>();
            var baked = new Dictionary<(Mesh, Vector4), Mesh>();
            var block = new MaterialPropertyBlock();
            var unit = new Vector4(1f, 1f, 0f, 0f);
            foreach (MeshRenderer mr in root.GetComponentsInChildren<MeshRenderer>())
            {
                if (!mr.enabled || mr.sharedMaterials.Length != 1 || mr.sharedMaterial == null) continue;
                string n = mr.name;
                if (n.StartsWith("Sign ") || n.StartsWith("Lamp Pool") || n == "Bulb" || n.StartsWith("Neon") || n.StartsWith("Light")) continue;
                MeshFilter mf = mr.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable || mf.sharedMesh.subMeshCount != 1) continue;
                if (mr.GetComponentInParent<LODGroup>() != null) continue;
                Mesh mesh = mf.sharedMesh;
                if (mr.HasPropertyBlock())
                {
                    mr.GetPropertyBlock(block);
                    Vector4 st = block.GetVector(s_st);
                    if (st != Vector4.zero && st != unit)
                    {
                        if (!baked.TryGetValue((mesh, st), out Mesh b))
                        {
                            b = Object.Instantiate(mesh);
                            Vector2[] uv = b.uv;
                            for (int i = 0; i < uv.Length; i++) uv[i] = new Vector2(uv[i].x * st.x + st.z, uv[i].y * st.y + st.w);
                            b.uv = uv;
                            baked[(mesh, st)] = b;
                        }
                        mesh = b;
                    }
                }
                Vector3 c = mr.bounds.center;
                var key = (Mathf.FloorToInt(c.x / cell), Mathf.FloorToInt(c.z / cell), mr.sharedMaterial, mr.shadowCastingMode);
                if (!groups.TryGetValue(key, out var list)) groups[key] = list = new List<CombineInstance>();
                if (mr.TryGetComponent(out Collider own)) s_colliderMaterial[own] = mr.sharedMaterial;
                list.Add(new CombineInstance { mesh = mesh, transform = mf.transform.localToWorldMatrix });
                Object.Destroy(mr);
                Object.Destroy(mf);
                MergedFrom++;
            }
            foreach (var kv in groups)
            {
                var list = kv.Value;
                for (int start = 0; start < list.Count; start += 4000)
                {
                    var part = list.GetRange(start, Mathf.Min(4000, list.Count - start));
                    var mesh = new Mesh { name = "Merged " + kv.Key.Item3.name, indexFormat = IndexFormat.UInt32 };
                    mesh.CombineMeshes(part.ToArray(), true, true);
                    var go = new GameObject($"Merged {kv.Key.Item1},{kv.Key.Item2} {kv.Key.Item3.name}");
                    go.transform.SetParent(root, false);
                    go.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var r = go.AddComponent<MeshRenderer>();
                    r.sharedMaterial = kv.Key.Item3;
                    r.shadowCastingMode = kv.Key.Item4;
                    var lod = go.AddComponent<LODGroup>();
                    lod.SetLODs(new[] { new LOD(0.015f, new Renderer[] { r }) });
                    lod.RecalculateBounds();
                    MergedInto++;
                }
            }
        }
    }
}
