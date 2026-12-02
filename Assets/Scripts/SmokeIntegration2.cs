using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// The rest of the single-player INT cases: B1 ramming, B2 ramp jump in a pursuit, B3 police car overturns,
    /// C2 drive-by, C4 death during a carjacking. Physics cases run on a private deck high above the city so traffic,
    /// kerbs and buildings cannot interfere.
    /// </summary>
    public partial class SmokeTest
    {
        static GameObject IntDeck(Vector3 centre, Vector3 size)
        {
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "INT Deck";
            floor.transform.position = centre - Vector3.up * 0.25f;
            floor.transform.localScale = new Vector3(size.x, 0.5f, size.z);
            Physics.SyncTransforms();
            return floor;
        }

        // INT-B1: a side ram moves the struck car by physics only: it is shoved and spun by the solver, never snapped
        IEnumerator IntRamming(Game game, PlayerController player, string tag)
        {
            Vector3 deck = Traffic.Node(3, 6) + Vector3.up * 95f;
            GameObject floor = IntDeck(deck, new Vector3(60f, 0f, 60f));
            Car target = Car.Spawn(VehicleClass.Sedan, deck + Vector3.up * 0.3f, Quaternion.LookRotation(Vector3.forward), 1);
            Car rammer = Car.Spawn(VehicleClass.Sedan, deck + new Vector3(-14f, 0.3f, 0.6f), Quaternion.LookRotation(Vector3.right), 2);
            target.CoastUntil = Time.time + 30f;
            rammer.CoastUntil = Time.time + 30f;
            for (int i = 0; i < 25; i++) yield return new WaitForFixedUpdate();   // settle on the deck
            Vector3 p0 = target.Body.position;
            float yaw0 = target.transform.eulerAngles.y;
            rammer.Body.linearVelocity = Vector3.right * 15f;
            float maxStep = 0f, maxYawRate = 0f, waited = 0f;
            Vector3 last = target.Body.position;
            bool kinematic = false;
            while (waited < 2.5f)
            {
                yield return new WaitForFixedUpdate();
                waited += Time.fixedDeltaTime;
                if (target == null || target.Body == null) break;
                Vector3 p = target.Body.position;
                // a scripted snap shows as a jump far beyond what the body's own velocity could carry it in one step
                float allowed = (target.Body.linearVelocity.magnitude + 2f) * Time.fixedDeltaTime * 2.5f + 0.02f;
                maxStep = Mathf.Max(maxStep, (p - last).magnitude - allowed);
                maxYawRate = Mathf.Max(maxYawRate, Mathf.Abs(target.Body.angularVelocity.y));
                kinematic |= target.Body.isKinematic;
                last = p;
            }
            float moved = target != null ? Vector3.Distance(new Vector3(p0.x, 0f, p0.z), new Vector3(last.x, 0f, last.z)) : 0f;
            float turned = target != null ? Mathf.Abs(Mathf.DeltaAngle(yaw0, target.transform.eulerAngles.y)) : 0f;
            Check("INT-B1 a side ram shoves and spins the struck car by physics only (no snap, no scripted yaw)" + tag,
                rammer.LastCrashImpact > 5f && moved > 0.3f && (turned > 2f || maxYawRate > 0.2f) && maxStep <= 0f && !kinematic,
                $"impact={rammer.LastCrashImpact:F1} moved={moved:F2} m turned={turned:F1} deg yawRate={maxYawRate:F2} worstStepOver={maxStep:F3} kinematic={kinematic}");
            Object.Destroy(target.gameObject);
            Object.Destroy(rammer.gameObject);
            Object.Destroy(floor);
            yield return null;
        }

        // INT-B2: a ramp jump during a pursuit: the car leaves the ramp rising faster than 2 m/s, lands, and the police keep chasing
        IEnumerator IntRampPursuit(Game game, PlayerController player, Wanted heat, string tag)
        {
            if (heat == null) { Check("INT-B2 police system present" + tag, false); yield break; }
            Vector3 deck = Traffic.Node(6, 3) + Vector3.up * 95f;
            GameObject floor = IntDeck(deck + Vector3.forward * 40f, new Vector3(40f, 0f, 200f));
            var ramp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ramp.name = "INT Ramp";
            ramp.transform.rotation = Quaternion.Euler(-14f, 0f, 0f);
            ramp.transform.localScale = new Vector3(8f, 0.5f, 14f);
            ramp.transform.position = deck + new Vector3(0f, 1.4f, 10f);
            Physics.SyncTransforms();
            Car car = Car.Spawn(VehicleClass.Sedan, deck + new Vector3(0f, 0.4f, -30f), Quaternion.LookRotation(Vector3.forward), 0);
            yield return new WaitForSeconds(0.3f);
            player.EnterCar(car);
            player.health = player.maxHealth;
            game.Me.SetStars(2);
            bool calm = heat.calm;
            heat.calm = true;
            PoliceCar cop = PoliceCar.Create(deck + new Vector3(0f, 0.4f, -58f), Quaternion.LookRotation(Vector3.forward), game.Me);
            heat.Cops.Add(cop);
            yield return new WaitForSeconds(0.4f);
            car.Body.linearVelocity = Vector3.forward * 20f;
            GameInput.overrideMove = new Vector2(0f, 1f);
            float t = 0f, maxVy = 0f, airTime = 0f;
            bool landed = false, wasAir = false;
            while (t < 5f && car != null)
            {
                t += Time.deltaTime;
                if (car.Body != null) maxVy = Mathf.Max(maxVy, car.Body.linearVelocity.y);
                bool air = !car.WheelsOnGround;
                if (air) { airTime += Time.deltaTime; wasAir = true; }
                else if (wasAir && airTime > 0.25f) { landed = true; }
                if (landed && car.transform.position.z > deck.z + 40f) { GameInput.overrideMove = new Vector2(0f, -1f); }
                if (landed && t > 2.5f) break;
                yield return null;
            }
            GameInput.overrideMove = Vector2.zero;
            float gap0 = cop != null && cop.Car != null ? Vector3.Distance(cop.Car.transform.position, car.transform.position) : -1f;
            float chased = 0f;
            for (float w = 0f; w < 3f; w += Time.deltaTime)
            {
                if (cop != null && cop.Chasing) chased += Time.deltaTime;
                yield return null;
            }
            float gap1 = cop != null && cop.Car != null ? Vector3.Distance(cop.Car.transform.position, car.transform.position) : -1f;
            heat.calm = calm;
            Check("INT-B2 ramp jump in a pursuit: the car leaves the ramp rising >2 m/s, lands, and the police keep chasing" + tag,
                maxVy > 2f && landed && player.CurrentCar == car && chased > 2.5f && gap1 >= 0f && gap1 < gap0,
                $"maxVy={maxVy:F1} air={airTime:F2}s landed={landed} inCar={player.CurrentCar == car} chasing={chased:F1}/3s gap {gap0:F0}->{gap1:F0} m");
            IntIsolate(player);
            game.Me.ClearWanted();
            heat.DismissAll();
            if (car != null) Object.Destroy(car.gameObject);
            Object.Destroy(ramp);
            Object.Destroy(floor);
            player.health = player.maxHealth;
            player.Teleport(game.City.PlayerSpawn, Quaternion.identity);
            yield return new WaitForSeconds(0.3f);
        }

        // INT-B3: a police car overturns: within 6 s the officer climbs out (or the car is back on its wheels)
        IEnumerator IntPoliceOverturn(Game game, PlayerController player, Wanted heat, string tag)
        {
            if (heat == null) { Check("INT-B3 police system present" + tag, false); yield break; }
            // on the beach shelf (real ground, the same place INT-C3/C5 use), not on a private deck: integ_int3 showed the flipped car
            // reaching y=-50 at 35 m/s on the deck, i.e. falling away, so it never became "going nowhere" and the rule never applied
            Vector3 deck = OnShelf(790f, -300f, 0.15f);
            GameObject floor = null;
            player.Teleport(deck + new Vector3(12f, 0.2f, 0f), Quaternion.identity);
            game.Me.SetStars(2);
            bool calm = heat.calm;
            heat.calm = true;
            PoliceCar cop = PoliceCar.Create(deck + new Vector3(-6f, 0.4f, 0f), Quaternion.LookRotation(Vector3.forward), game.Me);
            heat.Cops.Add(cop);
            yield return new WaitForSeconds(0.6f);
            bool seatedFirst = cop.Officer != null && cop.Officer.Seated;
            Car c = cop.Car;
            c.Body.position = c.transform.position + Vector3.up * 1.2f;
            c.Body.rotation = Quaternion.AngleAxis(180f, c.transform.forward) * c.transform.rotation;
            c.Body.linearVelocity = Vector3.zero;
            c.Body.angularVelocity = Vector3.zero;
            float t = 0f, nextLog = 0f;
            bool resolved = false;
            while (t < 6f)
            {
                t += Time.deltaTime;
                if (t >= nextLog && cop != null && cop.Car != null)
                {
                    nextLog += 1f;
                    Debug.Log($"SMOKE INFO: INT-B3 t={t:F1} car rel=({cop.Car.transform.position.x - deck.x:F1},{cop.Car.transform.position.y - deck.y:F1},{cop.Car.transform.position.z - deck.z:F1}) up={cop.Car.transform.up.y:F2} speed={(cop.Car.Body != null ? cop.Car.Body.linearVelocity.magnitude : -1f):F1} seated={(cop.Officer != null && cop.Officer.Seated)} overturns={cop.Overturns}");
                }
                if (cop == null || cop.Car == null) break;
                bool officerOut = cop.Officer != null && !cop.Officer.Seated && !cop.Officer.Busy;
                if (officerOut || (cop.Car.transform.up.y > 0.5f && t > 1f)) { resolved = true; break; }
                yield return null;
            }
            Occupant o = cop != null ? cop.Officer : null;
            float oy = o != null ? o.transform.position.y - deck.y : 0f;
            heat.calm = calm;
            Debug.Log($"SMOKE INFO: INT-B3 end state: car y={(cop != null && cop.Car != null ? cop.Car.transform.position.y - deck.y : -999f):F1} vel={(cop != null && cop.Car != null && cop.Car.Body != null ? cop.Car.Body.linearVelocity.magnitude : -1f):F1} up={(cop != null && cop.Car != null ? cop.Car.transform.up.y : 0f):F2} officer busy={(o != null && o.Busy)} seated={(o != null && o.Seated)} wrecked={(cop != null && cop.Car != null && cop.Car.Wrecked)} exploded={(cop != null && cop.Car != null && cop.Car.Exploded)}");
            Check("INT-B3 an overturned police car: the officer climbs out within 6 s (or the car is back on its wheels)" + tag,
                seatedFirst && resolved && (o == null || o.Seated || (oy > -0.5f && oy < 2.5f)),
                $"seated first={seatedFirst} resolved={resolved} t={t:F1} upright={(cop != null && cop.Car != null ? cop.Car.transform.up.y : 0f):F2} officerOut={(o != null && !o.Seated)} officerY={oy:F2} overturns={(cop != null ? cop.Overturns : 0)}");
            // INT-B3b (ticket 107): a tumble can knock the officer out of the seat (Car.Scram used to start a 10 s flee)
            // before the 1.2 s "going nowhere" climb-out ran, so Overturns stayed 0 and Busy stayed true. This check
            // requires the overturn to be counted and the officer to be on their feet, free to act.
            bool free = o != null && !o.Seated && !o.Busy && o.Out && oy > -0.5f && oy < 2.5f;
            Check("INT-B3b an officer knocked out of the seat by a tumble still counts as an overturn climb-out, and is on their feet and free to act within 6 s" + tag,
                seatedFirst && (cop != null && cop.Overturns >= 1) && free,
                $"overturns={(cop != null ? cop.Overturns : 0)} seated={(o != null && o.Seated)} busy={(o != null && o.Busy)} onFoot={(o != null && o.Out)} officerY={oy:F2} t={t:F1}");
            game.Me.ClearWanted();
            heat.DismissAll();
            if (floor != null) Object.Destroy(floor);
            player.Teleport(game.City.PlayerSpawn, Quaternion.identity);
            yield return new WaitForSeconds(0.3f);
        }

        // INT-C2: a drive-by: one damage event per hit, and the crime goes to the shooter
        IEnumerator IntDriveBy(Game game, PlayerController player, string tag)
        {
            Pedestrians peds = Pedestrians.Instance;
            Pedestrian victim = peds != null ? peds.Borrow() : null;
            if (victim == null) { Check("INT-C2 drive-by: a pedestrian to shoot at" + tag, false, "Pedestrians.Borrow returned none (ready=" + (peds != null && peds.Ready) + ")"); yield break; }
            Vector3 at = Traffic.Node(5, 5) + new Vector3(3.5f, 0.3f, 14f);
            Car car = Car.Spawn(VehicleClass.Sedan, at, Quaternion.LookRotation(Vector3.forward), 0);
            yield return new WaitForSeconds(0.3f);
            player.EnterCar(car);
            game.Me.ClearWanted();
            Vector3 pedAt = at + Vector3.right * 6f;
            victim.transform.position = new Vector3(pedAt.x, at.y - 0.3f, pedAt.z);
            Physics.SyncTransforms();
            yield return new WaitForSeconds(0.3f);
            game.Arms.Give(Weapons.Kind.Pistol, 20);
            game.Arms.Select(Weapons.Kind.Pistol);
            bool driveBy = game.Arms.DriveByEnabled;
            game.Arms.DriveByEnabled = true;
            yield return new WaitForSeconds(0.6f);   // weapon switch
            float hp0 = victim.health;
            int crimes0 = game.Me.CrimesCommitted, stars0 = game.Me.Stars, shots0 = game.Arms.DriveByShots;
            bool fired = game.Arms.FireAt(victim.transform.position + Vector3.up * 1.2f);
            yield return null;
            yield return null;
            float lost = hp0 - victim.health;
            float oneHit = Weapons.Specs[(int)Weapons.Kind.Pistol].damage * 1.6f;
            Check("INT-C2 drive-by: one shot from the car is one damage event on the victim, and the crime goes to the shooter" + tag,
                fired && game.Arms.DriveByShots == shots0 + 1 && (Mathf.Abs(lost - oneHit) < 0.01f || (victim.Dead && lost > 0f))
                && (game.Me.CrimesCommitted > crimes0 || game.Me.Stars > stars0),
                $"fired={fired} shots={game.Arms.DriveByShots - shots0} lost={lost:F1} (one hit={oneHit:F1}) dead={victim.Dead} crimes+{game.Me.CrimesCommitted - crimes0} stars {stars0}->{game.Me.Stars}");
            game.Arms.DriveByEnabled = driveBy;
            IntIsolate(player);
            game.Me.ClearWanted();
            if (Wanted.Instance != null) Wanted.Instance.DismissAll();
            peds.Return(victim);
            Object.Destroy(car.gameObject);
            player.Teleport(game.City.PlayerSpawn, Quaternion.identity);
            yield return new WaitForSeconds(0.3f);
        }

        // INT-C4: the player dies in the middle of a carjacking: one respawn, the victim stays a valid person, the car is free
        IEnumerator IntDieDuringCarjack(Game game, PlayerController player, string tag)
        {
            PlayerFlow flow = PlayerFlow.Of(player);
            Vector3 at = Traffic.Node(5, 2) + new Vector3(3.5f, 0.3f, 14f);
            Car car = Car.Spawn(VehicleClass.Sedan, at, Quaternion.LookRotation(Vector3.forward), 3);
            yield return new WaitForSeconds(0.5f);
            Occupant driver = Occupant.SeatIn(car, Occupant.Role.Civilian);
            driver.reaction = Occupant.Reaction.Flee;
            game.Me.ClearWanted();
            yield return new WaitForSeconds(0.4f);
            bool seatedFirst = driver.Seated && car.NpcDriver == driver;
            player.Teleport(car.ExitPosition - car.transform.right * 2.5f - car.transform.forward * 1f, Quaternion.identity);
            yield return new WaitForSeconds(0.3f);
            player.health = player.maxHealth;
            int respawns0 = game.Respawns, terminals0 = flow.Terminals;
            player.BeginEnter(car);
            float t = 0f;
            while (t < 2f && !player.Busy) { t += Time.deltaTime; yield return null; }
            yield return new WaitForSeconds(0.45f);   // mid-jack: the door is open and the driver is being pulled
            bool midJack = player.Busy;
            player.Hurt(player.health + player.armour + 1f, false);
            yield return new WaitForSeconds(3.5f);
            bool victimOk = driver != null && driver.gameObject.activeInHierarchy
                && (driver.Seated ? car.NpcDriver == driver : car.NpcDriver != driver);
            Check("INT-C4 death during a carjacking: one respawn, the player is out of the car, the victim stays valid" + tag,
                seatedFirst && midJack && game.Respawns - respawns0 == 1 && flow.Terminals - terminals0 == 1 && player.CurrentCar != car
                && car.Driver == null && !player.Busy && flow.Mode == PlayerMode.OnFoot && victimOk,
                $"seatedFirst={seatedFirst} midJack={midJack} respawns={game.Respawns - respawns0} terminals={flow.Terminals - terminals0} inCar={player.CurrentCar == car} busy={player.Busy} mode={flow.Mode} victim={(driver == null ? "gone" : driver.Seated ? "seated" : driver.Lying ? "down" : "on foot")} npcDriver={(car.NpcDriver == driver)}");
            IntIsolate(player);
            player.health = player.maxHealth;
            if (driver != null) Object.Destroy(driver.gameObject);
            Object.Destroy(car.gameObject);
            player.Teleport(game.City.PlayerSpawn, Quaternion.identity);
            yield return new WaitForSeconds(0.3f);
        }

        // INT-E1 (ChatGPT review, Dec 1): the named on-foot stand-still arrest. The tour showed "not arrested after 25 s standing
        // still with police around"; the older busted check places the car beside the player, so this one starts a real response
        // 40 m away on the downtown road and the player does nothing: the car must arrive, an officer must get out, hold and book
        // them (one fine, one terminal outcome, stars gone, back at the start) within 30 s.
        IEnumerator IntStandStillArrest(Game game, PlayerController player, Wanted heat, string tag)
        {
            if (heat == null) { Check("INT-E1 police system present" + tag, false); yield break; }
            PlayerFlow flow = PlayerFlow.Of(player);
            Vector3 at = Traffic.Node(5, 4) + new Vector3(3.5f, 0.15f, 9f);
            player.Teleport(at, Quaternion.identity);
            game.Me.ClearWanted();
            heat.DismissAll();
            game.Me.Earn(1000);
            game.Me.SetStars(2);
            bool spawning = heat.spawning, calm = heat.calm;
            heat.spawning = false;
            heat.calm = false;   // police act on the player as in play
            PoliceCar car = PoliceCar.Create(at + new Vector3(-40f, 0f, -9f), Quaternion.LookRotation(Vector3.right), game.Me);
            heat.Cops.Add(car);
            int money0 = game.Me.Money, busted0 = game.Me.TimesBusted, respawns0 = game.Respawns, terminals0 = flow.Terminals;
            GameInput.overrideMove = Vector2.zero;
            float t = 0f, arrivedAt = -1f, officerOutAt = -1f;
            float closest = 999f;
            while (t < 30f && game.Me.TimesBusted == busted0)
            {
                t += Time.deltaTime;
                if (car != null)
                {
                    closest = Mathf.Min(closest, Vector3.Distance(car.transform.position, player.transform.position));
                    if (arrivedAt < 0f && closest < 8f) arrivedAt = t;
                    Occupant o = car.Officer;
                    if (officerOutAt < 0f && o != null && o.Out) officerOutAt = t;
                }
                yield return null;
            }
            float bustedAt = t;
            yield return new WaitForSeconds(1.0f);
            Check("INT-E1 standing still on foot with police coming: the car arrives, an officer gets out, and they are booked within 30 s (one fine, one terminal outcome, stars cleared)" + tag,
                game.Me.TimesBusted == busted0 + 1 && money0 > game.Me.Money
                && game.Respawns == respawns0 + 1 && flow.Terminals == terminals0 + 1 && game.Me.Stars == 0,
                $"bustedAt={bustedAt:F1}s arrived(<8 m)={arrivedAt:F1}s officerOut={officerOutAt:F1}s closest={closest:F1} m fine={money0 - game.Me.Money} busts={game.Me.TimesBusted - busted0} respawns={game.Respawns - respawns0} terminals={flow.Terminals - terminals0} stars={game.Me.Stars} last={flow.LastTerminal}");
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
