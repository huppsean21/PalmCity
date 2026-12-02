using System.Collections;
using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// "mvreel": one short clip per movement mechanic, recorded through the game camera (frames in DevLog/video_NAME),
    /// for comparing side by side with the San Andreas references. Which clips: "mvreel.bump,mvreel.vault" or all.
    /// </summary>
    public partial class SmokeTest
    {
        static bool ReelWants(string name) => s_travRequest == null || !s_travRequest.Contains("mvreel.") || s_travRequest.Contains("mvreel." + name);

        SmokeRecorder m_reelRec;
        void ReelStart(string name, int w = 768, int h = 432)
        {
            if (m_reelRec == null) m_reelRec = gameObject.AddComponent<SmokeRecorder>();
            m_reelRec.width = w; m_reelRec.height = h; m_reelRec.fps = 30;
            m_reelRec.folder = "video_" + name;
            m_reelRec.Begin();
        }
        void ReelStop(string name)
        {
            m_reelRec.End();
            Debug.Log($"SMOKE INFO: reel {name} frames={m_reelRec.Frames} folder=DevLog/video_{name}");
        }

        // side-on camera: yaw 90 looks along +x, so "forward" (+z) is input (-1, 0)
        static readonly Vector2 SideForward = new Vector2(-1f, 0f);
        void ReelSide(Game game, float distance, float height, float pitch)
        {
            if (game.Rig == null) return;
            game.Rig.yaw = 90f; game.Rig.pitch = pitch; game.Rig.fixedDistance = distance; game.Rig.fixedHeight = height;
            // the player's movement is relative to the camera yaw
            ((PlayerController)game.Player).lookYaw = 90f;
        }
        void ReelBack(Game game)
        {
            if (game.Rig == null) return;
            game.Rig.fixedDistance = 0f; game.Rig.fixedHeight = 0f; game.Rig.pitch = 14f; game.Rig.yaw = 0f;
            game.Player.lookYaw = 0f;
        }

        IEnumerator MoveReel(Game game, PlayerController player)
        {
            game.Heat.DismissAll();
            game.Me.ClearWanted();
            game.Arms.SetAmmo(null);
            bool wasCalm = game.Heat.calm;
            game.Heat.calm = true;
            Pedestrians people = game.People;
            people.target = 18;
            people.frozen = false;
            Vector3 fwd = Vector3.forward;
            ToTrack(game, player);
            yield return new WaitForSeconds(2.5f);

            // TRV-02 / TRV-05: sprint into a wall, default chase camera (spring)
            if (ReelWants("bump"))
            {
                ToTrack(game, player); ReelBack(game);
                yield return new WaitForSeconds(1.0f);
                Vector3 p0 = player.transform.position;
                GameObject wall = TravWall(p0 + fwd * 15f, p0.y, 3f, 9f, 0.5f);
                ReelStart("bump");
                yield return new WaitForSeconds(0.6f);
                GameInput.overrideMove = new Vector2(0f, 1f);
                GameInput.overrideSprint = true;
                float t0 = Time.time;
                while (Time.time - t0 < 5f && player.Bumps == 0) yield return null;
                yield return new WaitForSeconds(0.2f);
                GameInput.overrideSprint = false;
                yield return new WaitForSeconds(1.6f);
                GameInput.overrideMove = Vector2.zero;
                yield return new WaitForSeconds(0.6f);
                ReelStop("bump");
                Destroy(wall);
            }

            // TRV-03: run out of breath, stand panting, camera swings round to the front
            if (ReelWants("tired"))
            {
                ToTrack(game, player); ReelBack(game);
                yield return new WaitForSeconds(1.0f);
                player.RestoreBreath(); player.SetBreath(0.3f);
                ReelStart("tired");
                yield return new WaitForSeconds(0.4f);
                GameInput.overrideMove = new Vector2(0f, 1f);
                GameInput.overrideSprint = true;
                float t0 = Time.time;
                while (!player.Tired && Time.time - t0 < 6f) yield return null;
                yield return new WaitForSeconds(0.3f);
                GameInput.overrideMove = Vector2.zero;
                GameInput.overrideSprint = false;
                if (game.Rig != null) { game.Rig.fixedDistance = 3.4f; game.Rig.fixedHeight = 1.25f; game.Rig.pitch = 6f; }
                for (float t = 0f; t < 3.6f; t += Time.deltaTime)
                {
                    if (game.Rig != null) game.Rig.yaw = Mathf.LerpAngle(game.Rig.yaw, 155f, 1f - Mathf.Exp(-3f * Time.deltaTime));
                    yield return null;
                }
                yield return new WaitForSeconds(1.0f);
                ReelStop("tired");
                ReelBack(game);
                player.RestoreBreath();
            }

            // TRV-06: a standing jump, a running jump, a 2 m drop off a ledge
            if (ReelWants("jump"))
            {
                ToTrack(game, player);
                yield return new WaitForSeconds(0.8f);
                Vector3 p0 = player.transform.position;
                GameObject step = TravWall(p0 + fwd * 7f, p0.y, 2.0f, 3f, 4f);
                ReelSide(game, 4.6f, 1.3f, 6f);
                ReelStart("jump");
                yield return new WaitForSeconds(0.5f);
                GameInput.overrideJumpDown = true;
                yield return new WaitForSeconds(1.5f);
                GameInput.overrideMove = SideForward;
                yield return new WaitForSeconds(0.9f);
                GameInput.overrideJumpDown = true;
                yield return new WaitForSeconds(1.2f);
                GameInput.overrideMove = Vector2.zero;
                // up on the ledge, then walk off it: a 2 m drop
                player.Teleport(p0 + fwd * 6.1f + Vector3.up * 2.05f, Quaternion.identity);
                yield return new WaitForSeconds(0.6f);
                GameInput.overrideMove = SideForward;
                yield return new WaitForSeconds(1.8f);
                GameInput.overrideMove = Vector2.zero;
                yield return new WaitForSeconds(1.2f);
                ReelStop("jump");
                Destroy(step);
                player.health = player.maxHealth;
            }

            // TRV-07: the long fall off a tower: tumble, camera pulls back, crumple
            if (ReelWants("fall"))
            {
                ToTrack(game, player); ReelBack(game);
                yield return new WaitForSeconds(0.8f);
                Vector3 p0 = player.transform.position;
                GameObject tower = TravWall(p0 + fwd * 5f, p0.y, 19f, 4f, 4f);
                player.health = player.maxHealth;
                player.Teleport(p0 + fwd * 4.0f + Vector3.up * 19.05f, Quaternion.identity);
                yield return new WaitForSeconds(0.8f);
                ReelStart("fall");
                yield return new WaitForSeconds(0.5f);
                GameInput.overrideMove = new Vector2(0f, 1f);
                yield return new WaitForSeconds(1.0f);
                GameInput.overrideMove = Vector2.zero;
                float t0 = Time.time;
                while (!player.Wasted && Time.time - t0 < 4f) yield return null;
                yield return new WaitForSeconds(3.0f);
                ReelStop("fall");
                Destroy(tower);
                if (player.Wasted) player.Revive();
                ToTrack(game, player);
                player.health = player.maxHealth;
            }

            // TRV-09: vault a 1.2 m wall at a run; then a 2.2 m wall that is refused
            if (ReelWants("vault"))
            {
                ToTrack(game, player);
                yield return new WaitForSeconds(0.8f);
                Vector3 p0 = player.transform.position;
                GameObject wall = TravWall(p0 + fwd * 9f, p0.y, 1.2f, 7f, 0.4f);
                ReelSide(game, 4.4f, 1.2f, 8f);
                ReelStart("vault");
                yield return new WaitForSeconds(0.5f);
                GameInput.overrideMove = SideForward;
                GameInput.overrideSprint = true;
                float t0 = Time.time; bool started = false;
                while (Time.time - t0 < 5f)
                {
                    if (player.Traverse.Active) started = true;
                    if (started && !player.Traverse.Active) break;
                    yield return null;
                }
                yield return new WaitForSeconds(1.2f);
                GameInput.overrideMove = Vector2.zero; GameInput.overrideSprint = false;
                yield return new WaitForSeconds(0.5f);
                ReelStop("vault");
                Destroy(wall);
            }

            // TRV-10: mantle a 2 m ledge
            if (ReelWants("climb"))
            {
                ToTrack(game, player);
                yield return new WaitForSeconds(0.8f);
                Vector3 p0 = player.transform.position;
                GameObject ledge = TravWall(p0 + fwd * 6f, p0.y, 2.0f, 6f, 4f);
                ReelSide(game, 4.8f, 1.4f, 8f);
                ReelStart("climb");
                yield return new WaitForSeconds(0.5f);
                GameInput.overrideMove = SideForward;
                float t0 = Time.time; bool pressed = false, started = false;
                float faceZ = p0.z + 4f;
                while (Time.time - t0 < 5f)
                {
                    if (!pressed && faceZ - player.transform.position.z < 1.0f) { pressed = true; GameInput.overrideJumpDown = true; }
                    if (player.Traverse.Active) started = true;
                    if (started && !player.Traverse.Active) break;
                    yield return null;
                }
                GameInput.overrideMove = Vector2.zero;
                yield return new WaitForSeconds(1.2f);
                ReelStop("climb");
                Destroy(ledge);
            }

            // MEL-02 / MEL-10: a combo into someone, the bystanders run
            if (ReelWants("punch"))
            {
                ToTrack(game, player);
                float wait = Time.time;
                while (people.All.Count < 5 && Time.time - wait < 10f) yield return null;
                yield return new WaitForSeconds(0.4f);
                var picked = new System.Collections.Generic.List<Pedestrian>();
                foreach (Pedestrian p in people.All) if (p != null && !p.Dead && picked.Count < 3) picked.Add(p);
                if (picked.Count == 3)
                {
                    Vector3 me0 = player.transform.position;
                    foreach (Pedestrian p in picked) { p.FullDetail = true; p.mood = Pedestrian.Mood.Nervous; }
                    Place(picked[0], me0 + fwd * 1.15f, me0);
                    Place(picked[1], me0 + fwd * 5f + Vector3.right * 4f, me0);
                    Place(picked[2], me0 + fwd * 3f - Vector3.right * 5f, me0);
                    picked[0].HoldPace = true;
                    ReelSide(game, 2.8f, 1.25f, 4f);
                    ReelStart("punch");
                    yield return new WaitForSeconds(0.7f);
                    Melee fists = player.Fists;
                    fists.Attack();
                    yield return new WaitForSeconds(0.33f);
                    fists.Attack();
                    yield return new WaitForSeconds(0.55f);
                    fists.Attack();
                    yield return new WaitForSeconds(2.4f);
                    ReelStop("punch");
                    picked[0].HoldPace = false;
                }
            }

            // MEL-06: dodge
            if (ReelWants("dodge"))
            {
                ToTrack(game, player);
                yield return new WaitForSeconds(0.6f);
                Vector3 me0 = player.transform.position;
                Pedestrian foe = null;
                foreach (Pedestrian p in people.All) if (p != null && !p.Dead) { foe = p; break; }
                if (foe != null)
                {
                    Place(foe, me0 + fwd * 1.6f, me0);
                    foe.mood = Pedestrian.Mood.Aggressive;
                    ReelSide(game, 3.4f, 1.25f, 5f);
                    ReelStart("dodge");
                    yield return new WaitForSeconds(0.4f);
                    foe.Frighten(me0 + fwd * 3f);
                    for (int n = 0; n < 3; n++)
                    {
                        float t0 = Time.time;
                        while (Time.time - t0 < 3f && Vector3.Distance(foe.transform.position, player.transform.position) > 1.7f) yield return null;
                        yield return new WaitForSeconds(0.1f);
                        GameInput.overrideMove = n % 2 == 0 ? new Vector2(0f, 1f) : new Vector2(0f, -1f);
                        GameInput.overrideDodgeDown = true;
                        yield return new WaitForSeconds(0.1f);
                        GameInput.overrideMove = Vector2.zero;
                        yield return new WaitForSeconds(1.0f);
                    }
                    ReelStop("dodge");
                    player.health = player.maxHealth;
                }
            }

            // TRV-14: dive from a pier into the sea
            if (ReelWants("dive"))
            {
                float farX = CityBuilder.CitySize * 0.5f + CityBuilder.BeachWidth + 30f;
                Vector3 pier = new Vector3(farX, 0f, 0f);
                float? sf = Water.Surface(pier);
                if (sf.HasValue)
                {
                    GameObject deck = TravWall(new Vector3(farX, 0f, 0f), sf.Value + 5.0f, 1.0f, 4f, 6f);
                    deck.transform.position = new Vector3(farX, sf.Value + 5.5f, 0f);
                    Physics.SyncTransforms();
                    player.Teleport(new Vector3(farX - 1.6f, sf.Value + 6.05f, 0f), Quaternion.Euler(0f, 90f, 0f));
                    if (game.Rig != null) { game.Rig.yaw = 0f; game.Rig.pitch = 10f; game.Rig.fixedDistance = 6.5f; game.Rig.fixedHeight = 0.5f; }
                    player.lookYaw = 0f;
                    yield return new WaitForSeconds(1.0f);
                    ReelStart("dive");
                    yield return new WaitForSeconds(0.5f);
                    GameInput.overrideMove = new Vector2(0f, 1f);       // +z... the deck is 6 m deep along z; run off the end toward +z
                    player.transform.rotation = Quaternion.Euler(0f, 0f, 0f);
                    yield return new WaitForSeconds(2.4f);
                    GameInput.overrideMove = Vector2.zero;
                    yield return new WaitForSeconds(3.0f);
                    ReelStop("dive");
                    Destroy(deck);
                    player.Swim.Reset();
                }
            }

            // N1 on screen: walk to a parked car with a real shop front (brick, window, awning) in the way; the player skirts
            // it along the facade, round the end and gets in. Chase camera from behind, as in the game.
            if (ReelWants("skirt"))
            {
                ToTrack(game, player); ReelBack(game);
                player.RestoreBreath();
                yield return new WaitForSeconds(1.0f);
                Vector3 start = player.transform.position;
                float faceZ = start.z + 8f - 0.225f;   // the facade face the player walks into
                GameObject shop = TravWall(start + new Vector3(-4f, 0f, 8f), start.y, 3.4f, 18f, 0.45f, true);
                GameObject window = Prims.Box("Shop Window", null, new Vector3(start.x - 4.5f, start.y + 1.5f, faceZ - 0.03f),
                    new Vector3(9f, 1.9f, 0.05f), new Color(0.55f, 0.65f, 0.7f), false, Surface.Storefront, 4f, 1f);
                GameObject awning = Prims.Box("Shop Awning", null, new Vector3(start.x - 4.5f, start.y + 2.75f, faceZ - 0.85f),
                    new Vector3(11f, 0.1f, 1.7f), new Color(0.72f, 0.2f, 0.2f), false, Surface.Awning, 6f, 1f);
                Vector3 carAt = start + new Vector3(0f, 0f, 28f); carAt.y = start.y;
                Car car = Car.Spawn(CarType.Sedan, carAt, Quaternion.identity, 0);
                yield return null;
                ReelStart("skirt");
                yield return new WaitForSeconds(0.6f);
                float t0 = Time.time;
                while (Time.time - t0 < 22f && player.CurrentCar == null)
                {
                    Vector3 to = car.transform.position - player.transform.position; to.y = 0f;
                    player.lookYaw = Quaternion.LookRotation(to.sqrMagnitude > 0.01f ? to : Vector3.forward).eulerAngles.y;
                    if (game.Rig != null) game.Rig.yaw = player.lookYaw;
                    GameInput.overrideMove = new Vector2(0f, 1f);
                    GameInput.overrideSprint = false;
                    if (to.magnitude < player.enterCarDistance + 0.2f && !player.Busy) GameInput.overrideEnterExitDown = true;
                    yield return null;
                }
                GameInput.overrideMove = Vector2.zero;
                yield return new WaitForSeconds(1.6f);
                ReelStop("skirt");
                bool skirtIn = player.CurrentCar == car;
                float skirtLeft = (player.transform.position - car.transform.position).magnitude;
                Debug.Log($"SMOKE INFO: reel skirt entered={skirtIn} closest finish {skirtLeft:F1} m");
                Check("Reel: the skirt clip's player rounds the shop front's end and reaches the car (in it, or at its door)", skirtIn || skirtLeft < player.enterCarDistance + 1f,
                    $"entered={skirtIn}; {skirtLeft:F1} m from the car at the end");
                yield return StartCoroutine(LeaveCar(player));
                if (car != null) Destroy(car.gameObject);
                Destroy(shop); Destroy(window); Destroy(awning);
                TravReset();
            }

            ReelBack(game);
            TravReset();
            game.Heat.calm = wasCalm;
        }
    }
}
