using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace PalmCity
{
    /// <summary>The whole map: its size, every district, roads, bridges, brands, spawns, frame rate, and full
    /// streets (people, traffic, police) in every district, plus the beach and the sea.</summary>
    public partial class SmokeTest
    {
        static readonly District[] AllDistricts = (District[])System.Enum.GetValues(typeof(District));

        /// <summary>A pavement spot in a district (on a block corner's walking line), and a street-level view from it.</summary>
        static Vector3 PavementIn(StreetGrid g, int bx, int bz)
        {
            bx = Mathf.Clamp(bx, 0, g.BlocksX - 1); bz = Mathf.Clamp(bz, 0, g.BlocksZ - 1);
            Rect r = g.BlockRect(bx, bz);
            return new Vector3(r.xMin + g.walkInset, g.curb + 0.1f, r.center.y);
        }

        static Vector3 DistrictSpot(District d)
        {
            if (d == District.Downtown) return Traffic.Node(3, 3) + new Vector3(10f, 0.3f, 10f);
            StreetGrid g = RoadNet.For(d);
            return PavementIn(g, g.BlocksX / 2, g.BlocksZ / 2);
        }

        static Vector3 Nearest(System.Collections.Generic.List<Vector3> spots, Vector3 to)
        {
            Vector3 best = Vector3.zero;
            float bd = float.MaxValue;
            foreach (Vector3 p in spots)
            {
                float d = (new Vector3(p.x, 0f, p.z) - to).sqrMagnitude;
                if (d < bd) { bd = d; best = p; }
            }
            return best;
        }

        /// <summary>The start of a hood alley (a two-row house block), for a look down it.</summary>
        static Vector3 AlleySpot()
        {
            StreetGrid g = RoadNet.For(District.Hood);
            foreach (Vector3 a in WorldBuilder.Alleys)
                if (a.x > g.Bounds.xMin + 100f) return a;
            return DistrictSpot(District.Hood);
        }

        static bool Ignorable(Collider c) => c.isTrigger || c is CharacterController || c.GetComponentInParent<Car>() != null
            || c.GetComponentInParent<TrafficCar>() != null || c.GetComponentInParent<Pedestrian>() != null;

        static bool Blocked(Vector3 feet, out string what)
        {
            what = "";
            foreach (Collider c in Physics.OverlapBox(feet + Vector3.up * 1.05f, new Vector3(0.3f, 0.7f, 0.3f)))
                if (!Ignorable(c)) { what = c.name; return true; }
            return false;
        }

        IEnumerator WorldChecks(Game game, PlayerController player)
        {
            if (!Sec("world.build")) goto skip_world_build;
            // ---- size and layout
            float minX = 0f, maxX = 0f, minZ = 0f, maxZ = 0f;
            foreach (Rect r in WorldMap.Land) { minX = Mathf.Min(minX, r.xMin); maxX = Mathf.Max(maxX, r.xMax); minZ = Mathf.Min(minZ, r.yMin); maxZ = Mathf.Max(maxZ, r.yMax); }
            float landW = maxX - minX, landD = maxZ - minZ;
            Debug.Log($"SMOKE INFO: map {WorldMap.Half * 2f:F0} m square with water, land spans {landW:F0} x {landD:F0} m");
            Check("the map is Vice City sized (3.5-4 km across with water)", WorldMap.Half * 2f >= 3500f && WorldMap.Half * 2f <= 4000f && landW > 2500f && landD > 3400f,
                $"square {WorldMap.Half * 2f:F0} m, land {landW:F0} x {landD:F0} m");
            string counts = "";
            bool all = true;
            foreach (District d in AllDistricts)
            {
                int n = d == District.Downtown ? -1 : WorldMap.Buildings[d];
                bool streets = d == District.Downtown ? RoadNet.Core != null : RoadNet.For(d) != null;
                bool area = WorldMap.Districts.Exists(a => a.district == d);
                bool ok = area && streets && (d == District.Downtown || n >= (d == District.Airport ? 5 : 12));
                all &= ok;
                counts += $" {d}={n}{(streets ? "" : " no streets")}";
            }
            Check("every district is built, with its own streets", all, counts);

            int total;
            int reachedRoads = WorldMap.Reachable(game.City.PlayerSpawn, out total, out string missed);
            Check("every road joins up (all reachable from the spawn)", total > 100 && reachedRoads == total, $"{reachedRoads} of {total} {missed}");
            int highways = RoadNet.Grids.FindAll(g => g.highway).Count;
            Check("bridges join the islands and a highway loop runs round", WorldMap.Bridges >= 6 && highways >= 8, $"bridges={WorldMap.Bridges} highway roads={highways}");
            Check("crossings at the corners for people", WorldMap.Crossings >= 100, $"crossings={WorldMap.Crossings}");

            // ---- the skyline: tall downtown towers
            float tallest = 0f;
            for (float x = -150f; x <= 150f; x += 5f)
                for (float z = -150f; z <= 150f; z += 5f)
                    if (Physics.Raycast(new Vector3(x, 500f, z), Vector3.down, out RaycastHit hit, 600f, ~0, QueryTriggerInteraction.Ignore))
                        tallest = Mathf.Max(tallest, hit.point.y);
            Check("downtown has a real skyline (towers over 120 m)", tallest >= 120f, $"tallest={tallest:F0} m");
            Check("far mountains ring the whole map", Scenery.Hills != null && Scenery.Hills.GetComponent<MeshFilter>().sharedMesh.bounds.extents.x > 2500f,
                $"extent={(Scenery.Hills != null ? Scenery.Hills.GetComponent<MeshFilter>().sharedMesh.bounds.extents.x : 0f):F0}");
            Check("the districts are merged into few draw batches", WorldBuilder.MergedFrom > 5000 && WorldBuilder.MergedInto < WorldBuilder.MergedFrom / 10,
                $"{WorldBuilder.MergedFrom} parts into {WorldBuilder.MergedInto} meshes");

            Check("the outer districts carry street furniture, power lines and back-lot mess", WorldBuilder.ClutterPlaced >= 1500,
                $"pieces={WorldBuilder.ClutterPlaced}");
            Check("the hood, docks and alleys carry ground wear (cracks, oil, litter, puddles)", WorldBuilder.GrimePlaced >= 1200, $"decals={WorldBuilder.GrimePlaced}");
            Check("hood and dock pavements, gutters and alleys have a grubby base between the decals (SA-style, not clean)",
                WorldBuilder.DirtShaderOk && WorldBuilder.DirtBlocks >= 100 && WorldBuilder.DirtStrips >= WorldBuilder.DirtBlocks * 12,
                $"shader ok={WorldBuilder.DirtShaderOk} blocks={WorldBuilder.DirtBlocks} strips={WorldBuilder.DirtStrips}");
            Check("downtown's high-rise core is two blocks deep with a varied skyline, plazas and car parks (SA Los Santos downtown)",
                CityBuilder.Blocks >= 9 && CityBuilder.CoreTowers >= 40 && CityBuilder.TallTowers >= 10 && CityBuilder.TallestTower >= 150f
                && CityBuilder.Plazas >= 2 && CityBuilder.Garages >= 2 && CityBuilder.GarageCars >= CityBuilder.Garages * 8,
                $"blocks={CityBuilder.Blocks} towers={CityBuilder.CoreTowers} over100m={CityBuilder.TallTowers} tallest={CityBuilder.TallestTower:F0}m plazas={CityBuilder.Plazas} garages={CityBuilder.Garages} parked in garages={CityBuilder.GarageCars}");
            Check("the skyline is a compact Los Santos cluster: chunky towers, a few wide landmarks, nothing over 260 m, no needles",
                CityBuilder.Landmarks >= 2 && CityBuilder.TallestTower <= 260f && CityBuilder.SlimTowers == 0
                && CityBuilder.ConcreteTowers >= CityBuilder.CoreTowers / 4,
                $"landmarks={CityBuilder.Landmarks} tallest={CityBuilder.TallestTower:F0}m slim(h/w>7 or top>7.5)={CityBuilder.SlimTowers} "
                + $"concrete={CityBuilder.ConcreteTowers}/{CityBuilder.CoreTowers}");
            Check("downtown silhouettes vary: wedding-cake, diamond-top and octagonal towers among the setbacks",
                CityBuilder.TowerFormsUsed.Count >= 3, "forms=" + string.Join(",", CityBuilder.TowerFormsUsed));
            Check("downtown tower faces have depth: floor-group ledges or spandrel bands on every tall tower, and window reveals in parallax",
                CityBuilder.TowerBands >= CityBuilder.CoreTowers * 2 && Prims.ParallaxMaterials >= 1,
                $"bands={CityBuilder.TowerBands} towers={CityBuilder.CoreTowers} parallax materials={Prims.ParallaxMaterials}");
            Check("downtown and midtown streets have modelled shopfronts (glass, a lit stocked interior, painted parody signs)",
                StorefrontKit.Loaded >= 2 && StorefrontKit.Placed >= 40, $"models={StorefrontKit.Loaded} placed={StorefrontKit.Placed}");
            {
                Texture2D road = Resources.Load<Texture2D>("Textures/Road"), conc = Resources.Load<Texture2D>("Textures/Concrete"), asph = Resources.Load<Texture2D>("Textures/Asphalt");
                Check("roads, pavements and lots use 2K photo-scanned textures (gritty up close, not smeared)",
                    road != null && conc != null && asph != null && road.width >= 2048 && conc.width >= 2048 && asph.width >= 2048,
                    $"road={(road != null ? road.width : 0)} concrete={(conc != null ? conc.width : 0)} asphalt={(asph != null ? asph.width : 0)}");
            }
            Check("shop pavements are lived in (menu boards, chairs and coolers, fruit crates, food carts, bikes, delivery crates, roadworks)",
                UrbanLife.Props >= 250 && UrbanLife.Kinds.Count >= 6, $"props={UrbanLife.Props} kinds={UrbanLife.Kinds.Count} ({string.Join(", ", UrbanLife.Kinds)})");
            Check("hood and dock buildings are weathered: dirty bases, rain streaks and stained patches on every face",
                WorldBuilder.StreakShaderOk && WorldBuilder.WallsGrimed >= 200 && WorldBuilder.WallGrimeQuads == WorldBuilder.WallsGrimed * 8,
                $"shader ok={WorldBuilder.StreakShaderOk} buildings={WorldBuilder.WallsGrimed} quads={WorldBuilder.WallGrimeQuads}");
            // parked cars sit mid-block: none on a crossing or in a junction (14 m from any junction centre along the kerb)
            {
                int parked = 0, badPark = 0;
                string badAt = "";
                for (int i = 1; i < game.City.CarSpawns.Count; i++)
                {
                    Vector3 p = game.City.CarSpawns[i].position;
                    foreach (StreetGrid g in RoadNet.Grids)
                    {
                        if (g == RoadNet.Core || !g.HasBlocks || !g.Bounds.Contains(new Vector2(p.x, p.z))) continue;
                        parked++;
                        float near = 1e9f;
                        foreach (float x in g.xs) foreach (float z in g.zs) near = Mathf.Min(near, new Vector2(p.x - x, p.z - z).magnitude);
                        if (near < 14f) { badPark++; if (badPark <= 4) badAt += $" [{g.name} {p:F0} {near:F0}m]"; }
                        break;
                    }
                }
                Check("parked cars stay off crossings and junctions", parked >= 60 && badPark == 0, $"parked={parked} too close={badPark}{badAt}");
            }
            Check("suburban yards are planted like GTA V: leafy hedges, shrubs along every house front, back-yard trees, lawns with grass blades",
                WorldBuilder.YardPlants >= 600 && WorldBuilder.LawnAreas >= 80, $"plants={WorldBuilder.YardPlants} lawns={WorldBuilder.LawnAreas}");
            Check("streets are lined with parked cars from the roster, with the odd kerbside repair",
                WorldBuilder.KerbCars >= 250 && WorldBuilder.RepairScenes >= 8, $"kerbCars={WorldBuilder.KerbCars} repairs={WorldBuilder.RepairScenes}");
            Check("roads are worn: patched asphalt and tar-sealed cracks on streets and highways", WorldBuilder.RoadPatches >= 800, "patches=" + WorldBuilder.RoadPatches);
            Check("greenery frames the streets: tree and palm rows on the avenues, tree belts round the districts",
                WorldBuilder.AvenueTrees >= 600 && WorldBuilder.TreeLineTrees >= 250 && WorldBuilder.BeltGrass >= 100 && WorldBuilder.BeltShrubs >= 100,
                $"avenue={WorldBuilder.AvenueTrees} treeLines={WorldBuilder.TreeLineTrees} undergrowth grass={WorldBuilder.BeltGrass} shrubs={WorldBuilder.BeltShrubs}");
            Check("the hood and docks carry graffiti, alleys and yard junk; suburbs mailboxes", WorldBuilder.GraffitiPlaced >= 150 && WorldBuilder.JunkPlaced >= 150,
                $"tags={WorldBuilder.GraffitiPlaced} junk={WorldBuilder.JunkPlaced}");

            // ---- brands: parody chains as shells, signs on the facade, never floating
            string[] needed = { "Food", "Burger", "Pizza", "Gym", "Barber", "Clothes", "Guns", "Spray", "Safehouse", "Police" };
            string missing = "";
            foreach (string b in needed) if (!WorldMap.Brands.Contains(b)) missing += " " + b;
            Check("the chains are in the districts (chicken, burger, pizza, gym, barber, clothes, guns, spray, safehouses, police)", missing == "", "missing:" + missing);
            int signs = 0, floating = 0;
            string floatName = "";
            foreach (Renderer r in WorldBuilder.Root.GetComponentsInChildren<Renderer>())
            {
                if (!r.name.StartsWith("Sign ") || r.name.StartsWith("Sign Board") || r.name.StartsWith("Sign Backing")) continue;
                signs++;
                Vector3 back = r.transform.forward;   // a sign picture looks out along -forward
                if (!Physics.Raycast(r.transform.position - back * 0.05f, back, 1.2f, ~0, QueryTriggerInteraction.Ignore))
                {
                    floating++;
                    if (floating <= 6) floatName += $" {r.name}@{r.transform.position}";
                }
            }
            Check("every district sign is on a wall, none floating", signs >= 40 && floating == 0, $"signs={signs} floating={floating}{floatName}");
            string stationsIn = "";
            bool stations = true;
            foreach (District d in AllDistricts)
            {
                bool has = WorldMap.StationDistricts.Contains(d);
                stations &= has;
                if (!has) stationsIn += " " + d;
            }
            Check("a police station in every district", stations, "missing:" + stationsIn);

            // ---- nobody spawns inside anything
            var spawns = new List<(string, Vector3)> { ("player", game.City.PlayerSpawn) };
            for (int i = 0; i < game.City.CarSpawns.Count; i++) spawns.Add(("car " + i, game.City.CarSpawns[i].position));
            foreach (Vector3 s in WorldMap.Safehouses) spawns.Add(("safehouse", s));
            foreach (Vector3 s in WorldMap.Stations) spawns.Add(("station", s));
            int inside = 0;
            string insideWhat = "";
            foreach (var (name, at) in spawns)
                if (Blocked(at, out string what)) { inside++; if (inside <= 4) insideWhat += $" [{name} {at} in {what}]"; }
            Check("no spawn point is inside a wall or a prop", inside == 0, $"{spawns.Count} spawns, {inside} blocked{insideWhat}");

            skip_world_build: ;
            // ---- frame rate at three viewpoints: a downtown street, over downtown, a district street
            Pedestrians people = game.People;
            Traffic roads = game.Roads;
            Wanted police = game.Heat;
            PlayerState me = game.Me;
            if (!Sec("world.perf")) goto skip_world_perf;
            if (game.Beach != null) { game.Beach.Clear(); game.Beach.frozen = true; }
            people.target = -1; roads.target = -1; people.frozen = false; roads.frozen = false;
            Density.TestStep = Density.DefaultStep;
            if (game.Clock != null) game.Clock.SetHour(12f);
            CameraRig rig = game.Rig;
            Camera cam = Camera.main;
            var views = new (string name, Vector3 stand, Vector3 eye, Vector3 at)[]
            {
                ("downtown street", new Vector3(-189f, CityBuilder.CurbHeight + 0.1f, -150f), Vector3.zero, Vector3.zero),
                ("in the air over downtown", new Vector3(-189f, CityBuilder.CurbHeight + 0.1f, -150f), new Vector3(-260f, 260f, -420f), new Vector3(0f, 40f, 0f)),
                ("a hood street", DistrictSpot(District.Hood), Vector3.zero, Vector3.zero),
            };
            foreach (var v in views)
            {
                player.Teleport(v.stand, Quaternion.LookRotation(Vector3.forward));
                bool air = v.eye != Vector3.zero;
                if (air && rig != null) { rig.enabled = false; cam.transform.SetPositionAndRotation(v.eye, Quaternion.LookRotation(v.at - v.eye)); }
                people.Clear(); roads.Clear();
                yield return null;
                yield return StartCoroutine(FillStreets(people, roads, 18f));
                float fps = 0f, worst = 0f;
                yield return StartCoroutine(MeasureFps(3f, (f, w) => { fps = f; worst = w; }));
                Debug.Log($"SMOKE INFO: frames per second {v.name}={fps:F0} worst frame={worst:F0} ({people.All.Count} people, {roads.Cars.Count} cars)");
                Check($"frame rate holds {v.name}", fps >= FpsFloor, $"fps={fps:F0} floor={FpsFloor}");
                if (air && rig != null) rig.enabled = true;
            }

            skip_world_perf: ;
            if (!Sec("world.streets")) goto skip_world_streets;
            // ---- full streets in every district at noon on Busy, and the police reach you at three stars
            int money = me.Money, busts = me.TimesBusted;
            foreach (District d in AllDistricts)
            {
                police.DismissAll();
                me.ClearWanted();
                Vector3 spot = DistrictSpot(d);
                player.Teleport(spot, Quaternion.LookRotation(Vector3.forward));
                people.Clear(); roads.Clear();
                yield return null;
                yield return StartCoroutine(FillStreets(people, roads, 30f));
                int wantP = Density.PeopleNear(spot), wantC = Density.CarsNear(spot);
                // the ring keeps recycling people who walk out of it, so the count breathes by a few: give it a moment
                // to be back at the level (the level itself is not lowered)
                for (float t = 0f; t < 6f && (people.All.Count < wantP - 2 || roads.Cars.Count < wantC - 2); t += Time.deltaTime)
                    yield return null;
                int haveP = people.All.Count, haveC = roads.Cars.Count;
                int inGrid = 0;
                foreach (Pedestrian p in people.All) if (p.Grid != null && p.Grid.district == d) inGrid++;
                string extra = "";
                bool ok = wantP > 0 && wantC > 0 && haveP >= wantP - 2 && haveC >= wantC - 2 && inGrid >= haveP * 0.8f;
                if (d == District.Hood) { int gang = people.GangCount(); ok &= gang >= 3; extra = $" gang={gang}"; }
                if (d == District.Countryside)
                {
                    // farm roads run mostly trucks (75% of spawns); highway cars passing the fields do not count
                    int trucks = 0, onFarm = 0;
                    foreach (TrafficCar c in roads.Cars)
                        if (c != null && c.Grid != null && c.Grid.farm) { onFarm++; if (c.type == CarType.Truck) trucks++; }
                    ok &= onFarm >= 3 && trucks >= onFarm * 0.4f;
                    extra = $" farm trucks={trucks} of {onFarm} on farm roads";
                }
                Check($"{d}: the streets fill to the district's level at noon on Busy", ok,
                    $"people {haveP}/{wantP} (in district {inGrid}) cars {haveC}/{wantC}{extra}");
                Snapshot("world_streets_" + d.ToString().ToLower(), spot + new Vector3(-8f, 6f, -16f), spot + new Vector3(6f, 1f, 30f));

                // three stars: police cars come after the player standing here
                police.spawning = true;
                me.SetStars(3);
                float closest = 999f;
                bool reached = false;
                int bustedBefore = me.TimesBusted;
                for (float t = 0f; t < 45f && !reached; t += Time.deltaTime)
                {
                    // this check is about the police getting to you, not surviving them: if their fire (or a passing
                    // car) took the player down, a hospital respawn downtown would move the target off the district
                    player.health = Mathf.Max(player.health, 60f);
                    foreach (PoliceCar cop in police.Cops)
                        if (cop != null && cop.Target == me) closest = Mathf.Min(closest, Vector3.Distance(cop.transform.position, me.Position));
                    reached = closest < 25f || me.TimesBusted > bustedBefore;
                    yield return null;
                }
                string copsAt = "";
                if (!reached)
                    foreach (PoliceCar cop in police.Cops)
                        if (cop != null) copsAt += $" [{(cop.Grid != null ? cop.Grid.name : "-")} {cop.transform.position:F0} {Vector3.Distance(cop.transform.position, me.Position):F0}m]";
                Check($"{d}: police reach the player at three stars", reached, $"closest={closest:F0} m busted={me.TimesBusted > bustedBefore}{copsAt}");
                police.DismissAll();
                me.ClearWanted();
                me.Restore(money, 0, 0f, busts);
            }

            skip_world_streets: ;
            if (!Sec("world.beach")) goto skip_world_beach;
            // ---- the beach and the sea
            yield return StartCoroutine(BeachChecks(game, player));

            skip_world_beach: ;
            if (!Sec("world.shots")) goto skip_world_shots;
            // ---- pictures: a map from straight above, the skyline, a shot per district
            people.Clear(); roads.Clear();
            Density.TestStep = -1;
            people.frozen = true; roads.frozen = true;
            people.target = 22; roads.target = 16;
            float oldBias = QualitySettings.lodBias;
            bool oldFog = RenderSettings.fog;
            QualitySettings.lodBias = 40f;
            RenderSettings.fog = false;
            GameObject clouds = GameObject.Find("Clouds");
            if (clouds != null) clouds.SetActive(false);
            yield return null;
            Snapshot("world_map", new Vector3(0f, 3200f, -1f), Vector3.zero);
            if (clouds != null) clouds.SetActive(true);
            RenderSettings.fog = oldFog;
            QualitySettings.lodBias = oldBias;
            Snapshot("world_skyline", new Vector3(790f, 4f, 260f), new Vector3(0f, 70f, -20f));
            Snapshot("world_skyline_air", new Vector3(-700f, 140f, -900f), new Vector3(0f, 60f, 0f));
            Snapshot("world_district_strip", new Vector3(612f, 2.2f, -420f), new Vector3(560f, 10f, -300f));
            Snapshot("world_district_beach", new Vector3(722f, 3f, -60f), new Vector3(860f, -1f, 40f));
            Snapshot("world_district_hood", DistrictSpot(District.Hood) + new Vector3(-4f, 3f, -14f), DistrictSpot(District.Hood) + new Vector3(10f, 2f, 30f));
            Snapshot("world_district_suburbs", DistrictSpot(District.Suburbs) + new Vector3(-6f, 4f, -14f), DistrictSpot(District.Suburbs) + new Vector3(20f, 1f, 30f));
            Snapshot("world_district_docks", new Vector3(-700f, 25f, -1180f), new Vector3(-540f, 10f, -1000f));
            Snapshot("world_district_airport", new Vector3(-200f, 30f, -1420f), new Vector3(150f, 5f, -1580f));
            Snapshot("world_district_countryside", new Vector3(-900f, 12f, 1430f), new Vector3(-700f, 4f, 1650f));
            // close, street-level views so the detail reads (kerb furniture, porches, rooftops, parked cars)
            foreach (District d in new[] { District.Hood, District.Suburbs, District.Docks, District.Strip })
            {
                StreetGrid g = RoadNet.For(d);
                Rect r = g.BlockRect(Mathf.Min(1, g.BlocksX - 1), g.BlocksZ / 2);
                Vector3 from = new Vector3(r.xMin - 3.5f, g.curb + 1.7f, r.yMin + 4f);
                Snapshot("world_close_" + d.ToString().ToLower(), from, new Vector3(r.center.x, g.curb + 3.5f, r.center.y + 4f));
            }
            // a parked car at the kerb in each outer district, framed from the road with the buildings behind
            foreach (District d in new[] { District.Hood, District.Suburbs, District.Docks, District.Strip })
            {
                StreetGrid g = RoadNet.For(d);
                Rect gb = g.Bounds;
                Car best = null;
                float bestD = 1e9f;
                Vector3 mid = new Vector3(gb.center.x, 0f, gb.center.y);
                foreach (Car c in Object.FindObjectsByType<Car>(FindObjectsSortMode.None))
                {
                    Vector3 p = c.transform.position;
                    if (!gb.Contains(new Vector2(p.x, p.z)) || c.GetComponentInChildren<PlayerController>() != null) continue;
                    // only cars still where they were parked (earlier tests drive some away and leave them anywhere)
                    bool home = false;
                    for (int i = 1; i < game.City.CarSpawns.Count && !home; i++)
                        home = (game.City.CarSpawns[i].position - p).sqrMagnitude < 2.5f * 2.5f;
                    if (!home) continue;
                    float dist = (new Vector3(p.x, 0f, p.z) - mid).sqrMagnitude;
                    if (dist < bestD) { bestD = dist; best = c; }
                }
                if (best == null) { Debug.Log($"SMOKE INFO: no parked car found in {d}"); continue; }
                Vector3 cp = best.transform.position;
                float line = g.xs[0];
                foreach (float x in g.xs) if (Mathf.Abs(x - cp.x) < Mathf.Abs(line - cp.x)) line = x;
                float side = Mathf.Sign(cp.x - line);
                // parked cars hide their bodies past 320 m from the game camera: stand on the kerb by this one first
                player.Teleport(new Vector3(cp.x + side * 4f, g.curb + 0.1f, cp.z - 6f), Quaternion.LookRotation(Vector3.forward));
                yield return new WaitForSeconds(0.8f);
                Snapshot("world_parked_" + d.ToString().ToLower(), new Vector3(line - side * 1.5f, g.curb + 1.8f, cp.z - 11f), new Vector3(cp.x + side * 7f, g.curb + 2f, cp.z + 8f));
            }
            {
                StreetGrid hg = RoadNet.For(District.Hood);
                Rect hr = hg.BlockRect(2, 3);
                player.Teleport(new Vector3(hr.xMin + 4f, hg.curb + 0.1f, hr.yMin + 3f), Quaternion.LookRotation(Vector3.right));
                yield return new WaitForSeconds(0.5f);
                Snapshot("world_grime_above", new Vector3(hr.xMin + 12f, hg.curb + 14f, hr.yMin - 2f), new Vector3(hr.xMin + 12.5f, hg.curb, hr.yMin + 3f));
                int near = 0;
                foreach (MeshFilter mf in WorldBuilder.Root.GetComponentsInChildren<MeshFilter>())
                    if (mf.name.StartsWith("Merged") && mf.GetComponent<Renderer>() != null && mf.GetComponent<Renderer>().sharedMaterial != null
                        && mf.GetComponent<Renderer>().sharedMaterial.name.StartsWith("Grime") && mf.GetComponent<Renderer>().bounds.Intersects(new Bounds(new Vector3(hr.center.x, 0f, hr.center.y), new Vector3(80f, 10f, 80f))))
                        near++;
                Debug.Log($"SMOKE INFO: grime meshes near the grime shot: {near}");
                // standing on the pavement by the kerb, looking along it: the ring, the kerb and the gutter fill the frame
                Snapshot("world_close_grime", new Vector3(hr.xMin + 2f, hg.curb + 1.7f, hr.yMin + 1.2f), new Vector3(hr.xMin + 22f, hg.curb, hr.yMin + 3.2f));
                Snapshot("world_close_grime_road", new Vector3(hr.xMin - 1f, hg.curb + 1.6f, hr.yMin - 4f), new Vector3(hr.xMin + 14f, hg.curb, hr.yMin + 1f));
                // up close on real cracks and weathered walls, picked from what the builder actually laid down nearest this block
                Vector3 hc = new Vector3(hr.center.x, 0f, hr.center.y);
                Vector3 crack = Nearest(WorldBuilder.CrackSpots, hc), wall = Nearest(WorldBuilder.GrimedWallSpots, hc);
                if (crack != Vector3.zero)
                    Snapshot("world_close_crack", crack + new Vector3(-1.6f, 1.6f, -1.6f), crack);
                if (wall != Vector3.zero)
                    Snapshot("world_wall_grime", wall + new Vector3(2f, 1.7f, -9f), wall + new Vector3(0f, 2.6f, 0f));
            }
            {
                // the suburbs: a row of house fronts from across the street, and the neighbourhood from up a slope
                StreetGrid sg = RoadNet.For(District.Suburbs);
                Rect sr = sg.BlockRect(1, sg.BlocksZ / 2);
                player.Teleport(new Vector3(sr.xMin + 20f, sg.curb + 0.1f, sr.yMin + 2f), Quaternion.LookRotation(Vector3.forward));
                yield return new WaitForSeconds(0.5f);
                Snapshot("world_suburbs_fronts", new Vector3(sr.xMin + 8f, sg.curb + 1.7f, sr.yMin - 9f), new Vector3(sr.xMin + 30f, sg.curb + 2.5f, sr.yMin + 12f));
                Snapshot("world_suburbs_far", new Vector3(sr.xMin - 40f, sg.curb + 16f, sr.yMin - 70f), new Vector3(sr.center.x + 20f, sg.curb, sr.center.y));
            }
            Snapshot("world_close_alley", AlleySpot() + new Vector3(0f, 1.7f, 0f), AlleySpot() + new Vector3(20f, 1.2f, 0f));
            Snapshot("world_close_boardwalk", new Vector3(703.5f, 1.8f, -120f), new Vector3(706f, 1.5f, -60f));
            Snapshot("world_close_airport", new Vector3(-70f, 2f, -1462f), new Vector3(60f, 9f, -1492f));
            Snapshot("world_close_apron", new Vector3(110f, 9f, -1580f), new Vector3(150f, 4f, -1530f));
            Snapshot("world_skyline_far", new Vector3(60f, 30f, -700f), new Vector3(0f, 80f, 0f));
            skip_world_shots: ;
            if (!Sec("world.sea")) goto skip_world_sea;
#if UNITY_EDITOR
            {
                // the open sea in the same view must not show a repeating stripe pattern (tiling or moire)
                float stripes = SeaStripeScore(new Vector3(60f, 30f, -700f), new Vector3(0f, 80f, 0f), out string seaWhy);
                Check("the sea seen from the bridge has no repeating stripes or moire", stripes >= 0f && stripes < 0.07f, seaWhy);
            }
#endif
            {
                // shallows and surf: the shore map is baked and the sea uses the shader that reads it
                Shader ws = Shader.Find("PalmCity/Water");
                Check("the sea has shallows and surf along every shore (shore map baked, water shader live)",
                    Sea.ShoreTex != null && Sea.ShoreTexels > 300 && ws != null && ws.isSupported, $"shoreTexels={Sea.ShoreTexels} shader={(ws != null && ws.isSupported)}");
                Snapshot("world_shore_surf", new Vector3(800f, 6f, -60f), new Vector3(880f, -2f, 20f));
                Snapshot("world_sea_mirror", new Vector3(700f, 4f, 300f), new Vector3(1400f, 10f, 300f));
            }
            skip_world_sea: ;
            if (!Sec("world.rain")) goto skip_world_rain;
            Snapshot("world_skyline_street", new Vector3(37f, 1.8f, -300f), new Vector3(37f, 60f, 0f));
            if (Weather.Instance != null && game.Roads != null)
            {
                // rain beading on cars: soak the city, look closely at a parked or passing car, then dry it again
                WeatherKind before = Weather.Instance.Current;
                Weather.Instance.Set(WeatherKind.Rain, true);
                yield return null; yield return null;
                TrafficCar near = null; float best = 1e9f;
                foreach (TrafficCar tc in game.Roads.Cars)
                    if (tc != null) { float dd = Vector3.Distance(tc.transform.position, player.transform.position); if (dd < best) { best = dd; near = tc; } }
                int beaded = 0;
                foreach (Material m in Prims.BeadMaterials) if (m != null && m.IsKeywordEnabled("_DETAIL_MULX2") && m.GetFloat("_DetailNormalMapScale") > 0.4f) beaded++;
                if (near != null)
                {
                    Transform ct = near.transform;
                    Snapshot("world_rain_car", ct.position + ct.right * 3.2f + ct.forward * 2.2f + Vector3.up * 2.1f, ct.position + Vector3.up * 0.8f);
                }
                Check("raindrops bead on car paint and glass in the rain, and dry off after", beaded >= 4 && Weather.Instance.BeadLevel > 0.4f,
                    $"beaded materials={beaded}/{Prims.BeadMaterials.Count} level={Weather.Instance.BeadLevel:F2}");
                Weather.Instance.Set(before, true);
                yield return null;
            }
            // runtime copies of ground and scenery materials must stay in SurfaceOf (and on the wet
            // list for sand / asphalt / concrete). WorldBuilder.Land and Scenery used to clone them
            // with new Material(...) and rain never darkened those copies.
            {
                int known = 0, unknown = 0;
                string sample = "";
                foreach (Renderer rnd in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                {
                    if (rnd == null || rnd.sharedMaterial == null) continue;
                    string gn = rnd.gameObject.name, mn = rnd.sharedMaterial.name;
                    bool ground = gn == "Ground" || gn.StartsWith("Ground ") || mn.StartsWith("Ground ")
                        || gn == "Shore" || gn == "Beach" || gn == "Beach Shelf" || gn == "Damp Sand"
                        || gn == "Distant Hills" || gn == "Plaza" || gn == "Sidewalk" || gn == "Field"
                        || gn == "Dirt Road" || gn == "Driveway" || gn == "Pavement" || gn == "Bridge Deck"
                        || mn == "Hills" || mn == "Far Hills" || mn == "Beach Sand" || mn == "Damp Sand";
                    if (!ground) continue;
                    if (Prims.SurfaceOf(rnd.sharedMaterial, out _)) known++;
                    else { unknown++; if (sample.Length < 240) sample += $"{gn}/{mn}; "; }
                }
                Check("every terrain and scenery ground material resolves to a known surface (runtime copies stay registered for rain)",
                    unknown == 0 && known >= 8,
                    $"known={known} unknown={unknown} {sample}");
            }
            skip_world_rain: ;
            if (!Sec("world.props")) goto skip_world_props;
            if (StorefrontKit.FrontCentres.Count > 0)
            {
                // the first shop front whose window is in clear view (a bus shelter, tree or bin in the way hides the glass, and
                // which props land there depends on what ran before, so the check must not depend on shop number 0)
                int pick = 0;
                for (int s = 0; s < Mathf.Min(24, StorefrontKit.FrontCentres.Count); s++)
                {
                    Vector3 sc = StorefrontKit.FrontCentres[s], sf = StorefrontKit.FrontFacings[s];
                    Vector3 se = sc + sf * 12f + Vector3.up * 1.6f;
                    bool clear = true;
                    for (int k = -2; k <= 2 && clear; k++)
                    {
                        Vector3 target = sc + Vector3.Cross(Vector3.up, sf) * (k * 1.6f) + Vector3.up * 1.4f + sf * 0.4f;
                        if (Physics.Linecast(se, target, out RaycastHit hit) && hit.distance < Vector3.Distance(se, target) - 0.6f) clear = false;
                    }
                    if (clear) { pick = s; break; }
                }
                Vector3 fc = StorefrontKit.FrontCentres[pick], ff = StorefrontKit.FrontFacings[pick];
                Debug.Log($"SMOKE INFO: shop glass check uses shop front {pick} of {StorefrontKit.FrontCentres.Count}");
                Vector3 along = Vector3.Cross(Vector3.up, ff);
                Snapshot("world_pavement_life", fc + ff * 7f + along * 6f + Vector3.up * 1.7f, fc + ff * 1.2f - along * 3f + Vector3.up * 1.0f);
                // shop windows: the same straight-on view with the real glass and with that glass made opaque (how it used
                // to look). If the interior does not show through, the two pictures are the same and this fails.
                Vector3 gEye = fc + ff * 12f + Vector3.up * 1.6f, gAt = fc - ff * 1.5f + Vector3.up * 1.5f;
                Material glass = StorefrontKit.Glass;
                Color glassCol = glass.color;
                Color[] seeThrough = RenderPixels(gEye, gAt, 320, 180);
                glass.color = new Color(glassCol.r * 0.35f, glassCol.g * 0.35f, glassCol.b * 0.4f, 1f);
                glass.SetFloat("_Metallic", 0.9f);
                Color[] opaque = RenderPixels(gEye, gAt, 320, 180);
                glass.color = glassCol; glass.SetFloat("_Metallic", 0f);
                float gDiff = 0f; int gChanged = 0, gN = 0;
                for (int y = 18; y < 162; y++)
                    for (int x = 32; x < 288; x++)
                    {
                        Color a = seeThrough[y * 320 + x], b = opaque[y * 320 + x];
                        float d = (Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b)) / 3f;
                        gDiff += d; gN++; if (d > 0.06f) gChanged++;
                    }
                gDiff /= Mathf.Max(1, gN);
                float gFrac = gChanged / (float)Mathf.Max(1, gN);
                Snapshot("world_shop_glass", gEye, gAt);
                int glassR = 0, glassNear = 0;
                foreach (MeshRenderer gr in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
                    if (gr.sharedMaterial == glass) { glassR++; if (gr.bounds.SqrDistance(gEye) < 400f) glassNear++; }
                Debug.Log($"SMOKE INFO: shop glass renderers={glassR} within 20 m of the view={glassNear} front={fc} facing={ff} queue={glass.renderQueue} shader={glass.shader.name}");
                Check("you can see into the shops through their windows (interior shows vs opaque glass)",
                    StorefrontKit.Placed > 0 && gDiff >= 0.03f && gFrac >= 0.08f, $"mean diff={gDiff:F3} changed={gFrac:P0} shops={StorefrontKit.Placed}");
            }
            skip_world_props: ;
            if (!Sec("world.facades")) goto skip_world_facades;
            {
                // facade relief on the box buildings: the same street views with the facade parts hidden and shown. If the
                // ledges, AC units and plinths are missing or too small to read, the pictures barely differ and this fails.
                Debug.Log($"SMOKE INFO: facades dressed={FacadeKit.Dressed} ledges={FacadeKit.Ledges} window AC={FacadeKit.AcUnits} pipes={FacadeKit.Pipes} wall ads={FacadeKit.WallAds}");
                Check("box buildings carry facade detail (ledges, window AC units, drainpipes, painted wall ads)",
                    FacadeKit.Dressed >= 150 && FacadeKit.Ledges >= 400 && FacadeKit.AcUnits >= 600 && FacadeKit.WallAds >= 25,
                    $"dressed={FacadeKit.Dressed} ledges={FacadeKit.Ledges} ac={FacadeKit.AcUnits} ads={FacadeKit.WallAds}");
                game.Clock.SetHour(13f); yield return null;
                var facadeParts = new List<Renderer>();
                foreach (Renderer fr in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                    if (fr.enabled && FacadeKit.Materials.Contains(fr.sharedMaterial)) facadeParts.Add(fr);
                Vector3 hoodEye = DistrictSpot(District.Hood) + new Vector3(0f, 1.8f, 0f), hoodAt = hoodEye + new Vector3(30f, 8f, 40f);
                float bestH = 0f;
                foreach (Renderer fr in facadeParts)
                {
                    float dy = fr.bounds.size.y;
                    if (dy < 8f || (fr.bounds.center - hoodEye).sqrMagnitude > 160f * 160f) continue;
                    if (dy > bestH)
                    {
                        bestH = dy;
                        Vector3 c = fr.bounds.center;
                        Vector3 away = c - hoodEye; away.y = 0f;
                        if (away.sqrMagnitude < 1f) away = Vector3.forward;
                        hoodEye = new Vector3(c.x, 1.8f, c.z) - away.normalized * 22f;
                        hoodAt = new Vector3(c.x, Mathf.Min(c.y, 12f), c.z);
                    }
                }
                var fViews = new (Vector3 eye, Vector3 at, string name)[]
                {
                    (new Vector3(37f, 2.2f, -200f), new Vector3(37f, 16f, 0f), "world_facades_downtown"),
                    (hoodEye, hoodAt, "world_facades_hood"),
                };
                float worst = 1f; string fWhy = "";
                foreach (var v in fViews)
                {
                    Color[] with = RenderPixels(v.eye, v.at, 320, 180);
                    foreach (Renderer fr in facadeParts) fr.enabled = false;
                    Color[] without = RenderPixels(v.eye, v.at, 320, 180);
                    foreach (Renderer fr in facadeParts) fr.enabled = true;
                    int ch = 0;
                    for (int i = 0; i < with.Length; i++)
                    {
                        Color a = with[i], b = without[i];
                        if ((Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b)) / 3f > 0.05f) ch++;
                    }
                    float frac = ch / (float)with.Length;
                    worst = Mathf.Min(worst, frac);
                    fWhy += $"{v.name}={frac:P1} ";
                    Snapshot(v.name, v.eye, v.at);
                }
                Check("facade detail reads on screen: hiding it changes at least 3% of each street view", facadeParts.Count > 0 && worst >= 0.03f,
                    fWhy + $"({facadeParts.Count} renderers)");
            }
            skip_world_facades: ;
            if (!Sec("world.flicker")) goto skip_world_flicker;
            if (StorefrontKit.FrontCentres.Count > 0)
            {
                // the city_drive street: walls must not flicker as the camera moves (Michael saw building sides glitching in
                // and out). 1) Pixel stability: render each spot of the drive with the camera 1 cm behind, on and 1 cm ahead;
                // real motion that small is smooth (the middle picture is the average of the outer two), z-fighting is not.
                WorldVideo.DriveStreet(out Vector3 dc, out Vector3 df, out Vector3 dAlong, out Vector3 dLane);
                game.Clock.SetHour(16.5f); Weather.Instance?.Set(WeatherKind.Clear, true); yield return null; yield return null;
                float worstFlip = 0f; string flipWhy = ""; int flipSpots = 0;
                for (int k = 1; k <= 9; k++)
                {
                    WorldVideo.DriveCamera(dLane, dAlong, df, k / 10f, out _, out Vector3 e, out Vector3 l);
                    Vector3 step = dAlong * 0.01f;
                    Color[] a = RenderPixels(e - step, l - step, 480, 270), b = RenderPixels(e, l, 480, 270), c = RenderPixels(e + step, l + step, 480, 270);
                    int flips = 0;
                    for (int i = 0; i < b.Length; i++)
                    {
                        float la = a[i].grayscale, lb = b[i].grayscale, lc = c[i].grayscale;
                        if (Mathf.Abs(lb - (la + lc) * 0.5f) > 0.2f && Mathf.Abs(la - lc) < 0.1f) flips++;
                    }
                    float frac = flips / (float)b.Length;
                    if (frac > worstFlip) { worstFlip = frac; flipWhy = $"worst at drive t={k / 10f:F1}"; }
                    if (frac > 0.001f) { flipSpots++; Snapshot($"world_flicker_t{k}", e, l); }
                }
                Check("walls along the drive street do not flicker (z-fighting): under 0.1% of pixels jump with a 1 cm camera move",
                    worstFlip < 0.001f, $"worst={worstFlip:P2} {flipWhy} spots over={flipSpots}");

                // 2) Geometry: no two different surfaces share the same wall plane and overlap (the cause of that flicker)
                int pairs = ZFightPairs(dc, 95f, out string zWhy);
                Check("no overlapping coplanar wall faces on the drive street (nothing to z-fight)", pairs == 0, $"pairs={pairs} {zWhy}");
            }
            skip_world_flicker: ;
            if (!Sec("world.light")) goto skip_world_light;
            if (Weather.Instance != null && PostFX.Instance != null && PostFX.Instance.Active)
            {
                // mood: a storm is greyer and darker than a clear noon; midnight is dark and blue, not warm daylight
                WeatherKind wasKind = Weather.Instance.Current;
                float wasHour = game.Clock.hour;
                Vector3 eye = new Vector3(37f, 2.2f, -200f), look = new Vector3(37f, 12f, 0f);
                game.Clock.SetHour(13f); Weather.Instance.Set(WeatherKind.Clear, true); yield return null; yield return null;
                Color clear = MeanColour(eye, look, out float clearSat);
                Weather.Instance.Set(WeatherKind.Storm, true); yield return null; yield return null;
                Color storm = MeanColour(eye, look, out float stormSat);
                Snapshot("world_mood_storm", eye, look);
                Vector4 wetSkyNow = Shader.GetGlobalVector("_PCWetSky"); Debug.Log($"SMOKE INFO: storm wet state: Wetness={Weather.Instance.Wetness:F2} wetReflections={PostFX.Instance.wetReflections:F2} override={PostFX.Instance.wetReflectionsOverride:F2} wetSky={wetSkyNow} fog={RenderSettings.fogColor}");
                Weather.Instance.Set(WeatherKind.Clear, true); game.Clock.SetHour(0.5f); yield return null; yield return null;
                Color night = MeanColour(eye, look, out float nightSat);
                Snapshot("world_mood_night", eye, look);
                // golden hour: the sun about 5 degrees up, shortly before sunset
                game.Clock.SetHour(19.45f); yield return null; yield return null;
                Color dusk = MeanColour(eye, look, out float duskSat);
                {
                    // does the grade reach the picture? the same view with the mood gain forced neutral
                    Color keepGain = PostFX.Instance.moodGain;
                    PostFX.Instance.moodGain = Color.white;
                    Color duskNeutral = MeanColour(eye, look, out _);
                    PostFX.Instance.moodGain = keepGain;
                    Debug.Log($"SMOKE INFO: dusk mean rgb={dusk} with neutral gain rgb={duskNeutral} (ratio {dusk.r / Mathf.Max(0.01f, dusk.b):F2} vs {duskNeutral.r / Mathf.Max(0.01f, duskNeutral.b):F2})");
                }
                Debug.Log($"SMOKE INFO: dusk grade Dusk01={game.Clock.Dusk01:F2} Night01={game.Clock.Night01:F2} gain={PostFX.Instance.moodGain} sun={(game.Clock.sun != null ? game.Clock.sun.color.ToString() : "-")}");
                Snapshot("world_mood_dusk", eye, look);
                SplitWarmth(eye, look, out float duskLitRB, out float duskShadeRB);
                float L(Color c) => c.r * 0.2126f + c.g * 0.7152f + c.b * 0.0722f;
                float warmNoon = clear.r / Mathf.Max(0.01f, clear.b), warmDusk = dusk.r / Mathf.Max(0.01f, dusk.b);
                // method change (proof: Tools notes golden_check_proof.md): the old whole-frame mean demanded an all-over orange frame, which the SA dusk itself (0.99) fails
                // and which is exactly the flat peach wash (171/190/200) that is wrong. Golden hour = warm lit glow (brightest 3%, red/blue >= 1.25, the same bar) over cool shade (darker half <= 1.25).
                Check("dusk is golden: warm light over cool shade near sunset (the brightest 3% of the view red over blue >= 1.25, the darker half not an all-over orange wash)",
                    duskLitRB >= 1.25f && duskShadeRB <= 1.25f && L(dusk) > L(night),
                    $"lit red/blue={duskLitRB:F2} shade red/blue={duskShadeRB:F2} (whole frame noon={warmNoon:F2} dusk={warmDusk:F2}) brightness dusk={L(dusk):F3} night={L(night):F3} sun elevation={(game.Clock.sun != null ? Vector3.Angle(-game.Clock.sun.transform.forward, Vector3.ProjectOnPlane(-game.Clock.sun.transform.forward, Vector3.up)) : 0f):F1}");
                Check("storms look grey and wet: less colour and darker than a clear noon", stormSat < clearSat * 0.75f && L(storm) < L(clear) * 0.9f,
                    $"saturation clear={clearSat:F3} storm={stormSat:F3}, brightness clear={L(clear):F3} storm={L(storm):F3}");
                {
                    // no dark sky cut-out between buildings, in any weather: ticket after walls20 (storm 219, dusk walls8, storm 20 all showed it). Bar +0.20 fixed before any result.
                    var gapCases = new (float hour, WeatherKind kind, string name)[] {
                        (13f, WeatherKind.Clear, "clear noon"), (13f, WeatherKind.Cloudy, "cloudy"), (13f, WeatherKind.Rain, "rain"), (13f, WeatherKind.Fog, "fog"),
                        (13f, WeatherKind.HeatHaze, "heat haze"), (13f, WeatherKind.Storm, "storm"), (19.45f, WeatherKind.Clear, "dusk"), (19.45f, WeatherKind.Storm, "stormy dusk"),
                        (0.5f, WeatherKind.Clear, "night"), (0.5f, WeatherKind.Rain, "rainy night") };
                    float worstGap = -9f; string worstName = ""; int judged = 0; string gapLog = "";
                    foreach (var gc in gapCases)
                    {
                        game.Clock.SetHour(gc.hour); Weather.Instance.Set(gc.kind, true); yield return null; yield return null;
                        Snapshot("world_wx_" + gc.name.Replace(' ', '_'), eye, look);   // true-lit still of every weather, for the by-eye grade review
                        float gv = SkyGapContrast(eye, look, out float gArea);
                        gapLog += $"{gc.name} {gv:+0.00;-0.00} (sky {gArea:P1}); ";
                        if (gArea < 0.005f) continue;
                        judged++;
                        if (gv > worstGap) { worstGap = gv; worstName = gc.name; }
                    }
                    Check("no dark sky cut-out between the towers in any weather: sky beside buildings is never darker than they are (median edge contrast <= +0.20; the dark tower-shaped hole read +0.29 to +0.96, San Andreas -0.04 to -0.16)",
                        judged >= 6 && worstGap <= 0.20f, $"worst={worstGap:+0.00;-0.00} at {worstName}, views with sky judged={judged}/10: {gapLog}");
                    Weather.Instance.Set(WeatherKind.Clear, true); game.Clock.SetHour(13f); yield return null; yield return null;
                }
                // wet night: the roads mirror the lamps, windows and signs through the live probe
                game.Clock.SetHour(21.5f); Weather.Instance.Set(WeatherKind.Rain, true); yield return null; yield return null; yield return null;
                Vector3 wetEye = new Vector3(37f, 1.7f, -200f), wetLook = new Vector3(37f, 0f, -150f);
                Camera.main.transform.SetPositionAndRotation(wetEye, Quaternion.LookRotation(wetLook - wetEye));
                for (int i = 0; i < 8; i++) yield return null;
                Snapshot("world_wet_night", wetEye, wetLook);
                // the reflections must actually show: the same frame with the street mirror off must look clearly different
                // on the road (lower part of the picture), not just have a probe that exists
                PostFX.Instance.wetReflectionsOverride = 0f;
                Color[] dry = RenderPixels(wetEye, wetLook, 320, 180);
                Snapshot("world_wet_night_mirror_off", wetEye, wetLook);
                PostFX.Instance.wetReflectionsOverride = 1f;
                Color[] mirror = RenderPixels(wetEye, wetLook, 320, 180);
                bool ssrRan = PostFX.Instance.WetSsrRan;
                PostFX.Instance.wetReflectionsOverride = -1f;
                int roadRows = 180 * 45 / 100, changed = 0; float diff = 0f;
                for (int y = 0; y < roadRows; y++)
                    for (int x = 0; x < 320; x++)
                    {
                        Color a = dry[y * 320 + x], b = mirror[y * 320 + x];
                        float dd = (Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b)) / 3f;
                        diff += dd; if (dd > 0.04f) changed++;
                    }
                diff /= roadRows * 320f;
                float share = changed / (roadRows * 320f);
                Check("wet-road reflections are visible: mirrored buildings and lights change the road clearly versus the mirror off",
                    ssrRan && diff >= 0.02f && share >= 0.06f, $"ssr={ssrRan} road change mean={diff:F3} (min 0.02) pixels changed={share:P1} (min 6%)");
                ReflectionProbe wp = Weather.Instance.WetProbe;
                Check("wet roads mirror the street: a live reflection probe follows the camera in the rain",
                    wp != null && wp.enabled && (wp.texture != null || wp.realtimeTexture != null) && Weather.Instance.WetProbeRenders > 0 && RenderSettings.reflectionIntensity > 1f,
                    $"probe={(wp != null)} renders={Weather.Instance.WetProbeRenders} reflections={RenderSettings.reflectionIntensity:F2}");
                Weather.Instance.Set(WeatherKind.Clear, true); yield return null;
                Check("midnight is dark and blue (lamps and windows glow), not warm daylight", L(night) < L(clear) * 0.45f && night.b >= night.r,
                    $"brightness noon={L(clear):F3} midnight={L(night):F3}, midnight rgb={night.r:F3},{night.g:F3},{night.b:F3}");
                Weather.Instance.Set(wasKind, true); game.Clock.SetHour(wasHour); yield return null;
            }
            Snapshot("world_clouds", new Vector3(37f, 2f, -300f), new Vector3(400f, 520f, 600f));
            if (game.Clock != null && Weather.Instance != null)
            {
                // cloud quality, measured on a sky-only view: crisp billowed outlines and real shading (bright tops, grey
                // bellies), not smeared white blobs. Edge = gradient across cloud outlines / cloud-sky contrast.
                WeatherKind wk = Weather.Instance.Current; float wh = game.Clock.hour;
                // the everyday clear-noon sky as the player sees it: from street height out at sea level beyond the
                // beach (no towers or hangars in frame: the full run's wider view caught the airport sheds at 30 degrees), pitched up 42 degrees
                game.Clock.SetHour(13f); Weather.Instance.Set(WeatherKind.Clear, true); yield return null; yield return null;
                Vector3 skyEye = new Vector3(60f, 4f, -900f), skyAt = skyEye + new Vector3(0f, Mathf.Tan(42f * Mathf.Deg2Rad), -1f) * 100f;
                Color[] sky = RenderPixels(skyEye, skyAt, 320, 180);
                Snapshot("world_clouds_sky", skyEye, skyAt);
                DumpBuffer("cloudsky_320x180_noon", sky, 320, 180, $"eye={skyEye} at={skyAt} sunDir={(game.Clock.sun != null ? (-game.Clock.sun.transform.forward).ToString() : "-")}");   // measurement only: the exact pixels CloudQuality/CloudStepEdge read, for the corrected-classifier proof (cloud_edge_writeup_GR14.md)
                CloudQuality(sky, 320, 180, out float cover, out float edge, out float shade);
                Check("clouds have crisp billowed edges and shaded bellies (not smeared blobs)",
                    cover >= 0.08f && cover <= 0.9f && edge >= 0.8f && shade >= 0.12f,
                    $"cloud cover={cover:P0} edge sharpness={edge:F2} (min 0.8; the smeared w25 clouds were 0.34) shading p90-p10={shade:F2} (min 0.12)");
                // the check above is unchanged. Its gradient is taken over +-1 pixel and divided by the whole cloud-sky contrast, so
                // a perfectly hard, clean silhouette scores at most about 0.5 (the half-step across the pixel pair); only pixel
                // noise pushes it higher. This one measures the same outlines as the full step to the neighbouring non-cloud
                // pixel, where a hard edge is about 1.0 and a four-pixel smear about 0.25.
                float step = CloudStepEdge(sky, 320, 180);
                Check("cloud outlines are hard: the step from a cloud rim pixel to the sky beside it is most of the cloud-sky contrast",
                    step >= 0.6f, $"cloud step edge={step:F2} (min 0.6; hard silhouette ~1.0, smeared ~0.25)");
                Weather.Instance.Set(wk, true); game.Clock.SetHour(wh); yield return null;
            }
            {
                // the clouds are a baked dome inside the sky shader (puff sprites and the ray-marched slab were both rejected by eye)
                DayNight dn = game.Clock;
                Material skyMat = RenderSettings.skybox;
                bool realOk = DomeExists(dn, skyMat, out string realWhy);
                Check("the sky is a baked cloud dome: a tileable Perlin-Worley texture (2048 px or more) drawn inside the sky, with cover above zero, and scrolled by the game clock (replaces the puff-sprite existence check; puffs and slab were rejected by eye)",
                    realOk, realWhy);
                // controls: the same predicate must fail when the texture is missing and when cover is zero, then pass again once restored
                if (skyMat != null && skyMat.HasProperty("_DomeOn"))
                {
                    Texture savedTex = skyMat.GetTexture("_CloudTex");
                    float savedOn = skyMat.GetFloat("_DomeOn");
                    float savedCover = skyMat.HasProperty("_DomeCover") ? skyMat.GetFloat("_DomeCover") : 0f;
                    skyMat.SetTexture("_CloudTex", null);
                    bool missFails = !DomeExists(dn, skyMat, out string missWhy);
                    skyMat.SetTexture("_CloudTex", savedTex);
                    TextureWrapMode savedWrapV = savedTex != null ? savedTex.wrapModeV : TextureWrapMode.Repeat;
                    if (savedTex != null) savedTex.wrapModeV = TextureWrapMode.Clamp;
                    bool clampFails = !DomeExists(dn, skyMat, out string clampWhy);
                    if (savedTex != null) savedTex.wrapModeV = savedWrapV;
                    skyMat.SetFloat("_DomeCover", 0f);
                    bool zeroFails = !DomeExists(dn, skyMat, out string zeroWhy);
                    skyMat.SetTexture("_CloudTex", savedTex);
                    skyMat.SetFloat("_DomeOn", savedOn);
                    if (skyMat.HasProperty("_DomeCover")) skyMat.SetFloat("_DomeCover", savedCover);
                    bool restored = DomeExists(dn, skyMat, out string restWhy);
                    Check("dome existence controls: the predicate fails when the texture is missing and when cover is zero, and passes again once restored (the 2048 px / scroll / no-puff rules are unchanged)",
                        missFails && zeroFails && clampFails && restored,
                        $"missing texture fails={missFails} ({missWhy}); zero cover fails={zeroFails} ({zeroWhy}); clamped V fails={clampFails} ({clampWhy}); restored={restored} ({restWhy})");
                }
            }
            if (game.Clock != null && Weather.Instance != null)
            {
                // dusk: the benchmark's dusk is a dark cloudy sky with a burning horizon, not a clear peach wash. Measured on a sky-only view
                // pitched 12 degrees up and turned away from the sun, above the sea strip. San Andreas' dusk sky region measures mean luma
                // 0.20 with 80% of its pixels under 0.30; the bars are about twice and half of that (set from the reference, not from our output).
                WeatherKind wk2 = Weather.Instance.Current; float wh2 = game.Clock.hour;
                game.Clock.SetHour(19.5f); Weather.Instance.Set(WeatherKind.Clear, true); yield return null; yield return null;
                Light duskSun = game.Clock.sun; Vector3 toSun = duskSun != null ? -duskSun.transform.forward : Vector3.right;
                Vector3 away = new Vector3(-toSun.x, 0f, -toSun.z).normalized;
                Vector3 duskEye = new Vector3(60f, 4f, -900f), duskAt = duskEye + (away * Mathf.Cos(12f * Mathf.Deg2Rad) + Vector3.up * Mathf.Sin(12f * Mathf.Deg2Rad)) * 100f;
                Color[] dsky = RenderPixels(duskEye, duskAt, 320, 180);
                Snapshot("world_dusk_sky", duskEye, duskAt);
                float dsum = 0f; int dn2 = 0, ddark = 0;
                for (int row = 70; row < 180; row++)   // ReadPixels rows run bottom-up: rows 70+ are the part above the sea strip
                    for (int col = 0; col < 320; col++)
                    {
                        Color c = dsky[row * 320 + col]; float l = c.r * 0.2126f + c.g * 0.7152f + c.b * 0.0722f;
                        dsum += l; dn2++; if (l < 0.30f) ddark++;
                    }
                float dmean = dsum / dn2, dshare = ddark / (float)dn2;
                Check("dusk is a dark cloudy sky, not a clear peach wash (sky away from the sun: mean brightness 0.40 or less, at least 40% of it under 0.30; San Andreas dusk 0.20 and 80%)",
                    dmean <= 0.40f && dshare >= 0.40f, $"dusk sky mean={dmean:F3} (max 0.40), pixels under 0.30={dshare:P0} (min 40%)");
                Weather.Instance.Set(wk2, true); game.Clock.SetHour(wh2); yield return null;
            }
            skip_world_light: ;
            if (!Sec("world.draw")) goto skip_world_draw;
#if UNITY_EDITOR
            {
                // pop-in: the same long street view drawn with the game's draw distance and with everything forced on
                float popped = PopInScore(new Vector3(37f, 1.8f, -300f), new Vector3(37f, 20f, 0f), out string popWhy);
                float poppedDown = PopInScore(new Vector3(-37f, 2.2f, 160f), new Vector3(-37f, 6f, -200f), out string popWhy2);
                Check("long street views draw to the horizon with no visible pop-in (under 1.5% of pixels change with everything forced on)",
                    popped >= 0f && popped < 0.015f && poppedDown >= 0f && poppedDown < 0.015f, popWhy + " | " + popWhy2);
                {
                    // grass blades are drawn by cell to 85 m. A cell's blades blink on at the rim; measure the same view drawn at the game's distance and at 400 m
                    GrassRenderer gr = GrassRenderer.Instance;
                    if (gr == null || game.City == null) Check("grass blades do not pop in at their draw distance (under 1.5% of pixels change with 400 m of blades)", false, "no grass renderer");
                    else
                    {
                        Vector3 sp = game.City.PlayerSpawn; float bestN = -1; Vector3 bestEye = sp, bestAim = sp + Vector3.forward * 50f;
                        for (int gx = -3; gx <= 3; gx++)
                            for (int gz = -3; gz <= 3; gz++)
                            {
                                Vector3 e = sp + new Vector3(gx * 70f, 0f, gz * 70f);
                                Vector3 c = gr.CellCentroid(e, 90f, 160f, out int cn);
                                if (cn > bestN) { bestN = cn; bestEye = e; bestAim = c; }
                            }
                        float oldDist = gr.drawDistance;
                        Vector3 eyeG = new Vector3(bestEye.x, 1.8f, bestEye.z), aimG = new Vector3(bestAim.x, 1.0f, bestAim.z);
                        gr.drawDistance = oldDist; Color[] near = RenderPixels(eyeG, aimG, 480, 270, true);
                        gr.drawDistance = 400f; Color[] far = RenderPixels(eyeG, aimG, 480, 270, true);
                        gr.drawDistance = oldDist;
                        int gchg = 0; for (int i = 0; i < near.Length; i++) if (Mathf.Abs(near[i].grayscale - far[i].grayscale) > 0.06f) gchg++;
                        float gfrac = gchg / (float)near.Length;
                        Snapshot("world_grass_rim", eyeG, aimG);
                        Check("grass blades do not pop in at their draw distance (under 1.5% of pixels change with 400 m of blades)", bestN >= 1 && gfrac < 0.015f,
                            $"view from {eyeG:F0} toward {aimG:F0} with {bestN} grass cells 90-160 m out: {gfrac * 100f:F2}% of pixels differ (draw distance {oldDist:F0} m)");
                    }
                }
                Check("shadows reach far and stay layered (340 m, four cascades)", QualitySettings.shadowDistance >= 300f && QualitySettings.shadowCascades == 4,
                    $"distance={QualitySettings.shadowDistance} cascades={QualitySettings.shadowCascades}");
            }
#endif
            skip_world_draw: ;
            if (!Sec("world.life")) goto skip_world_life;
            {
                // Urbanize-style ambient life: people hanging out on the pavements (PavementLife)
                PavementLife pl = game.Pavement; Pedestrians pedPool = Pedestrians.Instance;
                if (pl == null || pedPool == null || !pedPool.Ready)
                    Check("pavement life: people chat, sit, lean and wait on the pavements", false, "no PavementLife or pedestrian pool");
                else
                {
                    int nBench = Hangouts.Count(Hangouts.Kind.Bench), nStop = Hangouts.Count(Hangouts.Kind.BusStop), nFront = Hangouts.Count(Hangouts.Kind.Shopfront);
                    Check("the city has places to hang out: benches, bus shelters and shop pavements (at least 5, 2 and 20)", nBench >= 5 && nStop >= 2 && nFront >= 20, $"benches={nBench} bus stops={nStop} shopfronts={nFront}");
                    float lifeHour = game.Clock.hour; WeatherKind lifeWx = Weather.Instance != null ? Weather.Instance.Current : WeatherKind.Clear;
                    game.Clock.SetHour(14f); Weather.Instance?.Set(WeatherKind.Clear, true);
                    pl.Clear(); pl.frozen = false; pl.manualOnly = true; pl.spawnInView = true; bool allFull = Pedestrian.AllFullDetail; Pedestrian.AllFullDetail = true;
                    Vector3 here = player.transform.position;
                    int NearestSpot(Hangouts.Kind k) { int best = -1; float bd = float.MaxValue; for (int i = 0; i < Hangouts.Spots.Count; i++) { if (Hangouts.Spots[i].kind != k) continue; float dd = (Hangouts.Spots[i].pos - here).sqrMagnitude; if (dd < bd) { bd = dd; best = i; } } return best; }
                    string lifeWhy = ""; bool chatOk = false, sitOk = false, leanOk = false, waitOk = false; int gestures0 = pl.Gestures;
                    // chat: pals in a ring, each facing the middle of the ring, and gesturing
                    int sf = NearestSpot(Hangouts.Kind.Shopfront);
                    if (sf >= 0)
                    {
                        Hangouts.Spot sp = Hangouts.Spots[sf];
                        player.Teleport(sp.pos + sp.facing * 14f, Quaternion.LookRotation(-sp.facing));
                        pl.Clear(); gestures0 = pl.Gestures;
                        int made = pl.ForceSpawn(sf, PavementLife.Role.Chat);
                        for (float lt = 0f; lt < 8f; lt += Time.deltaTime) yield return null;
                        Vector3 mid = Vector3.zero; int cn = 0; foreach (var pp in pl.All()) { mid += pp.body.transform.position; cn++; }
                        float worstFace = 0f; if (cn > 0) mid /= cn;
                        foreach (var pp in pl.All()) { Vector3 to = mid - pp.body.transform.position; to.y = 0f; Vector3 fw = pp.body.transform.forward; fw.y = 0f; worstFace = Mathf.Max(worstFace, Vector3.Angle(fw, to)); }
                        chatOk = made >= 2 && worstFace < 30f && pl.Gestures > gestures0;
                        lifeWhy += $"chat: {made} people, worst facing error {worstFace:F0} deg, gestures={pl.Gestures - gestures0}; ";
                        Vector3 camAt = mid + Vector3.up * 1.2f, camFrom = mid + sp.facing * 4.5f + Vector3.up * 1.7f;
                        Snapshot("world_pavement_people", camFrom, camAt);
                        // lean: back to the wall, tilted
                        pl.Clear(); made = pl.ForceSpawn(sf, PavementLife.Role.Lean);
                        yield return null; yield return null;
                        float lean = 0f; foreach (var pp in pl.All()) lean = Vector3.Angle(pp.body.transform.up, Vector3.up);
                        Vector3 leanAt = Vector3.zero; foreach (var pp in pl.All()) leanAt = pp.body.transform.position;
                        float wallGap = Vector3.Dot(sp.pos - leanAt, sp.facing);   // metres out from the spot toward the wall (negative = nearer the shop)
                        leanOk = made == 1 && wallGap > 0.4f && wallGap < 1.6f;
                        lifeWhy += $"lean: {made} person at {wallGap:F2} m from the spot toward the shop wall (tilt {lean:F0} deg); ";
                        Snapshot("world_pavement_lean", sp.pos + sp.facing * 4f + Vector3.up * 1.6f, sp.pos + Vector3.up * 1.0f);
                    }
                    int bs = NearestSpot(Hangouts.Kind.Bench);
                    if (bs >= 0)
                    {
                        Hangouts.Spot sp = Hangouts.Spots[bs];
                        player.Teleport(sp.pos + sp.facing * 14f, Quaternion.LookRotation(-sp.facing));
                        pl.Clear(); int made = pl.ForceSpawn(bs, null);
                        for (float lt = 0f; lt < 1.5f; lt += Time.deltaTime) yield return null;
                        float worstDy = 0f; foreach (var pp in pl.All()) worstDy = Mathf.Max(worstDy, Mathf.Abs(pp.body.transform.position.y - (sp.pos.y + 0.45f)));
                        sitOk = made >= 1 && worstDy < 0.6f;
                        lifeWhy += $"bench: {made} seated, worst height error {worstDy:F2} m; ";
                        Snapshot("world_pavement_bench", sp.pos + sp.facing * 3.2f + Vector3.up * 1.4f, sp.pos + Vector3.up * 0.8f);
                    }
                    int bsp = NearestSpot(Hangouts.Kind.BusStop);
                    if (bsp >= 0)
                    {
                        Hangouts.Spot sp = Hangouts.Spots[bsp];
                        player.Teleport(sp.pos + sp.facing * 14f, Quaternion.LookRotation(-sp.facing));
                        pl.Clear(); int made = pl.ForceSpawn(bsp, null);
                        for (float lt = 0f; lt < 1.5f; lt += Time.deltaTime) yield return null;
                        waitOk = made >= 1;
                        lifeWhy += $"bus stop: {made} waiting; ";
                        Snapshot("world_pavement_busstop", sp.pos + sp.facing * 5f + Vector3.up * 1.6f, sp.pos + Vector3.up * 1.1f);
                    }
                    Check("people hang out on the pavements: pals chat facing each other and gesture, some lean on the shopfront, sit on benches and wait at bus stops", chatOk && leanOk && sitOk && waitOk, lifeWhy);
                    // the crowd setting and the pool are respected; the bodies are the pool's pedestrians (all adult models), returned when they leave
                    pl.Clear(); pl.spawnInView = false; pl.manualOnly = false; Pedestrian.AllFullDetail = allFull;
                    int stepWas = Density.TestStep;
                    Density.TestStep = 0; yield return null; int tLight = pl.Target;
                    Density.TestStep = Density.MaxStep; yield return null; int tPacked = pl.Target;
                    Density.TestStep = stepWas;
                    game.Clock.SetHour(3f); yield return null; int tNight = pl.Target;
                    game.Clock.SetHour(14f); yield return null; int tDay = pl.Target;
                    int scriptedAll = 0, poolBodies = 0;
                    player.Teleport(Hangouts.Spots[sf >= 0 ? sf : 0].pos + Vector3.up * 0.1f, Quaternion.identity);
                    for (float wt = 0f; wt < 10f && pl.Count < 6; wt += Time.deltaTime) yield return null;
                    foreach (var pp in pl.All()) { poolBodies++; if (pp.body.Scripted && pp.body.gameObject.activeSelf) scriptedAll++; }
                    int living = pl.Count;
                    pl.frozen = true; pl.Clear(); yield return null; int afterClear = pl.Count; pl.frozen = false;
                    Check("pavement life respects the crowd setting, the time of day and the pedestrian pool (Light < Packed, night < day, never more than the target, every body a borrowed pool pedestrian, all returned on clear)",
                        tLight < tPacked && tNight < tDay && living <= tDay + 4 && living >= 1 && scriptedAll == poolBodies && afterClear == 0,
                        $"target light={tLight} packed={tPacked} night={tNight} day={tDay}; spawned on its own={living} (pool bodies {poolBodies}, scripted {scriptedAll}); left after clear={afterClear}");
                    game.Clock.SetHour(lifeHour); Weather.Instance?.Set(lifeWx, true);
                    player.Teleport(here, player.transform.rotation);
                }
            }
            skip_world_life: ;
            if (!Sec("world.flare")) goto skip_world_flare;
            {
                // looking toward the sun from an open spot: glare and lens flare when it is up and not blocked
                Light sunLight = RenderSettings.sun;
                if (sunLight != null && -sunLight.transform.forward.y > 0.08f && PostFX.Instance != null && PostFX.Instance.Active)
                {
                    Vector3 eye = new Vector3(60f, 30f, -700f);
                    Vector3 toSun = -sunLight.transform.forward;
                    Snapshot("world_sun_flare", eye, eye + toSun * 100f + Vector3.down * 25f);
                    float flare = PostFX.Instance.LastSunFlare;
                    Check("the sun throws glare and a lens flare when you look toward it", flare > 0.15f, $"flare strength={flare:F2} sun height={toSun.y:F2}");
                }
                else Debug.Log("SMOKE INFO: sun flare not checked (sun down or post effects off)");
            }
            skip_world_flare: ;
            if (!Sec("world.night")) goto skip_world_night;
            if (PostFX.Instance != null && PostFX.Instance.Active && StreetLights.Bulbs.Count > 0)
            {
                // ATM-10 night visibility: at midnight and 03:00 you can always see your own character, under a street lamp
                // and on a dark stretch away from the lamps, yet the night still reads as night (dark sky, far darker than noon).
                // The player is found on screen by rendering the same view with and without the player's meshes.
                float Lum(Color c) => c.r * 0.2126f + c.g * 0.7152f + c.b * 0.0722f;
                float nHour = game.Clock.hour; WeatherKind nWeather = Weather.Instance != null ? Weather.Instance.Current : WeatherKind.Clear;
                if (Weather.Instance != null) Weather.Instance.Set(WeatherKind.Clear, true);
                Vector3 Ground(Vector3 p) => Physics.Raycast(new Vector3(p.x, 300f, p.z), Vector3.down, out RaycastHit gh, 400f, ~0, QueryTriggerInteraction.Ignore) ? gh.point : new Vector3(p.x, 0f, p.z);
                float NearestLamp(Vector3 p) { float b = 1e9f; foreach (Vector3 q in StreetLights.Bulbs) b = Mathf.Min(b, Vector2.Distance(new Vector2(p.x, p.z), new Vector2(q.x, q.z))); return b; }
                bool HitSurface(Vector3 p, out Surface sf, out Vector3 at)
                {
                    sf = Surface.Plain; at = p;
                    if (!Physics.Raycast(new Vector3(p.x, 300f, p.z), Vector3.down, out RaycastHit h, 400f, ~0, QueryTriggerInteraction.Ignore)) return false;
                    at = h.point;
                    return WorldBuilder.MaterialOfCollider(h.collider, out Material hm) && Prims.SurfaceOf(hm, out sf);   // merged parts have no renderer of their own
                }
                bool IsAsphalt(Surface sf) => sf == Surface.Asphalt || sf == Surface.Road;
                // lit: the lamp nearest the main street
                // dark: an unlit ASPHALT or ROAD surface at least 60 m from every lamp (so "dark road" means a road, not a pale lot)
                // pale: the first open ground 60 m from lamps, kept as a 17:00 rain case because wet cream plazas are a real glare
                Vector3 litBulb = StreetLights.Bulbs[0];
                foreach (Vector3 q in StreetLights.Bulbs) if ((q - new Vector3(37f, 6f, -200f)).sqrMagnitude < (litBulb - new Vector3(37f, 6f, -200f)).sqrMagnitude) litBulb = q;
                Vector3 litSpot = Ground(litBulb + Vector3.forward * 5f);   // inside the lamp's pool but not under the bulb itself (that spot is a blown-out white patch)
                Vector3 darkSpot = Vector3.zero, paleSpot = Vector3.zero; bool foundDark = false, foundPale = false;
                for (float r = 60f; r < 2000f && !(foundDark && foundPale); r += 30f)
                    for (int a = 0; a < 24 && !(foundDark && foundPale); a++)
                    {
                        Vector3 c = litSpot + Quaternion.Euler(0f, a * 15f, 0f) * Vector3.forward * r;
                        if (!HitSurface(c, out Surface sf, out Vector3 g)) continue;
                        if (g.y < -0.5f || g.y > 25f || NearestLamp(g) < 60f) continue;
                        if (Physics.CheckSphere(g + Vector3.up * 1.2f, 0.9f, ~0, QueryTriggerInteraction.Ignore)) continue;
                        if (!foundDark && IsAsphalt(sf)) { darkSpot = g; foundDark = true; }
                        if (!foundPale && !IsAsphalt(sf)) { paleSpot = g; foundPale = true; }
                    }
                Renderer[] myMeshes = player.GetComponentsInChildren<Renderer>();
                float noonFrame = -1f;
                // the playtest's worst frame (luma 0.089): an unlit country field at midnight, far from any lamp
                Vector3 countrySpot = DistrictSpot(District.Countryside);
                bool foundCountry = Physics.Raycast(new Vector3(countrySpot.x, 300f, countrySpot.z), Vector3.down, 400f, ~0, QueryTriggerInteraction.Ignore) && NearestLamp(countrySpot) >= 60f;
                string[] spotNames = { "lit street", "dark road", "unlit country field", "open pale ground" };
                Vector3[] spots = { litSpot, darkSpot, countrySpot, paleSpot };
                // scenarios: clear noon (the reference), clear midnight and 03:00, then rain at midnight and rain at midday
                // (Michael: rain looked "incredibly too dark"; San Andreas rain is moody but you always see your character)
                float[] hours = { 13f, 0f, 3f, 0f, 13f, 17f };
                bool[] rainy = { false, false, false, true, true, true };
                for (int sc = 0; sc < hours.Length; sc++)
                {
                    float hr = hours[sc]; bool rain = rainy[sc];
                    for (int s = 0; s < 4; s++)
                    {
                        if (s == 2 && !foundCountry) { Check("night visibility: found an unlit country spot", false, $"no ground or a lamp within 60 m at {countrySpot}"); continue; }
                        if (s == 1 && !foundDark) { Check("night visibility: found an unlit asphalt road away from the lamps", false, "no asphalt or road surface 60 m from a lamp"); continue; }
                        if (s == 3 && !foundPale) { Check("night visibility: found open pale ground away from the lamps", false, "no non-asphalt open ground 60 m from a lamp"); continue; }
                        if (hr == 13f && s != 0) continue;
                        if (hr == 17f && s == 2) continue;
                        if (hr != 17f && s == 3) continue;   // pale cream lots are a 17:00 rain case (ticket 118 glare)
                        if (Weather.Instance != null) Weather.Instance.Set(rain ? WeatherKind.Rain : WeatherKind.Clear, true);
                        game.Clock.SetHour(hr); DynamicGI.UpdateEnvironment();
                        Vector3 spot = spots[s];
                        player.Teleport(spot + Vector3.up * 0.1f, Quaternion.LookRotation(Vector3.forward));
                        yield return new WaitForSeconds(rain ? 2.0f : 0.8f);
                        Vector3 pos = player.transform.position;
                        Vector3 nEye = pos + new Vector3(0f, 2.1f, -4.6f), nAt = pos + Vector3.up * 1.1f;
                        StreetLights.UpdatePool(nEye);
                        yield return null;
                        Color[] with = RenderPixels(nEye, nAt, 320, 180);
                        foreach (Renderer r in myMeshes) r.enabled = false;
                        Color[] without = RenderPixels(nEye, nAt, 320, 180);
                        foreach (Renderer r in myMeshes) r.enabled = true;
                        int n = 0; float lp = 0f, lb = 0f, frame = 0f, sky = 0f, road = 0f, mad = 0f; int roadN = 0;
                        var playerLum = new List<float>(); int playerClipped = 0, frameClipped = 0;
                        for (int i = 0; i < with.Length; i++)
                        {
                            frame += Lum(with[i]);
                            if (Lum(with[i]) >= 0.85f) frameClipped++;   // filmic almost never reaches 0.95 on all channels; luma 0.85 is the white-blob / blown-lamp floor locked from the playtest2 stills
                            if (i < 320 * 45 && Mathf.Abs(Lum(with[i]) - Lum(without[i])) < 0.01f) { road += Lum(with[i]); roadN++; }   // bottom 25% of rows, away from the player
                            if (i >= with.Length - 320 * 30) sky += Lum(with[i]);   // top 30 rows (rows are bottom-up)
                            Color d = with[i] - without[i];
                            if (Mathf.Abs(d.r) + Mathf.Abs(d.g) + Mathf.Abs(d.b) > 0.03f)
                            {
                                n++; lp += Lum(with[i]); lb += Lum(without[i]); mad += Mathf.Abs(Lum(with[i]) - Lum(without[i]));
                                playerLum.Add(Lum(with[i]));
                                if (Lum(with[i]) >= 0.85f) playerClipped++;
                            }
                        }
                        frame /= with.Length; sky /= 320 * 30;
                        if (n > 0) { lp /= n; lb /= n; mad /= n; }
                        if (roadN > 0) road /= roadN;
                        string tag = $"{hr:00}h_{(rain ? "rain_" : "")}{(s == 0 ? "lit" : s == 1 ? "dark" : s == 2 ? "country" : "pale")}";
                        Snapshot("world_night_player_" + tag, nEye, nAt);
                        if (rain && hr == 17f && (s == 0 || s == 1)) VisibleGroundDump(tag, spot, nEye, nAt);   // measurement only: which renderers really draw the road?
                        if (rain && hr == 17f && (s == 1 || s == 3)) PlazaDump(tag, spot, nEye, nAt);   // measurement only (ticket: why the 17:00 rain pale lot stays white)
                        if (hr == 13f && !rain) { noonFrame = frame; Debug.Log($"SMOKE INFO: night visibility noon reference frame={frame:F3} player={lp:F3}"); continue; }
                        float ratio = (Mathf.Max(lp, lb) + 0.05f) / (Mathf.Min(lp, lb) + 0.05f);
                        string what = rain ? "in rain " : "";
                        if (rain)
                        {
                            // rain is moody but never murky: the road and the character read, and the picture is dimmer than a clear noon
                            float minRoad = hr >= 12f ? 0.14f : 0.06f, minFrame = hr >= 12f ? 0.20f : 0.04f;
                            Check($"at {hr:00}:00 in rain on a {spotNames[s]} the road and the whole picture are readable, not murky (road at least {minRoad:F2}, frame at least {minFrame:F2}, no darker than a clear noon allows, and never washed out white above 0.80)",
                                road >= minRoad && frame >= minFrame && (hr != 13f || frame <= noonFrame * 0.92f) && (hr < 12f || frame <= 0.80f),
                                $"road={road:F3} frame={frame:F3} noon clear={noonFrame:F3}");
                        }
                        Check($"at {hr:00}:00 {what}on a {spotNames[s]} you can see your character: lit (mean at least 0.16) and standing out from what is behind (pixels differ from the view behind by 0.08+ on average)",
                            n >= 300 && lp >= 0.16f && mad >= 0.08f,
                            $"player pixels={n} (min 300) player brightness={lp:F3} background={lb:F3} mean pixel difference={mad:F3} (min 0.08) ratio={ratio:F2} spot={spot} nearest lamp={NearestLamp(spot):F0} m");
                        if (hr < 12f && playerLum.Count >= 300)
                        {
                            // P2-4 (playtest2): the player read as a glowing white blob. A character with real shading has a highlight that is
                            // not clipped and a clear step from its lit side to its shaded side.
                            playerLum.Sort();
                            float pHi = playerLum[(int)(playerLum.Count * 0.95f)], pLo = playerLum[(int)(playerLum.Count * 0.10f)];
                            float clipShare = playerClipped / (float)playerLum.Count, frameClip = frameClipped / (float)with.Length;
                            Check($"at {hr:00}:00 {what}on a {spotNames[s]} the character is shaded, not a white blob (brightest 5% under 0.85, under 3% of the character clipped white, lit-to-shade step 0.12 to 0.65) and lamps do not bloom the frame white (under 2% clipped)",
                                pHi <= 0.85f && clipShare <= 0.03f && pHi - pLo >= 0.12f && pHi - pLo <= 0.65f && frameClip <= 0.02f,
                                $"player highlight p95={pHi:F3} (max 0.85) shade p10={pLo:F3} step={pHi - pLo:F3} (0.12..0.65) clipped player={clipShare:P1} (max 3%) clipped frame={frameClip:P1} (max 2%)");
                        }
                        if (hr < 12f) Check($"at {hr:00}:00 {what}on a {spotNames[s]} it still looks like night (frame under 60% of noon and under 0.30, sky under 0.22)",
                            noonFrame > 0f && frame <= noonFrame * 0.6f && frame <= 0.30f && sky <= 0.22f,
                            $"frame={frame:F3} noon={noonFrame:F3} sky={sky:F3}");
                    }
                }
                game.Clock.SetHour(nHour); if (Weather.Instance != null) Weather.Instance.Set(nWeather, true);
            }
            else Debug.Log("SMOKE INFO: night visibility not checked (post effects off or no lamps)");
            skip_world_night: ;
            if (!Sec("world.look")) goto skip_world_look;
            if (game.Clock != null && Weather.Instance != null && PostFX.Instance != null && PostFX.Instance.Active)
            {
                // Gap 10 (playtest2): the daytime look was grey and flat. Mid-afternoon needs a warm, lower key light with long shadows, turf that
                // is not one even green, brick that does not tile like wallpaper, and kerbs dressed with props.
                WeatherKind lWeather = Weather.Instance.Current; float lHour = game.Clock.hour;
                Weather.Instance.Set(WeatherKind.Clear, true); game.Clock.SetHour(14f); DynamicGI.UpdateEnvironment();
                for (int i = 0; i < 4; i++) yield return null;
                Light key = game.Clock.sun;
                if (key != null)
                {
                    float elev = Mathf.Asin(Mathf.Clamp(-key.transform.forward.y, -1f, 1f)) * Mathf.Rad2Deg;
                    float shadow = 1.8f / Mathf.Tan(Mathf.Max(elev, 1f) * Mathf.Deg2Rad);
                    float warm = key.color.r / Mathf.Max(0.02f, key.color.b);
                    Check("at 14:00 the sun is a warm, lower key light with long shadows (30 to 52 degrees up so a 1.8 m person casts 1.4 m or more, red over blue 1.45 or more)",
                        elev >= 30f && elev <= 52f && shadow >= 1.4f && warm >= 1.45f,
                        $"sun elevation={elev:F1} deg shadow of a 1.8 m person={shadow:F2} m sun red/blue={warm:F2} colour={key.color} intensity={key.intensity:F2}");
                }
                Vector3 sEye = new Vector3(37f, 2.2f, -200f), sLook = new Vector3(37f, 12f, 0f);
                Color afternoon = MeanColour(sEye, sLook, out _);
                Snapshot("world_look_14h_street", sEye, sLook);
                float aWarm = afternoon.r / Mathf.Max(0.01f, afternoon.b);
                Check("at 14:00 the street picture is warm, not grey (red over blue 1.45 or more)", aWarm >= 1.45f, $"mean rgb={afternoon} red/blue={aWarm:F2}");

                // turf: not one even green. Block-by-block brightness over a lawn view varies by 7% or more.
                Vector3 spawnLawn = game.City != null ? game.City.PlayerSpawn : Vector3.zero;
                Vector3 lawnEye = new Vector3(spawnLawn.x + 14f, 9f, spawnLawn.z - 14f), lawnAt = new Vector3(spawnLawn.x + 14f, 0f, spawnLawn.z + 4f);
                Color[] lawn = RenderPixels(lawnEye, lawnAt, 320, 180, true);
                Snapshot("world_look_14h_lawn", lawnEye, lawnAt);
                // chromatic, not luma: the even plasticky lawn in playtest2 already had ~29% luma CV from blade shadows, so an 8% luma bar would pass it.
                // locked bar: std of block-mean (green-red) >= 0.05 (that still measured 0.031).
                float lawnChroma = MacroChroma(lawn, 320, 180, c => c.g > c.r * 1.05f && c.g > c.b * 1.15f, c => c.g - c.r, out int lawnBlocks);
                {
                    // info only: which ground material is under the lawn view and how its detail map is tiled
                    if (Physics.Raycast(lawnAt + Vector3.up * 20f, Vector3.down, out RaycastHit lh, 60f, ~0, QueryTriggerInteraction.Ignore))
                    {
                        Renderer lr = lh.collider.GetComponentInParent<Renderer>(); WorldBuilder.MaterialOfCollider(lh.collider, out Material lm);
                        Debug.Log($"SMOKE INFO: lawn ground under view: collider {lh.collider.name} renderer {(lr != null ? lr.name : "none")} material {(lm != null ? lm.name : "none")} detail {(lm != null && lm.HasProperty("_DetailAlbedoMap") && lm.GetTexture("_DetailAlbedoMap") != null ? lm.GetTexture("_DetailAlbedoMap").name + " scale " + lm.GetTextureScale("_DetailAlbedoMap") : "none")}");
                    }
                }
                if (GrassRenderer.Instance != null)
                {
                    // info only (which layer does the lawn probe really see?): the same view with the instanced blades switched off shows the bare ground texture alone
                    GrassRenderer.Instance.enabled = false;
                    Color[] bare = RenderPixels(lawnEye, lawnAt, 320, 180, true);
                    GrassRenderer.Instance.enabled = true;
                    float bareChroma = MacroChroma(bare, 320, 180, c => c.g > c.r * 1.05f && c.g > c.b * 1.15f, c => c.g - c.r, out int bareBlocks);
                    float dl = 0f; for (int i = 0; i < bare.Length; i++) dl += Mathf.Abs((bare[i].r * 0.299f + bare[i].g * 0.587f + bare[i].b * 0.114f) - (lawn[i].r * 0.299f + lawn[i].g * 0.587f + lawn[i].b * 0.114f)); dl /= bare.Length;
                    Debug.Log($"SMOKE INFO: lawn probe layers: with blades (g-r) std={lawnChroma:F3} over {lawnBlocks} blocks; blades off std={bareChroma:F3} over {bareBlocks} blocks; mean luma change when blades are removed={dl:F3}");
                }
                Check("turf is broken up: patches of lush, dry and worn grass, not one even green (block green-minus-red spreads 0.05 or more over at least 8 lawn blocks)",
                    lawnBlocks >= 8 && lawnChroma >= 0.05f, $"lawn (g-r) std={lawnChroma:F3} (min 0.05) over {lawnBlocks} lawn blocks");

                // brick: seen face-on. WorldBuilder.Merge destroys every wall's own renderer and keeps only its collider (the merged
                // "x,z" mesh is one renderer per square, so aiming at its bounds found nothing and reading its triangles found no walls
                // either). Merge remembers each collider's material. The old size cut (y>=6 and max(x,z)>=10) is a detector bug:
                // ticket 186 found 55 FacadeBrick part-colliders and 0 "big" ones, because Hood/suburb brick houses are 3.4 or 6.2 m
                // tall and about 8.5–10.5 m wide (WorldBuilder.Districts.cs). The 0.04 / 8-block / 2-wall bar is unchanged. The new
                // cut accepts a one-storey house or walk-up (y>=3.2, max(x,z)>=6) and still drops chimneys (0.95 m) and bays (~3 m).
                var brickCols = new List<KeyValuePair<float, Collider>>(); int brickAll = 0, brickOldCut = 0;
                int nYlt34 = 0, nY34to62 = 0, nYge62 = 0, nMaxlt6 = 0, nMax6to10 = 0, nMaxge10 = 0;
                foreach (var kv in WorldBuilder.MergedParts)
                {
                    if (kv.Key == null || kv.Value == null || !Prims.SurfaceOf(kv.Value, out Surface bsf) || bsf != Surface.FacadeBrick) continue;
                    brickAll++;
                    Bounds bb = kv.Key.bounds;
                    float y = bb.size.y, xz = Mathf.Max(bb.size.x, bb.size.z);
                    if (y < 3.4f) nYlt34++; else if (y < 6.2f) nY34to62++; else nYge62++;
                    if (xz < 6f) nMaxlt6++; else if (xz < 10f) nMax6to10++; else nMaxge10++;
                    if (y >= 6f && xz >= 10f) brickOldCut++;
                    if (y < 3.2f || xz < 6f) continue;
                    brickCols.Add(new KeyValuePair<float, Collider>(Vector3.Distance(bb.center, spawnLawn), kv.Key));
                }
                Debug.Log($"[PalmCity] brick size histogram: {brickAll} FacadeBrick colliders; y:<3.4={nYlt34} 3.4–6.2={nY34to62} >=6.2={nYge62}; max(x,z):<6={nMaxlt6} 6–10={nMax6to10} >=10={nMaxge10}; old cut (y>=6 and max>=10)={brickOldCut}; new cut (y>=3.2 and max>=6)={brickCols.Count}");
                brickCols.Sort((p, q) => p.Key.CompareTo(q.Key));
                var brickStd = new List<float>(); var brickSeen = new List<Vector3>(); int brickTried = 0; string brickLog = "";
                foreach (var bc in brickCols)
                {
                    if (brickStd.Count >= 6 || brickTried >= 40) break;
                    Bounds bb = bc.Value.bounds;
                    bool near = false; foreach (Vector3 sn in brickSeen) if ((sn - bb.center).sqrMagnitude < 15f * 15f) near = true;
                    if (near) continue;
                    if (BrickFaceProbe(bc.Value, out float bm, out int bl, out string blog, out bool bcam, out Vector3 bwcam, out Vector3 bface))
                    {
                        brickTried++;
                        brickLog += blog;
                        brickSeen.Add(bb.center);
                        if (bl >= 8) { brickStd.Add(bm); if (brickStd.Count == 1) Snapshot("world_look_14h_brick", bwcam, bface); }
                    }
                }
                brickStd.Sort(); float brickMedian = brickStd.Count > 0 ? brickStd[brickStd.Count / 2] : 0f;
                Check("brick does not tile like wallpaper (block red-minus-blue spreads 0.04 or more, median of at least 2 real brick walls with 8 or more brick blocks each, seen face-on)",
                    brickStd.Count >= 2 && brickMedian >= 0.04f, $"brick (r-b) median std={brickMedian:F3} (min 0.04) over {brickStd.Count} walls with 8+ blocks; {brickAll} brick colliders, old cut {brickOldCut}, new cut {brickCols.Count}, tried {brickTried}:{brickLog}");

                // root cause of "0 brick walls": GlowVariant made an unregistered material copy for every styled facade, so SurfaceOf was false for it
                // (the part kept its collider but lost its surface identity). Every glow copy of a SURFACE material must keep that surface.
                // (Ticket 213 read "238 of 251 known": the 13 misses were lit shop-sign materials, which are not wall surfaces and never had one.
                // The predicate now looks only at glow copies of materials that do have a surface, and controls below prove it still fails the old build.)
                {
                    bool realKeeps = GlowCopiesKeepSurface(Prims.GlowCopies, out string keepWhy, out int keepN, out int keepBrick);
                    Check("every glow copy of a wall surface keeps its surface after styling (glow copies are registered, so brick walls are still brick to the probe)",
                        realKeeps && keepN > 0 && keepBrick > 0, $"{keepWhy}; wall glow copies checked={keepN} of which brick={keepBrick}");
                    // controls: the OLD build (an unregistered copy of a brick material) must fail; a registered copy, and a sign-like pair with no
                    // surface at all, must pass (signs are ignored, not counted)
                    Material brickSrc = null;
                    foreach (var kv in Prims.GlowCopies)
                        if (Prims.SurfaceOf(kv.Value, out Surface bs) && bs == Surface.FacadeBrick) { brickSrc = kv.Value; break; }
                    if (brickSrc != null)
                    {
                        var oldCopy = new Material(brickSrc) { name = "control old unregistered glow copy" };
                        var newCopy = Prims.CopyOf(brickSrc, "control registered glow copy");
                        var signSrc = new Material(brickSrc) { name = "control sign source" };
                        var signCopy = new Material(signSrc) { name = "control sign copy" };
                        bool oldFails = !GlowCopiesKeepSurface(new[] { new KeyValuePair<Material, Material>(oldCopy, brickSrc) }, out string oldWhy, out _, out _);
                        bool newPasses = GlowCopiesKeepSurface(new[] { new KeyValuePair<Material, Material>(newCopy, brickSrc) }, out string newWhy, out int nn, out _) && nn == 1;
                        bool signIgnored = GlowCopiesKeepSurface(new[] { new KeyValuePair<Material, Material>(signCopy, signSrc) }, out string signWhy, out int sn, out _) && sn == 0;
                        Check("facade-surface controls: an unregistered glow copy of brick (the old build) fails, a registered one passes, and a lit-sign copy with no surface is ignored",
                            oldFails && newPasses && signIgnored, $"old build fails={oldFails} ({oldWhy}); registered passes={newPasses} ({newWhy}); sign ignored={signIgnored} ({signWhy})");
                    }
                    else Check("facade-surface controls: a brick glow copy exists to build the controls from", false, "no glow copy of a brick material found");
                }

                Check("sidewalks are lived in: litter, bag piles beside bins and flyers on poles are placed along the streets (at least 1500 pieces, 20 bag piles, 20 flyers)",
                    StreetGrit.Placed >= 1500 && StreetGrit.BagPiles >= 20 && StreetGrit.Flyers >= 20, $"litter pieces={StreetGrit.Placed} bag piles={StreetGrit.BagPiles} flyers={StreetGrit.Flyers}");
                Check("avenue walls carry wheat-pasted posters and graffiti at street level (invented 90s bills and tags, no real brands)",
                    StreetGrit.WallPosters >= 200 && StreetGrit.AvenueTags >= 40,
                    $"wall posters={StreetGrit.WallPosters} (min 200) avenue tags={StreetGrit.AvenueTags} (min 40)");
                // controls for the size cut and the bar, run on two walls built here (9 x 4 x 9 m, a one-storey brick house's size, which the old
                // y>=6 / max>=10 cut threw away): the real brick material must pass the same probe, and the same brick colour on a flat, untextured
                // wall must still fail it. Both walls stand in the open country field and are removed straight after.
                {
                    var ctrlRoot = new GameObject("Brick Controls").transform;
                    Color brickC = new Color(0.55f, 0.30f, 0.22f);
                    foreach (var wl in HouseStyle.Walls) if (wl.kind == HouseStyle.WallKind.Brick) { brickC = wl.color; break; }
                    // the fixed spot in the country field was never seen in tickets 213 and 219 (a ray from 11 m out hit something else first, or the
                    // ground there is not at y=0), so each wall goes on open ground found by a search: flat ground, 36 x 10 x 36 m of free air around it
                    Vector3 spotA = FindOpenGround(game.City != null ? game.City.PlayerSpawn : Vector3.zero, Vector3.zero, out string spotWhyA);
                    // the 9 x 4 x 9 m house is what the size cut is proven on; the material probe then looks at a 26 x 16 x 6 m wall of the same two materials, which fills the
                    // 60 degree view from 11 m (a 9 m house fills a quarter of it, and the beach sand around it was counted as brick-coloured blocks: flat std 0.096 at ticket 223)
                    Vector3 spotB = spotA; string spotWhyB = "same ground, one wall at a time";
                    GameObject house = Prims.Box("Control 9x4x9 house", ctrlRoot, spotA + new Vector3(0f, 2.1f, 0f), new Vector3(9f, 4f, 9f), brickC, true, Surface.FacadeBrick);
                    GameObject flatWall = Prims.Box("Control flat brick-coloured wall", ctrlRoot, spotA + new Vector3(0f, 8.1f, 0f), new Vector3(26f, 16f, 6f), brickC, true, Surface.Plain);
                    GameObject realWall = Prims.Box("Control brick wall", ctrlRoot, spotB + new Vector3(0f, 8.1f, 0f), new Vector3(26f, 16f, 6f), brickC, true, Surface.FacadeBrick,
                        Mathf.Max(2f, Mathf.Round(26f / 3.4f)) / Prims.FacadeWindows, Mathf.Max(1f, Mathf.Round(16f / 3.2f)) / Prims.FacadeWindows);
                    // colliders made this frame report empty bounds and are invisible to raycasts until physics syncs (ticket 213: size 0, nothing seen)
                    flatWall.SetActive(false); realWall.SetActive(false); Physics.SyncTransforms();
                    Bounds fb = house.GetComponent<Collider>().bounds;
                    bool cutAcceptsBoth = fb.size.y >= 3.2f && Mathf.Max(fb.size.x, fb.size.z) >= 6f;
                    bool oldCutAccepts = fb.size.y >= 6f && Mathf.Max(fb.size.x, fb.size.z) >= 10f;
                    house.SetActive(false);
                    flatWall.SetActive(true); Physics.SyncTransforms();
                    bool flatSeen = BrickFaceProbe(flatWall.GetComponent<Collider>(), out float flatStd, out int flatBlocks, out string flatLog, out bool _, out Vector3 _, out Vector3 _, 3f);
                    flatWall.SetActive(false); realWall.SetActive(true); Physics.SyncTransforms();
                    bool realSeen = BrickFaceProbe(realWall.GetComponent<Collider>(), out float realStd, out int realBlocks, out string realLog, out bool _, out Vector3 _, out Vector3 _, 3f);
                    Object.Destroy(ctrlRoot.gameObject);
                    Check("brick probe controls: the new size cut accepts a 9 x 4 x 9 m house (the old cut did not), the real brick material passes the unchanged 0.04 bar, and the same colour flat and untextured still fails it",
                        cutAcceptsBoth && !oldCutAccepts && realSeen && realBlocks >= 8 && realStd >= 0.04f && flatSeen && (flatBlocks < 8 || flatStd < 0.04f),
                        $"[control spots: flat {spotWhyA}; real {spotWhyB}] new cut accepts={cutAcceptsBoth} old cut accepts={oldCutAccepts}; real brick seen={realSeen} blocks={realBlocks} std={realStd:F3} (min 0.04); flat seen={flatSeen} blocks={flatBlocks} std={flatStd:F3} (must stay under 0.04 or under 8 blocks){realLog}{flatLog}");
                }

                // kerbside props: parking meters, mail boxes and rubbish dress the downtown kerbs, so a still is not a blank pavement
                int meters = 0, mailboxes = 0, rubbish = 0;
                foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
                {
                    if (t.name == "Parking Meter") meters++;
                    else if (t.name == "Mail Box") mailboxes++;
                    else if (t.name == "Rubbish Bags") rubbish++;
                }
                Check("kerbs are dressed with props: at least 30 parking meters, 8 mail boxes and 8 rubbish piles downtown",
                    meters >= 30 && mailboxes >= 8 && rubbish >= 8, $"parking meters={meters} (min 30) mail boxes={mailboxes} (min 8) rubbish piles={rubbish} (min 8)");

                Weather.Instance.Set(lWeather, true); game.Clock.SetHour(lHour);
            }
            else Debug.Log("SMOKE INFO: daytime look not checked (post effects off)");
            skip_world_look: ;
            if (!Sec("world.downtown")) goto skip_world_downtown;
            if (CityBuilder.PlazaSpots.Count > 0)
            {
                Vector3 pz = CityBuilder.PlazaSpots[0];
                Snapshot("world_downtown_plaza", pz + new Vector3(-14f, 2f, -14f), pz + new Vector3(0f, 6f, 0f));
            }
            if (CityBuilder.GarageSpots.Count >= 2)
                Snapshot("world_downtown_garage", CityBuilder.GarageSpots[0], CityBuilder.GarageSpots[1]);
            Snapshot("world_district_downtown", new Vector3(37f, 2.2f, -200f), new Vector3(37f, 40f, 0f));
            skip_world_downtown: ;
        }

#if UNITY_EDITOR
        /// <summary>Renders the view and measures how much of the open water's detail (bottom-left 128 px block, left of the
        /// bridge) sits in one spatial frequency: the strongest peak of the windowed 2D power spectrum over the total.
        /// Repeating stripes or moire make one sharp peak (the old sea scored 0.13-0.16); natural water spreads it out.</summary>
        /// <summary>Fraction of pixels whose brightness changes by more than 6% between the game's draw distance and
        /// a forced lodBias of 40 (everything drawn), seen from one spot. Small means nothing pops in at that view.</summary>
        float PopInScore(Vector3 from, Vector3 at, out string why)
        {
            why = "no camera";
            Camera cam = Camera.main;
            if (cam == null) return -1f;
            const int W = 640, H = 360;
            float oldBias = QualitySettings.lodBias;
            Vector3 oldPos = cam.transform.position; Quaternion oldRot = cam.transform.rotation; RenderTexture oldTarget = cam.targetTexture;
            var rt = new RenderTexture(W, H, 24);
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            try
            {
                cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from));
                cam.targetTexture = rt;
                Color[][] shots = new Color[2][];
                for (int pass = 0; pass < 2; pass++)
                {
                    QualitySettings.lodBias = pass == 0 ? oldBias : 40f;
                    Weather.Instance?.EnsureApplied();   // the stills must show the weather the player sees (see sky_gap_check_proof.md)
                    cam.Render();
                    RenderTexture.active = rt;
                    tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
                    shots[pass] = tex.GetPixels();
                }
                int changed = 0;
                for (int i = 0; i < shots[0].Length; i++)
                    if (Mathf.Abs(shots[0][i].grayscale - shots[1][i].grayscale) > 0.06f) changed++;
                float frac = changed / (float)shots[0].Length;
                why = $"from {from:F0}: {frac * 100f:F2}% of pixels pop (lodBias {oldBias})";
                return frac;
            }
            finally
            {
                QualitySettings.lodBias = oldBias;
                cam.transform.SetPositionAndRotation(oldPos, oldRot);
                cam.targetTexture = oldTarget;
                RenderTexture.active = null;
                Destroy(tex);
                rt.Release();
            }
        }

