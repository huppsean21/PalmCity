using System.Collections;
using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// Smoke checks for the movement lane's traversal, stamina, camera, fall and melee work (TRV-02, 03, 05, 06, 07, 09,
    /// 10, 16 and MEL-02, 06, 10). Run them all with the "trav" smoke mode, or a few by name ("trav.vault,trav.fall").
    /// </summary>
    public partial class SmokeTest
    {
        static bool TravWants(string section) => s_travRequest == null || !s_travRequest.Contains("trav.") || s_travRequest.Contains("trav." + section);

        /// <summary>A test wall or ledge. Lit, textured concrete (brick when asked), tiled to its size, so a reel clip shows
        /// a believable wall instead of a white slab that the sun blows out. Physics are the plain cube's.</summary>
        static GameObject TravWall(Vector3 centre, float groundY, float height, float width, float thick, bool brick = false)
        {
            GameObject w = GameObject.CreatePrimitive(PrimitiveType.Cube);
            w.name = "Smoke Wall";
            w.transform.position = new Vector3(centre.x, groundY + height * 0.5f, centre.z);
            w.transform.localScale = new Vector3(width, height, thick);
            Renderer r = w.GetComponent<Renderer>();
            if (r != null)
            {
                r.sharedMaterial = brick
                    ? Prims.Mat(new Color(0.62f, 0.34f, 0.27f), Surface.FacadeBrick)
                    : Prims.Mat(new Color(0.56f, 0.55f, 0.52f), Surface.Concrete);
                var block = new MaterialPropertyBlock();
                // one texture repeat per ~2.5 m across and up, from the cube's larger two sizes on each face
                block.SetVector("_MainTex_ST", new Vector4(Mathf.Max(1f, Mathf.Max(width, thick) / 2.5f), Mathf.Max(1f, height / 2.5f), 0f, 0f));
                r.SetPropertyBlock(block);
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            }
            Physics.SyncTransforms();
            return w;
        }

        /// <summary>Gets the player out of a car after a walk-to-the-car test and waits until nothing is left over: the loops press
        /// "enter" every frame near the door, so the last press could land after the exit and send the player back in (trav6: the
        /// gait and arm checks that followed ran on a player gliding into the seat). Never leave a press pending.</summary>
        IEnumerator LeaveCar(PlayerController player)
        {
            GameInput.overrideEnterExitDown = false;
            GameInput.overrideMove = Vector2.zero;
            float tb = Time.time;
            while (player.Busy && Time.time - tb < 4f) yield return null;   // an enter still under way finishes first
            yield return new WaitForSeconds(0.4f);
            GameInput.overrideEnterExitDown = false;
            if (player.CurrentCar != null) player.ExitCar();
            yield return null;
            GameInput.overrideEnterExitDown = false;
            float t = Time.time;
            while (player.Busy && Time.time - t < 4f) yield return null;
            yield return new WaitForSeconds(0.3f);
        }

        sealed class SkirtResult { public bool entered; public float left, closest, seconds; }

        /// <summary>Walks from a start on the track toward a parked sedan with a shop front (brick wall, window, awning) square across
        /// the way, the stick held at the car all the time (the camera follows the car, as a player steering round would). Reports
        /// whether the player rounded the end and got in. Walls: centre offset and width in metres, car straight ahead.</summary>
        IEnumerator SkirtWalk(Game game, PlayerController player, float wallCx, float width, float carAhead, float limit, SkirtResult res)
        {
            ToTrack(game, player);
            player.RestoreBreath();
            yield return new WaitForSeconds(0.6f);
            Vector3 start = player.transform.position;
            float faceZ = start.z + 8f - 0.225f;
            GameObject shop = TravWall(start + new Vector3(wallCx, 0f, 8f), start.y, 3.4f, width, 0.45f, true);
            GameObject window = Prims.Box("Shop Window", null, new Vector3(start.x + wallCx - 0.5f, start.y + 1.5f, faceZ - 0.03f),
                new Vector3(9f, 1.9f, 0.05f), new Color(0.55f, 0.65f, 0.7f), false, Surface.Storefront, 4f, 1f);
            GameObject awning = Prims.Box("Shop Awning", null, new Vector3(start.x + wallCx - 0.5f, start.y + 2.75f, faceZ - 0.85f),
                new Vector3(11f, 0.1f, 1.7f), new Color(0.72f, 0.2f, 0.2f), false, Surface.Awning, 6f, 1f);
            Vector3 carAt = start + new Vector3(0f, 0f, carAhead); carAt.y = start.y;
            Car car = Car.Spawn(CarType.Sedan, carAt, Quaternion.identity, 0);
            yield return null;
            float t0 = Time.time; res.closest = 99f;
            while (Time.time - t0 < limit && player.CurrentCar == null)
            {
                Vector3 to = car.transform.position - player.transform.position; to.y = 0f;
                res.closest = Mathf.Min(res.closest, to.magnitude);
                player.lookYaw = Quaternion.LookRotation(to.sqrMagnitude > 0.01f ? to : Vector3.forward).eulerAngles.y;
                if (game.Rig != null) game.Rig.yaw = player.lookYaw;
                GameInput.overrideMove = new Vector2(0f, 1f);
                GameInput.overrideSprint = false;
                if (to.magnitude < player.enterCarDistance + 0.2f && !player.Busy) GameInput.overrideEnterExitDown = true;
                yield return null;
            }
            res.seconds = Time.time - t0;
            res.entered = player.CurrentCar == car;
            res.left = (player.transform.position - car.transform.position).magnitude;
            yield return StartCoroutine(LeaveCar(player));
            if (car != null) Destroy(car.gameObject);
            Destroy(shop); Destroy(window); Destroy(awning);
            TravReset();
        }

        void TravReset()
        {
            GameInput.overrideMove = Vector2.zero;
            GameInput.overrideSprint = false;
            GameInput.overrideHandbrake = false;
            GameInput.overrideAim = false;
        }

        IEnumerator TravelChecks(Game game, PlayerController player)
        {
            game.Heat.DismissAll();
            game.Me.ClearWanted();
            game.Arms.SetAmmo(null);
            bool wasCalm = game.Heat.calm;
            game.Heat.calm = true;
            Vector3 fwd = Vector3.forward;
            const float run = CharacterKit.RunClipSpeed;

            // ---- TRV-02: running into a wall or car stops the stride ----
            if (TravWants("bump"))
            {
                ToTrack(game, player);
                yield return new WaitForSeconds(0.7f);
                Vector3 p0 = player.transform.position;
                GameObject wall = TravWall(p0 + fwd * 9f, p0.y, 3f, 8f, 0.5f);
                float faceZ = p0.z + 8.75f;
                int bumps0 = player.Bumps;
                GameInput.overrideMove = new Vector2(0f, 1f);
                GameInput.overrideSprint = true;
                float tHit = -1f, speedAtHit = 0f, tStart = Time.time;
                while (Time.time - tStart < 5f)
                {
                    if (tHit < 0f && faceZ - player.transform.position.z < 0.5f) { tHit = Time.time; speedAtHit = player.GroundSpeed; }
                    if (tHit > 0f && Time.time - tHit >= 0.2f) break;
                    yield return null;
                }
                float shown = player.Body.Speed, gs = player.GroundSpeed;
                bool bumped = player.Bumps > bumps0;
                yield return new WaitForSeconds(0.6f);
                float shownLater = player.Body.Speed, legs = player.Body.LegSwing;
                Check("Move: running into a car or wall stops the stride (animation speed under 0.3 of run) within 0.2 s",
                    tHit > 0f && speedAtHit > 4.5f && shown < 0.3f * run && gs < 0.3f * run && bumped,
                    $"hit at {speedAtHit:F1} m/s, 0.2 s later legs read {shown:F2} m/s (limit {0.3f * run:F2}), ground {gs:F2}, bumped={bumped}");
                Check("Move: still pushing into the wall, the legs do not pump on the spot (animation speed stays under 0.3 of run)",
                    tHit > 0f && shownLater < 0.3f * run, $"0.8 s after the hit legs read {shownLater:F2} m/s, leg swing {legs:F0} deg");
                TravReset();
                Destroy(wall);
                yield return new WaitForSeconds(0.2f);
            }

            // ---- TRV-05: the camera has give on foot ----
            if (TravWants("cam") && game.Rig != null)
            {
                ToTrack(game, player);
                yield return new WaitForSeconds(1.2f);
                Vector3 camTarget = player.transform.position + Vector3.up * 1.6f;
                float still = Vector3.Distance(game.Rig.transform.position, camTarget);
                GameInput.overrideMove = new Vector2(0f, 1f);
                yield return new WaitForSeconds(1.6f);
                float v = player.GroundSpeed, lagSeconds = game.Rig.FollowLag / Mathf.Max(0.5f, v);
                // a 90 degree turn: the aim point swings round behind him instead of staying locked to the root
                GameInput.overrideMove = new Vector2(1f, 0f);
                float trail = 0f;
                for (float t = 0f; t < 0.8f; t += Time.deltaTime) { trail = Mathf.Max(trail, game.Rig.FollowLag); yield return null; }
                GameInput.overrideMove = Vector2.zero;
                float stopAt = Time.time, settle = -1f;
                while (Time.time - stopAt < 3f)
                {
                    if (player.GroundSpeed < 0.05f && game.Rig.FollowLag < 0.06f) { settle = Time.time - stopAt; break; }
                    yield return null;
                }
                Check("Cam: camera trails the player by 0.1-0.4 s on a 90 degree turn (not locked to the root)",
                    lagSeconds >= 0.1f && lagSeconds <= 0.4f && trail > 0.2f && settle > 0f && settle < 1.2f,
                    $"jogging {v:F1} m/s the aim point trails {game.Rig.FollowLag:F2} m = {lagSeconds:F2} s; peak trail through the turn {trail:F2} m; settled {settle:F2} s after the stop");
                Check("Cam: on foot the camera sits 5-6 m back",
                    still >= 4.9f && still <= 6.2f, $"{still:F2} m from the aim point at rest");
                TravReset();
            }

            // ---- TRV-03: out of breath he stops and pants ----
            if (TravWants("tired"))
            {
                ToTrack(game, player);
                yield return new WaitForSeconds(0.6f);
                player.RestoreBreath();
                player.SetBreath(0.04f);
                GameInput.overrideMove = new Vector2(0f, 1f);
                GameInput.overrideSprint = true;
                float tw = Time.time;
                while (!player.Tired && Time.time - tw < 4f) yield return null;
                bool began = player.Tired;
                float tiredAt = Time.time, maxHeld = 0f;
                // sprint and stick still held: he stands there
                for (float t = 0f; t < 1.0f; t += Time.deltaTime) { if (t > 0.6f) maxHeld = Mathf.Max(maxHeld, player.GroundSpeed); yield return null; }
                float poseHeld = player.Body.WindedPose;
                GameInput.overrideMove = Vector2.zero;
                GameInput.overrideSprint = false;
                while (player.Tired && Time.time - tiredAt < 6f) yield return null;
                float lasted = Time.time - tiredAt;
                yield return new WaitForSeconds(0.6f);
                float idleSpeed = player.Body.Speed, poseGone = player.Body.WindedPose;
                Check("Move: breath empty enters the winded pose for 3-4 s with the sprint input ignored, then returns to idle",
                    began && maxHeld < 0.6f && poseHeld > 0.9f && lasted >= 3.3f && lasted <= 4.1f && idleSpeed < 0.1f && poseGone < 0.05f,
                    $"began={began}, speed with the stick held {maxHeld:F2} m/s, pose {poseHeld:F2}, lasted {lasted:F2} s, then idle speed {idleSpeed:F2} pose {poseGone:F2}");

                // sprint is refused until breath is back over 30%
                ToTrack(game, player);
                yield return new WaitForSeconds(0.6f);
                player.SetBreath(0.02f);
                GameInput.overrideMove = new Vector2(0f, 1f);
                GameInput.overrideSprint = true;
                tw = Time.time;
                while (!player.Tired && Time.time - tw < 4f) yield return null;
                float t1 = Time.time;
                while (Time.time - t1 < PlayerController.TiredLocked + 0.03f) yield return null;
                bool refused = true; float fastest = 0f, breathThen = player.Breath;
                while (player.Breath < 0.28f && Time.time - t1 < 3f) { if (player.Sprinting) refused = false; fastest = Mathf.Max(fastest, player.GroundSpeed); yield return null; }
                bool windedStill = player.Winded;
                float t2 = Time.time; bool sprintsAgain = false; float top = 0f;
                while (Time.time - t2 < 1.8f) { if (player.Sprinting) sprintsAgain = true; top = Mathf.Max(top, player.GroundSpeed); yield return null; }
                Check("Move: sprint is refused until breath is over 30%",
                    refused && windedStill && fastest <= player.walkSpeed + 0.25f && sprintsAgain && top > 6.2f,
                    $"refused while empty={refused} (fastest {fastest:F1} m/s, breath {breathThen:F2}-0.28), sprints again after={sprintsAgain} ({top:F1} m/s)");
                TravReset();
                player.RestoreBreath();
            }

            // ---- TRV-06: a jump has a takeoff and a landing that costs health by height ----
            if (TravWants("jump"))
            {
                ToTrack(game, player);
                yield return new WaitForSeconds(0.8f);
                float g = player.transform.position.y;
                GameInput.overrideJumpDown = true;
                float pose = 0f, rise = 0f; bool grounded = true;
                for (float t = 0f; t < 0.06f; t += Time.deltaTime)
                {
                    yield return null;
                    pose = Mathf.Max(pose, player.Body.TakeoffPose);
                    rise = Mathf.Max(rise, player.transform.position.y - g);
                    grounded &= player.IsGrounded;
                }
                float leftAt = -1f, t0j = Time.time;
                while (Time.time - t0j < 0.8f && leftAt < 0f) { if (player.transform.position.y - g > 0.25f) leftAt = Time.time - t0j; yield return null; }
                Check("Jump: takeoff pose plays before the feet leave the ground",
                    pose > 0.5f && rise < 0.05f && grounded && leftAt > 0f, $"pose {pose:F2} while still on the ground (rose {rise * 100f:F1} cm), then left the ground after {leftAt:F2} s");
                yield return new WaitForSeconds(1.5f);

                // a 2 m drop hurts and plays the hard landing; a 0.5 m drop costs nothing
                ToTrack(game, player);
                yield return new WaitForSeconds(0.8f);
                g = player.transform.position.y;
                player.health = player.maxHealth;
                int land0 = player.Landings;
                player.Teleport(player.transform.position + Vector3.up * 2.0f, Quaternion.identity);
                float landPose = 0f;
                for (float t = 0f; t < 2f && player.Landings == land0; t += Time.deltaTime) yield return null;
                for (float t = 0f; t < 0.15f; t += Time.deltaTime) { landPose = Mathf.Max(landPose, player.Body.LandingPose); yield return null; }
                float cost = player.maxHealth - player.health;
                bool hard = player.LastLandingHard;
                float drop2 = player.LastDrop;
                yield return new WaitForSeconds(1f);
                ToTrack(game, player);
                yield return new WaitForSeconds(0.8f);
                player.health = player.maxHealth;
                int land1 = player.Landings;
                player.Teleport(player.transform.position + Vector3.up * 0.5f, Quaternion.identity);
                yield return new WaitForSeconds(1f);
                float cost05 = player.maxHealth - player.health;
                Check("Jump: a 2 m drop costs health and plays the hard-landing state, a 0.5 m drop costs none",
                    player.Landings == land0 + 1 && drop2 > 1.7f && drop2 < 2.2f && cost > 2f && cost < 12f && hard && landPose > 0.5f && cost05 < 0.01f && player.Landings == land1,
                    $"2 m drop: measured {drop2:F2} m, cost {cost:F1} hp, hard={hard}, landing pose {landPose:F2}; 0.5 m drop cost {cost05:F1} hp");
                player.health = player.maxHealth;
            }

            // ---- TRV-07: a long fall tumbles, a fatal one crumples ----
            if (TravWants("fall"))
            {
                ToTrack(game, player);
                yield return new WaitForSeconds(0.8f);
                float g = player.transform.position.y;
                player.health = player.maxHealth;
                int land0 = player.Landings;
                player.Teleport(player.transform.position + Vector3.up * 19f, Quaternion.identity);
                float peakRate = 0f; bool tumbled = false;
                float tf = Time.time;
                while (Time.time - tf < 4f && player.Landings == land0)
                {
                    peakRate = Mathf.Max(peakRate, player.Body.TrunkTurnRate);
                    tumbled |= player.Body.Tumbling;
                    yield return null;
                }
                float drop = player.LastDrop;
                // the body goes limp where it fell
                float tw = Time.time;
                while (!player.Wasted && Time.time - tw < 1.5f) yield return null;
                bool died = player.Wasted && player.Death != null && player.Death.Hips != null;
                float startY = died ? player.Death.Hips.position.y : 0f, maxUp = 0f, maxRiseSpeed = 0f, lastY = startY;
                for (float t = 0f; t < 0.6f && died; t += Time.deltaTime)
                {
                    yield return null;
                    float yy = player.Death.Hips.position.y;
                    maxUp = Mathf.Max(maxUp, yy - startY);
                    maxRiseSpeed = Mathf.Max(maxRiseSpeed, (yy - lastY) / Mathf.Max(0.001f, Time.deltaTime));
                    lastY = yy;
                }
                yield return new WaitForSeconds(2f);
                float lieY = died && player.Death != null && player.Death.Hips != null ? player.Death.Hips.position.y - g : 9f;
                Check("Fall: a 19 m fall plays the tumble state (angular speed over 90 degrees/s on the trunk), not a rigid pose",
                    tumbled && peakRate > 90f && drop > 17f, $"fell {drop:F1} m, tumbling={tumbled}, trunk turned at {peakRate:F0} deg/s at most");
                Check("Fall: fatal landing ends in the crumple then the lie, never a loose balloon within 0.5 s",
                    died && maxUp < 0.4f && maxRiseSpeed < 2.5f && lieY < 0.7f, $"died={died}, hips rose {maxUp:F2} m (fastest up {maxRiseSpeed:F1} m/s) in the first 0.6 s, lying {lieY:F2} m above the ground");
                if (player.Wasted) player.Revive();
                ToTrack(game, player);
                yield return new WaitForSeconds(0.5f);
                player.health = player.maxHealth;
                game.Me.ClearWanted();
            }

            // ---- TRV-09 / TRV-10: vault and climb ----
            if (TravWants("vault"))
            {
                ToTrack(game, player);
                yield return new WaitForSeconds(0.8f);
                Vector3 p0 = player.transform.position;
                GameObject wall = TravWall(p0 + fwd * 9f, p0.y, 1.2f, 8f, 0.4f);
                float faceZ = p0.z + 8.8f, farZ = p0.z + 9.2f;
                GameInput.overrideMove = new Vector2(0f, 1f);
                GameInput.overrideSprint = true;
                Traverse tv = player.Traverse;
                int v0 = tv.Vaults;
                float tw = Time.time; bool started = false;
                while (Time.time - tw < 5f)
                {
                    if (!started && tv.Active) started = true;
                    if (started && !tv.Active) break;
                    yield return null;
                }
                float tookSeconds = tv.LastSeconds, farSide = player.transform.position.z - farZ, speedOut = player.GroundSpeed, gap = tv.HangGap;
                yield return new WaitForSeconds(0.4f);
                float keepsRunning = player.GroundSpeed;
                Check("Vault: sprinting at a 1.2 m wall ends on the far side within 1.2 s with speed over 3 m/s",
                    tv.Vaults == v0 + 1 && tookSeconds >= 0.8f && tookSeconds <= 1.2f && farSide > 0f && speedOut > 3f && keepsRunning > 3f,
                    $"vaults={tv.Vaults - v0}, took {tookSeconds:F2} s (0.8-1.2), {farSide:F2} m past the far face, left at {speedOut:F1} m/s, 0.4 s later {keepsRunning:F1} m/s");
                Check("Vault: hands are within 10 cm of the lip during the hang", started && gap <= 0.10f, $"worst hand-to-lip gap {gap * 100f:F1} cm");
                TravReset();
                Destroy(wall);
                yield return new WaitForSeconds(0.3f);

                // a 2.2 m wall: refused, he just stands there (the jump is only a hop)
                ToTrack(game, player);
                yield return new WaitForSeconds(0.8f);
                p0 = player.transform.position;
                wall = TravWall(p0 + fwd * 9f, p0.y, 2.2f, 8f, 0.4f);
                faceZ = p0.z + 8.8f;
                int ref0 = tv.Refusals, vv = tv.Vaults, cc = tv.Climbs;
                GameInput.overrideMove = new Vector2(0f, 1f);
                GameInput.overrideSprint = true;
                float tr = Time.time; bool pressed = false; bool everActive = false;
                while (Time.time - tr < 4f)
                {
                    everActive |= tv.Active;
                    if (faceZ - player.transform.position.z < 1.4f && !pressed) { pressed = true; GameInput.overrideJumpDown = true; }
                    if (pressed && Time.time - tr > 3f) break;
                    yield return null;
                }
                float endY = player.transform.position.y - p0.y, short_ = faceZ - player.transform.position.z;
                Check("Vault: a 2.2 m wall is refused (no jump spam)",
                    !everActive && tv.Vaults == vv && tv.Climbs == cc && tv.Refusals > ref0 && endY < 0.3f && short_ > 0f && short_ < 1f,
                    $"started a move={everActive}, refusals {tv.Refusals - ref0}, stands {short_:F2} m short of the face, {endY:F2} m up");
                TravReset();
                Destroy(wall);
                yield return new WaitForSeconds(0.3f);
            }

            if (TravWants("climb"))
            {
                ToTrack(game, player);
                yield return new WaitForSeconds(0.8f);
                Vector3 p0 = player.transform.position;
                GameObject ledge = TravWall(p0 + fwd * 9f, p0.y, 2.0f, 8f, 3f);
                float faceZ = p0.z + 7.5f, backZ = p0.z + 10.5f;
                Traverse tv = player.Traverse;
                int c0 = tv.Climbs;
                GameInput.overrideMove = new Vector2(0f, 1f);
                float tw = Time.time; bool pressed = false, started = false;
                while (Time.time - tw < 4f)
                {
                    if (!pressed && faceZ - player.transform.position.z < 1.0f) { pressed = true; GameInput.overrideJumpDown = true; }
                    if (tv.Active) started = true;
                    if (started && !tv.Active) break;
                    yield return null;
                }
                GameInput.overrideMove = Vector2.zero;
                float secs = tv.LastSeconds;
                Vector3 pe = player.transform.position;
                bool onTop = Mathf.Abs(pe.y - (p0.y + 2f)) < 0.2f && pe.z > faceZ && pe.z < backZ;
                Check("Climb: a 2 m ledge is mounted in 1.5-2.5 s, feet end on top",
                    tv.Climbs == c0 + 1 && secs >= 1.5f && secs <= 2.5f && onTop, $"climbs={tv.Climbs - c0}, took {secs:F2} s, feet {pe.y - p0.y:F2} m up (ledge 2.00), {pe.z - faceZ:F2} m onto it");
                yield return new WaitForSeconds(0.5f);
                TravReset();
                Destroy(ledge);
            }

            // ---- MEL-06: dodge ----
            if (TravWants("dodge"))
            {
                ToTrack(game, player);
                yield return new WaitForSeconds(0.8f);
                Melee fists = player.Fists;
                player.health = player.maxHealth;
                Vector3 s0 = player.transform.position;
                int d0 = fists.Dodges;
                GameInput.overrideDodgeDown = true;
                yield return null; yield return null;
                float tStart = Time.time - 2f * Time.deltaTime;
                yield return new WaitForSeconds(0.08f);
                float hp = player.health;
                Melee.HurtPlayer(player, 10f);
                float dodgedHurt = hp - player.health;
                bool started = fists.Dodges == d0 + 1;
                // too soon again: refused by the cooldown
                yield return new WaitForSeconds(0.25f);
                GameInput.overrideDodgeDown = true;
                yield return null;
                bool coolRefused = fists.Dodges == d0 + 1;
                float moved = Vector3.Distance(player.transform.position, s0);
                // 0.5 s after the dodge began: a punch lands
                while (Time.time - tStart < 0.52f) yield return null;
                hp = player.health;
                Melee.HurtPlayer(player, 10f);
                float lateHurt = hp - player.health;
                // after the cooldown a second dodge works
                while (Time.time - tStart < 0.7f) yield return null;
                GameInput.overrideDodgeDown = true;
                yield return null; yield return null;
                bool again = fists.Dodges == d0 + 2;
                Check("Melee: dodge input avoids a punch thrown at the dodge start, and not one thrown 0.5 s later",
                    started && Mathf.Abs(dodgedHurt) < 0.01f && Mathf.Abs(lateHurt - 10f) < 0.01f && moved > 0.9f && coolRefused && again,
                    $"dodge started={started}, punch at the start did {dodgedHurt:F1}, at 0.5 s did {lateHurt:F1}, sidestepped {moved:F2} m, cooldown refused a second dodge at 0.35 s={coolRefused}, allowed after 0.6 s={again}");
                yield return new WaitForSeconds(0.6f);
                player.health = player.maxHealth;
            }

            // ---- MEL-02 / MEL-10: chamber and bystanders ----
            if (TravWants("punch"))
            {
                Pedestrians people = game.People;
                ToTrack(game, player);
                int oldTarget = people.target;
                people.target = 22;
                people.frozen = false;
                float wait = Time.time;
                while (people.All.Count < 6 && Time.time - wait < 12f) yield return null;
                yield return new WaitForSeconds(0.5f);
                people.frozen = true;
                var picked = new System.Collections.Generic.List<Pedestrian>();
                foreach (Pedestrian p in people.All) if (p != null && !p.Dead && picked.Count < 3) picked.Add(p);
                Check("fight: people to fight", picked.Count == 3, "count=" + picked.Count);
                if (picked.Count == 3)
                {
                    foreach (Pedestrian p in picked) { p.FullDetail = true; p.mood = Pedestrian.Mood.Nervous; }
                    Melee fists = player.Fists;
                    yield return null;
                    Vector3 me0 = player.transform.position;
                    Pedestrian a = picked[0], b = picked[1], c = picked[2];
                    Place(a, me0 + fwd * 1.15f, me0);
                    Place(b, me0 + Vector3.right * 9f, me0);
                    Place(c, me0 - Vector3.right * 12f, me0);
                    yield return new WaitForSeconds(0.5f);
                    bool calmBefore = b.state == Pedestrian.State.Walk && c.state == Pedestrian.State.Walk;
                    bool specsOk = true; string specNote = "";
                    foreach (Melee.Move m in new[] { Melee.Move.Jab, Melee.Move.Cross, Melee.Move.Hook })
                    {
                        Melee.Spec sp = Melee.Specs[(int)m];
                        specsOk &= sp.hitAt - sp.windUp >= 0.04f;
                        specNote += $" {m} {sp.windUp:F2}/{sp.hitAt:F2}";
                    }
                    Melee.Spec jabS = Melee.Specs[(int)Melee.Move.Jab], hookS = Melee.Specs[(int)Melee.Move.Hook];
                    specsOk &= jabS.windUp >= 0.08f && jabS.windUp <= 0.15f && hookS.windUp >= 0.18f && hookS.windUp <= 0.3f && hookS.windUp > jabS.windUp;

                    // a real jab: the fist is drawn back, nothing lands during the wind-up, then it connects
                    float h0 = a.health;
                    bool began = fists.Attack();
                    float t0 = Time.time, chamber = 0f, hurtDuring = 0f;
                    while (Time.time - t0 < jabS.windUp * 0.85f) { chamber = Mathf.Max(chamber, player.Body.ChamberPose); hurtDuring = h0 - a.health; yield return null; }
                    float landedBy = -1f;
                    while (Time.time - t0 < 0.6f) { if (landedBy < 0f && a.health < h0 - 0.1f) landedBy = Time.time - t0; yield return null; }
                    Check("Melee: jab, cross and hook each have a wind-up phase before the hit frame (jab 0.08-0.15 s, hook 0.18-0.3 s)",
                        specsOk && began && chamber > 0.25f && hurtDuring < 0.01f && landedBy >= jabS.windUp && landedBy < 0.45f,
                        $"wind-up/hit frame:{specNote}; real jab: chamber pose {chamber:F2}, harm during the wind-up {hurtDuring:F1}, landed at {landedBy:F2} s");
                    // bystanders react: nobody stands frozen while a fight goes on
                    float tr = Time.time; bool changed = false;
                    while (Time.time - tr < 1.0f) { if (b.state != Pedestrian.State.Walk || c.state != Pedestrian.State.Walk) { changed = true; break; } yield return null; }
                    float dB = Vector3.Distance(b.transform.position, player.transform.position);
                    Check("Melee: pedestrians within 15 m of a fight change state within 1 s",
                        calmBefore && changed && b.state != Pedestrian.State.Walk, $"before calm={calmBefore}; bystander {dB:F1} m away is now {b.state}, the far one {c.state}");
                    yield return new WaitForSeconds(1.2f);
                }
                people.frozen = false;
                people.target = oldTarget;
            }

            // ---- TRV-14: a dive from height into water ----
            if (TravWants("dive"))
            {
                ToTrack(game, player);
                yield return new WaitForSeconds(0.6f);
                player.health = player.maxHealth;
                float farX = CityBuilder.CitySize * 0.5f + CityBuilder.BeachWidth + 30f;
                Vector3 pier = new Vector3(farX, 0f, 0f);
                float? sf = Water.Surface(pier);
                if (sf.HasValue)
                {
                    pier.y = sf.Value + 6f;
                    int land0 = player.Landings;
                    player.Teleport(pier, Quaternion.identity);
                    float dive = 0f, pitchSeen = 0f; bool swam = false;
                    float td = Time.time;
                    while (Time.time - td < 3f)
                    {
                        dive = Mathf.Max(dive, player.Body.DivePose);
                        if (player.Body.DivePose > 0.5f) pitchSeen = Mathf.Max(pitchSeen, Vector3.Angle(player.Body.transform.up, Vector3.up));
                        swam |= player.Swim.Swimming;
                        yield return null;
                    }
                    Check("Dive: jumping from a 6 m pier into water costs no health and plays the dive pose",
                        dive > 0.8f && pitchSeen > 40f && swam && player.health >= player.maxHealth - 0.01f && player.Landings == land0,
                        $"dive pose {dive:F2}, body tipped {pitchSeen:F0} deg, swimming after={swam}, health {player.health:F0}, ground landings {player.Landings - land0}");
                    player.Swim.Reset();
                }
                else Check("Dive: jumping from a 6 m pier into water costs no health and plays the dive pose", false, "no water at the test spot");
                ToTrack(game, player);
                yield return new WaitForSeconds(0.5f);
                player.health = player.maxHealth;
            }

            // ---- TRV-15: a slim tree is not cover ----
            if (TravWants("thintree"))
            {
                ToTrack(game, player);
                yield return new WaitForSeconds(0.5f);
                Vector3 tp = player.transform.position;
                player.lookYaw = 0f;
                GameObject tree = Foliage.CreateTree(null, tp + new Vector3(0f, 0f, 0.95f), new System.Random(7), 0.9f);   // a street palm: trunk about 0.5 m
                Physics.SyncTransforms();
                yield return null;
                float width = 9f;
                foreach (Collider col in tree.GetComponentsInChildren<Collider>()) width = Mathf.Min(width, Mathf.Min(col.bounds.size.x, col.bounds.size.z));
                bool took = player.Cover.TryTake();
                if (took) player.Cover.Leave();
                // the same spot behind a real wall still works
                GameObject wall = TravWall(tp + new Vector3(0f, 0f, 1.2f), tp.y, 1.1f, 3f, 0.4f);
                Destroy(tree);
                yield return null;
                Physics.SyncTransforms();
                bool wallTook = player.Cover.TryTake();
                if (wallTook) player.Cover.Leave();
                Destroy(wall);
                Check("Cover: a tree under 0.6 m wide is not valid cover",
                    width < Cover.MinTreeWidth && !took && wallTook, $"trunk {width:F2} m wide: took cover={took}; a low wall at the same spot: took cover={wallTook}");
                yield return new WaitForSeconds(0.3f);
            }

            // ---- TRV-16: no one idle under the sea ----
            if (TravWants("swim"))
            {
                Pedestrians people = game.People;
                ToTrack(game, player);
                yield return new WaitForSeconds(0.5f);
                int oldTarget = people.target;
                people.target = 22;
                people.frozen = false;
                float wait = Time.time;
                while (people.All.Count < 3 && Time.time - wait < 12f) yield return null;
                people.frozen = true;
                Pedestrian victim = null;
                foreach (Pedestrian p in people.All) if (p != null && !p.Dead) { victim = p; break; }
                if (victim != null)
                {
                    float far = CityBuilder.CitySize * 0.5f + CityBuilder.BeachWidth + 30f;
                    Vector3 at = new Vector3(far, 0f, 0f);
                    float? surf = Water.Surface(at);
                    at.y = (surf ?? Water.SeaLevel) - 1.2f;
                    victim.transform.position = at;
                    int sweeps0 = people.WaterSweeps;
                    bool inWater = Water.IsInWater(at + Vector3.up * 0.3f);
                    yield return new WaitForSeconds(1.5f);
                    Check("Swim: no pedestrian is idle below the surface", inWater && people.UnderWater() == 0 && people.WaterSweeps > sweeps0,
                        $"put someone 1.2 m under (in water={inWater}); swept={people.WaterSweeps - sweeps0}, under water now={people.UnderWater()}");
                }
                else Check("Swim: no pedestrian is idle below the surface", false, "no pedestrian to test with");
                people.frozen = false;
                people.target = oldTarget;
                ToTrack(game, player);
            }

            // ---- N2: pressed against a wall, the arms stay by the sides (pt2: "arms out like a T-pose" on a wall at dusk) ----
            if (TravWants("wallarms"))
            {
                ToTrack(game, player);
                player.RestoreBreath();
                yield return new WaitForSeconds(0.4f);
                Animator an = player.Body != null ? player.Body.Anim : null;
                Vector3 p0 = player.transform.position;
                Vector3 wfwd = player.transform.forward; wfwd.y = 0f; wfwd.Normalize();
                GameObject wall = TravWall(p0 + wfwd * 6f, p0.y, 3f, 40f, 0.5f, true);
                yield return null;
                GameInput.overrideMove = new Vector2(0f, 1f);
                GameInput.overrideSprint = false;
                yield return new WaitForSeconds(3.0f);   // walk up and press into it
                float abMax = -99f, abRaw = -99f; int frames = 0, airborne = 0; float against = (wall.transform.position - player.transform.position).magnitude;
                for (int pass = 0; pass < 2; pass++)
                {
                    ArmSwing.LimitAbduction = pass == 0;
                    yield return new WaitForSeconds(0.4f);
                    float t0 = Time.time;
                    while (Time.time - t0 < 1.5f)
                    {
                        yield return null;
                        if (an == null) break;
                        Vector3 f = Flat(player.transform.forward).normalized;
                        if (pass == 0) { frames++; if (!an.GetBool(CharacterKit.GroundedId)) airborne++; }
                        foreach (bool left in new[] { true, false })
                        {
                            Transform u = an.GetBoneTransform(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
                            Transform l = an.GetBoneTransform(left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
                            float ab = ArmSwing.Abduction(u.position, l.position, Vector3.Cross(Vector3.up, f) * (left ? -1f : 1f));
                            if (pass == 0) abMax = Mathf.Max(abMax, ab); else abRaw = Mathf.Max(abRaw, ab);
                        }
                    }
                }
                ArmSwing.LimitAbduction = true;
                float gap = Mathf.Abs(Vector3.Dot(wall.transform.position - player.transform.position, wfwd)) - 0.25f;
                Debug.Log($"SMOKE INFO: wallarms pressed arm abduction without the limit: up to {abRaw:F0} deg");
                Check("Wall: pressing into a wall keeps the player upright and the arms by the sides (no T-pose)",
                    an != null && frames > 10 && gap < 1.2f && airborne == 0 && abMax < ArmSwing.MaxAbduction + 6f,
                    $"{(gap):F1} m from the wall face; airborne frames {airborne}/{frames}; worst abduction {abMax:F0} deg (want under {ArmSwing.MaxAbduction + 6f:F0}; clip alone {abRaw:F0})");
                Object.Destroy(wall);
                TravReset();
                yield return new WaitForSeconds(0.3f);
            }

            // ---- N1: walk a block to a parked car and get in (no teleport to the door) ----
            if (TravWants("walkcar"))
            {
                ToTrack(game, player);
                yield return new WaitForSeconds(0.4f);
                Vector3 start = player.transform.position;
                // a shop-front wall between the player and the car, with a gap at one end (the kerb)
                GameObject shop = TravWall(start + new Vector3(-2.2f, 0f, 9f), start.y, 3.2f, 14f, 0.45f);
                Vector3 carAt = start + new Vector3(0f, 0f, 32f);
                carAt.y = start.y;
                Car car = Car.Spawn(CarType.Sedan, carAt, Quaternion.identity, 0);
                yield return null;
                float t0 = Time.time, stuck = 0f; Vector3 last = start; float closest = 99f;
                while (Time.time - t0 < 16f && player.CurrentCar == null)
                {
                    Vector3 to = car.transform.position - player.transform.position; to.y = 0f;
                    closest = Mathf.Min(closest, to.magnitude);
                    player.lookYaw = Quaternion.LookRotation(to.sqrMagnitude > 0.01f ? to : Vector3.forward).eulerAngles.y;
                    if (game.Rig != null) game.Rig.yaw = player.lookYaw;
                    GameInput.overrideMove = new Vector2(0f, 1f);
                    GameInput.overrideSprint = false;
                    if (to.magnitude < player.enterCarDistance + 0.2f && !player.Busy) GameInput.overrideEnterExitDown = true;
                    yield return null;
                    if ((player.transform.position - last).sqrMagnitude < 0.0004f) stuck += Time.deltaTime; else stuck = 0f;
                    last = player.transform.position;
                    if (stuck > 2.5f) break;
                }
                bool entered = player.CurrentCar == car;
                float left = Vector3.Distance(new Vector3(player.transform.position.x, 0f, player.transform.position.z),
                    new Vector3(carAt.x, 0f, carAt.z));
                Check("Walk: from 20-50 m away the player reaches a parked car and gets in, without pinning on a wall",
                    entered && left < player.enterCarDistance + 1f,
                    $"start 32 m; closest {closest:F1} m; left {left:F1} m; entered={entered}; stuck={stuck:F1} s");
                yield return StartCoroutine(LeaveCar(player));
                if (car != null) Object.Destroy(car.gameObject);
                Object.Destroy(shop);
                TravReset();
                yield return new WaitForSeconds(0.3f);

                // N1 city: 20 s walk from the spawn to a parked car on the street (playtest2's first walk ended 96.8 m
                // short along a shop facade). Uses a real car 28-40 m ahead; the stick always points at the door, so
                // a long wall between them must be skirted. Limit unchanged in spirit: arrive within 3 m.
                player.Teleport(game.City.PlayerSpawn, Quaternion.identity);
                player.lookYaw = 0f;
                if (game.Rig != null) game.Rig.yaw = 0f;
                yield return new WaitForSeconds(0.3f);
                Vector3 spawn = player.transform.position;
                Vector3 ahead = spawn + player.transform.forward * 34f;
                ahead.y = spawn.y;
                Car cityCar = null;
                foreach (Car c in Car.All)
                {
                    if (c == null || c.Driver != null || c.Wrecked) continue;
                    float d = Vector3.Distance(c.transform.position, spawn);
                    if (d >= 20f && d <= 45f) { cityCar = c; break; }
                }
                bool spawnedCar = cityCar == null;
                if (spawnedCar) cityCar = Car.Spawn(CarType.Sedan, ahead, Quaternion.identity, 0);
                yield return null;
                Vector3 door = cityCar != null ? cityCar.HandlePosition(Car.DriverSide) : ahead;
                float tCity = Time.time, closestCity = 99f; bool enteredCity = false;
                while (Time.time - tCity < 20f && player.CurrentCar == null)
                {
                    Vector3 to = door - player.transform.position; to.y = 0f;
                    closestCity = Mathf.Min(closestCity, to.magnitude);
                    player.lookYaw = Quaternion.LookRotation(to.sqrMagnitude > 0.01f ? to : Vector3.forward).eulerAngles.y;
                    if (game.Rig != null) game.Rig.yaw = player.lookYaw;
                    GameInput.overrideMove = new Vector2(0f, 1f);
                    GameInput.overrideSprint = false;
                    if (to.magnitude < player.enterCarDistance + 0.2f && !player.Busy) GameInput.overrideEnterExitDown = true;
                    yield return null;
                    if (cityCar != null) door = cityCar.HandlePosition(Car.DriverSide);
                }
                enteredCity = player.CurrentCar == cityCar;
                float leftCity = Vector3.Distance(new Vector3(player.transform.position.x, 0f, player.transform.position.z),
                    new Vector3(door.x, 0f, door.z));
                Check("Walk: from the spawn, a 20 s walk reaches a parked car within 3 m of the door",
                    leftCity < 3f || enteredCity,
                    $"start {(cityCar != null ? Vector3.Distance(spawn, cityCar.transform.position) : 34f):F1} m; closest {closestCity:F1} m; left {leftCity:F1} m; entered={enteredCity}; spawned={spawnedCar}");
                yield return StartCoroutine(LeaveCar(player));
                if (spawnedCar && cityCar != null) Object.Destroy(cityCar.gameObject);
                TravReset();
                yield return new WaitForSeconds(0.3f);
            }

            // ---- N1: San Andreas's walk round a long shop front (wall-hugging was gap #1): a car behind a wall, the wall end is the way ----
            if (TravWants("skirt"))
            {
                var results = new System.Text.StringBuilder();
                bool allIn = true;
                foreach (var (label, cx, width, ahead) in new[] { ("18 m front, end 5 m east", -4f, 18f, 28f), ("18 m front, end 5 m west", 4f, 18f, 28f), ("36 m front, both ends 18 m", 0f, 36f, 32f) })
                {
                    var res = new SkirtResult();
                    yield return StartCoroutine(SkirtWalk(game, player, cx, width, ahead, 24f, res));
                    bool ok = res.entered && res.left < player.enterCarDistance + 1f;
                    allIn &= ok;
                    results.Append($"[{label}: entered={res.entered}, closest {res.closest:F1} m, {res.seconds:F1} s] ");
                    Debug.Log($"SMOKE INFO: skirt {label}: entered={res.entered} closest {res.closest:F1} m left {res.left:F1} m after {res.seconds:F1} s");
                }
                Check("Walk: a car behind a long shop front is reached by rounding the wall end and getting in (either side, 18 m or 36 m front)", allIn, results.ToString());
                ToTrack(game, player);
                yield return new WaitForSeconds(0.3f);
            }

            // ---- N2: a downtown awning or shop canopy does not trap the player ----
            if (TravWants("awning"))
            {
                Transform awning = null;
                foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
                    if (t != null && t.name == "Awning" && Mathf.Abs(t.position.x) < 220f && Mathf.Abs(t.position.z) < 220f)
                    { awning = t; break; }
                if (awning == null)
                    Check("Walk: the player can walk out from under a downtown awning", false, "no downtown awning in the city");
                else
                {
                    Vector3 under = awning.position; under.y = 0.15f;
                    Vector3 depth = awning.TransformDirection(Vector3.forward); depth.y = 0f;
                    if (depth.sqrMagnitude < 0.01f) depth = awning.TransformDirection(Vector3.up);
                    depth.y = 0f; depth.Normalize();
                    player.Teleport(under - depth * 0.25f, Quaternion.LookRotation(depth));
                    player.lookYaw = Quaternion.LookRotation(depth).eulerAngles.y;
                    if (game.Rig != null) game.Rig.yaw = player.lookYaw;
                    yield return new WaitForSeconds(0.3f);
                    Vector3 p0 = player.transform.position;
                    GameInput.overrideMove = new Vector2(0f, 1f);
                    yield return new WaitForSeconds(3.5f);
                    TravReset();
                    Vector3 p1 = player.transform.position;
                    float away = Vector3.Dot(p1 - p0, depth);
                    float fromAwning = Vector2.Distance(new Vector2(p1.x, p1.z), new Vector2(awning.position.x, awning.position.z));
                    Check("Walk: the player can walk out from under a downtown awning",
                        away > 1.6f || fromAwning > 2.4f,
                        $"awning at {awning.position}; walked {away:F2} m toward the street, now {fromAwning:F2} m from the canopy");
                }
                ToTrack(game, player);
                yield return new WaitForSeconds(0.3f);
            }

            TravReset();
            // leave the camera and look yaw as the next checks expect (the gait checks' stick is camera-relative)
            if (game.Rig != null) game.Rig.yaw = 0f;
            player.lookYaw = 0f;
            game.Heat.calm = wasCalm;
        }
    }
}
