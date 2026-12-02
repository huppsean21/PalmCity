using System.Collections;
using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// INT-A/B/C integration cases (ChatGPT Phase 1 architecture note): the risky meeting points of movement,
    /// vehicles, police, damage and the terminal states, run on the integrated build. Single-player only; the
    /// multiplayer cases (INT-A7, INT-C6, INT-C7) are NOT RUN until netcode exists. Every check name starts with
    /// its case ID. PC_ONLY=integration runs just these; "int20" in smoke.request repeats each 20 times.
    /// </summary>
    public partial class SmokeTest
    {
        int IntReps => System.Environment.GetEnvironmentVariable("PC_INT_REPS") is string r && int.TryParse(r, out int n) && n > 0 ? n : 1;

        static Vector3 OnShelf(float x, float z, float lift) => new Vector3(x, Sea.FloorAt(x) + lift, z);

        IEnumerator IntegrationChecks(Game game, PlayerController player)
        {
            Wanted heat = Wanted.Instance != null ? Wanted.Instance : game.Heat;
            bool wasSpawning = heat != null && heat.spawning;
            if (heat != null) { heat.spawning = false; heat.DismissAll(); }
            PlayerFlow flow = PlayerFlow.Of(player);
            int unauthorized0 = flow.Unauthorized, dup0 = GameEvents.Duplicates;
            for (int rep = 0; rep < IntReps; rep++)
            {
                string tag = IntReps > 1 ? $" (rep {rep + 1}/{IntReps})" : "";
                yield return StartCoroutine(IntWiring(game, player, tag));
                IntIsolate(player);
                yield return StartCoroutine(IntDeepWater(game, player, tag));
                IntIsolate(player);
                yield return StartCoroutine(IntBailOut(game, player, tag));
                IntIsolate(player);
                yield return StartCoroutine(IntDieInCar(game, player, tag));
                IntIsolate(player);
                yield return StartCoroutine(IntBustedInCar(game, player, heat, tag));
                IntIsolate(player);
                yield return StartCoroutine(IntEnterWhileAttacking(game, player, tag));
                IntIsolate(player);
                yield return StartCoroutine(IntPoliceShore(game, player, heat, tag));
                IntIsolate(player);
                yield return StartCoroutine(IntOneTerminal(game, player, heat, tag));
                IntIsolate(player);
                yield return StartCoroutine(IntBikeCrash(game, player, tag));
                IntIsolate(player);
                yield return StartCoroutine(IntPoliceCarDestroyed(game, player, heat, tag));
                IntIsolate(player);
                yield return StartCoroutine(IntRamming(game, player, tag));
                IntIsolate(player);
                yield return StartCoroutine(IntRampPursuit(game, player, heat, tag));
                IntIsolate(player);
                yield return StartCoroutine(IntPoliceOverturn(game, player, heat, tag));
                IntIsolate(player);
                yield return StartCoroutine(IntDriveBy(game, player, tag));
                IntIsolate(player);
                yield return StartCoroutine(IntDieDuringCarjack(game, player, tag));
                IntIsolate(player);
                yield return StartCoroutine(IntTerminalClearsWanted(game, player, heat, PlayerMode.Wasted, tag));
                IntIsolate(player);
                yield return StartCoroutine(IntTerminalClearsWanted(game, player, heat, PlayerMode.Busted, tag));
                IntIsolate(player);
                yield return StartCoroutine(IntStandStillArrest(game, player, heat, tag));
                IntIsolate(player);
            }
            Check("INT-Z no unauthorized player state transitions during the integration cases", flow.Unauthorized == unauthorized0,
                $"unauthorized={flow.Unauthorized - unauthorized0} last={flow.LastUnauthorized}");
            Debug.Log($"SMOKE INFO: duplicate terminal/event attempts refused during the integration cases={GameEvents.Duplicates - dup0} refused terminals={flow.RefusedTerminals} processed events={GameEvents.Processed}");
            GameInput.overrideMove = Vector2.zero;
            GameInput.overrideHandbrake = false;
            if (player.CurrentCar != null) player.ExitCar();
            game.Me.ClearWanted();
            if (heat != null) { heat.DismissAll(); heat.spawning = wasSpawning; }
            player.health = player.maxHealth;
            player.Teleport(game.City.PlayerSpawn, Quaternion.identity);
            yield return new WaitForSeconds(0.5f);
        }

        /// <summary>Each case starts clean: a failure in one (a routine left running) must not cascade into the next.</summary>
        static void IntIsolate(PlayerController player)
        {
            GameInput.overrideMove = Vector2.zero;
            GameInput.overrideHandbrake = false;
            player.InterruptTransition();
            if (player.CurrentCar != null) player.ExitCar();
        }

        // INT-B (wiring): the player and the police drive through the same IVehicleInput command and the same Rigidbody physics
        IEnumerator IntWiring(Game game, PlayerController player, string tag)
        {
            Vector3 at = OnShelf(795f, -300f, 1.0f);
            player.Teleport(at + Vector3.left * 4f, Quaternion.identity);
            Car mine = Car.Spawn(VehicleClass.Sedan, at, Quaternion.LookRotation(Vector3.forward), 0);
            PoliceCar cop = PoliceCar.Create(at + new Vector3(0f, 0f, -14f), Quaternion.LookRotation(Vector3.forward), game.Me);
            yield return new WaitForSeconds(0.3f);
            player.EnterCar(mine);
            int seq0 = cop != null && cop.Car != null ? cop.Car.LastCommand.sequence : 0;
            yield return new WaitForSeconds(0.5f);
            bool playerWired = mine.InputSource is PlayerVehicleInput && mine.Body != null && !mine.Body.isKinematic;
            bool copWired = cop != null && cop.Car != null && cop.Car.InputSource is AiVehicleInput && cop.Car.Body != null && !cop.Car.Body.isKinematic
                && cop.Car.LastCommand.sequence > seq0;
            Check("INT-B0 player and police drive through one IVehicleInput into the same Car physics" + tag, playerWired && copWired,
                $"player={mine.InputSource?.GetType().Name} police={cop?.Car?.InputSource?.GetType().Name} copSeq {seq0}->{cop?.Car?.LastCommand.sequence}");
            player.ExitCar();
            if (cop != null) Object.Destroy(cop.gameObject);
            Object.Destroy(mine.gameObject);
            yield return null;
        }

        // INT-A1: drive into deep water: the car floods, the player gets out and swims; no "can't swim" respawn
        IEnumerator IntDeepWater(Game game, PlayerController player, string tag)
        {
            PlayerFlow flow = PlayerFlow.Of(player);
            Vector3 at = OnShelf(800f, 60f, 1.0f);
            player.Teleport(at + Vector3.forward * 4f, Quaternion.identity);
            Car car = Car.Spawn(VehicleClass.Sedan, at, Quaternion.LookRotation(Vector3.right), 0);
            yield return new WaitForSeconds(0.3f);
            player.EnterCar(car);
            int respawns0 = game.Respawns, terminals0 = flow.Terminals;
            GameInput.overrideMove = new Vector2(0f, 1f);
            float t = 0f, maxX = 0f;
            bool swam = false;
            while (t < 16f)
            {
                t += Time.deltaTime;
                if (car != null) maxX = Mathf.Max(maxX, car.transform.position.x);
                if (player.CurrentCar == null && player.Swim != null && player.Swim.Swimming) { swam = true; break; }
                yield return null;
            }
            GameInput.overrideMove = Vector2.zero;
            yield return new WaitForSeconds(1.0f);
            bool stillSwimming = player.Swim != null && player.Swim.Swimming;
            Check("INT-A1 driving into deep water floods the car and the player swims (no respawn, seat clear)" + tag,
                swam && stillSwimming && car != null && car.Flooded && car.Driver == null && game.Respawns == respawns0 && flow.Terminals == terminals0
                && flow.Mode == PlayerMode.Swimming,
                $"swam={swam} flooded={car != null && car.Flooded} depth={(car != null ? car.WaterDepth : 0f):F2} maxX={maxX:F0} respawns={game.Respawns - respawns0} mode={flow.Mode} t={t:F1}");
            // can't get back into a flooded car from the water
            bool floodedNow = car != null && car.Flooded;
            if (floodedNow) player.BeginEnter(car);   // (a car that never flooded cannot answer this: the check fails)
            yield return new WaitForSeconds(0.5f);
            Check("INT-A1 a swimmer cannot climb back into the flooded car" + tag, floodedNow && player.CurrentCar == null && !player.Busy,
                $"flooded={floodedNow} busy={player.Busy}");
            player.Teleport(game.City.PlayerSpawn, Quaternion.identity);
            if (car != null) Object.Destroy(car.gameObject);
            yield return new WaitForSeconds(0.3f);
        }

        // INT-A2: exit a moving vehicle: dive out, tumble, hurt by the speed, back on foot with control; the car rolls on
        IEnumerator IntBailOut(Game game, PlayerController player, string tag)
        {
            PlayerFlow flow = PlayerFlow.Of(player);
            Vector3 at = OnShelf(792f, -700f, 1.0f);
            player.Teleport(at + Vector3.left * 4f, Quaternion.identity);
            Car car = Car.Spawn(VehicleClass.Sedan, at, Quaternion.LookRotation(Vector3.forward), 0);
            yield return new WaitForSeconds(0.3f);
            player.EnterCar(car);
            player.health = player.maxHealth;
            GameInput.overrideMove = new Vector2(0f, 1f);
            float t = 0f;
            while (t < 6f && car.Speed < 12f) { t += Time.deltaTime; yield return null; }
            float speedAtExit = car.Speed;
            player.BeginExit();
            GameInput.overrideMove = Vector2.zero;
            yield return new WaitForSeconds(0.3f);
            float carSpeedAfter = car != null ? car.Speed : 0f;
            t = 0f;
            while (t < 4f && (player.Busy || player.CurrentCar != null)) { t += Time.deltaTime; yield return null; }
            yield return new WaitForSeconds(0.3f);
            float hurt = player.maxHealth - player.health;
            Check("INT-A2 bailing out of a moving car: tumble, speed-scaled damage, back on foot, the car rolls on" + tag,
                speedAtExit > PlayerController.BailOutSpeed && player.CurrentCar == null && !player.Busy && car.Driver == null && hurt >= 5f && hurt <= 35f
                && carSpeedAfter > 3f && flow.Mode == PlayerMode.OnFoot,
                $"exit speed={speedAtExit:F1} hurt={hurt:F1} car after={carSpeedAfter:F1} mode={flow.Mode} busy={player.Busy}");
            player.health = player.maxHealth;
            Object.Destroy(car.gameObject);
            yield return null;
        }

        // INT-A4: die inside a vehicle: one Wasted, seat released, one respawn, control back
        IEnumerator IntDieInCar(Game game, PlayerController player, string tag)
        {
            PlayerFlow flow = PlayerFlow.Of(player);
            Vector3 at = OnShelf(795f, -500f, 1.0f);
            player.Teleport(at + Vector3.left * 4f, Quaternion.identity);
            Car car = Car.Spawn(VehicleClass.Sedan, at, Quaternion.LookRotation(Vector3.forward), 0);
            yield return new WaitForSeconds(0.3f);
            player.EnterCar(car);
            yield return new WaitForSeconds(0.2f);
            int respawns0 = game.Respawns, terminals0 = flow.Terminals, life0 = flow.Life;
            player.health = 0f;
            yield return new WaitForSeconds(1.0f);
            Check("INT-A4 dying in a car: exactly one Wasted and one respawn, the seat is released, on foot with full health" + tag,
                game.Respawns == respawns0 + 1 && flow.Terminals == terminals0 + 1 && flow.Life == life0 + 1 && car.Driver == null && player.CurrentCar == null
                && player.health >= player.maxHealth - 0.01f && flow.Mode == PlayerMode.OnFoot && !player.Busy,
                $"respawns={game.Respawns - respawns0} terminals={flow.Terminals - terminals0} seat={(car.Driver != null ? "taken" : "free")} mode={flow.Mode} last={flow.LastTerminal}");
            Object.Destroy(car.gameObject);
            yield return null;
        }

        // INT-A5: busted while driving: one fine, seat released, the car gets no more input, one respawn
        IEnumerator IntBustedInCar(Game game, PlayerController player, Wanted heat, string tag)
        {
            if (heat == null) { Check("INT-A5 police system present" + tag, false); yield break; }
            PlayerFlow flow = PlayerFlow.Of(player);
            Vector3 at = OnShelf(795f, -400f, 1.0f);
            player.Teleport(at + Vector3.left * 4f, Quaternion.identity);
            Car car = Car.Spawn(VehicleClass.Sedan, at, Quaternion.LookRotation(Vector3.forward), 0);
            yield return new WaitForSeconds(0.3f);
            player.EnterCar(car);
            game.Me.Earn(2000);
            game.Me.SetStars(2);
            yield return null;
            int money0 = game.Me.Money, busted0 = game.Me.TimesBusted, respawns0 = game.Respawns;
            game.Me.BeginArrest();
            int fine = heat.Bust(game.Me);
            int again = heat.Bust(game.Me);   // a second bust in the same frame must be refused
            GameInput.overrideMove = new Vector2(0f, 1f);   // still pressing the throttle: the car must not get it
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            bool carIdle = car.InputSource == null && Mathf.Approximately(car.LastCommand.throttle, 0f);
            GameInput.overrideMove = Vector2.zero;
            yield return new WaitForSeconds(0.5f);
            Check("INT-A5 busted while driving: one fine, one respawn, the seat is released and the car gets no input" + tag,
                fine >= 0 && again < 0 && game.Me.Money == money0 - fine && game.Me.TimesBusted == busted0 + 1 && game.Respawns == respawns0 + 1
                && car.Driver == null && player.CurrentCar == null && carIdle && game.Me.Stars == 0,
                $"fine={fine} second={again} paid={money0 - game.Me.Money} busts={game.Me.TimesBusted - busted0} respawns={game.Respawns - respawns0} carIdle={carIdle} stars={game.Me.Stars}");
            Object.Destroy(car.gameObject);
            yield return null;
        }

        // INT-A6: enter a vehicle while attacking: the swing finishes or is dropped, the player sits and drives, no stuck fight state after
        IEnumerator IntEnterWhileAttacking(Game game, PlayerController player, string tag)
        {
            PlayerFlow flow = PlayerFlow.Of(player);
            Vector3 at = OnShelf(795f, -200f, 1.0f);
            Car car = Car.Spawn(VehicleClass.Sedan, at, Quaternion.LookRotation(Vector3.forward), 0);
            player.Teleport(car.HandlePosition(Car.DriverSide) - car.transform.right * 1.2f, Quaternion.LookRotation(car.transform.right));
            yield return new WaitForSeconds(0.4f);
            if (player.Fists != null) player.Fists.Attack();
            yield return null;
            bool wasAttacking = player.Fists != null && player.Fists.Attacking;
            player.BeginEnter(car);
            float t = 0f;
            while (t < 6f && (player.CurrentCar != car || player.Busy)) { t += Time.deltaTime; yield return null; }
            bool seated = player.CurrentCar == car && !player.Busy;
            GameInput.overrideMove = new Vector2(0f, 1f);
            yield return new WaitForSeconds(0.8f);
            GameInput.overrideMove = Vector2.zero;
            float drove = car.Speed;
            bool fightInCar = player.Fists != null && player.Fists.Attacking;
            player.ExitCar();
            yield return new WaitForSeconds(0.5f);
            Check("INT-A6 entering a car mid-attack: seated and driving, no fight state in the car or stuck after leaving" + tag,
                seated && drove > 1f && !fightInCar && player.CurrentCar == null && !(player.Fists != null && player.Fists.Attacking) && flow.Mode == PlayerMode.OnFoot,
                $"attacking at start={wasAttacking} seated={seated} t={t:F1} speed={drove:F1} fightInCar={fightInCar} mode={flow.Mode}");
            Object.Destroy(car.gameObject);
            yield return null;
        }

        // INT-B4: the player swims out to sea: the chasing police car stops at the shore and does not drive in
        IEnumerator IntPoliceShore(Game game, PlayerController player, Wanted heat, string tag)
        {
            if (heat == null) { Check("INT-B4 police system present" + tag, false); yield break; }
            player.Teleport(new Vector3(872f, Sea.Level - 0.5f, 120f), Quaternion.identity);   // within 55 m of the cop with a clear line: it drives straight at the swimmer
            game.Me.SetStars(2);
            PoliceCar cop = PoliceCar.Create(OnShelf(822f, 120f, 1.0f), Quaternion.LookRotation(Vector3.right), game.Me);
            heat.Cops.Add(cop);
            bool calm = heat.calm;
            heat.calm = true;   // no shooting: this case is about driving
            float t = 0f, maxX = 0f, deepest = 0f;
            bool flooded = false, stopped = false;
            while (t < 12f && cop != null && cop.Car != null)
            {
                t += Time.deltaTime;
                Vector3 p = cop.Car.transform.position;
                maxX = Mathf.Max(maxX, p.x);
                deepest = Mathf.Max(deepest, Water.Depth(p));
                flooded |= cop.Car.Flooded;
                stopped |= cop.AtShore;
                yield return null;
            }
            heat.calm = calm;
            bool swimming = player.Swim != null && player.Swim.Swimming;
            Check("INT-B4 police chase to the water's edge and stop; they do not drive into the sea after a swimmer" + tag,
                swimming && maxX > 828f && stopped && !flooded && deepest < 1.2f,
                $"swimming={swimming} reached x={maxX:F0} deepest={deepest:F2} flooded={flooded} atShore={stopped}");
            game.Me.ClearWanted();
            heat.DismissAll();
            player.Teleport(game.City.PlayerSpawn, Quaternion.identity);
            yield return new WaitForSeconds(0.3f);
        }

        // INT-C3 / INT-C5: shot dead (or blown up) during an arrest: exactly one terminal outcome, never Wasted and Busted
        IEnumerator IntOneTerminal(Game game, PlayerController player, Wanted heat, string tag)
        {
            if (heat == null) { Check("INT-C3 police system present" + tag, false); yield break; }
            PlayerFlow flow = PlayerFlow.Of(player);

            // C3: killed by police gunfire while held: health hits zero in the same frame as the booking
            player.Teleport(OnShelf(790f, -100f, 0.9f), Quaternion.identity);
            yield return new WaitForSeconds(0.2f);
            game.Me.Earn(1000);
            game.Me.SetStars(2);
            int respawns0 = game.Respawns, terminals0 = flow.Terminals, busted0 = game.Me.TimesBusted, money0 = game.Me.Money;
            game.Me.BeginArrest();
            player.Hurt(player.health + player.armour + 1f, false);
            int fine = heat.Bust(game.Me);
            yield return new WaitForSeconds(0.6f);
            int outcomes = game.Respawns - respawns0;
            Check("INT-C3 shot during an arrest: exactly one terminal outcome (one respawn, no second fine)" + tag,
                outcomes == 1 && flow.Terminals == terminals0 + 1 && game.Me.TimesBusted - busted0 <= 1 && (fine < 0 || game.Me.Money == money0 - fine),
                $"respawns={outcomes} terminals={flow.Terminals - terminals0} busts={game.Me.TimesBusted - busted0} fine={fine} last={flow.LastTerminal}");

            // C5: the car explodes with the player in it during an arrest
            Vector3 at = OnShelf(795f, -60f, 1.0f);
            player.Teleport(at + Vector3.left * 4f, Quaternion.identity);
            Car car = Car.Spawn(VehicleClass.Sedan, at, Quaternion.LookRotation(Vector3.forward), 0);
            yield return new WaitForSeconds(0.3f);
            player.EnterCar(car);
            game.Me.SetStars(2);
            respawns0 = game.Respawns; terminals0 = flow.Terminals; busted0 = game.Me.TimesBusted; money0 = game.Me.Money;
            game.Me.BeginArrest();
            car.Explode();
            fine = heat.Bust(game.Me);
            yield return null;
            int late = heat.Bust(game.Me);   // a late booking after the death must not be a second outcome in the same incident
            yield return new WaitForSeconds(0.6f);
            outcomes = game.Respawns - respawns0;
            Check("INT-C5 the car explodes during an arrest: exactly one terminal outcome, no duplicate fine or respawn" + tag,
                outcomes == 1 && flow.Terminals == terminals0 + 1 && game.Me.TimesBusted - busted0 <= 1 && car.Driver == null,
                $"respawns={outcomes} terminals={flow.Terminals - terminals0} busts={game.Me.TimesBusted - busted0} fine={fine} late={late} money={money0 - game.Me.Money}");
            game.Me.ClearWanted();
            heat.DismissAll();
            if (car != null) Object.Destroy(car.gameObject);
            player.health = player.maxHealth;
            player.Teleport(game.City.PlayerSpawn, Quaternion.identity);
            yield return new WaitForSeconds(0.3f);
        }

        // INT-A3: crash a motorcycle: a hard impact throws the rider, the seat clears, the rider is on foot and can get back on
        IEnumerator IntBikeCrash(Game game, PlayerController player, string tag)
        {
            PlayerFlow flow = PlayerFlow.Of(player);
            ToTrack(game, player);
            yield return null;
            Vector3 start = player.transform.position + Vector3.forward * 2f;
            Car bike = Car.Spawn(VehicleClass.Motorbike, start, Quaternion.identity, 0);
            GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = "Smoke INT-A3 Wall";
            wall.transform.position = start + Vector3.forward * 45f + Vector3.up * 1.5f;
            wall.transform.localScale = new Vector3(14f, 3f, 1f);
            yield return new WaitForSeconds(0.6f);
            player.Teleport(bike.ExitPosition, Quaternion.identity);
            yield return null;
            player.EnterCar(bike);
            player.health = player.maxHealth;
            int terminals0 = flow.Terminals, respawns0 = game.Respawns;
            float thrown0 = player.ThrownAt, top = 0f, t = 0f;
            GameInput.overrideMove = new Vector2(0f, 1f);
            while (t < 8f && player.ThrownAt == thrown0) { t += Time.deltaTime; top = Mathf.Max(top, bike.Speed); yield return null; }
            GameInput.overrideMove = Vector2.zero;
            bool thrown = player.ThrownAt != thrown0;
            yield return new WaitForSeconds(1.5f);
            bool onFoot = player.CurrentCar == null && bike.Driver == null && !player.Busy && flow.Mode == PlayerMode.OnFoot && player.health > 0f;
            player.EnterCar(bike);
            yield return new WaitForSeconds(0.3f);
            bool remounted = player.CurrentCar == bike && bike.Driver == player;
            Check("INT-A3 a motorcycle crash throws the rider: seat clear, on foot, hurt not killed, can remount" + tag,
                thrown && onFoot && remounted && flow.Terminals == terminals0 && game.Respawns == respawns0,
                $"thrown={thrown} top={top:F1} m/s t={t:F1} onFoot={onFoot} health={player.health:F0} remounted={remounted} mode={flow.Mode} respawns={game.Respawns - respawns0}");
            player.ExitCar();
            Object.Destroy(wall);
            Object.Destroy(bike.gameObject);
            TrafficBack(game);
            player.health = player.maxHealth;
            yield return null;
        }

        // INT-B7: a police car is destroyed: it leaves the pursuit (seat and unit released) and the chase carries on with another unit
        IEnumerator IntPoliceCarDestroyed(Game game, PlayerController player, Wanted heat, string tag)
        {
            if (heat == null) { Check("INT-B7 police system present" + tag, false); yield break; }
            player.Teleport(Traffic.Node(4, 4) + new Vector3(3.5f, 0.15f, 9f), Quaternion.identity);
            game.Me.SetStars(2);
            PoliceCar dead = PoliceCar.Create(Traffic.Node(4, 4) + new Vector3(-30f, 0.1f, 0f), Quaternion.LookRotation(Vector3.right), game.Me);
            heat.Cops.Add(dead);
            bool calm = heat.calm, spawning = heat.spawning;
            heat.calm = true;          // nobody is booked or shot during this case
            heat.spawning = true;      // the response sends a replacement
            yield return new WaitForSeconds(0.5f);
            Car wreck = dead.Car;
            Occupant officer = dead.Officer;
            var before = new System.Collections.Generic.HashSet<PoliceCar>(heat.Cops);   // the replacement must be a new unit
            wreck.Explode();
            float t = 0f;
            bool replaced = false;
            while (t < 10f && !replaced)
            {
                t += Time.deltaTime;
                foreach (PoliceCar c in heat.Cops)
                    if (c != null && !before.Contains(c) && c.Car != null && !c.Car.Wrecked && c.Target == game.Me) { replaced = true; break; }
                yield return null;
            }
            bool released = !heat.Cops.Contains(dead) && (officer == null || !officer.Seated || officer.transform.parent != wreck.transform);
            Check("INT-B7 a destroyed police car leaves the pursuit (unit and seat released) and another unit carries on" + tag,
                released && replaced && game.Me.Stars > 0,
                $"released={released} officerSeated={(officer != null && officer.Seated)} replaced={replaced} t={t:F1} cops={heat.Cops.Count} stars={game.Me.Stars}");
            heat.calm = calm;
            heat.spawning = spawning;
            game.Me.ClearWanted();
            heat.DismissAll();
            if (wreck != null) Object.Destroy(wreck.gameObject);
            player.Teleport(game.City.PlayerSpawn, Quaternion.identity);
            yield return new WaitForSeconds(0.3f);
        }

        // INT-W1 / INT-W2 (Sean's playtest, Dec 1): as in San Andreas, Wasted and Busted both clear the wanted level;
        // after the respawn the chase is over and the police stand down (no unit after the player, none sent)
        IEnumerator IntTerminalClearsWanted(Game game, PlayerController player, Wanted heat, PlayerMode kind, string tag)
        {
            string id = kind == PlayerMode.Wasted ? "INT-W1 dying" : "INT-W2 getting busted";
            if (heat == null) { Check(id + ": police system present" + tag, false); yield break; }
            PlayerFlow flow = PlayerFlow.Of(player);
            Vector3 at = Traffic.Node(5, 4) + new Vector3(3.5f, 0.15f, 9f);
            player.Teleport(at, Quaternion.identity);
            game.Me.Earn(1000);
            game.Me.SetStars(3);
            bool spawning = heat.spawning, calm = heat.calm;
            heat.spawning = true;   // a real response: units keep being sent while the player is wanted
            heat.calm = true;       // nobody books or shoots the player before the case does
            heat.Cops.Add(PoliceCar.Create(at + new Vector3(-40f, 0f, -9f), Quaternion.LookRotation(Vector3.right), game.Me));
            yield return new WaitForSeconds(2f);
            int chasingBefore = 0;
            foreach (PoliceCar c in heat.Cops) if (c != null && c.Target == game.Me) chasingBefore++;
            int starsBefore = game.Me.Stars, respawns0 = game.Respawns, terminals0 = flow.Terminals;
            if (kind == PlayerMode.Wasted)
                player.Hurt(player.health + player.armour + 1f, false);
            else
            {
                game.Me.BeginArrest();
                heat.Bust(game.Me);
            }
            yield return new WaitForSeconds(1.0f);
            int starsAfter = game.Me.Stars;
            // police stand down: for the next 4 s nothing chases the player and no unit is sent after them
            int after = 0, maxAfter = 0;
            for (float t = 0f; t < 4f; t += Time.deltaTime)
            {
                after = 0;
                foreach (PoliceCar c in heat.Cops) if (c != null && c.Target == game.Me && (c.Chasing || game.Me.Stars > 0)) after++;
                maxAfter = Mathf.Max(maxAfter, after);
                yield return null;
            }
            Check(id + " at 3 stars clears the wanted level; after the respawn the chase is over and the police stand down" + tag,
                starsBefore >= 3 && chasingBefore >= 1 && game.Respawns == respawns0 + 1 && flow.Terminals == terminals0 + 1
                && starsAfter == 0 && game.Me.Stars == 0 && maxAfter == 0,
                $"stars {starsBefore} -> {starsAfter} (4 s later {game.Me.Stars}), units after the player before={chasingBefore} after(max)={maxAfter}, respawns={game.Respawns - respawns0} terminals={flow.Terminals - terminals0} last={flow.LastTerminal}");
            heat.spawning = spawning;
            heat.calm = calm;
            game.Me.ClearWanted();
            heat.DismissAll();
            player.health = player.maxHealth;
            player.Teleport(game.City.PlayerSpawn, Quaternion.identity);
            yield return new WaitForSeconds(0.3f);
        }
    }
}
