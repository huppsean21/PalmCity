using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// "carentry.realtime": getting into a car recorded as a player would see it. No Time.captureFramerate, real timestamps:
    /// every frame is the game's own frame at the machine's own speed, so a hitch shows in the clip and in the numbers.
    /// Run it as an exclusive ticket (PC_EXCLUSIVE=1) so no other Unity or test steals the machine. Four entries (three driver
    /// entries: beside the door, from behind, from the far side; one passenger entry) are played twice: pass A with nothing
    /// recording (the game's own frame times), pass B with the real-time recorder on (the clip; its capture overhead shows in
    /// the numbers). Frame times are Time.unscaledDeltaTime per frame; p50/p95/p99/max are nearest-rank percentiles.
    /// Info only apart from "all four entries end seated": the smoothness judgement is by eye against San Andreas.
    /// </summary>
    public partial class SmokeTest
    {
        sealed class RtResult
        {
            public string label; public bool entered; public readonly List<float> dts = new List<float>();
        }

        static float Pct(List<float> sorted, float p)
        {
            if (sorted.Count == 0) return 0f;
            int idx = Mathf.Clamp(Mathf.CeilToInt(p * sorted.Count) - 1, 0, sorted.Count - 1);
            return sorted[idx];
        }

        static string RtStats(List<float> dts)
        {
            if (dts.Count == 0) return "no frames";
            var s = new List<float>(dts); s.Sort();
            float sum = 0f; foreach (float d in dts) sum += d;
            return $"n={dts.Count} {sum:F2}s mean {dts.Count / Mathf.Max(sum, 1e-3f):F1} fps, frame ms p50 {Pct(s, 0.50f) * 1000f:F1} p95 {Pct(s, 0.95f) * 1000f:F1} p99 {Pct(s, 0.99f) * 1000f:F1} max {s[s.Count - 1] * 1000f:F1}";
        }

        IEnumerator CarEntryFrameTime(Game game, PlayerController player)
        {
            // same session, no captureFramerate, no recording: a standing rest, a free walk and a free jog, then one driver entry.
            // Tells a 48 fps batch-mode ceiling (the walk and the jog would be 48 too) from a car-entry hitch (only the entry would be 48).
            Time.captureFramerate = 0;
            Debug.Log($"SMOKE INFO: rt cap targetFrameRate={Application.targetFrameRate} vSync={QualitySettings.vSyncCount} quality={QualitySettings.GetQualityLevel()}");
            ToTrack(game, player); ReelBack(game);
            player.RestoreBreath();
            yield return new WaitForSeconds(0.6f);
            GameInput.overrideMove = Vector2.zero;
            var stand = new List<float>();
            float t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < 3f) { yield return null; stand.Add(Time.unscaledDeltaTime); }
            var walk = new List<float>();
            GameInput.overrideMove = new Vector2(0f, 0.3f);
            t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < 4f) { yield return null; walk.Add(Time.unscaledDeltaTime); }
            var jog = new List<float>();
            GameInput.overrideMove = new Vector2(0f, 1f);
            t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < 4f) { yield return null; jog.Add(Time.unscaledDeltaTime); }
            GameInput.overrideMove = Vector2.zero;
            TravReset();
            Debug.Log($"SMOKE INFO: rt baseline standing (no car, no capture): {RtStats(stand)}");
            Debug.Log($"SMOKE INFO: rt baseline free walk (stick 0.3, no car, no capture): {RtStats(walk)}");
            Debug.Log($"SMOKE INFO: rt baseline free jog (stick 1.0, no car, no capture): {RtStats(jog)}");
            var enter = new RtResult { label = "driver, beside the door" };
            yield return StartCoroutine(RtEntry(game, player, enter, new Vector2(-3.2f, 0.2f), Car.DriverSide, 125f, false, null));
            Debug.Log($"SMOKE INFO: rt baseline enter [driver, beside] entered={enter.entered}: {RtStats(enter.dts)}; captureFramerate={Time.captureFramerate}");
            Check("CarEnterRT: a free walk, a free jog and a driver entry, all in the same real-time session with no capture rate, run to the end (frame times are reported, not barred)",
                enter.entered && walk.Count > 50 && jog.Count > 50 && Time.captureFramerate == 0,
                $"walk {RtStats(walk)}; jog {RtStats(jog)}; enter {RtStats(enter.dts)}; cap fps={Application.targetFrameRate} vSync={QualitySettings.vSyncCount}");
        }

        IEnumerator CarEntryRealtime(Game game, PlayerController player)
        {
            Time.captureFramerate = 0;
            float hl = 2.2f;
            var plan = new[]
            {
                ("driver, beside the door", new Vector2(-3.2f, 0.2f), Car.DriverSide, 125f),
                ("driver, from behind the car", new Vector2(0.3f, -(hl + 2.2f)), Car.DriverSide, 125f),
                ("driver, from the far side", new Vector2(3.2f, 0.2f), Car.DriverSide, 160f),
                ("passenger, beside the door", new Vector2(3.0f, 0.2f), Car.PassengerSide, -125f),
            };
            var all = new[] { new List<RtResult>(), new List<RtResult>(), new List<RtResult>() };
            for (int pass = 0; pass < 3; pass++)
            {
                for (int n = 0; n < plan.Length; n++)
                {
                    var (label, startLocal, side, camOff) = plan[n];
                    var res = new RtResult { label = label };
                    yield return StartCoroutine(RtEntry(game, player, res, startLocal, side, camOff, pass == 2, pass == 1 ? "rt" + (n + 1) : pass == 2 ? "rc" + (n + 1) : null));
                    all[pass].Add(res);
                    Debug.Log($"SMOKE INFO: rt {(pass == 0 ? "A (no capture)" : pass == 1 ? "B (recording)" : "C (lock-step 50 Hz companion)")} [{label}] entered={res.entered}: {(pass == 2 ? "frame times not meaningful (locked step)" : RtStats(res.dts))}");
                }
                var pooled = new List<float>();
                foreach (RtResult r in all[pass]) pooled.AddRange(r.dts);
                if (pass < 2) Debug.Log($"SMOKE INFO: rt {(pass == 0 ? "A (no capture)" : "B (recording)")} ALL FOUR: {RtStats(pooled)}; captureFramerate={Time.captureFramerate}");
            }
            bool seated = true; int frames = 0;
            var sb = new StringBuilder();
            for (int pass = 0; pass < 3; pass++)
                foreach (RtResult r in all[pass]) { seated &= r.entered; frames += r.dts.Count; sb.Append($"[{(pass == 0 ? "A" : pass == 1 ? "B" : "C")} {r.label}: entered={r.entered}, {r.dts.Count} frames] "); }
            Check("CarEnterRT: three driver entries (beside, behind, far side) and a passenger entry, played in real time with no capture rate, all end seated in the car",
                seated && frames > 200 && Time.captureFramerate == 0, sb.ToString());
        }

        IEnumerator RtEntry(Game game, PlayerController player, RtResult res, Vector2 startLocal, int side, float camOff, bool lockstep, string clip)
        {
            ToTrack(game, player); ReelBack(game);
            player.RestoreBreath();
            yield return new WaitForSeconds(0.5f);
            Vector3 p0 = player.transform.position;
            Car car = CarEntrySpawn(p0 + new Vector3(0f, 0f, 14f), 20f);
            yield return new WaitForSeconds(0.7f);
            Vector3 start = Occupant.Grounded(car.transform.TransformPoint(new Vector3(startLocal.x, 0f, startLocal.y)) + Vector3.up * 0.5f);
            player.Teleport(start, Quaternion.Euler(0f, 200f, 0f));
            float camYaw = car.transform.eulerAngles.y + camOff;
            if (game.Rig != null)
            {
                game.Rig.fixedDistance = 4.6f; game.Rig.fixedHeight = 1.5f; game.Rig.pitch = 10f;
                game.Rig.yaw = camYaw; player.lookYaw = camYaw;
            }
            yield return new WaitForSeconds(0.6f);
            if (clip != null) RtStart(clip, lockstep);
            yield return new WaitForSeconds(0.25f);
            player.BeginEnter(car, side);
            float t0 = Time.time;   // game time: equals real time here, and still counts right when the companion pass locks the step
            float seatedShut = 0f, tDoor = -1f;
            while (Time.time - t0 < 10f && (player.Busy || Time.time - t0 < 0.3f))
            {
                if (tDoor < 0f && car.DoorAngleOf(side) > 20f) tDoor = Time.time - t0;
                if (game.Rig != null) { game.Rig.yaw = camYaw; player.lookYaw = camYaw; }
                bool shut = player.Body != null && player.Body.Seated > 0.8f && car.DoorAngleOf(side) < 2f && player.CurrentCar == null;
                seatedShut = shut ? seatedShut + Time.deltaTime : 0f;
                if (seatedShut >= 0.2f) break;
                yield return null;
                res.dts.Add(Time.unscaledDeltaTime);
            }
            if (clip != null) RtStop(clip);
            // the full smoke's own bars (SmokeTest ~396): door over 20 deg within 1 s of BeginEnter, then seated and not Busy within 1.6 s of that
            Debug.Log($"SMOKE INFO: rt timing [{res.label}] door>20 at {tDoor:F2} s, loop ended (seated, door shut) at {Time.time - t0:F2} s => {Time.time - t0 - tDoor:F2} s after the door passed 20 deg; busy={player.Busy}");
            float tw = Time.time;
            while (player.CurrentCar != car && Time.time - tw < 4f) yield return null;
            res.entered = player.CurrentCar == car;
            yield return StartCoroutine(LeaveCar(player));
            if (car != null) Destroy(car.gameObject);
            ReelBack(game);
        }

        void RtStart(string name, bool lockstep)
        {
            if (m_reelRec == null) m_reelRec = gameObject.AddComponent<SmokeRecorder>();
            m_reelRec.width = 768; m_reelRec.height = 432; m_reelRec.fps = 50;
            m_reelRec.realTime = !lockstep;   // companion clip: game time locked to 50 Hz, the cadence pass A measured (JPEG frames)
            m_reelRec.folder = "video_" + name;
            m_reelRec.Begin();
        }

        void RtStop(string name)
        {
            m_reelRec.End();
            m_reelRec.realTime = false;
            Debug.Log($"SMOKE INFO: rt clip {name} frames={m_reelRec.Frames} capture cost mean {m_reelRec.MeanCaptureMs:F1} ms max {m_reelRec.MaxCaptureMs:F1} ms (render + request, main thread) folder=DevLog/video_{name} (raw RGBA frames + times.txt)");
        }
    }
}
