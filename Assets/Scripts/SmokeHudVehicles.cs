using System.Collections.Generic;
using System.Collections;
using System.IO;
using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// HUD and vehicles at the modded San Andreas (closer to GTA V) bar: radar, search circle,
    /// wheels, GPS, ground pickups, smoother traffic, body damage, trailers and drive-by aim.
    /// </summary>
    public partial class SmokeTest
    {
        IEnumerator HudVehicleChecks(Game game, PlayerController player)
        {
            game.Me.ClearWanted();
            game.Heat.DismissAll();
            player.Teleport(game.City.PlayerSpawn, Quaternion.identity);
            yield return null;
            yield return null;

            Radar radar = game.Radar;
            Check("radar is on the HUD", radar != null && Radar.Instance == radar && radar.MapCamera != null && radar.MapTexture != null,
                radar == null ? "missing" : "ok");
            if (radar != null)
            {
                radar.LateTickForTest();
                Check("radar is rectangular, wider than it is tall", radar.ScreenRect.width > radar.ScreenRect.height + 20f
                    && radar.ScreenRect.width / Mathf.Max(1f, radar.ScreenRect.height) > 1.2f,
                    $"rect={radar.ScreenRect.width:F0}x{radar.ScreenRect.height:F0}");
                Check("radar is flat on foot", radar.Mode == Radar.ViewMode.Flat, "mode=" + radar.Mode);
            }

            // health and armour bars under the map follow the player
            player.health = player.maxHealth * 0.4f;
            player.armour = 0f;
            if (radar != null) radar.LateTickForTest();
            Check("health bar under the radar tracks health", radar != null && Mathf.Abs(radar.HealthFraction - 0.4f) < 0.02f
                && radar.HealthBarRect.width > 100f && radar.HealthBarRect.y > radar.ScreenRect.y,
                radar == null ? "no radar" : $"hp={radar.HealthFraction:F2} y={radar.HealthBarRect.y:F0}");
            player.armour = 70f;
            if (radar != null) radar.LateTickForTest();
            Check("armour bar under the radar tracks armour", radar != null && Mathf.Abs(radar.ArmourFraction - 0.7f) < 0.02f,
                radar == null ? "no radar" : "armour=" + radar.ArmourFraction.ToString("F2"));

            // armour soaks combat damage, not a fall
            float hp = player.health, arm = player.armour;
            player.Hurt(30f, true);
            Check("armour soaks bullets and punches first", Mathf.Abs(player.armour - (arm - 30f)) < 0.1f && Mathf.Abs(player.health - hp) < 0.1f,
                $"hp={player.health - hp:F1} armour={player.armour - arm:F1}");
            hp = player.health; arm = player.armour;
            player.Hurt(20f, false);
            Check("crashes still hit health", Mathf.Abs(player.health - (hp - 20f)) < 0.1f && Mathf.Abs(player.armour - arm) < 0.1f,
                $"hp={player.health - hp:F1}");
            Check("HESOYAM also fills armour", CheatCodes.Apply("HESOYAM") && player.health == player.maxHealth && player.armour == player.maxArmour);

            // tilted 3D radar while driving
            Car sedan = Car.Spawn(VehicleClass.Sedan, player.transform.position + player.transform.right * 4f + Vector3.up * 0.3f, player.transform.rotation, 0);
            yield return new WaitForSeconds(0.4f);
            player.EnterCar(sedan);
            yield return null;
            if (radar != null) radar.LateTickForTest();
            Check("radar tilts to 3D when driving", radar != null && radar.Mode == Radar.ViewMode.Tilted && player.CurrentCar == sedan,
                radar == null ? "no radar" : "mode=" + radar.Mode);
            player.ExitCar();
            yield return null;
            if (radar != null) radar.LateTickForTest();
            Check("radar returns to 2D on foot", radar != null && radar.Mode == Radar.ViewMode.Flat, radar == null ? "no radar" : "mode=" + radar.Mode);

            // search circle grows with stars; 6 seconds outside it clears the wanted level
            player.Teleport(game.City.PlayerSpawn, Quaternion.identity);
            game.Heat.spawning = false;
            game.Heat.DismissAll();
            game.Me.SetStars(1);
            float r1 = Wanted.SearchRadiusFor(1);
            float r3 = Wanted.SearchRadiusFor(3);
            float r5 = Wanted.SearchRadiusFor(5);
            Check("search circle grows with the stars", r1 > 50f && r3 > r1 + 40f && r5 > r3 + 40f,
                $"r1={r1:F0} r3={r3:F0} r5={r5:F0}");
            Check("search circle starts on the player", game.Me.HasSearch && Radar.Horizontal(game.Me.SearchOrigin, player.transform.position) < 2f,
                "origin dist=" + Radar.Horizontal(game.Me.SearchOrigin, player.transform.position).ToString("F1"));
            if (radar != null) radar.LateTickForTest();
            Check("search circle is drawn on the radar", radar != null && radar.SearchCircleVisible && Mathf.Abs(radar.SearchRadiusDrawn - r1) < 1f,
                radar == null ? "no radar" : $"visible={radar.SearchCircleVisible} r={radar.SearchRadiusDrawn:F0}");

            // still inside the circle: 6 seconds does not clear the stars
            float waited = 0f;
            while (waited < 6.3f)
            {
                game.Me.TickSearch(0.25f, r1, false);
                waited += 0.25f;
            }
            Check("staying inside the search circle does not lose the cops in 6 s", game.Me.Stars == 1 && game.Me.OutsideSearch < 0.1f,
                $"stars={game.Me.Stars} outside={game.Me.OutsideSearch:F1}");

            // teleport well outside, then 6 seconds loses them
            Vector3 origin = game.Me.SearchOrigin;
            player.Teleport(origin + new Vector3(r1 + 20f, 0.3f, 0f), Quaternion.identity);
            game.Me.TickSearch(0f, r1, false); // refresh position, do not count a frame yet
            waited = 0f;
            bool lost = false;
            while (waited < 6.2f)
            {
                lost = game.Me.TickSearch(0.25f, r1, false);
                waited += 0.25f;
                if (lost) break;
            }
            Check("staying outside the search circle for 6 s loses the cops", lost && game.Me.Stars == 0 && waited >= 5.9f && waited <= 6.3f,
                $"lost={lost} stars={game.Me.Stars} t={waited:F2}");
            game.Heat.spawning = true;

            // weapon wheel and radio wheel (current track)
            WeaponWheel wheel = game.Wheel;
            game.Arms.Give(Weapons.Kind.Pistol, 24);
            game.Arms.Give(Weapons.Kind.Smg, 80);
            game.Arms.Select(Weapons.Kind.Unarmed);
            Check("weapon wheel exists", wheel != null);
            if (wheel != null)
            {
                wheel.SetOpen(true, 1);
                Check("weapon wheel opens on a hold and highlights a slot", wheel.Open && wheel.Highlight == 1);
                wheel.Apply(game.Arms, 1);
                wheel.SetOpen(false);
                Check("releasing the weapon wheel selects that weapon", game.Arms.Current == Weapons.Kind.Pistol && !wheel.Open,
                    "current=" + game.Arms.Current);
            }

            Radio radio = Radio.Instance;
            if (radio != null && radio.Stations.Count > 0)
            {
                // pick a music station so NowPlaying has a title
                int music = -1;
                for (int i = 0; i < radio.Stations.Count; i++)
                    if (radio.Stations[i].kind == Radio.Kind.Music) { music = i; break; }
                if (music >= 0) radio.SetIndex(music, false);
                yield return null;
                string title = radio.NowPlaying != null ? radio.NowPlaying.title : "";
                Check("radio API reports the current track for the wheel", radio.NowPlaying != null && !string.IsNullOrEmpty(title),
                    "track=" + title);
            }
            else Check("radio API reports the current track for the wheel", false, "no radio");

            // GPS route, cleared on arrival
            if (radar != null)
            {
                Vector3 dest = Traffic.Node(CityBuilder.Blocks, CityBuilder.Blocks / 2);
                radar.SetWaypoint(dest);
                Check("GPS draws a route to a waypoint", radar.Waypoint.HasValue && radar.RoutePoints >= 3,
                    "points=" + radar.RoutePoints);
                // jump onto the pin: the next tick should clear it
                player.Teleport(dest + Vector3.up * 0.3f, Quaternion.identity);
                yield return null;
                radar.LateTickForTest();
                Check("GPS marker clears on arrival", !radar.Waypoint.HasValue && radar.ArrivalClears >= 1 && radar.RoutePoints == 0,
                    $"clears={radar.ArrivalClears} route={radar.RoutePoints}");
            }

            // pickups lie on the ground
            player.health = player.maxHealth * 0.4f;
            float reduced = player.health;
            int taken = WorldPickup.Taken;
            WorldPickup pack2 = WorldPickup.Spawn(WorldPickup.Kind.Health, player.transform.position + new Vector3(2.5f, 5f, 1f), 40);
            yield return null;
            Check("pickups lie on the ground, they do not hover", pack2 != null && pack2.OnGround && pack2.GroundClearance < 0.2f,
                pack2 == null ? "missing" : $"clearance={pack2.GroundClearance:F2} y={pack2.transform.position.y:F2}");
            player.Teleport(pack2.transform.position + Vector3.up * 0.3f, Quaternion.identity);
            yield return null;
            yield return null;
            Check("walking over a health pack picks it up", WorldPickup.Taken == taken + 1 && player.health >= Mathf.Min(player.maxHealth, reduced + 39f),
                $"taken={WorldPickup.Taken - taken} hp={player.health:F0} from {reduced:F0}");

            player.health = player.maxHealth;
            player.armour = 0f;
            WorldPickup vest = WorldPickup.Spawn(WorldPickup.Kind.Armour, player.transform.position + new Vector3(0f, 2f, 2.5f), 50);
            yield return null;
            Check("armour packs also rest on the ground", vest != null && vest.OnGround && vest.GroundClearance < 0.2f,
                vest == null ? "missing" : "clearance=" + vest.GroundClearance.ToString("F2"));
            vest.Collect(game);
            Check("an armour pack fills the armour bar", player.armour >= 49f, "armour=" + player.armour.ToString("F0"));

            // natural traffic AI
            Traffic roads = game.Roads;
            bool accelOk = false, turnOk = false, yawOk = true;
            if (roads != null)
            {
                roads.frozen = false;
                yield return new WaitForSeconds(1.2f);
                int samples = 0, smooth = 0, turning = 0;
                float maxYaw = 0f;
                for (int i = 0; i < 20; i++)
                {
                    yield return new WaitForSeconds(0.1f);
                    foreach (TrafficCar tc in roads.Cars)
                    {
                        if (tc == null) continue;
                        samples++;
                        // accel is capped around 3.2, braking around 8; a snap would jump tens of m/s²
                        if (Mathf.Abs(tc.LastAccel) <= 9.5f) smooth++;
                        if (tc.SlowingForTurn) turning++;
                        if (tc.YawRate > maxYaw) maxYaw = tc.YawRate;
                        if (tc.YawRate > 120f) yawOk = false;
                    }
                }
                accelOk = samples > 0 && smooth >= samples * 0.8f;
                turnOk = turning > 0;
                Check("traffic accelerates and brakes smoothly", accelOk, $"smooth={smooth}/{samples}");
                Check("traffic slows for turns", turnOk, "slowing samples=" + turning);
                Check("traffic does not snap its heading when changing lane or turning", yawOk && maxYaw < 120f, "max yaw rate=" + maxYaw.ToString("F0"));
                roads.frozen = true;
            }
            else
            {
                Check("traffic accelerates and brakes smoothly", false, "no traffic");
                Check("traffic slows for turns", false, "no traffic");
                Check("traffic does not snap its heading when changing lane or turning", false, "no traffic");
            }

            // deformation, engine death, explode after a big fall
            Car wreck = Car.Spawn(VehicleClass.Sedan, player.transform.position + new Vector3(8f, 0.3f, 8f), Quaternion.identity, 1);
            yield return new WaitForSeconds(0.4f);
            Vector3 dentAt = wreck.transform.position + wreck.transform.forward * 1.2f + Vector3.up * 0.6f;
            float dent0 = wreck.Deform != null ? wreck.Deform.Dent : -1f;
            if (wreck.Deform != null) wreck.Deform.DentAt(dentAt, 30f);
            Check("DMG-03 a hard hit bends the bodywork", wreck.Deform != null && wreck.Deform.Dent > dent0 && wreck.Deform.Impacts >= 1,
                wreck.Deform == null ? "no deform" : "dent=" + wreck.Deform.Dent.ToString("F2"));
            wreck.Damage(wreck.maxHealth * 0.9f);
            Check("DMG-07 the engine dies after heavy damage, before the car explodes", wreck.EngineDead && !wreck.Wrecked && wreck.health > 0f,
                $"dead={wreck.EngineDead} wrecked={wreck.Wrecked} hp={wreck.health:F0}");
            // engine death: no pull-away
            player.EnterCar(wreck);
            yield return null;
            GameInput.overrideMove = new Vector2(0f, 1f);
            GameInput.overrideEnabled = true;
            Vector3 p0 = wreck.transform.position;
            yield return new WaitForSeconds(0.8f);
            float moved = Vector3.Distance(new Vector3(wreck.transform.position.x, 0f, wreck.transform.position.z), new Vector3(p0.x, 0f, p0.z));
            Check("a dead engine will not pull the car away", wreck.EngineDead && moved < 2.5f, "moved=" + moved.ToString("F2"));
            GameInput.overrideMove = Vector2.zero;
            player.ExitCar();

            wreck.Repair();
            Check("repair restores the engine and the bodywork", !wreck.EngineDead && wreck.health == wreck.maxHealth
                && (wreck.Deform == null || wreck.Deform.Dent < 0.01f));

            // lift it high over an open street and drop it (a roof or awning at the spawn lot can catch the car)
            Vector3 dropAt = Traffic.Node(CityBuilder.Blocks / 2, CityBuilder.Blocks / 2);
            dropAt.y = 0.4f;
            wreck.CoastUntil = Time.time + 10f;
            wreck.transform.position = dropAt + Vector3.up * 18f;
            if (wreck.Body != null)
            {
                wreck.Body.position = wreck.transform.position;
                wreck.Body.linearVelocity = new Vector3(0f, -5f, 0f);
                wreck.Body.angularVelocity = Vector3.zero;
            }
            wreck.RecordHeight();
            yield return new WaitForFixedUpdate();
            wreck.RecordHeight();
            float dropWait = 0f;
            while (dropWait < 5f && !wreck.Exploded)
            {
                yield return new WaitForSeconds(0.1f);
                dropWait += 0.1f;
            }
            Check("DMG-07 a long fall blows the car up", wreck.Exploded && wreck.Wrecked, $"exploded={wreck.Exploded} wrecked={wreck.Wrecked} t={dropWait:F1}");
            Object.Destroy(wreck.gameObject);
            Object.Destroy(sedan.gameObject);
            yield return null;

            // trucks with trailers, and a tow truck hooking a wreck — on an open street so they can roll
            Vector3 lot = Traffic.Node(CityBuilder.Blocks / 2, CityBuilder.Blocks / 2 + 2);
            lot.y = 0.4f;
            Quaternion downStreet = Quaternion.LookRotation(Vector3.forward);
            Car truck = Car.Spawn(VehicleClass.BoxTruck, lot, downStreet, 0);
            yield return new WaitForSeconds(0.5f);
            Trailer trailer = Trailer.Attach(truck);
            yield return new WaitForSeconds(0.2f);
            Check("a truck can hitch a trailer", trailer != null && trailer.Lead == truck && trailer.Joint != null && !trailer.IsTow,
                trailer == null ? "missing" : "joint=" + (trailer.Joint != null));
            Vector3 truck0 = truck.transform.position, trail0 = trailer != null ? trailer.transform.position : Vector3.zero;
            // measure the trailer while the player drives the truck (a parked cab holds the handbrake)
            player.Teleport(truck.transform.position + truck.transform.right * 3f, truck.transform.rotation);
            yield return null;
            player.EnterCar(truck);
            float waitIn = 0f;
            while (player.Busy && waitIn < 4f) { yield return null; waitIn += Time.unscaledDeltaTime; }
            GameInput.overrideEnabled = true;
            GameInput.overrideHandbrake = false;
            GameInput.overrideMove = new Vector2(0f, 1f);
            truck.CoastUntil = Time.time + 15f;
            yield return new WaitForSeconds(2.2f);
            float truckMove = Radar.Horizontal(truck.transform.position, truck0);
            float trailMove = trailer != null ? Radar.Horizontal(trailer.transform.position, trail0) : 0f;
            Check("the trailer follows the truck", trailer != null && truckMove > 2f && trailMove > 1f
                && Radar.Horizontal(trailer.transform.position, Trailer.HitchWorld(truck)) < 6f,
                $"truck={truckMove:F1} trail={trailMove:F1}");
            GameInput.overrideMove = Vector2.zero;
            if (player.CurrentCar == truck) player.ExitCar();
            float waitOut = 0f;
            while (player.Busy && waitOut < 3f) { yield return null; waitOut += Time.unscaledDeltaTime; }

            Car tow = Car.Spawn(VehicleClass.TowTruck, lot + new Vector3(10f, 0f, 0f), Quaternion.identity, 0);
            Car hookTarget = Car.Spawn(VehicleClass.Compact, lot + new Vector3(10f, 0.3f, -8f), Quaternion.identity, 2);
            yield return new WaitForSeconds(0.5f);
            hookTarget.Damage(hookTarget.maxHealth); // wreck it
            Trailer hook = Trailer.HookWreck(tow, hookTarget);
            yield return new WaitForSeconds(0.2f);
            Check("a tow truck can hook a wreck", hook != null && hook.IsTow && hook.Hooked == hookTarget && hook.Joint != null,
                hook == null ? "missing" : $"tow={hook.IsTow} hooked={hook.Hooked != null}");
            Vector3 tow0 = tow.transform.position, hook0 = hookTarget.transform.position;
            player.Teleport(tow.transform.position + tow.transform.right * 3f, tow.transform.rotation);
            yield return null;
            player.EnterCar(tow);
            float waitTow = 0f;
            while (player.Busy && waitTow < 4f) { yield return null; waitTow += Time.unscaledDeltaTime; }
            GameInput.overrideEnabled = true;
            GameInput.overrideHandbrake = false;
            GameInput.overrideMove = new Vector2(0f, 1f);
            tow.CoastUntil = Time.time + 15f;
            hookTarget.CoastUntil = Time.time + 15f;
            yield return new WaitForSeconds(2.2f);
            Check("the hooked wreck is towed along", Radar.Horizontal(hookTarget.transform.position, hook0) > 1f
                && Radar.Horizontal(hookTarget.transform.position, tow.transform.position) < 8f,
                $"moved={Radar.Horizontal(hookTarget.transform.position, hook0):F1} gap={Radar.Horizontal(hookTarget.transform.position, tow.transform.position):F1}");
            GameInput.overrideMove = Vector2.zero;
            if (player.CurrentCar == tow) player.ExitCar();
            float waitTowOut = 0f;
            while (player.Busy && waitTowOut < 3f) { yield return null; waitTowOut += Time.unscaledDeltaTime; }
            Trailer.DetachFrom(truck);
            Trailer.DetachFrom(tow);
            Object.Destroy(truck.gameObject);
            Object.Destroy(tow.gameObject);
            Object.Destroy(hookTarget.gameObject);
            yield return null;

            // manual drive-by and drivers fleeing when aimed at
            player.Teleport(game.City.PlayerSpawn, Quaternion.identity);
            Car gunCar = Car.Spawn(VehicleClass.Sedan, player.transform.position + new Vector3(3f, 0.3f, 0f), Quaternion.LookRotation(Vector3.forward), 0);
            yield return new WaitForSeconds(0.4f);
            player.EnterCar(gunCar);
            game.Arms.Give(Weapons.Kind.Pistol, 20);
            game.Arms.Select(Weapons.Kind.Pistol);
            game.Arms.DriveByEnabled = true;
            int shots0 = game.Arms.DriveByShots;
            bool fired = game.Arms.Fire();
            Check("you can aim and fire any gun as a drive-by", fired && game.Arms.DriveByShots == shots0 + 1 && player.CurrentCar == gunCar,
                $"fired={fired} shots={game.Arms.DriveByShots - shots0} inCar={player.CurrentCar != null}");

            roads.frozen = false;
            yield return new WaitForSeconds(0.3f);
            // put a traffic car a short way ahead of the gun car: ScareAimedDrivers
            // ignores anything closer than 1.5 m, and a live MovePosition can drag a
            // car back off the aim line if traffic is left running
            TrafficCar victim = null;
            foreach (TrafficCar tc in roads.Cars)
            {
                if (tc == null) continue;
                float d = Vector3.Distance(tc.transform.position, player.transform.position);
                if (d >= 4f && d <= 80f) { victim = tc; break; }
            }
            if (victim == null && roads.Cars.Count > 0)
                victim = roads.Cars[0];
            Vector3 ahead = gunCar != null
                ? gunCar.transform.position + gunCar.transform.forward * 12f + Vector3.up * 0.2f
                : player.transform.position + Vector3.forward * 12f + Vector3.up * 0.4f;
            if (victim != null)
            {
                victim.transform.position = ahead;
                Rigidbody vb = victim.GetComponent<Rigidbody>();
                if (vb != null) vb.position = ahead;
            }
            roads.frozen = true;
            yield return null;
            bool fled = false;
            if (victim != null)
            {
                int before = TrafficCar.Fled;
                Vector3 originAim = (gunCar != null ? gunCar.transform.position : player.transform.position) + Vector3.up * 1.4f;
                Vector3 dir = (victim.transform.position + Vector3.up * 1.1f - originAim).normalized;
                int n = game.Arms.ScareAimedDrivers(originAim, dir, 200f);
                fled = n > 0 && victim.Fleeing && TrafficCar.Fled > before;
            }
            Check("aiming at a driver makes them flee", fled, victim == null ? "no traffic car" : $"fleeing={victim.Fleeing}");
            game.Arms.DriveByEnabled = false;
            player.ExitCar();
            if (gunCar != null) Object.Destroy(gunCar.gameObject);
            roads.frozen = true;
            game.Me.ClearWanted();
            game.Heat.DismissAll();
            player.health = player.maxHealth;
            player.Teleport(game.City.PlayerSpawn, Quaternion.identity);
            yield return null;

            yield return StartCoroutine(CrashCollisionChecks(game, player));
            yield return StartCoroutine(CrashRestChecks(game, player));
            yield return StartCoroutine(BrokenLampChecks(game));
            yield return StartCoroutine(HudShowcase(game, player, radar));
        }


        /// <summary>
        /// The gap (m) between the road and the lowest point of the worst-floating wheel, over the car's four spinning wheels
        /// (a wheel sunk into the road counts as its depth). Needs a settled car.
        /// </summary>
        static float WorstWheelGap(Car car, out int wheels, out string detail)
        {
            wheels = 0;
            detail = "";
            if (car == null || car.SpinWheels == null) { detail = "no car"; return 99f; }
            float worst = 0f;
            var sb = new System.Text.StringBuilder();
            foreach (Transform w in car.SpinWheels)
            {
                if (w == null) continue;
                wheels++;
                float low = w.position.y - 0.34f;
                bool any = false;
                Bounds b = default;
                foreach (Renderer r in w.GetComponentsInChildren<Renderer>(true))
                {
                    if (r is ParticleSystemRenderer) continue;
                    if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
                }
                if (any) low = b.min.y;
                float ground = float.NegativeInfinity;
                RaycastHit[] hits = Physics.RaycastAll(w.position + Vector3.up * 1.0f, Vector3.down, 3f, ~0, QueryTriggerInteraction.Ignore);
                foreach (RaycastHit h in hits)
                {
                    if (h.collider.GetComponentInParent<Car>() != null || h.normal.y < 0.35f) continue;
                    ground = Mathf.Max(ground, h.point.y);
                }
                if (float.IsNegativeInfinity(ground)) { worst = Mathf.Max(worst, 9f); sb.Append(w.name).Append("=no ground "); continue; }
                float gap = low - ground;
                worst = Mathf.Max(worst, Mathf.Abs(gap));
                sb.Append(w.name).Append('=').Append((gap * 100f).ToString("F1")).Append("cm ");
            }
            detail = sb.ToString().Trim();
            return worst;
        }

        /// <summary>True when car a's lowest point is up on car b's roof (or the other way round), i.e. they are stacked.</summary>
        static bool RestsOnRoof(Car a, Car b, out string why)
        {
            why = "";
            if (a == null || b == null) return false;
            return OnRoofOf(a, b, out why) || OnRoofOf(b, a, out why);
        }

        static bool OnRoofOf(Car top, Car under, out string why)
        {
            why = "";
            float low = float.MaxValue;
            Bounds tb = default, ub = default;
            bool gotT = false, gotU = false;
            foreach (Collider c in top.GetComponents<Collider>())
            {
                if (c.isTrigger) continue;
                low = Mathf.Min(low, c.bounds.min.y);
                if (!gotT) { tb = c.bounds; gotT = true; } else tb.Encapsulate(c.bounds);
            }
            var box = under.GetComponent<BoxCollider>();
            if (box != null) { ub = box.bounds; gotU = true; }
            if (!gotT || !gotU) return false;
            float roof = ub.max.y;
            bool overXz = tb.min.x < ub.max.x - 0.3f && tb.max.x > ub.min.x + 0.3f && tb.min.z < ub.max.z - 0.3f && tb.max.z > ub.min.z + 0.3f;
            bool onTop = low >= roof - 0.15f;
            if (overXz && onTop)
            {
                why = $"{top.name} lowest point y={low:F2} rests on {under.name} roof y={roof:F2}";
                return true;
            }
            return false;
        }

        /// <summary>Highest emission luminance of anything on a car's wheels: rotors, rims, reflectors (0 when none glow).</summary>
        static float HudWheelGlow(Car car, out string where)
        {
            where = "";
            float max = 0f;
            var hubs = new List<Vector3>();
            foreach (Transform w in car.SpinWheels) if (w != null) hubs.Add(w.position);
            foreach (Renderer r in car.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null || !r.enabled || r is ParticleSystemRenderer) continue;
                string n = r.name.ToLowerInvariant();
                bool atWheel = CarModel.IsBrakeHardware(n) || n.Contains("wheel");
                for (Transform t = r.transform; t != null && t != car.transform && !atWheel; t = t.parent)
                    foreach (Transform w in car.SpinWheels) if (t == w) { atWheel = true; break; }
                if (!atWheel)
                    foreach (Vector3 hub in hubs)
                        if (Vector3.Distance(r.bounds.center, hub) < 0.4f && r.bounds.size.magnitude < 1.2f) { atWheel = true; break; }
                if (!atWheel) continue;
                foreach (Material m in r.sharedMaterials)
                {
                    if (m == null || !m.HasProperty("_EmissionColor") || !m.IsKeywordEnabled("_EMISSION")) continue;
                    Color e = m.GetColor("_EmissionColor");
                    float lum = 0.2126f * e.r + 0.7152f * e.g + 0.0722f * e.b;
                    if (lum > max) { max = lum; where = r.name + ":" + m.name; }
                }
            }
            return max;
        }

        sealed class RestResult { public bool stacked, startOverlap; public float maxRise, nudge, contact; public string detail = ""; }

        /// <summary>
        /// One crash on the clear road: a 50 km/h ram into a moving car (overlapSpawn false) or a car put down half inside another
        /// (overlapSpawn true, the depenetration case). Tracks how high either car is thrown and whether they end up stacked.
        /// </summary>
        IEnumerator RestScene(Vector3 road, Vector3 ahead, Quaternion face, bool overlapSpawn, RestResult res)
        {
            Car a, b;
            if (overlapSpawn)
            {
                b = Car.Spawn(VehicleClass.Sedan, road + ahead * 6f, face, 2);
                a = Car.Spawn(VehicleClass.Sedan, road + ahead * 3.4f, face, 0);
            }
            else
            {
                b = Car.Spawn(VehicleClass.Sedan, road + ahead * 24f, face, 2);
                a = Car.Spawn(VehicleClass.Sedan, road, face, 0);
            }
            res.startOverlap = CarsInterpenetrate(a, b, 0.05f);
            res.nudge = a.SpawnNudge;
            foreach (Car c in new[] { a, b })
            {
                c.Locked = true; c.CoastUntil = Time.time + 20f;
            }
            if (!overlapSpawn)
            {
                yield return new WaitForSeconds(0.8f);
                a.Body.linearVelocity = ahead * 13.9f;
                b.Body.linearVelocity = ahead * 2.5f;
            }
            float t = 0f, rise = 0f;
            float restA = a.transform.position.y, restB = b.transform.position.y;
            while (t < 3.2f)
            {
                yield return new WaitForFixedUpdate();
                t += Time.fixedDeltaTime;
                // how far above its lowest point so far either car has been thrown (settling from the 0.4 m drop is not a rise)
                restA = Mathf.Min(restA, a.transform.position.y); restB = Mathf.Min(restB, b.transform.position.y);
                rise = Mathf.Max(rise, a.transform.position.y - restA, b.transform.position.y - restB);
            }
            yield return new WaitForSeconds(1.2f);
            res.stacked = RestsOnRoof(a, b, out string why);
            res.maxRise = rise;
            res.contact = b.PeakContactImpact;
            res.detail = (overlapSpawn ? "overlap spawn" : "50 km/h ram") + $": rise={rise:F2}m nudge={res.nudge:F1}m startOverlap={res.startOverlap} contact={b.PeakContactImpact:F1}m/s " + (res.stacked ? why : "ends on the road");
            Object.Destroy(a.gameObject);
            Object.Destroy(b.gameObject);
            yield return null;
        }

        /// <summary>
        /// Crash aftermath: a car is never thrown onto another car's roof (a flat ram or an overlapping spawn only pushes it along the
        /// road), and the brake rotors on every model stay dark. Each runs once with the old rules for a "before" and once now.
        /// </summary>
        IEnumerator CrashRestChecks(Game game, PlayerController player)
        {
            if (game.Roads != null) game.Roads.frozen = true;
            int gi = CityBuilder.Blocks / 2, gj = CityBuilder.Blocks / 2 + 2;
            Vector3 n0 = Traffic.Node(gi, gj), n1 = Traffic.Node(gi, gj + 1);
            Vector3 dir = n1 - n0; dir.y = 0f; dir.Normalize();
            Quaternion face = Quaternion.LookRotation(dir);
            Vector3 road = Vector3.Lerp(n0, n1, 0.2f);
            road.y = 0.4f;
            var oldRam = new RestResult(); var oldOverlap = new RestResult();
            var newRam = new RestResult(); var newOverlap = new RestResult();
            var oldSpawn = new RestResult();
            Car.LegacyCrashForTest = true; Car.LegacySpawnOverlapForTest = true;
            yield return RestScene(road, dir, face, false, oldRam);
            yield return RestScene(road, dir, face, true, oldOverlap);
            Car.LegacyCrashForTest = false;
            // the live bug: current crash rules, but a car still left where another sits (rise 0.49 m, one on the other's roof)
            yield return RestScene(road, dir, face, true, oldSpawn);
            Car.LegacySpawnOverlapForTest = false;
            yield return RestScene(road, dir, face, false, newRam);
            yield return RestScene(road, dir, face, true, newOverlap);
            bool oldBad = oldRam.stacked || oldOverlap.stacked || oldRam.maxRise > 0.6f || oldOverlap.maxRise > 0.6f;
            Check("CAR-STACK the old crash rules really threw a car up or onto its neighbour (so the check below would have caught it)",
                oldBad, oldRam.detail + " | " + oldOverlap.detail);
            Check("CAR-STACK the old spawn rule (a car put down inside another and left there) really stacked one on the other's roof (so the check below would have caught it)",
                oldSpawn.startOverlap && (oldSpawn.stacked || oldSpawn.maxRise > 0.6f), oldSpawn.detail);
            Check("CAR-STACK a car spawned where another already sits is moved to a clear spot (not inside it), by a body length or less",
                !newOverlap.startOverlap && newOverlap.nudge >= 0.5f && newOverlap.nudge <= 6f, newOverlap.detail);
            Check("CAR-STACK no car's lowest point rests on another car's roof after a ram or an overlapping spawn, and none is thrown up more than 0.6 m",
                !newRam.stacked && !newOverlap.stacked && newRam.maxRise <= 0.6f && newOverlap.maxRise <= 0.6f,
                newRam.detail + " | " + newOverlap.detail);

            // brake rotors: dark metal on every model (the old brake-lamp match made every wheel glow red)
            var glowing = new List<string>();
            int models = 0;
            float x = 0f;
            Vector3 bay = road + dir * 90f;
            foreach (VehicleSpec spec in Vehicles.All)
            {
                foreach (string model in spec.models)
                {
                    Car car = Car.Spawn(spec, bay + Vector3.right * x, Quaternion.identity, 0, model);
                    x += 8f;
                    models++;
                    float g = HudWheelGlow(car, out string where);
                    if (g > 0.02f) glowing.Add($"{model} {where}={g:F2}");
                    Tidy(car);
                }
            }
            yield return null;
            Check("CAR-ROTOR brake rotors and rims never glow on any model (wheel emission ~0)", models > 0 && glowing.Count == 0,
                $"models={models} " + string.Join(" | ", glowing));
            CarModel.ReproduceRotorGlowForTest = true;
            float oldGlow = 0f;
            foreach (string model in new[] { "Caravel", "Mariner", "Vortex" })
            {
                VehicleSpec spec = SpecWithModel(model);
                if (spec == null) continue;
                Car car = Car.Spawn(spec, bay + Vector3.right * x, Quaternion.identity, 0, model);
                x += 8f;
                oldGlow = Mathf.Max(oldGlow, HudWheelGlow(car, out _));
                Tidy(car);
            }
            CarModel.ReproduceRotorGlowForTest = false;
            yield return null;
            Check("CAR-ROTOR the old brake-lamp rule really made the discs glow (so the check above would have caught it)", oldGlow > 0.3f, $"glow={oldGlow:F2}");
        }

        /// <summary>How lit a lamp looks: its emission, or how bright its lens paint is (a red tail light is bright paint even with no emission).</summary>
        static float LampGlowNow(Car car, out string where)
        {
            where = "";
            float max = 0f;
            foreach (Renderer r in car.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null || !r.enabled) continue;
                foreach (Material m in r.sharedMaterials)
                {
                    if (m == null || !Car.IsLampPart(r, m)) continue;
                    float lum = 0f;
                    if (m.HasProperty("_EmissionColor") && m.IsKeywordEnabled("_EMISSION"))
                    {
                        Color e = m.GetColor("_EmissionColor");
                        lum = 0.2126f * e.r + 0.7152f * e.g + 0.0722f * e.b;
                    }
                    float paint = Mathf.Max(0f, m.color.maxColorComponent - 0.15f);
                    float v = Mathf.Max(lum, paint);
                    if (v > max) { max = v; where = r.name + ":" + m.name; }
                }
            }
            return max;
        }

        /// <summary>P2-1: after a crash the broken lamps are dark cracked lenses, never a red glow (any car, code-built or a model).</summary>
        IEnumerator BrokenLampChecks(Game game)
        {
            if (game.Roads != null) game.Roads.frozen = true;
            int gi = CityBuilder.Blocks / 2, gj = CityBuilder.Blocks / 2 + 2;
            Vector3 n0 = Traffic.Node(gi, gj), n1 = Traffic.Node(gi, gj + 1);
            Vector3 dir = n1 - n0; dir.y = 0f; dir.Normalize();
            Vector3 bay = Vector3.Lerp(n0, n1, 0.2f) + dir * 140f;
            bay.y = 0.4f;
            float worstOld = 0f, worstNew = 0f, intact = 0f;
            string whereOld = "", whereNew = "";
            int cars = 0;
            for (int pass = 0; pass < 2; pass++)
            {
                Car.LegacyLampsForTest = pass == 0;
                float x = 0f;
                var list = new List<(VehicleSpec spec, string model)> { (null, null) };
                foreach (VehicleSpec spec in Vehicles.All)
                    list.Add((spec, spec.models != null && spec.models.Length > 0 ? spec.models[0] : null));
                foreach (var entry in list)
                {
                    Vector3 at = bay + Vector3.right * x;
                    x += 7f;
                    Car car = entry.spec == null ? Car.Spawn(VehicleClass.Sedan, at, Quaternion.identity, 0)
                                                 : Car.Spawn(entry.spec, at, Quaternion.identity, 0, entry.model);
                    if (car == null) continue;
                    if (pass == 0) cars++;
                    intact = Mathf.Max(intact, LampGlowNow(car, out _));
                    car.BreakLightsForTest();
                    float g = LampGlowNow(car, out string where);
                    if (pass == 0 && g > worstOld) { worstOld = g; whereOld = (entry.model ?? entry.spec?.name ?? "code-built") + " " + where; }
                    if (pass == 1 && g > worstNew) { worstNew = g; whereNew = (entry.model ?? entry.spec?.name ?? "code-built") + " " + where; }
                    Tidy(car);
                }
                yield return null;
            }
            Car.LegacyLampsForTest = false;
            Check("CAR-LAMP the lamp check can see lamps: an intact car's lamps read as lit", intact > 0.3f, $"intact lamp glow={intact:F2} over {cars} cars");
            Check("CAR-LAMP the old broken-lamp rule left some lamps glowing red (so the check below would have caught it)", worstOld > 0.3f, $"worst={worstOld:F2} {whereOld}");
            Check("CAR-LAMP broken lamps are dark cracked lenses on every car: no emission and no bright red lens", worstNew <= 0.1f, $"worst={worstNew:F2} {whereNew} over {cars} cars");
        }

        static bool CarsInterpenetrate(Car a, Car b, float slop)
        {
            if (a == null || b == null) return true;
            var ca = a.GetComponent<BoxCollider>();
            var cb = b.GetComponent<BoxCollider>();
            if (ca == null || cb == null)
            {
                float gap = Radar.Horizontal(a.transform.position, b.transform.position);
                float need = 1.6f;
                if (a.Spec != null) need = Mathf.Max(need, a.Spec.size.z * 0.45f);
                if (b.Spec != null) need += b.Spec.size.z * 0.45f;
                return gap < need - slop;
            }
            return Physics.ComputePenetration(ca, a.transform.position, a.transform.rotation,
                cb, b.transform.position, b.transform.rotation, out _, out float dist) && dist > slop;
        }

        /// <summary>
        /// A 50 km/h ram into a parked car and a moving car must not ghost through either,
        /// both bodies have to change speed, and the target has to take damage.
        /// </summary>
        IEnumerator CrashCollisionChecks(Game game, PlayerController player)
        {
            const float ram = 13.9f; // ~50 km/h
            // mid-block, not on a junction or crosswalk: the earlier node spawn let the
            // attacker veer at the kerb and miss, so speeds changed but nothing dented
            if (game.Roads != null) game.Roads.frozen = true;
            int gi = CityBuilder.Blocks / 2, gj = CityBuilder.Blocks / 2 + 2;
            Vector3 n0 = Traffic.Node(gi, gj), n1 = Traffic.Node(gi, gj + 1);
            Vector3 ahead = n1 - n0; ahead.y = 0f; ahead.Normalize();
            Quaternion face = Quaternion.LookRotation(ahead);
            Vector3 road = Vector3.Lerp(n0, n1, 0.28f);
            road.y = 0.4f;
            Car attacker = Car.Spawn(VehicleClass.Sedan, road, face, 0);
            Car parked = Car.Spawn(VehicleClass.Compact, road + ahead * 16f, face, 1);
            yield return new WaitForSeconds(0.45f);
            player.Teleport(attacker.transform.position + attacker.transform.right * 3.2f, face);
            yield return null;
            player.EnterCar(attacker);
            float wait = 0f;
            while (player.Busy && wait < 4f) { yield return null; wait += Time.unscaledDeltaTime; }
            GameInput.overrideEnabled = true;
            GameInput.overrideHandbrake = false;
            // coast the ram: leaving the gas down lets the engine recover speed after impact
            GameInput.overrideMove = Vector2.zero;
            attacker.CoastUntil = Time.time + 10f;
            parked.CoastUntil = Time.time + 10f;
            if (attacker.Body != null)
            {
                attacker.transform.SetPositionAndRotation(road, face);
                attacker.Body.position = road;
                attacker.Body.rotation = face;
                attacker.Body.linearVelocity = ahead * ram;
                attacker.Body.angularVelocity = Vector3.zero;
            }
            if (parked.Body != null)
            {
                Vector3 ppos = road + ahead * 16f;
                parked.transform.SetPositionAndRotation(ppos, face);
                parked.Body.position = ppos;
                parked.Body.rotation = face;
                parked.Body.linearVelocity = Vector3.zero;
                parked.Body.angularVelocity = Vector3.zero;
            }
            // the cars were put down 0.4 m up: let them settle on the road before the "before" shot (they used to be
            // photographed in mid-air, which read as a car floating off the road) and check all four wheels touch it
            if (attacker.Body != null) { attacker.Body.linearVelocity = Vector3.zero; attacker.Body.angularVelocity = Vector3.zero; }
            yield return new WaitForSeconds(0.8f);
            {
                float gA = WorstWheelGap(attacker, out int wA, out string dA), gP = WorstWheelGap(parked, out int wP, out string dP);
                Check("CAR-GND all four wheels of both cars touch the road within 5 cm after settling (parked scene)",
                    wA >= 4 && wP >= 4 && gA <= 0.05f && gP <= 0.05f,
                    $"attacker wheels={wA} worst={gA * 100f:F1}cm {dA} | parked wheels={wP} worst={gP * 100f:F1}cm {dP}");
            }
            Vector3 aVel0 = ahead * ram;
            float parkedHp = parked.health;
            Camera cam = Camera.main;
            if (cam != null)
            {
                Vector3 mid = (attacker.transform.position + parked.transform.position) * 0.5f;
                var before = RenderView(cam, ClearEye(mid, mid + new Vector3(-9f, 3.4f, -7f)), mid + Vector3.up * 0.5f, 50f, 1600, 900);
                SaveShot(before, "crash_parked_before.png");
                Object.Destroy(before);
                RearCloseShot(cam, parked, "crash_parked_rear_before.png");
            }
            float t = 0f, tHit = -1f;
            float aMin = aVel0.magnitude, pMax = 0f;
            while (t < 2.5f)
            {
                bool closed = Radar.Horizontal(attacker.transform.position, parked.transform.position) <= 4.5f
                    || parked.LastCrashImpact >= 1f || attacker.LastCrashImpact >= 1f;
                if (!closed && attacker.Body != null)
                {
                    attacker.transform.rotation = face;
                    attacker.Body.rotation = face;
                    attacker.Body.linearVelocity = ahead * ram;
                    attacker.Body.angularVelocity = Vector3.zero;
                }
                yield return new WaitForSeconds(0.05f);
                t += 0.05f;
                float asNow = attacker.Body != null ? attacker.Body.linearVelocity.magnitude : 0f;
                float psNow = parked.Body != null ? parked.Body.linearVelocity.magnitude : 0f;
                aMin = Mathf.Min(aMin, asNow);
                pMax = Mathf.Max(pMax, psNow);
                if (closed && tHit < 0f) tHit = t;
                if (tHit >= 0f && t - tHit >= 0.2f)
                    break;
            }
            bool overlap = CarsInterpenetrate(attacker, parked, 0.35f);
            Check("DMG-02 ramming a parked car at 50 km/h does not pass through it", !overlap,
                overlap ? "ghosted through the parked car" : "separated");
            Check("DMG-02 a 50 km/h ram changes both cars' speed", aMin < aVel0.magnitude - 1.5f && pMax > 1.2f,
                $"attacker {aVel0.magnitude:F1}->{aMin:F1} parked {pMax:F1}");
            Check("DMG-03 a 50 km/h ram damages the parked car",
                (parked.Deform != null && parked.Deform.Dent > 0f) || parked.health < parkedHp - 0.5f || parked.LastCrashImpact > 4f,
                $"dent={(parked.Deform != null ? parked.Deform.Dent : 0f):F1} hp={parked.health:F0} impact={parked.LastCrashImpact:F1}");
            // the dent must stay a dent: no panel flung off or collapsed, every part still on the car
            float worstOff = parked.Deform != null ? parked.Deform.MaxOffset() : 0f;
            float farPart = 0f;
            foreach (Renderer r in parked.GetComponentsInChildren<Renderer>())
            {
                if (r is ParticleSystemRenderer || !r.enabled) continue;
                farPart = Mathf.Max(farPart, Vector3.Distance(r.bounds.center, parked.transform.position));
            }
            Check("DMG-03 a 50 km/h dent stays on the body (no part flung off or collapsed)",
                worstOff <= VehicleDeform.MaxCrumple + 0.01f && farPart < 4f,
                $"maxOffset={worstOff:F2}m farthestPart={farPart:F1}m");
            if (cam != null)
            {
                Vector3 mid = (attacker.transform.position + parked.transform.position) * 0.5f;
                var after = RenderView(cam, ClearEye(mid, mid + new Vector3(-9f, 3.4f, -7f)), mid + Vector3.up * 0.5f, 50f, 1600, 900);
                SaveShot(after, "crash_parked_after.png");
                Object.Destroy(after);
                RearCloseShot(cam, parked, "crash_parked_rear_after.png");
            }
            {
                yield return new WaitForSeconds(0.8f);
                bool onRoof = RestsOnRoof(attacker, parked, out string why1);
                Check("CAR-STACK after the parked ram no car's lowest point rests on another car's roof", !onRoof, onRoof ? why1 : "both on the road");
            }
            // the parked car has done its job: take it out of the way so the moving scene starts on a clear road
            if (parked != null) { Object.Destroy(parked.gameObject); parked = null; }

            Vector3 moveAt = road + ahead * 36f;
            Vector3 atkAt = road + ahead * 18f;
            Car moving = Car.Spawn(VehicleClass.Sedan, moveAt, face, 2);
            yield return new WaitForSeconds(0.35f);
            moving.CoastUntil = Time.time + 10f;
            attacker.CoastUntil = Time.time + 10f;
            if (attacker.Body != null)
            {
                attacker.transform.SetPositionAndRotation(atkAt, face);
                attacker.Body.position = atkAt;
                attacker.Body.rotation = face;
                attacker.Body.linearVelocity = ahead * ram;
                attacker.Body.angularVelocity = Vector3.zero;
            }
            if (moving.Body != null)
            {
                moving.transform.SetPositionAndRotation(moveAt, face);
                moving.Body.position = moveAt;
                moving.Body.rotation = face;
                moving.Body.linearVelocity = ahead * 2.5f; // moving, but closing speed ~11 m/s so DMG-03 can fire (threshold 8)
                moving.Body.angularVelocity = Vector3.zero;
            }
            if (attacker.Body != null) { attacker.Body.linearVelocity = Vector3.zero; attacker.Body.angularVelocity = Vector3.zero; }
            if (moving.Body != null) { moving.Body.linearVelocity = Vector3.zero; moving.Body.angularVelocity = Vector3.zero; }
            yield return new WaitForSeconds(0.8f);
            {
                float gA = WorstWheelGap(attacker, out int wA, out string dA), gM = WorstWheelGap(moving, out int wM, out string dM);
                Check("CAR-GND all four wheels of both cars touch the road within 5 cm after settling (moving scene)",
                    wA >= 4 && wM >= 4 && gA <= 0.05f && gM <= 0.05f,
                    $"attacker wheels={wA} worst={gA * 100f:F1}cm {dA} | moving wheels={wM} worst={gM * 100f:F1}cm {dM}");
            }
            Vector3 m0 = ahead * 2.5f;
            float mHp = moving.health;
            float aHp = attacker.health, aDent = attacker.Deform != null ? attacker.Deform.Dent : 0f;
            float mDent0 = moving.Deform != null ? moving.Deform.Dent : 0f;
            if (cam != null)
            {
                Vector3 mid = (attacker.transform.position + moving.transform.position) * 0.5f;
                var before = RenderView(cam, ClearEye(mid, mid + new Vector3(-9f, 3.4f, -7f)), mid + Vector3.up * 0.5f, 50f, 1600, 900);
                SaveShot(before, "crash_moving_before.png");
                Object.Destroy(before);
                RearCloseShot(cam, moving, "crash_moving_rear_before.png");
            }
            if (attacker.Body != null) attacker.Body.linearVelocity = ahead * ram;
            if (moving.Body != null) moving.Body.linearVelocity = m0;
            t = 0f;
            // hold both speeds until the cars touch, as the parked scene does: the cars shed speed between frames, and a
            // set-once push let the attacker arrive too slowly to be a ram at all (a bump, so no damage)
            while (t < 2.3f && moving.PeakContactImpact < 1f && Radar.Horizontal(attacker.transform.position, moving.transform.position) > 4.5f)
            {
                if (attacker.Body != null)
                {
                    attacker.transform.rotation = face; attacker.Body.rotation = face;
                    attacker.Body.linearVelocity = ahead * ram; attacker.Body.angularVelocity = Vector3.zero;
                }
                if (moving.Body != null) { moving.Body.linearVelocity = m0; moving.Body.angularVelocity = Vector3.zero; }
                yield return new WaitForSeconds(0.05f);
                t += 0.05f;
            }
            yield return new WaitForSeconds(0.3f);
            bool overlap2 = CarsInterpenetrate(attacker, moving, 0.35f);
            float mSpeed = moving.Body != null ? moving.Body.linearVelocity.magnitude : 0f;
            Check("DMG-02 ramming a moving car does not pass through it", !overlap2,
                overlap2 ? "ghosted through the moving car" : "separated");
            Check("DMG-02 a moving car is pushed when rammed",
                Mathf.Abs(mSpeed - m0.magnitude) > 0.8f || moving.LastCrashImpact > 4f || (moving.Deform != null && moving.Deform.Dent > 0f),
                $"dv={mSpeed - m0.magnitude:F1} impact={moving.LastCrashImpact:F1}");
            Check("DMG-03 a rammed moving car takes damage",
                moving.health < mHp - 0.5f || (moving.Deform != null && moving.Deform.Dent > 0f) || moving.LastCrashImpact > 4f,
                $"hp {mHp:F0}->{moving.health:F0} dent={(moving.Deform != null ? moving.Deform.Dent : 0f):F1}");
            Check("DMG-03 the moving ram was a real one: the cars closed at 8 m/s or more",
                moving.PeakContactImpact >= 8f,
                $"closing speed seen by the rammed car {moving.PeakContactImpact:F1} m/s");
            Check("DMG-03 in a moving-car ram both cars take damage and a dent (San Andreas: the rammer is hurt too)",
                moving.health < mHp - 0.5f && moving.Deform != null && moving.Deform.Dent > mDent0
                && attacker.health < aHp - 0.5f && attacker.Deform != null && attacker.Deform.Dent > aDent,
                $"rammed hp {mHp:F0}->{moving.health:F0} dent {mDent0:F1}->{(moving.Deform != null ? moving.Deform.Dent : 0f):F1} | attacker hp {aHp:F0}->{attacker.health:F0} dent {aDent:F1}->{(attacker.Deform != null ? attacker.Deform.Dent : 0f):F1}");
            yield return new WaitForSeconds(1.2f); // let the cars come to rest, then judge and photograph the end state
            {
                bool onRoof2 = RestsOnRoof(attacker, moving, out string why2);
                Check("CAR-STACK after the moving ram no car's lowest point rests on another car's roof", !onRoof2, onRoof2 ? why2 : "both on the road");
            }
            if (cam != null)
            {
                Vector3 mid = (attacker.transform.position + moving.transform.position) * 0.5f;
                var after = RenderView(cam, ClearEye(mid, mid + new Vector3(-9f, 3.4f, -7f)), mid + Vector3.up * 0.5f, 50f, 1600, 900);
                SaveShot(after, "crash_moving_after.png");
                Object.Destroy(after);
                RearCloseShot(cam, moving, "crash_moving_rear_after.png");
            }

            // a short clip of the parked ram, replayed from a similar setup
            yield return RecordCrashClip(player, game);

            GameInput.overrideMove = Vector2.zero;
            if (player.CurrentCar != null) player.ExitCar();
            wait = 0f;
            while (player.Busy && wait < 3f) { yield return null; wait += Time.unscaledDeltaTime; }
            if (attacker != null) Object.Destroy(attacker.gameObject);
            if (parked != null) Object.Destroy(parked.gameObject);
            if (moving != null) Object.Destroy(moving.gameObject);
            player.Teleport(game.City.PlayerSpawn, Quaternion.identity);
            yield return null;
        }

        static List<Renderer> s_leafRenderers;

        /// <summary>
        /// A shot's camera spot with a clear view: bushes and tree crowns have no collider, so a fixed offset can land
        /// inside one and fill the picture with leaves. Tries the wanted spot, then swings round the subject and rises,
        /// and takes the first spot whose lens and line of sight to the subject touch no foliage.
        /// </summary>
        /// <summary>
        /// A close three-quarter view of the struck car's rear from the side, framed the same way before and after a ram, so the
        /// crumpled bumper and boot read at a glance (the wide shot shows two cars touching and little else).
        /// </summary>
        static void RearCloseShot(Camera cam, Car struck, string file)
        {
            if (cam == null || struck == null) return;
            Transform t = struck.transform;
            // bumper-on, a little off to the side so a fold has shape: the earlier 4.6 m side-on
            // eye showed the flanks and two flush bumpers, and hid the crumple.
            Vector3 rear = t.position - t.forward * (struck.Size.z * 0.5f) + Vector3.up * 0.55f;
            Vector3 wanted = rear - t.forward * 3.0f + t.right * 1.15f + Vector3.up * 0.55f;
            Vector3 eye = ClearEye(rear, wanted);
            var rt = RenderView(cam, eye, rear, 34f, 1600, 900);
            SaveShot(rt, file);
            Object.Destroy(rt);
        }

        static Vector3 ClearEye(Vector3 subject, Vector3 wanted)
        {
            if (s_leafRenderers == null || s_leafRenderers.Count == 0 || s_leafRenderers.Exists(r => r == null))
            {
                s_leafRenderers = new List<Renderer>();
                foreach (Renderer r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
                    if (r != null && r.name == "Leaves") s_leafRenderers.Add(r);
            }
            if (s_leafRenderers.Count == 0) return wanted;
            Vector3 off = wanted - subject;
            Vector3 best = wanted; int bestHits = int.MaxValue;
            float[] turns = { 0f, 45f, -45f, 90f, -90f, 135f, -135f, 180f };
            float[] lifts = { 1f, 1.7f, 3f };
            foreach (float lift in lifts)
                foreach (float turn in turns)
                {
                    Vector3 flat = Quaternion.Euler(0f, turn, 0f) * new Vector3(off.x, 0f, off.z);
                    Vector3 eye = subject + flat + Vector3.up * (off.y * lift);
                    int hits = 0;
                    foreach (Renderer r in s_leafRenderers)
                    {
                        if (r == null) continue;
                        Bounds b = r.bounds;
                        if (b.SqrDistance(eye) < 1.5f * 1.5f) { hits += 100; continue; }
                        for (int k = 1; k <= 8; k++)
                            if (b.SqrDistance(Vector3.Lerp(eye, subject, k / 9f)) < 0.5f * 0.5f) { hits++; break; }
                    }
                    if (hits < bestHits) { bestHits = hits; best = eye; }
                    if (hits == 0) return eye;
                }
            return best;
        }

        static int WriteCrashFrame(string dir, int i, Camera cam, Vector3 eye, Vector3 look)
        {
            if (cam == null) return i;
            var tex = RenderView(cam, eye, look, 52f, 1280, 720);
            try { File.WriteAllBytes(Path.Combine(dir, "frame_" + i.ToString("D4") + ".jpg"), tex.EncodeToJPG(82)); }
            catch (System.Exception) { }
            Object.Destroy(tex);
            return i + 1;
        }

        static void PlaceCar(Car car, Vector3 pos, Quaternion rot, Vector3 vel)
        {
            if (car == null) return;
            car.transform.SetPositionAndRotation(pos, rot);
            if (car.Body == null) return;
            car.Body.position = pos;
            car.Body.rotation = rot;
            car.Body.linearVelocity = vel;
            car.Body.angularVelocity = Vector3.zero;
            car.CoastUntil = Time.time + 20f;
        }

        IEnumerator RecordCrashClip(PlayerController player, Game game)
        {
            // ~14 s at 15 fps: ram a parked car, ram a moving car, traffic on a day street, then a night drive with lamps
            string dir = Path.Combine(ShotFolder, "video", "crash");
            try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch (System.Exception) { }
            Directory.CreateDirectory(dir);

            float savedHour = game.Clock != null ? game.Clock.hour : 10f;
            bool savedClockFrozen = game.Clock != null && game.Clock.frozen;
            if (game.Clock != null) { game.Clock.SetHour(10f); game.Clock.frozen = true; }
            if (game.Roads != null) game.Roads.frozen = true;

            int gi = CityBuilder.Blocks / 2, gj = CityBuilder.Blocks / 2 + 3;
            Vector3 n0 = Traffic.Node(gi, gj), n1 = Traffic.Node(gi, gj + 1);
            Vector3 ahead = n1 - n0; ahead.y = 0f; ahead.Normalize();
            Quaternion face = Quaternion.LookRotation(ahead);
            Vector3 road = Vector3.Lerp(n0, n1, 0.28f);
            road.y = 0.4f;

            Car atk = Car.Spawn(VehicleClass.Muscle, road, face, 3);
            Car parked = Car.Spawn(VehicleClass.Sedan, road + ahead * 11f, face, 0);
            yield return new WaitForSeconds(0.35f);
            if (player.CurrentCar != atk)
            {
                if (player.CurrentCar != null) player.ExitCar();
                float w = 0f;
                while (player.Busy && w < 3f) { yield return null; w += Time.unscaledDeltaTime; }
                player.EnterCar(atk);
                w = 0f;
                while (player.Busy && w < 4f) { yield return null; w += Time.unscaledDeltaTime; }
            }
            GameInput.overrideEnabled = true;
            GameInput.overrideHandbrake = false;
            GameInput.overrideMove = new Vector2(0f, 1f);
            PlaceCar(atk, road, face, ahead * 13.9f);
            PlaceCar(parked, road + ahead * 11f, face, Vector3.zero);

            Time.captureFramerate = 15;
            Camera cam = Camera.main;
            int frame = 0;
            // 1) ram the parked car (~3.5 s)
            // one frame per physics step (0.02 s) is already slow motion; the camera is fixed beside the impact point
            Vector3 hit1 = road + ahead * 11f;
            Vector3 eye1 = ClearEye(hit1, hit1 - ahead * 6.5f + Vector3.up * 2.1f - face * Vector3.right * 4.2f);
            for (int i = 0; i < 70; i++)
            {
                yield return new WaitForFixedUpdate();
                if (atk == null) break;
                frame = WriteCrashFrame(dir, frame, cam, eye1, hit1 + ahead * 1.5f + Vector3.up * 0.6f);
            }
            float parkedDent = parked != null && parked.Deform != null ? parked.Deform.Dent : 0f;
            bool parkedOverlap = parked != null && CarsInterpenetrate(atk, parked, 0.35f);

            // 2) ram a moving car (~3.5 s)
            if (parked != null) Object.Destroy(parked.gameObject);
            Vector3 atk2 = road + ahead * 14f;
            Vector3 movAt = road + ahead * 24f;
            Car moving = Car.Spawn(VehicleClass.Sedan, movAt, face, 2);
            yield return new WaitForSeconds(0.2f);
            PlaceCar(atk, atk2, face, ahead * 13.9f);
            PlaceCar(moving, movAt, face, ahead * 2.5f);
            GameInput.overrideMove = new Vector2(0f, 1f);
            Vector3 hit2 = road + ahead * 25f;
            Vector3 eye2 = ClearEye(hit2, hit2 - ahead * 6.5f + Vector3.up * 2.1f - face * Vector3.right * 4.2f);
            for (int i = 0; i < 70; i++)
            {
                yield return new WaitForFixedUpdate();
                if (atk == null) break;
                frame = WriteCrashFrame(dir, frame, cam, eye2, hit2 + ahead * 1.5f + Vector3.up * 0.6f);
            }
            float movingDent = moving != null && moving.Deform != null ? moving.Deform.Dent : 0f;
            bool movingOverlap = moving != null && CarsInterpenetrate(atk, moving, 0.35f);
            if (moving != null) Object.Destroy(moving.gameObject);

            // 3) day traffic: leave a gap, no pile-up (~3 s)
            GameInput.overrideMove = Vector2.zero;
            if (player.CurrentCar != null) player.ExitCar();
            float waitOut = 0f;
            while (player.Busy && waitOut < 3f) { yield return null; waitOut += Time.unscaledDeltaTime; }
            if (atk != null) Object.Destroy(atk.gameObject);
            if (game.Roads != null) game.Roads.frozen = false;
            Vector3 street = Vector3.Lerp(n0, n1, 0.5f);
            street.y = 0.4f;
            // park a short line of traffic in-lane, 16 m apart, so the shot is not an empty road
            if (game.Roads != null)
            {
                var specs = new[] { VehicleClass.Sedan, VehicleClass.Compact, VehicleClass.Pickup, VehicleClass.Taxi };
                for (int c = 0; c < specs.Length; c++)
                {
                    Vector3 tp = street + ahead * (6f + c * 16f);
                    game.Roads.Cars.Add(TrafficCar.Create(game.Roads, Vehicles.Get(specs[c]), c, tp, 1, gi, gj + 1));
                }
            }
            player.Teleport(street - ahead * 6f + Vector3.up * 0.3f, face);
            if (game.Rig != null)
            {
                game.Rig.yaw = Quaternion.LookRotation(ahead).eulerAngles.y;
                game.Rig.pitch = 8f;
            }
            yield return new WaitForSeconds(0.4f);
            for (int i = 0; i < 30; i++)
            {
                yield return new WaitForFixedUpdate();
                Vector3 mid = street + ahead * 8f;
                Vector3 eye = mid - ahead * 10f + Vector3.up * 4.0f - Vector3.Cross(Vector3.up, ahead) * 5f;
                frame = WriteCrashFrame(dir, frame, cam, eye, mid + Vector3.up * 0.4f);
            }

            // 4) night drive with lamps on (~4.5 s)
            if (game.Clock != null) { game.Clock.SetHour(21.5f); game.Clock.frozen = true; }
            yield return new WaitForSeconds(0.25f);
            Car nightCar = Car.Spawn(VehicleClass.Sedan, street, face, 4);
            yield return new WaitForSeconds(0.3f);
            player.EnterCar(nightCar);
            waitOut = 0f;
            while (player.Busy && waitOut < 4f) { yield return null; waitOut += Time.unscaledDeltaTime; }
            GameInput.overrideMove = new Vector2(0f, 1f);
            PlaceCar(nightCar, street, face, ahead * 12f);
            for (int i = 0; i < 45; i++)
            {
                yield return new WaitForFixedUpdate();
                if (nightCar == null) break;
                Vector3 mid = nightCar.transform.position + nightCar.transform.forward * 4f;
                Vector3 eye = nightCar.transform.position - nightCar.transform.forward * 7.5f + Vector3.up * 2.4f + nightCar.transform.right * 2.2f;
                var tex = RenderView(cam, eye, mid + Vector3.up * 0.5f, 52f, 1280, 720);
                CompositeHud(tex);
                try { File.WriteAllBytes(Path.Combine(dir, "frame_" + frame.ToString("D4") + ".jpg"), tex.EncodeToJPG(82)); }
                catch (System.Exception) { }
                Object.Destroy(tex);
                frame++;
            }
            Time.captureFramerate = 0;
            GameInput.overrideMove = Vector2.zero;
            if (player.CurrentCar != null) player.ExitCar();
            waitOut = 0f;
            while (player.Busy && waitOut < 3f) { yield return null; waitOut += Time.unscaledDeltaTime; }
            if (nightCar != null) Object.Destroy(nightCar.gameObject);
            if (game.Clock != null) { game.Clock.SetHour(savedHour); game.Clock.frozen = savedClockFrozen; }
            if (game.Roads != null) game.Roads.frozen = true;

            Debug.Log($"SMOKE INFO: crash clip frames={frame} parkedDent={parkedDent:F1} movingDent={movingDent:F1} overlapP={parkedOverlap} overlapM={movingOverlap}");
        }

        /// <summary>Pictures of the HUD and vehicles in use, plus a short driving clip's frames, all with the OnGUI overlay.</summary>
        IEnumerator HudShowcase(Game game, PlayerController player, Radar radar)
        {
            Screen.SetResolution(1280, 720, false);
            yield return null;
            GameInput.overrideEnabled = true;
            GameInput.overrideMove = Vector2.zero;
            GameInput.overrideHandbrake = false;
            game.Me.ClearWanted();
            game.Heat.DismissAll();
            game.Heat.spawning = false;
            if (game.Roads != null) game.Roads.frozen = false;
            player.health = player.maxHealth;
            player.armour = 70f;
            game.Arms.Give(Weapons.Kind.Pistol, 40);
            game.Arms.Give(Weapons.Kind.Smg, 80);
            game.Arms.Give(Weapons.Kind.Shotgun, 16);

            Vector3 street = Traffic.Node(CityBuilder.Blocks / 2, CityBuilder.Blocks / 2 + 1);
            player.Teleport(street + new Vector3(-2.4f, 0.3f, 8f), Quaternion.Euler(0f, 180f, 0f));
            if (game.Rig != null) { game.Rig.yaw = 180f; game.Rig.pitch = 8f; }
            yield return new WaitForSeconds(0.6f);
            yield return SaveHudShot("radar_on_foot");

            if (radar != null)
                radar.SetWaypoint(Traffic.Node(CityBuilder.Blocks / 2, 0));
            yield return new WaitForSeconds(0.25f);
            yield return SaveHudShot("gps_route");

            game.Me.SetStars(3);
            yield return new WaitForSeconds(0.25f);
            yield return SaveHudShot("search_circle_3stars");
            game.Me.ClearWanted();

            if (game.Wheel != null)
            {
                game.Wheel.SetOpen(true, 2);
                yield return new WaitForSeconds(0.2f);
                yield return SaveHudShot("weapon_wheel");
                game.Wheel.SetOpen(false);
            }

            // a truck and trailer parked in view, then we get in a car so the radar tilts
            Vector3 lot = street + new Vector3(6f, 0.3f, -6f);
            Car truck = Car.Spawn(VehicleClass.BoxTruck, lot, Quaternion.Euler(0f, 200f, 0f), 0);
            yield return new WaitForSeconds(0.4f);
            Trailer.Attach(truck);
            if (game.Rig != null)
            {
                game.Rig.yaw = 140f;
                game.Rig.pitch = 6f;
            }
            yield return new WaitForSeconds(0.5f);
            yield return SaveHudShot("truck_trailer");

            Car ride = Car.Spawn(VehicleClass.Muscle, street + new Vector3(2.2f, 0.3f, 4f), Quaternion.Euler(0f, 180f, 0f), 1);
            yield return new WaitForSeconds(0.5f);
            player.EnterCar(ride);
            float wait = 0f;
            while (player.Busy && wait < 4f) { yield return null; wait += Time.unscaledDeltaTime; }
            yield return new WaitForSeconds(0.4f);
            if (game.Rig != null) { game.Rig.yaw = 180f; game.Rig.pitch = 8f; }
            yield return SaveHudShot("radar_driving");

            if (Radio.Instance != null)
            {
                Radio.Instance.SetWheelOpen(true);
                yield return new WaitForSeconds(0.2f);
                yield return SaveHudShot("radio_wheel");
                Radio.Instance.SetWheelOpen(false);
            }

            // dent a car in front of us and look at the bent panels
            Car dented = Car.Spawn(VehicleClass.Sedan, street + new Vector3(-1.5f, 0.3f, -6f), Quaternion.Euler(0f, 20f, 0f), 3);
            yield return new WaitForSeconds(0.4f);
            if (dented.Deform != null)
            {
                Vector3 nose = dented.transform.position + dented.transform.forward * 1.4f + Vector3.up * 0.55f;
                dented.Deform.DentAt(nose, 40f);
                dented.Deform.DentAt(nose + dented.transform.right * 0.4f, 32f);
                dented.Deform.DentAt(nose - dented.transform.right * 0.35f + Vector3.up * 0.2f, 28f);
            }
            player.ExitCar();
            wait = 0f;
            while (player.Busy && wait < 4f) { yield return null; wait += Time.unscaledDeltaTime; }
            player.Teleport(dented.transform.position - dented.transform.forward * 5.5f + dented.transform.right * 1.6f + Vector3.up * 0.3f,
                Quaternion.LookRotation(dented.transform.position - player.transform.position));
            if (game.Rig != null)
            {
                Vector3 to = dented.transform.position + Vector3.up * 0.6f - (player.transform.position + Vector3.up * 1.4f);
                game.Rig.yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                game.Rig.pitch = 8f;
            }
            yield return new WaitForSeconds(0.5f);
            yield return SaveHudShot("dented_car");

            // drive-by: back in the car, aiming past a traffic car
            player.EnterCar(ride);
            wait = 0f;
            while (player.Busy && wait < 4f) { yield return null; wait += Time.unscaledDeltaTime; }
            game.Arms.Select(Weapons.Kind.Pistol);
            game.Arms.DriveByEnabled = true;
            if (game.Rig != null) { game.Rig.yaw = 230f; game.Rig.pitch = 4f; }
            yield return new WaitForSeconds(0.35f);
            yield return SaveHudShot("drive_by");
            game.Arms.DriveByEnabled = false;

            // a 20–40 s drive through traffic with the tilted radar, a GPS line, and a crash that dents
            if (radar != null)
                radar.SetWaypoint(Traffic.Node(CityBuilder.Blocks / 2, 0));
            if (game.Rig != null) { game.Rig.yaw = ride.transform.eulerAngles.y; game.Rig.pitch = 8f; }
            GameInput.overrideMove = new Vector2(0f, 1f);
            yield return StartCoroutine(RecordDriveClip(ride, dented, 28f));
            GameInput.overrideMove = Vector2.zero;
            GameInput.overrideHandbrake = true;
            yield return new WaitForSeconds(0.4f);
            GameInput.overrideHandbrake = false;
            player.ExitCar();
            game.Heat.spawning = true;
            game.Me.ClearWanted();
            if (radar != null) radar.ClearWaypoint();
            player.Teleport(game.City.PlayerSpawn, Quaternion.identity);
            yield return null;
        }

        static Rect HudScale(Rect r, float sx, float sy)
        {
            return new Rect(r.x * sx, r.y * sy, r.width * sx, r.height * sy);
        }

        /// <summary>
        /// OnGUI (radar, bars, wheels) is not drawn by Camera.Render, so batchmode
        /// shots of the world would otherwise have a bare view. Paint those elements
        /// onto the same picture after the world is captured.
        /// </summary>
        static void CompositeHud(Texture2D dest)
        {
            if (dest == null) return;
            var rt = RenderTexture.GetTemporary(dest.width, dest.height, 0, RenderTextureFormat.ARGB32);
            Graphics.Blit(dest, rt);
            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rt;
            GL.PushMatrix();
            GL.LoadPixelMatrix(0, dest.width, dest.height, 0);

            Texture2D white = Texture2D.whiteTexture;
            float sx = dest.width / Mathf.Max(1f, Screen.width);
            float sy = dest.height / Mathf.Max(1f, Screen.height);

            Radar radar = Object.FindObjectOfType<Radar>();
            if (radar != null)
            {
                radar.LateTickForTest();
                if (radar.MapCamera != null)
                    radar.MapCamera.Render();
                Rect sr = radar.ScreenRect;
                if (sr.width > 1f && sr.height > 1f)
                {
                    Graphics.DrawTexture(HudScale(new Rect(sr.x - 4f, sr.y - 4f, sr.width + 8f, sr.height + 8f), sx, sy),
                        white, new Rect(0, 0, 1, 1), 0, 0, 0, 0, new Color(0f, 0f, 0f, 0.85f));
                    if (radar.MapTexture != null)
                        Graphics.DrawTexture(HudScale(sr, sx, sy), radar.MapTexture);
                    void Bar(Rect rect, float frac, Color fill, Color back)
                    {
                        Rect r = HudScale(rect, sx, sy);
                        Graphics.DrawTexture(r, white, new Rect(0, 0, 1, 1), 0, 0, 0, 0, back);
                        Graphics.DrawTexture(new Rect(r.x + 1f, r.y + 1f, (r.width - 2f) * Mathf.Clamp01(frac), r.height - 2f),
                            white, new Rect(0, 0, 1, 1), 0, 0, 0, 0, fill);
                    }
                    Bar(radar.HealthBarRect, radar.HealthFraction, new Color(0.18f, 0.72f, 0.28f), new Color(0.05f, 0.12f, 0.06f));
                    Bar(radar.ArmourBarRect, radar.ArmourFraction, new Color(0.25f, 0.55f, 0.95f), new Color(0.05f, 0.08f, 0.16f));
                    if (radar.VehicleFraction > 0f)
                    {
                        Rect v = new Rect(radar.HealthBarRect.x, radar.HealthBarRect.y - 12f, radar.HealthBarRect.width, 8f);
                        Bar(v, radar.VehicleFraction, new Color(0.85f, 0.85f, 0.7f), new Color(0.12f, 0.12f, 0.1f));
                    }
                }
            }

            if (WeaponWheel.Instance != null && WeaponWheel.Instance.Open)
            {
                float w = dest.width, h = dest.height;
                var c = new Vector2(w * 0.5f, h * 0.48f);
                float radius = Mathf.Min(w, h) * 0.22f;
                Graphics.DrawTexture(new Rect(c.x - radius - 30f, c.y - radius - 30f, radius * 2f + 60f, radius * 2f + 60f),
                    white, new Rect(0, 0, 1, 1), 0, 0, 0, 0, new Color(0f, 0f, 0f, 0.45f));
                for (int i = 0; i < 4; i++)
                {
                    float a = i * 90f * Mathf.Deg2Rad;
                    var p = c + new Vector2(Mathf.Sin(a), -Mathf.Cos(a)) * radius;
                    bool sel = i == WeaponWheel.Instance.Highlight;
                    Color col = sel ? new Color(1f, 0.82f, 0.2f, 0.95f) : new Color(0.12f, 0.14f, 0.12f, 0.9f);
                    Graphics.DrawTexture(new Rect(p.x - 58f, p.y - 28f, 116f, 56f), white, new Rect(0, 0, 1, 1), 0, 0, 0, 0, col);
                }
            }

            GL.PopMatrix();
            dest.ReadPixels(new Rect(0, 0, dest.width, dest.height), 0, 0);
            dest.Apply();
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
        }

        IEnumerator SaveHudShot(string name)
        {
            // Camera.Render to a texture — WaitForEndOfFrame hangs in this batchmode setup
            // and ReadPixels of the backbuffer came back solid grey.
            yield return null;
            Camera cam = Camera.main;
            if (cam == null)
            {
                Debug.Log("SMOKE INFO: no camera to shoot " + name);
                yield break;
            }
            var tex = RenderView(cam, cam.transform.position, cam.transform.position + cam.transform.forward, cam.fieldOfView, 1280, 720);
            CompositeHud(tex);
            try
            {
                Directory.CreateDirectory(ShotFolder);
                File.WriteAllBytes(Path.Combine(ShotFolder, name + ".png"), tex.EncodeToPNG());
                Debug.Log("SMOKE INFO: picture saved DevLog/shots/" + name + ".png " + tex.width + "x" + tex.height);
            }
            catch (System.Exception e)
            {
                Debug.Log("SMOKE INFO: could not save " + name + ": " + e.Message);
            }
            Object.Destroy(tex);
        }

        IEnumerator RecordDriveClip(Car car, Car target, float seconds)
        {
            string dir = Path.Combine(ShotFolder, "video");
            Directory.CreateDirectory(dir);
            // keep video/crash/ from the ram clip; only clear this folder's drive frames
            try
            {
                foreach (string f in Directory.GetFiles(dir, "frame_*.jpg"))
                    File.Delete(f);
            }
            catch (System.Exception) { }
            int fps = 15;
            Time.captureFramerate = fps;
            int frames = Mathf.RoundToInt(seconds * fps);
            int crashed = 0;
            float dentBefore = target != null && target.Deform != null ? target.Deform.Dent : 0f;
            for (int i = 0; i < frames; i++)
            {
                // halfway through, steer into the parked dented car so the clip shows a real crash
                if (car != null && target != null && i == frames / 2)
                {
                    Vector3 to = target.transform.position - car.transform.position;
                    to.y = 0f;
                    if (to.sqrMagnitude > 1f)
                        car.transform.rotation = Quaternion.LookRotation(to);
                    if (car.Body != null)
                        car.Body.linearVelocity = to.normalized * Mathf.Max(14f, car.Speed + 8f);
                    crashed++;
                }
                yield return new WaitForFixedUpdate();
                Camera cam = Camera.main;
                if (cam != null)
                {
                    var tex = RenderView(cam, cam.transform.position, cam.transform.position + cam.transform.forward, cam.fieldOfView, 1280, 720);
                    CompositeHud(tex);
                    try { File.WriteAllBytes(Path.Combine(dir, "frame_" + i.ToString("D4") + ".jpg"), tex.EncodeToJPG(82)); }
                    catch (System.Exception) { }
                    Object.Destroy(tex);
                }
            }
            Time.captureFramerate = 0;
            int got = 0;
            try { got = Directory.GetFiles(dir, "frame_*.jpg").Length; } catch (System.Exception) { }
            float dentAfter = target != null && target.Deform != null ? target.Deform.Dent : 0f;
            Debug.Log($"SMOKE INFO: drive clip frames={got} fps={fps} crashSteer={crashed} dent={dentBefore:F2}->{dentAfter:F2}");
        }
    }

    // test hook: LateUpdate is not easy to call, so expose a manual tick
    public partial class Radar
    {
        public void LateTickForTest()
        {
            LateUpdate();
        }
    }
}
