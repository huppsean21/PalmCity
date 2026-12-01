using System.Collections;
using UnityEngine;

namespace PalmCity
{
    /// <summary>The player's character: walking, sprinting, jumping, and getting in and out of cars.</summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerController : MonoBehaviour
    {
        public float walkSpeed = 5f;
        public float sprintSpeed = 9.5f;
        public float jumpSpeed = 6.5f;
        public float gravity = 20f;
        public float enterCarDistance = 4.5f;

        public float health = 100f;
        public float maxHealth = 100f;

        public Car CurrentCar { get; private set; }
        public bool IsGrounded => m_controller != null && m_controller.isGrounded;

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
                // ride along with the car; on a bike or quad, sit on the saddle in plain view
                VehicleSpec ride = CurrentCar.Spec;
                if (ride != null && ride.riderVisible)
                {
                    transform.SetPositionAndRotation(CurrentCar.RiderSeatPosition, CurrentCar.RiderRotation);
                    Body.SetRide(1f, CurrentCar.PedalPhase, ride.pedal ? 1f : 0f, ride.riderLean);
                    Body.SetRideTargets(CurrentCar.AnchorSeat, CurrentCar.AnchorFootL, CurrentCar.AnchorFootR, CurrentCar.AnchorGripL, CurrentCar.AnchorGripR);
                }
                else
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

        void Move()
        {
            Vector2 input = GameInput.Move;
            Quaternion yaw = Quaternion.Euler(0f, lookYaw, 0f);
            Vector3 dir = yaw * new Vector3(input.x, 0f, input.y);
            if (dir.sqrMagnitude > 1f)
                dir.Normalize();

            float speed = GameInput.Sprint ? sprintSpeed : walkSpeed;

            if (m_controller.isGrounded)
            {
                m_verticalSpeed = -1f;
                if (GameInput.JumpDown)
                    m_verticalSpeed = jumpSpeed;
            }
            else
            {
                m_verticalSpeed -= gravity * Time.deltaTime;
            }

            float fallSpeed = m_verticalSpeed;
            Vector3 velocity = dir * speed + Vector3.up * m_verticalSpeed;
            m_controller.Move(velocity * Time.deltaTime);

            // footsteps while moving on the ground, and a thump when landing
            bool grounded = m_controller.isGrounded;
            if (grounded && !m_wasGrounded && fallSpeed < -4f)
                Sfx.Play(Sfx.Land, 0.6f);
            m_wasGrounded = grounded;

            if (Body != null)
                Body.SetMotion(dir.magnitude * speed, grounded);

            if (grounded && dir.sqrMagnitude > 0.01f)
            {
                m_stepTimer += Time.deltaTime;
                float interval = GameInput.Sprint ? 0.27f : 0.42f;
                if (m_stepTimer >= interval)
                {
                    m_stepTimer = 0f;
                    Sfx.PlayStep(GameInput.Sprint ? 0.4f : 0.28f);
                }
            }
            else
            {
                m_stepTimer = 0.3f;   // first step comes quickly after starting to move
            }

            if (dir.sqrMagnitude > 0.01f)
            {
                Quaternion target = Quaternion.LookRotation(dir);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, target, 720f * Time.deltaTime);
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

                // swing in and sit (or swing a leg over the saddle)
                if (car.Spec != null && car.Spec.riderVisible)
                    Body.SetRide(1f, 0f, 0f, car.Spec.riderLean);
                else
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
            bool astride = car.Spec != null && car.Spec.riderVisible;
            m_visual.gameObject.SetActive(astride);
            if (astride)
            {
                Body.SetSeated(0f);
                Body.SetRide(1f, 0f, car.Spec.pedal ? 1f : 0f, car.Spec.riderLean);
            }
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
            Sfx.Play(Sfx.Crash, 0.6f);
            Vector3 side = -car.transform.right * (car.Spec != null ? car.Spec.size.x * 0.5f + 0.9f : 1.5f);
            Teleport(car.transform.position + side + Vector3.up * 0.6f, Quaternion.LookRotation(Vector3.ProjectOnPlane(car.transform.forward, Vector3.up)));
            m_verticalSpeed = 2f;
            ThrownAt = Time.time;
        }

        /// <summary>When the player was last thrown off a bike (for the HUD and tests).</summary>
        public float ThrownAt { get; private set; } = -100f;

        public void ExitCar()
        {
            if (CurrentCar == null)
                return;

            Car car = CurrentCar;
            CurrentCar = null;
            car.SetDriver(null);
            Sfx.Play(Sfx.Door, 0.7f);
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
            m_controller.enabled = true;
            m_verticalSpeed = 0f;
        }
    }
}