#endif
        /// <summary>Counts pairs of vertical triangles from different renderers or materials that lie in the same plane (to
        /// 3 mm) and overlap by more than 0.05 m2, within radius of centre: surfaces that z-fight. Names the worst ten.</summary>
        static int ZFightPairs(Vector3 centre, float radius, out string why)
        {
            var planes = new Dictionary<(int, int, int, int), List<(int owner, Vector2 min, Vector2 max, string name)>>();
            var owners = new Dictionary<Transform, int>();
            int owner = 0;
            foreach (MeshRenderer mr in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (!mr.enabled || mr.sharedMaterial == null) continue;
                if ((mr.bounds.ClosestPoint(centre) - centre).sqrMagnitude > radius * radius) continue;
                var mf = mr.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable) continue;
                if (mr.sharedMaterial.renderQueue >= 2450) continue;   // cut-out leaves and transparent glass do not z-fight the same way
                Mesh m = mf.sharedMesh;
                Vector3[] v = m.vertices; int[] tri = m.triangles;
                Matrix4x4 w = mr.localToWorldMatrix;
                string name = mr.name + " [" + mr.sharedMaterial.name + "]";
                Transform root = mr.transform;
                while (root.parent != null && root.name != "Shopfront" && !root.name.StartsWith("Building") && root.name != "Shops" && root.name != "Ground Core")
                    root = root.parent;
                if (!owners.TryGetValue(root, out int thisOwner)) { thisOwner = ++owner; owners[root] = thisOwner; }
                else { /* already unique per module */ }
                for (int i = 0; i + 2 < tri.Length; i += 3)
                {
                    Vector3 p0 = w.MultiplyPoint3x4(v[tri[i]]), p1 = w.MultiplyPoint3x4(v[tri[i + 1]]), p2 = w.MultiplyPoint3x4(v[tri[i + 2]]);
                    Vector3 cen = (p0 + p1 + p2) / 3f;
                    if ((cen - centre).sqrMagnitude > radius * radius) continue;
                    Vector3 n = Vector3.Cross(p1 - p0, p2 - p0);
                    float area = n.magnitude * 0.5f;
                    if (area < 0.02f) continue;
                    n /= area * 2f;
                    if (Mathf.Abs(n.y) > 0.1f) continue;   // walls only
                    var key = (Mathf.RoundToInt(n.x * 200f), Mathf.RoundToInt(n.y * 200f), Mathf.RoundToInt(n.z * 200f), Mathf.RoundToInt(Vector3.Dot(n, p0) / 0.003f));
                    Vector3 u = Vector3.Cross(Vector3.up, n).normalized;
                    Vector2 q0 = new Vector2(Vector3.Dot(p0, u), p0.y), q1 = new Vector2(Vector3.Dot(p1, u), p1.y), q2 = new Vector2(Vector3.Dot(p2, u), p2.y);
                    if (!planes.TryGetValue(key, out var list)) planes[key] = list = new List<(int, Vector2, Vector2, string)>();
                    list.Add((thisOwner, Vector2.Min(q0, Vector2.Min(q1, q2)), Vector2.Max(q0, Vector2.Max(q1, q2)), name));
                }
            }
            int pairs = 0;
            var worst = new List<(float area, string what)>();
            foreach (var list in planes.Values)
            {
                if (list.Count < 2 || list.Count > 4000) continue;
                for (int i = 0; i < list.Count; i++)
                    for (int j = i + 1; j < list.Count; j++)
                    {
                        if (list[i].owner == list[j].owner) continue;
                        Vector2 lo = Vector2.Max(list[i].min, list[j].min), hi = Vector2.Min(list[i].max, list[j].max);
                        float ov = Mathf.Max(0f, hi.x - lo.x) * Mathf.Max(0f, hi.y - lo.y);
                        if (ov < 0.05f) continue;
                        pairs++;
                        if (worst.Count < 40) worst.Add((ov, $"{list[i].name} x {list[j].name} {ov:F1}m2 at u={lo.x:F1} y={lo.y:F1}"));
                    }
            }
            worst.Sort((x, y) => y.area.CompareTo(x.area));
            why = "";
            for (int i = 0; i < Mathf.Min(10, worst.Count); i++) why += " | " + worst[i].what;
            if (pairs > 0) Debug.Log("SMOKE INFO: z-fight pairs on the drive street:" + why);
            return pairs;
        }

        /// <summary>One rendered view (post effects included) as pixels, bottom row first.</summary>
        /// <summary>Sky-gap contrast of a view (proof and bar: Tools notes sky_gap_check_proof.md). The sky pixels are the ones that follow the camera background (black vs white render);
        /// the value is the median over sky/non-sky boundary pairs of (surface luma - sky luma) / surface luma, the surface read 2 px beyond the rim.
        /// Positive = the sky is a darker cut-out against the buildings beside it (the dark tower-shaped hole); a real sky behind fogged towers is level or brighter.</summary>
        float SkyGapContrast(Vector3 eye, Vector3 look, out float area)
        {
            area = 0f;
            Camera gcam = Camera.main;
            if (gcam == null) return 0f;
            const int W = 320, H = 180;
            Color[] a = RenderPixels(eye, look, W, H);
            // sky = the pixels that follow the camera background: the same view drawn on a black and on a white background (nothing else changes), so a sky that is itself near black is still found
            CameraClearFlags oldFlags = gcam.clearFlags; Color oldBg = gcam.backgroundColor;
            gcam.clearFlags = CameraClearFlags.SolidColor;
            gcam.backgroundColor = Color.black; Color[] kb = RenderPixels(eye, look, W, H);
            gcam.backgroundColor = Color.white; Color[] wb = RenderPixels(eye, look, W, H);
            gcam.clearFlags = oldFlags; gcam.backgroundColor = oldBg;
            float[] la = new float[W * H]; bool[] isSky = new bool[W * H]; int skyN = 0;
            for (int i = 0; i < la.Length; i++)
            {
                la[i] = a[i].r * 0.2126f + a[i].g * 0.7152f + a[i].b * 0.0722f;
                float lk = kb[i].r * 0.2126f + kb[i].g * 0.7152f + kb[i].b * 0.0722f;
                float lw = wb[i].r * 0.2126f + wb[i].g * 0.7152f + wb[i].b * 0.0722f;
                isSky[i] = lw - lk > 0.5f;   // (walls26: the old 'goes black at zero exposure' mask never saw a near-black sky: the stormy-dusk hole read as a tower and passed)
                if (isSky[i]) skyN++;
            }
            area = skyN / (float)(W * H);
            if (area < 0.005f) return 0f;
            var drops = new System.Collections.Generic.List<float>();
            int[] dx = { 1, -1, 0, 0 }, dy = { 0, 0, 1, -1 };
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    if (!isSky[y * W + x]) continue;
                    for (int k = 0; k < 4; k++)
                    {
                        int x2 = x + dx[k], y2 = y + dy[k];
                        if (x2 < 0 || x2 >= W || y2 < 0 || y2 >= H || isSky[y2 * W + x2]) continue;
                        int x3 = Mathf.Clamp(x2 + dx[k], 0, W - 1), y3 = Mathf.Clamp(y2 + dy[k], 0, H - 1);
                        float ln = la[y3 * W + x3];
                        drops.Add((ln - la[y * W + x]) / Mathf.Max(ln, 0.05f));
                    }
                }
            if (drops.Count == 0) return 0f;
            drops.Sort();
            return drops[drops.Count / 2];
        }

        Color[] RenderPixels(Vector3 from, Vector3 at, int W, int H, bool blades = false)
        {
            Camera cam = Camera.main;
            if (cam == null) return new Color[W * H];
            if (blades && GrassRenderer.Instance != null) GrassRenderer.Instance.DrawFor(from, cam);   // the blades are queued in LateUpdate, which a mid-frame cam.Render() never sees
            Vector3 oldPos = cam.transform.position; Quaternion oldRot = cam.transform.rotation; RenderTexture oldTarget = cam.targetTexture;
            var rt = new RenderTexture(W, H, 24);
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            try
            {
                cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from));
                cam.targetTexture = rt;
                Weather.Instance?.EnsureApplied();   // the stills must show the weather the player sees (see sky_gap_check_proof.md)
                cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
                return tex.GetPixels();
            }
            finally
            {
                cam.transform.SetPositionAndRotation(oldPos, oldRot);
                cam.targetTexture = oldTarget;
                RenderTexture.active = null;
                Destroy(tex);
                rt.Release();
            }
        }

        /// <summary>Measurement only (no check): the 17:00 rain road ablations hit a ground collider with no renderer, so they never changed the picture. This finds the
        /// renderers whose bounds hold the ground point in front of the camera (the surfaces really drawn there), logs material, shader, wet-list membership and colour,
        /// then re-renders with their colour x0.4 and x1.6 and their smoothness 0 to show which one carries the road brightness. Everything is restored.</summary>
        void VisibleGroundDump(string tag, Vector3 spot, Vector3 eye, Vector3 at)
        {
            float Lm(Color c) => c.r * 0.2126f + c.g * 0.7152f + c.b * 0.0722f;
            Vector3 fwd = (at - eye).normalized;
            var pts = new List<Vector3>();
            for (float dd = 3f; dd <= 12f; dd += 3f) { Vector3 q = eye + new Vector3(fwd.x, 0f, fwd.z).normalized * dd; pts.Add(new Vector3(q.x, 0.02f, q.z)); }
            var rends = new List<Renderer>();
            foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (!r.enabled || r is ParticleSystemRenderer || r.GetComponentInParent<PlayerController>() != null) continue;
                Bounds b = r.bounds; if (b.size.y > 1.5f) continue;   // only thin, flat things: roads, pavements, ground
                foreach (Vector3 q in pts) if (b.Contains(q) || (Mathf.Abs(q.x - b.center.x) < b.extents.x && Mathf.Abs(q.z - b.center.z) < b.extents.z && Mathf.Abs(q.y - b.max.y) < 0.3f)) { rends.Add(r); break; }
            }
            Debug.Log($"SMOKE INFO: VISGROUND {tag}: {rends.Count} thin renderers cover the ground ahead of the camera");
            var seen = new HashSet<Material>();
            int shown = 0;
            foreach (Renderer r in rends)
            {
                Material m = r.sharedMaterial; if (m == null || !seen.Add(m) || shown++ >= 10) continue;
                int wet = -1; for (int k = 0; k < Prims.WetMaterials.Count; k++) if (Prims.WetMaterials[k].mat == m) { wet = k; break; }
                Debug.Log($"SMOKE INFO: VISGROUND {tag}: {r.name} (parent {(r.transform.parent != null ? r.transform.parent.name : "-")}) material={m.name} shader={m.shader.name} inWetList={wet >= 0} color lum={(m.HasProperty("_Color") ? Lm(m.color) : -1f):F3} gloss={(m.HasProperty("_Glossiness") ? m.GetFloat("_Glossiness") : -1f):F2} queue={m.renderQueue} bounds={r.bounds.size.x:F0}x{r.bounds.size.y:F2}x{r.bounds.size.z:F0}");
            }
            float Ground(Color[] px) { float g = 0f; for (int i = 0; i < 320 * 45; i++) g += Lm(px[i]); return g / (320 * 45); }
            float baseG = Ground(RenderPixels(eye, at, 320, 180));
            var mats = new List<Material>(seen);
            var colors = new List<Color>(); var glosses = new List<float>();
            foreach (Material m in mats) { colors.Add(m.HasProperty("_Color") ? m.color : Color.white); glosses.Add(m.HasProperty("_Glossiness") ? m.GetFloat("_Glossiness") : 0f); }
            for (int i = 0; i < mats.Count; i++) if (mats[i].HasProperty("_Color")) mats[i].color = colors[i] * 0.4f;
            float dark = Ground(RenderPixels(eye, at, 320, 180));
            for (int i = 0; i < mats.Count; i++) if (mats[i].HasProperty("_Color")) mats[i].color = new Color(Mathf.Min(1f, colors[i].r * 1.6f), Mathf.Min(1f, colors[i].g * 1.6f), Mathf.Min(1f, colors[i].b * 1.6f), colors[i].a);
            float bright = Ground(RenderPixels(eye, at, 320, 180));
            for (int i = 0; i < mats.Count; i++) { if (mats[i].HasProperty("_Color")) mats[i].color = colors[i]; if (mats[i].HasProperty("_Glossiness")) mats[i].SetFloat("_Glossiness", 0f); }
            float flat = Ground(RenderPixels(eye, at, 320, 180));
            for (int i = 0; i < mats.Count; i++) if (mats[i].HasProperty("_Glossiness")) mats[i].SetFloat("_Glossiness", glosses[i]);
            Debug.Log($"SMOKE INFO: VISGROUND {tag}: ground(bottom 45 rows) baseline={baseG:F3} albedo x0.4={dark:F3} albedo x1.6={bright:F3} gloss 0={flat:F3} (materials ablated={mats.Count})");
        }

        /// <summary>Measurement only: what is the surface under the 17:00 rain shot and where does its brightness come from?
        /// Logs the hit surface (material, shader, wet-list membership, albedo before/after the wet pass, gloss) and the
        /// lighting/post state, then re-renders the same 320x180 view with one factor switched off at a time and logs the mean
        /// of the ground rows (bottom 45) and of the whole frame. Everything is restored. No check is affected.</summary>
        void PlazaDump(string tag, Vector3 spot, Vector3 eye, Vector3 at)
        {
            float Lm(Color c) => c.r * 0.2126f + c.g * 0.7152f + c.b * 0.0722f;
            string hitInfo = "no hit";
            Renderer gr = null; Material gm = null;
            RaycastHit h = default; bool gotHit = false;
            foreach (RaycastHit rh in Physics.RaycastAll(new Vector3(spot.x, 300f, spot.z), Vector3.down, 400f, ~0, QueryTriggerInteraction.Ignore))
                if (rh.collider.GetComponentInParent<PlayerController>() == null && (!gotHit || rh.distance < h.distance)) { h = rh; gotHit = true; }   // the player stands on the spot: skip its collider
            if (gotHit)
            {
                gr = h.collider.GetComponent<Renderer>() ?? h.collider.GetComponentInParent<Renderer>();
                WorldBuilder.MaterialOfCollider(h.collider, out gm);
                string path = h.collider.name; Transform t = h.collider.transform.parent; for (int k = 0; k < 3 && t != null; k++, t = t.parent) path = t.name + "/" + path;
                bool known = gm != null && Prims.SurfaceOf(gm, out Surface sf0);
                Surface sf1 = Surface.Plain; if (gm != null) Prims.SurfaceOf(gm, out sf1);
                int wetIdx = -1; Color orig = Color.clear; float origSmooth = 0f;
                if (gm != null) for (int k = 0; k < Prims.WetMaterials.Count; k++) if (Prims.WetMaterials[k].mat == gm) { wetIdx = k; orig = Prims.WetMaterials[k].color; origSmooth = Prims.WetMaterials[k].smooth; break; }
                hitInfo = $"collider={h.collider.GetType().Name} path={path} renderer={(gr != null ? gr.GetType().Name : "none")} material={(gm != null ? gm.name : "none")} shader={(gm != null ? gm.shader.name : "-")}" +
                          $" generatedSurface={(known ? sf1.ToString() : "NOT a Prims material")} inWetList={(wetIdx >= 0)}" +
                          (gm != null ? $" colorNow=({gm.color.r:F2},{gm.color.g:F2},{gm.color.b:F2}) lumNow={Lm(gm.color):F3}" : "") +
                          (wetIdx >= 0 ? $" colorOrig=({orig.r:F2},{orig.g:F2},{orig.b:F2}) lumOrig={Lm(orig):F3} smoothOrig={origSmooth:F2}" : "") +
                          (gm != null && gm.HasProperty("_Glossiness") ? $" glossNow={gm.GetFloat("_Glossiness"):F2}" : "") +
                          (gm != null && gm.HasProperty("_Metallic") ? $" metallic={gm.GetFloat("_Metallic"):F2}" : "") +
                          (gm != null && gm.mainTexture != null ? $" tex={gm.mainTexture.name}" : " tex=none") +
                          $" hit.y={h.point.y:F2}";
            }
            Light sun = RenderSettings.sun; PostFX fx = PostFX.Instance; Weather w = Weather.Instance;
            Debug.Log($"SMOKE INFO: PLAZA {tag} surface: {hitInfo}");
            Debug.Log($"SMOKE INFO: PLAZA {tag} state: wetness={(w != null ? w.Wetness : -1f):F2} rain={(w != null ? w.RainAmount : -1f):F2} night={(game_ClockNight()):F2} sun={(sun != null ? sun.intensity : -1f):F2}" +
                      $" sunCol=({(sun != null ? sun.color.r : 0):F2},{(sun != null ? sun.color.g : 0):F2},{(sun != null ? sun.color.b : 0):F2}) ambientMode={RenderSettings.ambientMode} ambientIntensity={RenderSettings.ambientIntensity:F2}" +
                      $" ambientSky=({RenderSettings.ambientSkyColor.r:F2},{RenderSettings.ambientSkyColor.g:F2},{RenderSettings.ambientSkyColor.b:F2}) reflIntensity={RenderSettings.reflectionIntensity:F2} defReflection={RenderSettings.defaultReflectionMode}" +
                      $" fog={RenderSettings.fog} fogDensity={RenderSettings.fogDensity:F5} fogColor=({RenderSettings.fogColor.r:F2},{RenderSettings.fogColor.g:F2},{RenderSettings.fogColor.b:F2})" +
                      $" post: exposure={(fx != null ? fx.exposure : -1f):F2} moodExposure={(fx != null ? fx.moodExposure : -1f):F2} bloomIntensity={(fx != null ? fx.intensity : -1f):F2} bloomThreshold={(fx != null ? fx.threshold : -1f):F2} wetRefl={(fx != null ? fx.wetReflections : -1f):F2} grade={(fx != null ? fx.grade : -1f):F2} contrast={(fx != null ? fx.contrast : -1f):F2}" +
                      $" wetProbe={(w != null && w.WetProbe != null ? w.WetProbe.intensity : -1f):F2}");
            Color[] Render() => RenderPixels(eye, at, 320, 180);
            void Report(string name, Color[] px)
            {
                float fr = 0f, gd = 0f, sk = 0f, mx = 0f; int gn = 0;
                for (int i = 0; i < px.Length; i++)
                {
                    float l = Lm(px[i]); fr += l; if (l > mx) mx = l;
                    if (i < 320 * 45) { gd += l; gn++; }
                    if (i >= px.Length - 320 * 30) sk += l;
                }
                Debug.Log($"SMOKE INFO: PLAZA {tag} ablation {name,-26} frame={fr / px.Length:F3} ground(bottom 45 rows)={gd / Mathf.Max(1, gn):F3} sky(top 30 rows)={sk / (320 * 30):F3} max={mx:F2}");
            }
            Report("baseline", Render());
            if (sun != null) { float v = sun.intensity; sun.intensity = 0f; Report("sun off", Render()); sun.intensity = v; }
            { float v = RenderSettings.ambientIntensity; RenderSettings.ambientIntensity = 0f; Report("ambient off", Render()); RenderSettings.ambientIntensity = v; }
            { float v = RenderSettings.reflectionIntensity; RenderSettings.reflectionIntensity = 0f; Report("reflection probe off", Render()); RenderSettings.reflectionIntensity = v; }
            { bool v = RenderSettings.fog; RenderSettings.fog = false; Report("fog off", Render()); RenderSettings.fog = v; }
            if (fx != null)
            {
                { float v = fx.intensity; fx.intensity = 0f; Report("bloom off", Render()); fx.intensity = v; }
                { float v = fx.wetReflections, o = fx.wetReflectionsOverride; fx.wetReflections = 0f; fx.wetReflectionsOverride = 0f; Report("SSR wet mirror off", Render()); fx.wetReflections = v; fx.wetReflectionsOverride = o; }
                { float v = fx.moodExposure; fx.moodExposure = v * 0.5f; Report("exposure x0.5", Render()); fx.moodExposure = v; }
            }
            if (gm != null)
            {
                Color c0 = gm.color; bool hasG = gm.HasProperty("_Glossiness"); float g0 = hasG ? gm.GetFloat("_Glossiness") : 0f;
                gm.color = c0 * 0.4f; Report("ground albedo x0.4", Render()); gm.color = c0;
                if (hasG) { gm.SetFloat("_Glossiness", 0f); Report("ground gloss 0", Render()); gm.SetFloat("_Glossiness", g0); }
                if (hasG) { gm.color = c0 * 0.4f; gm.SetFloat("_Glossiness", 0f); Report("albedo x0.4 + gloss 0", Render()); gm.SetFloat("_Glossiness", g0); gm.color = c0; }
            }
            Report("restored baseline", Render());
        }

        float game_ClockNight() => DayNight.Instance != null ? DayNight.Instance.Night01 : -1f;

        /// <summary>Cloud cover, outline sharpness and interior shading of a sky-only picture (see the cloud check).</summary>
        /// <summary>Macro variation of a picture: split into 20x20 pixel blocks, keep blocks that are almost all of one kind of surface
        /// (inClass), and return the spread of their mean brightness over their average (0 = perfectly even).</summary>
        static float MacroMottle(Color[] px, int W, int H, System.Func<Color, bool> inClass, out int blocks)
        {
            var means = new List<float>();
            for (int by = 0; by + 20 <= H; by += 20)
                for (int bx = 0; bx + 20 <= W; bx += 20)
                {
                    int ok = 0; float sum = 0f;
                    for (int y = by; y < by + 20; y++)
                        for (int x = bx; x < bx + 20; x++)
                        {
                            Color c = px[y * W + x];
                            if (inClass(c)) { ok++; sum += c.r * 0.2126f + c.g * 0.7152f + c.b * 0.0722f; }
                        }
                    if (ok >= 360) means.Add(sum / ok);
                }
            blocks = means.Count;
            if (blocks < 2) return 0f;
            float mean = 0f; foreach (float m in means) mean += m; mean /= blocks;
            float var = 0f; foreach (float m in means) var += (m - mean) * (m - mean);
            return Mathf.Sqrt(var / blocks) / Mathf.Max(0.02f, mean);
        }

        /// <summary>Macro colour variation: 20x20 blocks that are almost all inClass, then the standard deviation of a chroma
        /// measure (green-red for turf, red-blue for brick). Luma mottle is not used — blade shadows already swing brightness.</summary>
        static float MacroChroma(Color[] px, int W, int H, System.Func<Color, bool> inClass, System.Func<Color, float> chroma, out int blocks)
        {
            var means = new List<float>();
            for (int by = 0; by + 20 <= H; by += 20)
                for (int bx = 0; bx + 20 <= W; bx += 20)
                {
                    int ok = 0; float sum = 0f;
                    for (int y = by; y < by + 20; y++)
                        for (int x = bx; x < bx + 20; x++)
                        {
                            Color c = px[y * W + x];
                            if (inClass(c)) { ok++; sum += chroma(c); }
                        }
                    if (ok >= 360) means.Add(sum / ok);
                }
            blocks = means.Count;
            if (blocks < 2) return 0f;
            float mean = 0f; foreach (float m in means) mean += m; mean /= blocks;
            float var = 0f; foreach (float m in means) var += (m - mean) * (m - mean);
            return Mathf.Sqrt(var / blocks);
        }

        /// <summary>Stand 11 m off a face of this collider, look straight at it and measure block (r-b) spread over the brick-coloured blocks.
        /// Returns false when no face can be seen face-on (too narrow, or something stands in the way).</summary>
        /// <summary>Open, level ground near a start point (a spiral of 30 m steps): a downward ray finds ground with a flat normal, and 36 x 10 x 36 m of air above it is free
        /// of colliders. Never within 50 m of `avoid` (when given). Falls back to the start point, and says so in `why`.</summary>
        Vector3 FindOpenGround(Vector3 start, Vector3 avoid, out string why)
        {
            for (int ring = 0; ring <= 14; ring++)
                for (int ix = -ring; ix <= ring; ix++)
                    for (int iz = -ring; iz <= ring; iz++)
                    {
                        if (Mathf.Max(Mathf.Abs(ix), Mathf.Abs(iz)) != ring) continue;
                        Vector3 q = new Vector3(start.x + ix * 30f, start.y + 6f, start.z + iz * 30f);   // from just above street level: a ray from 500 m lands on tower roofs (219: 'open ground' at y=211)
                        if (avoid != Vector3.zero && (new Vector2(q.x - avoid.x, q.z - avoid.z)).magnitude < 50f) continue;
                        if (!Physics.Raycast(q, Vector3.down, out RaycastHit gh, 20f, ~0, QueryTriggerInteraction.Ignore) || gh.normal.y < 0.97f || Mathf.Abs(gh.point.y - start.y) > 2f) continue;
                        Vector3 g = gh.point;
                        if (Physics.CheckBox(g + new Vector3(0f, 6.5f, 0f), new Vector3(26f, 5f, 26f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore)) continue;
                        why = $"open ground at {g.x:F0},{g.y:F1},{g.z:F0} (ring {ring}, ground {gh.collider.name})";
                        return g;
                    }
            why = "NO open ground found, used the start point";
            return start;
        }

        bool BrickFaceProbe(Collider col, out float std, out int blocks, out string log, out bool seen, out Vector3 camPos, out Vector3 facePos, float minHalfAcross = 5f)
        {
            std = 0f; blocks = 0; log = ""; seen = false; camPos = Vector3.zero; facePos = Vector3.zero;
            Bounds bb = col.bounds;
            Vector3[] dirs = { Vector3.forward, Vector3.back, Vector3.left, Vector3.right };
            foreach (Vector3 dir in dirs)
            {
                float along = Mathf.Abs(dir.x) > 0.5f ? bb.extents.x : bb.extents.z, across = Mathf.Abs(dir.x) > 0.5f ? bb.extents.z : bb.extents.x;
                if (across < minHalfAcross) continue;   // half-width of the face: real walls need 5 (10 m wide); the control houses are 9 m wide (half 4.5), which this skipped in tickets 213/219/220/221: every side was dropped before any ray
                Vector3 face = new Vector3(bb.center.x, Mathf.Min(bb.min.y + 5f, bb.center.y), bb.center.z) + dir * along;
                Vector3 wcam = face + dir * 11f;
                bool rayHit = Physics.Raycast(wcam, -dir, out RaycastHit wh, 12f, ~0, QueryTriggerInteraction.Ignore);
                if (!rayHit || wh.collider != col)
                {
                    log += $" [{dir}: ray from {wcam.x:F0},{wcam.y:F1},{wcam.z:F0} {(rayHit ? "first hit " + wh.collider.name + " at " + wh.distance.ToString("F1") + " m" : "hit nothing")}]";
                    continue;
                }
                Color[] wall = RenderPixels(wcam, face, 320, 180);
                std = MacroChroma(wall, 320, 180, c => c.r > c.g && c.r > c.b * 1.15f && c.r - c.b < 0.5f, c => c.r - c.b, out blocks);
                int inCls = 0; foreach (Color px in wall) if (px.r > px.g && px.r > px.b * 1.15f && px.r - px.b < 0.5f) inCls++;
                log = $" [{col.name} {bb.size.x:F0}x{bb.size.y:F0}x{bb.size.z:F0} at {bb.center.x:F0},{bb.center.z:F0} {dir}: {blocks} blocks std={std:F3} brick px {inCls / (float)wall.Length:P0}]";
                seen = true; camPos = wcam; facePos = face;
                return true;
            }
            return false;
        }

        /// <summary>True when the photo sky is carrying the baked cloud dome: a 2048 px texture, the dome is on, cover is above zero,
        /// puff sprites were not built, and the scroll follows the game clock. Used by the existence check and by its controls
        /// (missing texture and zero cover must fail this, a healthy dome must pass it).</summary>
        static bool GlowCopiesKeepSurface(IEnumerable<KeyValuePair<Material, Material>> copies, out string why, out int checkedN, out int brickN)
        {
            checkedN = 0; brickN = 0; int bad = 0; string firstBad = "";
            foreach (var kv in copies)
            {
                Material copy = kv.Key, src = kv.Value;
                if (copy == null || src == null) continue;
                if (!Prims.SurfaceOf(src, out Surface srcSurface)) continue;   // a lit sign: not a wall surface
                checkedN++;
                if (srcSurface == Surface.FacadeBrick) brickN++;
                if (!Prims.SurfaceOf(copy, out Surface cs) || cs != srcSurface) { bad++; if (firstBad == "") firstBad = copy.name; }
            }
            why = bad == 0 ? "all keep their surface" : $"{bad} glow copies lost their surface (first: {firstBad})";
            return bad == 0;
        }

        static bool DomeExists(DayNight dn, Material sky, out string why)
        {
            if (dn == null) { why = "no clock"; return false; }
            Texture dome = sky != null ? sky.GetTexture("_CloudTex") : null;
            if (dome == null) { why = "dome texture missing"; return false; }
            if (dome.width < 2048 || dome.height < 2048) { why = $"dome {dome.width}x{dome.height} (min 2048)"; return false; }
            if (dome.wrapModeU != TextureWrapMode.Repeat || dome.wrapModeV != TextureWrapMode.Repeat) { why = $"dome wrap {dome.wrapModeU}/{dome.wrapModeV} (must repeat both ways: clamped V smeared every cloud into streaks in ticket 206)"; return false; }
            if (dn.Puffs != null) { why = "puff sprites were built"; return false; }
            if (sky == null || !sky.HasProperty("_DomeOn") || sky.GetFloat("_DomeOn") <= 0.5f) { why = "dome is off"; return false; }
            float cover = sky.HasProperty("_DomeCover") ? sky.GetFloat("_DomeCover") : 0f;
            if (cover <= 0f) { why = $"cover={cover:F2} (must be above zero)"; return false; }
            bool follows = sky.HasProperty("_DomeHour") && Mathf.Abs(Mathf.DeltaAngle(sky.GetFloat("_DomeHour") * 15f, dn.hour * 15f)) < 7.5f;
            if (!follows) { why = "scroll does not follow the clock"; return false; }
            why = $"dome {dome.width}x{dome.height}, cover={cover:F2}, puff sprites built=False, scroll follows the clock=True";
            return true;
        }

        static float CloudStepEdge(Color[] px, int W, int H)
        {
            var lum = new float[W * H]; var cloud = new bool[W * H];
            float cs = 0f, ss = 0f; int cn = 0, sn = 0;
            for (int k = 0; k < px.Length; k++)
            {
                Color c = px[k];
                float l = c.r * 0.2126f + c.g * 0.7152f + c.b * 0.0722f, sat = Mathf.Max(c.r, Mathf.Max(c.g, c.b)) - Mathf.Min(c.r, Mathf.Min(c.g, c.b));
                lum[k] = l; cloud[k] = sat < 0.12f && l > 0.35f;
                if (cloud[k]) { cs += l; cn++; } else if (c.b > c.r) { ss += l; sn++; }
            }
            if (cn < 50 || sn < 50) return 0f;
            float contrast = Mathf.Max(0.02f, cs / cn - ss / sn), total = 0f; int n = 0;
            for (int y = 1; y < H - 1; y++)
                for (int x = 1; x < W - 1; x++)
                {
                    int k = y * W + x;
                    if (!cloud[k]) continue;
                    float best = 0f; bool edge = false;
                    int[] nb = { k - 1, k + 1, k - W, k + W };
                    foreach (int j in nb) if (!cloud[j]) { edge = true; best = Mathf.Max(best, Mathf.Abs(lum[k] - lum[j])); }
                    if (edge) { total += best; n++; }
                }
            return n > 0 ? total / n / contrast : 0f;
        }

        static void CloudQuality(Color[] px, int W, int H, out float cover, out float edge, out float shade)
        {
            var lum = new float[W * H]; var cloud = new bool[W * H]; var sky = new bool[W * H];
            var cl = new List<float>(); float skySum = 0f; int skyN = 0;
            for (int k = 0; k < px.Length; k++)
            {
                Color c = px[k];
                float l = c.r * 0.2126f + c.g * 0.7152f + c.b * 0.0722f, sat = Mathf.Max(c.r, Mathf.Max(c.g, c.b)) - Mathf.Min(c.r, Mathf.Min(c.g, c.b));
                lum[k] = l;
                cloud[k] = sat < 0.12f && l > 0.35f;
                sky[k] = !cloud[k] && c.b > c.r;
                if (cloud[k]) cl.Add(l); else if (sky[k]) { skySum += l; skyN++; }
            }
            cover = cl.Count / (float)px.Length;
            edge = 0f; shade = 0f;
            if (cl.Count < 50 || skyN < 50) return;
            cl.Sort();
            shade = cl[(int)(cl.Count * 0.9f)] - cl[(int)(cl.Count * 0.1f)];
            float mean = 0f; foreach (float v in cl) mean += v; mean /= cl.Count;
            float contrast = Mathf.Max(0.02f, mean - skySum / skyN);
            float g = 0f; int n = 0;
            for (int y = 1; y < H - 1; y++)
                for (int x = 1; x < W - 1; x++)
                {
                    int k = y * W + x;
                    if (!cloud[k] || (cloud[k - 1] && cloud[k + 1] && cloud[k - W] && cloud[k + W])) continue;
                    float gx = (lum[k + 1] - lum[k - 1]) * 0.5f, gy = (lum[k + W] - lum[k - W]) * 0.5f;
                    g += Mathf.Sqrt(gx * gx + gy * gy); n++;
                }
            edge = n > 0 ? g / n / contrast : 0f;
        }

        /// <summary>Average colour of one rendered view (post effects included) and its mean saturation (max-min of rgb).</summary>
        Color MeanColour(Vector3 from, Vector3 at, out float saturation)
        {
            saturation = 0f;
            Camera cam = Camera.main;
            if (cam == null) return Color.black;
            const int W = 320, H = 180;
            Vector3 oldPos = cam.transform.position; Quaternion oldRot = cam.transform.rotation; RenderTexture oldTarget = cam.targetTexture;
            var rt = new RenderTexture(W, H, 24);
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            try
            {
                cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from));
                cam.targetTexture = rt;
                Weather.Instance?.EnsureApplied();   // the stills must show the weather the player sees (see sky_gap_check_proof.md)
                cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
                Color sum = Color.black; float sat = 0f;
                Color[] px = tex.GetPixels();
                foreach (Color c in px) { sum += c; sat += Mathf.Max(c.r, Mathf.Max(c.g, c.b)) - Mathf.Min(c.r, Mathf.Min(c.g, c.b)); }
                saturation = sat / px.Length;
                return sum / px.Length;
            }
            finally
            {
                cam.transform.SetPositionAndRotation(oldPos, oldRot);
                cam.targetTexture = oldTarget;
                RenderTexture.active = null;
                Destroy(tex);
                rt.Release();
            }
        }

        /// <summary>Measurement only: writes a RenderPixels buffer as an exact W x H PNG (top row first) plus a .txt with the view, to DevLog/shots.</summary>
        void DumpBuffer(string name, Color[] px, int W, int H, string info)
        {
#if UNITY_EDITOR
            try
            {
                var t = new Texture2D(W, H, TextureFormat.RGB24, false);
                t.SetPixels(px); t.Apply();   // RenderPixels rows are bottom-up, which SetPixels expects too
                string dir = System.IO.Path.Combine(Application.dataPath, "..", "DevLog", "shots");
                System.IO.Directory.CreateDirectory(dir);
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, name + ".png"), t.EncodeToPNG());
                System.IO.File.WriteAllText(System.IO.Path.Combine(dir, name + ".txt"), info);
                Destroy(t);
                Debug.Log("SMOKE INFO: buffer dumped DevLog/shots/" + name + ".png");
            }
            catch (System.Exception e) { Debug.Log("SMOKE INFO: buffer dump failed " + name + ": " + e.Message); }
