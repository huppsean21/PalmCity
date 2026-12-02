using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// INT-S1 soak (Michael and Sean, Dec 1: "I keep randomly dying"): 10 minutes of what a player does between
    /// missions, with no wanted level and no fights: stand about, walk the pavements, drive the city with the
    /// traffic, get out at a stop and bail out at speed. Every health drop is logged with its cause
    /// (<see cref="DamageLog"/>) and every death with its cause (<see cref="PlayerFlow.RecordDeath"/>).
    /// PC_ONLY=soak runs it alone; PC_SOAK_SECONDS shortens it for a quick look (the gate is the 600 s run).
    /// </summary>
    public partial class SmokeTest
    {
        static float SoakSeconds => System.Environment.GetEnvironmentVariable("PC_SOAK_SECONDS") is string s
            && float.TryParse(s, out float v) && v > 0f ? v : 600f;

        IEnumerator SoakChecks(Game game, PlayerController player)
        {
            Wanted heat = Wanted.Instance != null ? Wanted.Instance : game.Heat;
            bool wasSpawning = heat != null && heat.spawning;
            if (heat != null) { heat.spawning = false; heat.DismissAll(); }
            PlayerState me = game.Me;
            if (me != null) me.ClearWanted();
            IntIsolate(player);
            yield return StartCoroutine(DeathCauseChecks(game, player));
            PlayerFlow flow = PlayerFlow.Of(player);
            int deaths0 = flow.Deaths.Count, terminals0 = flow.Terminals, unexplained0 = flow.UnexplainedDeaths, dmg0 = DamageLog.Count;
            var damageByCause = new Dictionary<string, float>();
            var hitsByCause = new Dictionary<string, int>();
            int lastSeen = DamageLog.Count;
            System.Action tally = () =>
            {
                int fresh = Mathf.Min(DamageLog.Count - lastSeen, DamageLog.Recent.Count);
                for (int i = DamageLog.Recent.Count - fresh; i < DamageLog.Recent.Count; i++)
                {
                    DamageEvent e = DamageLog.Recent[i];
                    damageByCause[e.cause] = (damageByCause.TryGetValue(e.cause, out float s) ? s : 0f) + e.amount;
                    hitsByCause[e.cause] = (hitsByCause.TryGetValue(e.cause, out int c) ? c : 0) + 1;
                    if (e.amount >= 1f) Debug.Log("SMOKE INFO: INT-S1 hit " + e);
                }
                if (DamageLog.Count - lastSeen > fresh) Debug.Log($"SMOKE INFO: INT-S1 {DamageLog.Count - lastSeen - fresh} small hits rolled out of the log before the tally");
                lastSeen = DamageLog.Count;
            };
            float duration = SoakSeconds, t0 = Time.time;
            int cycles = 0, bails = 0, stops = 0, drives = 0;
            float driven = 0f, walked = 0f;
            player.health = player.maxHealth;
            player.Teleport(game.City.PlayerSpawn, Quaternion.identity);
            yield return new WaitForSeconds(0.5f);
            int[] loop = { 2, 2, 6, 2, 6, 6, 2, 6 };   // a block loop on road nodes (i, j pairs)

            while (Time.time - t0 < duration)
            {
                cycles++;
                if (player.health < player.maxHealth)
                    Debug.Log($"SMOKE INFO: INT-S1 cycle {cycles} health {player.health:F0} before the top-up (as a pickup or a meal would)");
                player.health = player.maxHealth;
                if (me != null && me.Stars > 0) { Debug.Log($"SMOKE INFO: INT-S1 stars={me.Stars} appeared in the soak; cleared"); me.ClearWanted(); if (heat != null) heat.DismissAll(); }

                // idle
                float phase = Time.time;
                while (Time.time - phase < 15f && Time.time - t0 < duration) yield return null;

                // walk, changing direction, half of it sprinting
                phase = Time.time;
                Vector3 from = player.transform.position;
                int leg = 0;
                while (Time.time - phase < 30f && Time.time - t0 < duration)
                {
                    int l = (int)((Time.time - phase) / 6f);
                    if (l != leg) leg = l;
                    float a = leg * 1.7f;
                    GameInput.overrideMove = new Vector2(Mathf.Sin(a) * 0.6f, 1f).normalized;
                    GameInput.overrideSprint = (leg & 1) == 1;
                    yield return null;
                }
                walked += Vector3.Distance(from, player.transform.position);
                GameInput.overrideMove = Vector2.zero;
                GameInput.overrideSprint = false;
                if (Time.time - t0 >= duration) break;

                // drive a block loop with the traffic
                int k = (cycles % 4) * 2;
                Vector3 start = Traffic.Node(loop[k], loop[k + 1]);
                Vector3 next = Traffic.Node(loop[(k + 2) % 8], loop[(k + 3) % 8]);
                Vector3 dir = (next - start).normalized;
                Vector3 side = Vector3.Cross(Vector3.up, dir);
                Vector3 at = start + dir * 12f + side * 3.5f + Vector3.up * 0.15f;
                player.Teleport(at - side * 6f, Quaternion.LookRotation(dir));
                Car car = Car.Spawn(VehicleClass.Sedan, at, Quaternion.LookRotation(dir), cycles % 6);
                yield return new WaitForSeconds(0.3f);
                player.EnterCar(car);
                drives++;
                phase = Time.time;
                int wp = k;
                Vector3 last = car.transform.position;
                float stuckFor = 0f;
                while (car != null && !car.Wrecked && player.CurrentCar == car && Time.time - phase < 55f && Time.time - t0 < duration)
                {
                    Vector3 target = Traffic.Node(loop[(wp + 2) % 8], loop[(wp + 3) % 8]);
                    Vector3 to = target - car.transform.position; to.y = 0f;
                    if (to.magnitude < 14f) { wp = (wp + 2) % 8; continue; }
                    float ang = Vector3.SignedAngle(car.transform.forward, to, Vector3.up);
                    float want = Mathf.Abs(ang) > 25f || to.magnitude < 30f ? 8f : 17f;
                    float throttle = car.Speed < want ? 1f : car.Speed > want + 3f ? -0.6f : 0f;
                    if (car.Speed < 1.5f) stuckFor += Time.deltaTime; else stuckFor = 0f;
                    if (stuckFor > 3f)
                    {
                        // nose in a wall or a car: back off and swing round, as a player would
                        float back = Time.time;
                        while (Time.time - back < 1.6f && car != null && player.CurrentCar == car) { GameInput.overrideMove = new Vector2(-Mathf.Sign(ang), -1f); yield return null; }
                        stuckFor = 0f;
                    }
                    GameInput.overrideMove = new Vector2(Mathf.Clamp(ang / 30f, -1f, 1f), throttle);
                    driven += Vector3.Distance(last, car.transform.position);
                    last = car.transform.position;
                    yield return null;
                }
                GameInput.overrideMove = Vector2.zero;

                // get out: bail at speed on odd cycles, stop and step out on even ones
                if (car != null && player.CurrentCar == car)
                {
                    if ((cycles & 1) == 1 && car.Speed > PlayerController.BailOutSpeed + 1f)
                    {
                        bails++;
                        player.BeginExit();
                    }
                    else
                    {
                        float stop = Time.time;
                        while (Time.time - stop < 4f && car != null && Mathf.Abs(car.Speed) > 0.6f) { GameInput.overrideMove = new Vector2(0f, -1f); yield return null; }
                        GameInput.overrideMove = Vector2.zero;
                        stops++;
                        player.BeginExit();
                    }
                    float w = 0f;
                    while (w < 5f && (player.Busy || player.CurrentCar != null)) { w += Time.deltaTime; yield return null; }
                    if (player.CurrentCar != null) player.ExitCar();
                }
                yield return new WaitForSeconds(2f);
                if (car != null) Object.Destroy(car.gameObject);

                tally();
            }

            tally();
            IntIsolate(player);
            GameInput.overrideSprint = false;
            int deaths = flow.Deaths.Count - deaths0;
            var summary = new List<string>();
            foreach (var kv in damageByCause) summary.Add($"{kv.Key} -{kv.Value:F0} x{hitsByCause[kv.Key]}");
            string deathList = deaths > 0 ? string.Join(" || ", flow.Deaths.GetRange(flow.Deaths.Count - deaths, deaths)) : "none";
            string detail = $"{Time.time - t0:F0}s, {cycles} cycles, drove {driven:F0} m in {drives} drives, walked {walked:F0} m, {bails} bail-outs, {stops} stop-and-exits; "
                + $"damage events {DamageLog.Count - dmg0}: {(summary.Count > 0 ? string.Join(", ", summary) : "none")}; deaths {deaths}: {deathList}";
            Debug.Log("SMOKE INFO: INT-S1 soak " + detail);
            Check("INT-S1 soak: every death in 10 minutes of idle, walk, drive and car exits has a logged cause (none unexplained)",
                flow.UnexplainedDeaths == unexplained0 && Time.time - t0 >= duration - 1f && drives > 0, detail);
            Check("INT-S1 soak: no deaths at all in 10 calm minutes (no wanted level, no fights)",
                deaths == 0 && flow.Terminals == terminals0, detail);
            if (heat != null) { heat.DismissAll(); heat.spawning = wasSpawning; }
            player.health = player.maxHealth;
            player.Teleport(game.City.PlayerSpawn, Quaternion.identity);
            yield return new WaitForSeconds(0.5f);
        }
    }
}
