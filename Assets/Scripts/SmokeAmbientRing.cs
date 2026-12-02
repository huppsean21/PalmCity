using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// The ambient people ring (PC_ONLY=ambient): the people who exist end up near the player wherever they go, and
    /// nobody ever appears in view. Bars are fixed here, before any result:
    ///  - no one the ring (or the park) places is in the camera's view, unblocked, within 40 m on the frame they
    ///    appear after the first visible frame (watched every frame over a tour of five places with the camera
    ///    turning, 40+ spawns watched);
    ///  - Concealed is only ever true while the picture is actually covered (a load, fade or respawn black), and
    ///    any placement while Concealed with the screen still visible counts as a pop-in;
    ///  - most of the crowd stays near the player at every place (at least 60% within 60 m, at least 25 within 60 m);
    ///  - the frame time with the ring is no worse than 10% above the earlier, wider ring's, same place, same level.
    /// </summary>
    public partial class SmokeTest
    {
        IEnumerator AmbientRingChecks(Game game, PlayerController player)
        {
            Pedestrians people = game.People;
            Camera cam = Camera.main;
            CameraRig rig = game.Rig;
            bool wasFrozen = people.frozen, parkFrozen = game.Park != null && game.Park.frozen;
            int oldTarget = people.target, oldStep = Density.TestStep;
            float oldHour = game.Clock != null ? game.Clock.hour : 12f;
            people.target = -1; people.frozen = false;
            if (game.Park != null) game.Park.frozen = false;
            Density.TestStep = Density.DefaultStep;   // Busy
            Density.LegacyRing = false;
            if (game.Clock != null) game.Clock.SetHour(12f);

            WorldVideo.DriveStreet(out Vector3 dc, out Vector3 df, out Vector3 dAlong, out Vector3 dLane);
            Vector3 downtown = dc + df * 3.5f; downtown.y = CityBuilder.CurbHeight + 0.1f;
            var spots = new (string name, Vector3 at)[]
            {
                ("spawn park", game.City.PlayerSpawn),
                ("downtown street", downtown),
                ("the strip", DistrictSpot(District.Strip)),
                ("the hood", DistrictSpot(District.Hood)),
                ("suburbs", DistrictSpot(District.Suburbs)),
            };

            // ---- nobody pops in; Concealed is only true while the picture is actually black ----
            int watched = 0, popIns = 0, withinView = 0, concealSamples = 0, uncoverFails = 0, loophole = 0;
            string first = "", uncoverFirst = "";
            var testedAt = new Dictionary<Pedestrian, int>();
            string nearInfo = "";
            bool nearOk = true;
            float MeanLuma(Texture2D tex)
            {
                Color32[] px = tex.GetPixels32();
                double sum = 0;
                for (int i = 0; i < px.Length; i++)
                    sum += (0.2126 * px[i].r + 0.7152 * px[i].g + 0.0722 * px[i].b) / 255.0;
                return px.Length > 0 ? (float)(sum / px.Length) : 1f;
            }
            foreach (var spot in spots)
            {
                player.Teleport(spot.at, Quaternion.LookRotation(Vector3.forward));
                if (rig != null) rig.yaw = 0f;
                people.Clear();
                if (game.Park != null) game.Park.Clear();
                float t0 = Time.time;
                while (Time.time - t0 < 12f)
                {
                    // the camera swings round while people come in
                    if (rig != null) rig.yaw += 60f * Time.deltaTime;
                    yield return null;
                    Vector3 pp = player.transform.position;
                    float luma = -1f;
                    float LumaNow()
                    {
                        if (luma < 0f)
                        {
                            Texture2D shot = RenderView(cam, cam.transform.position, cam.transform.position + cam.transform.forward, cam.fieldOfView, 80, 45);
                            luma = MeanLuma(shot);
                            Object.Destroy(shot);
                        }
                        return luma;
                    }
                    if (AmbientRing.Concealed)
                    {
                        concealSamples++;
                        if (!AmbientRing.ScreenCovered || LumaNow() > AmbientRing.CoveredLuma)
                        {
                            uncoverFails++;
                            if (uncoverFirst.Length < 200) uncoverFirst += $"[{spot.name} cover={AmbientRing.Cover:F2} luma={LumaNow():F3}] ";
                        }
                    }
                    var everyone = new List<Pedestrian>(people.All);
                    if (game.Park != null) everyone.AddRange(game.Park.Bodies());
                    foreach (Pedestrian q in everyone)
                    {
                        if (q == null || q.Dead || q.AmbientFrame == 0) continue;
                        if (testedAt.TryGetValue(q, out int seenFrame) && seenFrame == q.AmbientFrame) continue;
                        testedAt[q] = q.AmbientFrame;
                        if (Time.frameCount - q.AmbientFrame > 1) continue;   // placed in an earlier frame, not watched live
                        // a conceal-exemption placement while the picture is still visible is a pop-in loophole
                        if (!q.AmbientOpen && (!q.AmbientCovered || !AmbientRing.ScreenCovered || LumaNow() > AmbientRing.CoveredLuma))
                        {
                            loophole++;
                            if (first.Length < 200) first += $"[loophole {spot.name} cover={AmbientRing.Cover:F2} luma={LumaNow():F3}] ";
                        }
                        if (!q.AmbientOpen) continue;   // legal fill while the screen was black: not a visible pop-in
                        watched++;
                        Vector3 chest = q.transform.position + Vector3.up * 1.2f;
                        Vector3 v = cam.WorldToViewportPoint(chest);
                        Vector3 flat = q.transform.position - pp; flat.y = 0f;
                        bool inFrustum = v.z > 0f && v.x >= 0f && v.x <= 1f && v.y >= 0f && v.y <= 1f;
                        bool blocked = inFrustum && Physics.Linecast(cam.transform.position, chest, out RaycastHit hit)
                            && !hit.transform.IsChildOf(q.transform) && !hit.transform.IsChildOf(player.transform);
                        if (inFrustum && !blocked) withinView++;
                        if (inFrustum && !blocked && flat.magnitude < AmbientRing.PopInRange)
                        {
                            popIns++;
                            if (first.Length < 200) first += $"[{spot.name} {flat.magnitude:F0} m at {Time.time - t0:F1}s] ";
                        }
                    }
                }
                // where the crowd is: round the player, wherever they are
                int within60 = 0, total = 0;
                Vector3 me = player.transform.position;
                var all2 = new List<Pedestrian>(people.All);
                if (game.Park != null) all2.AddRange(game.Park.Bodies());
                foreach (Pedestrian q in all2)
                {
                    if (q == null || q.Dead) continue;
                    total++;
                    Vector3 f = q.transform.position - me; f.y = 0f;
                    if (f.magnitude <= 60f) within60++;
                }
                bool ok = total >= 25 && within60 >= 25 && within60 >= total * 0.6f;
                nearOk &= ok;
                nearInfo += $"{spot.name} {within60}/{total} ";
            }
            Check("nobody pops in after the first visible frame: no one the ambient ring places appears inside the camera's view within 40 m (unblocked)",
                popIns == 0 && watched >= 40,
                $"pop-ins={popIns} watched={watched} (spawned within the view but hidden behind cover: {withinView}) {first}");
            Check("Concealed is only ever true while the screen is actually covered (load, fade or respawn black)",
                concealSamples >= 5 && uncoverFails == 0,
                $"samples={concealSamples} uncovered={uncoverFails} {uncoverFirst}");
            Check("any placement while Concealed with the screen visible counts as a pop-in",
                loophole == 0,
                $"loophole placements={loophole} {first}");
            Check("the people who exist are round the player wherever they go (at least 60% within 60 m, and 25+)", nearOk, nearInfo);

            // ---- frame time: the ring is no heavier than the earlier, wider one (same place, same level, same noon) ----
            player.Teleport(downtown, Quaternion.LookRotation(Vector3.forward));
            if (rig != null) rig.yaw = 0f;
            float msNew = 0f, msOld = 0f, worstNew = 0f, worstOld = 0f;
            int runs = 0;
            for (int round = 0; round < 2; round++)
            {
                foreach (bool legacy in new[] { false, true })
                {
                    Density.LegacyRing = legacy;
                    people.Clear();
                    if (game.Park != null) game.Park.Clear();
                    yield return null;
                    float until = Time.time + 14f;
                    while (Time.time < until && (people.All.Count < people.TargetNow - 2 || people.TargetNow == 0)) yield return null;
                    yield return new WaitForSeconds(1f);
                    float fps = 0f, worst = 0f;
                    yield return StartCoroutine(MeasureFps(5f, (f, w) => { fps = f; worst = w; }));
                    if (legacy) { msOld += 1000f / Mathf.Max(0.1f, fps); worstOld = Mathf.Max(worstOld, 1000f / Mathf.Max(0.1f, worst)); }
                    else { msNew += 1000f / Mathf.Max(0.1f, fps); worstNew = Mathf.Max(worstNew, 1000f / Mathf.Max(0.1f, worst)); }
                    runs++;
                }
            }
            Density.LegacyRing = false;
            msNew /= 2f; msOld /= 2f;
            Check("the ambient ring costs no more frame time than the earlier wider ring (within 10%, same place and level)",
                runs == 4 && msNew <= msOld * 1.10f,
                $"ring {msNew:F1} ms/frame (worst {worstNew:F0} ms) vs earlier ring {msOld:F1} ms (worst {worstOld:F0} ms), people {people.All.Count}");

            people.Clear();
            if (game.Park != null) { game.Park.Clear(); game.Park.frozen = parkFrozen; }
            people.target = oldTarget; people.frozen = wasFrozen;
            Density.TestStep = oldStep;
            if (game.Clock != null) game.Clock.SetHour(oldHour);
        }
    }
}
