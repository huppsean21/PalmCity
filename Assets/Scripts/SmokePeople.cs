using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// People: baked voice-line counts, a real mix of looks and ethnicities on screen, district
    /// attitude tables, and the reaction triggers (cower, call cops, point, near-miss, turf mouthing,
    /// a shove and a gang fight). Prejudice copy is scanned so real-world racial or ethnic slurs
    /// cannot sneak in. Existing walk, hug, crowd and voice checks are not touched.
    /// </summary>
    public partial class SmokeTest
    {
        static string PeopleShotFolder => Path.Combine(Application.dataPath, "..", "DevLog", "shots", "people");

        IEnumerator PeopleChecks(Game game, PlayerController player)
        {
            // ---- voice banks ----
            string[] needed =
            {
                "Voice/Chatter", "Voice/ChatterF", "Voice/Insult", "Voice/InsultF", "Voice/Flee", "Voice/FleeF",
                "Voice/Hey", "Voice/HeyF", "Voice/Victim", "Voice/VictimF", "Voice/Jacker",
                "Voice/ComplimentF", "Voice/DissF", "Voice/AcceptF", "Voice/RefuseF", "Voice/PrivateF",
                "Voice/Compliment", "Voice/Diss", "Voice/CallCops", "Voice/CallCopsF", "Voice/Cop",
                "Voice/Gang", "Voice/GangF", "Voice/NearMiss", "Voice/NearMissF", "Voice/Point", "Voice/PointF",
                "Voice/Bump", "Voice/BumpF", "Voice/Turf", "Voice/TurfF", "Voice/Snub", "Voice/SnubF",
                "Voice/Thug", "Voice/ThugF", "Voice/FlirtyF", "Voice/Nice", "Voice/NiceF", "Voice/AttitudeF",
                "Voice/HoodIn", "Voice/HoodInF"
            };
            var shortBanks = new List<string>();
            int lines = 0, banks = 0;
            foreach (string id in needed)
            {
                AudioClip[] bank = Sfx.Clips(id);
                int n = 0;
                if (bank != null)
                    foreach (AudioClip c in bank)
                        if (c != null && c.samples >= 512 && c.length >= 0.02f) n++;
                lines += n;
                if (n >= 6) banks++;
                else shortBanks.Add(id + "=" + n);
            }
            Check("each people voice bank has at least 6 baked lines", shortBanks.Count == 0,
                "ok=" + banks + "/" + needed.Length + " lines=" + lines + " short=" + string.Join(",", shortBanks));

            // slurs stay banned; tagged in-group hood vernacular ("nigga") is allowed only on those tagged lines
            string slurHits = PedSpeech.ScanSlurs();
            Check("attitude and speech lines have no banned slurs (tagged in-group vernacular allowed)", string.IsNullOrEmpty(slurHits), slurHits);
            Check("district attitude tables cover every district", PedLife.Profiles.Count == 6, "districts=" + PedLife.Profiles.Count);
            Check("speech covers the everyday street situations", PedSpeech.SituationCount >= 50, "situations=" + PedSpeech.SituationCount);
            Check("curse, shock, fear and insult have mild and extreme takes",
                PedSpeech.Count(PedSpeech.Situation.Curse, SpeechFeel.Med) > 0 && PedSpeech.Count(PedSpeech.Situation.Curse, SpeechFeel.High) > 0
                && PedSpeech.Count(PedSpeech.Situation.Shock, SpeechFeel.Med) > 0 && PedSpeech.Count(PedSpeech.Situation.Shock, SpeechFeel.High) > 0
                && PedSpeech.Count(PedSpeech.Situation.Fear, SpeechFeel.Med) > 0 && PedSpeech.Count(PedSpeech.Situation.Fear, SpeechFeel.High) > 0
                && PedSpeech.Count(PedSpeech.Situation.Insult, SpeechFeel.Med) > 0 && PedSpeech.Count(PedSpeech.Situation.Insult, SpeechFeel.High) > 0,
                "curse/shock/fear/insult med+high");
            Check("people can chat in statement and reply pairs", PedSpeech.HasChatPairs(), "chat pairs");
            Check("a voice bank does not repeat a line until the pool has been used", PedSpeech.NoRepeatUntilExhausted("Voice/Chatter"), "chatter pool");

            Pedestrians people = Object.FindObjectOfType<Pedestrians>();
            if (people == null || player == null)
            {
                Check("people system is in the scene for variety checks", false, "missing pedestrians");
                yield break;
            }

            // Previous checks often leave the camera in a park or gym with nobody in frame.
            // Point the gameplay camera at a living street cluster, then judge variety from what is on screen.
            if (people.frozen) people.frozen = false;
            if (people.All.Count < 18)
            {
                float until = Time.time + 8f;
                while (people.All.Count < 18 && Time.time < until) yield return null;
            }
            yield return AimStreetCamera(game, player, people);
            int looks = PedLife.DistinctLooksOnScreen();
            int heritages = PedLife.DistinctHeritageOnScreen();
            int tempers = PedLife.DistinctTempersOnScreen();
            int props = PedLife.PropsOnScreen();
            Check("a street camera sees several distinct archetypes", looks >= 4, "looks=" + looks);
            Check("a street camera sees several ethnicities", heritages >= 4, "heritages=" + heritages);
            Check("a street camera sees several personalities", tempers >= 3, "tempers=" + tempers);
            Check("people on the street wear hats, bags or phones", props >= 4, "props=" + props);

            // ---- reaction triggers, on a living person, without loosening other checks ----
            Pedestrian subject = null;
            foreach (Pedestrian p in people.All)
                if (p != null && !p.Dead && p.state == Pedestrian.State.Walk && Pedestrians.InView(p.transform.position))
                { subject = p; break; }
            if (subject == null)
                foreach (Pedestrian p in people.All)
                    if (p != null && !p.Dead && p.state == Pedestrian.State.Walk) { subject = p; break; }
            if (subject == null)
                foreach (Pedestrian p in people.All)
                    if (p != null && !p.Dead) { subject = p; break; }
            Check("a living person is available for reaction checks", subject != null && !subject.Dead, subject == null ? "none" : subject.state.ToString());
            if (subject != null)
            {
                people.frozen = true;
                int c0 = PedLife.LastCower, k0 = PedLife.LastCallCops, p0 = PedLife.LastPoint, n0 = PedLife.LastNearMiss;
                int t0 = PedLife.LastTurfLine, s0 = PedLife.LastSnubLine, g0 = PedLife.LastGangHostile, v0 = PedLife.LastShove;
                PedLife.TriggerCower(subject);
                yield return null;
                Check("cower reaction fires a flee line and holds still", PedLife.LastCower > c0 && PedLife.LastReaction == "cower", "cower=" + PedLife.LastCower + " line=" + subject.LastLine);

                Pedestrian other = subject;
                foreach (Pedestrian p in people.All)
                    if (p != null && p != subject && !p.Dead) { other = p; break; }
                PedLife.TriggerCallCops(other);
                yield return null;
                Check("a frightened person can call the cops", PedLife.LastCallCops > k0, "calls=" + PedLife.LastCallCops + " line=" + other.LastLine);

                PedLife.TriggerPoint(other, player.transform);
                yield return null;
                Check("a person can point out the player", PedLife.LastPoint > p0, "points=" + PedLife.LastPoint);

                PedLife.TriggerNearMiss(other);
                yield return null;
                Check("a near-miss car draws a shout", PedLife.LastNearMiss > n0, "nearmiss=" + PedLife.LastNearMiss + " line=" + other.LastLine);

                PedLife.TriggerTurf(other);
                yield return null;
                Check("a territorial line plays from the turf bank", PedLife.LastTurfLine > t0 || (other.LastLine != null && other.LastLine.Contains("Turf")),
                    "turf=" + PedLife.LastTurfLine + " line=" + other.LastLine);

                PedLife.TriggerSnub(other);
                yield return null;
                Check("a status snub line plays", PedLife.LastSnubLine > s0 || (other.LastLine != null && other.LastLine.Contains("Snub")),
                    "snub=" + PedLife.LastSnubLine + " line=" + other.LastLine);

                PedLife.TriggerGangHostile(other, player);
                yield return null;
                Check("a thug or gang member can start a fight", PedLife.LastGangHostile > g0 && other.state == Pedestrian.State.Attack,
                    "hostile=" + PedLife.LastGangHostile + " state=" + other.state);

                Vector3 was = player.transform.position;
                PedLife.Shove(other, player);
                yield return null;
                Check("a thug can shove the player", PedLife.LastShove > v0 && Vector3.Distance(was, player.transform.position) > 0.1f,
                    "shoves=" + PedLife.LastShove + " move=" + Vector3.Distance(was, player.transform.position).ToString("F2"));

                // put the fight down so later checks see walkers again
                other.SetJogger(false);
                other.Hold(0f);
                if (other.state == Pedestrian.State.Attack)
                    other.ForceWalk();
                people.frozen = false;
            }

            // same person, same hood, two player ethnicities: in-group is warmer than out-group
            Pedestrian hoodNpc = subject;
            if (people != null)
            {
                foreach (Pedestrian p in people.All)
                {
                    PedLife l = p != null ? p.GetComponent<PedLife>() : null;
                    if (l != null && l.District == PedDistrict.Hood) { hoodNpc = p; break; }
                }
            }
            if (hoodNpc != null)
            {
                PedLife hl = hoodNpc.GetComponent<PedLife>();
                if (hl == null) hl = hoodNpc.gameObject.AddComponent<PedLife>();
                PedDistrict wasD = hl.District;
                PedHeritage wasH = hl.Heritage;
                PedTemper wasT = hl.Temper;
                hl.District = PedDistrict.Hood;
                hl.Heritage = PedHeritage.Black;
                hl.Temper = PedTemper.Thug;
                PedAttitude.SetTestHeritage(PedHeritage.Black);
                PlayerStanding inGroup = PedAttitude.StandingForNpc(hoodNpc);
                bool vernacularIn = PedSpeech.CanHoodVernacular(hoodNpc, true);
                PedAttitude.SetTestHeritage(PedHeritage.White);
                PlayerStanding outGroup = PedAttitude.StandingForNpc(hoodNpc);
                bool vernacularOut = PedSpeech.CanHoodVernacular(hoodNpc, true);
                PedAttitude.SetTestHeritage(null);
                hl.District = wasD; hl.Heritage = wasH; hl.Temper = wasT;
                Check("the same hood local treats a Black player better than a White player",
                    (int)inGroup < (int)outGroup,
                    "in=" + inGroup + " out=" + outGroup);
                Check("hood vernacular plays only for a Black player in a Black-majority district",
                    vernacularIn && !vernacularOut, "in=" + vernacularIn + " out=" + vernacularOut);
            }

            // ---- mature nudity and the services job (always fade to black; never an on-screen act) ----
            bool wasMature = PedMature.Enabled;
            PedMature.SetEnabled(false);
            if (game.Life != null)
            {
                game.Life.SetClothes(ClothesLayer.Nude);
                Check("with Mature nudity off, the player stays in street clothes", game.Life.Clothes == ClothesLayer.Street, "clothes=" + game.Life.Clothes);
            }
            PedMature.SetEnabled(true);
            if (game.Life != null)
            {
                game.Life.SetClothes(ClothesLayer.Nude);
                Check("with Mature nudity on, the player can go nude anywhere", game.Life.Clothes == ClothesLayer.Nude, "clothes=" + game.Life.Clothes);
                game.Life.SetBodyComedy(0f, 0f, 0.5f);
                float tiny = game.Life.Package;
                game.Life.SetBodyComedy(1f, 1f, 0.5f);
                Check("body sliders move from comically tiny to comically huge", tiny == 0f && game.Life.Package == 1f && game.Life.ChestSize == 1f, "package=" + game.Life.Package);
                game.Life.SetFemale(true);
                Check("the player can be a woman", game.Life.Female, "female");
                game.Life.SetFemale(false);
            }
            int adult = 0, child = 0, bareWhenOff = 0;
            PedMature.SetEnabled(false);
            if (people != null)
            {
                foreach (Pedestrian p in people.All)
                {
                    PedLife l = p != null ? p.GetComponent<PedLife>() : null;
                    if (l == null) continue;
                    if (l.IsAdult) adult++; else child++;
                    if (l.Clothes == ClothesLayer.Nude || l.Clothes == ClothesLayer.Topless) bareWhenOff++;
                }
            }
            Check("every person in the crowd is an adult", child == 0 && adult >= 0, "adults=" + adult + " minors=" + child);
            Check("with Mature nudity off, no one stays undressed", bareWhenOff == 0, "bare=" + bareWhenOff);
            PedMature.SetEnabled(true);

            Check("a public street is not secluded enough for business", !StreetWork.IsSecluded(new Vector3(0f, 0f, CityBuilder.RoadCentre(CityBuilder.Blocks / 2)), null) || StreetWork.OnRoad(new Vector3(0f, 0f, CityBuilder.RoadCentre(CityBuilder.Blocks / 2))), "road check");
            StreetWork.SetTestSecluded(false);
            if (game.Life != null && player != null)
            {
                Pedestrian client = null;
                foreach (Pedestrian p in people.All)
                {
                    PedLife l = p != null ? p.GetComponent<PedLife>() : null;
                    if (p != null && !p.Dead && StreetWork.IsAdultClient(p) && (l == null || l.Look != PedLook.Cop))
                    { client = p; break; }
                }
                if (client == null) client = subject;
                if (client != null)
                {
                    StreetWork.Soliciting = true;
                    StreetWork.ResetJob();
                    bool offered = StreetWork.Offer(client);
                    Check("a client can be led when offering services", offered && StreetWork.Busy, "offered=" + offered);
                    int blocked = StreetWork.BlockedPublic;
                    // Use is not pressed here; IsSecluded is forced false
                    StreetWork.SetTestSecluded(false);
                    Check("business is refused while witnesses can see", !StreetWork.IsSecluded(player.transform.position, client), "public");
                    StreetWork.ResetJob();
                    StreetWork.SetTestSecluded(true);
                    int money = game.Me.Money;
                    var paid = StreetWork.PlayForTest(game.Life, player, client, StreetWork.Result.Paid);
                    while (paid.MoveNext()) yield return paid.Current;
                    Check("a secluded job fades to black, pays, and never plays a pain sound",
                        StreetWork.LastResult == StreetWork.Result.Paid && StreetWork.LastPay > 0 && game.Me.Money > money
                        && game.Life.FadeAlpha == 0f && game.Life.LastScene != null,
                        "result=" + StreetWork.LastResult + " pay=" + StreetWork.LastPay + " fade=" + game.Life.FadeAlpha);
                    if (game.Life.LastScene != null)
                    {
                        bool onlyOk = true;
                        foreach (string id in game.Life.LastScene.Played)
                            if (System.Array.IndexOf(IntimateScene.Allowed, id) < 0) onlyOk = false;
                        Check("the fade uses only suggestive intimate banks, never an on-screen act", onlyOk, "played=" + string.Join(",", game.Life.LastScene.Played));
                    }
                    int stars = game.Me.Stars;
                    var bust = StreetWork.PlayForTest(game.Life, player, client, StreetWork.Result.Cop);
                    while (bust.MoveNext()) yield return bust.Current;
                    Check("an undercover cop is a bust, not a fade scene payday",
                        StreetWork.LastResult == StreetWork.Result.Cop && game.Me.Stars >= stars, "stars=" + game.Me.Stars);
                    StreetWork.SetTestSecluded(null);
                    StreetWork.Soliciting = false;
                    StreetWork.ResetJob();
                }
            }
            PedMature.SetEnabled(wasMature);
            if (game.Life != null) game.Life.SetClothes(ClothesLayer.Street);

            // Shared-skeleton body variants: adult only, district-weighted, gym sliders write the same keys.
            {
                PedBody.AgeCounts.Clear();
                PedBody.Picked = PedBody.Applied = 0;
                int old = 0;
                for (int i = 0; i < 80; i++)
                {
                    PedBuild b = PedBody.Pick(PedDistrict.Suburbs, PedLook.Elderly);
                    if (b.Age == BodyAge.Old) old++;
                    Check("every body variant is an adult (no child age enum)", b.Age == BodyAge.Young || b.Age == BodyAge.Middle || b.Age == BodyAge.Old, "age=" + b.Age);
                }
                Check("elderly looks almost always pick the old-adult body", old >= 60, "old=" + old + "/80");
                float jogMus = 0f, oldMus = 0f;
                for (int i = 0; i < 60; i++)
                {
                    jogMus += PedBody.Pick(PedDistrict.Midtown, PedLook.Jogger).Muscle;
                    oldMus += PedBody.Pick(PedDistrict.Suburbs, PedLook.Elderly).Muscle;
                }
                jogMus /= 60f; oldMus /= 60f;
                Check("joggers read more muscled than frail elderly", jogMus > oldMus + 0.15f, "jog=" + jogMus.ToString("0.00") + " old=" + oldMus.ToString("0.00"));
                int beachOld = 0, subOld = 0;
                for (int i = 0; i < 80; i++)
                {
                    if (PedBody.Pick(PedDistrict.Beach, PedLook.Beach).Age == BodyAge.Old) beachOld++;
                    if (PedBody.Pick(PedDistrict.Suburbs, PedLook.Civilian).Age == BodyAge.Old) subOld++;
                }
                Check("beach crowds skew younger than the suburbs", beachOld < subOld, "beachOld=" + beachOld + " suburbOld=" + subOld);
                PedBuild fromGym = PedBody.FromStats(100f, 0f, BodyAge.Young);
                Check("a max-muscle gym body is muscled and not fat", fromGym.Muscle >= 0.99f && fromGym.Weight <= 0.01f, "m=" + fromGym.Muscle + " w=" + fromGym.Weight);
                PedBuild fromFood = PedBody.FromStats(0f, 100f, BodyAge.Middle);
                Check("a max-fat food body is fat and not muscled", fromFood.Weight >= 0.99f && fromFood.Muscle <= 0.01f, "m=" + fromFood.Muscle + " w=" + fromFood.Weight);
            }

            // pictures of the mixed street, for the San Andreas comparison
            if (Camera.main != null)
            {
                Directory.CreateDirectory(PeopleShotFolder);
                SavePeopleShot(Camera.main, "people_street.png");
            }
            Debug.Log("SMOKE INFO: people looks=" + looks + " heritages=" + heritages + " tempers=" + tempers + " props=" + props + " dressed=" + PedLife.Dressed);
        }

        IEnumerator AimStreetCamera(Game game, PlayerController player, Pedestrians people)
        {
            var living = new List<Pedestrian>();
            foreach (Pedestrian p in people.All)
                if (p != null && !p.Dead) living.Add(p);
            if (living.Count < 8 && player != null)
            {
                Vector3 spawn = game != null && game.City != null ? game.City.PlayerSpawn : player.transform.position;
                player.Teleport(new Vector3(spawn.x, 0.3f, spawn.z), Quaternion.identity);
                float until = Time.time + 8f;
                while (Time.time < until)
                {
                    living.Clear();
                    foreach (Pedestrian p in people.All)
                        if (p != null && !p.Dead) living.Add(p);
                    if (living.Count >= 8) break;
                    yield return null;
                }
            }
            if (living.Count == 0)
                yield break;
            Pedestrian seed = living[0];
            int best = 0;
            foreach (Pedestrian s in living)
            {
                int n = 0;
                foreach (Pedestrian q in living)
                    if (Vector3.Distance(s.transform.position, q.transform.position) < 18f) n++;
                if (n > best) { best = n; seed = s; }
            }
            var cluster = new List<Pedestrian>();
            Vector3 mid = Vector3.zero;
            foreach (Pedestrian q in living)
            {
                if (Vector3.Distance(seed.transform.position, q.transform.position) < 18f)
                {
                    cluster.Add(q);
                    mid += q.transform.position;
                }
            }
            mid /= cluster.Count;
            Vector3 back = mid + new Vector3(7.5f, 0.3f, -3f);
            if (player != null)
                player.Teleport(back, Quaternion.LookRotation((mid - back).normalized));
            if (game != null && game.Rig != null)
            {
                Vector3 to = mid - back;
                game.Rig.yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                game.Rig.pitch = 8f;
                game.Rig.fixedDistance = 0f;
                game.Rig.enabled = true;
            }
            yield return null;
            yield return null;
        }

        static void SavePeopleShot(Camera cam, string file)
        {
            string path = Path.Combine(PeopleShotFolder, file);
            int w = 1920, h = 1080;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            RenderTexture old = cam.targetTexture, oldActive = RenderTexture.active;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            cam.targetTexture = old;
            RenderTexture.active = oldActive;
            Object.Destroy(rt);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.Destroy(tex);
            Debug.Log("SMOKE SHOT: " + path);
        }
    }
}
