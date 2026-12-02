using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace PalmCity
{
    /// <summary>Vehicle roster checks: every class spawns in its own model, handles differently, and shows up in traffic.</summary>
    public partial class SmokeTest
    {
        static string ShotFolder => Path.Combine(Application.dataPath, "..", "DevLog", "shots");

        /// <summary>Draws the main camera from a given spot into a picture file, picture effects and all.</summary>
        static Texture2D RenderView(Camera cam, Vector3 from, Vector3 lookAt, float fov, int width, int height)
        {
            Vector3 oldPos = cam.transform.position;
            Quaternion oldRot = cam.transform.rotation;
            float oldFov = cam.fieldOfView;
            RenderTexture oldTarget = cam.targetTexture, oldActive = RenderTexture.active;

            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4, name = "Smoke Shot" };
            cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(lookAt - from));
            cam.fieldOfView = fov;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            tex.Apply();

            cam.targetTexture = oldTarget;
            RenderTexture.active = oldActive;
            cam.transform.SetPositionAndRotation(oldPos, oldRot);
            cam.fieldOfView = oldFov;
            rt.Release();
            Object.Destroy(rt);
            return tex;
        }

        static void SaveShot(Texture2D tex, string name)
        {
            try
            {
                Directory.CreateDirectory(ShotFolder);
                File.WriteAllBytes(Path.Combine(ShotFolder, name), tex.EncodeToPNG());
            }
            catch (System.Exception e) { Debug.Log("SMOKE INFO: could not save " + name + ": " + e.Message); }
        }

        /// <summary>True if every material on the vehicle draws with a working shader (no magenta error material).</summary>
        static bool MaterialsOk(GameObject go, out string bad)
        {
            bad = "";
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
            {
                foreach (Material m in r.sharedMaterials)
                {
                    if (m == null || m.shader == null || !m.shader.isSupported || m.shader.name == "Hidden/InternalErrorShader")
                    {
                        bad = r.name + ":" + (m == null ? "null" : m.shader == null ? "no shader" : m.shader.name);
                        return false;
                    }
                }
            }
            return true;
        }

        /// <summary>
        /// Body panels must not glow or be whiter than the albedo limit; only lamps (named "Car Lamp") may glow.
        /// Returns a description of the first offender, or "".
        /// </summary>
        static string OverBright(GameObject go)
        {
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
            {
                foreach (Material m in r.sharedMaterials)
                {
                    if (m == null || m.name.StartsWith("Car Lamp"))
                        continue;
                    if (m.IsKeywordEnabled("_EMISSION") && m.HasProperty("_EmissionColor") && m.GetColor("_EmissionColor").maxColorComponent > 0.01f)
                        return m.name + " glows";
                    // a headlight pool is an additive patch of light on the road, not paint: its tint is the light's colour.
                    // It must be switched off in daylight, which is what makes it safe here
                    if (m.name.StartsWith("Light Pool"))
                    {
                        if (m.HasProperty("_Intensity") && m.GetFloat("_Intensity") > 0.05f && Game.Instance != null && Game.Instance.Clock != null
                            && Game.Instance.Clock.hour > 8f && Game.Instance.Clock.hour < 17f)
                            return m.name + " lit in daylight";
                        continue;
                    }
                    Color c = m.HasProperty("_Color") ? m.color : Color.black;
                    if (c.maxColorComponent > CarModel.MaxAlbedo + 0.05f && m.name != "Car Livery")
                        return $"{m.name} albedo {c.maxColorComponent:F2}";
                }
            }
            return "";
        }

        /// <summary>Share of blown-out (near pure white) pixels in the middle of a picture, where the vehicle is.</summary>
        static float BlownOut(Texture2D shot)
        {
            int w = shot.width, h = shot.height, blown = 0, total = 0;
            Color32[] px = shot.GetPixels32();
            for (int y = (int)(h * 0.2f); y < (int)(h * 0.8f); y++)
                for (int x = w / 4; x < 3 * w / 4; x++)
                {
                    Color32 p = px[y * w + x];
                    total++;
                    if (p.r >= 245 && p.g >= 245 && p.b >= 245) blown++;
                }
            return total > 0 ? blown / (float)total : 0f;
        }

        // a paint per class that shows it off in the lineup
        static readonly int[] LineupPaint = { 4, 0, 9, 7, 1, 5, 0, 8, 2, 2, 0, 2, 2, 0, 10, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 };

        IEnumerator VehicleChecks(Game game, PlayerController player)
        {
            Camera cam = Camera.main;
            float oldHour = game.Clock != null ? game.Clock.hour : 12f;
            bool oldClockFrozen = game.Clock != null && game.Clock.frozen;
            if (game.Clock != null)
            {
                game.Clock.SetHour(16.5f);
                game.Clock.frozen = true;
            }

            // traffic has been running all test long: count the classes on the road before adding any for pictures
            var trafficClasses = new HashSet<VehicleClass>();
            foreach (TrafficCar t in game.Roads.Cars)
                if (t != null && t.Spec != null) trafficClasses.Add(t.Spec.cls);
            Check("traffic mixes at least 5 vehicle classes", trafficClasses.Count >= 5,
                $"classes={trafficClasses.Count} ({string.Join(",", trafficClasses)}) cars={game.Roads.Cars.Count}");

            // ---- every model of every class spawns, wears its model, and draws without error materials ----
            float half = CityBuilder.CitySize * 0.5f;
            Vector3 beach = new Vector3(0f, 0f, -half - 32f);
            player.Teleport(beach + new Vector3(70f, 0.3f, -12f), Quaternion.identity);   // near, but out of the pictures
            yield return new WaitForSeconds(0.5f);

            int spawned = 0, wrongModel = 0, wrongMass = 0;
            // these wear a painted livery (a picture), which must survive the import
            var liveried = new HashSet<string> { "Cargomax", "Lifeline", "Hornet", "Nomad", "Ridgeback", "Furrow", "Reaper", "Spoke", "Promenade",
                "Ridgeline", "Mudlark", "Burrow", "Caddie", "Liftmaster", "Zipper", "Wrecker", "Kickflip" };
            string bareLiveries = "", overBright = "";
            string badMaterials = "", missing = "";
            foreach (VehicleSpec spec in Vehicles.All)
            {
                foreach (string model in spec.models)
                {
                    Car car = Car.Spawn(spec, beach + new Vector3(40f, 0f, 0f), Quaternion.identity, -1, model);
                    spawned++;
                    if (car.ModelName != model) { wrongModel++; missing += " " + spec.name + "/" + model + "=" + (car.ModelName ?? "code-built"); }
                    if (Mathf.Abs(car.Body.mass - spec.mass) > 0.5f || car.Spec != spec) wrongMass++;
                    if (!MaterialsOk(car.gameObject, out string bad)) badMaterials += " " + model + "(" + bad + ")";
                    string bright = OverBright(car.gameObject);
                    if (bright.Length > 0) overBright += " " + model + "(" + bright + ")";
                    if (liveried.Contains(model))
                    {
                        bool textured = false;
                        foreach (Renderer r in car.GetComponentsInChildren<Renderer>(true))
                            foreach (Material m in r.sharedMaterials)
                                if (m != null && m.mainTexture != null && !m.name.StartsWith("Car Surface")) textured = true;
                        if (!textured) bareLiveries += " " + model;
                    }
                    car.gameObject.SetActive(false);
                    Destroy(car.gameObject);
                }
            }
            Check("every vehicle class spawns in each of its models", spawned >= Vehicles.All.Length && wrongModel == 0 && wrongMass == 0,
                $"spawned={spawned} classes={Vehicles.All.Length} wrongModel={wrongModel}{missing} wrongSpec={wrongMass}");
            Check("no vehicle draws with a missing (pink) material", badMaterials.Length == 0, badMaterials);
            Check("liveried vehicles keep their painted textures", bareLiveries.Length == 0, "missing:" + bareLiveries);
            Check("no glowing or over-white body panels (only lamps glow)", overBright.Length == 0, overBright);

            // country vehicles mostly out of town; moving traffic never gets an open vehicle with no rider
            {
                float half2 = CityBuilder.CitySize * 0.5f;
                Vector3 downtown = Vector3.zero, outskirts = new Vector3(half2 * 0.85f, 0f, half2 * 0.85f);
                int ruralDown = 0, ruralOut = 0, ghost = 0;
                bool Rural(VehicleSpec s) => s.cls == VehicleClass.FarmTruck || s.cls == VehicleClass.Tractor || s.cls == VehicleClass.Quad || s.cls == VehicleClass.MountainBike || s.cls == VehicleClass.DirtBike;
                for (int i = 0; i < 400; i++)
                {
                    VehicleSpec d = Vehicles.PickForStreet(downtown, false), o = Vehicles.PickForStreet(outskirts, false);
                    if (Rural(d)) ruralDown++;
                    if (Rural(o)) ruralOut++;
                    if (Vehicles.PickForStreet(outskirts).riderVisible || !Vehicles.PickForStreet(downtown).inTraffic) ghost++;
                }
                Check("farm and off-road vehicles spawn mostly outside downtown", ruralOut > ruralDown * 3 && ruralOut > 40,
                    $"downtown={ruralDown}/400 outskirts={ruralOut}/400");
                Check("moving traffic never carries a riderless bike, quad or cart", ghost == 0, $"ghost picks={ghost}");
            }

            var masses = new HashSet<float>();
            foreach (VehicleSpec spec in Vehicles.All) masses.Add(spec.mass);
            float M(VehicleClass c) => Vehicles.Get(c).mass;
            Check("vehicle masses differ by class", masses.Count >= 10 && M(VehicleClass.BoxTruck) > M(VehicleClass.Van) && M(VehicleClass.Van) > M(VehicleClass.Sedan)
                && M(VehicleClass.Sedan) > M(VehicleClass.Compact) && M(VehicleClass.Compact) > M(VehicleClass.Motorbike),
                $"distinct={masses.Count} box={M(VehicleClass.BoxTruck)} van={M(VehicleClass.Van)} sedan={M(VehicleClass.Sedan)} compact={M(VehicleClass.Compact)} bike={M(VehicleClass.Motorbike)}");

            // ---- pictures: each class close up, then the whole roster side by side ----
            if (cam != null)
            {
                const int w = 640, h = 400, cols = 4;
                int rows = (Vehicles.All.Length + cols - 1) / cols;
                string blownOut = "", blownReport = "";
                var sheet = new Texture2D(w * cols, h * rows, TextureFormat.RGB24, false);
                var fill = new Color32[sheet.width * sheet.height];
                for (int i = 0; i < fill.Length; i++) fill[i] = new Color32(20, 20, 22, 255);
                sheet.SetPixels32(fill);
                for (int i = 0; i < Vehicles.All.Length; i++)
                {
                    VehicleSpec spec = Vehicles.All[i];
                    Car car = Car.Spawn(spec, beach, Quaternion.Euler(0f, 150f, 0f), LineupPaint[i], spec.models[0]);
                    yield return new WaitForSeconds(0.6f);
                    float scale = Mathf.Max(spec.size.z, 2.6f) / 4.4f;
                    Vector3 target = car.transform.position + Vector3.up * (0.35f + spec.size.y * 0.6f);
                    Vector3 eye = car.transform.position + car.transform.rotation * new Vector3(-4.2f, 0f, 5.6f) * scale + Vector3.up * (1.5f + scale * 0.6f);
                    Texture2D shot = RenderView(cam, eye, target, 40f, w, h);
                    float blown = BlownOut(shot);
                    blownReport += $" {spec.name}={blown * 100f:F1}%";
                    if (blown > 0.01f) blownOut += " " + spec.name;
                    int col = i % cols, row = rows - 1 - i / cols;
                    sheet.SetPixels(col * w, row * h, w, h, shot.GetPixels());
                    Destroy(shot);
                    car.gameObject.SetActive(false);
                    Destroy(car.gameObject);
                    yield return null;
                }
                sheet.Apply();
                SaveShot(sheet, "vehicles_closeups.png");
                Check("no vehicle looks washed out in sunlight (under 1% blown-out pixels)", blownOut.Length == 0, "over:" + blownOut + " |" + blownReport);
                Destroy(sheet);

                // two pictures: the city cars, then the country, bikes and odd jobs (the combine looms behind)
                int firstVariety = (int)VehicleClass.FarmTruck;
                for (int group = 0; group < 2; group++)
                {
                    var lineup = new List<Car>();
                    int from = group == 0 ? 0 : firstVariety, to = group == 0 ? firstVariety : Vehicles.All.Length;
                    var members = new List<VehicleSpec>();
                    for (int i = from; i < to; i++)
                        if (Vehicles.All[i].cls != VehicleClass.Combine) members.Add(Vehicles.All[i]);
                    const float spacing = 6.4f;
                    int perRow = (members.Count + 1) / 2;
                    for (int i = 0; i < members.Count; i++)
                    {
                        VehicleSpec spec = members[i];
                        int row = i / perRow, slot = i % perRow;
                        Vector3 at = beach + new Vector3((slot - (perRow - 1) * 0.5f + row * 0.5f) * spacing, 0f, row * 8f - 4f);
                        lineup.Add(Car.Spawn(spec, at, Quaternion.Euler(0f, 160f, 0f), LineupPaint[(int)spec.cls], spec.models[0]));
                    }
                    if (group == 1)
                        lineup.Add(Car.Spawn(Vehicles.Get(VehicleClass.Combine), beach + new Vector3(2f, 0f, 19f), Quaternion.Euler(0f, 160f, 0f), 0, "Reaper"));
                    yield return new WaitForSeconds(0.8f);
                    Texture2D wide = RenderView(cam, beach + new Vector3(0f, 5.5f, -24f), beach + new Vector3(0f, 0.2f, 2f), 52f, 2560, 1080);
                    SaveShot(wide, group == 0 ? "vehicles_lineup.png" : "vehicles_lineup_2.png");
                    Destroy(wide);
                    foreach (Car c in lineup) { c.gameObject.SetActive(false); Destroy(c.gameObject); }
                }

                // ---- riders: the player sits astride, in view, and a pedal bike's legs go round ----
                bool oldOverrideV = GameInput.overrideEnabled;
                Car bike = Car.Spawn(Vehicles.Get(VehicleClass.Bicycle), beach + new Vector3(-20f, 0f, 0f), Quaternion.identity, 0, "Spoke");
                yield return new WaitForSeconds(0.3f);
                player.EnterCar(bike);
                GameInput.overrideEnabled = true;
                GameInput.overrideMove = new Vector2(0f, 1f);
                GameInput.overrideHandbrake = false;
                float thighMin = 999f, thighMax = -999f, farthest = 0f;
                for (float t = 0f; t < 2.5f; t += Time.deltaTime)
                {
                    yield return null;
                    if (t > 1f)
                    {
                        thighMin = Mathf.Min(thighMin, player.Body.LeftThighAngle);
                        thighMax = Mathf.Max(thighMax, player.Body.LeftThighAngle);
                    }
                    farthest = Mathf.Max(farthest, Vector3.Distance(player.transform.position, bike.SeatPosition));
                }
                GameInput.overrideMove = Vector2.zero;
                bool riderShown = player.Body != null && player.Body.gameObject.activeInHierarchy && player.Body.Riding > 0.9f;
                Check("a cyclist is seen riding and pedalling (legs go round, stays on the saddle)",
                    riderShown && thighMax - thighMin > 20f && farthest < 0.5f && bike.Speed > 2f,
                    $"shown={riderShown} thigh swing={thighMax - thighMin:F0}deg off-saddle={farthest:F2}m speed={bike.Speed:F1}");

                // rider pictures: road bike, BMX, mountain bike, dirt bike, quad and scooter, two rows of three
                {
                    const int rw = 640, rh = 480;
                    var riders = new Texture2D(rw * 3, rh * 2, TextureFormat.RGB24, false);
                    VehicleClass[] shown = { VehicleClass.Bicycle, VehicleClass.BMX, VehicleClass.MountainBike, VehicleClass.DirtBike, VehicleClass.Quad, VehicleClass.Scooter };
                    for (int k = 0; k < shown.Length; k++)
                    {
                        Car ride = k == 0 ? bike : Car.Spawn(Vehicles.Get(shown[k]), beach + new Vector3(-20f - k * 12f, 0f, 30f), Quaternion.identity, 0);
                        if (k > 0) { yield return new WaitForSeconds(0.3f); player.EnterCar(ride); }
                        GameInput.overrideMove = new Vector2(0.25f, 0.8f);
                        yield return new WaitForSeconds(1.2f);
                        GameInput.overrideMove = new Vector2(0f, 0f);
                        yield return new WaitForSeconds(0.25f);
                        Vector3 c = ride.transform.position;
                        player.Body.ApplyRidePose();   // the picture is drawn mid-frame, before the rider's LateUpdate pose
                        Texture2D pic = RenderView(cam, c + ride.transform.rotation * new Vector3(-2.8f, 0f, 1.4f) + Vector3.up * 1.3f, c + Vector3.up * 0.85f, 42f, rw, rh);
                        riders.SetPixels((k % 3) * rw, (1 - k / 3) * rh, rw, rh, pic.GetPixels());
                        Destroy(pic);
                        GameInput.overrideMove = Vector2.zero;
                        player.ExitCar();
                        ride.gameObject.SetActive(false);
                        Destroy(ride.gameObject);
                        yield return null;
                    }
                    riders.Apply();
                    SaveShot(riders, "vehicles_riders.png");
                    Destroy(riders);
                }
                GameInput.overrideEnabled = oldOverrideV;
                player.Teleport(beach + new Vector3(70f, 0.3f, -12f), Quaternion.identity);
            }

            // ---- measured on a private straight in the sky, so nothing gets in the way ----
            {
                var track = GameObject.CreatePrimitive(PrimitiveType.Cube);
                track.name = "Smoke Test Track";
                Vector3 origin = new Vector3(0f, 120f, 3000f);
                track.transform.position = origin + new Vector3(0f, -0.5f, 430f);
                track.transform.localScale = new Vector3(Vehicles.All.Length * 10f + 20f, 1f, 900f);
                track.GetComponent<Renderer>().enabled = false;

                var cars = new List<Car>();
                for (int i = 0; i < Vehicles.All.Length; i++)
                {
                    Car c = Car.Spawn(Vehicles.All[i], origin + new Vector3((i - Vehicles.All.Length * 0.5f) * 10f, 0f, 0f), Quaternion.identity, 0);
                    cars.Add(c);
                }
                yield return new WaitForSeconds(0.5f);
                var top = new float[cars.Count];
                var to20 = new float[cars.Count];
                var to5 = new float[cars.Count];
                for (int i = 0; i < cars.Count; i++) to5[i] = -1f;
                for (int i = 0; i < cars.Count; i++) { cars[i].ai = true; cars[i].aiMove = new Vector2(0f, 1f); to20[i] = -1f; }
                for (float t = 0f; t < 9f; t += Time.deltaTime)
                {
                    for (int i = 0; i < cars.Count; i++)
                    {
                        if (cars[i] == null) continue;
                        float s = cars[i].Speed;
                        top[i] = Mathf.Max(top[i], s);
                        if (to20[i] < 0f && s >= 20f) to20[i] = t;
                        if (to5[i] < 0f && s >= 5f) to5[i] = t;
                    }
                    yield return null;
                }
                float Top(VehicleClass c) => top[(int)c];
                float T20(VehicleClass c) => to20[(int)c] < 0f ? 99f : to20[(int)c];
                var report = new System.Text.StringBuilder();
                for (int i = 0; i < cars.Count; i++)
                    report.Append($" {Vehicles.All[i].cls}={top[i]:F1}/{(to20[i] < 0f ? "-" : to20[i].ToString("F1"))}s");
                Check("top speeds: supercar > sports > sedan > pickup and box truck",
                    Top(VehicleClass.Supercar) > Top(VehicleClass.Sports) && Top(VehicleClass.Sports) > Top(VehicleClass.Sedan)
                    && Top(VehicleClass.Sedan) > Top(VehicleClass.Pickup) && Top(VehicleClass.Sedan) > Top(VehicleClass.BoxTruck)
                    && Top(VehicleClass.Pickup) > Top(VehicleClass.BoxTruck),
                    "top m/s / 0-20 m/s:" + report);
                Check("a supercar pulls away quickest and a box truck slowest",
                    T20(VehicleClass.Supercar) < T20(VehicleClass.Sedan) && T20(VehicleClass.Sedan) < T20(VehicleClass.BoxTruck)
                    && T20(VehicleClass.Supercar) <= T20(VehicleClass.Muscle) + 0.3f,
                    $"0-20 m/s: supercar={T20(VehicleClass.Supercar):F1}s sedan={T20(VehicleClass.Sedan):F1}s box truck={T20(VehicleClass.BoxTruck):F1}s");
                float T5(VehicleClass c) => to5[(int)c] < 0f ? 99f : to5[(int)c];
                Check("a tractor is slow but pulls hard off the line; pedal bikes stay at cycling speed",
                    Top(VehicleClass.Tractor) < 13f && T5(VehicleClass.Tractor) <= T5(VehicleClass.Sedan) + 0.05f && Top(VehicleClass.Combine) < Top(VehicleClass.Tractor)
                    && Top(VehicleClass.Bicycle) < 13.5f && Top(VehicleClass.DirtBike) > Top(VehicleClass.Bicycle) * 2f,
                    $"tractor top={Top(VehicleClass.Tractor):F1} 0-5={T5(VehicleClass.Tractor):F2}s sedan 0-5={T5(VehicleClass.Sedan):F2}s combine={Top(VehicleClass.Combine):F1} bicycle={Top(VehicleClass.Bicycle):F1} dirt bike={Top(VehicleClass.DirtBike):F1}");
                foreach (Car c in cars) if (c != null) { c.gameObject.SetActive(false); Destroy(c.gameObject); }
                Destroy(track);
            }

            // ---- two pictures of the roster in traffic ----
            if (cam != null)
            {
                Traffic roads = game.Roads;
                var added = new List<TrafficCar>();
                var street = new List<VehicleSpec>();
                foreach (VehicleSpec s in Vehicles.All) if (s.inTraffic) street.Add(s);
                int shot = 0;
                foreach (Vector2Int at in new[] { new Vector2Int(3, 3), new Vector2Int(5, 2) })
                {
                    Vector3 node = Traffic.Node(at.x, at.y);
                    player.Teleport(node + new Vector3(-82f, 0.3f, -9f), Quaternion.identity);
                    // a queue of mixed vehicles each way along the street
                    for (int k = 0; k < 6; k++)
                    {
                        VehicleSpec spec = street[(k * 3 + shot * 5) % street.Count];
                        if (spec.cls == VehicleClass.Police) spec = Vehicles.Get(VehicleClass.Taxi);
                        Vector3 east = node + Vector3.right * (-66f + k * 10.5f) + Traffic.Right(0) * Traffic.LaneOffset;
                        added.Add(TrafficCar.Create(roads, spec, Vehicles.PickPaint(spec), east, 0, at.x, at.y));
                        VehicleSpec other = street[(k * 5 + 2 + shot * 3) % street.Count];
                        if (other.cls == VehicleClass.Police) other = Vehicles.Get(VehicleClass.Sedan);
                        Vector3 west = node + Vector3.right * (-12f - k * 10.5f) + Traffic.Right(2) * Traffic.LaneOffset;
                        added.Add(TrafficCar.Create(roads, other, Vehicles.PickPaint(other), west, 2, at.x - 1, at.y));
                    }
                    foreach (TrafficCar t in added) if (t != null && !roads.Cars.Contains(t)) roads.Cars.Add(t);
                    yield return new WaitForSeconds(1.2f);
                    Texture2D pic = RenderView(cam, node + new Vector3(-86f, 5.5f, -3f), node + new Vector3(-35f, 0.8f, 0f), 50f, 1920, 1080);
                    SaveShot(pic, $"vehicles_traffic_{++shot}.png");
                    Destroy(pic);
                }
                foreach (TrafficCar t in added)
                {
                    roads.Cars.Remove(t);
                    if (t != null) Destroy(t.gameObject);
                }
            }

            if (game.Clock != null)
            {
                game.Clock.SetHour(oldHour);
                game.Clock.frozen = oldClockFrozen;
            }
            player.Teleport(game.City.PlayerSpawn, Quaternion.identity);
            yield return null;
        }
    }
}
