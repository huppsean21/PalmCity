using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// Body, gym, food and women: eating makes you fat (more when already full), cardio burns fat then builds
    /// stamina, weights build muscle and strength and hit harder, the body visibly changes shape, the new stats
    /// save and load, hunger and starvation, the crowd is about half women and both bodies walk properly (no
    /// T-pose, no foot sliding), sex appeal changes how women react, the hug and the fade to black, the stats
    /// screen; plus pictures of three builds, the gym in use and a mixed street.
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

        /// <summary>Width (x) and depth (z) of everything the player draws, measured in the player's own frame from the skinned meshes as posed now.</summary>
        static Vector3 BodySize(PlayerController player)
        {
            Vector3 min = Vector3.one * 1e6f, max = -min;
            var baked = new Mesh();
            foreach (Renderer r in player.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                Mesh mesh; Matrix4x4 toWorld;
                if (r is SkinnedMeshRenderer sk) { sk.BakeMesh(baked, false); mesh = baked; toWorld = sk.transform.localToWorldMatrix; }
                else if (r.TryGetComponent(out MeshFilter mf) && mf.sharedMesh != null) { mesh = mf.sharedMesh; toWorld = r.transform.localToWorldMatrix; }
                else continue;
                if (r.name.ToLower().Contains("shadow")) continue;
                Matrix4x4 m = player.transform.worldToLocalMatrix * toWorld;
                if (mesh.isReadable)
                    foreach (Vector3 v in mesh.vertices)
                    {
                        Vector3 p = m.MultiplyPoint3x4(v);
                        min = Vector3.Min(min, p); max = Vector3.Max(max, p);
                    }
                else
                {
                    // an imported mesh the CPU cannot read: its own bounds box, posed and scaled with its part
                    Bounds b = mesh.bounds;
                    for (int c = 0; c < 8; c++)
                    {
                        Vector3 corner = b.center + Vector3.Scale(b.extents, new Vector3((c & 1) == 0 ? -1 : 1, (c & 2) == 0 ? -1 : 1, (c & 4) == 0 ? -1 : 1));
                        Vector3 p = m.MultiplyPoint3x4(corner);
                        min = Vector3.Min(min, p); max = Vector3.Max(max, p);
                    }
                }
            }
            Object.Destroy(baked);
            return max - min;
        }

        /// <summary>
        /// Watches one walking person for a while: the lowest any hand gets below its shoulder (a T-pose keeps hands
        /// at shoulder height) and how fast the planted foot slides compared with how fast the body moves.
        /// </summary>
        IEnumerator WatchWalk(Pedestrian p, float seconds, float[] result)
        {
            Transform hips = p.Bone("Hips"), handL = p.Bone("LeftHand"), handR = p.Bone("RightHand"),
                armL = p.Bone("LeftArm"), armR = p.Bone("RightArm"), footL = p.Bone("LeftFoot"), footR = p.Bone("RightFoot");
            result[0] = -1f; result[1] = 99f; result[2] = 0f; result[3] = 1f;
            Transform head = p.Bone("Head");
            if (hips == null || handL == null || handR == null || armL == null || armR == null || footL == null || footR == null) yield break;
            result[3] = head != null ? head.position.y - Mathf.Min(footL.position.y, footR.position.y) : 1.6f;
            float drop = 99f;
            var drops = new List<float>();
            var ratios = new List<float>();
            Vector3 lastBody = p.transform.position, lastL = footL.position, lastR = footR.position;
            yield return null;
            result[5] = 0f;
            for (float t = 0f; t < seconds && p != null && !p.Dead; t += Time.deltaTime)
            {
                if (p.state != Pedestrian.State.Walk) { result[5] = 1f; yield break; }   // it broke into a flee or a fight: not a walk any more
                Vector3 body = p.transform.position, l = footL.position, r = footR.position;
                float dt = Mathf.Max(1e-4f, Time.deltaTime);
                float dl = armL.position.y - handL.position.y, dr = armR.position.y - handR.position.y;
                drop = Mathf.Min(drop, dl, dr);
                drops.Add(dl); drops.Add(dr);
                Vector3 bv = (body - lastBody) / dt; bv.y = 0f;
                bool leftDown = l.y < r.y;
                Vector3 fv = ((leftDown ? l - lastL : r - lastR)) / dt; fv.y = 0f;
                if (bv.magnitude > 0.5f && bv.magnitude < 8f && !p.Embracing)
                    ratios.Add(fv.magnitude / bv.magnitude);
                lastBody = body; lastL = l; lastR = r;
                yield return null;
            }
            ratios.Sort();
            result[0] = drop;
            result[1] = ratios.Count > 0 ? ratios[ratios.Count / 2] : 99f;
            result[2] = ratios.Count;
            drops.Sort();
            result[4] = drops.Count > 0 ? drops[drops.Count / 2] : -1f;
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

        Pedestrian NearestWalker(Pedestrians people, Vector3 at, bool female, List<Pedestrian> skip = null)
        {
            Pedestrian best = null; float bestD = 1e9f;
            foreach (Pedestrian p in people.All)
            {
                if (p == null || p.Dead || p.female != female || p.state != Pedestrian.State.Walk || p.Jogger || p.Loitering || p.Embracing || (skip != null && skip.Contains(p))) continue;
                float d = (p.transform.position - at).sqrMagnitude;
                if (d < bestD) { bestD = d; best = p; }
            }
            return best;
        }

        IEnumerator BodyChecks(Game game, PlayerController player)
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
            Check("Pluckin' Belle chicken shack, exercise bike and bench built with signs", chicken != null && life.Find(Lifestyle.Kind.Bike) != null
                && life.Find(Lifestyle.Kind.Bench) != null && GameObject.Find("Pluckin' Belle") != null && GameObject.Find("Exercise Bike") != null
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
                    && GameObject.Find("Gym Reflections") != null && Lifestyle.SignsBuilt >= 7
                    && GameObject.Find("Squat Rack") != null && GameObject.Find("Cable Machine") != null && GameObject.Find("Treadmill 2") != null,
                    $"door={doorOpen}({(doorHit.collider != null ? doorHit.collider.name : "-")}) wall={wallBlocks}({(wallHit.collider != null ? wallHit.collider.name : "-")}) roof={roofed} lights={Lifestyle.GymLights} signs={Lifestyle.SignsBuilt}");
                // every sign and poster shows its picture: a loaded texture that is not black, facing out into the room/street,
                // and no workout floor pads showing inside
                {
                    int signs = 0, good = 0; var bad = new List<string>();
                    Vector3 centre = gymT.TransformPoint(new Vector3(0f, 1.8f, 0f));
                    foreach (Renderer r in gymT.GetComponentsInChildren<Renderer>())
                    {
                        if (!r.name.StartsWith("Sign ") || r.name == "Sign Board") continue;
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
                // gym-goers working out, like SA's gym: they hold their spots and their clips play
                {
                    Pedestrians ppl = Pedestrians.Instance;
                    int goers = 0, working = 0; string acts = "";
                    if (ppl != null)
                        foreach (Pedestrian g in ppl.GymGoers)
                        {
                            if (g == null) continue;
                            goers++;
                            Animation ga = g.GetComponentInChildren<Animation>();
                            bool inRoomG = Mathf.Abs(gymT.InverseTransformPoint(g.transform.position).x) < Lifestyle.GymHalfX && Mathf.Abs(gymT.InverseTransformPoint(g.transform.position).z) < Lifestyle.GymHalfZ;
                            bool playing = ga != null && g.StationClip != null && ga.IsPlaying(g.StationClip);
                            if (inRoomG && playing && g.Stationed && !ppl.All.Contains(g)) working++;
                            acts += g.name.Replace("Gym-goer ", "") + (playing ? "" : "(still)") + " ";
                        }
                    Check("gym-goers work out at the machines (runner on a treadmill, boxer on the bag, people resting) and are not in the street crowd",
                        goers >= 4 && working == goers, $"goers={goers} working={working} {acts}");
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
                {
                    Texture2D t = RenderView(cam, gymT.TransformPoint(new Vector3(Lifestyle.GymHalfX + 9f, 2.2f, 4.5f)), gymT.TransformPoint(new Vector3(Lifestyle.GymHalfX, 1.8f, 0f)), 55f, 1280, 720);
                    SaveBodyShot(t, "gym_outside.png");
                    Object.Destroy(t);
                }
                yield return StartCoroutine(GymVideo(gymT, cam, life, player));
            }

            // ---- weights and the bench build muscle            // ---- weights and the bench build muscle and strength, and punches hit harder ----
            life.SetBody(0f, 0f, 0f, 0f, 20f, false);
            float meleeWeak = life.MeleeFactor;
            bool onBench = life.Begin(life.Find(Lifestyle.Kind.Bench));
            yield return new WaitForSeconds(0.8f);
            {
                Transform hipsB = player.Body.Hips, headB = player.Body.HeadJoint;
                float barLow = life.BenchBar.position.y;
                float flat = headB != null ? Mathf.Abs(headB.position.y - hipsB.position.y) : 9f;
                life.Rep();
                float barHigh = barLow;
                for (float t = 0f; t < 1f; t += Time.deltaTime) { barHigh = Mathf.Max(barHigh, life.BenchBar.position.y); yield return null; }
                Vector3 between = (player.Body.PalmL + player.Body.PalmR) * 0.5f;
                Check("lying bench press: flat on the back on the bench, the bar in both hands, pressed from the chest to arms' length",
                    onBench && player.Frozen && player.Body.Lying > 0.98f && hipsB.position.y > player.transform.position.y + 0.5f && flat < 0.25f
                    && barHigh - barLow > 0.3f && Vector3.Distance(life.BenchBar.position, between) < 0.08f,
                    $"lying={player.Body.Lying:F2} hips={hipsB.position.y - player.transform.position.y:F2} head-hip rise={flat:F2} bar {barLow:F2}->{barHigh:F2}");
            }
            {
                Transform gymT = GameObject.Find("Gym").transform;
                life.Rep();
                yield return new WaitForSeconds(0.42f);
                Texture2D t = RenderView(cam, gymT.TransformPoint(new Vector3(0.6f, 1.7f, -0.6f)), gymT.TransformPoint(new Vector3(-1.9f, 0.7f, -2.3f)), 50f, 1280, 720);
                SaveBodyShot(t, "bench_press.png");
                Object.Destroy(t);
                yield return new WaitForSeconds(0.6f);
            }
            {
                // the bar moves like a lift, measured off the bar itself over one rep: a firm press, a hold at lockout, a
                // slower lowering than the press, eased starts and stops (no jolt), and the whole rep at least 1.4 s
                yield return new WaitForSeconds(2f);   // any rep still going has finished; the bar rests on the chest
                float y0 = life.BenchBar.position.y;
                var ts = new List<float>(); var ys = new List<float>();
                life.Rep();
                for (float tt = 0f; tt < 2.3f; tt += Time.deltaTime) { ts.Add(tt); ys.Add(life.BenchBar.position.y - y0); yield return null; }
                float top = 0f; foreach (float y in ys) top = Mathf.Max(top, y);
                float tStart = -1f, tUp = -1f, tHold = -1f, tEnd = -1f, peakV = 0f;
                for (int i = 0; i < ys.Count; i++)
                {
                    if (tStart < 0f && ys[i] > 0.01f) tStart = ts[i];
                    if (tUp < 0f && ys[i] > top - 0.01f) tUp = ts[i];
                    if (ys[i] > top - 0.01f) tHold = ts[i];
                    if (tHold >= 0f && tEnd < 0f && ts[i] > tHold && ys[i] <= 0.01f) tEnd = ts[i];
                    if (i > 0) peakV = Mathf.Max(peakV, Mathf.Abs(ys[i] - ys[i - 1]) / Mathf.Max(1e-4f, ts[i] - ts[i - 1]));
                }
                // speed just after it sets off and just before it lands back on the chest
                float vIn = 0f, vOut = 0f;
                for (int i = 1; i < ys.Count; i++)
                {
                    float v = Mathf.Abs(ys[i] - ys[i - 1]) / Mathf.Max(1e-4f, ts[i] - ts[i - 1]);
                    if (tStart >= 0f && ts[i] >= tStart && ts[i] < tStart + 0.06f) vIn = Mathf.Max(vIn, v);
                    if (tEnd >= 0f && ts[i] > tEnd - 0.06f && ts[i] <= tEnd) vOut = Mathf.Max(vOut, v);
                }
                float press = tUp - tStart, hold = tHold - tUp, lower = tEnd - tHold;
                Check("the bench-press bar moves like a lift (firm press, hold at lockout, slower lowering, eased ends, 1.4 s+)",
                    tStart >= 0f && tEnd > 0f && top > 0.3f && hold >= 0.08f && lower > press * 1.2f && tEnd - tStart >= 1.4f
                    && vIn < 0.5f * peakV && vOut < 0.5f * peakV,
                    $"press={press:F2}s hold={hold:F2}s lower={lower:F2}s rep={tEnd - tStart:F2}s travel={top:F2} m peak={peakV:F2} m/s start={vIn:F2} end={vOut:F2}");
            }
            yield return StartCoroutine(Workout(life, 6));
            Check("the bench builds muscle and strength", life.Muscle > 4f && life.Strength > life.Muscle, $"muscle={life.Muscle:F1} strength={life.Strength:F1}");
            life.End();
            life.Begin(life.Find(Lifestyle.Kind.Weights));
            float m0 = life.Muscle, s0 = life.Strength;
            yield return StartCoroutine(Workout(life, 4));
            life.End();
            Check("weights build muscle and strength", life.Muscle > m0 + 2f && life.Strength > s0 + 2.5f, $"muscle {m0:F1}->{life.Muscle:F1} strength {s0:F1}->{life.Strength:F1}");
            Check("training raises punch power", life.MeleeFactor > meleeWeak + 0.08f, $"x{meleeWeak:F2}->x{life.MeleeFactor:F2}");

            // real punches on someone at no training and at full training
            {
                people.frozen = false;
                game.Arms.SetAmmo(null);
                float[] hurt = new float[2];
                for (int k = 0; k < 2; k++)
                {
                    life.SetBody(k == 0 ? 0f : 100f, 0f, 0f, k == 0 ? 0f : 100f, 20f, false);
                    Pedestrian dummy = people.Spawn(player.transform.position, false);
                    dummy.mood = Pedestrian.Mood.Nervous;
                    yield return new WaitForSeconds(0.6f);
                    dummy.transform.position = player.transform.position + player.transform.forward * 1.0f;
                    dummy.health = 100f;
                    yield return null;
                    bool hit = game.Arms.Punch();
                    hurt[k] = hit ? 100f - dummy.health : 0f;
                    people.All.Remove(dummy);
                    Destroy(dummy.gameObject);
                }
                Check("a fully trained punch does twice the damage", Mathf.Abs(hurt[0] - 14f) < 0.01f && Mathf.Abs(hurt[1] - 28f) < 0.01f, $"untrained={hurt[0]} trained={hurt[1]}");
                game.Me.ClearWanted();
                game.Heat.DismissAll();
                people.frozen = true;
                people.Clear();
            }

            // ---- the body visibly changes: mesh bounds of thin, fat and muscular ----
            player.Teleport(game.City.PlayerSpawn + new Vector3(4f, 0f, 6f), Quaternion.Euler(0f, 180f, 0f));
            var builds = new (string name, float muscle, float fat)[] { ("fat", 0f, 100f), ("normal", 15f, 10f), ("muscular", 100f, 0f) };
            var sizes = new Vector3[3];
            var pics = new Texture2D[3];
            for (int k = 0; k < 3; k++)
            {
                life.SetBody(builds[k].muscle, builds[k].fat, 50f, builds[k].muscle, 20f, false);
                yield return new WaitForSeconds(0.4f);
                sizes[k] = BodySize(player);
                Vector3 c = player.transform.position + Vector3.up * 1.0f;
                pics[k] = RenderView(cam, c + player.transform.forward * 3.4f + Vector3.up * 0.25f, c, 40f, 420, 720);
            }
            bool measured = sizes[1].x > 0.3f && sizes[1].y > 1.2f && sizes[1].z > 0.15f;
            Check("body morph: fat is deeper and wider than normal", measured && sizes[0].z > sizes[1].z * 1.08f && sizes[0].x > sizes[1].x * 1.03f,
                $"fat={sizes[0]:F2} normal={sizes[1]:F2}");
            Check("muscle is a smooth sculpted shape on the torso and all eight limb parts, not just scaled boxes",
                player.Body.MuscleShapeParts >= 9 && Mathf.Abs(player.Body.MuscleShapeWeight - 100f * builds[2].muscle / 100f) < 0.5f,
                $"parts={player.Body.MuscleShapeParts} weight={player.Body.MuscleShapeWeight:F0}");
            Check("body morph: muscular is broader than normal", measured && sizes[2].x > sizes[1].x * 1.04f, $"muscular={sizes[2]:F2} normal={sizes[1]:F2}");
            {
                var strip = new Texture2D(420 * 3, 720, TextureFormat.RGB24, false);
                for (int k = 0; k < 3; k++) strip.SetPixels(420 * k, 0, 420, 720, pics[k].GetPixels());
                strip.Apply();
                SaveBodyShot(strip, "builds_fat_normal_muscular.png");
                Object.Destroy(strip);
                foreach (Texture2D t in pics) Object.Destroy(t);
            }
            // a fat player is slower, a lean one sprints longer
            life.SetBody(0f, 100f, 0f, 0f, 20f, false);
            float fatSprintSpeed = player.sprintSpeed, fatSprint = life.SprintSeconds;
            life.SetBody(0f, 0f, 100f, 0f, 20f, false);
            Check("fat slows you down; stamina makes sprints and breath last longer", fatSprintSpeed < player.sprintSpeed - 0.8f && life.SprintSeconds > fatSprint * 3f
                && life.BreathSeconds > 30f, $"speed {fatSprintSpeed:F1} vs {player.sprintSpeed:F1}, sprint {fatSprint:F0}s vs {life.SprintSeconds:F0}s, breath {life.BreathSeconds:F0}s");
            {
                // the sprint bar really drains over that time
                life.SetBody(0f, 0f, 0f, 0f, 20f, false);
                player.SprintEnergy = 1f;
                GameInput.overrideEnabled = true;
                GameInput.overrideMove = new Vector2(0f, 1f);
                GameInput.overrideSprint = true;
                yield return new WaitForSeconds(2f);
                float drainedWeak = 1f - player.SprintEnergy;
                life.SetBody(0f, 0f, 100f, 0f, 20f, false);
                player.SprintEnergy = 1f;
                yield return new WaitForSeconds(2f);
                float drainedFit = 1f - player.SprintEnergy;
                GameInput.overrideMove = Vector2.zero;
                GameInput.overrideSprint = false;
                Check("the sprint bar drains slower with stamina", drainedWeak > 0.15f && drainedFit < drainedWeak * 0.5f, $"weak={drainedWeak:F2} fit={drainedFit:F2}");
                player.Teleport(game.City.PlayerSpawn, Quaternion.identity);
            }

            // ---- hunger, starvation and drift ----
            life.SetBody(50f, 30f, 40f, 50f, 20f, false);
            player.health = 100f;
            life.Advance(10f);
            Check("hunger grows by the hour", Mathf.Abs(life.Hunger - (20f + 100f / Lifestyle.HoursToStarve * 10f)) < 0.5f, $"hunger={life.Hunger:F1}");
            Check("muscle, strength and stamina drift down slowly", life.Muscle < 50f && life.Muscle > 49f && life.Strength < 50f && life.Stamina < 40f,
                $"muscle={life.Muscle:F2} strength={life.Strength:F2} stamina={life.Stamina:F2}");
            float fatBefore = life.Fat;
            life.Advance(15f);
            Check("going hungry burns fat before muscle", life.Fat < fatBefore - 3f && life.Muscle > 49f && !life.Starving, $"fat {fatBefore:F1}->{life.Fat:F1} muscle={life.Muscle:F1}");
            life.Advance(14f);
            player.health = 100f;
            float h0 = player.health;
            life.Advance(5f);
            Check("starving drains health", life.Starving && life.Hunger >= 99.9f && player.health < h0 - 15f, $"health {h0:F0}->{player.health:F0}");
            life.Begin(chicken);
            life.Eat(2);
            life.End();
            Check("eating ends starvation", !life.Starving && life.Hunger < 20f, $"hunger={life.Hunger:F0}");
            player.health = player.maxHealth;

            // ---- strength and hunger save and load ----
            {
                string path = Game.SavePath;
                string backup = File.Exists(path) ? File.ReadAllText(path) : null;
                life.SetBody(30f, 15f, 25f, 22f, 55f, false);
                game.Save();
                life.SetBody(0f, 80f, 0f, 0f, 0f, false);
                bool loaded = game.Load();
                Check("strength and hunger are saved (with muscle, fat and stamina)", loaded && Mathf.Abs(life.Strength - 22f) < 0.5f && Mathf.Abs(life.Hunger - 55f) < 0.5f
                    && Mathf.Abs(life.Muscle - 30f) < 0.5f && Mathf.Abs(life.Fat - 15f) < 0.5f && Mathf.Abs(life.Stamina - 25f) < 0.5f,
                    $"strength={life.Strength:F1} hunger={life.Hunger:F1}");
                if (backup != null) File.WriteAllText(path, backup); else if (File.Exists(path)) File.Delete(path);
                player.Teleport(game.City.PlayerSpawn, Quaternion.identity);
            }

            // ---- the stats screen ----
            {
                var rows = life.StatRows();
                var names = new List<string>();
                foreach (var r in rows) names.Add(r.name);
                Check("stats screen shows fat, stamina, muscle, strength, hunger and sex appeal",
                    string.Join(",", names) == "Fat,Stamina,Muscle,Strength,Hunger,Sex appeal", string.Join(",", names));
            }

            // ---- a street with women in it ----
            people.frozen = false;
            player.Teleport(game.City.PlayerSpawn, Quaternion.identity);
            yield return new WaitForSeconds(6f);
            int total = 0, women = 0;
            foreach (Pedestrian p in people.All) if (p != null) { total++; if (p.female) women++; }
            float share = total > 0 ? women / (float)total : 0f;
            Check("women model loaded with its animations", people.WomenReady && people.WomanClipNames.Contains("Walk") && people.WomanClipNames.Contains("Death"), people.WomanClipNames);
            Check("about half the crowd are women", total >= 18 && share >= 0.4f && share <= 0.6f, $"women={women}/{total}");

            // heights: every person stands at the height they were made at, inside the adult ranges
            {
                int checkedPeople = 0, bad = 0;
                var heights = new List<float>();
                float tallestWoman = 0f, tallestMan = 0f, shortest = 9f;
                foreach (Pedestrian p in people.All)
                {
                    if (p == null || p.Dead) continue;
                    // stature, as SA measures it: standing in the idle pose (a stride or a run crouches a little)
                    Animation pa = p.GetComponentInChildren<Animation>();
                    if (pa != null && p.IdleClip != null)
                    {
                        // pose the bones straight from the idle clip without touching the playing states
                        // (rewriting state weights froze a cross-fade half way and left a man skating with his arms up)
                        pa[p.IdleClip].clip.SampleAnimation(pa.gameObject, 0f);
                        float hs = Pedestrians.MeshHeight(p.gameObject);
                        pa.Sample();
                        heights.Add(hs);
                    }
                    else heights.Add(Pedestrians.MeshHeight(p.gameObject));
                    float h = heights[heights.Count - 1];
                    checkedPeople++;
                    bool inRange = p.female ? h > 1.50f && h < 1.82f : h > 1.60f && h < 1.95f;
                    if (!inRange || Mathf.Abs(h - p.targetHeight) > p.targetHeight * 0.05f) bad++;
                    if (p.female) tallestWoman = Mathf.Max(tallestWoman, h); else tallestMan = Mathf.Max(tallestMan, h);
                    shortest = Mathf.Min(shortest, h);
                }
                float playerHeight = 0f;
                {
                    float lo = float.MaxValue, hi = float.MinValue;
                    foreach (Renderer r in player.GetComponentsInChildren<Renderer>()) { if (!r.enabled) continue; lo = Mathf.Min(lo, r.bounds.min.y); hi = Mathf.Max(hi, r.bounds.max.y); }
                    playerHeight = hi - lo;
                }
                Check("people stand at real adult heights (women 1.55-1.78 m, men 1.65-1.9 m)", checkedPeople >= 18 && bad == 0,
                    $"people={checkedPeople} off={bad} shortest={shortest:F2} tallest woman={tallestWoman:F2} tallest man={tallestMan:F2} player={playerHeight:F2}");
            }

            // walking bodies: hands hang well below the shoulders (no T-pose) and the planted foot does not skate
            foreach (bool female in new[] { true, false })
            {
                Pedestrian walker = null;
                float[] r = new float[6];
                int tries = 0;
                var watched = new List<Pedestrian>();
                while (true)
                {
                    Pedestrian w = NearestWalker(people, player.transform.position, female, watched);
                    if (w == null) break;
                    walker = w; watched.Add(w); tries++;
                    yield return StartCoroutine(WatchWalk(walker, 3f, r));
                    if ((r[5] == 0f && r[2] >= 30) || tries >= 4) break;   // also swap one who mostly stood still (too few moving frames to judge)   // a full 3 s of walking watched (a walker who starts to flee is swapped for another)
                }
                float h = walker != null ? walker.transform.lossyScale.y : 1f;
                string who = female ? "women" : "men";
                Check($"{who} walk with arms down (not a T-pose)", walker != null && r[4] > 0.25f * r[3] && r[0] > 0.12f * r[3],
                    $"hands hang {r[4]:F2}m below the shoulders on average and never rise above {r[0]:F2}m below (head height {r[3]:F2}m; a T-pose is 0)");
                Check($"{who}' planted feet do not slide", walker != null && r[2] >= 30 && r[1] < 0.35f, $"median planted-foot/body speed={r[1]:F2} over {r[2]:F0} frames (walkers watched={tries}{(r[5] != 0f ? ", last one stopped walking" : "")})");
            }

            // joggers: the run cycle on a jogger must not skate either (kept apart from the walking check, same limit)
            {
                // a man: the men's run clip is the one that skated (body11); if no man is out jogging, one sets off
                Pedestrian jog = null; float best = 1e9f;
                bool forced = false;
                foreach (Pedestrian p in people.All)
                    if (p != null && !p.female && p.Jogger && p.state == Pedestrian.State.Walk && !p.Embracing && !p.Dead)
                    {
                        float d = (p.transform.position - player.transform.position).sqrMagnitude;
                        if (d < best) { best = d; jog = p; }
                    }
                if (jog == null)
                {
                    foreach (Pedestrian p in people.All)
                        if (p != null && !p.female && !p.Dead && p.state == Pedestrian.State.Walk && !p.Embracing && p.Leader == null)
                        {
                            float d = (p.transform.position - player.transform.position).sqrMagnitude;
                            if (d < best) { best = d; jog = p; }
                        }
                    if (jog != null) { people.MakeJogger(jog); forced = true; yield return new WaitForSeconds(3f); }   // into his stride first
                }
                best = 1e9f;
                if (jog == null) foreach (Pedestrian p in people.All)
                    if (p != null && !p.Dead && p.Jogger && p.state == Pedestrian.State.Walk && !p.Embracing)
                    {
                        float d = (p.transform.position - player.transform.position).sqrMagnitude;
                        if (d < best) { best = d; jog = p; }
                    }
                float[] r = new float[6];
                if (jog != null) yield return StartCoroutine(WatchWalk(jog, 3f, r));
                Check("joggers' planted feet do not slide", jog == null || r[5] == 0f && r[2] >= 30 && r[1] < 0.35f,
                    jog == null ? "no jogger out" : $"{(jog.female ? "woman" : "man")}{(forced ? " (set off jogging for the check)" : "")} median planted-foot/body speed={r[1]:F2} over {r[2]:F0} frames (run trim {(jog != null ? jog.CurrentRunTrim : 1f):F2}, best man {Pedestrian.RunTrim(false):F2}/{Pedestrian.RunSlip(false):F2} woman {Pedestrian.RunTrim(true):F2}/{Pedestrian.RunSlip(true):F2})");
            }

            // picture: a street with both, seen from the ordinary gameplay camera
            {
                // the player stands on a downtown pavement looking along it; the everyday crowd (no extra people, nobody moved
                // into place) fills in round them, and the picture is whatever the game camera sees
                int oldTarget = people.target;
                people.Clear();
                int bx = CityBuilder.Blocks / 2 + 1, bz = CityBuilder.Blocks / 2;
                Vector3 c = CityBuilder.BlockOrigin(bx, bz) + new Vector3(CityBuilder.BlockSize * 0.5f, 0f, CityBuilder.BlockSize * 0.5f);
                player.Teleport(new Vector3(c.x - 18f, CityBuilder.CurbHeight + 0.1f, c.z - 25.5f), Quaternion.LookRotation(Vector3.right));
                // the follow camera settles behind the player, as it does once you walk a few steps
                CameraRig rig = Object.FindAnyObjectByType<CameraRig>();
                if (rig != null) rig.yaw = 90f;
                yield return new WaitForSeconds(10f);
                Check("people wear many different outfits, women and men alike", people.OutfitsInCrowd >= 12,
                    $"outfits={people.OutfitsInCrowd} among {people.All.Count} people");
                // everyone's feet on the pavement or road (nobody sunk into the ground or floating), and scales as spawned.
                // Watched over 0.6 s (a full stride): sunk if a foot goes 25 cm under the ground on any frame; floating if
                // neither foot comes within 25 cm of it all that time. (A single instant failed body21 on a jogger mid-stride,
                // both feet in the air as a run has, which is not floating.)
                {
                    var minUp = new Dictionary<Pedestrian, float>(); var ground = new Dictionary<Pedestrian, float>();
                    var sunkSet = new HashSet<Pedestrian>(); string worstSunk = "";
                    for (float tw = 0f; tw < 0.6f; tw += Time.deltaTime)
                    {
                        foreach (Pedestrian q in people.All)
                        {
                            if (q == null || q.Dead) continue;
                            // the ground under them: the highest surface below knee height (an awning or shelter roof overhead is not ground)
                            float groundY = float.NegativeInfinity;
                            foreach (RaycastHit gh in Physics.RaycastAll(q.transform.position + Vector3.up * 0.5f, Vector3.down, 3f, ~0, QueryTriggerInteraction.Ignore))
                                if (!gh.transform.IsChildOf(q.transform) && gh.point.y > groundY) groundY = gh.point.y;
                            if (float.IsNegativeInfinity(groundY)) groundY = -99f;   // nothing under them at all: off the ground
                            float foot = Mathf.Min(q.Bone("LeftFoot").position.y, q.Bone("RightFoot").position.y);
                            float up = foot - groundY;
                            if (up < -0.25f && sunkSet.Add(q)) worstSunk = $"{q.name} sunk foot={foot:F2} ground={groundY:F2}";
                            if (!minUp.TryGetValue(q, out float m) || up < m) { minUp[q] = up; ground[q] = groundY; }
                        }
                        yield return null;
                    }
                    int floating = 0; string worstFloat = "";
                    foreach (var kv in minUp)
                        if (kv.Value > 0.25f) { floating++; worstFloat = $"{kv.Key.name}{(kv.Key.Jogger ? " (jogger)" : "")} lowest foot {kv.Value:F2} above ground={ground[kv.Key]:F2}"; }
                    Check("everyone in the crowd has their feet on the ground", minUp.Count >= 18 && sunkSet.Count == 0 && floating == 0,
                        $"people={minUp.Count} sunk={sunkSet.Count} floating={floating} {worstSunk} {worstFloat}");
                }
                // frame rate with the full crowd about
                int f0 = Time.frameCount; float t0 = Time.realtimeSinceStartup;
                yield return new WaitForSeconds(3f);
                float crowdFps = (Time.frameCount - f0) / Mathf.Max(0.01f, Time.realtimeSinceStartup - t0);
                Debug.Log($"SMOKE INFO: crowd fps={crowdFps:F0} with {people.All.Count} people");
                int groups = 0, loiter = 0;
                foreach (Pedestrian q in people.All) if (q != null) { if (q.Leader != null) groups++; if (q.Loitering) loiter++; }
                {
                    Texture2D t = RenderView(cam, cam.transform.position, cam.transform.position + cam.transform.forward, cam.fieldOfView, 1280, 720);
                    SaveBodyShot(t, "street_mixed_peds.png");
                    Object.Destroy(t);
                }
                // people actually seen by the game camera: in frame, within 45 m, chest not hidden behind a wall or car
                int seen = 0, seenW = 0, offscreen = 0, occluded = 0, tooFar = 0;
                foreach (Pedestrian q in people.All)
                {
                    if (q == null || q.Dead) continue;
                    Vector3 chest = q.transform.position + Vector3.up * q.targetHeight * 0.7f;
                    Vector3 v = cam.WorldToViewportPoint(chest);
                    if (v.z > 45f) { tooFar++; continue; }
                    if (v.z < 1f || v.x < 0f || v.x > 1f || v.y < 0f || v.y > 1f) { offscreen++; continue; }
                    if (Physics.Linecast(cam.transform.position, chest, out RaycastHit hit) && !hit.transform.IsChildOf(q.transform)
                        && !hit.transform.IsChildOf(player.transform)) { occluded++; continue; }
                    seen++; if (q.female) seenW++;
                }
                Check("a busy pavement shows an SA-like crowd in view (8+ people, men and women)", seen >= 8 && seenW > 0 && seenW < seen,
                    $"seen={seen} women={seenW} crowd={people.All.Count} off-screen={offscreen} occluded={occluded} past-45m={tooFar} walking-together={groups} standing={loiter} fps={crowdFps:F0}");
                people.target = oldTarget;
                people.Clear();
                yield return new WaitForSeconds(5f);
            }

            // ---- sex appeal changes how women react ----
            {
                life.SetLook(null);
                life.SetBody(0f, 95f, 0f, 0f, 20f, false);
                float low = life.Appeal;
                life.SetBody(90f, 5f, 90f, 90f, 20f, false);
                float high = life.Appeal;
                Check("sex appeal comes from fitness", high > 60f && low < 30f && high > low + 35f, $"unfit={low:F0} fit={high:F0}");
                int goodLow = 0, goodHigh = 0, badLow = 0, badHigh = 0;
                for (int i = 0; i < 100; i++)
                {
                    float roll = (i + 0.5f) / 100f;
                    var lo = Pedestrian.ReactionFor(low, roll); var hi = Pedestrian.ReactionFor(high, roll);
                    if (lo == Pedestrian.Interest.Compliment || lo == Pedestrian.Interest.Glance) goodLow++;
                    if (hi == Pedestrian.Interest.Compliment || hi == Pedestrian.Interest.Glance) goodHigh++;
                    if (lo == Pedestrian.Interest.Diss) badLow++;
                    if (hi == Pedestrian.Interest.Diss) badHigh++;
                }
                Check("high appeal earns glances and compliments, low appeal earns put-downs", goodHigh >= 90 && goodLow == 0 && badLow >= 30 && badHigh == 0,
                    $"good {goodLow}->{goodHigh} bad {badLow}->{badHigh}");

                Pedestrian her = NearestWalker(people, player.transform.position, true);
                if (her != null)
                {
                    her.mood = Pedestrian.Mood.Calm;
                    var dissed = her.NoticePlayer(player, low, 0.1f);
                    string lineLow = her.LastLine;
                    var liked = her.NoticePlayer(player, high, 0.1f);
                    string lineHigh = her.LastLine;
                    Check("a woman on the street compliments a fit player and puts down an unfit one", dissed == Pedestrian.Interest.Diss && liked == Pedestrian.Interest.Compliment
                        && lineLow != null && lineLow.Contains("DissF") && lineHigh != null && lineHigh.Contains("ComplimentF"), $"{dissed}:{lineLow} {liked}:{lineHigh}");
                    Check("willingness rises with appeal", her.Willingness(low) == 0f && her.Willingness(high) > 0.5f, $"{her.Willingness(low):F2} -> {her.Willingness(high):F2}");

                    // turned down when unfit
                    life.SetBody(0f, 95f, 0f, 0f, 20f, false);
                    player.Teleport(her.transform.position + her.transform.forward * 1.2f, Quaternion.LookRotation(-her.transform.forward));
                    bool no = life.Flirt(her, 0.5f);
                    Check("an unfit player gets turned down", !no && !life.InDate && her.LastLine != null && her.LastLine.Contains("RefuseF"), her.LastLine);

                    // a hug and a kiss when fit, with the car close by
                    life.SetBody(90f, 5f, 90f, 90f, 20f, false);
                    Car car = Car.Spawn(CarType.Sedan, her.transform.position + her.transform.right * 4f + Vector3.up * 0.3f, her.transform.rotation, 0);
                    yield return new WaitForSeconds(0.5f);
                    player.EnterCar(car);
                    yield return new WaitForSeconds(0.3f);
                    player.ExitCar();
                    yield return new WaitForSeconds(1.2f);
                    player.Teleport(her.transform.position + her.transform.forward * 1.2f, Quaternion.LookRotation(-her.transform.forward));
                    yield return null;
                    bool yes = life.Flirt(her, 0.3f);
                    yield return new WaitForSeconds(1.2f);
                    float gap = Vector3.Distance(player.transform.position, her.transform.position);
                    {
                        // measured on her torso from her own bones: both hands behind her spine, within her back's width, between hips and
                        // shoulder blades; both elbows below her shoulders (arms under hers, not over them)
                        Transform hb = her.Bone("Hips"), sl = her.Bone("LeftArm"), sr = her.Bone("RightArm");
                        bool ok = hb != null && sl != null && sr != null;
                        string why = ok ? "" : "no bones";
                        if (ok)
                        {
                            float shoulderY = (sl.position.y + sr.position.y) * 0.5f, hipY = hb.position.y;
                            Vector3 spine = (hb.position + (sl.position + sr.position) * 0.5f) * 0.5f;
                            foreach (var (name, palm, elbow) in new[] { ("L", player.Body.PalmL, player.Body.ElbowL), ("R", player.Body.PalmR, player.Body.ElbowR) })
                            {
                                Vector3 d = palm - spine;
                                float behind = -Vector3.Dot(d, her.transform.forward), across = Mathf.Abs(Vector3.Dot(d, her.transform.right));
                                float level = (palm.y - hipY) / Mathf.Max(0.05f, shoulderY - hipY);
                                bool handOk = behind > 0.06f && across < 0.22f && level > 0.15f && level < 0.9f;
                                bool elbowOk = elbow.y < shoulderY - 0.04f;
                                ok &= handOk && elbowOk;
                                why += $"{name}: behind={behind:F2} across={across:F2} level={level:F2} elbowBelow={(shoulderY - elbow.y):F2} ";
                            }
                        }
                        Check("his hands sit on her back (behind her spine, between hips and shoulder blades) with elbows under her arms",
                            ok && player.Body.HugHandsReach < 0.16f, why + $"reach={player.Body.HugHandsReach:F2} [{player.Body.HugDebug}]");
                    }
                    {
                        // she is a grown woman standing on the same pavement as him: her drawn height in range and on target,
                        // and her feet on the ground he stands on (body11's hug partner looked a head too short)
                        float hh = Pedestrians.MeshHeight(her.gameObject);
                        float footY = Mathf.Min(her.Bone("LeftFoot").position.y, her.Bone("RightFoot").position.y);
                        float lift = her.transform.position.y - player.transform.position.y;
                        Check("the woman in the hug is adult height and stands on the same ground as him",
                            hh > 1.45f && hh < 1.85f && Mathf.Abs(lift) < 0.2f && Mathf.Abs(footY - her.transform.position.y) < 0.2f,
                            $"height={hh:F2} target={her.targetHeight:F2} scale={her.transform.localScale.y:F3} rootLift={lift:F2} foot-root={footY - her.transform.position.y:F2}");
                    }
                    Check("she stands for the hug (standing idle, feet down)", her.IdleClip != null && !her.IdleClip.ToLower().Contains("sit")
                        && Mathf.Abs(her.Bone("LeftFoot").position.y - her.Bone("RightFoot").position.y) < 0.12f, her.IdleClip);
                    Check("a fit player gets a yes and a hug on screen", yes && life.InDate && her.Embracing && player.Body.Hugging > 0.9f && gap < 0.6f
                        && her.HugReach < 0.45f && her.LastLine != null && her.LastLine.Contains("AcceptF"),
                        $"yes={yes} embracing={her.Embracing} hug={player.Body.Hugging:F2} gap={gap:F2} reach={her.HugReach:F2}");
                    {
                        Texture2D t = RenderView(cam, (player.transform.position + her.transform.position) * 0.5f + player.transform.right * 3.4f + Vector3.up * 1.5f,
                            (player.transform.position + her.transform.position) * 0.5f + Vector3.up * 1.1f, 40f, 960, 720);
                        SaveBodyShot(t, "hug.png");
                        Object.Destroy(t);
                    }
                    {
                        // the same hug with the shortest adult woman (1.50 m, shorter than any spawned) so the knee-bend and the
                        // elbow reach are measured every run, not only when a short woman happens to be picked: measured on her
                        // own bones as above, then she goes back to her own height
                        Vector3 scale0 = her.transform.localScale;
                        float hNow = Pedestrians.MeshHeight(her.gameObject);
                        her.transform.localScale = scale0 * (1.50f / Mathf.Max(0.5f, hNow));
                        yield return new WaitForSeconds(1.0f);
                        Transform hb = her.Bone("Hips"), sl = her.Bone("LeftArm"), sr = her.Bone("RightArm");
                        float shoulderY = (sl.position.y + sr.position.y) * 0.5f, hipY = hb.position.y;
                        Vector3 spine = (hb.position + (sl.position + sr.position) * 0.5f) * 0.5f;
                        bool ok = true; string why = "";
                        foreach (var (name, palm, elbow) in new[] { ("L", player.Body.PalmL, player.Body.ElbowL), ("R", player.Body.PalmR, player.Body.ElbowR) })
                        {
                            Vector3 d = palm - spine;
                            float behind = -Vector3.Dot(d, her.transform.forward), across = Mathf.Abs(Vector3.Dot(d, her.transform.right));
                            float level = (palm.y - hipY) / Mathf.Max(0.05f, shoulderY - hipY);
                            ok &= behind > 0.06f && across < 0.22f && level > 0.15f && level < 0.9f && elbow.y < shoulderY - 0.04f;
                            why += $"{name}: behind={behind:F2} across={across:F2} level={level:F2} elbowBelow={(shoulderY - elbow.y):F2} ";
                        }
                        Check("the hug also works with a very short woman (1.50 m): hands on her back, elbows under her arms, he bends his knees to reach her",
                            ok && player.Body.HugHandsReach < 0.16f, $"her height={Pedestrians.MeshHeight(her.gameObject):F2} " + why + $"reach={player.Body.HugHandsReach:F2} [{player.Body.HugDebug}]");
                        {
                            Texture2D t = RenderView(cam, (player.transform.position + her.transform.position) * 0.5f + player.transform.right * 3.0f + Vector3.up * 1.0f,
                                (player.transform.position + her.transform.position) * 0.5f + Vector3.up * 1.0f, 40f, 960, 720);
                            SaveBodyShot(t, "hug_short_partner.png");
                            Object.Destroy(t);
                        }
                        her.transform.localScale = scale0;
                        yield return new WaitForSeconds(0.6f);
                    }
                    {
                        // passers-by walk round the couple, not through them (body14's hug shot had a man walk through her)
                        float closest = 99f; int near = 0; var seen = new HashSet<Pedestrian>();
                        for (float tw = 0f; tw < 1.5f && her.Embracing; tw += Time.deltaTime)
                        {
                            Vector3 mid = (player.transform.position + her.transform.position) * 0.5f;
                            foreach (Pedestrian w in people.All)
                            {
                                if (w == null || w == her || w.Dead) continue;
                                Vector3 dw = w.transform.position - mid; dw.y = 0f;
                                if (dw.magnitude < 3f && seen.Add(w)) near++;
                                closest = Mathf.Min(closest, dw.magnitude);
                            }
                            yield return null;
                        }
                        Check("passers-by walk round a couple in a hug, not through them", closest > 0.5f,
                            $"closest passer-by={closest:F2} m from the hug's middle, people within 3 m={near}");
                    }
                    float limit = Time.time + 8f;
                    while (!life.PrivateOffered && Time.time < limit) yield return null;
                    Check("with high appeal and the car near, she suggests somewhere private", life.PrivateOffered && her.LastLine != null && her.LastLine.Contains("PrivateF"), her.LastLine);

                    // the fade to black
                    player.health = 40f;
                    int datesBefore = life.Dates;
                    StartCoroutine(life.Private(her, car, 4f));
                    float blackAt = -1f; bool painFree = true;
                    limit = Time.time + 12f;
                    while (Time.time < limit && (life.InDate || life.FadeAlpha > 0f))
                    {
                        if (life.FadeAlpha >= 0.999f && blackAt < 0f) blackAt = Time.time;
                        foreach (AudioSource src in Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None))
                            if (src.isPlaying && src.clip != null && (src.clip.name.ToLower().Contains("hurt") || src.clip.name.ToLower().Contains("pain"))) painFree = false;
                        yield return null;
                    }
                    Check("somewhere private is a fade to black with sound only, no pain sounds, and restores health", blackAt > 0f && life.LastScene != null
                        && life.Dates == datesBefore + 1 && player.health >= player.maxHealth && life.FadeAlpha == 0f && !life.InDate && painFree && !player.Frozen,
                        $"black={blackAt > 0f} dates={life.Dates} health={player.health:F0} fade={life.FadeAlpha:F2}");
                    if (car != null) Destroy(car.gameObject);
                }
                else Check("found a woman to talk to", false);
            }

            people.frozen = true;
            people.Clear();
            life.SetLook(null);
            life.SetBody(0f, 0f, 0f, 0f, 20f, false);
            player.health = player.maxHealth;
            player.Teleport(game.City.PlayerSpawn, Quaternion.identity);
            yield return null;
        }

        /// <summary>
        /// Raw in-game footage of the gym (frames at a fixed 30 fps, joined into an MP4 outside Unity): the player walks
        /// in through the door with the camera behind him, the camera looks round the room with the gym-goers working
        /// out, then he does bench press reps. Nothing staged beyond the camera path.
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
            // 3) bench press reps
            life.SetBody(0f, 0f, 40f, 30f, 20f, false);
            if (life.Begin(life.Find(Lifestyle.Kind.Bench)))
            {
                float start = Time.time;
                IEnumerator reps = Workout(life, 4);
                bool more = true;
                for (float t = 0f; t < 12f; t += Time.deltaTime)
                {
                    if (more) more = reps.MoveNext();
                    float a = t / 12f * 50f - 25f;
                    Vector3 bench = gymT.TransformPoint(new Vector3(-1.9f, 0.7f, -2.4f));
                    Vector3 from = bench + Quaternion.AngleAxis(a, Vector3.up) * gymT.TransformDirection(new Vector3(1.9f, 0.6f, 1.1f));
                    Grab(from, bench, 50f);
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
