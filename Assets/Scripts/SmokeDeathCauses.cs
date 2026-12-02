using System.Collections;
using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// INT-D: regression cases for the causes of "I keep randomly dying" (Michael and Sean, Dec 1). The 10-minute soak
    /// (INT-S1) did not reproduce them on main's old rules (deaths_before: 0 deaths: its drives stayed under 17 m/s and never
    /// met a passing car), so each cause has its own case that FAILS on the old rules and passes on the fix.
    /// D1 a fast ramp/kerb hit must not blow the car up and kill the driver; D2 a car passing a walker must not hurt them
    /// but one driving at them must; D3 a bike crash must not kill on its own; D4 a non-explosive wreck at 1 hp must not
    /// kill the driver (Explode remains lethal: D1p). D1p/D3p are positive controls: a genuinely severe drop still explodes a car and a
    /// genuinely severe bike crash still kills, so the fixes cannot be passing by switching damage off (D2 already carries its own
    /// control: a car driven at the walker hurts). All on a private deck above the city.
    /// </summary>
    public partial class SmokeTest
    {
        static GameObject DeathDeck(Vector3 centre, Vector3 size)
        {
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "INT-D Deck";
            floor.transform.position = centre - Vector3.up * 0.25f;
            floor.transform.localScale = new Vector3(size.x, 0.5f, size.z);
            Physics.SyncTransforms();
            return floor;
        }

        IEnumerator DeathCauseChecks(Game game, PlayerController player)
        {
            IntIsolate(player);
            yield return StartCoroutine(IntFastRampDoesNotKill(game, player));
            IntIsolate(player);
            yield return StartCoroutine(IntPassingCarDoesNotHurt(game, player));
            IntIsolate(player);
            yield return StartCoroutine(IntBikeCrashNotLethal(game, player));
            IntIsolate(player);
            yield return StartCoroutine(IntJumpOntoRisingSlope(game, player));
            IntIsolate(player);
            yield return StartCoroutine(IntSevereDropExplodes(game, player));
            IntIsolate(player);
            yield return StartCoroutine(IntSevereBikeCrashKills(game, player));
            IntIsolate(player);
            yield return StartCoroutine(IntWreckDoesNotKillDriver(game, player));
            IntIsolate(player);
        }

        /// <summary>Records the first hits on a slope or deck: the closing speed along the contact normal and the vertical speed.</summary>
        sealed class ContactProbe : MonoBehaviour
        {
            public int Hits;
            public float NormalSpeed, VerticalSpeed;
            void OnCollisionEnter(Collision c)
            {
                if (Hits++ > 0 || c.contactCount == 0) return;
                NormalSpeed = Mathf.Abs(Vector3.Dot(c.relativeVelocity, c.GetContact(0).normal));
                VerticalSpeed = Mathf.Abs(c.relativeVelocity.y);
            }
        }

        // INT-D1j (tour glitch, Dec 1): the integration tour's ramp jump blew the player's car up ("long drop: landing 23.7 m/s, fell 5.9 m
        // (closing 27.7 m/s)"), which then left no car for the bail-out scene and the player short of health. A 5 m jump at 30 m/s forward
        // onto a rising slope is a hard landing, not a 13 m fall: the speed along the slope's normal is above the 16 m/s limit only because
        // of the 30 m/s forward speed, while the speed straight into the ground (about 10 m/s after a 5 m fall) is not.
        IEnumerator IntJumpOntoRisingSlope(Game game, PlayerController player)
        {
            PlayerFlow flow = PlayerFlow.Of(player);
            Vector3 deck = Traffic.Node(5, 7) + Vector3.up * 95f;
            GameObject floor = DeathDeck(deck + Vector3.forward * 60f, new Vector3(40f, 0f, 260f));
            var slope = GameObject.CreatePrimitive(PrimitiveType.Cube);
            slope.name = "INT-D1j Slope";
            slope.transform.rotation = Quaternion.Euler(-20f, 0f, 0f);
            slope.transform.localScale = new Vector3(8f, 0.5f, 8f);
            slope.transform.position = deck + new Vector3(0f, 1.13f, 29.85f);   // bottom edge at z=26 on the deck, rising 20 degrees for 8 m
            var probe = slope.AddComponent<ContactProbe>();
            Physics.SyncTransforms();
            Car car = Car.Spawn(VehicleClass.Sedan, deck + new Vector3(0f, 6f, 0f), Quaternion.LookRotation(Vector3.forward), 0);
            yield return null;
            player.EnterCar(car);
            player.health = player.maxHealth;
            int terminals0 = flow.Terminals, respawns0 = game.Respawns;
            car.Body.linearVelocity = Vector3.forward * 30f;
            float t = 0f;
            while (t < 4f && car != null && !car.Exploded) { t += Time.deltaTime; yield return null; }
            float fell = car != null ? car.PeakHeight - deck.y : 0f;
            bool premise = probe.Hits > 0 && probe.NormalSpeed > Car.LongDropLanding && probe.VerticalSpeed < Car.LongDropLanding;
            Check("INT-D1j a ~5 m jump at 30 m/s onto a rising slope is a hard landing, not a 13 m fall: the car does not blow up and the driver lives (tour ramp jump)",
                premise && car != null && !car.Exploded && player.health > 0f && flow.Terminals == terminals0 && game.Respawns == respawns0,
                $"slope hit: along normal {probe.NormalSpeed:F1} m/s, straight down {probe.VerticalSpeed:F1} m/s (limit {Car.LongDropLanding:F0}), peak {fell:F1} m above the deck, exploded={(car != null && car.Exploded)} reason='{(car != null ? car.LastExplodeReason : "gone")}' health={player.health:F0} hits={probe.Hits}");
            IntIsolate(player);
            player.health = player.maxHealth;
            if (car != null) Object.Destroy(car.gameObject);
            Object.Destroy(slope);
            Object.Destroy(floor);
            player.Teleport(game.City.PlayerSpawn, Quaternion.identity);
            yield return new WaitForSeconds(0.3f);
        }

        // INT-D1p positive control for D1: the fix must not have switched car damage off. A car that really falls 30 m onto
        // the deck (about 24 m/s straight into the ground after a >4 m drop) still blows up.
        IEnumerator IntSevereDropExplodes(Game game, PlayerController player)
        {
            Vector3 deck = Traffic.Node(7, 5) + Vector3.up * 95f;
            GameObject floor = DeathDeck(deck, new Vector3(40f, 0f, 40f));
            Car car = Car.Spawn(VehicleClass.Sedan, deck + new Vector3(0f, 30f, 0f), Quaternion.identity, 0);
            float t = 0f;
            while (t < 6f && car != null && !car.Exploded) { t += Time.deltaTime; yield return null; }
            Check("INT-D1p positive control: a car that really falls 30 m onto the ground still explodes (damage is not simply disabled)",
                car != null && car.Exploded, $"exploded={(car != null && car.Exploded)} reason='{(car != null ? car.LastExplodeReason : "gone")}' t={t:F1}");
            if (car != null) Object.Destroy(car.gameObject);
            Object.Destroy(floor);
            yield return new WaitForSeconds(0.3f);
        }

        // INT-D3p positive control for D3: a genuinely severe bike crash (impact above the 45 m/s fatal threshold) still kills a rider
        // whose health is within the 60 hp a throw-off can take (a full-health rider cannot die from the throw alone: that is by design).
        IEnumerator IntSevereBikeCrashKills(Game game, PlayerController player)
        {
            PlayerFlow flow = PlayerFlow.Of(player);
            Vector3 deck = Traffic.Node(3, 5) + Vector3.up * 95f;
            GameObject floor = DeathDeck(deck, new Vector3(40f, 0f, 40f));
            Car bike = Car.Spawn(VehicleClass.Motorbike, deck + new Vector3(0f, 0.3f, 0f), Quaternion.identity, 0);
            yield return new WaitForSeconds(0.5f);
            player.Teleport(bike.ExitPosition, Quaternion.identity);
            yield return null;
            player.EnterCar(bike);
            player.health = 50f;   // the same 50 hp rider as INT-D3: there 36 m/s leaves them at 1 hp, here 60 m/s (above FatalThrowOffImpact) kills
            int terminals0 = flow.Terminals, respawns0 = game.Respawns;
            player.ThrowOff(bike, 60f);   // a throw-off takes at most 60 hp; only above 45 m/s may it take the rider's last hp
            yield return new WaitForSeconds(1.2f);
            Check("INT-D3p positive control: the same 50 hp rider thrown off at a genuinely severe 60 m/s (above the fatal threshold) still dies, exactly one Wasted and one respawn",
                flow.Terminals == terminals0 + 1 && game.Respawns == respawns0 + 1 && player.CurrentCar == null,
                $"terminals={flow.Terminals - terminals0} respawns={game.Respawns - respawns0} health={player.health:F0} inCar={player.CurrentCar != null}");
            IntIsolate(player);
            player.health = player.maxHealth;
            if (bike != null) Object.Destroy(bike.gameObject);
            Object.Destroy(floor);
            player.Teleport(game.City.PlayerSpawn, Quaternion.identity);
            yield return new WaitForSeconds(0.3f);
        }

        IEnumerator IntFastRampDoesNotKill(Game game, PlayerController player)
        {
            PlayerFlow flow = PlayerFlow.Of(player);
            Vector3 deck = Traffic.Node(7, 3) + Vector3.up * 95f;
            GameObject floor = DeathDeck(deck + Vector3.forward * 60f, new Vector3(40f, 0f, 260f));
            var ramp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ramp.name = "INT-D1 Ramp";
            ramp.transform.rotation = Quaternion.Euler(-30f, 0f, 0f);
            ramp.transform.localScale = new Vector3(8f, 0.5f, 14f);
            ramp.transform.position = deck + new Vector3(0f, 2.2f, 70f);
            Physics.SyncTransforms();
            Car car = Car.Spawn(VehicleClass.Sedan, deck + new Vector3(0f, 0.4f, 0f), Quaternion.LookRotation(Vector3.forward), 0);
            yield return new WaitForSeconds(0.3f);
            player.EnterCar(car);
            player.health = player.maxHealth;
            int terminals0 = flow.Terminals, respawns0 = game.Respawns;
            car.Body.linearVelocity = Vector3.forward * 30f;
            GameInput.overrideMove = new Vector2(0f, 1f);
            float t = 0f, top = 0f;
            while (t < 6f && car != null && !car.Exploded && car.transform.position.z < deck.z + 130f)
            {
                t += Time.deltaTime;
                top = Mathf.Max(top, car.Speed);
                yield return null;
            }
            GameInput.overrideMove = Vector2.zero;
            yield return new WaitForSeconds(0.5f);
            Check("INT-D1 a 100+ km/h hit on a ramp or kerb is a crash, not a long drop: the car does not blow up and the driver lives (random deaths)",
                car != null && !car.Exploded && player.health > 0f && flow.Terminals == terminals0 && game.Respawns == respawns0 && top > 22f,
                $"top={top:F1} m/s exploded={(car != null && car.Exploded)} reason='{(car != null ? car.LastExplodeReason : "gone")}' health={player.health:F0} terminals={flow.Terminals - terminals0} respawns={game.Respawns - respawns0}");
            IntIsolate(player);
            player.health = player.maxHealth;
            if (car != null) Object.Destroy(car.gameObject);
            Object.Destroy(ramp);
            Object.Destroy(floor);
            player.Teleport(game.City.PlayerSpawn, Quaternion.identity);
            yield return new WaitForSeconds(0.3f);
        }

        IEnumerator IntPassingCarDoesNotHurt(Game game, PlayerController player)
        {
            Vector3 deck = Traffic.Node(7, 7) + Vector3.up * 95f;
            GameObject floor = DeathDeck(deck + Vector3.forward * 20f, new Vector3(60f, 0f, 120f));
            // pass 1: a car passes 2.2 m beside the walker at 12 m/s (a lane next to the pavement)
            player.Teleport(deck + new Vector3(0f, 0.15f, 20f), Quaternion.identity);
            yield return new WaitForSeconds(0.4f);
            player.health = player.maxHealth;
            Car car = Car.Spawn(VehicleClass.Sedan, deck + new Vector3(2.2f, 0.4f, -15f), Quaternion.LookRotation(Vector3.forward), 1);
            car.CoastUntil = Time.time + 20f;
            yield return new WaitForSeconds(0.3f);
            float lostBeside = 0f;
            for (float t = 0f; t < 4.5f && car.transform.position.z < deck.z + 45f; t += Time.deltaTime)
            {
                if (car.Body != null) car.Body.linearVelocity = new Vector3(0f, car.Body.linearVelocity.y, 12f);
                yield return null;
                lostBeside = Mathf.Max(lostBeside, player.maxHealth - player.health);
            }
            Object.Destroy(car.gameObject);
            // pass 2 (control): a car driving straight at the walker does hurt
            player.Teleport(deck + new Vector3(0f, 0.15f, 20f), Quaternion.identity);
            yield return new WaitForSeconds(0.4f);
            player.health = player.maxHealth;
            Car ram = Car.Spawn(VehicleClass.Sedan, deck + new Vector3(0f, 0.4f, -15f), Quaternion.LookRotation(Vector3.forward), 2);
            ram.CoastUntil = Time.time + 20f;
            yield return new WaitForSeconds(0.3f);
            float lostHit = 0f;
            for (float t = 0f; t < 4.5f && ram.transform.position.z < deck.z + 45f; t += Time.deltaTime)
            {
                if (ram.Body != null) ram.Body.linearVelocity = new Vector3(0f, ram.Body.linearVelocity.y, 12f);
                yield return null;
                lostHit = Mathf.Max(lostHit, player.maxHealth - player.health);
            }
            Check("INT-D2 a car passing 2 m beside a walker does not hurt them, one driving straight at them does (random deaths)",
                lostBeside < 0.5f && lostHit > 5f,
                $"passing car cost {lostBeside:F1} hp; car driven at the walker cost {lostHit:F1} hp");
            Object.Destroy(ram.gameObject);
            player.health = player.maxHealth;
            Object.Destroy(floor);
            player.Teleport(game.City.PlayerSpawn, Quaternion.identity);
            yield return new WaitForSeconds(0.3f);
        }

        IEnumerator IntBikeCrashNotLethal(Game game, PlayerController player)
        {
            PlayerFlow flow = PlayerFlow.Of(player);
            Vector3 deck = Traffic.Node(3, 7) + Vector3.up * 95f;
            GameObject floor = DeathDeck(deck, new Vector3(40f, 0f, 40f));
            player.Teleport(deck + new Vector3(0f, 0.15f, -4f), Quaternion.identity);
            Car bike = Car.Spawn(VehicleClass.Motorbike, deck + new Vector3(0f, 0.3f, 0f), Quaternion.identity, 0);
            yield return new WaitForSeconds(0.5f);
            player.Teleport(bike.ExitPosition, Quaternion.identity);
            yield return null;
            player.EnterCar(bike);
            player.health = 50f;
            int terminals0 = flow.Terminals, respawns0 = game.Respawns;
            player.ThrowOff(bike, 36f);   // would take 60 hp: more than the 50 left
            yield return new WaitForSeconds(1.2f);
            Check("INT-D3 a bike crash that would take more health than the rider has leaves them alive on foot, not Wasted (random deaths)",
                player.health >= 1f && flow.Terminals == terminals0 && game.Respawns == respawns0 && player.CurrentCar == null,
                $"health={player.health:F1} terminals={flow.Terminals - terminals0} respawns={game.Respawns - respawns0} inCar={player.CurrentCar != null}");
            IntIsolate(player);
            player.health = player.maxHealth;
            if (bike != null) Object.Destroy(bike.gameObject);
            Object.Destroy(floor);
            player.Teleport(game.City.PlayerSpawn, Quaternion.identity);
            yield return new WaitForSeconds(0.3f);
        }

        // INT-D4: a non-explosive wreck (car health reaches 0; Explode is not called) must not kill the driver.
        // Crash damage at the wheel already floors at 1 hp. The old Wreck() did a raw health -= 60 after ExitCar,
        // so a driver already at 1 hp died from a wreck that was not a blast. Explode() remains the lethal path
        // for occupants (INT-D1p).
        IEnumerator IntWreckDoesNotKillDriver(Game game, PlayerController player)
        {
            PlayerFlow flow = PlayerFlow.Of(player);
            Vector3 deck = Traffic.Node(5, 3) + Vector3.up * 95f;
            GameObject floor = DeathDeck(deck, new Vector3(40f, 0f, 40f));
            Car car = Car.Spawn(VehicleClass.Sedan, deck + new Vector3(0f, 0.3f, 0f), Quaternion.identity, 0);
            yield return new WaitForSeconds(0.5f);
            player.Teleport(car.ExitPosition, Quaternion.identity);
            yield return null;
            player.EnterCar(car);
            player.health = 1f;
            int terminals0 = flow.Terminals, respawns0 = game.Respawns;
            car.Damage(10000f);   // health to 0 -> Wreck(), not Explode()
            yield return new WaitForSeconds(1.2f);
            Check("INT-D4 a non-explosive wreck at 1 hp must not kill the driver: they are thrown out hurt, the car is wrecked but not exploded, and they live",
                player.health >= 1f && flow.Terminals == terminals0 && game.Respawns == respawns0
                && player.CurrentCar == null && car != null && car.Wrecked && !car.Exploded,
                $"health={player.health:F1} terminals={flow.Terminals - terminals0} respawns={game.Respawns - respawns0} inCar={player.CurrentCar != null} wrecked={(car != null && car.Wrecked)} exploded={(car != null && car.Exploded)}");
            IntIsolate(player);
            player.health = player.maxHealth;
            if (car != null) Object.Destroy(car.gameObject);
            Object.Destroy(floor);
            player.Teleport(game.City.PlayerSpawn, Quaternion.identity);
            yield return new WaitForSeconds(0.3f);
        }
    }
}
