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
                Sfx.Play("Melee/HitHeavy", 0.8f);
                Sfx.Play("Voice/Pain", 0.8f);
                m_controller.Move(v.normalized * 1.3f + Vector3.up * 0.2f);
                break;
            }
        }

        /// <summary>Sprint left, 1 = fresh, 0 = winded (refills while not sprinting).</summary>
        public float SprintEnergy { get; set; } = 1f;
        public bool Winded => m_winded;
        bool m_winded;

        void Move()
        {
            Vector2 input = GameInput.Move;
            Quaternion yaw = Quaternion.Euler(0f, lookYaw, 0f);
            Vector3 dir = yaw * new Vector3(input.x, 0f, input.y);
            if (dir.sqrMagnitude > 1f)
                dir.Normalize();

            // sprinting spends breath; stamina decides how long it lasts (San Andreas style), then a tired jog
            bool moving = dir.sqrMagnitude > 0.01f;
            bool sprinting = GameInput.Sprint && moving && !m_winded;
            Lifestyle life = Game.Instance != null ? Game.Instance.Life : null;
            float lasts = life != null ? Mathf.Max(3f, life.SprintSeconds) : 10f;
            if (sprinting) SprintEnergy = Mathf.Max(0f, SprintEnergy - Time.deltaTime / lasts);
            else SprintEnergy = Mathf.Min(1f, SprintEnergy + Time.deltaTime / 6f);
            if (SprintEnergy <= 0f) m_winded = true;
            else if (m_winded && SprintEnergy > 0.3f) m_winded = false;
            float speed = sprinting ? sprintSpeed : GameInput.Sprint && moving ? walkSpeed * 1.3f : walkSpeed;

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
                Sfx.PlayAt("Footsteps/Land", transform.position, 0.6f);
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
                    Sfx.PlayStep(GameInput.Sprint ? 0.45f : 0.32f, transform.position, true);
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
            if (!Busy && CurrentCar == null && car != null && car.Driver == null)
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
            for (float t = 0f; t < 1f; t += Time.deltaTime / seconds)
            {
                float k = Mathf.SmoothStep(0f, 1f, t);
                transform.SetPositionAndRotation(Vector3.Lerp(fromPos, target(), k), Quaternion.Slerp(fromRot, facing(), k));
                yield return null;
            }
            transform.SetPositionAndRotation(target(), facing());
        }

        /// <summary>Runs (walks when close) to a moving point, turning to face the way we go.</summary>
        IEnumerator RunTo(System.Func<Vector3> target, float timeout)
        {
            for (float t = 0f; t < timeout; t += Time.deltaTime)
            {
                Vector3 to = target() - transform.position;
                to.y = 0f;
                float d = to.magnitude;
                if (d < 0.12f) break;
                float speed = d > 2.5f ? 5.5f : 3.2f;
                Vector3 p = transform.position + to / d * Mathf.Min(d, speed * Time.deltaTime);
                p.y = Mathf.Lerp(p.y, target().y, Mathf.Min(1f, Time.deltaTime * 8f));
                transform.position = p;
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to / d), 720f * Time.deltaTime);
                Body.SetMotion(speed, true);
                yield return null;
            }
            Body.SetMotion(0f, true);
        }

        /// <summary>Goes round the car (not through it) to where we stand to use a door.</summary>
        IEnumerator GoToDoor(Car car, int side)
        {
            Vector3 size = car.Size.sqrMagnitude > 0.01f ? car.Size : new Vector3(2f, 1.5f, 4.5f);
            float hx = size.x * 0.5f + 0.7f, hz = size.z * 0.5f + 0.7f;
            Vector3 local = car.transform.InverseTransformPoint(transform.position);
            float doorX = car.transform.InverseTransformPoint(car.ExitPositionOf(side)).x;
            if (Mathf.Sign(local.x) != Mathf.Sign(doorX) && Mathf.Abs(local.z) < hz)
            {
                // on the far side: round the nearer end
                float endZ = local.z >= 0f ? hz : -hz;
                float nearX = Mathf.Sign(local.x) * hx;
                yield return RunTo(() => car.transform.TransformPoint(new Vector3(nearX, local.y, endZ)), 2f);
                yield return RunTo(() => car.transform.TransformPoint(new Vector3(Mathf.Sign(doorX) * hx, local.y, endZ)), 2f);
            }
            yield return RunTo(() => car.ExitPositionOf(side), 3f);
        }

        Quaternion FacingDoor(Car car, int side) => Quaternion.LookRotation(car.transform.right * (side == Car.DriverSide ? 1f : -1f), Vector3.up);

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
            yield return Glide(() => car.ExitPositionOf(side), () => FacingDoor(car, side), 0.15f);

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

            car.SetDoor(side, true);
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

            // climb in and sit down
            Body.SetSeated(1f);
            yield return Glide(() => car.SeatPositionOf(side) + car.transform.up * Occupant.SeatLift, () => car.transform.rotation, 0.42f);
            if (npc != null) car.SlamDoor(side);   // a getaway: the door is slammed
            else car.SetDoor(side, false);
            EnteredSide = side;
            if (side != Car.DriverSide)
            {
                // slide across to the wheel
                yield return new WaitForSeconds(0.1f);
                yield return Glide(() => car.SeatPosition + car.transform.up * Occupant.SeatLift, () => car.transform.rotation, 0.45f);
                Shuffled = true;
            }
            for (float w = 0f; w < 0.4f && car.DoorAngleOf(side) > 2f; w += Time.deltaTime)
                yield return null;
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
                transform.SetPositionAndRotation(car.SeatPosition, car.transform.rotation);
                SitAtWheel(car);
            }
        }

        /// <summary>Seated behind the wheel: hips on the cushion, back on the seat back, hands on the rim, feet by the pedals.</summary>
        void SitAtWheel(Car car)
        {
            Body.SetSeated(0f);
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
            m_controller.enabled = true;
            m_verticalSpeed = 0f;
        }
    }
}
