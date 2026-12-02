using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// Teleporting while driving (TP-01): the player must stay seated in an intact car at the new place. The old
    /// Teleport moved only the player, switched the CharacterController back on inside the car and left the car behind.
    /// Also measures what the radar's second scene render costs a driving frame (RADAR-PERF).
    /// </summary>
    public partial class SmokeTest
    {
        sealed class TpRun
        {
            public bool seatedAtEnd, everUnseated, wrecked, exploded;
            public float hp0, hp1, distToDest, maxSpeed, endSpeed, firstUnseatedAt = -1f, startY, endY;
            public int impacts, hits;
            public string detail = "";
            public bool Bar(float maxDest)
                => seatedAtEnd && !everUnseated && !wrecked && !exploded && hp1 >= hp0 * 0.9f && distToDest < maxDest && endSpeed < 60f;
        }

        // 0 = old Teleport only, 1 = old Teleport plus the test's hand-placed car, 2 = the new Teleport
        IEnumerator TeleportCarOnce(Game game, PlayerController player, int variant, Vector3 start, Vector3 destP, TpRun run)
        {
            PlayerController.LegacyTeleportLeavesCarForTest = variant != 2;
            player.Teleport(start, Quaternion.identity);
            player.lookYaw = 0f;
            yield return new WaitForSeconds(0.5f);
            Vector3 fwd = Vector3.forward;
            Vector3 carPos = StreetLevel(start + fwd * 8f, WorldMap.DistrictAt(start));
            Car car = Car.Spawn(CarType.Sedan, carPos + Vector3.up * 0.2f, Quaternion.LookRotation(fwd));
            yield return null;
            if (car == null) { run.detail = "no car"; yield break; }
            player.EnterCar(car);
            GameInput.overrideEnabled = true;
            GameInput.overrideMove = Vector2.zero;
            car.CoastUntil = Time.time + 30f;
            if (car.Body != null) car.Body.linearVelocity = car.transform.forward * 8f;
            Car.HitLog.Clear();
            yield return new WaitForSeconds(0.6f);

            run.startY = car.transform.position.y;
            run.hp0 = car.health;
            Quaternion yaw = Quaternion.Euler(0f, 0f, 0f);
            player.Teleport(destP, yaw);
            if (variant == 1) PlaceOrHoldCar(car, destP, yaw);
            GameInput.overrideMove = new Vector2(0f, 1f);
            float t0 = Time.time;
            var trace = new List<string>();
            float nextTrace = 0f;
            while (Time.time - t0 < 3f)
            {
                bool seated = car != null && player.CurrentCar == car && !player.Busy
                    && Vector3.Distance(player.transform.position, car.SeatPosition) < 1.0f;
                if (!seated && !run.everUnseated) { run.everUnseated = true; run.firstUnseatedAt = Time.time - t0; }
                if (car != null)
                {
                    run.maxSpeed = Mathf.Max(run.maxSpeed, Mathf.Abs(car.Speed));
                    if (car.Wrecked) run.wrecked = true;
                    if (car.Exploded) run.exploded = true;
                }
                if (Time.time - t0 >= nextTrace)
                {
                    nextTrace += 0.5f;
                    trace.Add($"{Time.time - t0:F1}s inCar={player.CurrentCar == car} busy={player.Busy} car=({car.transform.position.x:F0},{car.transform.position.y:F1},{car.transform.position.z:F0}) spd={car.Speed:F1} hp={car.health:F0} wr={car.Wrecked} ex={car.Exploded} cc={player.GetComponent<CharacterController>().enabled}");
                }
                yield return null;
            }
            run.seatedAtEnd = player.CurrentCar == car && !player.Busy && Vector3.Distance(player.transform.position, car.SeatPosition) < 1.0f;
            run.hp1 = car.health;
            run.endY = car.transform.position.y;
            run.endSpeed = Mathf.Abs(car.Speed);
            Vector3 d = car.transform.position - destP; d.y = 0f;
            run.distToDest = d.magnitude;
            run.impacts = car.Deform != null ? car.Deform.Impacts : 0;
            run.hits = Car.HitLog.Count;
            run.detail = $"seatedEnd={run.seatedAtEnd} everUnseated={run.everUnseated}@{run.firstUnseatedAt:F2}s wrecked={run.wrecked} exploded={run.exploded} hp {run.hp0:F0}->{run.hp1:F0} distToDest={run.distToDest:F0}m endSpeed={run.endSpeed:F1} maxSpeed={run.maxSpeed:F1} y {run.startY:F1}->{run.endY:F1} dents={run.impacts} hits={run.hits}";
            Debug.Log($"SMOKE INFO: TP-01 variant {variant} trace: " + string.Join(" | ", trace));
            foreach (string h in Car.HitLog) Debug.Log("SMOKE INFO: TP-01 hit " + h);

            if (player.CurrentCar != null) player.ExitCar();
            Object.Destroy(car.gameObject);
            yield return null;
        }

        IEnumerator TeleportCarChecks(Game game, PlayerController player)
        {
            bool prevOverride = GameInput.overrideEnabled;
            Vector2 prevMove = GameInput.overrideMove;
            bool prevLegacy = PlayerController.LegacyTeleportLeavesCarForTest;
            Vector3 start = StreetLevel(game.City.PlayerSpawn, District.Downtown);
            var other = new List<(District d, Vector3 p)>();
            foreach (District d in System.Enum.GetValues(typeof(District)))
            {
                if (d == District.Downtown) continue;
                if (SpotIn(d, out Vector3 sp)) other.Add((d, StreetLevel(sp, d)));
            }
            Vector3 destP = other.Count > 0 ? other[other.Count - 1].p : start + new Vector3(300f, 0f, 300f);
            var runs = new TpRun[3] { new TpRun(), new TpRun(), new TpRun() };
            try
            {
                for (int v = 0; v < 3; v++)
                    yield return StartCoroutine(TeleportCarOnce(game, player, v, start, destP, runs[v]));
            }
            finally
            {
                PlayerController.LegacyTeleportLeavesCarForTest = prevLegacy;
                GameInput.overrideEnabled = prevOverride;
                GameInput.overrideMove = prevMove;
                if (player.CurrentCar != null) player.ExitCar();
            }
            const float arrive = 90f;
            Check("TP-01 teleporting while driving keeps the player seated in an intact car at the new place", runs[2].Bar(arrive), runs[2].detail);
            Check("TP-01 old: the old Teleport (player only) fails the same bar", !runs[0].Bar(arrive), runs[0].detail);
            Debug.Log("SMOKE INFO: TP-01 old Teleport plus a hand-placed car (what the playthrough route did): bar=" + runs[1].Bar(arrive) + " " + runs[1].detail);
            yield return null;
        }

        /// <summary>RADAR-PERF: what the map camera costs a frame, on foot (flat) and driving (tilted), by cost mode.</summary>
        IEnumerator RadarCostChecks(Game game, PlayerController player)
        {
            Radar radar = game.Radar;
            if (radar == null) yield break;
            bool prevOverride = GameInput.overrideEnabled;
            Vector2 prevMove = GameInput.overrideMove;
            Radar.MapCost prevCost = Radar.CostForTest;
            Vector3 start = StreetLevel(game.City.PlayerSpawn, District.Downtown);
            Car car = null;
            var lines = new List<string>();
            try
            {
                GameInput.overrideEnabled = true;
                GameInput.overrideMove = Vector2.zero;
                for (int scene = 0; scene < 2; scene++)
                {
                    if (scene == 0)
                    {
                        player.Teleport(start, Quaternion.identity);
                    }
                    else
                    {
                        Vector3 carPos = StreetLevel(start + Vector3.forward * 8f, WorldMap.DistrictAt(start));
                        car = Car.Spawn(CarType.Sedan, carPos + Vector3.up * 0.2f, Quaternion.identity);
                        yield return null;
                        player.EnterCar(car);
                        car.CoastUntil = Time.time + 120f;
                    }
                    yield return new WaitForSeconds(0.8f);
                    var frameSum = new double[3]; var renderSum = new double[3]; var n = new int[3];
                    for (int round = 0; round < 3; round++)
                        foreach (Radar.MapCost mode in new[] { Radar.MapCost.Legacy, Radar.MapCost.Cheap, Radar.MapCost.Off })
                        {
                            Radar.CostForTest = mode;
                            for (int f = 0; f < 70; f++)
                            {
                                int before = Radar.RenderCount;
                                yield return null;
                                if (f < 10) continue;
                                frameSum[(int)mode] += Time.unscaledDeltaTime * 1000.0;
                                if (Radar.RenderCount > before) renderSum[(int)mode] += Radar.LastRenderMs;
                                n[(int)mode]++;
                            }
                        }
                    string scn = scene == 0 ? "on foot (flat map)" : "driving (tilted map)";
                    lines.Add($"{scn}: legacy frame={frameSum[1] / n[1]:F1}ms mapRender={renderSum[1] / n[1]:F1}ms | cheap frame={frameSum[0] / n[0]:F1}ms mapRender={renderSum[0] / n[0]:F1}ms | off frame={frameSum[2] / n[2]:F1}ms");
                }
            }
            finally
            {
                Radar.CostForTest = prevCost;
                GameInput.overrideEnabled = prevOverride;
                GameInput.overrideMove = prevMove;
                if (player.CurrentCar != null) player.ExitCar();
                if (car != null) Object.Destroy(car.gameObject);
            }
            foreach (string l in lines) Debug.Log("SMOKE INFO: RADAR-PERF downtown " + l);
            yield return null;
        }
    }
}