#endif
        }

        /// <summary>
        /// Split-tone warmth of the view: red over blue of the brightest 3% of pixels (the sunlit sky glow and lit facades) and of the darker half (the shade).
        /// Golden hour is a warm light over cool shade; an all-over orange wash and a grey dead dusk are both wrong. Offline proof (Tools notes, look_walls13):
        /// SA dusk 1.31 / 0.95, ours 1.56 / 0.90 pass; the flat peach tickets 171/190/200 (1.37-1.43 / 1.92-2.40), the orange wash of walls8 (2.03 / 7.69),
        /// a grey dead dusk (1.00 / 1.00) and a 25%-colour dull dusk (1.11 / 0.97) fail; five daytime frames fail.
        /// </summary>
        void SplitWarmth(Vector3 from, Vector3 at, out float litRB, out float shadeRB)
        {
            litRB = shadeRB = 0f;
            Camera cam = Camera.main;
            if (cam == null) return;
            const int W = 320, H = 180;
            Vector3 oldPos = cam.transform.position; Quaternion oldRot = cam.transform.rotation; RenderTexture oldTarget = cam.targetTexture;
            var rt = new RenderTexture(W, H, 24);
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            try
            {
                cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from));
                cam.targetTexture = rt;
                Weather.Instance?.EnsureApplied();   // the stills must show the weather the player sees (see sky_gap_check_proof.md)
                cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
                Color[] px = tex.GetPixels();
                int n = px.Length;
                var order = new int[n]; var lum = new float[n];
                for (int i = 0; i < n; i++) { order[i] = i; lum[i] = px[i].r * 0.2126f + px[i].g * 0.7152f + px[i].b * 0.0722f; }
                System.Array.Sort(order, (x, y) => lum[x].CompareTo(lum[y]));
                Color lit = Color.black, shade = Color.black;
                int nl = n * 3 / 100, ns = n / 2;
                for (int i = 0; i < nl; i++) lit += px[order[n - 1 - i]];
                for (int i = 0; i < ns; i++) shade += px[order[i]];
                litRB = lit.r / Mathf.Max(0.01f, lit.b);
                shadeRB = shade.r / Mathf.Max(0.01f, shade.b);
            }
            finally
            {
                cam.transform.SetPositionAndRotation(oldPos, oldRot);
                cam.targetTexture = oldTarget;
                RenderTexture.active = null;
                Destroy(tex);
                rt.Release();
            }
        }

