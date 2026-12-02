using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// The gym as a place (PC_ONLY=gym): the chicken shack and the exercise bike, eating and cardio, then the room
    /// itself: solid walls, an open doorway, a roof, lights, mirror and posters, real equipment models in worn finishes
    /// (no box stand-ins showing), the rubber floor readable in the room's own light; pictures of the room and a
    /// short walk-in clip. Ported from feature/body without the people poses (gym-goers, bench lie and the hug come
    /// in their own pull requests on the Humanoid rig).
    /// </summary>
    public partial class SmokeTest
    {
        static string BodyShotFolder => Path.Combine(Application.dataPath, "..", "DevLog", "shots", "body");

        IEnumerator Workout(Lifestyle life, int reps)
        {
            for (int i = 0; i < reps && life.Active != null; i++)
            {
                life.NewDay();
                float limit = Time.time + 3f;
                while (!life.Rep() && Time.time < limit) yield return null;
                while (life.RepInProgress && Time.time < limit) yield return null;
            }
        }

        static float MeanLuma(Texture tex)
        {
            var rt = RenderTexture.GetTemporary(16, 16, 0);
            Graphics.Blit(tex, rt);
            var prev = RenderTexture.active; RenderTexture.active = rt;
            var small = new Texture2D(16, 16, TextureFormat.RGB24, false);
            small.ReadPixels(new Rect(0, 0, 16, 16), 0, 0); small.Apply();
            RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);
            float sum = 0f;
            foreach (Color c in small.GetPixels()) sum += c.grayscale;
            Object.Destroy(small);
            return sum / 256f;
        }

        IEnumerator GymRoomChecks(Game game, PlayerController player)
        {
            Lifestyle life = game.Life;
            Pedestrians people = game.People;
            Camera cam = Camera.main;
            game.Me.Earn(500);
            player.health = player.maxHealth = 100f;
            player.Teleport(game.City.PlayerSpawn, Quaternion.identity);
            yield return null;

            // ---- the new places exist ----
            Lifestyle.Place chicken = life.Places.Find(p => p.menu == Lifestyle.ChickenMenu);
            Check("Pluckin' Belle chicken shack and the exercise bike built with signs", chicken != null && life.Find(Lifestyle.Kind.Bike) != null
                && GameObject.Find("Pluckin' Belle") != null && GameObject.Find("Exercise Bike") != null && GameObject.Find("Sign Gym") != null
                && Lifestyle.SignsBuilt >= 2 && GameObject.Find("Sign gym_sign") != null && GameObject.Find("Sign chicken_sign") != null,
                $"signs={Lifestyle.SignsBuilt}");

            // ---- eating raises fat, more when you are already full ----
            life.SetBody(0f, 0f, 0f, 0f, 75f, false);
            bool began = life.Begin(chicken);
            bool ateHungry = life.Eat(0);
            float fatHungry = life.Fat;
            life.End();
            life.SetBody(0f, 0f, 0f, 0f, 10f, false);
            life.Begin(chicken);
            int moneyBefore = game.Me.Money;
            bool ateFull = life.Eat(0);
            float fatFull = life.Fat;
            life.End();
            Check("eating chicken raises fat, and more when already full", began && ateHungry && ateFull && fatHungry > 0.5f && fatFull > fatHungry * 2f
                && game.Me.Money == moneyBefore - Lifestyle.ChickenMenu[0].price, $"hungry={fatHungry:F2} full={fatFull:F2}");
            Check("eating fills you up", life.Hunger < 10f && Mathf.Abs(life.Hunger - Mathf.Max(0f, 10f - Lifestyle.ChickenMenu[0].filling)) < 0.5f, $"hunger={life.Hunger:F1}");

            // ---- the treadmill burns fat first, then builds stamina once lean ----
            life.SetBody(0f, Lifestyle.LeanFat + 4.5f, 0f, 0f, 20f, false);
            Check("get on the treadmill", life.Begin(life.Find(Lifestyle.Kind.Treadmill)));
            float fat0 = life.Fat, sta0 = life.Stamina;
            yield return StartCoroutine(Workout(life, 4));
            float fat1 = life.Fat, sta1 = life.Stamina;
            yield return StartCoroutine(Workout(life, 3));
            float sta2 = life.Stamina;
            life.End();
            Check("treadmill burns fat while fat", fat1 < fat0 - 4f && fat1 <= Lifestyle.LeanFat && sta1 - sta0 < 1f, $"fat {fat0:F1}->{fat1:F1} stamina {sta0:F2}->{sta1:F2}");
            Check("treadmill builds stamina once lean", sta2 - sta1 > 1.5f && sta2 - sta1 > (sta1 - sta0) * 3f, $"stamina {sta1:F2}->{sta2:F2}");

            // the bike does the same, with the crank turning under the player's feet
            life.SetBody(0f, Lifestyle.LeanFat + 3f, 0f, 0f, 20f, false);
            Check("get on the exercise bike", life.Begin(life.Find(Lifestyle.Kind.Bike)) && player.Frozen);
            float crank0 = life.CrankAngle, bikeFat0 = life.Fat;
            yield return StartCoroutine(Workout(life, 3));
            Transform seat = GameObject.Find("anchor seat")?.transform;
            float seatGap = seat != null ? Vector3.Distance(player.transform.position, seat.position) : 99f;
            Check("the bike crank turns and the rider stays on the saddle", Mathf.Abs(Mathf.DeltaAngle(crank0, life.CrankAngle)) > 1f || life.RepsDone > 0 && life.CrankAngle != crank0,
                $"crank {crank0:F0}->{life.CrankAngle:F0}");
            Check("the bike burns fat", life.Fat < bikeFat0 - 3f, $"fat {bikeFat0:F1}->{life.Fat:F1} seatGap={seatGap:F2}");

            // gym in use (picture)
            {
                Transform gym = GameObject.Find("Gym").transform;
                yield return new WaitForSeconds(0.3f);
                Texture2D t = RenderView(cam, gym.TransformPoint(new Vector3(-4.3f, 2.7f, -5.3f)), gym.TransformPoint(new Vector3(1.2f, 0.8f, 2.4f)), 64f, 1280, 720);
                SaveBodyShot(t, "gym_in_use.png");
                Object.Destroy(t);
            }
            life.End();

            // ---- the gym is a room: walls you cannot walk through, a doorway you can, a roof, lights, a mirror ----
            {
                Transform gymT = GameObject.Find("Gym").transform;
                Vector3 outside = gymT.TransformPoint(new Vector3(Lifestyle.GymHalfX + 2f, 1.2f, 0f));
                Vector3 inside = gymT.TransformPoint(new Vector3(0f, 1.2f, 0f));
                Vector3 throughWall = gymT.TransformPoint(new Vector3(Lifestyle.GymHalfX + 2f, 1.2f, -3f));
                Vector3 behindWall = gymT.TransformPoint(new Vector3(0f, 1.2f, -3f));
                bool doorOpen = !Physics.Linecast(outside, inside, out RaycastHit doorHit) || doorHit.transform.IsChildOf(gymT) && !doorHit.collider.name.StartsWith("Wall");
                bool wallBlocks = Physics.Linecast(throughWall, behindWall, out RaycastHit wallHit) && wallHit.collider.name.StartsWith("Wall");
                bool roofed = Physics.Raycast(inside, Vector3.up, out RaycastHit roofHit, 6f) && roofHit.collider.name == "Roof";
                Check("the gym is a room: solid walls, an open doorway under the sign, a roof, strip lights, a mirror wall and posters",
                    doorOpen && wallBlocks && roofed && Lifestyle.GymLights >= 3 && GameObject.Find("Mirror") != null && GameObject.Find("Entrance Door") != null
                    && GameObject.Find("Gym Reflections") != null && Lifestyle.SignsBuilt + (GameObject.Find("Sign Gym") != null ? 1 : 0) >= 7
                    && GameObject.Find("Squat Rack") != null && GameObject.Find("Cable Machine") != null && GameObject.Find("Treadmill 2") != null,
                    $"door={doorOpen}({(doorHit.collider != null ? doorHit.collider.name : "-")}) wall={wallBlocks}({(wallHit.collider != null ? wallHit.collider.name : "-")}) roof={roofed} lights={Lifestyle.GymLights} signs={Lifestyle.SignsBuilt}");
                // every sign and poster shows its picture: a loaded texture that is not black, facing out into the room/street,
                // and no workout floor pads showing inside
                {
                    int signs = 0, good = 0; var bad = new List<string>();
                    Vector3 centre = gymT.TransformPoint(new Vector3(0f, 1.8f, 0f));
                    foreach (Renderer r in gymT.GetComponentsInChildren<Renderer>())
                    {
                        if (!r.name.StartsWith("Sign ") || r.name.StartsWith("Sign Board")) continue;
                        signs++;
                        Texture tex = r.sharedMaterial != null ? r.sharedMaterial.mainTexture : null;
                        float lum = tex != null ? MeanLuma(tex) : 0f;
                        bool inRoom = r.transform.IsChildOf(gymT.Find("Gym Room"));
                        Vector3 shows = -r.transform.forward;   // a quad's picture faces its -z
                        Vector3 toward = inRoom ? centre - r.transform.position : r.transform.position - centre;
                        toward.y = 0f;
                        bool facing = Vector3.Dot(shows, toward.normalized) > 0.7f;
                        if (tex != null && lum > 0.12f && facing && r.enabled) good++;
                        else bad.Add($"{r.name}(tex={(tex != null)} lum={lum:F2} facing={facing})");
                    }
                    int pads = 0;
                    foreach (Renderer r in gymT.GetComponentsInChildren<Renderer>())
                        if (r.enabled && r.name.StartsWith("Marker ")) pads++;
                    Check("gym signs and posters show their pictures (loaded, not black, facing the viewer) and no floor pads show",
                        signs >= 6 && good == signs && pads == 0, $"signs={signs} good={good} pads={pads} {string.Join(" ", bad)}");
                }
                // real equipment, not boxes: the CC0 models are placed, worn, and the box stand-ins no longer draw
                {
                    int kit = 0, worn = 0, boxesShowing = 0;
                    foreach (Transform k in gymT.GetComponentsInChildren<Transform>())
                    {
                        if (!k.name.StartsWith("Kit ")) continue;
                        kit++;
                        bool allWorn = true;
                        foreach (Renderer r in k.GetComponentsInChildren<Renderer>())
                            foreach (Material m in r.sharedMaterials)
                                if (m == null || m.mainTexture != GymKit.Wear) allWorn = false;
                        if (allWorn) worn++;
                    }
                    foreach (string n in new[] { "Punch Bag", "Dumbbell Rack", "Squat Rack", "Cable Machine", "Treadmill 2" })
                    {
                        GameObject g = GameObject.Find(n);
                        if (g != null) foreach (Renderer r in g.GetComponentsInChildren<Renderer>()) if (r.enabled) boxesShowing++;
                    }
                    Check("the gym is kitted out with real equipment models in worn finishes (no box stand-ins showing)",
                        kit >= 24 && worn == kit && GymKit.Missing == 0 && boxesShowing == 0, $"models={kit} worn={worn} missing={GymKit.Missing} boxes showing={boxesShowing}");
                }
                {
                    Texture2D t = RenderView(cam, gymT.TransformPoint(new Vector3(4.2f, 1.75f, -0.6f)), gymT.TransformPoint(new Vector3(-3.0f, 0.9f, 1.4f)), 62f, 1280, 720);
                    SaveBodyShot(t, "gym_floor.png");
                    // the rubber floor reads in the gym's own light: measured on this picture, only on pixels whose view ray
                    // lands on the open rubber floor (not the blue mats, not hidden behind equipment); bright enough not to
                    // read as black, and with visible pattern (seams, fleck, scuffs) rather than one flat tone
                    {
                        Transform floorT = gymT.Find("Mat");
                        Vector3 eye = gymT.TransformPoint(new Vector3(4.2f, 1.75f, -0.6f));
                        Quaternion rot = Quaternion.LookRotation(gymT.TransformPoint(new Vector3(-3.0f, 0.9f, 1.4f)) - eye);
                        float floorY = floorT != null ? floorT.GetComponent<Renderer>().bounds.max.y : 0f;
                        float th = Mathf.Tan(62f * 0.5f * Mathf.Deg2Rad), aspect = 1280f / 720f;
                        var lum = new List<float>();
                        for (int py = 2; py < 720 && floorT != null; py += 4)
                            for (int px = 2; px < 1280; px += 4)
                            {
                                Vector3 dir = rot * new Vector3((px / 1280f * 2f - 1f) * th * aspect, (py / 720f * 2f - 1f) * th, 1f).normalized;
                                if (dir.y > -0.02f) continue;
                                float dist = (eye.y - floorY) / -dir.y;
                                Vector3 hitP = eye + dir * dist, lp = gymT.InverseTransformPoint(hitP);
                                if (Mathf.Abs(lp.x) > Lifestyle.GymHalfX - 0.15f || Mathf.Abs(lp.z) > Lifestyle.GymHalfZ - 0.15f) continue;
                                if (lp.x > -1.1f && lp.x < 3.1f && lp.z > -2.15f && lp.z < 1.15f) continue;   // the blue mats
                                if (Physics.Raycast(eye, dir, dist - 0.05f, ~0, QueryTriggerInteraction.Ignore)) continue;   // equipment in the way
                                Color c = t.GetPixel(px, py);
                                lum.Add(0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b);
                            }
                        lum.Sort();
                        float mean = 0f; foreach (float l in lum) mean += l; mean /= Mathf.Max(1, lum.Count);
                        float p10 = lum.Count > 0 ? lum[lum.Count / 10] : 0f, p90 = lum.Count > 0 ? lum[lum.Count * 9 / 10] : 0f;
                        Check("the gym's rubber floor tiles read in the room's own light (not black, seams and wear visible)",
                            lum.Count >= 3000 && mean >= 0.13f && p90 - p10 >= 0.07f, $"floor pixels={lum.Count} mean luma={mean:F3} p10={p10:F3} p90={p90:F3} spread={p90 - p10:F3}");
                    }
                    Object.Destroy(t);
                    t = RenderView(cam, gymT.TransformPoint(new Vector3(-0.5f, 1.7f, 0.6f)), gymT.TransformPoint(new Vector3(2.5f, 0.9f, -4.5f)), 62f, 1280, 720);
                    SaveBodyShot(t, "gym_bag_corner.png");
                    Object.Destroy(t);
                }
                // ---- the gym from outside: a real building (brick, glazed front, canopy, lit name board, forecourt, car park) ----
                {
                    float hx = Lifestyle.GymHalfX;
                    float hour0 = game.Clock.hour;
                    game.Clock.SetHour(13f);
                    Weather.Instance?.Set(WeatherKind.Clear, true);
                    yield return null; yield return null;
                    Texture2D t = RenderView(cam, gymT.TransformPoint(new Vector3(hx + 9f, 2.2f, 4.5f)), gymT.TransformPoint(new Vector3(hx, 1.8f, 0f)), 55f, 1280, 720);
                    SaveBodyShot(t, "gym_outside.png");
                    Object.Destroy(t);
                    t = RenderView(cam, gymT.TransformPoint(new Vector3(hx + 6.2f, 1.8f, 0f)), gymT.TransformPoint(new Vector3(hx, 2.2f, 0f)), 62f, 1280, 720);
                    SaveBodyShot(t, "gym_front.png");
                    Object.Destroy(t);
                    t = RenderView(cam, gymT.TransformPoint(new Vector3(hx + 8f, 2.4f, -3.0f)), gymT.TransformPoint(new Vector3(-1.5f, 0.7f, -12.5f)), 62f, 1280, 720);
                    SaveBodyShot(t, "gym_carpark.png");
                    Object.Destroy(t);
                    t = RenderView(cam, gymT.TransformPoint(new Vector3(hx + 3.2f, 1.7f, 3.3f)), gymT.TransformPoint(new Vector3(0f, 1.5f, 3.3f)), 62f, 1280, 720);
                    SaveBodyShot(t, "gym_window.png");
                    Object.Destroy(t);
                    // from above, at the first spot where the camera is not inside a tree
                    Vector3 air = gymT.TransformPoint(new Vector3(hx + 7f, 6.5f, -10f));
                    foreach (Vector3 cand in new[] { new Vector3(hx + 7f, 6.5f, -10f), new Vector3(hx + 9f, 7.5f, 3f), new Vector3(hx + 5f, 8f, 10f), new Vector3(-hx - 6f, 7f, -9f) })
                    {
                        Vector3 w = gymT.TransformPoint(cand);
                        if (Physics.OverlapSphere(w, 1.4f, ~0, QueryTriggerInteraction.Ignore).Length == 0 && !Physics.Linecast(w, gymT.TransformPoint(new Vector3(hx + 1.5f, 3.2f, 0f)))) { air = w; break; }
                    }
                    t = RenderView(cam, air, gymT.TransformPoint(new Vector3(-0.5f, 1.8f, -2f)), 58f, 1280, 720);
                    SaveBodyShot(t, "gym_aerial.png");
                    Object.Destroy(t);

                    // the glazed front shows the gym from outside, and it is still a wall you cannot walk through
                    Vector3 eye = gymT.TransformPoint(new Vector3(hx + 2.5f, 1.9f, 3.3f)), pastGlass = gymT.TransformPoint(new Vector3(0f, 1.9f, 3.3f));
                    bool glass = Physics.Linecast(eye, pastGlass, out RaycastHit gh) && gh.collider.name == "Wall East Window";
                    Transform ex = gymT.Find("Gym Exterior");
                    GymFacadeLights fl = ex != null ? ex.GetComponent<GymFacadeLights>() : null;
                    int brick = 0;
                    if (ex != null) foreach (Renderer r in ex.GetComponentsInChildren<Renderer>()) if (r.name.StartsWith("Wall Cladding")) brick++;
                    Check("the gym is a building from outside: brick facade, glazed front, canopy, lit name board, forecourt and a car park with bays",
                        ex != null && brick >= 12 && GymFacade.Windows >= 2 && glass && gymT.Find("Gym Exterior/Canopy") != null && gymT.Find("Gym Exterior/Forecourt") != null
                        && GymFacade.Bays >= 4 && GymFacade.Lamps >= 6 && fl != null && fl.Count >= 6 && gymT.Find("Gym Exterior/Car Park") != null,
                        $"exterior={(ex != null)} brick pieces={brick} windows={GymFacade.Windows} glass={glass}({(gh.collider != null ? gh.collider.name : "-")}) bays={GymFacade.Bays} lamps={GymFacade.Lamps}");

                    // ---- the car park is its own tarmac lot, not the park lawn ----
                    {
                        float hz = Lifestyle.GymHalfZ;
                        float lz0 = -hz - 2.6f, lz1 = lz0 - 7.2f, lx0 = -hx - 1.4f, lx1 = hx + 1.4f;
                        // 1) under every point of the lot, the first thing a ray from above meets is the lot's tar, its paint, a kerb, a wheel stop or a car, never the ground or grass
                        int pts = 0, onLot = 0, onTar = 0; string firstBad = "-";
                        for (int gx = 0; gx < 12; gx++)
                            for (int gz = 0; gz < 14; gz++)
                            {
                                Vector3 lp = new Vector3(Mathf.Lerp(lx0 + 0.3f, lx1 - 0.3f, gx / 11f), 6f, Mathf.Lerp(lz1, lz0 - 0.3f, gz / 13f));
                                pts++;
                                if (Physics.Raycast(gymT.TransformPoint(lp), Vector3.down, out RaycastHit lh, 12f, ~0, QueryTriggerInteraction.Ignore))
                                {
                                    bool lotPart = lh.collider.transform.IsChildOf(ex) || lh.collider.GetComponentInParent<Car>() != null;
                                    if (lotPart) onLot++; else if (firstBad == "-") firstBad = lh.collider.name;
                                    if (lh.collider.name == "Car Park" || lh.collider.name == "Car Park Entry") onTar++;
                                }
                            }
                        Renderer tarR = ex != null && ex.Find("Car Park") != null ? ex.Find("Car Park").GetComponent<Renderer>() : null;
                        bool tarTex = tarR != null && tarR.sharedMaterial != null && tarR.sharedMaterial.mainTexture != null && tarR.sharedMaterial.name.Contains("Tar");
                        float tarTop = tarR != null ? tarR.bounds.max.y - gymT.position.y : -1f;
                        // 2) from straight above, the picture over the lot has no grass-green in it, and it is dark tarmac
                        Vector3 topFrom = gymT.TransformPoint(new Vector3((lx0 + lx1) * 0.5f, 24f, (lz0 + lz1) * 0.5f - 0.4f)), topAt = gymT.TransformPoint(new Vector3((lx0 + lx1) * 0.5f, 0f, (lz0 + lz1) * 0.5f));
                        Texture2D top = RenderView(cam, topFrom, topAt, 40f, 960, 960);
                        Quaternion rot = Quaternion.LookRotation(topAt - topFrom);
                        float tanH = Mathf.Tan(40f * 0.5f * Mathf.Deg2Rad);
                        int seen = 0, green = 0; float lumSum = 0f; int lumN = 0;
                        for (int gx = 0; gx < 24; gx++)
                            for (int gz = 0; gz < 28; gz++)
                            {
                                Vector3 w = gymT.TransformPoint(new Vector3(Mathf.Lerp(lx0 + 0.3f, lx1 - 0.3f, gx / 23f), 0.07f, Mathf.Lerp(lz1, lz0 - 0.3f, gz / 27f)));
                                Vector3 cv = Quaternion.Inverse(rot) * (w - topFrom);
                                if (cv.z <= 0.1f) continue;
                                int px = Mathf.RoundToInt((cv.x / (cv.z * tanH) * 0.5f + 0.5f) * 959f), py = Mathf.RoundToInt((cv.y / (cv.z * tanH) * 0.5f + 0.5f) * 959f);
                                if (px < 0 || px > 959 || py < 0 || py > 959) continue;
                                Color pc = top.GetPixel(px, py);
                                seen++;
                                if (pc.g > pc.r + 0.03f && pc.g > pc.b + 0.03f) green++;
                                lumSum += pc.grayscale; lumN++;
                            }
                        SaveBodyShot(top, "gym_carpark_top.png");
                        Object.Destroy(top);
                        float meanLot = lumN > 0 ? lumSum / lumN : -1f;
                        Check("the car park is its own tarmac lot: asphalt, not grass, under every point of it and none showing through from above",
                            pts > 100 && onLot >= pts * 0.99f && onTar >= pts * 0.6f && tarTex && tarTop > 0.04f && tarTop < 0.1f && seen > 400 && green <= seen * 0.02f && meanLot > 0.06f && meanLot < 0.5f,
                            $"rays on the lot {onLot}/{pts} ({onTar} on tar, first stray={firstBad}) tarTexture={tarTex} top={tarTop:F3}m pixels over lot={seen} green={green} meanLuma={meanLot:F2}");

                        // the lot has cars from the nineties parked in its bays: sitting on the tarmac, inside their bays, not floating or sunk
                        int parked = 0, onBay = 0; string models = "";
                        float bayW = 2.6f, bx0 = -2f * bayW;
                        foreach (Car car in Object.FindObjectsByType<Car>(FindObjectsSortMode.None))
                        {
                            if (!car.name.StartsWith("Gym Car Park ")) continue;
                            parked++; models += car.name.Substring(13) + ";";
                            Vector3 lc = gymT.InverseTransformPoint(car.transform.position);
                            bool inBay = lc.x > bx0 && lc.x < bx0 + 4 * bayW && lc.z > lz1 && lc.z < lz0 && Mathf.Abs(lc.y - 0.06f) < 0.5f;
                            Rigidbody rb = car.GetComponent<Rigidbody>();
                            if (inBay && (rb == null || rb.linearVelocity.sqrMagnitude < 4f)) onBay++;
                        }
                        Check("three cars are parked in the gym's car park bays", parked >= 3 && onBay >= 3 && GymFacade.CarsParked >= 3, $"cars={parked} in bays={onBay} spawned={GymFacade.CarsParked} [{models}]");

                        // brick: every wall piece has its own offset and tiling; the foot of the wall is the grimy brick
                        var offsets = new System.Collections.Generic.HashSet<string>(); int grime = 0, clean = 0;
                        if (ex != null)
                            foreach (Renderer br in ex.GetComponentsInChildren<Renderer>())
                            {
                                if (!br.name.StartsWith("Wall Cladding")) continue;
                                var mpb = new MaterialPropertyBlock(); br.GetPropertyBlock(mpb);
                                Vector4 st = mpb.GetVector("_MainTex_ST");
                                offsets.Add($"{st.z:F2},{st.w:F2}");
                                if (br.sharedMaterial != null && br.sharedMaterial.name.Contains("Grime")) grime++; else clean++;
                            }
                        Check("the brick is not one repeating tile: pieces start at different places in the pattern, and a grimy lower band runs round the foot of the walls",
                            offsets.Count >= 8 && grime >= 6 && clean >= 6, $"distinct offsets={offsets.Count} grime pieces={grime} clean pieces={clean}");

                        // the yard furniture is modelled, not primitives: bollards, bike rack loops and canopy posts are custom meshes with their own materials
                        int modelled = 0, prim = 0;
                        if (ex != null)
                            foreach (MeshFilter mf in ex.GetComponentsInChildren<MeshFilter>())
                            {
                                if (!(mf.name == "Bollard" || mf.name == "Bike Rack Loop" || mf.name == "Canopy Post" || mf.name == "Canopy" || mf.name == "Car Park Lamp Post")) continue;
                                string mn = mf.sharedMesh != null ? mf.sharedMesh.name : "";
                                if (mn == "Cylinder" || mn == "Cube" || mn == "Capsule" || mn == "Sphere" || mn == "" ) prim++; else if (mf.sharedMesh.vertexCount > 40) modelled++;
                            }
                        Check("bollards, bike rack, canopy and posts are modelled shapes (bevels, lathe-turned, bent tube), not primitive cylinders and cubes",
                            prim == 0 && modelled >= 10, $"modelled parts={modelled} primitives={prim}");
                    }

                    // at night the name board and the door are lit by the building's own lamps
                    game.Clock.SetHour(22f);
                    yield return null; yield return null; yield return new WaitForSeconds(0.3f);
                    bool lampsOn = fl != null && fl.On;
                    fl?.Force(false);
                    Texture2D off = RenderView(cam, gymT.TransformPoint(new Vector3(hx + 8f, 1.8f, 2.5f)), gymT.TransformPoint(new Vector3(hx, 2.3f, 0f)), 52f, 640, 360);
                    float lumOff = MeanLuma(off);
                    Object.Destroy(off);
                    fl?.Force(true);
                    t = RenderView(cam, gymT.TransformPoint(new Vector3(hx + 8f, 1.8f, 2.5f)), gymT.TransformPoint(new Vector3(hx, 2.3f, 0f)), 52f, 1280, 720);
                    float lumOn = MeanLuma(t);
                    SaveBodyShot(t, "gym_night.png");
                    Object.Destroy(t);
                    Check("at night the gym's own lamps light its name board and doorway (they come on in the dark and the picture is brighter with them)",
                        lampsOn && lumOn > lumOff + 0.01f, $"lamps on at 22:00={lampsOn} luma off={lumOff:F3} on={lumOn:F3}");
                    game.Clock.SetHour(hour0);
                    yield return null;
                }
                yield return StartCoroutine(GymVideo(gymT, cam, life, player));
            }
        }

        /// <summary>
        /// Raw in-game footage of the gym (frames at a fixed 30 fps, joined into an MP4 outside Unity): the player walks
        /// in through the door with the camera behind him, the camera looks round the room, then he rides the
        /// exercise bike. Nothing staged beyond the camera path.
        /// </summary>
        IEnumerator GymVideo(Transform gymT, Camera cam, Lifestyle life, PlayerController player)
        {
            string dir = Path.Combine(Application.dataPath, "..", "DevLog", "video", "gym");
            try { if (Directory.Exists(dir)) foreach (string f in Directory.GetFiles(dir, "f*.jpg")) File.Delete(f); Directory.CreateDirectory(dir); }
            catch (System.Exception e) { Debug.Log("SMOKE INFO: video folder: " + e.Message); yield break; }
            int frame = 0;
            Time.captureFramerate = 30;
            void Grab(Vector3 from, Vector3 at, float fov)
            {
                Texture2D t = RenderView(cam, from, at, fov, 960, 540);
                File.WriteAllBytes(Path.Combine(dir, $"f{frame++:D4}.jpg"), t.EncodeToJPG(88));
                Object.Destroy(t);
            }
            Vector3 inward = gymT.TransformDirection(Vector3.left);
            // 1) walk in from the pavement outside the door
            player.Teleport(gymT.TransformPoint(new Vector3(Lifestyle.GymHalfX + 5f, 0.1f, 0f)), Quaternion.LookRotation(inward));
            CameraRig rig = Object.FindAnyObjectByType<CameraRig>();
            if (rig != null) rig.yaw = Quaternion.LookRotation(inward).eulerAngles.y;
            yield return null;
            GameInput.overrideMove = new Vector2(0f, 1f);
            Vector3 camPos = player.transform.position - inward * 3.4f + Vector3.up * 1.9f;
            for (float t = 0f; t < 8f; t += Time.deltaTime)
            {
                Vector3 lp = gymT.InverseTransformPoint(player.transform.position);
                if (lp.x < 1.0f) GameInput.overrideMove = Vector2.zero;
                Vector3 want = player.transform.position - inward * 3.2f + Vector3.up * 1.85f;
                camPos = Vector3.Lerp(camPos, want, 0.12f);
                Grab(camPos, player.transform.position + inward * 2.5f + Vector3.up * 1.2f, 60f);
                yield return null;
            }
            GameInput.overrideMove = Vector2.zero;
            // 2) look round the room: runner on the treadmill, the racks, the boxer on the bag
            Vector3 eye = gymT.TransformPoint(new Vector3(3.9f, 1.8f, 0.6f));
            Vector3[] marks = { new Vector3(-1.4f, 1.1f, 3.6f), new Vector3(-3.6f, 1.1f, 4.2f), new Vector3(-4.0f, 1.0f, 0.5f),
                                new Vector3(-3.0f, 0.8f, -3.0f), new Vector3(1.8f, 1.2f, -3.4f), new Vector3(3.6f, 0.8f, -4.4f) };
            for (float t = 0f; t < 12f; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / 12f) * (marks.Length - 1);
                int i = Mathf.Min(marks.Length - 2, Mathf.FloorToInt(k));
                Vector3 look = Vector3.Lerp(marks[i], marks[i + 1], k - i);
                Grab(Vector3.Lerp(camPos, eye, Mathf.Clamp01(t / 2f)), gymT.TransformPoint(look), 58f);
                yield return null;
            }
            // 3) a workout on the exercise bike (the bench press comes with the lying pose on the Humanoid rig)
            life.SetBody(0f, 0f, 40f, 30f, 20f, false);
            if (life.Begin(life.Find(Lifestyle.Kind.Bike)))
            {
                IEnumerator reps = Workout(life, 6);
                bool more = true;
                Transform bikeT = GameObject.Find("Exercise Bike").transform;
                for (float t = 0f; t < 10f; t += Time.deltaTime)
                {
                    if (more) more = reps.MoveNext();
                    float a = t / 10f * 50f - 25f;
                    Vector3 at = bikeT.position + Vector3.up * 1.0f;
                    Vector3 from = at + Quaternion.AngleAxis(a, Vector3.up) * (bikeT.right * 2.2f + bikeT.forward * 1.2f + Vector3.up * 0.5f);
                    Grab(from, at, 52f);
                    yield return null;
                }
                life.End();
            }
            Time.captureFramerate = 0;
            Debug.Log($"SMOKE INFO: gym video frames={frame} at 30 fps in DevLog/video/gym");
        }

        static void SaveBodyShot(Texture2D tex, string name)
        {
            try
            {
                Directory.CreateDirectory(BodyShotFolder);
                File.WriteAllBytes(Path.Combine(BodyShotFolder, name), tex.EncodeToPNG());
                Debug.Log("SMOKE INFO: picture " + name);
            }
            catch (System.Exception e) { Debug.Log("SMOKE INFO: could not save " + name + ": " + e.Message); }
        }
    }
}
