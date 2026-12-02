using System.Collections;
using System.IO;
using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// Targeted checks for the ChatGPT audit findings on this branch:
    /// atomic saves with backup, validate-then-commit load, honest save results,
    /// layered self-excluding ground contacts, ramp jumps, collision yaw, and
    /// police line of sight plus a physical arrest state.
    /// </summary>
    public partial class SmokeTest
    {
        IEnumerator AuditChecks(Game game, PlayerController player)
        {
            yield return AuditSaveChecks(game, player);
            yield return AuditCarChecks(game, player);
            yield return AuditWantedChecks(game, player);
        }

        IEnumerator AuditSaveChecks(Game game, PlayerController player)
        {
            string previousOverride = Game.SavePathOverride;
            string dir = Path.Combine(Application.temporaryCachePath, "pc_audit_save");
            Directory.CreateDirectory(dir);
            Game.SavePathOverride = Path.Combine(dir, "save.json");
            foreach (string leftover in new[] { Game.SavePath, Game.BackupPath, Game.SavePath + ".tmp" })
                if (File.Exists(leftover)) File.Delete(leftover);

            int firstMoney = game.Me.Money;
            Vector3 here = player.transform.position;
            bool firstOk = game.Save();
            Check("Save returns true when the file can be written", firstOk && File.Exists(Game.SavePath));

            game.Me.Earn(250);
            int secondMoney = game.Me.Money;
            bool secondOk = game.Save();
            string bak = File.Exists(Game.BackupPath) ? File.ReadAllText(Game.BackupPath) : "";
            string cur = File.Exists(Game.SavePath) ? File.ReadAllText(Game.SavePath) : "";
            Check("a second Save keeps a backup of the last good file",
                secondOk && bak.Length > 0 && MentionsMoney(bak, firstMoney) && MentionsMoney(cur, secondMoney),
                "bak=" + bak.Length + " first=" + firstMoney + " second=" + secondMoney);

            File.Delete(Game.SavePath);
            game.Me.Earn(80);
            bool recovered = game.Load();
            Check("Load recovers the backup when save.json is missing",
                recovered && game.Me.Money == firstMoney, "money=" + game.Me.Money);

            // with no backup to fall back on, a bad save.json must be refused and change nothing
            string held_bak = Game.BackupPath + ".hold";
            if (File.Exists(held_bak)) File.Delete(held_bak);
            File.Move(Game.BackupPath, held_bak);
            game.Me.Earn(40);
            int held = game.Me.Money;
            File.WriteAllText(Game.SavePath, "{\"version\":2}");
            bool stub = game.Load();
            Check("an incomplete save is rejected and leaves current state alone",
                !stub && game.Me.Money == held, "money=" + game.Me.Money + " stub=" + stub);

            File.WriteAllText(Game.SavePath, "{\"version\":99,\"money\":1,\"health\":80.0}");
            Check("an unknown save version is rejected", !game.Load() && game.Me.Money == held);

            // with the backup back, a corrupt save.json falls back to the last good file
            File.Move(held_bak, Game.BackupPath);
            File.WriteAllText(Game.SavePath, "{\"version\":2}");
            bool fellBack = game.Load();
            Check("a corrupt save.json falls back to the backup", fellBack && game.Me.Money == firstMoney,
                "money=" + game.Me.Money + " want=" + firstMoney);

            File.WriteAllText(Path.Combine(dir, "notdir"), "x");
            Game.SavePathOverride = Path.Combine(dir, "notdir", "save.json");
            bool failed = game.Save();
            Check("Save returns false when the file cannot be written", !failed);

            Game.SavePathOverride = Path.Combine(dir, "save.json");
            Check("a failed Save leaves the last good backup in place",
                File.Exists(Game.BackupPath) && MentionsMoney(File.ReadAllText(Game.BackupPath), firstMoney));

            // restore live money (the stub/load tests should have left it at firstMoney)
            if (game.Me.Money != firstMoney)
                game.Me.Restore(firstMoney, 0, 1f, game.Me.TimesBusted);
            player.Teleport(here, player.transform.rotation);

            foreach (string leftover in new[] { Game.SavePath, Game.BackupPath, Game.SavePath + ".tmp" })
                if (File.Exists(leftover)) File.Delete(leftover);
            Game.SavePathOverride = previousOverride;
            yield return null;
        }

        static bool MentionsMoney(string json, int money)
        {
            return json.Contains("\"money\": " + money) || json.Contains("\"money\":" + money);
        }

        IEnumerator AuditCarChecks(Game game, PlayerController player)
        {
            Vector3 pad = game.City.PlayerSpawn + new Vector3(24f, 0f, 24f);
            pad.y = 0.4f;

            // own-collider must not count as the ground while the car is in the air
            Car airborne = Car.Spawn(VehicleClass.Sedan, pad + Vector3.up * 10f, Quaternion.identity, 0);
            airborne.CoastUntil = Time.time + 30f;
            var self = airborne.gameObject.AddComponent<BoxCollider>();
            self.center = Vector3.zero;
            self.size = new Vector3(2.2f, 1.4f, 4.6f);
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            Check("a car's own collider does not count as the ground",
                !airborne.WheelsOnGround, "grounded=" + airborne.WheelsOnGround + " y=" + airborne.transform.position.y);

            // mid-air upward speed must not be capped at 2 m/s
            airborne.Body.linearVelocity = new Vector3(0f, 12f, 6f);
            yield return new WaitForFixedUpdate();
            float airY = airborne.Body.linearVelocity.y;
            Check("a car in the air keeps its upward speed so a ramp can launch it",
                airY > 8f, "vy=" + airY.ToString("F2"));
            Object.Destroy(airborne.gameObject);

            // a 20 degree ramp: the car may go up faster than the old 2 m/s cap while still in contact
            var ramp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ramp.name = "Audit Ramp";
            ramp.transform.position = pad + new Vector3(0f, 2.2f, 18f);
            ramp.transform.rotation = Quaternion.Euler(-20f, 0f, 0f);
            ramp.transform.localScale = new Vector3(8f, 0.5f, 28f);
            Vector3 rampStart = ramp.transform.position - ramp.transform.forward * 10f + Vector3.up * 1.2f;
            Car racer = Car.Spawn(VehicleClass.Sedan, rampStart, Quaternion.LookRotation(ramp.transform.forward), 0);
            racer.CoastUntil = Time.time + 30f;
            racer.Body.linearVelocity = racer.transform.forward * 22f;
            float maxVy = 0f;
            for (int i = 0; i < 45; i++)
            {
                yield return new WaitForFixedUpdate();
                if (racer != null && racer.Body != null)
                    maxVy = Mathf.Max(maxVy, racer.Body.linearVelocity.y);
            }
            Check("a car climbing a ramp can rise faster than 2 m/s", maxVy > 2.5f, "maxVy=" + maxVy.ToString("F2"));
            if (racer != null) Object.Destroy(racer.gameObject);
            Object.Destroy(ramp);

            // after a crash, steering must not overwrite the solver's yaw on the next tick.
            // done on a private floor high above the city so traffic, kerbs and buildings cannot interfere
            Vector3 deck = pad + Vector3.up * 80f;
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "Audit Floor";
            floor.transform.position = deck - Vector3.up * 0.25f;
            floor.transform.localScale = new Vector3(30f, 0.5f, 60f);
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = "Audit Wall";
            wall.transform.position = deck + new Vector3(0f, 1.2f, 9f);
            wall.transform.localScale = new Vector3(10f, 2.4f, 1f);
            var wb = wall.AddComponent<Rigidbody>();
            wb.isKinematic = true;
            Physics.SyncTransforms();
            // on top of the floor (not inside it), settled on its wheels, 14 m short of the wall
            Car rammer = Car.Spawn(VehicleClass.Sedan, deck + new Vector3(0f, 0.6f, -4f), Quaternion.LookRotation(Vector3.forward), 0);
            rammer.CoastUntil = Time.time + 30f;
            var rlog = rammer.gameObject.AddComponent<SmokeCollisionLog>();
            float vBefore = 0f;
            for (float t = 0f; t < 1f && !rammer.WheelsOnGround; t += Time.fixedDeltaTime)
                yield return new WaitForFixedUpdate();
            for (int i = 0; i < 10; i++)
                yield return new WaitForFixedUpdate();
            // a wall needs more than 14 m/s closing speed to count as a crash
            rammer.Body.linearVelocity = Vector3.forward * 26f + Vector3.right * 2f;
            float waited = 0f;
            while (rammer.LastCrashImpact <= 0f && waited < 2f)
            {
                yield return new WaitForFixedUpdate();
                waited += Time.fixedDeltaTime;
                if (rammer.LastCrashImpact <= 0f) vBefore = rammer.Body.linearVelocity.magnitude;
            }
            bool didHit = rammer.LastCrashImpact > 0f;
            rammer.Body.angularVelocity = new Vector3(0f, 4f, 0f);
            yield return new WaitForFixedUpdate();
            // YawAfterSteer is read at the end of the steer block, before contacts can bleed the spin.
            // The after-physics yaw is still logged: vda2 got 2.43 there even though the wall was hit at 19 m/s.
            float yawAfterPhysics = rammer.Body.angularVelocity.y;
            float yaw = rammer.YawAfterSteer;
            float age = rammer.LastCrashTime > 0f ? Time.time - rammer.LastCrashTime : -1f;
            Check("steering does not overwrite yaw on the tick after a crash",
                didHit && rammer.SteerYielded && Mathf.Abs(yaw) > 3.5f,
                "hit=" + rammer.LastCrashImpact.ToString("F1") + " yaw=" + yaw.ToString("F2") + " afterPhysics=" + yawAfterPhysics.ToString("F2")
                + " yielded=" + rammer.SteerYielded + " age=" + age.ToString("F2") + " wait=" + waited.ToString("F2")
                + " y=" + (rammer.transform.position.y - deck.y).ToString("F2") + " z=" + (rammer.transform.position.z - deck.z).ToString("F1")
                + " speedBeforeHit=" + vBefore.ToString("F1") + " knocks=" + rlog.Summary);
            Object.Destroy(floor);
            Object.Destroy(rammer.gameObject);
            Object.Destroy(wall);
            yield return null;
        }

        IEnumerator AuditWantedChecks(Game game, PlayerController player)
        {
            Wanted heat = Wanted.Instance != null ? Wanted.Instance : game.Heat;
            if (heat == null)
            {
                Check("police system is running for the arrest checks", false);
                yield break;
            }

            bool wasSpawning = heat.spawning;
            heat.spawning = false;
            heat.DismissAll();
            game.Me.ClearWanted();
            int busts = game.Me.TimesBusted;
            Vector3 home = game.City.PlayerSpawn;
            Vector3 stand = home + new Vector3(8f, 0f, 8f);
            stand.y = 0.3f;
            player.Teleport(stand, Quaternion.identity);
            yield return null;

            Vector3 ahead = Vector3.forward;
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = "Audit Sight Wall";
            wall.transform.position = stand + ahead * 3f + Vector3.up * 2f;
            wall.transform.localScale = new Vector3(10f, 4f, 0.6f);
            // a collider made this frame is not in the physics scene until transforms sync
            Physics.SyncTransforms();

            Check("line of sight is blocked by a wall",
                !Wanted.HasLineOfSight(stand, stand + ahead * 6f, player.transform, null));

            PoliceCar hidden = PoliceCar.Create(stand + ahead * 6f, Quaternion.LookRotation(-ahead), game.Me);
            heat.Cops.Add(hidden);
            if (hidden.Car != null)
            {
                hidden.Car.ai = false;
                hidden.Car.CoastUntil = Time.time + 60f;
                if (hidden.Car.Body != null)
                {
                    hidden.Car.Body.linearVelocity = Vector3.zero;
                    hidden.Car.Body.isKinematic = true;
                }
            }
            game.Me.SetStars(1);
            yield return new WaitForSeconds(0.8f);
            Check("a cop behind a wall does not start a physical arrest",
                game.Me.Arrest != PlayerState.ArrestState.Held && game.Me.Stars == 1 && game.Me.TimesBusted == busts,
                "arrest=" + game.Me.Arrest + " stars=" + game.Me.Stars + " timer=" + game.Me.bustTimer.ToString("F2"));

            yield return new WaitForSeconds(1.5f);
            Check("a cop cannot arrest you through a wall",
                game.Me.TimesBusted == busts && game.Me.Stars == 1,
                "busts=" + game.Me.TimesBusted + " stars=" + game.Me.Stars + " arrest=" + game.Me.Arrest);

            Object.Destroy(wall);
            yield return new WaitForSeconds(0.3f);
            Check("line of sight is clear once the wall is gone",
                Wanted.HasLineOfSight(stand, hidden.transform.position, player.transform, hidden.transform));

            yield return new WaitForSeconds(0.8f);
            Check("a cop with line of sight holds a stopped wanted player",
                game.Me.Arrest == PlayerState.ArrestState.Held || game.Me.TimesBusted > busts,
                "arrest=" + game.Me.Arrest + " timer=" + game.Me.bustTimer.ToString("F2"));

            yield return new WaitForSeconds(1.5f);
            Check("a held player is booked after the arrest timer",
                game.Me.TimesBusted == busts + 1 && game.Me.Stars == 0,
                "busts=" + game.Me.TimesBusted + " stars=" + game.Me.Stars);

            heat.DismissAll();
            game.Me.ClearWanted();
            // target matching: a cop assigned to someone else does not arrest the local player
            var otherGo = new GameObject("Audit Other Player");
            otherGo.transform.position = stand + Vector3.right * 40f;
            var other = otherGo.AddComponent<PlayerState>();
            yield return null;
            other.SetStars(1);
            player.Teleport(stand, Quaternion.identity);
            game.Me.SetStars(1);
            int busts2 = game.Me.TimesBusted;
            PoliceCar wrong = PoliceCar.Create(stand + ahead * 4f, Quaternion.LookRotation(-ahead), other);
            heat.Cops.Add(wrong);
            if (wrong.Car != null)
            {
                wrong.Car.ai = false;
                wrong.Car.CoastUntil = Time.time + 60f;
                if (wrong.Car.Body != null)
                {
                    wrong.Car.Body.linearVelocity = Vector3.zero;
                    wrong.Car.Body.isKinematic = true;
                }
            }
            yield return new WaitForSeconds(2.2f);
            Check("a cop assigned to someone else does not arrest you",
                game.Me.TimesBusted == busts2 && game.Me.Arrest != PlayerState.ArrestState.Held && game.Me.Stars >= 1,
                "busts=" + game.Me.TimesBusted + " arrest=" + game.Me.Arrest + " stars=" + game.Me.Stars);

            heat.DismissAll();
            game.Me.ClearWanted();
            game.Me.FinishBooking();
            Object.Destroy(otherGo);
            heat.spawning = wasSpawning;
            player.Teleport(home, Quaternion.identity);
            player.health = player.maxHealth;
            yield return null;
        }
    }
}