#if UNITY_EDITOR
        float SeaStripeScore(Vector3 from, Vector3 at, out string why)
        {
            why = "no camera";
            Camera cam = Camera.main;
            if (cam == null) return -1f;
            const int W = 1280, H = 720, N = 128;
            var rt = new RenderTexture(W, H, 24);
            Vector3 oldPos = cam.transform.position; Quaternion oldRot = cam.transform.rotation; RenderTexture oldTarget = cam.targetTexture;
            try
            {
                cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from));
                cam.targetTexture = rt;
                Weather.Instance?.EnsureApplied();   // the stills must show the weather the player sees (see sky_gap_check_proof.md)
                cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
                Color[] px = tex.GetPixels(0, 0, N, N);
                Destroy(tex);
                float mean = 0f; foreach (Color c in px) mean += c.grayscale / (N * N);
                // Hann-windowed, mean-removed brightness, then a separable DFT (rows, then columns)
                var re = new float[N, N]; var im = new float[N, N];
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        float wv = (0.5f - 0.5f * Mathf.Cos(2f * Mathf.PI * y / (N - 1))) * (0.5f - 0.5f * Mathf.Cos(2f * Mathf.PI * x / (N - 1)));
                        re[y, x] = (px[y * N + x].grayscale - mean) * wv;
                    }
                var cosT = new float[N]; var sinT = new float[N];
                for (int k = 0; k < N; k++) { cosT[k] = Mathf.Cos(2f * Mathf.PI * k / N); sinT[k] = Mathf.Sin(2f * Mathf.PI * k / N); }
                var r1 = new float[N, N]; var i1 = new float[N, N];
                for (int y = 0; y < N; y++)
                    for (int u = 0; u < N; u++)
                    {
                        float sr = 0f, si = 0f;
                        for (int x = 0; x < N; x++) { int t = (u * x) % N; sr += re[y, x] * cosT[t]; si -= re[y, x] * sinT[t]; }
                        r1[y, u] = sr; i1[y, u] = si;
                    }
                float total = 0f, peak = 0f;
                for (int u = 0; u < N; u++)
                    for (int v = 0; v < N; v++)
                    {
                        float sr = 0f, si = 0f;
                        for (int y = 0; y < N; y++)
                        {
                            int t = (v * y) % N;
                            sr += r1[y, u] * cosT[t] + i1[y, u] * sinT[t];
                            si += i1[y, u] * cosT[t] - r1[y, u] * sinT[t];
                        }
                        int fu = u <= N / 2 ? u : u - N, fv = v <= N / 2 ? v : v - N;
                        if (fu * fu + fv * fv < 9) continue;   // skip the slow gradients (haze, horizon)
                        float pw = sr * sr + si * si;
                        total += pw; peak = Mathf.Max(peak, pw);
                    }
                float score = total > 0f ? peak / total * 2f : 0f;   // x2: every real peak has a mirror twin
                why = $"spectral peak share={score:F3} (limit 0.07; the old striped sea was 0.13-0.16)";
                return score;
            }
            catch (System.Exception e) { why = "render failed: " + e.Message; return -1f; }
            finally { cam.targetTexture = oldTarget; RenderTexture.active = null; cam.transform.SetPositionAndRotation(oldPos, oldRot); rt.Release(); }
        }
