using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace PalmCity
{
    /// <summary>The player's character: walking, sprinting, jumping, and getting in and out of cars.</summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerController : MonoBehaviour
    {
        /// <summary>Jogging pace at full stick (San Andreas: 5.7 m/s); a light push walks at 1.6.</summary>
        public float walkSpeed = 5.7f;
        /// <summary>Top sprint, reached by tapping sprint (San Andreas: about 9.4 m/s); held, a sprint is 6.7.</summary>
        public float sprintSpeed = 9.5f;
        public float jumpSpeed = 6.5f;
        public float gravity = 20f;
        public float enterCarDistance = 4.5f;

        public float health = 100f;
        public float maxHealth = 100f;
        public float armour;
        public float maxArmour = 100f;

        /// <summary>Combat damage hits armour first; crashes and falls go straight to health.</summary>
        public void Hurt(float amount, bool useArmour = true)
        {
            if (amount <= 0f) return;
            if (useArmour && armour > 0f)
            {
                float soak = Mathf.Min(armour, amount);
                armour -= soak;
                amount -= soak;
            }
            health -= amount;
        }

        public Car CurrentCar { get; private set; }
        public bool IsGrounded => m_controller != null && m_controller.isGrounded;
        /// <summary>Up (+) or down (-) speed, m/s (the camera widens on a long fall).</summary>
        public float VerticalSpeed => m_verticalSpeed;

        /// <summary>Camera yaw in degrees; movement is relative to it.</summary>
        public float lookYaw;

        CharacterController m_controller;
        Transform m_visual;
        float m_verticalSpeed;
        float m_stepTimer;
        bool m_wasGrounded = true;

        public static PlayerController Create(Vector3 position)
        {
            var go = new GameObject("Player");
            go.transform.position = position;

            var cc = go.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.35f;
            cc.center = new Vector3(0f, 0.9f, 0f);
            cc.stepOffset = 0.4f;

            var player = go.AddComponent<PlayerController>();
            player.BuildVisual();
            player.Fists = go.AddComponent<Melee>();
            player.Swim = go.AddComponent<Swimmer>();
            player.Cover = go.AddComponent<Cover>();
            player.Traverse = go.AddComponent<Traverse>();
            // the feet meet the real ground on slopes and kerbs
            if (player.Body != null && player.Body.Anim != null)
            {
                FootIK feet = player.Body.Anim.gameObject.AddComponent<FootIK>();
                feet.owner = go.transform;
            }
            return player;
        }

        void Awake()
        {
            m_controller = GetComponent<CharacterController>();
        }

        void BuildVisual()
        {
            m_visual = new GameObject("Visual").transform;
            m_visual.SetParent(transform, false);
            Body = CharacterAnimator.Build(m_visual);
        }

        /// <summary>The animated body.</summary>
        public CharacterAnimator Body { get; private set; }

        /// <summary>True while getting into or out of a car.</summary>
        public bool Busy { get; private set; }

        /// <summary>True while working out or ordering food: the player stays put.</summary>
        public bool Frozen { get; set; }
        /// <summary>Running on the spot (treadmill): how fast the legs should move.</summary>
        public float TreadmillSpeed { get; set; }

        void Update()
        {
            if (Busy || Wasted)
                return;

            if (Frozen)
            {
                if (Body != null)
                    Body.SetMotion(TreadmillSpeed, true);
                return;
            }

            if (CurrentCar != null)
            {
                // ride along with the car; on a bike or quad, sit on the saddle in plain view
                VehicleSpec ride = CurrentCar.Spec;
                if (ride != null && ride.riderVisible)
                {
                    transform.SetPositionAndRotation(CurrentCar.RiderSeatPosition, CurrentCar.RiderRotation);
                    Body.SetRide(1f, CurrentCar.PedalPhase, ride.pedal ? 1f : 0f, ride.riderLean);
                    Body.SetRideTargets(CurrentCar.AnchorSeat, CurrentCar.AnchorFootL, CurrentCar.AnchorFootR, CurrentCar.AnchorGripL, CurrentCar.AnchorGripR);
                }
                else if (CurrentCar.HasCabin)
                {
                    // in plain view behind the wheel, as in San Andreas
                    transform.SetPositionAndRotation(CurrentCar.SeatPosition, CurrentCar.transform.rotation);
                    SitAtWheel(CurrentCar);
                }
                else
                    transform.position = CurrentCar.transform.position;
                if (GameInput.EnterExitDown)
                    BeginExit();
                return;
            }

            if (GameInput.EnterExitDown || GameInput.EnterPassengerDown)
            {
                int side = GameInput.EnterPassengerDown && !GameInput.EnterExitDown ? Car.PassengerSide : Car.DriverSide;
                Car car = FindNearestCar();
                // no parked car in reach: take one out of the traffic
                if (car == null && Traffic.Instance != null)
                {
                    car = Traffic.Instance.ConvertNear(transform.position, enterCarDistance);
                    PlayerState thief = PlayerState.Of(this);
                    if (car != null && thief != null)
                        thief.AddHeat("Car theft", 1);
                }
                if (car != null)
                {
                    BeginEnter(car, side);
                    return;
                }
            }

            if (Swim != null && Swim.Tick(Time.deltaTime))
            {
                if (Body != null) Body.SetDive(0f);
                m_airPeak = transform.position.y; m_wasGrounded = true;
                return;
            }
            if (Cover != null && Cover.Tick(Time.deltaTime))
            {
                m_airPeak = transform.position.y; m_wasGrounded = true;
                return;
            }
            if (Traverse != null && Traverse.Tick(Time.deltaTime))
            {
                m_airPeak = transform.position.y; m_wasGrounded = true; m_lastY = transform.position.y;
                return;
            }
            HitByCars();
            Move();
        }

        float m_nextCarHit;

        /// <summary>A car moving into the player at speed hurts and shoves them.</summary>
        void HitByCars()
        {
            if (Time.time < m_nextCarHit)
                return;
            foreach (Car car in Car.All)
            {
                if (car.Body == null || car.Wrecked)
                    continue;
                Vector3 v = car.Body.linearVelocity;
                float speed = v.magnitude;
                if (speed < 5f)
                    continue;
                Vector3 d = transform.position - car.transform.position;
                if (Mathf.Abs(d.y) > 2f || new Vector2(d.x, d.z).magnitude > 2.5f || Vector3.Dot(v, d) <= 0f)
                    continue;

                health -= speed * 2.2f;
                LastHit = v.normalized * Mathf.Min(speed * 0.55f, 6f) + Vector3.up * 2f;
                m_nextCarHit = Time.time + 1f;
                Sfx.Play("Melee/HitHeavy", 0.8f);
                Sfx.Play("Voice/Pain", 0.8f);
                m_controller.Move(v.normalized * 1.3f + Vector3.up * 0.2f);
                break;
            }
        }

        // ---------- on foot, San Andreas style ----------
        // CJ's paces (citwiki ped style data: WALK_player, run_player, sprint_civi): a walk at 1.6 m/s on a
        // gentle push of the stick, a jog at 5.7 at full tilt, a sprint at 6.7 while sprint is held, and up to
        // ~9.4 (34 km/h) when it is tapped. Starting and stopping take a moment (about a third of a second from a
        // jog), turning is quick but not instant (a 180 at a jog takes ~0.35 s) and wider at a sprint, and
        // sprinting uses up breath, more so when tapping, that comes back while not sprinting.
        public const float Accel = 16f, Decel = 16f;
        public const float WalkTurn = 720f, JogTurn = 520f, SprintTurn = 320f;
        /// <summary>How quickly the body pivots when the stick is well off the way it faces. San Andreas turns
        /// into the new heading first; the slow sprint-turn rate would skate the planted foot
        /// (trav7: 2.5 m/s slide starting a sprint 90°+ off facing).</summary>
        public const float PivotTurn = 840f;
        /// <summary>A right-angle cut keeps this share of the wanted speed (San Andreas: an arc, not a dead stop).
        /// A full about-face sheds more. gait.sprintturn checks that at 90° the speed does not sit under this for more than 0.3 s.</summary>
        public const float SharpTurnKeep = 0.40f;
        /// <summary>The share of sprintSpeed (the tapped top speed) that a held sprint reaches: 6.7 of 9.5.</summary>
        public const float HeldSprintShare = CharacterKit.SprintClipSpeed / 9.5f;

        float m_groundSpeed, m_burst, m_lastSprintPress = -9f;
        bool m_sprintWas, m_winded;

        /// <summary>Current speed over the ground on foot, metres a second.</summary>
        public float GroundSpeed => m_groundSpeed;
        /// <summary>Sets the pace the legs carry on with (a vault lands running).</summary>
        public void SetGroundSpeed(float speed) { m_groundSpeed = Mathf.Max(0f, speed); }
        /// <summary>Breath for sprinting, 0..1. At 0 the player can only jog until it is back over 0.3.</summary>
        public float Breath { get; private set; } = 1f;
        public bool Winded => m_winded;
        /// <summary>Extra pace from tapping sprint, 0..1.</summary>
        public float Burst => m_burst;
        /// <summary>True while the sprint button is held or was tapped in the last 0.35 s.</summary>
        public bool Sprinting { get; private set; }
        /// <summary>Swimming (surface, under, climbing out).</summary>
        public Swimmer Swim { get; private set; }
        /// <summary>Taking cover behind walls and cars (GTA V).</summary>
        public Cover Cover { get; private set; }
        /// <summary>Vaulting low walls and mantling ledges (San Andreas).</summary>
        public Traverse Traverse { get; private set; }
        /// <summary>The melee fighting on foot (fists, kicks, lock-on, block).</summary>
        public Melee Fists { get; private set; }

        /// <summary>How long a wasted body is left on the ground before the respawn, and the most it will wait.</summary>
        public const float WastedHold = 3.5f, WastedMax = 5.5f;
        /// <summary>True while the player is down and the body is a ragdoll, until the respawn.</summary>
        public bool Wasted { get; private set; }
        /// <summary>The death ragdoll, if one is running.</summary>
        public Ragdoll Death { get; private set; }
        /// <summary>World velocity of the last blow or shot (carries the body when it goes limp).</summary>
        public Vector3 LastHit;

        /// <summary>The player goes limp under physics, carried by the last blow (or <paramref name="push"/>).</summary>
        public void Die(Vector3? push = null)
        {
            if (Wasted) return;
            InterruptTransition();
            if (Cover != null && Cover.InCover) Cover.Leave();
            if (CurrentCar != null) ExitCar();
            Wasted = true;
            health = 0f;
            if (Traverse != null) Traverse.Cancel();
            if (m_controller != null) m_controller.enabled = false;
            Vector3 v = push ?? (LastHit.sqrMagnitude > 0.01f ? LastHit : -transform.forward * 2.2f + Vector3.up * 0.8f);
            Death = Body != null ? Ragdoll.Go(Body.Anim, v) : null;
        }

        /// <summary>Clears a death ragdoll and stands the player back up (the respawn teleports after).</summary>
        public void Revive()
        {
            if (Body != null) Ragdoll.Clear(Body.Anim);
            Death = null;
            Wasted = false;
            LastHit = Vector3.zero;
            health = maxHealth;
            if (m_controller != null) m_controller.enabled = true;
            RestoreBreath();
        }

        /// <summary>Tests: sets the breath meter (0 = empty).</summary>
        public void SetBreath(float amount) { Breath = Mathf.Clamp01(amount); }
        /// <summary>Full breath again (tests, respawning).</summary>
        public void RestoreBreath() { Breath = 1f; m_winded = false; m_burst = 0f; }

        /// <summary>The speed the stick and sprint ask for (before acceleration).</summary>
        float TargetSpeed(float stick, bool sprintHeld, bool sprintPressed, float dt)
        {
            if (stick < 0.05f)
                return 0f;
            float lifeStamina = Game.Instance != null && Game.Instance.Life != null ? Game.Instance.Life.Stamina / 100f : 0f;
            float slow = CharacterKit.WalkClipSpeed * walkSpeed / CharacterKit.RunClipSpeed;   // walk scales with the jog (fat)
            float pace = stick <= 0.6f ? slow : Mathf.Lerp(slow, walkSpeed, Mathf.InverseLerp(0.6f, 0.85f, stick));

            if (sprintPressed && !m_winded)
            {
                m_lastSprintPress = Time.time;
                m_burst = Mathf.Min(1f, m_burst + 0.45f);
            }
            Sprinting = stick > 0.6f && !m_winded && (sprintHeld || Time.time - m_lastSprintPress < 0.35f);
            m_burst = Mathf.Max(0f, m_burst - dt * 0.3f);
            if (Sprinting)
            {
                // a fitter body (the treadmill's stamina stat) runs out of breath later: ~9 s to ~22 s held
                float drain = Mathf.Lerp(0.11f, 0.045f, lifeStamina) * (1f + m_burst);
                Breath = Mathf.Max(0f, Breath - drain * dt);
                if (Breath <= 0f) { m_winded = true; m_burst = 0f; BeginTired(); }
                float held = sprintSpeed * HeldSprintShare;
                pace = Mathf.Max(pace, held + (sprintSpeed - held) * m_burst);
            }
            else
            {
                Breath = Mathf.Min(1f, Breath + dt * 0.2f);
                if (m_winded && Breath > 0.3f) m_winded = false;
                if (!sprintHeld) m_burst = Mathf.Max(0f, m_burst - dt * 0.6f);
            }
            return pace;
        }

        /// <summary>When the wanted step is blocked, follow the face of the obstacle instead of pinning in a corner or under a canopy (N1, N2).</summary>
        Vector3 SlideAlong(Vector3 want, float speed, float dt, out float headOn)
        {
            headOn = 1f;
            if (m_controller == null || want.sqrMagnitude < 0.01f || speed < 0.2f) return Vector3.zero;
            want.y = 0f; want.Normalize();
            Vector3 p = transform.position + m_controller.center;
            float h = m_controller.height, r = Mathf.Max(0.05f, m_controller.radius * 0.92f);
            Vector3 bot = p + Vector3.down * (h * 0.5f - r), top = p + Vector3.up * (h * 0.5f - r);
            if (!Physics.CapsuleCast(bot, top, r, want, out RaycastHit hit, 0.65f, ~0, QueryTriggerInteraction.Ignore)
                && !Physics.CapsuleCast(bot - want * 0.25f, top - want * 0.25f, r, want, out hit, 0.9f, ~0, QueryTriggerInteraction.Ignore))
                return Vector3.zero;
            if (SlideIgnore(hit.collider)) return Vector3.zero;
            Vector3 flatN = new Vector3(hit.normal.x, 0f, hit.normal.z);
            headOn = flatN.sqrMagnitude > 0.01f ? Mathf.Clamp01(Vector3.Dot(want, -flatN.normalized)) : 1f;
            Vector3 n = hit.normal;
            // a low canopy or tilted awning over the head: step out horizontally, don't stay under it
            if (n.y < -0.35f)
            {
                n.y = 0f;
                if (n.sqrMagnitude < 0.01f) n = -want;
                n.Normalize();
                Vector3 outStep = n * speed * dt;
                m_controller.Move(outStep);
                return outStep;
            }
            Vector3 along = Vector3.Cross(Vector3.up, n); along.y = 0f;
            if (along.sqrMagnitude < 0.0001f) return Vector3.zero;
            along.Normalize();
            // Head-on into a wall the stick gives no side to slide to. San Andreas skirts the obstacle: pick the side
            // that is the shorter walk around the bounds to where the stick is aiming (a long facade is a wall to
            // go around, not a heading to hold — playtest2 clip1 still ended 96.8 m short of the first car on a
            // shop front after 6fab01d used only the nearer end). Keep that side until the way toward the target
            // is clear, then the stick heading takes over again.
            // where the stick points is what the player wants, not where the body happens to face while it turns
            Vector3 goalDir = m_stickDir.sqrMagnitude > 0.0025f ? m_stickDir.normalized : want;
            float lean = Vector3.Dot(along, goalDir);
            if (Time.time < m_slideSideUntil && m_slideCollider == hit.collider) along *= m_slideSide;
            else
            {
                along *= Mathf.Abs(lean) < 0.35f
                    ? SkirtSide(hit.collider.bounds, transform.position, along, goalDir)
                    : (lean < 0f ? -1f : 1f);
                m_slideCollider = hit.collider;
            }
            m_slideSide = Vector3.Dot(along, Vector3.Cross(Vector3.up, n).normalized) >= 0f ? 1f : -1f;
            m_slideSideUntil = Time.time + 0.7f;
            // Cast from slightly off the face so a flush overlap doesn't read both ways as blocked (N2 dusk: pinned
            // on a low wall a step from an opening, then a T-pose).
            Vector3 outN = flatN.sqrMagnitude > 0.01f ? flatN.normalized : -want;
            Vector3 botS = bot + outN * 0.28f, topS = top + outN * 0.28f;
            if (Physics.CapsuleCast(botS, topS, r, along, out RaycastHit side, 0.4f, ~0, QueryTriggerInteraction.Ignore)
                && !SlideIgnore(side.collider))
            {
                along = -along;
                m_slideSide = -m_slideSide;
                if (Physics.CapsuleCast(botS, topS, r, along, out side, 0.4f, ~0, QueryTriggerInteraction.Ignore)
                    && !SlideIgnore(side.collider))
                {
                    Vector3 back = (outN * 0.5f - want * 0.4f) * speed * dt;
                    m_controller.Move(back);
                    return back;
                }
            }
            // Head-on into a wall: commit to going round it. Without this the side was re-picked every frame from the way the
            // stick leans, and once the player was level with the car the stick leaned back and he rocked in front of the shop
            // window for ever (trav7 reel: entered=False, 22 m short). The skirt holds until the way toward the stick is clear.
            if (headOn > 0.5f && Vector3.Dot(goalDir, -flatN.normalized) > 0.3f)
            {
                if (m_skirtUntil < 0f) { m_skirtStick = goalDir; m_skirtClear = 0f; m_skirtUntil = Time.time + SkirtSeconds; }
                m_skirtDir = along.normalized;
            }
            Vector3 step = along * speed * dt;
            m_controller.Move(step);
            return step;
        }

        float m_slideSide = 1f, m_slideSideUntil = -1f;
        const float SkirtSeconds = 10f;
        Vector3 m_stickDir, m_skirtDir, m_skirtStick;
        float m_skirtUntil = -1f, m_skirtClear;

        /// <summary>While skirting an obstacle the body steers along it, and the stick takes over again once the way it points is
        /// clear for a moment (or the stick turns right round, or the skirt has gone on too long).</summary>
        Vector3 SkirtSteer(Vector3 dir, float dt)
        {
            if (m_skirtUntil < 0f) return dir;
            if (Time.time > m_skirtUntil || dir.sqrMagnitude < 0.0025f || Vector3.Angle(dir, m_skirtStick) > 110f || m_skirtDir.sqrMagnitude < 0.01f)
            {
                m_skirtUntil = -1f;
                return dir;
            }
            if (WayClear(dir.normalized, 2.2f)) m_skirtClear += dt; else m_skirtClear = 0f;
            if (m_skirtClear > 0.12f)
            {
                m_skirtUntil = -1f; m_slideSideUntil = -1f;
                return dir;
            }
            return m_skirtDir * dir.magnitude;
        }

        bool WayClear(Vector3 want, float dist)
        {
            if (m_controller == null) return true;
            Vector3 p = transform.position + m_controller.center;
            float h = m_controller.height, r = Mathf.Max(0.05f, m_controller.radius * 0.92f);
            Vector3 bot = p + Vector3.down * (h * 0.5f - r), top = p + Vector3.up * (h * 0.5f - r);
            return !(Physics.CapsuleCast(bot, top, r, want, out RaycastHit hit, dist, ~0, QueryTriggerInteraction.Ignore) && !SlideIgnore(hit.collider));
        }
        Collider m_slideCollider;

        /// <summary>+1 if walking to the +along end of <paramref name="b"/> then on to a point along <paramref name="want"/> is shorter than the other end, else -1.</summary>
        static float SkirtSide(Bounds b, Vector3 from, Vector3 along, Vector3 want)
        {
            Vector3 goal = from + want.normalized * 80f;
            float Path(float sign)
            {
                float ext = 0f;
                for (int i = 0; i < 4; i++)
                {
                    Vector3 c = new Vector3((i & 1) == 0 ? b.min.x : b.max.x, from.y, (i & 2) == 0 ? b.min.z : b.max.z) - from;
                    ext = Mathf.Max(ext, Vector3.Dot(c, along * sign));
                }
                Vector3 past = from + along * sign * (ext + 1.6f);
                return Vector3.Distance(from, past) + Vector3.Distance(past, goal);
            }
            return Path(1f) <= Path(-1f) ? 1f : -1f;
        }

        static bool SlideIgnore(Collider c)
        {
            if (c == null || c.isTrigger) return true;
            return c.GetComponentInParent<PlayerController>() != null || c.GetComponentInParent<Pedestrian>() != null
                || c.GetComponentInParent<Officer>() != null;
        }

        // ---------- running into things (TRV-02) ----------
        /// <summary>Running at something solid cuts the stride within this long.</summary>
        public const float BumpAfter = 0.06f, BumpSeconds = 0.45f;
        float m_blockedFor, m_bumpUntil, m_bumpPushUntil;
        /// <summary>How many times the player has run into something and been stopped (tests).</summary>
        public int Bumps { get; private set; }
        public bool Bumped => Time.time < m_bumpUntil;

        /// <summary>Compares the pace asked for with the ground actually covered: a blocked runner stops pumping his legs
        /// and, at a run, takes a bump (the trunk rocks back, a step recoils, the camera jolts).</summary>
        void TrackBlocked(float actual, float dt, bool planted, float headOn, ref float shown)
        {
            bool blocked = !planted && m_groundSpeed > 0.5f && actual < m_groundSpeed * 0.4f && m_controller.isGrounded && m_takeoff < 0f;
            m_blockedFor = blocked ? m_blockedFor + dt : 0f;
            if (!blocked) return;
            // the legs follow the ground that is really being covered, not the pace being asked for
            shown = Mathf.Min(shown, actual + 0.2f);
            // a glance along a shop front or awning post is not a bump (San Andreas only rocks back on a head-on hit)
            if (m_groundSpeed > 3.5f && m_blockedFor >= BumpAfter && Time.time >= m_bumpUntil && headOn > 0.6f)
            {
                Bumps++;
                m_groundSpeed = 0f; m_burst = 0f; Sprinting = false;
                m_bumpUntil = Time.time + BumpSeconds;
                m_bumpPushUntil = Time.time + 0.14f;
                shown = 0f;
                if (Body != null) Body.PlayBump();
                if (Game.Instance != null && Game.Instance.Rig != null) Game.Instance.Rig.Jolt(0.9f);
                Sfx.Play(Sfx.Land, 0.5f);
            }
            else if (Time.time < m_bumpUntil) shown = 0f;
        }

        // ---------- winded (TRV-03): San Andreas stops him dead with his hands on his hips ----------
        public const float TiredSeconds = 3.6f, TiredLocked = 1.2f;
        bool m_tired;
        float m_tiredT;
        /// <summary>True during the winded pose after a sprint ran out of breath: stands panting, sprint and jump ignored.</summary>
        public bool Tired => m_tired;
        public float TiredTime => m_tired ? m_tiredT : 0f;

        void BeginTired()
        {
            if (m_tired) return;
            m_tired = true; m_tiredT = 0f;
        }

        void UpdateTired(float stick, ref float target, float dt)
        {
            if (!m_tired)
            {
                if (Body != null && Body.WindedPose > 0f) Body.SetWinded(0f);
                return;
            }
            m_tiredT += dt;
            Sprinting = false; m_burst = 0f;
            // the first moments are a gasp; after that pushing the stick walks off (the jog cap stays until breath is back over 30%)
            bool leave = m_tiredT >= TiredSeconds || (m_tiredT >= TiredLocked && stick > 0.5f);
            if (leave) { m_tired = false; if (Body != null) Body.SetWinded(0f); return; }
            target = 0f;
            if (stick < 0.05f) Breath = Mathf.Min(1f, Breath + dt * 0.2f);   // (with the stick pushed, TargetSpeed already gives it back)
            if (m_winded && Breath > 0.3f) m_winded = false;
            if (Body != null) Body.SetWinded(1f);
        }

        // ---------- jumps and falls (TRV-06, TRV-07) ----------
        public const float TakeoffSeconds = 0.09f;
        /// <summary>Health lost per metre fallen beyond the first, so about 14 m kills from full health.</summary>
        public const float FallFreeMetres = 1.2f, FallDamagePerMetre = 7.7f, TumbleDrop = 4.5f;
        float m_takeoff = -1f, m_airPeak, m_lastY;
        /// <summary>The drop of the last landing in metres, the health it cost, and whether it was a hard landing (tests).</summary>
        public float LastDrop { get; private set; }
        public float LastFallDamage { get; private set; }
        public bool LastLandingHard { get; private set; }
        public int Landings { get; private set; }

        void TrackFall(bool grounded, float fallSpeed)
        {
            float y = transform.position.y;
            if (Mathf.Abs(y - m_lastY) > 3.5f && Time.deltaTime < 0.2f) m_airPeak = y;   // a teleport, not a fall
            m_lastY = y;
            if (grounded)
            {
                if (!m_wasGrounded && m_airPeak - y > 0.7f) Land(m_airPeak - y);
                if (Body != null && Body.Tumbling) Body.SetTumble(0f);
                if (Body != null && Body.DivePose > 0f) Body.SetDive(0f);
                m_airPeak = y;
                return;
            }
            m_airPeak = Mathf.Max(m_airPeak, y);
            // over water from a height (a pier, a bridge): a dive, arms overhead, head first; no damage
            float? surface = Water.Surface(transform.position);
            bool overWater = surface.HasValue && y > surface.Value + 0.6f && m_airPeak - y > 1.2f && fallSpeed < -3.5f;
            if (Body != null) Body.SetDive(overWater ? 1f : 0f);
            // a long fall: the pose is dropped and the body tumbles for the rest of the way down
            if (Body != null && !overWater && m_airPeak - y > TumbleDrop && fallSpeed < -9f && !Body.Tumbling)
                Body.SetTumble(300f);
        }

        void Land(float drop)
        {
            Landings++;
            LastDrop = drop;
            LastFallDamage = Mathf.Max(0f, drop - FallFreeMetres) * FallDamagePerMetre;
            LastLandingHard = drop >= 1.5f;
            if (Body != null) { Body.SetTumble(0f); Body.PlayLanding(LastLandingHard); }
            if (LastFallDamage > 0f)
            {
                health -= LastFallDamage;
                if (health <= 0f) { LastHit = transform.forward * 1.5f + Vector3.down * 1f; if (Body != null) Body.SnapUpright(); }   // crumples where he falls, no balloon
                Sfx.Play(Sfx.Crash, Mathf.Clamp01(0.3f + LastFallDamage / 80f));
            }
            if (Game.Instance != null && Game.Instance.Rig != null && drop > 1.5f) Game.Instance.Rig.Jolt(Mathf.Clamp(drop * 0.25f, 0.4f, 2.5f));
            if (drop >= 1.5f) m_bumpUntil = Mathf.Max(m_bumpUntil, Time.time + Mathf.Clamp(drop * 0.05f, 0.1f, 0.4f));   // a beat of recovery
        }

        void Move()
        {
            float dt = Time.deltaTime;
            Vector2 input = GameInput.Move;
            Quaternion yaw = Quaternion.Euler(0f, lookYaw, 0f);
            Vector3 dir = yaw * new Vector3(input.x, 0f, input.y);
            float stick = Mathf.Min(1f, dir.magnitude);
            if (dir.sqrMagnitude > 1f)
                dir.Normalize();

            bool sprintHeld = GameInput.Sprint;
            bool sprintPressed = sprintHeld && !m_sprintWas;
            m_sprintWas = sprintHeld;

            if (Fists == null) Fists = GetComponent<Melee>();
            bool locked = Fists != null && Fists.LockedOn;
            bool committed = Fists != null && Fists.Attacking;

            float target;
            if (committed) target = 0f;                                    // a swing plants the feet
            else if (locked) target = stick < 0.05f ? 0f : CharacterKit.WalkClipSpeed * 1.1f;   // circling in a fighting stance
            else target = TargetSpeed(stick, sprintHeld, sprintPressed && (Fists == null || !Fists.WantsKick), dt);
            if (committed || locked) { Sprinting = false; Breath = Mathf.Min(1f, Breath + dt * 0.2f); }
            UpdateTired(stick, ref target, dt);
            if (Time.time < m_bumpUntil) target = Mathf.Min(target, 1.2f);

            m_stickDir = dir;
            if (locked || committed) m_skirtUntil = -1f;
            else dir = SkirtSteer(dir, dt);
            Vector3 forward = transform.forward;
            if (dir.sqrMagnitude > 0.0025f && !locked && !committed)
            {
                // turn toward the stick. A sharp change turns the body into the new heading (San Andreas) without
                // a dead stop: a 90° cut keeps SharpTurnKeep of the pace in an arc; an about-face sheds more.
                // The planted foot must not skate (trav7: 2.5 m/s slide at 90°+ off).
                float off = Vector3.Angle(forward, dir);
                float keep = off <= 90f
                    ? Mathf.Lerp(1f, SharpTurnKeep, Mathf.InverseLerp(35f, 90f, off))
                    : Mathf.Lerp(SharpTurnKeep, 0.15f, Mathf.InverseLerp(90f, 160f, off));
                target *= keep;
                float rate = m_groundSpeed < CharacterKit.RunClipSpeed
                    ? Mathf.Lerp(WalkTurn, JogTurn, Mathf.InverseLerp(CharacterKit.WalkClipSpeed, CharacterKit.RunClipSpeed, m_groundSpeed))
                    : Mathf.Lerp(JogTurn, SprintTurn, Mathf.InverseLerp(CharacterKit.RunClipSpeed, sprintSpeed, m_groundSpeed));
                if (off > 45f)
                    rate = Mathf.Lerp(rate, PivotTurn, Mathf.InverseLerp(45f, 90f, off));
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(dir), rate * dt);
            }
            else if (locked && Fists.Target != null)
            {
                Vector3 to = Fists.Target.Root.position - transform.position;
                to.y = 0f;
                if (to.sqrMagnitude > 0.01f)
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to), 720f * dt);
            }

            m_groundSpeed = Mathf.MoveTowards(m_groundSpeed, target, (target > m_groundSpeed ? Accel : Decel) * dt);
            // moving the way the body faces (or, locked on, the way the stick points while facing the target)
            Vector3 heading = locked && dir.sqrMagnitude > 0.0025f ? dir.normalized : transform.forward;

            if (m_controller.isGrounded)
            {
                m_verticalSpeed = -1f;
                if (m_takeoff >= 0f)
                {
                    // the knee comes up and the arms swing before the feet leave the ground
                    m_takeoff -= dt;
                    if (Body != null) Body.SetTakeoff(1f);
                    if (m_takeoff < 0f)
                    {
                        m_verticalSpeed = jumpSpeed;
                        if (Body != null) Body.SetTakeoff(0f);
                    }
                }
                else if (GameInput.JumpDown && !locked && !m_tired)
                {
                    m_takeoff = TakeoffSeconds;
                    if (Body != null) Body.SetTakeoff(1f);
                }
            }
            else
            {
                if (m_takeoff >= 0f) { m_takeoff = -1f; if (Body != null) Body.SetTakeoff(0f); }
                m_verticalSpeed -= gravity * dt;
            }

            float fallSpeed = m_verticalSpeed;
            Vector3 velocity = heading * m_groundSpeed + Vector3.up * m_verticalSpeed;
            if (Time.time < m_bumpPushUntil) velocity += -transform.forward * 1.6f;
            Vector3 before = transform.position;
            m_controller.Move(velocity * dt);
            float headOn = 1f;
            Vector3 wantFlat = heading; wantFlat.y = 0f;
            Vector3 slid = SlideAlong(wantFlat, Mathf.Max(m_groundSpeed, 2.2f), dt, out headOn);
            if (slid.sqrMagnitude > 0.0001f && !locked && !committed)
            {
                Vector3 alongH = slid; alongH.y = 0f;
                if (alongH.sqrMagnitude > 0.0001f)
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(alongH.normalized), 520f * dt);
            }
            Vector3 moved = transform.position - before; moved.y = 0f;
            float actualSpeed = dt > 0f ? moved.magnitude / dt : 0f;
            float shownSpeed = m_groundSpeed;
            TrackBlocked(actualSpeed, dt, locked || committed, headOn, ref shownSpeed);
            // a blocked walk should idle or shuffle at the speed really covered, never a T-pose or a full run into the wall
            if (headOn > 0.45f && actualSpeed < m_groundSpeed * 0.5f)
                shownSpeed = Mathf.Min(shownSpeed, Mathf.Max(actualSpeed, slid.sqrMagnitude > 0.0001f ? 1.6f : 0f));

            // footsteps while moving on the ground, and a thump when landing
            bool grounded = m_controller.isGrounded
                || (m_verticalSpeed > -2.5f && Physics.Raycast(transform.position + Vector3.up * 0.25f, Vector3.down, 0.55f, ~0, QueryTriggerInteraction.Ignore));
            if (grounded && !m_wasGrounded && fallSpeed < -4f)
                Sfx.PlayAt("Footsteps/Land", transform.position, 0.6f);
            TrackFall(grounded, fallSpeed);
            m_wasGrounded = grounded;

            if (Body != null)
                Body.SetMotion(shownSpeed, grounded);

            if (grounded && m_groundSpeed > 0.5f)
            {
                m_stepTimer += dt;
                bool fast = m_groundSpeed > CharacterKit.RunClipSpeed + 0.3f;
                float interval = fast ? 0.27f : m_groundSpeed > 3f ? 0.36f : 0.5f;
                if (m_stepTimer >= interval)
                {
                    m_stepTimer = 0f;
                    Sfx.PlayStep(fast ? 0.45f : 0.32f, transform.position, true);
                }
            }
            else
            {
                m_stepTimer = 0.3f;   // first step comes quickly after starting to move
            }
        }

        /// <summary>Walk (or run) to the driver's door, open it, climb in, close it.</summary>
        public void BeginEnter(Car car) => BeginEnter(car, Car.DriverSide);

        /// <summary>
        /// San Andreas-style entry by one front door (Car.DriverSide or Car.PassengerSide): go round to the
        /// door, try the handle (a locked car stays shut), open it, drag out anyone in the driver's seat,
        /// climb in, close it, and slide across from the passenger's seat. Bikes and quads are mounted from
        /// the nearer side; a rider is shoved off first.
        /// </summary>
        public void BeginEnter(Car car, int side)
        {
            if (!Busy && CurrentCar == null && car != null && car.Driver == null && !car.Flooded && (Swim == null || !Swim.Swimming))
                StartCoroutine(EnterRoutine(car, side));
        }

        /// <summary>Open the door, climb out, close it; at speed, dive out and tumble.</summary>
        public void BeginExit()
        {
            if (Busy || CurrentCar == null)
                return;
            if (Mathf.Abs(CurrentCar.Speed) > BailOutSpeed)
                StartCoroutine(BailOutRoutine());
            else
                StartCoroutine(ExitRoutine());
        }

        /// <summary>Faster than this (m/s), getting out means diving out of the moving car.</summary>
        public const float BailOutSpeed = 6f;

        /// <summary>Tries at a locked car's handle, and when the last one was.</summary>
        public int LockedTries { get; private set; }
        public float LockedAt { get; private set; } = -100f;
        /// <summary>Bail-outs from a moving car: when, and how fast it was going.</summary>
        public float BailedAt { get; private set; } = -100f;
        public float BailedSpeed { get; private set; }
        /// <summary>How far over the body is rolled right now (0 upright; it tumbles after a bail-out).</summary>
        public float TumbleAngle => m_visual != null ? Quaternion.Angle(m_visual.localRotation, Quaternion.identity) : 0f;
        /// <summary>Carjackings (drivers dragged out, riders knocked off), and the last one's details.</summary>
        public int Jacks { get; private set; }
        public float JackedAt { get; private set; } = -100f;
        public bool LastJackWitnessed { get; private set; }
        public Occupant LastJacked { get; private set; }
        /// <summary>The door used last to get in, and whether we slid across from the passenger's seat.</summary>
        public int EnteredSide { get; private set; }
        public bool Shuffled { get; private set; }

        IEnumerator Glide(System.Func<Vector3> target, System.Func<Quaternion> facing, float seconds)
        {
            Vector3 fromPos = transform.position;
            Quaternion fromRot = transform.rotation;
            Vector3 prev = fromPos;
            for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(seconds, 0.01f))
            {
                float k = Mathf.SmoothStep(0f, 1f, t);
                Vector3 want = Vector3.Lerp(fromPos, target(), k);
                Vector3 flat = want - prev; flat.y = 0f;
                float cap = DoorFollowSpeed * Mathf.Max(Time.deltaTime, 1e-4f);
                if (flat.magnitude > cap) want = prev + flat.normalized * cap + Vector3.up * (want.y - prev.y);
                transform.SetPositionAndRotation(want, Quaternion.Slerp(fromRot, facing(), k));
                prev = want;
                yield return null;
            }
            transform.SetPositionAndRotation(target(), facing());
        }

        /// <summary>Runs (walks when close) to a moving point, turning to face the way we go. A waypoint on the way
        /// (slowNear false) is passed at full pace within arrive metres instead of slowing to a walk for it.</summary>
        /// <summary>Door-route follow is capped at a jog (5.7 m/s). A longer first frame must not snap past that.</summary>
        const float DoorFollowSpeed = CharacterKit.RunClipSpeed;   // 5.7, the jog

        IEnumerator RunTo(System.Func<Vector3> target, float timeout, float arrive = 0.12f, bool slowNear = true, System.Func<Quaternion> faceNear = null, System.Action nearHook = null, float hookDist = 0.45f)
        {
            bool hooked = false;
            // the pace ramps with the controller's own Accel/Decel from whatever the body is doing now: stepping straight from standing
            // to the full jog put the animator's Speed at 2 in one frame and the pelvis turned 7.5 deg in 20 ms (the first frame of
            // every door route that started from a stand)
            float shown = Body != null ? Body.Speed : 0f;
            for (float t = 0f; t < timeout; t += Time.deltaTime)
            {
                Vector3 to = target() - transform.position;
                to.y = 0f;
                float d = to.magnitude;
                if (d < arrive) break;
                float goal = d > 2.5f || !slowNear ? DoorFollowSpeed : 3.2f;
                // gather: ease down to a short stride over the last metre (SA: the run shortens into the door, it does not stop dead)
                if (slowNear && faceNear != null && d < 1.1f) goal = Mathf.Lerp(1.1f, 3.2f, Mathf.SmoothStep(0f, 1f, (d - 0.15f) / 0.95f));
                if (nearHook != null && !hooked && d < hookDist) { hooked = true; nearHook(); }
                float dt = Mathf.Max(Time.deltaTime, 1e-4f);
                shown = Mathf.MoveTowards(shown, goal, (goal > shown ? Accel : Decel) * dt);
                float speed = shown;
                Vector3 p = transform.position + to / d * Mathf.Min(d, speed * dt);
                p.y = Mathf.Lerp(p.y, target().y, Mathf.Min(1f, dt * 8f));
                transform.position = p;
                Quaternion aim = Quaternion.LookRotation(to / d);
                // a slight turn toward the door as the feet gather: up to 60% of the way round to facing it
                if (slowNear && faceNear != null && d < 1.1f) aim = Quaternion.Slerp(aim, faceNear(), 0.6f * (1f - Mathf.SmoothStep(0f, 1f, (d - 0.15f) / 0.95f)));
                transform.rotation = Quaternion.RotateTowards(transform.rotation, aim, 360f * dt);
                Body.SetMotion(speed, true);
                yield return null;
            }
            if (slowNear) Body.SetMotion(0f, true);
        }

        /// <summary>Does the segment a-b (car-local x, z) cross the open rectangle |x| less than half.x, |z| less than half.y?</summary>
        static bool SegmentCrosses(Vector2 a, Vector2 b, Vector2 half)
        {
            Vector2 d = b - a;
            float t0 = 0f, t1 = 1f;
            for (int i = 0; i < 2; i++)
            {
                if (Mathf.Abs(d[i]) < 1e-6f)
                {
                    if (a[i] <= -half[i] || a[i] >= half[i]) return false;
                    continue;
                }
                float ta = (-half[i] - a[i]) / d[i], tb = (half[i] - a[i]) / d[i];
                if (ta > tb) { float sw = ta; ta = tb; tb = sw; }
                t0 = Mathf.Max(t0, ta);
                t1 = Mathf.Min(t1, tb);
                if (t0 >= t1 - 1e-4f) return false;
            }
            return true;
        }

        /// <summary>
        /// The way to a car's door that stays out of the car: nothing (go straight) when the line to the stand spot clears the shell,
        /// else the corners of a box 0.85 m out from it, the shorter way round (one, two or three corners). Points are in the world.
        /// A straight line from the bonnet, the boot or a far corner used to cut through the body (the player ran through the car).
        /// </summary>
        public static List<Vector3> DoorRoute(Car car, Vector3 from, int side)
        {
            var route = new List<Vector3>();
            Vector3 size = car.Size.sqrMagnitude > 0.01f ? car.Size : new Vector3(2f, 1.5f, 4.5f);
            Vector2 half = new Vector2(size.x * 0.5f + 0.32f, size.z * 0.5f + 0.32f);
            Vector2 far = new Vector2(size.x * 0.5f + 0.85f, size.z * 0.5f + 0.85f);
            Vector3 pl = car.transform.InverseTransformPoint(from);
            Vector3 gl = car.transform.InverseTransformPoint(car.ExitPositionOf(side));
            Vector2 p = new Vector2(pl.x, pl.z), g = new Vector2(gl.x, gl.z);
            bool Inside(Vector2 v) => Mathf.Abs(v.x) < half.x && Mathf.Abs(v.y) < half.y;
            if (Inside(p) || Inside(g) || !SegmentCrosses(p, g, half)) return route;
            Vector2[] c = { new Vector2(far.x, far.y), new Vector2(far.x, -far.y), new Vector2(-far.x, -far.y), new Vector2(-far.x, far.y) };
            float best = float.MaxValue;
            int[] bestIdx = null;
            for (int start = 0; start < 4; start++)
                for (int dir = -1; dir <= 1; dir += 2)
                    for (int n = 1; n <= 3; n++)
                    {
                        var idx = new int[n];
                        for (int k = 0; k < n; k++) idx[k] = ((start + dir * k) % 4 + 4) % 4;
                        float len = 0f;
                        bool clear = true;
                        Vector2 prev = p;
                        for (int k = 0; k < n && clear; k++)
                        {
                            clear = !SegmentCrosses(prev, c[idx[k]], half);
                            len += Vector2.Distance(prev, c[idx[k]]);
                            prev = c[idx[k]];
                        }
                        if (clear) { clear = !SegmentCrosses(prev, g, half); len += Vector2.Distance(prev, g); }
                        if (clear && len < best) { best = len; bestIdx = idx; }
                    }
            if (bestIdx != null)
                foreach (int i in bestIdx)
                    route.Add(car.transform.TransformPoint(new Vector3(c[i].x, pl.y, c[i].y)));
            return route;
        }

        /// <summary>Goes round the car (not through it) to where we stand to use a door.</summary>
        IEnumerator GoToDoor(Car car, int side)
        {
            List<Vector3> route = DoorRoute(car, transform.position, side);
            for (int i = 0; i < route.Count; i++)
            {
                Vector3 via = route[i];
                yield return RunTo(() => via, 2.5f, 0.45f, false);
            }
            // the reach begins as the feet plant (last ~0.4 m of the gather), not after a straight jog has stopped
            bool reach = car.HasDoorOn(side) && car.Spec != null && !car.Spec.riderVisible && !car.Locked && car.Driver == null && !car.Wrecked;
            yield return RunTo(() => car.ExitPositionOf(side), 3f, 0.12f, true, () => FacingDoor(car, side),
                reach ? (System.Action)(() => Body.SetReach(car.HandlePosition(side), 1f, true)) : null);
        }

        /// <summary>
        /// Sit down into the seat from the sill: the body goes in over the sill first, the hips then lower onto the seat with a small
        /// settle bounce, the outside leg is lifted and swung in after, and the free hand moves from the roof edge to the wheel.
        /// <paramref name="startClose"/> runs once the hips are at the seat so the door shuts as the body settles.
        /// </summary>
        IEnumerator SitDown(Car car, Vector3 fromLocal, Vector3 toLocal, float seconds, bool outsideRight, float sgn, Vector3 frameL, System.Func<Vector3> wheelHand, System.Action startClose)
        {
            Vector3 prev = transform.position;
            Quaternion fromRot = transform.rotation;
            bool closed = false;
            for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(seconds, 0.01f))
            {
                float kh = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.7f));          // in over the sill first
                float kv = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.1f) / 0.9f)); // then the hips lower
                Vector3 local = Vector3.Lerp(fromLocal, toLocal, kh);
                local.y = Mathf.Lerp(fromLocal.y, toLocal.y, kv);
                float s = Mathf.Clamp01((t - 0.55f) / 0.45f);
                local.y -= 0.03f * Mathf.Sin(s * Mathf.PI) * (1f - 0.4f * s);           // settle: a few cm lower, then up onto the cushion
                Vector3 want = car.transform.TransformPoint(local);
                Vector3 flat = want - prev; flat.y = 0f;
                float cap = DoorFollowSpeed * Mathf.Max(Time.deltaTime, 1e-4f);
                if (flat.magnitude > cap) want = prev + flat.normalized * cap + Vector3.up * (want.y - prev.y);
                transform.SetPositionAndRotation(want, Quaternion.Slerp(fromRot, car.transform.rotation, kh));
                // outside leg: lifted and swung in during the first 70%, then left to the seated pose
                Vector3 inboard = -car.transform.right * sgn;
                if (t < 0.75f) Body.SetOutsideSwing(1f, outsideRight, Mathf.Clamp01(t / 0.75f), inboard);
                else Body.ClearOutsideSwing();
                // free hand: frame -> wheel
                Vector3 hand = Vector3.Lerp(car.transform.TransformPoint(frameL), wheelHand(), Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.3f) / 0.7f)));
                Body.SetSupport(hand, 1f);
                if (!closed && kh > 0.97f && t > 0.7f) { closed = true; startClose(); }
                prev = want;
                yield return null;
            }
            transform.SetPositionAndRotation(car.transform.TransformPoint(toLocal), car.transform.rotation);
            Body.SetSupport(wheelHand(), 1f);
            if (!closed) startClose();
        }

        /// <summary>Moves along a line in the car's own frame (so it follows the car), turning as it goes.</summary>
        IEnumerator Climb(Car car, Vector3 fromLocal, Vector3 toLocal, Quaternion fromRot, System.Func<Quaternion> toRot, float seconds, bool stepIn = false, bool rightFoot = true)
        {
            Vector3 prev = transform.position;
            for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(seconds, 0.01f))
            {
                float k = Mathf.SmoothStep(0f, 1f, t);
                Vector3 want = car.transform.TransformPoint(Vector3.Lerp(fromLocal, toLocal, k));
                // never cover more than a jog-step in one frame, even if the frame hitch is long
                Vector3 flat = want - prev; flat.y = 0f;
                float cap = DoorFollowSpeed * Mathf.Max(Time.deltaTime, 1e-4f);
                if (flat.magnitude > cap) want = prev + flat.normalized * cap + Vector3.up * (want.y - prev.y);
                transform.SetPositionAndRotation(want, Quaternion.Slerp(fromRot, toRot(), k));
                if (stepIn) Body.SetStepIn(1f, rightFoot, Mathf.Clamp01(t));
                prev = want;
                yield return null;
            }
            transform.SetPositionAndRotation(car.transform.TransformPoint(toLocal), toRot());
            if (stepIn) Body.SetStepIn(1f, rightFoot, 1f);
        }

        Quaternion FacingDoor(Car car, int side) => Quaternion.LookRotation(car.transform.right * (side == Car.DriverSide ? 1f : -1f), Vector3.up);
        /// <summary>
        /// Stand 0.40 m outboard of the door plane (the handle sits 0.02 m outside the door, so 0.38 m from the handle)
        /// with a small offset toward the hinge. No root pitch: SA reaches from a mostly upright stance. Does not move the handle.
        /// </summary>
        static Vector3 HandleStand(Car car, int side)
        {
            Vector3 handle = car.HandlePosition(side);
            Vector3 outboard = -car.transform.right * (side == Car.DriverSide ? 1f : -1f);
            Vector3 at = handle + outboard * 0.38f + car.transform.forward * 0.16f;
            return Occupant.Grounded(at + Vector3.up * 0.5f);
        }

        IEnumerator WaitPose(System.Func<float> value, float until, float timeout)
        {
            for (float w = 0f; w < timeout; w += Time.deltaTime)
            {
                if (value() >= until) yield break;
                yield return null;
            }
        }

        void ReportJack(Car car, Occupant victim)
        {
            Jacks++;
            JackedAt = Time.time;
            LastJacked = victim;
            LastJackWitnessed = Occupant.CopSees(car.transform.position, out _);
            if (LastJackWitnessed)
            {
                PlayerState me = PlayerState.Of(this);
                if (me != null)
                    me.AddHeat("Carjacking", 1);
            }
        }

        IEnumerator EnterRoutine(Car car, int side)
        {
            Busy = true;
            Shuffled = false;
            m_controller.enabled = false;
            bool astride = car.Spec != null && car.Spec.riderVisible;
            if (astride || !car.HasDoorOn(side))
            {
                // no door: get on from whichever side is nearer
                if (astride)
                    side = car.transform.InverseTransformPoint(transform.position).x > 0f ? Car.PassengerSide : Car.DriverSide;
            }

            yield return GoToDoor(car, side);
            yield return Glide(() => car.ExitPositionOf(side), () => FacingDoor(car, side), 0.05f);

            if (car.Driver != null || car.Wrecked)
            {
                Finish(false);
                yield break;
            }

            if (car.Locked && !astride)
            {
                // try the handle: it rattles and stays shut
                LockedTries++;
                LockedAt = Time.time;
                Body.SetAim(0.6f);
                for (int i = 0; i < 2; i++)
                {
                    Sfx.PlayAt("Vehicles/DoorOpen", car.HandlePosition(Car.DriverSide), 0.25f, 1.3f);   // the handle rattles
                    yield return new WaitForSeconds(0.28f);
                }
                Body.SetAim(0f);
                if (Game.Instance != null && Game.Instance.Hud != null && PlayerState.Of(this) == PlayerState.Local)
                    Game.Instance.Hud.Toast("It's locked", 2f);
                Finish(false);
                yield break;
            }

            Occupant npc = car.NpcDriver;
            if (astride)
            {
                if (npc != null)
                {
                    // shove the rider off the far side
                    Body.SetAim(1f);
                    yield return new WaitForSeconds(0.2f);
                    npc.Throw(this, car.transform.right * (side == Car.DriverSide ? 1f : -1f));
                    ReportJack(car, npc);
                    yield return new WaitForSeconds(0.25f);
                    Body.SetAim(0f);
                }
                Body.SetRide(1f, 0f, 0f, car.Spec.riderLean);
                yield return Glide(() => car.SeatPosition, () => car.transform.rotation, 0.42f);
                EnteredSide = side;
                EnterCar(car);
                Finish(true);
                yield break;
            }

            if (car.HasDoorOn(side))
            {
                // start the reach as we step in so the 0.25 s fade is done before the door opens (palm check still reads that frame)
                Body.SetReach(car.HandlePosition(side), 1f, true);
                // open as soon as the palm has settled (the 0.2 m check still reads that frame); do not wait out a fixed glide
                bool opened = false;
                Vector3 prev = transform.position;
                for (float t = 0f; t < 0.22f; t += Time.deltaTime)
                {
                    Vector3 want = HandleStand(car, side);
                    Vector3 flat = want - prev; flat.y = 0f;
                    float cap = DoorFollowSpeed * Mathf.Max(Time.deltaTime, 1e-4f);
                    if (flat.magnitude > cap) want = prev + flat.normalized * cap + Vector3.up * (want.y - prev.y);
                    float k = Mathf.Clamp01(t / 0.13f);
                    transform.SetPositionAndRotation(want, Quaternion.Slerp(transform.rotation, FacingDoor(car, side), k));
                    prev = want;
                    if (!opened && Body.ReachPose >= 0.98f) { car.SetDoor(side, true); opened = true; break; }
                    yield return null;
                }
                if (!opened)
                {
                    yield return WaitPose(() => Body.ReachPose, 0.98f, 0.25f);
                    car.SetDoor(side, true);
                }
            }
            if (!car.HasDoorOn(side))
                car.SetDoor(side, true);
            // step back into the gap behind the opening door so the swinging rear edge does not pass through the body
            // (the hand lets go of the handle and the head starts to duck while stepping back: one overlapping motion)
            Body.ClearReach();
            if (car.HasDoorOn(side))
            {
                Body.SetDuck(1f);
                yield return Glide(() => Occupant.Grounded(car.ExitPositionOf(side) + Vector3.up * 0.5f), () => FacingDoor(car, side), 0.22f);
            }
            for (float w = 0f; w < 0.5f && car.HasDoorOn(side) && car.DoorAngleOf(side) < Car.DoorOpenAngle * 0.8f; w += Time.deltaTime)
                yield return null;
            if (!car.HasDoorOn(side))
                yield return new WaitForSeconds(0.25f);

            npc = car.NpcDriver;
            if (npc != null)
            {
                if (side == Car.DriverSide)
                {
                    // the carjack: reach in, haul the driver out and throw them down
                    Body.SetAim(1f);
                    ReportJack(car, npc);
                    Sfx.PlayAt("Voice/Jacker", transform.position + Vector3.up * 1.6f, 0.9f);
                    npc.BeDraggedOut(this, 0.6f);
                    yield return Glide(() => car.ExitPositionOf(side) - car.transform.right * 0.35f + car.transform.forward * 0.25f, () => FacingDoor(car, side), 0.6f);
                    Body.SetAim(0f);
                    yield return Glide(() => car.ExitPositionOf(side), () => FacingDoor(car, side), 0.2f);
                }
                else
                {
                    // in by the passenger's door: the driver panics and runs out of the other side
                    ReportJack(car, npc);
                    npc.Say("Voice/Flee", true);
                    npc.Scram(this);
                    for (float w = 0f; w < 1.6f && car.NpcDriver == npc; w += Time.deltaTime)
                        yield return null;
                }
            }

            // climb in: step up to the sill (walking, turning toward the seat), then sit down into the seat
            Vector3 standL = car.transform.InverseTransformPoint(transform.position);
            Vector3 seatL = car.transform.InverseTransformPoint(car.SeatPositionOf(side)) + Vector3.up * Occupant.SeatLift;
            float halfW = (car.Size.x > 0.1f ? car.Size.x : 2f) * 0.5f;
            // duck under the roof as we step in (SA: the head goes under the roof line, not standing up on the sill)
            Vector3 sillL = new Vector3(Mathf.Sign(standL.x) * (halfW - 0.08f), Mathf.Lerp(standL.y, seatL.y, 0.55f), seatL.z);
            Body.SetMotion(1.6f, true);
            bool rightFoot = side == Car.DriverSide;
            // the duck was started with the step back (0.25 s fade, so the trunk does not fold 28 deg in one frame: the after6 dive)
            Body.SetDuck(1f);
            // SA style: the free left hand steadies on the roof edge / door frame, the inside foot plants in the footwell
            float sgn = Mathf.Sign(standL.x);
            float roofY = Mathf.Min(standL.y + 1.32f, car.Size.y > 0.5f ? car.Size.y - 0.08f : standL.y + 1.32f);
            Vector3 frameL = new Vector3(sgn * (halfW - 0.05f), roofY, seatL.z + 0.3f);
            Body.SetSupport(car.transform.TransformPoint(frameL), 1f);
            Vector3 footwellL = new Vector3(sgn * (halfW * 0.45f), seatL.y, seatL.z + 0.28f);
            Body.SetStepInFoot(car.transform.TransformPoint(footwellL));
            // stay mostly door-facing on the sill step (SA: upright-ish, inside leg over the sill, head ducked under the roof)
            yield return Climb(car, standL, sillL, transform.rotation, () => Quaternion.Slerp(FacingDoor(car, side), car.transform.rotation, 0.25f), 0.38f, true, rightFoot);
            Body.ClearStepIn();
            Body.ClearStepInFoot();
            Body.SetMotion(0f, true);
            Body.SetSeated(1f);
            // hips lower onto the seat with a settle bounce, the outside leg swings in after, the free hand moves from the frame to the wheel
            bool closing = false;
            Vector3 wheelHand = car.HasCabin && car.CabinGripL != null ? car.CabinGripL.position : car.transform.TransformPoint(frameL);
            yield return SitDown(car, sillL, seatL, 0.45f, !rightFoot, sgn, frameL, () => wheelHand,
                () => { if (!closing) { closing = true; if (npc != null) car.SlamDoor(side); else car.SetDoor(side, false); } });
            Body.ClearDuck();
            Body.ClearOutsideSwing();
            // do not IK the hand to the closed-door handle: that pulled the arm through the door skin (after6 seated still)
            if (!closing) { if (npc != null) car.SlamDoor(side); else car.SetDoor(side, false); }   // (a getaway: the door is slammed)
            EnteredSide = side;
            if (side != Car.DriverSide)
            {
                // slide across to the wheel
                yield return new WaitForSeconds(0.1f);
                yield return Glide(() => car.SeatPosition + car.transform.up * Occupant.SeatLift, () => car.transform.rotation, 0.45f);
                Shuffled = true;
            }
            for (float w = 0f; w < 0.5f && car.DoorAngleOf(side) > 2f; w += Time.deltaTime)
                yield return null;
            Body.ClearReach();
            yield return new WaitForSeconds(0.12f);   // a beat in the seat with the door shut before the drive camera takes over
            Body.ClearSupport();
            if (car.Driver != null || car.NpcDriver != null)
            {
                Body.SetSeated(0f);
                transform.position = car.ExitPositionOf(side);
                Finish(false);
                yield break;
            }
            EnterCar(car);
            Finish(true);
        }

        void Finish(bool seated)
        {
            Body.ClearReach();
            Body.ClearSupport();
            Body.ClearOutsideSwing();
            Body.ClearStepInFoot();
            Body.ClearStepIn();
            Body.ClearDuck();
            Body.SetMotion(0f, true);
            Body.SetAim(0f);
            if (!seated)
            {
                Body.SetSeated(0f);
                m_verticalSpeed = 0f;
                m_controller.enabled = true;
            }
            Busy = false;
        }

        IEnumerator ExitRoutine()
        {
            Busy = true;
            Car car = CurrentCar;

            car.SetDoor(true);
            yield return new WaitForSeconds(0.28f);

            // appear in the seat, then climb out and stand up
            CurrentCar = null;
            car.SetDriver(null);
            m_controller.enabled = false;
            transform.SetPositionAndRotation(car.SeatPosition, car.transform.rotation);
            m_visual.gameObject.SetActive(true);
            Body.SetSeated(0f);
            Body.SetRide(0f);
            Body.SetRideTargets(null, null, null, null, null);
            Body.SetMotion(2f, true);
            yield return Glide(() => car.ExitPosition, () => Quaternion.LookRotation(-car.transform.right), 0.45f);
            Body.SetMotion(0f, true);

            car.SetDoor(false);
            m_verticalSpeed = 0f;
            m_controller.enabled = true;
            Busy = false;
        }

        /// <summary>Diving out of a moving car: the door flies open, we roll along the road, the car rolls on.</summary>
        IEnumerator BailOutRoutine()
        {
            Busy = true;
            Car car = CurrentCar;
            bool astride = car.Spec != null && car.Spec.riderVisible;
            Vector3 velocity = car.Body != null ? car.Body.linearVelocity : car.transform.forward * car.Speed;
            BailedSpeed = velocity.magnitude;
            car.SetDoor(true);
            yield return new WaitForSeconds(astride ? 0.05f : 0.15f);

            CurrentCar = null;
            car.SetDriver(null);
            car.CoastUntil = Time.time + 6f;   // nobody at the wheel: it rolls on
            m_controller.enabled = false;
            m_visual.gameObject.SetActive(true);
            Body.SetSeated(0f);
            Body.SetRide(0f);
            Body.SetRideTargets(null, null, null, null, null);
            Vector3 outward = -car.transform.right;
            Vector3 flat = Vector3.ProjectOnPlane(velocity, Vector3.up);
            Quaternion facing = flat.sqrMagnitude > 0.01f ? Quaternion.LookRotation(flat) : transform.rotation;
            transform.SetPositionAndRotation(Occupant.Grounded(car.ExitPosition), facing);
            BailedAt = Time.time;
            Sfx.PlayAt("Melee/BodyFall", transform.position, 0.9f);
            Sfx.Play("Voice/Grunt", 0.7f);

            // tumble: roll forward over and over along the road while the speed bleeds away
            Vector3 v = flat * 0.75f + outward * 2.5f;
            Vector3 centre = new Vector3(0f, 0.55f, 0f);
            for (float t = 0f; t < 1.1f; t += Time.deltaTime)
            {
                transform.position = Occupant.Grounded(transform.position + v * Time.deltaTime);
                v *= Mathf.Exp(-2.6f * Time.deltaTime);
                float roll = Mathf.Min(t / 1.1f, 1f) * 720f;
                Quaternion r = Quaternion.Euler(roll, 0f, 0f);
                m_visual.localRotation = r;
                m_visual.localPosition = centre - r * centre;
                Body.SetMotion(0f, false);
                yield return null;
            }
            m_visual.localRotation = Quaternion.identity;
            m_visual.localPosition = Vector3.zero;
            health -= Mathf.Clamp(BailedSpeed * 1.1f, 5f, 35f);
            yield return new WaitForSeconds(0.35f);
            if (car != null && !astride)
                car.SetDoor(false);
            Teleport(transform.position + Vector3.up * 0.05f, Quaternion.LookRotation(Vector3.ProjectOnPlane(transform.forward, Vector3.up)));
            Busy = false;
        }

        public Car FindNearestCar()
        {
            Car best = null;
            float bestDist = enterCarDistance;
            foreach (Car car in Car.All)
            {
                if (car.Driver != null || car.Wrecked)
                    continue;
                float d = Vector3.Distance(car.transform.position, transform.position);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = car;
                }
            }
            return best;
        }

        public void EnterCar(Car car)
        {
            if (car == null || car.Driver != null || CurrentCar != null)
                return;

            if (car.NpcDriver != null)
                car.NpcDriver.Throw(this, -car.transform.right);   // dropped straight in: whoever sat there is out
            CurrentCar = car;
            car.SetDriver(this);
            if (car.HasDoor && car.DoorAngle < 1f) Sfx.PlayAt("Vehicles/DoorClose", car.HandlePosition(Car.DriverSide), 0.7f);
            m_controller.enabled = false;
            bool astride = car.Spec != null && car.Spec.riderVisible;
            m_visual.gameObject.SetActive(astride || car.HasCabin);
            if (astride)
            {
                Body.SetSeated(0f);
                Body.SetRide(1f, 0f, car.Spec.pedal ? 1f : 0f, car.Spec.riderLean);
            }
            else if (car.HasCabin)
            {
                // already climbed onto the seat: only close a leftover gap, never a one-frame teleport
                Vector3 seat = car.SeatPosition + car.transform.up * Occupant.SeatLift;
                if ((transform.position - seat).sqrMagnitude > 0.01f)
                    transform.position = Vector3.MoveTowards(transform.position, seat, 0.08f);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, car.transform.rotation, 25f);
                SitAtWheel(car);
            }
        }

        /// <summary>Seated behind the wheel: hips on the cushion, back on the seat back, hands on the rim, feet by the pedals.</summary>
        void SitAtWheel(Car car)
        {
            // keep the seated pose; fade onto the wheel (ApplyRidePose blends with m_ride). snapping SetSeated(0)/SetRide(1) was a one-frame pop
            if (Body.Seated < 0.5f) Body.SetSeated(1f);
            Body.SetRide(1f, 0f, 0f, 0f);
            Body.SetDriveTargets(car.CabinSeat, car.CabinBack, car.CabinRoof, car.CabinFootL, car.CabinFootR, car.CabinGripL, car.CabinGripR, car.CabinScale);
        }

        /// <summary>Thrown off a bike or quad by a crash: lands beside it, hurt, on foot.</summary>
        public void ThrowOff(Car car, float impact)
        {
            if (CurrentCar != car)
                return;
            CurrentCar = null;
            car.SetDriver(null);
            Body.SetRide(0f);
            Body.SetRideTargets(null, null, null, null, null);
            Body.SetSeated(0f);
            m_visual.gameObject.SetActive(true);
            health -= Mathf.Min(60f, impact * 2f);
            Sfx.Play("Vehicles/CrashLight", 0.7f);
            Sfx.Play("Melee/BodyFall", 0.8f);
            Sfx.Play("Voice/Pain", 0.8f);
            Vector3 side = -car.transform.right * (car.Spec != null ? car.Spec.size.x * 0.5f + 0.9f : 1.5f);
            Teleport(car.transform.position + side + Vector3.up * 0.6f, Quaternion.LookRotation(Vector3.ProjectOnPlane(car.transform.forward, Vector3.up)));
            m_verticalSpeed = 2f;
            ThrownAt = Time.time;
        }

        /// <summary>When the player was last thrown off a bike (for the HUD and tests).</summary>
        public float ThrownAt { get; private set; } = -100f;

        /// <summary>
        /// A terminal outcome (Wasted, Busted, fell off the world) cuts short any getting in, out or bailing out:
        /// the routine must not carry on after the respawn and leave the player Busy (INT-A4, INT-A6).
        /// </summary>
        public void InterruptTransition()
        {
            if (!Busy)
                return;
            StopAllCoroutines();   // only EnterRoutine, ExitRoutine and BailOutRoutine run on this component
            m_visual.localRotation = Quaternion.identity;
            m_visual.localPosition = Vector3.zero;
            m_visual.gameObject.SetActive(true);
            Finish(CurrentCar != null);
        }

        public void ExitCar()
        {
            if (CurrentCar == null)
                return;

            Car car = CurrentCar;
            CurrentCar = null;
            car.SetDriver(null);
            if (car.HasDoor && car.DoorAngle < 1f) Sfx.PlayAt("Vehicles/DoorClose", car.HandlePosition(Car.DriverSide), 0.7f);
            Body.SetSeated(0f);
            Body.SetRide(0f);
            Body.SetRideTargets(null, null, null, null, null);

            Teleport(car.ExitPosition, car.transform.rotation);
            m_visual.gameObject.SetActive(true);
        }

        public void Teleport(Vector3 position, Quaternion rotation)
        {
            // a CharacterController ignores direct position changes unless it is disabled first
            m_controller.enabled = false;
            transform.SetPositionAndRotation(position, rotation);
            if (!Wasted) m_controller.enabled = true;
            m_verticalSpeed = 0f;
            m_groundSpeed = 0f;
            m_burst = 0f;
            m_airPeak = position.y; m_lastY = position.y; m_wasGrounded = true; m_takeoff = -1f; m_blockedFor = 0f; m_bumpUntil = 0f; m_tired = false;
            if (Traverse != null) Traverse.Cancel();
            if (Body != null) { Body.SetTumble(0f); Body.SetTakeoff(0f); Body.SetWinded(0f); }
            if (Swim != null) Swim.Reset();
        }
    }
}
