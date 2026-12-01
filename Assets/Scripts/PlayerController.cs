using System.Collections;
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
            if (Busy)
                return;

            if (Frozen)
            {
                if (Body != null)
                    Body.SetMotion(TreadmillSpeed, true);
                return;
            }

            if (CurrentCar != null)
            {
                // ride along with the car
                transform.position = CurrentCar.transform.position;
                if (GameInput.EnterExitDown)
                    BeginExit();
                return;
            }

            if (GameInput.EnterExitDown)
            {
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
                    BeginEnter(car);
                    return;
                }
            }

            if (Swim != null && Swim.Tick(Time.deltaTime))
                return;
            if (Cover != null && Cover.Tick(Time.deltaTime))
                return;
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
                m_nextCarHit = Time.time + 1f;
                Sfx.Play(Sfx.Crash, 0.5f);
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
        /// <summary>The share of sprintSpeed (the tapped top speed) that a held sprint reaches: 6.7 of 9.5.</summary>
        public const float HeldSprintShare = CharacterKit.SprintClipSpeed / 9.5f;

        float m_groundSpeed, m_burst, m_lastSprintPress = -9f;
        bool m_sprintWas, m_winded;

        /// <summary>Current speed over the ground on foot, metres a second.</summary>
        public float GroundSpeed => m_groundSpeed;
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
        /// <summary>The melee fighting on foot (fists, kicks, lock-on, block).</summary>
        public Melee Fists { get; private set; }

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
                if (Breath <= 0f) { m_winded = true; m_burst = 0f; }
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

            Vector3 forward = transform.forward;
            if (dir.sqrMagnitude > 0.0025f && !locked && !committed)
            {
                // turn toward the stick; a sharp turn sheds speed first (the weight of the body)
                float off = Vector3.Angle(forward, dir);
                target *= Mathf.Lerp(1f, 0.35f, Mathf.InverseLerp(70f, 170f, off));
                float rate = m_groundSpeed < CharacterKit.RunClipSpeed
                    ? Mathf.Lerp(WalkTurn, JogTurn, Mathf.InverseLerp(CharacterKit.WalkClipSpeed, CharacterKit.RunClipSpeed, m_groundSpeed))
                    : Mathf.Lerp(JogTurn, SprintTurn, Mathf.InverseLerp(CharacterKit.RunClipSpeed, sprintSpeed, m_groundSpeed));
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
                if (GameInput.JumpDown && !locked)
                    m_verticalSpeed = jumpSpeed;
            }
            else
            {
                m_verticalSpeed -= gravity * dt;
            }

            float fallSpeed = m_verticalSpeed;
            Vector3 velocity = heading * m_groundSpeed + Vector3.up * m_verticalSpeed;
            m_controller.Move(velocity * dt);

            // footsteps while moving on the ground, and a thump when landing
            bool grounded = m_controller.isGrounded;
            if (grounded && !m_wasGrounded && fallSpeed < -4f)
                Sfx.Play(Sfx.Land, 0.6f);
            m_wasGrounded = grounded;

            if (Body != null)
                Body.SetMotion(m_groundSpeed, grounded);

            if (grounded && m_groundSpeed > 0.5f)
            {
                m_stepTimer += dt;
                bool fast = m_groundSpeed > CharacterKit.RunClipSpeed + 0.3f;
                float interval = fast ? 0.27f : m_groundSpeed > 3f ? 0.36f : 0.5f;
                if (m_stepTimer >= interval)
                {
                    m_stepTimer = 0f;
                    Sfx.PlayStep(fast ? 0.4f : 0.28f);
                }
            }
            else
            {
                m_stepTimer = 0.3f;   // first step comes quickly after starting to move
            }
        }

        /// <summary>Walk to the door, open it, sit down, close it.</summary>
        public void BeginEnter(Car car)
        {
            if (!Busy && CurrentCar == null && car != null && car.Driver == null)
                StartCoroutine(EnterRoutine(car));
        }

        /// <summary>Open the door, climb out, close it.</summary>
        public void BeginExit()
        {
            if (!Busy && CurrentCar != null)
                StartCoroutine(ExitRoutine());
        }

        IEnumerator Glide(System.Func<Vector3> target, System.Func<Quaternion> facing, float seconds)
        {
            Vector3 fromPos = transform.position;
            Quaternion fromRot = transform.rotation;
            for (float t = 0f; t < 1f; t += Time.deltaTime / seconds)
            {
                float k = Mathf.SmoothStep(0f, 1f, t);
                transform.SetPositionAndRotation(Vector3.Lerp(fromPos, target(), k), Quaternion.Slerp(fromRot, facing(), k));
                yield return null;
            }
            transform.SetPositionAndRotation(target(), facing());
        }

        IEnumerator EnterRoutine(Car car)
        {
            Busy = true;
            m_controller.enabled = false;

            // step up to the door, facing the car
            Body.SetMotion(3f, true);
            yield return Glide(() => car.ExitPosition, () => Quaternion.LookRotation(car.transform.right), 0.3f);
            Body.SetMotion(0f, true);

            if (car.Driver == null)
            {
                car.SetDoor(true);
                Sfx.Play(Sfx.Door, 0.5f);
                yield return new WaitForSeconds(0.3f);

                // swing in and sit
                Body.SetSeated(1f);
                yield return Glide(() => car.SeatPosition, () => car.transform.rotation, 0.42f);

                EnterCar(car);
                car.SetDoor(false);
            }
            else
            {
                m_controller.enabled = true;   // someone else took the car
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
            Sfx.Play(Sfx.Door, 0.7f);
            m_controller.enabled = false;
            transform.SetPositionAndRotation(car.SeatPosition, car.transform.rotation);
            m_visual.gameObject.SetActive(true);
            Body.SetSeated(0f);
            Body.SetMotion(2f, true);
            yield return Glide(() => car.ExitPosition, () => Quaternion.LookRotation(-car.transform.right), 0.45f);
            Body.SetMotion(0f, true);

            car.SetDoor(false);
            m_verticalSpeed = 0f;
            m_controller.enabled = true;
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

            CurrentCar = car;
            car.SetDriver(this);
            Sfx.Play(Sfx.Door, 0.7f);
            m_controller.enabled = false;
            m_visual.gameObject.SetActive(false);
        }

        public void ExitCar()
        {
            if (CurrentCar == null)
                return;

            Car car = CurrentCar;
            CurrentCar = null;
            car.SetDriver(null);
            Sfx.Play(Sfx.Door, 0.7f);
            Body.SetSeated(0f);

            Teleport(car.ExitPosition, car.transform.rotation);
            m_visual.gameObject.SetActive(true);
        }

        public void Teleport(Vector3 position, Quaternion rotation)
        {
            // a CharacterController ignores direct position changes unless it is disabled first
            m_controller.enabled = false;
            transform.SetPositionAndRotation(position, rotation);
            m_controller.enabled = true;
            m_verticalSpeed = 0f;
            m_groundSpeed = 0f;
            m_burst = 0f;
            if (Swim != null) Swim.Reset();
        }
    }
}
