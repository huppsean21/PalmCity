using System.Collections;
using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// Graphics checks: real textures everywhere, no broken (pink) materials, shop signs instead of roof emblems,
    /// the photographed sky and colour grade, every weather state, lightning, wet roads and the frame-rate floor.
    /// Also takes pictures from fixed camera spots (DevLog/shots/gfx_*.png) for before-and-after comparisons.
    /// </summary>
    public partial class SmokeTest
    {
        /// <summary>Fixed camera spots: name, camera position, look-at point. Keep these stable so pictures compare.</summary>
        public static readonly (string name, Vector3 from, Vector3 at)[] GfxSpots =
        {
            ("street",   new Vector3(-188.5f, 1.8f, -150f), new Vector3(-192f, 4f, -40f)),
            ("downtown", new Vector3(40.5f, 1.8f, -112f),   new Vector3(37f, 22f, 10f)),
            ("shop",     new Vector3(13f, 1.7f, 12.5f),     new Vector3(16f, 2.6f, 22.5f)),
            ("haze",     new Vector3(-330f, 55f, -330f),    new Vector3(60f, 0f, 60f)),
        };

        /// <summary>The lowest acceptable frame rate in the editor test, looking down a street in a storm.</summary>
        public const float FpsFloor = 60f;

        IEnumerator GraphicsChecks(Game game, PlayerController player)
        {
            float oldHour = game.Clock.hour;
            bool oldFrozen = game.Clock.frozen;
            game.Clock.frozen = true;
            game.Clock.SetHour(16.5f);
            player.Teleport(game.City.PlayerSpawn + new Vector3(0f, 0f, -6f), Quaternion.identity);
            Weather weather = Weather.Instance;
            if (weather != null) { weather.autoCycle = false; weather.Set(WeatherKind.Clear, true); }
            yield return new WaitForSeconds(1f);

            // --- materials and textures ---
            int broken = 0, untextured = 0, checkedSurfaces = 0;
            string firstBroken = "", firstBare = "";
            foreach (Renderer r in FindObjectsByType<Renderer>())
            {
                foreach (Material m in r.sharedMaterials)
                {
                    if (m == null || m.shader == null || !m.shader.isSupported || m.shader.name == "Hidden/InternalErrorShader")
                    {
                        if (broken++ == 0) firstBroken = r.name;
                    }
                }
                string n = r.gameObject.name;
                if (n == "Road" || n == "Building" || n == "Upper Floors" || n == "Sidewalk" || n == "Crossing")
                {
                    checkedSurfaces++;
                    bool needsBump = n != "Building" && n != "Upper Floors";   // glass towers are smooth on purpose
                    if (r.sharedMaterial == null || r.sharedMaterial.mainTexture == null || (needsBump && r.sharedMaterial.GetTexture("_BumpMap") == null))
                        if (untextured++ == 0) firstBare = n;
                }
            }
            Check("no broken (pink) materials", broken == 0, $"broken={broken} first={firstBroken}");
            Check("every road, pavement and building has a textured, bumpy material", checkedSurfaces > 300 && untextured == 0,
                $"checked={checkedSurfaces} bare={untextured} first={firstBare}");
            bool allReal = true;
            string missing = "";
            foreach (Surface s in new[] { Surface.Road, Surface.Crosswalk, Surface.Asphalt, Surface.Concrete, Surface.Grass, Surface.Sand, Surface.Facade, Surface.FacadeBrick, Surface.Stucco, Surface.Awning, Surface.Wood, Surface.RoofTile, Surface.Siding })
            {
                Prims.Mat(Color.white, s);
                if (!Prims.RealSurfaces.Contains(s)) { allReal = false; missing += s + " "; }
            }
            Check("roads, pavements, walls and ground use photographed CC0 textures", allReal, "missing=" + missing);

            // --- storefronts: real signs, no giant emblems on the roofs ---
            string[] emblems = { "Shirt Body", "Sleeve", "Roof Burger", "Top Bun", "Blade", "Sign Barrel", "Sign Grip", "Can", "Nozzle" };
            string found = "";
            foreach (string e in emblems)
                if (GameObject.Find(e) != null) found += e + " ";
            Check("roof emblem icons are gone", found.Length == 0, "found=" + found);
            bool shopSigns = GameObject.Find("Sign Food") != null && GameObject.Find("Sign Barber") != null && GameObject.Find("Sign Clothes") != null
                && GameObject.Find("Sign Guns") != null && GameObject.Find("Sign Spray") != null && GameObject.Find("Sign Gym") != null;
            Check("every shop has a named sign with its picture", shopSigns && GameObject.Find("Sign Food").GetComponent<Renderer>().sharedMaterial.mainTexture != null);
            Check("downtown shop signs and street clutter placed", Grit.SignsPlaced > 40 && Grit.PropsPlaced > 150,
                $"signs={Grit.SignsPlaced} props={Grit.PropsPlaced}");

            // --- sky and colour ---
            Check("photographed sky in use", RenderSettings.skybox != null && RenderSettings.skybox.shader.name == "PalmCity/Sky");
            Check("colour grade LUT built", PostFX.Instance != null && PostFX.Instance.Lut != null && PostFX.Instance.Lut.width == 1024);
            Check("distant hills ring the bay", Scenery.Hills != null && Scenery.Hills.GetComponent<MeshFilter>().sharedMesh.vertexCount > 5000);
            GameObject beachGo = GameObject.Find("Beach");
            Material beachMat = beachGo != null ? beachGo.GetComponent<Renderer>().sharedMaterial : null;
            Check("beach has palms and scrub", Scenery.BeachPlants > 150, "plants=" + Scenery.BeachPlants);
            Check("beach has scrub and dirt patches", beachMat != null && beachMat.GetTexture("_DetailAlbedoMap") != null && beachMat.IsKeywordEnabled("_DETAIL_MULX2"));

            // --- every house its own ---
            var lots = HouseStyle.Lots;
            int clashes = 0, wallTwins = 0, builtCount = 0;
            string clash = "";
            var walls = new System.Collections.Generic.HashSet<int>(); var roofs = new System.Collections.Generic.HashSet<int>(); var combos = new System.Collections.Generic.HashSet<string>();
            foreach (var a in lots)
            {
                walls.Add(a.wall); roofs.Add(a.roof); combos.Add(a.model + a.wall + "/" + a.roof);
                if (a.built) builtCount++;
                foreach (var b in lots)
                {
                    int dx = Mathf.Abs(a.gx - b.gx), dz = Mathf.Abs(a.gz - b.gz);
                    if ((dx == 0 && dz == 0) || dx > 1 || dz > 1) continue;
                    if (a.model == b.model && a.wall == b.wall && a.roof == b.roof) { if (clashes++ == 0) clash = $"{a.gx},{a.gz}~{b.gx},{b.gz}"; }
                    if (a.wall == b.wall) wallTwins++;
                }
            }
            Check("no two neighbouring houses share model, palette and roof", lots.Count > 40 && clashes == 0 && wallTwins == 0,
                $"houses={lots.Count} clashes={clashes} sameWall={wallTwins} first={clash}");
            Check("house palettes vary widely", walls.Count >= 12 && roofs.Count >= 5 && combos.Count >= lots.Count * 0.9f,
                $"walls={walls.Count}/{HouseStyle.Walls.Length} roofs={roofs.Count} combos={combos.Count}");
            Check("houses mix kit models and built archetypes, each with a dressed yard", builtCount >= 10 && lots.Count - builtCount >= 20 && HouseStyle.Dressings == lots.Count,
                $"built={builtCount} kit={lots.Count - builtCount} yards={HouseStyle.Dressings}");
            int buildingTwins = 0;
            foreach (var a in HouseStyle.Buildings)
                foreach (var b in HouseStyle.Buildings)
                    if (!(a.gx == b.gx && a.gz == b.gz) && Mathf.Abs(a.gx - b.gx) <= 1 && Mathf.Abs(a.gz - b.gz) <= 1 && a.skin == b.skin && a.color == b.color)
                        buildingTwins++;
            Check("no two neighbouring city buildings share skin and colour", HouseStyle.Buildings.Count > 40 && buildingTwins == 0,
                $"buildings={HouseStyle.Buildings.Count} twins={buildingTwins}");
            var paintedKits = new System.Collections.Generic.HashSet<string>();
            foreach (Renderer r in FindObjectsByType<Renderer>())
                foreach (Material m in r.sharedMaterials)
                    if (m != null && m.mainTexture != null && m.mainTexture.name.StartsWith("Colormap ")) paintedKits.Add(m.mainTexture.name);
            Check("kit houses are repainted per lot", paintedKits.Count >= 10, "variants=" + paintedKits.Count);

            // --- round 2: foliage, fences, shop strips, facades, clutter, night lights ---
            Check("trees and bushes use photographed leaves in several greens", Foliage.PhotoLeaves && Foliage.LeafTints >= 4, $"photo={Foliage.PhotoLeaves} tints={Foliage.LeafTints}");
            Check("chain-link fences are see-through wire mesh", HouseStyle.ChainIsCutout && HouseStyle.ChainLinks >= 3, $"cutout={HouseStyle.ChainIsCutout} runs={HouseStyle.ChainLinks}");
            Check("spawn park shops sit in strips of storefronts with pavement clutter", StreetLife.StripUnits >= 10 && StreetLife.StripProps >= 40 && GameObject.Find("Shop Strip North") != null,
                $"units={StreetLife.StripUnits} props={StreetLife.StripProps}");
            Check("downtown has pay phones, utility poles and overhead wires", StreetLife.PhoneBooths >= 10 && StreetLife.WireSpans >= 100 && StreetLife.Clutter >= 150,
                $"phones={StreetLife.PhoneBooths} spans={StreetLife.WireSpans} clutter={StreetLife.Clutter}");
            var glowKinds = new System.Collections.Generic.HashSet<Color>(Prims.GlowColor.Values);
            Check("building facades are offset and lit in varied colours", CityBuilder.StyledFacades >= 80 && glowKinds.Count >= 10,
                $"styled={CityBuilder.StyledFacades} glowColours={glowKinds.Count}");
            Check("night lights placed: lamp pools, shop spill, car lamps, neon", NightLights.ShaderOk && NightLights.LampPools == StreetLights.Count && NightLights.Spills >= 20
                && NightLights.CarsLit >= 10 && Grit.NeonPlaced >= 10,
                $"shader={NightLights.ShaderOk} pools={NightLights.LampPools}/{StreetLights.Count} spill={NightLights.Spills} cars={NightLights.CarsLit} neon={Grit.NeonPlaced}");
            if (lots.Count > 8)
            {
                // a suburban street, from the kerb and from above: the outermost lot with houses either side of it
                var l = lots[0];
                float best = -1f;
                foreach (var c in lots)
                {
                    bool left = false, right = false;
                    foreach (var o in lots) { if (o.gz == c.gz && o.gx == c.gx - 1) left = true; if (o.gz == c.gz && o.gx == c.gx + 1) right = true; }
                    float score = (left && right ? 1000f : 0f) + Mathf.Abs(c.position.z);
                    if (score > best) { best = score; l = c; }
                }
                Vector3 street = l.position + new Vector3(0f, 0f, l.doorSide * 19f);
                Snapshot("gfx_suburb", street + new Vector3(-24f, 1.8f, -l.doorSide * 2f), l.position + new Vector3(10f, 3f, l.doorSide * 2f));
                Snapshot("gfx_suburb_air", l.position + new Vector3(-30f, 24f, l.doorSide * 48f), l.position + new Vector3(8f, 0f, -l.doorSide * 4f));
            }

            // pictures from the fixed spots in clear weather
            foreach (var spot in GfxSpots)
            {
                yield return null;
                Snapshot("gfx_" + spot.name, spot.from, spot.at);
            }

            // development pictures: the street with parts of the picture chain switched off, to find colour faults
            if (System.IO.File.Exists(System.IO.Path.Combine(Application.dataPath, "..", "DevLog", "gfxdebug.request")))
            {
                PostFX fx = PostFX.Instance;
                var st = GfxSpots[0];
                float g = fx.grade; fx.grade = 0f; Snapshot("dbg_nograde", st.from, st.at); fx.grade = g;
                fx.ambientOcclusion = false; Snapshot("dbg_noao", st.from, st.at); fx.ambientOcclusion = true;
                fx.enabled = false; Snapshot("dbg_nofx", st.from, st.at); fx.enabled = true;
                Material road = Prims.Mat(Color.white, Surface.Road);
                Texture bump = road.GetTexture("_BumpMap");
                road.SetTexture("_BumpMap", null); road.DisableKeyword("_NORMALMAP");
                Snapshot("dbg_nobump", st.from, st.at);
                road.SetTexture("_BumpMap", bump); road.EnableKeyword("_NORMALMAP");
                Material sky = RenderSettings.skybox;
                RenderSettings.skybox = new Material(Shader.Find("Skybox/Procedural"));
                DynamicGI.UpdateEnvironment();
                yield return null;
                Snapshot("dbg_procsky", st.from, st.at);
                RenderSettings.skybox = sky;
                DynamicGI.UpdateEnvironment();
                yield return null;
            }

            // --- weather: every state can be entered and renders a sensible picture ---
            if (weather == null)
            {
                Check("weather system present", false);
            }
            else
            {
                var anchor = new GameObject("Rain Anchor").transform;
                weather.rainAnchor = anchor;
                foreach (WeatherKind kind in System.Enum.GetValues(typeof(WeatherKind)))
                {
                    weather.Set(kind, true);
                    var spot = kind == WeatherKind.Storm || kind == WeatherKind.Fog ? GfxSpots[1] : GfxSpots[0];
                    anchor.SetPositionAndRotation(spot.from, Quaternion.LookRotation(spot.at - spot.from));
                    yield return new WaitForSeconds(kind == WeatherKind.Rain || kind == WeatherKind.Storm ? 1.3f : 0.3f);
                    float lum = MeanBrightness(spot.from, spot.at);
                    bool stateOk = weather.Current == kind && lum > 0.03f && lum < 0.97f;
                    if (kind == WeatherKind.Rain || kind == WeatherKind.Storm)
                        stateOk &= weather.RainParticles > 300 && weather.Wetness > 0.9f;
                    Check("weather " + kind + " enters and renders", stateOk,
                        $"brightness={lum:F2} rain={weather.RainParticles} wet={weather.Wetness:F2} fog={RenderSettings.fogDensity:F4}");
                    if (kind == WeatherKind.Rain) Snapshot("gfx_rain", spot.from, spot.at);
                    if (kind == WeatherKind.Fog) Snapshot("gfx_fog", spot.from, spot.at);
                }

                // wet roads shine
                weather.Set(WeatherKind.Rain, true);
                yield return null;
                yield return null;
                Material road = Prims.Mat(Color.white, Surface.Road);
                Check("rain makes the roads wet and shiny", road.GetFloat("_Glossiness") > 0.8f, "gloss=" + road.GetFloat("_Glossiness").ToString("F2"));

                // storm: lightning on its own, and a flash brightens the sun
                weather.Set(WeatherKind.Storm, true);
                int strikes = weather.LightningStrikes;
                yield return new WaitForSeconds(2.2f);
                bool autoStrike = weather.LightningStrikes > strikes;
                yield return new WaitForSeconds(0.4f);
                // WaitForEndOfFrame never resumes in batch mode, so read the value the weather left last LateUpdate
                float dark = weather.SunAfterWeather;
                weather.Strike();
                yield return null;
                yield return null;
                float lit = weather.SunAfterWeather;
                Check("a lightning flash happens in a storm", autoStrike && weather.Flash > 0.5f && lit > dark + 1f,
                    $"auto={autoStrike} flash={weather.Flash:F2} sun {dark:F2}->{lit:F2}");
                Snapshot("gfx_storm_flash", GfxSpots[1].from, GfxSpots[1].at);
                yield return new WaitForSeconds(0.6f);
                Snapshot("gfx_storm", GfxSpots[1].from, GfxSpots[1].at);

                // frame-rate floor in the heaviest weather, standing in a street
                player.Teleport(new Vector3(-189f, CityBuilder.CurbHeight + 0.1f, -150f), Quaternion.identity);
                weather.rainAnchor = null;
                yield return new WaitForSeconds(1.5f);
                int frames = Time.frameCount;
                float t0 = Time.realtimeSinceStartup;
                yield return new WaitForSeconds(3f);
                float fps = (Time.frameCount - frames) / Mathf.Max(0.01f, Time.realtimeSinceStartup - t0);
                Debug.Log($"SMOKE INFO: frames per second in a storm, street level={fps:F0} at {Screen.width}x{Screen.height}");
                Check("frame rate holds in a storm", fps >= FpsFloor, $"fps={fps:F0} floor={FpsFloor}");

                weather.Set(WeatherKind.Clear, true);
                yield return null;
                yield return null;
                Material skyMat = RenderSettings.skybox;
                float skyExp = skyMat != null && skyMat.HasProperty("_Exposure") ? skyMat.GetFloat("_Exposure") : 0f;
                Check("sky brightness recovers after a storm", skyExp > 0.95f, "exposure=" + skyExp.ToString("F2"));
                Destroy(anchor.gameObject);
            }

            game.Clock.SetHour(21.5f);
            yield return null;
            yield return null;
            Snapshot("gfx_night", GfxSpots[1].from, GfxSpots[1].at);
            Snapshot("gfx_night_street", GfxSpots[0].from, GfxSpots[0].at);
            Snapshot("gfx_night_shop", GfxSpots[2].from, GfxSpots[2].at);
            {
                float lit = MeanBrightness(GfxSpots[0].from, GfxSpots[0].at);
                float level = NightLights.Level;
                NightLights.SetLevel(0f);
                float dark = MeanBrightness(GfxSpots[0].from, GfxSpots[0].at);
                NightLights.SetLevel(1f);
                Check("night: lamp pools and shop light brighten the street", level > 0.5f && lit > dark * 1.03f + 0.002f,
                    $"level={level:F2} lit={lit:F3} off={dark:F3}");
            }

            game.Clock.SetHour(oldHour);
            game.Clock.frozen = oldFrozen;
            player.Teleport(game.City.PlayerSpawn, Quaternion.identity);
            yield return null;
        }

        /// <summary>Renders a small picture from a spot and returns its average brightness, 0..1.</summary>
        float MeanBrightness(Vector3 from, Vector3 at)
        {
            Camera cam = Camera.main;
            if (cam == null) return 0f;
            var rt = RenderTexture.GetTemporary(160, 90, 24);
            Vector3 oldPos = cam.transform.position;
            Quaternion oldRot = cam.transform.rotation;
            RenderTexture oldTarget = cam.targetTexture;
            float sum = 0f;
            try
            {
                cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from));
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(160, 90, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, 160, 90), 0, 0);
                tex.Apply();
                foreach (Color c in tex.GetPixels()) sum += c.grayscale;
                sum /= 160 * 90;
                Destroy(tex);
            }
            finally
            {
                cam.targetTexture = oldTarget;
                RenderTexture.active = null;
                cam.transform.SetPositionAndRotation(oldPos, oldRot);
                RenderTexture.ReleaseTemporary(rt);
            }
            return sum;
        }
    }
}
