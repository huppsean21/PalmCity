using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// The gym's people and the crowd in view (PC_ONLY=goers): four people working out in the gym (a runner on the
    /// treadmill, a boxer on the heavy bag, two resting) on main's Humanoid crowd bodies, held at their stations, not in
    /// the street crowd, still working out while the street crowd is frozen; and the street at the spawn point shows
    /// an SA-like crowd in the game camera's view. Pictures and a short clip of the gym in use.
    /// </summary>
    public partial class SmokeTest
    {
        IEnumerator GymGoerChecks(Game game, PlayerController player)
        {
            Lifestyle life = game.Life;
            Pedestrians people = game.People;
            Camera cam = Camera.main;
            float wait = Time.time;
            while (life.GymGoers.Count < 4 && Time.time - wait < 10f) yield return null;
            Transform gymT = GameObject.Find("Gym").transform;
            bool wasFrozen = people.frozen;
            people.frozen = true;   // the street crowd stands still: the gym's people must carry on
            var start = new Dictionary<Pedestrian, Vector3>();
            var gest0 = new Dictionary<Pedestrian, int>();
            foreach (var g in life.GymGoers) if (g.body != null) { start[g.body] = g.body.transform.position; gest0[g.body] = g.body.Gestures; }
            // the camera close by, so the people animate at full detail like when the player is in the room
            player.Teleport(gymT.TransformPoint(new Vector3(3.0f, 0.05f, 0f)), Quaternion.LookRotation(gymT.TransformDirection(Vector3.left)));
            float maxRunnerGait = 0f, maxRestGait = 0f;
            for (float t = 0f; t < 3f; t += Time.deltaTime)
            {
                foreach (var g in life.GymGoers)
                {
                    if (g.body == null) continue;
                    if (g.role == Lifestyle.GymRole.Runner) maxRunnerGait = Mathf.Max(maxRunnerGait, g.body.AnimatedGait);
                    if (g.role == Lifestyle.GymRole.Rest) maxRestGait = Mathf.Max(maxRestGait, g.body.AnimatedGait);
                }
                yield return null;
            }
            int goers = 0, inRoom = 0, held = 0, notCrowd = 0, runners = 0, boxers = 0, resting = 0;
            string detail = "";
            foreach (var g in life.GymGoers)
            {
                Pedestrian p = g.body;
                if (p == null) continue;
                goers++;
                Vector3 lp = gymT.InverseTransformPoint(p.transform.position);
                if (Mathf.Abs(lp.x) < Lifestyle.GymHalfX && Mathf.Abs(lp.z) < Lifestyle.GymHalfZ) inRoom++;
                float moved = Vector3.Distance(start[p], p.transform.position);
                if (moved < 0.05f) held++;
                if (!people.All.Contains(p) && p.Scripted && p.Stationed) notCrowd++;
                int punches = p.Gestures - gest0[p];
                if (g.role == Lifestyle.GymRole.Runner && p.AnimatedGait >= CharacterKit.RunClipSpeed * 0.95f) runners++;
                if (g.role == Lifestyle.GymRole.Boxer && punches >= 2) boxers++;
                if (g.role == Lifestyle.GymRole.Rest && p.AnimatedGait == 0f) resting++;
                detail += $"{g.role}(moved={moved:F2} gait={p.AnimatedGait:F1} punches={punches}) ";
            }
            Check("gym-goers work out at their stations (runner on the treadmill, boxer on the bag, two resting), not in the street crowd, even with the crowd frozen",
                goers == 4 && inRoom == 4 && held == 4 && notCrowd == 4 && runners == 1 && boxers == 1 && resting == 2 && maxRestGait == 0f && maxRunnerGait >= CharacterKit.RunClipSpeed * 0.95f,
                $"goers={goers} inRoom={inRoom} held={held} notCrowd={notCrowd} runner={runners} boxer={boxers} resting={resting} {detail}");

            // pictures: the same angle as gym_in_use, and close on the bag
            {
                Texture2D t = RenderView(cam, gymT.TransformPoint(new Vector3(-4.3f, 2.7f, -5.3f)), gymT.TransformPoint(new Vector3(1.2f, 0.8f, 2.4f)), 64f, 1280, 720);
                SaveBodyShot(t, "gym_people.png");
                Object.Destroy(t);
                t = RenderView(cam, gymT.TransformPoint(new Vector3(3.6f, 1.6f, 0.2f)), gymT.TransformPoint(new Vector3(-0.5f, 1.0f, 1.0f)), 60f, 1280, 720);
                SaveBodyShot(t, "gym_people_wide.png");
                Object.Destroy(t);
            }
            // a short clip of the room in use (frames at a fixed 30 fps; joined into an MP4 outside Unity)
            {
                string dir = Path.Combine(Application.dataPath, "..", "DevLog", "video", "gym_people");
                bool ok = true;
                try { if (Directory.Exists(dir)) foreach (string f in Directory.GetFiles(dir, "f*.jpg")) File.Delete(f); Directory.CreateDirectory(dir); }
                catch (System.Exception e) { Debug.Log("SMOKE INFO: video folder: " + e.Message); ok = false; }
                int frame = 0;
                Time.captureFramerate = 30;
                Vector3[] eyes = { new Vector3(4.0f, 1.7f, -0.8f), new Vector3(3.2f, 1.7f, 3.6f), new Vector3(-0.4f, 1.6f, 0.4f) };
                Vector3[] looks = { new Vector3(1.8f, 1.1f, -3.4f), new Vector3(-1.4f, 1.1f, 3.2f), new Vector3(-1.9f, 1.0f, 4.4f) };
                for (float t = 0f; ok && t < 12f; t += Time.deltaTime)
                {
                    float k = t / 12f * (eyes.Length - 1);
                    int i = Mathf.Min(eyes.Length - 2, Mathf.FloorToInt(k));
                    float u = Mathf.SmoothStep(0f, 1f, k - i);
                    Texture2D tex = RenderView(cam, gymT.TransformPoint(Vector3.Lerp(eyes[i], eyes[i + 1], u)), gymT.TransformPoint(Vector3.Lerp(looks[i], looks[i + 1], u)), 58f, 960, 540);
                    File.WriteAllBytes(Path.Combine(dir, $"f{frame++:D4}.jpg"), tex.EncodeToJPG(88));
                    Object.Destroy(tex);
                    yield return null;
                }
                Time.captureFramerate = 0;
                Debug.Log($"SMOKE INFO: gym people video frames={frame} at 30 fps in DevLog/video/gym_people");
            }
            people.frozen = wasFrozen;

            // ---- the street at the spawn point, and a downtown street: an SA-like crowd in the game camera's view ----
            // At the real spawn the view is the park lawn, so its crowd is the park's strollers (ParkLife) with the
            // pavement crowd behind them; the downtown drive street is an extra check on the pavement crowd alone.
            {
                int oldTarget = people.target;
                int oldStep = Density.TestStep;
                float oldHour = game.Clock != null ? game.Clock.hour : 12f;
                people.target = -1;   // the game's own density, as played
                Density.TestStep = Density.DefaultStep;   // Busy (San Andreas), at noon: the bar is for that level
                if (game.Clock != null) game.Clock.SetHour(12f);
                people.frozen = false;
                WorldVideo.DriveStreet(out Vector3 dc, out Vector3 df, out Vector3 dAlong, out Vector3 dLane);
                Vector3 stand = dc + df * 3.5f; stand.y = CityBuilder.CurbHeight + 0.1f;
                float yaw = Mathf.Atan2(dAlong.x, dAlong.z) * Mathf.Rad2Deg;
                foreach (bool spawn in new[] { true, false })
                {
                    if (spawn) { player.Teleport(game.City.PlayerSpawn, Quaternion.identity); if (game.Rig != null) game.Rig.yaw = 0f; }
                    else { player.Teleport(stand, Quaternion.Euler(0f, yaw, 0f)); if (game.Rig != null) game.Rig.yaw = yaw; }
                    yield return new WaitForSeconds(15f);
                    int seen = 0, seenW = 0, offscreen = 0, occluded = 0, tooFar = 0, inPark = 0;
                    var everyone = new List<Pedestrian>(people.All);
                    if (game.Park != null) everyone.AddRange(game.Park.Bodies());
                    foreach (Pedestrian q in everyone)
                    {
                        if (q == null || q.Dead) continue;
                        Vector3 chest = q.transform.position + Vector3.up * 1.2f;
                        Vector3 v = cam.WorldToViewportPoint(chest);
                        if (v.z > 45f) { tooFar++; continue; }
                        if (v.z < 1f || v.x < 0f || v.x > 1f || v.y < 0f || v.y > 1f) { offscreen++; continue; }
                        if (Physics.Linecast(cam.transform.position, chest, out RaycastHit hit) && !hit.transform.IsChildOf(q.transform)
                            && !hit.transform.IsChildOf(player.transform)) { occluded++; continue; }
                        seen++; if (q.Variant != null && q.Variant.StartsWith("Woman")) seenW++;
                        if (people.All.Contains(q) == false) inPark++;
                    }
                    Texture2D t = RenderView(cam, cam.transform.position, cam.transform.position + cam.transform.forward, cam.fieldOfView, 1280, 720);
                    SaveBodyShot(t, spawn ? "street_crowd_in_view.png" : "street_crowd_in_view_downtown.png");
                    Object.Destroy(t);
                    string crowdInfo = $"seen={seen} (park {inPark}) women={seenW} crowd={people.All.Count} park={(game.Park != null ? game.Park.Count : 0)} target={people.TargetNow} off-screen={offscreen} occluded={occluded} past-45m={tooFar}";
                    if (spawn)
                        Check("the street at the spawn point shows an SA-like crowd in view (8+ people within 45 m, men and women)",
                            seen >= 8 && seenW > 0 && seenW < seen, crowdInfo);
                    else
                        // the pavement crowd alone (no park): the ambient ring keeps people round the player, so a downtown
                        // street at noon on Busy shows 8+ of them, men and women, within 45 m (bar fixed before any result)
                        Check("a downtown street at noon shows an SA-like crowd in view (8+ people within 45 m, men and women)",
                            seen >= 8 && seenW > 0 && seenW < seen, crowdInfo);
                }
                people.target = oldTarget;
                Density.TestStep = oldStep;
                if (game.Clock != null) game.Clock.SetHour(oldHour);
            }
        }
    }
}