#endif

        IEnumerator BeachChecks(Game game, PlayerController player)
        {
            // the sea as a volume (for swimming; the stroke itself is the movement work's)
            Vector3 wade = new Vector3(845f, 0f, 0f), deep = new Vector3(890f, 0f, 0f), sand = new Vector3(740f, 0f, 0f);
            float dWade = Sea.Depth(wade), dDeep = Sea.Depth(deep);
            Check("the beach shelves into swimmable water (sand dry, shallows waist deep, deep beyond)",
                !Sea.IsWater(sand) && Sea.CanWade(wade) && dWade > 0.3f && dWade < Sea.WadeDepth && dDeep > 1.8f && Sea.IsInWater(new Vector3(890f, -3f, 0f)),
                $"sand water={Sea.IsWater(sand)} wade depth={dWade:F2} deep={dDeep:F2}");
            float s0 = Sea.SurfaceHeight(deep, 0f), s1 = Sea.SurfaceHeight(deep, 1.7f);
            Check("the sea has a gentle swell", Mathf.Abs(s0 - s1) > 0.01f && Mathf.Abs(s0 - Sea.Level) <= Sea.SwellHeight * 1.6f, $"surface {s0:F3} -> {s1:F3}");
            Check("wading is safe, deep water is not (until swimming lands)", !Sea.TooDeep(new Vector3(845f, Sea.FloorAt(845f), 0f)) && Sea.TooDeep(new Vector3(0f, -1.8f, 366f)));

            // busy noon on the beach
            BeachLife beach = game.Beach;
            Pedestrians people = game.People;
            Vector3 stand = new Vector3(745f, Sea.GroundAt(new Vector3(745f, 0f, 0f)) + 0.1f, 0f);
            player.Teleport(stand, Quaternion.LookRotation(Vector3.right));
            if (game.Clock != null) game.Clock.SetHour(12f);
            Density.TestStep = Density.DefaultStep;
            people.frozen = false;
            beach.frozen = false;
            beach.Clear();
            for (float t = 0f; t < 15f && (beach.Count(false) < beach.SandTarget || beach.Count(true) < beach.WaterTarget); t += Time.deltaTime)
                yield return null;
            yield return new WaitForSeconds(2f);
            int onSand = beach.Count(false), inWater = beach.Count(true);
            const int N = 20, M = 8;
            Check($"the beach is busy at noon on Busy (at least {N} on the sand, {M} in the water)", onSand >= N && inWater >= M,
                $"sand={onSand}/{beach.SandTarget} water={inWater}/{beach.WaterTarget}");
            int games = beach.CountRole(BeachLife.Role.Volleyball) + beach.CountRole(BeachLife.Role.Frisbee);
            Check("sunbathers, strollers, ball games, waders and swimmers all there",
                beach.CountRole(BeachLife.Role.Sunbathe) > 0 && beach.CountRole(BeachLife.Role.Stroll) > 0 && games > 0
                && beach.CountRole(BeachLife.Role.Wade) > 0 && beach.CountRole(BeachLife.Role.Swim) > 0,
                $"sunbathe={beach.CountRole(BeachLife.Role.Sunbathe)} stroll={beach.CountRole(BeachLife.Role.Stroll)} games={games} wade={beach.CountRole(BeachLife.Role.Wade)} swim={beach.CountRole(BeachLife.Role.Swim)}");
            int bad = beach.Misplaced(out string why);
            Check("nobody on the beach is underwater, floating, or sunk in the sand", bad == 0 && onSand + inWater > 0, $"{bad} wrong{why}");
            Pedestrian.AllFullDetail = true;
            yield return null; yield return null;
            Snapshot("world_beach_life", new Vector3(745f, 5f, -40f), new Vector3(830f, -1.5f, 10f));
            Snapshot("world_beach_water", new Vector3(812f, 2.5f, 30f), new Vector3(870f, -2f, -10f));
            Pedestrian.AllFullDetail = false;
            beach.Clear();
            beach.frozen = true;
        }
    }
}
