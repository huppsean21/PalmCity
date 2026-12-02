using System.Collections.Generic;
using UnityEngine;

namespace PalmCity
{
    public enum CarType { Sedan, Sports, Truck, Tank }

    /// <summary>
    /// Arcade car: one rigid body that slides on a friction-free box, with grip, steering and
    /// engine force applied by code. Simple on purpose, so it stays easy to sync online later.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class Car : MonoBehaviour
    {
        public static readonly List<Car> All = new List<Car>();

        public CarType type;
        /// <summary>The vehicle class this car belongs to (handling, size, model); null for the tank.</summary>
        public VehicleSpec Spec { get; private set; }
        public float maxSpeed = 32f;
        public float acceleration = 12f;
        public float turnRate = 110f;
        public float grip = 0.92f;
        public float health = 1000f;
        public float maxHealth = 1000f;

        /// <summary>Set by police cars: the car drives itself from AiInput when nobody is in the seat.</summary>
        public bool ai;
        /// <summary>The computer driver's controls (police cars, tests). Same command type and the same physics as the player's.</summary>
        public readonly AiVehicleInput AiInput = new AiVehicleInput();
        /// <summary>Old signed form of AiInput (x steer, y throttle minus brake), kept for existing callers.</summary>
        public Vector2 aiMove { get => AiInput.Command.Move; set => AiInput.SetMove(value, AiInput.Command.handbrake); }
        public bool aiHandbrake { get => AiInput.Command.handbrake; set => AiInput.SetMove(AiInput.Command.Move, value); }
        /// <summary>Who is driving right now through the shared IVehicleInput: the player's controls, the AI's, or nobody (null).</summary>
        public IVehicleInput InputSource => Driver != null ? PlayerVehicleInput.Local : ai ? AiInput : (IVehicleInput)null;
        /// <summary>The command the physics used on the last step (for tests and, later, networking).</summary>
        public VehicleCommand LastCommand { get; private set; }

        public PlayerController Driver { get; private set; }
        /// <summary>A computer-controlled person in the driver's seat (a traffic driver, a police officer), or null.</summary>
        public Occupant NpcDriver { get; set; }
        /// <summary>The car's size (width, height, length).</summary>
        public Vector3 Size => m_size;
        /// <summary>Until this time an empty car rolls on instead of holding still (after someone dives out).</summary>
        public float CoastUntil { get; set; }
        public Rigidbody Body { get; private set; }
        public float Speed => Body != null ? Vector3.Dot(Body.linearVelocity, transform.forward) : 0f;

        Vector3 m_size;
        EngineSound m_engine;
        AudioSource m_skid, m_horn, m_freewheel;
        float m_enginePitchScale = 1f;
        readonly bool[] m_doorSlam = new bool[2];
        /// <summary>Door sounds played (open, close, slam), for tests.</summary>
        public int DoorSounds { get; private set; }
        public string LastDoorSound { get; private set; }
        public EngineSound EngineAudio => m_engine;
        float m_lastCrashTime;
        Light m_headlights;
        Transform[] m_spinWheels = new Transform[0], m_steerWheels = new Transform[0];
        float m_wheelRadius = 0.34f, m_wheelAngle, m_steerAngle;

        Transform m_door;
        Vector3 m_seatLocal, m_standLocal;

        // the two front doors: 0 = driver's (the car's left), 1 = passenger's; each turns on a hinge at its front edge
        public const int DriverSide = 0, PassengerSide = 1;
        public const float DoorOpenAngle = 64f;
        readonly Transform[] m_doorPivots = new Transform[2];
        readonly Quaternion[] m_doorRest = { Quaternion.identity, Quaternion.identity };
        readonly float[] m_doorAngles = new float[2], m_doorTargets = new float[2];
        readonly Renderer[][] m_doorRenderers = new Renderer[2][];

        /// <summary>How far the driver's door is open, degrees.</summary>
        public float DoorAngle => m_doorAngles[DriverSide];
        public float DoorAngleOf(int side) => m_doorAngles[side];
        public int DoorOpenCount { get; private set; }
        public int PassengerDoorOpenCount { get; private set; }
        public bool HasDoor => m_doorPivots[DriverSide] != null;
        public bool HasDoorOn(int side) => m_doorPivots[side] != null;
        /// <summary>The door itself (its hinge), for tests and pictures.</summary>
        public Transform DoorPivot(int side) => m_doorPivots[side];
        /// <summary>The middle of a door's panel as it is drawn now (shows that it really swings).</summary>
        public Vector3 DoorPanelCentre(int side)
        {
            Renderer[] rs = m_doorRenderers[side];
            if (rs == null || rs.Length == 0) return transform.position;
            Bounds b = rs[0].bounds;
            foreach (Renderer r in rs) if (r != null) b.Encapsulate(r.bounds);
            return b.center;
        }

        /// <summary>Front side windows wound down (as drivers keep them): a punch reaches in. Doors open let one in regardless.</summary>
        public readonly bool[] WindowDown = { true, true };

        /// <summary>Can a fist thrown from here reach whoever sits by this door: standing outside it, with the window down or the door open?</summary>
        public bool CanReachIn(int side, Vector3 from)
        {
            Vector3 l = transform.InverseTransformPoint(from);
            float hw = m_size.x * 0.5f;
            bool outside = side == DriverSide ? l.x < -hw * 0.55f : l.x > hw * 0.55f;
            return outside && Mathf.Abs(l.z - m_seatLocal.z) < 1.4f && (WindowDown[side] || DoorAngleOf(side) > 20f || !HasDoorOn(side));
        }

        /// <summary>A locked car: the handle rattles but the door stays shut (police cars and a few others).</summary>
        public bool Locked { get; set; }
        /// <summary>Tuned radio station index, or -1 if this car still uses its class default.</summary>
        public int RadioStation = -1;

        /// <summary>Swings the driver's door open or shut.</summary>
        public void SetDoor(bool open) => SetDoor(DriverSide, open);

        /// <summary>Swings one front door open or shut.</summary>
        public void SetDoor(int side, bool open)
        {
            if (open && m_doorTargets[side] < 1f)
            {
                if (side == DriverSide) DoorOpenCount++; else PassengerDoorOpenCount++;
                if (m_doorPivots[side] != null && m_doorAngles[side] < 1f)
                    DoorSound(side, "Vehicles/DoorOpen");
            }
            if (open) m_doorSlam[side] = false;
            m_doorTargets[side] = open ? DoorOpenAngle : 0f;
        }

        /// <summary>Shuts a front door hard: it lands with a slam instead of a click (carjacks, getaways).</summary>
        public void SlamDoor(int side)
        {
            SetDoor(side, false);
            m_doorSlam[side] = true;
        }

        void DoorSound(int side, string id)
        {
            DoorSounds++;
            LastDoorSound = id;
            if (Sfx.Ready)
                Sfx.PlayAt(id, HandlePosition(side), id == "Vehicles/DoorSlam" ? 1f : 0.75f, type == CarType.Truck ? 0.85f : 1f);
        }

        /// <summary>Where the driver's feet go when seated.</summary>
        public Vector3 SeatPosition => transform.TransformPoint(m_seatLocal);
        /// <summary>Seat behind a front door: the driver's, or the passenger's beside it.</summary>
        public Vector3 SeatPositionOf(int side) => transform.TransformPoint(side == DriverSide ? m_seatLocal : Mirror(m_seatLocal));
        /// <summary>Where someone stands to use a front door: in the gap behind the opened door.</summary>
        public Vector3 ExitPositionOf(int side) => transform.TransformPoint(side == DriverSide ? m_standLocal : Mirror(m_standLocal));
        static Vector3 Mirror(Vector3 v) => new Vector3(-v.x, v.y, v.z);
        /// <summary>The door handle, near the rear edge of the door.</summary>
        public Vector3 HandlePosition(int side)
        {
            Vector3 stand = transform.InverseTransformPoint(ExitPositionOf(side));
            float x = (side == DriverSide ? -1f : 1f) * (m_size.x * 0.5f + 0.02f);
            return transform.TransformPoint(new Vector3(x, 1.0f, stand.z - 0.25f));
        }

        void UpdateDoor()
        {
            for (int side = 0; side < 2; side++)
            {
                Transform pivot = m_doorPivots[side];
                if (pivot == null)
                    continue;
                float a = Mathf.MoveTowards(m_doorAngles[side], m_doorTargets[side], 260f * Time.deltaTime);
                if (a == m_doorAngles[side] && pivot.localRotation == m_doorRest[side] * Quaternion.Euler(0f, side == DriverSide ? a : -a, 0f))
                    continue;
                // the door meets the frame: a click, or a slam when shut in a hurry
                if (a == 0f && m_doorAngles[side] > 0f)
                {
                    DoorSound(side, m_doorSlam[side] ? "Vehicles/DoorSlam" : "Vehicles/DoorClose");
                    m_doorSlam[side] = false;
                }
                m_doorAngles[side] = a;
                // the rear edge swings outwards: the left door turns one way, the right door the other
                pivot.localRotation = m_doorRest[side] * Quaternion.Euler(0f, side == DriverSide ? a : -a, 0f);
            }
        }

        /// <summary>Puts each front door of a downloaded model on a hinge, and the seats and standing spots by them.</summary>
        void FindDoors()
        {
            Transform left = null, right = null;
            foreach (Transform c in GetComponentsInChildren<Transform>(true))
            {
                string n = c.name;
                if (n == "door left" || n == "Door Left") left = left ?? c;
                else if (n == "door right" || n == "Door Right") right = right ?? c;
            }
            // which is which by where they really are (the car's left is -X)
            if (left != null && right != null && transform.InverseTransformPoint(left.position).x > transform.InverseTransformPoint(right.position).x)
                (left, right) = (right, left);
            Transform[] doors = { left, right };
            for (int side = 0; side < 2; side++)
            {
                Transform door = doors[side];
                if (door == null)
                    continue;
                m_doorRenderers[side] = door.GetComponentsInChildren<Renderer>(true);
                if (door.name.StartsWith("Door"))
                {
                    // a door built in code already hangs from its hinge
                    m_doorPivots[side] = door;
                    m_doorRest[side] = door.localRotation;
                    continue;
                }
                // the model's door has its origin on the hinge line: turn it about the car's up axis there
                var pivot = new GameObject(side == DriverSide ? "Door Hinge Left" : "Door Hinge Right").transform;
                pivot.SetParent(door.parent, false);
                pivot.SetPositionAndRotation(door.position, transform.rotation);
                door.SetParent(pivot, true);
                m_doorPivots[side] = pivot;
                m_doorRest[side] = pivot.localRotation;
            }

            // stand in the gap behind the open driver's door; sit behind the wheel
            if (left != null && m_doorPivots[DriverSide] != null && !left.name.StartsWith("Door") && Spec != null && !Spec.riderVisible
                && m_doorRenderers[DriverSide] != null && m_doorRenderers[DriverSide].Length > 0)
            {
                Bounds b = LocalBounds(m_doorRenderers[DriverSide]);
                Vector3 hinge = transform.InverseTransformPoint(m_doorPivots[DriverSide].position);
                float length = Mathf.Max(0.6f, hinge.z - b.min.z);
                float hw = m_size.x * 0.5f;
                m_standLocal = new Vector3(-(hw + 0.55f), 0.3f, hinge.z - length * 0.62f);
                m_seatLocal = new Vector3(-hw * 0.38f, m_seatLocal.y, hinge.z - length * 0.62f);
            }
        }

        Bounds LocalBounds(Renderer[] rs)
        {
            var b = new Bounds(transform.InverseTransformPoint(rs[0].bounds.center), Vector3.zero);
            foreach (Renderer r in rs)
            {
                if (r == null) continue;
                Bounds w = r.bounds;
                for (int i = 0; i < 8; i++)
                    b.Encapsulate(transform.InverseTransformPoint(w.center + Vector3.Scale(w.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1))));
            }
            return b;
        }

        MeshRenderer[] m_renderers = new MeshRenderer[0];
        GameObject m_nightLights;
        float m_nextDetailCheck;
        int m_detail = -1;

        /// <summary>0 = near (full detail), 1 = far (no shadow), 2 = very far (not drawn).</summary>
        public int DetailLevel => m_detail;

        /// <summary>Far-off cars stop casting shadows, and very distant ones are not drawn at all.</summary>
        void UpdateDetail()
        {
            if (m_nightLights != null)
            {
                bool lit = Driver != null && NightLights.Level > 0.01f;
                if (m_nightLights.activeSelf != lit)
                    m_nightLights.SetActive(lit);
            }
            if (Time.time < m_nextDetailCheck)
                return;
            m_nextDetailCheck = Time.time + 0.5f;

            Camera cam = Camera.main;
            if (cam == null)
                return;

            float d = (cam.transform.position - transform.position).sqrMagnitude;
            int detail = d < 65f * 65f ? 0 : d < 320f * 320f ? 1 : 2;
            if (Driver != null)
                detail = 0;
            if (detail == m_detail)
                return;
            m_detail = detail;

            foreach (MeshRenderer r in m_renderers)
            {
                if (r == null)
                    continue;
                r.enabled = detail < 2;
                r.shadowCastingMode = detail == 0 ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        /// <summary>Which downloaded model this car wears, or null if it was built from code.</summary>
        public string ModelName { get; private set; }

        public float WheelAngle => m_wheelAngle;
        public int WheelCount => m_spinWheels.Length;
        /// <summary>The spinning wheel transforms (tests: rotors and rims must never glow).</summary>
        public Transform[] SpinWheels => m_spinWheels;

        public bool HeadlightsOn => m_headlights != null && m_headlights.enabled;

        public bool EngineOn => m_engine != null && m_engine.Running;
        /// <summary>The engine note on the 0.6-at-idle scale (0.6 × revs ÷ idle revs); 0 when off.</summary>
        public float EnginePitch => m_engine != null ? m_engine.NotePitch : 0f;
        public float EngineRpm => m_engine != null && m_engine.Running ? m_engine.Rpm : 0f;

        static readonly Color[] Paints =
        {
            new Color(0.85f, 0.1f, 0.1f), new Color(0.1f, 0.3f, 0.8f), new Color(0.58f, 0.58f, 0.57f),
            new Color(0.1f, 0.1f, 0.1f), new Color(0.95f, 0.75f, 0.1f), new Color(0.1f, 0.6f, 0.35f),
            new Color(0.95f, 0.45f, 0.7f), new Color(0.2f, 0.75f, 0.8f), new Color(0.70f, 0.72f, 0.74f),
            new Color(0.95f, 0.42f, 0.08f), new Color(0.74f, 0.64f, 0.46f), new Color(0.42f, 0.07f, 0.09f),
        };

        public static Car Spawn(CarType type, Vector3 position, Quaternion rotation, int paintIndex = -1)
        {
            VehicleSpec spec = Vehicles.ForType(type);
            if (spec != null)
                return Spawn(spec, position, rotation, paintIndex);

            var go = new GameObject("Car " + type);
            go.transform.SetPositionAndRotation(position + Vector3.up * 0.4f, rotation);

            Car car = go.AddComponent<Car>();
            car.type = type;
            car.Setup(paintIndex < 0 ? Random.Range(0, Paints.Length) : paintIndex % Paints.Length, null);
            if (!LegacySpawnOverlapForTest) car.MoveToClearSpot();
            return car;
        }

        /// <summary>
        /// Spawns a vehicle of a class. paintIndex: a palette colour, or -1 for one that suits the class.
        /// model: one of the class's models, or null to pick one at random.
        /// </summary>
        public static Car Spawn(VehicleSpec spec, Vector3 position, Quaternion rotation, int paintIndex = -1, string model = null)
        {
            var go = new GameObject(spec.name);
            go.transform.SetPositionAndRotation(position + Vector3.up * 0.4f, rotation);

            Car car = go.AddComponent<Car>();
            car.type = spec.body;
            car.Spec = spec;
            if (paintIndex < 0)
                paintIndex = Vehicles.PickPaint(spec);
            car.Setup(((paintIndex % Paints.Length) + Paints.Length) % Paints.Length, model ?? spec.models[Random.Range(0, spec.models.Length)]);
            if (!LegacySpawnOverlapForTest) car.MoveToClearSpot();
            return car;
        }

        /// <summary>
        /// Smoke test only: the old spawn rule, where a car put down on top of another was left there and the solver then
        /// shoved one onto the other's roof, for the "before" half of the stacking check.
        /// </summary>
        internal static bool LegacySpawnOverlapForTest;

        /// <summary>How far the spawn was moved to get clear of another car, in metres (0 when the spot was free).</summary>
        public float SpawnNudge { get; private set; }

        /// <summary>True when another car's body is inside this car's footprint at <paramref name="pos"/>.</summary>
        bool FootprintHitsCar(Vector3 pos)
        {
            Vector3 centre = pos + transform.rotation * new Vector3(0f, 0.35f + m_size.y * 0.5f, 0f);
            Vector3 half = new Vector3(m_size.x * 0.5f + 0.15f, m_size.y * 0.5f + 0.4f, m_size.z * 0.5f + 0.15f);
            foreach (Collider c in Physics.OverlapBox(centre, half, transform.rotation, ~0, QueryTriggerInteraction.Ignore))
            {
                if (c == null || c.isTrigger) continue;
                Car other = c.GetComponentInParent<Car>();
                if (other != null && other != this) return true;
            }
            return false;
        }

        /// <summary>
        /// A car that appears where another already sits must not be left inside it (the solver would pop one onto the other's
        /// roof): slide it back, then forward, then sideways, the smallest move that is clear. San Andreas never spawns a car in a car.
        /// </summary>
        void MoveToClearSpot()
        {
            Physics.SyncTransforms();
            Vector3 start = transform.position;
            if (!FootprintHitsCar(start)) return;
            Quaternion rot = transform.rotation;
            Vector3 fwd = rot * Vector3.forward, right = rot * Vector3.right;
            for (int pass = 0; pass < 3; pass++)
            {
                float maxD = pass == 0 ? 14f : 8f;
                for (float d = 0.5f; d <= maxD; d += 0.5f)
                {
                    Vector3[] tries = pass == 0 ? new[] { start - fwd * d, start + fwd * d }
                        : pass == 1 ? new[] { start + right * d, start - right * d }
                        : new[] { start - fwd * d + right * 2.6f, start - fwd * d - right * 2.6f, start + fwd * d + right * 2.6f, start + fwd * d - right * 2.6f };
                    foreach (Vector3 p in tries)
                    {
                        transform.position = p;
                        if (Body != null) Body.position = p;
                        Physics.SyncTransforms();
                        if (FootprintHitsCar(p)) continue;
                        SpawnNudge = Vector3.Distance(start, p);
                        return;
                    }
                }
            }
            // no clear spot within reach: put it back where it was asked for
            transform.position = start;
            if (Body != null) Body.position = start;
            Physics.SyncTransforms();
        }

        public static Car Spawn(VehicleClass cls, Vector3 position, Quaternion rotation, int paintIndex = -1, string model = null)
            => Spawn(Vehicles.Get(cls), position, rotation, paintIndex, model);

        Transform m_bodyModel;
        Vector3 m_bodyRest, m_lastVelocity, m_accel;
        float m_roll, m_pitch;

        /// <summary>How far the body leans sideways right now, in degrees (suspension roll, or a motorbike's lean).</summary>
        public float BodyRoll => m_roll;

        float m_pedalPhase;
        /// <summary>Crank angle in radians for a pedal bike (about one turn per 2.5 wheel turns).</summary>
        public float PedalPhase => m_pedalPhase;
        /// <summary>The way the visible body faces right now, lean included: a rider sits in this frame.</summary>
        public Quaternion RiderRotation => m_bodyModel != null ? m_bodyModel.rotation : transform.rotation;

        void Setup(int paintIndex, string model)
        {
            Color paint = Paints[paintIndex];
            float mass = 1200f;
            m_size = new Vector3(2f, 0.7f, 4.4f);

            if (Spec != null)
            {
                VehicleSpec s = Spec;
                mass = s.mass; maxSpeed = s.maxSpeed; acceleration = s.acceleration; turnRate = s.turnRate; grip = s.grip;
                m_size = s.size; m_enginePitchScale = s.enginePitch; maxHealth = health = s.health;
            }
            else switch (type)
            {
                case CarType.Sports:
                    m_enginePitchScale = 1.2f;
                    maxSpeed = 46f; acceleration = 18f; turnRate = 125f; m_size = new Vector3(2f, 0.55f, 4.3f);
                    break;
                case CarType.Truck:
                    m_enginePitchScale = 0.8f;
                    maxSpeed = 26f; acceleration = 9f; turnRate = 90f; mass = 2200f; m_size = new Vector3(2.1f, 0.9f, 4.5f);
                    break;
                case CarType.Tank:
                    m_enginePitchScale = 0.55f;
                    maxSpeed = 16f; acceleration = 8f; turnRate = 70f; mass = 9000f; m_size = new Vector3(3.2f, 1.2f, 6.2f);
                    paint = new Color(0.3f, 0.36f, 0.24f); maxHealth = health = 8000f;
                    break;
            }

            float clearance = 0.35f;

            // physics: a single box with no friction; code supplies grip
            var box = gameObject.AddComponent<BoxCollider>();
            // the body box floats above kerb height; friction-free spheres at the corners carry the
            // car, so it rolls up kerbs instead of hitting them like a wall
            box.size = m_size;
            box.center = new Vector3(0f, clearance + m_size.y * 0.5f, 0f);
            box.sharedMaterial = new PhysicsMaterial("CarSlide")
            {
                dynamicFriction = 0f, staticFriction = 0f, bounciness = 0f,
                frictionCombine = PhysicsMaterialCombine.Minimum, bounceCombine = PhysicsMaterialCombine.Minimum,
            };

            Body = GetComponent<Rigidbody>();
            Body.mass = mass;
            Body.centerOfMass = new Vector3(0f, Spec != null ? Spec.centreOfMass : clearance, 0f);
            Body.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
            Body.interpolation = RigidbodyInterpolation.Interpolate;
            Body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            Body.linearDamping = 0.05f;
            Body.angularDamping = 4f;

            // friction-free spheres at the corners carry the car over kerbs
            float sphereRadius = clearance + 0.1f;
            float wx = m_size.x * 0.5f - 0.2f, wz = m_size.z * 0.33f;
            foreach (Vector3 p in new[] { new Vector3(-wx, 0, wz), new Vector3(wx, 0, wz), new Vector3(-wx, 0, -wz), new Vector3(wx, 0, -wz) })
            {
                var sphere = gameObject.AddComponent<SphereCollider>();
                sphere.radius = sphereRadius;
                sphere.center = p + new Vector3(0f, sphereRadius, 0f);
                sphere.sharedMaterial = box.sharedMaterial;
            }

            // the visible car
            CarModel.Build(transform, type, paint, m_size, out m_spinWheels, out m_steerWheels, out m_wheelRadius,
                out m_door, out m_seatLocal, out m_standLocal, paintIndex, model, Spec == null || Spec.paintable || Spec.cls == VehicleClass.Police);
            m_paint = paint;
            Deform = VehicleDeform.Of(this);
            PeakHeight = transform.position.y;
            ModelName = CarModel.LastModelName;
            m_bodyModel = CarModel.LastModelRoot;
            if (m_bodyModel != null && Spec != null)
            {
                m_bodyModel.localPosition += Vector3.up * Spec.rideHeight;
                m_bodyRest = m_bodyModel.localPosition;
                if (Spec.riderVisible)
                {
                    // astride the saddle rather than inside a cab
                    m_seatLocal = Spec.saddle;
                    m_standLocal = new Vector3(-(m_size.x * 0.5f + 0.75f), 0.3f, Spec.saddle.z);
                }
            }
            if (m_bodyModel != null && Spec != null)
                FindRiderParts();
            m_nightLights = NightLights.AddCar(transform, m_size, false);
            FindDoors();
            FindCabin();
            // police cars and a few others are locked when left parked (a cop at the wheel unlocks it)
            Locked = Spec != null && Spec.cls == VehicleClass.Police;
            m_renderers = GetComponentsInChildren<MeshRenderer>();
            m_nextDetailCheck = Random.value * 0.5f;
        }

        /// <summary>Rider contact points from the model's markers (null where the model has none).</summary>
        public Transform AnchorSeat { get; private set; }
        public Transform AnchorFootL { get; private set; }
        public Transform AnchorFootR { get; private set; }
        public Transform AnchorGripL { get; private set; }
        public Transform AnchorGripR { get; private set; }
        Transform m_crankPivot;
        readonly List<(Transform t, Quaternion rel)> m_pedals = new List<(Transform, Quaternion)>();

        void FindRiderParts()
        {
            var named = new Dictionary<string, Transform>();
            foreach (Transform c in m_bodyModel.GetComponentsInChildren<Transform>(true))
                if (!named.ContainsKey(c.name)) named[c.name] = c;
            Transform Get(string n) => named.TryGetValue(n, out Transform t) ? t : null;
            // left and right by where they actually are (the vehicle's left is -X)
            void Pair(Transform a, Transform b, out Transform left, out Transform right)
            {
                if (a != null && b != null && transform.InverseTransformPoint(a.position).x > transform.InverseTransformPoint(b.position).x) (a, b) = (b, a);
                left = a; right = b;
            }

            // two-wheelers lean as one piece: wheels go with the body
            if (Spec.twoWheeler)
                foreach (Transform spin in m_spinWheels)
                    if (spin != null && spin.parent != null) spin.parent.SetParent(m_bodyModel, true);

            Transform cranks = Get("cranks");
            if (cranks != null)
            {
                m_crankPivot = new GameObject("Crank Pivot").transform;
                m_crankPivot.SetParent(m_bodyModel, false);
                m_crankPivot.position = cranks.position;
                m_crankPivot.rotation = m_bodyModel.rotation;
                cranks.SetParent(m_crankPivot, true);
                foreach (string n in new[] { "pedal left", "pedal right" })
                {
                    Transform p = Get(n);
                    if (p != null) m_pedals.Add((p, Quaternion.Inverse(m_bodyModel.rotation) * p.rotation));
                }
            }

            if (!Spec.riderVisible)
                return;
            AnchorSeat = Get("anchor seat");
            Transform fl = Get("pedal left") ?? Get("anchor foot left"), fr = Get("pedal right") ?? Get("anchor foot right");
            Pair(fl, fr, out Transform footL, out Transform footR);
            AnchorFootL = footL; AnchorFootR = footR;
            Pair(Get("anchor grip left"), Get("anchor grip right"), out Transform gl, out Transform gr);
            AnchorGripL = gl; AnchorGripR = gr;
            if (AnchorSeat != null)
            {
                m_seatLocal = transform.InverseTransformPoint(AnchorSeat.position);
                m_standLocal = new Vector3(-(m_size.x * 0.5f + 0.75f), 0.3f, m_seatLocal.z);
            }
        }

        /// <summary>
        /// Driver's cab markers baked into the model by the converter (null where the model has none): the seat cushion,
        /// a point up the seat back (its recline; its length is 0.5 m x the driver's body scale), the roof lining over the
        /// head, the steering wheel, the two hand holds on its rim and the floor by the pedals.
        /// </summary>
        public Transform CabinSeat { get; private set; }
        public Transform CabinBack { get; private set; }
        public Transform CabinRoof { get; private set; }
        public Transform CabinWheel { get; private set; }
        public Transform CabinGripL { get; private set; }
        public Transform CabinGripR { get; private set; }
        public Transform CabinFootL { get; private set; }
        public Transform CabinFootR { get; private set; }
        /// <summary>How big a driver fits this cab (1 = full size; low sports cars seat a slightly smaller body).</summary>
        public float CabinScale { get; private set; } = 1f;
        /// <summary>A driver sits in plain view behind the wheel, San Andreas style (every car model with cab markers).</summary>
        public bool HasCabin => CabinSeat != null && CabinBack != null && CabinGripL != null && CabinGripR != null;

        void FindCabin()
        {
            if (m_bodyModel == null || (Spec != null && Spec.riderVisible))
                return;
            Cabin c = Cabin.Find(m_bodyModel, transform);
            if (c == null)
                return;
            CabinSeat = c.seat; CabinBack = c.back; CabinRoof = c.roof; CabinWheel = c.wheel;
            CabinGripL = c.gripL; CabinGripR = c.gripR; CabinFootL = c.footL; CabinFootR = c.footR;
            CabinScale = c.scale;
            m_seatLocal = c.RootLocal(transform);
        }

        /// <summary>Where a visible rider's feet-level root goes: the seat, leaning with the bike.</summary>
        public Vector3 RiderSeatPosition => AnchorSeat != null ? AnchorSeat.position : SeatPosition;

        void OnEnable() { All.Add(this); }
        void OnDisable() { All.Remove(this); }

        public void SetDriver(PlayerController driver)
        {
            Driver = driver;

            if (driver != null)
            {
                // sound sources are only created for cars that get driven
                EnsureSound();
                if (m_engine != null && !(Spec != null && Spec.pedal))   // pedal power: no engine note
                    m_engine.StartEngine(true);
                if (m_skid != null) m_skid.Play();
                if (m_freewheel != null) m_freewheel.Play();
            }
            if (driver == null && m_headlights != null)
                m_headlights.enabled = false;

            if (driver == null && m_engine != null)
            {
                m_engine.StopEngine(true);
                m_skid.Stop();
                m_horn.Stop();
                if (m_freewheel != null) m_freewheel.Stop();
            }
        }

        void UpdateHeadlights()
        {
            bool wanted = Driver != null && DayNight.Instance != null && DayNight.Instance.LampsOn;
            if (wanted && m_headlights == null)
            {
                m_headlights = new GameObject("Headlights").AddComponent<Light>();
                m_headlights.transform.SetParent(transform, false);
                m_headlights.transform.localPosition = new Vector3(0f, 0.9f, m_size.z * 0.5f);
                m_headlights.transform.localRotation = Quaternion.Euler(8f, 0f, 0f);
                m_headlights.type = LightType.Spot;
                m_headlights.spotAngle = 75f;
                m_headlights.range = 55f;
                m_headlights.intensity = 4f;
                m_headlights.color = new Color(1f, 0.95f, 0.82f);
                m_headlights.shadows = LightShadows.Soft;
            }
            if (m_headlights != null)
                m_headlights.enabled = wanted;
        }

        /// <summary>
        /// Suspension you can see: the body leans out of corners and dips under braking, more on soft
        /// trucks and lowriders than on a stiff supercar. A motorbike leans into the turn instead.
        /// </summary>
        void UpdateBodyMotion()
        {
            if (m_bodyModel == null || Spec == null || Body == null || Time.deltaTime <= 0f)
                return;
            Vector3 v = Body.linearVelocity;
            Vector3 accel = (v - m_lastVelocity) / Time.deltaTime;
            m_lastVelocity = v;
            m_accel = Vector3.Lerp(m_accel, accel, 1f - Mathf.Exp(-6f * Time.deltaTime));
            float side = Vector3.Dot(m_accel, transform.right), along = Vector3.Dot(m_accel, transform.forward);

            float roll, pitch;
            if (Spec.twoWheeler)
            {
                roll = -Mathf.Clamp(side * 2.4f, -35f, 35f);
                pitch = 0f;
            }
            else
            {
                roll = Mathf.Clamp(side * Spec.bodyRoll, -7f, 7f);
                pitch = Mathf.Clamp(-along * Spec.bodyRoll * 0.5f, -4f, 4f);
            }
            m_roll = Mathf.Lerp(m_roll, roll, 1f - Mathf.Exp(-8f * Time.deltaTime));
            m_pitch = Mathf.Lerp(m_pitch, pitch, 1f - Mathf.Exp(-8f * Time.deltaTime));
            m_bodyModel.localRotation = Quaternion.Euler(m_pitch, 0f, m_roll);
            m_bodyModel.localPosition = m_bodyRest;
            if (Spec.pedal)
                m_pedalPhase += Speed / Mathf.Max(0.2f, m_wheelRadius) / 2.5f * Time.deltaTime;
            if (m_crankPivot != null)
            {
                m_crankPivot.localRotation = Quaternion.Euler(m_pedalPhase * Mathf.Rad2Deg, 0f, 0f);
                // pedals stay level while the cranks turn
                foreach (var (t, rel) in m_pedals)
                    if (t != null) t.rotation = m_bodyModel.rotation * rel;
            }
        }

        void UpdateWheels()
        {
            if (m_spinWheels.Length == 0 || Body == null)
                return;

            // wheels roll at the speed the car is actually moving, and the front pair turns with the steering
            m_wheelAngle = Mathf.Repeat(m_wheelAngle + Speed / m_wheelRadius * Mathf.Rad2Deg * Time.deltaTime, 360f);
            float steerTarget = Driver != null || ai ? LastCommand.steer * 28f : 0f;
            m_steerAngle = Mathf.MoveTowards(m_steerAngle, steerTarget, 140f * Time.deltaTime);

            Quaternion roll = Quaternion.Euler(m_wheelAngle, 0f, 0f);
            foreach (Transform wheel in m_spinWheels)
                wheel.localRotation = roll;
            Quaternion turn = Quaternion.Euler(0f, m_steerAngle, 0f);
            foreach (Transform wheel in m_steerWheels)
                wheel.localRotation = turn;
        }

        void Update()
        {
            UpdateDetail();
            UpdateHeadlights();
            UpdateWheels();
            UpdateDoor();
            UpdateBodyMotion();

            UpdateAiEngine();
            bool aiDriven = Driver == null && ai && m_engine != null && m_engine.Running;
            if ((Driver == null && !aiDriven) || m_engine == null)
                return;

            // the engine: revs climb with road speed through the gears, and with the throttle held
            VehicleCommand cmd = LastCommand;
            float throttle = Mathf.Abs(cmd.Move.y);
            m_engine.Simulate(Speed, throttle, Time.deltaTime);

            // tyres squeal when sliding sideways or on the handbrake at speed
            float side = Mathf.Abs(Vector3.Dot(Body.linearVelocity, transform.right));
            bool handbrake = cmd.handbrake;
            bool skidding = side > 3.5f || (handbrake && Mathf.Abs(Speed) > 5f);
            float slide = Mathf.Clamp01((side - 2.5f) / 6f);
            m_skid.volume = Mathf.MoveTowards(m_skid.volume, skidding ? 0.35f + 0.35f * slide : 0f, 3f * Time.deltaTime);
            m_skid.pitch = 0.9f + 0.25f * slide;
            if (handbrake && !m_handbrakeWas && Driver != null && Sfx.Ready)
                Sfx.PlayAt("Vehicles/Handbrake", transform.position, 0.4f);
            m_handbrakeWas = handbrake;

            if (m_freewheel != null)
                m_freewheel.volume = Mathf.Clamp01(Mathf.Abs(Speed) / 6f) * (throttle > 0.1f ? 0.15f : 0.5f);

            bool horn = !aiDriven && InputSource != null && InputSource.Horn;
            if (horn && !m_horn.isPlaying) m_horn.Play();
            else if (!horn && m_horn.isPlaying) m_horn.Stop();
        }

        bool m_handbrakeWas;

        void EnsureSound()
        {
            if (m_engine != null || !Sfx.Ready)
                return;
            m_engine = gameObject.AddComponent<EngineSound>();
            m_engine.Setup(EngineSound.SetFor(Spec, type), maxSpeed, type == CarType.Tank ? 0.75f : 1f);
            m_skid = Sfx.AddLoop(gameObject, "Vehicles/Skid", true, 0f);
            bool big = Spec != null ? (Spec.cls == VehicleClass.BoxTruck || Spec.cls == VehicleClass.FarmTruck || Spec.cls == VehicleClass.Combine
                || Spec.cls == VehicleClass.Tractor || Spec.cls == VehicleClass.TowTruck) : type == CarType.Truck || type == CarType.Tank;
            m_horn = Sfx.AddLoop(gameObject, big ? "Vehicles/HornTruck" : "Vehicles/HornCar", true, 0.7f);
            if (Spec != null && (Spec.cls == VehicleClass.Motorbike || Spec.cls == VehicleClass.Scooter || Spec.cls == VehicleClass.DirtBike))
                m_horn.pitch = 1.25f;   // a bike's horn is a thin beep
            if (Spec != null && Spec.pedal)
                m_freewheel = Sfx.AddLoop(gameObject, "Vehicles/Freewheel", true, 0f);
        }

        /// <summary>Cars driven by the game (police on a chase) run their engines while someone could hear them.</summary>
        void UpdateAiEngine()
        {
            if (Driver != null || Wrecked)
                return;
            bool wanted = ai && NpcDriver != null && Sfx.Ready
                && (transform.position - WeatherAudio.Listener()).sqrMagnitude < 90f * 90f;
            if (wanted && (m_engine == null || !m_engine.Running))
            {
                EnsureSound();
                if (m_engine != null) { m_engine.StartEngine(false); m_skid.Play(); }
            }
            else if (!wanted && m_engine != null && m_engine.Running)
            {
                m_engine.StopEngine(false);
                m_skid.Stop();
            }
        }

        float m_lastDamage;
        bool m_wasAirborne;

        /// <summary>A rider on a bike, quad or scooter is thrown off by a hard head-on hit at this closing speed.</summary>
        public const float ThrowOffSpeed = 9f;
        public int CrashSounds { get; private set; }
        public const float DriverHurtFrom = 12f, DriverHurtMax = 45f;
        float m_lastDriverHurt = -10f;
        /// <summary>Health the driver lost in the last hard crash (tests).</summary>
        public float LastDriverHurt { get; private set; }

        /// <summary>
        /// How hard a hit is for this car, in metres a second: the closing speed, weighted by the share of the crash
        /// energy this car takes. Equal cars: the closing speed. A 4.2 t tractor into a 1.4 t car: the car feels about
        /// 1.2x, the tractor 0.7x. Walls and other immovable things: the closing speed.
        /// </summary>
        public float CrashSeverity(float closingSpeed, Rigidbody other)
        {
            if (other == null || other.isKinematic || Body == null) return closingSpeed;
            float m1 = Mathf.Max(1f, Body.mass), m2 = Mathf.Max(1f, other.mass);
            return closingSpeed * Mathf.Sqrt(2f * m2 / (m1 + m2));
        }

        /// <summary>The weighted severity of the last collision (tests).</summary>
        public float LastCrashSeverity { get; private set; }

        /// <summary>Closing speed of the last crash, in metres a second (for tests).</summary>
        public float LastCrashImpact { get; private set; }
        /// <summary>Closing speed of the hardest car-or-wall contact so far, hard enough to dent or not (for tests).</summary>
        public float PeakContactImpact { get; private set; }
        /// <summary>Closing speed of the last contact of any kind (for tests).</summary>
        public float LastContactImpact { get; private set; }
        /// <summary>True when the last FixedUpdate skipped the yaw overwrite because of a fresh crash (tests).</summary>
        public bool SteerYielded { get; private set; }
        /// <summary>Body yaw after the steer block, still in FixedUpdate, before the solver runs (tests).</summary>
        public float YawAfterSteer { get; private set; }
        public float LastCrashTime => m_lastCrashTime;
        /// <summary>True after a hit hard enough to crack lamps or glass.</summary>
        public bool LightsBroken { get; private set; }

        /// <summary>True for people of any kind: walkers, drivers and police on foot, ragdolls, the player.</summary>
        public static bool IsPerson(Collider c)
        {
            if (c == null) return false;
            if (c is CharacterController) return true;
            Transform t = c.transform;
            return t.GetComponentInParent<Pedestrian>() != null || t.GetComponentInParent<Occupant>() != null
                || t.GetComponentInParent<Ragdoll>() != null || t.GetComponentInParent<PlayerController>() != null;
        }

        /// <summary>People this car has run into (tests).</summary>
        public int PeopleHit { get; private set; }
        Vector3 m_preVel, m_preAng;

        /// <summary>
        /// Smoke test only: the old rules, where a car-on-car ram could pop one car up onto the other (10 m/s depenetration,
        /// nothing capping the upward speed), for the "before" half of the stacking check.
        /// </summary>
        internal static bool LegacyCrashForTest;
        /// <summary>The fastest a car may be pushed out of an overlap (Unity's 10 m/s throws a car onto its neighbour's roof).</summary>
        const float MaxDepenetration = 2.5f;
        /// <summary>A grounded car hit by another car may not be launched up faster than this (m/s), for a moment after the hit.</summary>
        const float CarHitMaxRise = 1.5f;
        float m_carHitTime = -10f;
        bool m_carHitGrounded;

        void OnCollisionEnter(Collision collision)
        {
            // San Andreas: running people over never wrecks the car. A person is not a wall: no damage, no dent, no
            // explosion, and the car keeps nearly all its speed (a walker's body is kinematic, so without this the
            // car stopped dead or was thrown up as if it had hit a post)
            if (IsPerson(collision.collider))
            {
                PeopleHit++;
                if (Body != null && !Body.isKinematic)
                {
                    Body.linearVelocity = m_preVel * 0.93f;
                    Body.angularVelocity = m_preAng;
                }
                return;
            }
            float impact = collision.relativeVelocity.magnitude;
            bool kerb = collision.contactCount > 0 && collision.GetContact(0).normal.y >= 0.5f;
            LastContactImpact = impact;
            if (!kerb) PeakContactImpact = Mathf.Max(PeakContactImpact, impact);
            if (Spec != null && Spec.riderVisible && Driver != null && impact > ThrowOffSpeed && !kerb)
                Driver.ThrowOff(this, impact);
            // hard knocks against walls and other cars do damage; bumping up kerbs does not.
            // Car-on-car starts taking damage from about 30 km/h (8 m/s) so a 50 km/h ram always shows.
            bool hitCar = collision.rigidbody != null && collision.rigidbody.GetComponent<Car>() != null;
            if (hitCar && !LegacyCrashForTest && Body != null && !Body.isKinematic)
            {
                // a flat ram pushes cars apart along the road; it does not lift one onto the other's roof
                m_carHitTime = Time.time;
                m_carHitGrounded = WheelsOnGround;
                CapCarHitRise(Mathf.Max(0f, m_preVel.y) + CarHitMaxRise);
            }
            float dentMin = hitCar ? 8f : 14f;
            float severity = CrashSeverity(impact, collision.rigidbody);
            LastCrashSeverity = severity;
            if (severity > dentMin && Time.time - m_lastDamage > 0.2f && !kerb)
            {
                m_lastDamage = Time.time;
                LastCrashImpact = impact;
                m_lastCrashTime = Time.time;
                // car-on-car: the first stretch as before (a 50 km/h ram is a bad dent), then twice as steep above that, so
                // a 90 km/h head-on (severity ~19) costs about a third of the car and an 11 m/s bump costs little
                float dmg = hitCar ? Mathf.Min(450f, (severity - 6f) * 8f + Mathf.Max(0f, severity - 12f) * 40f) : Mathf.Min(220f, (severity - 14f) * 6f);
                Damage(dmg);
                if (collision.contactCount > 0 && Deform != null)
                    Deform.DentAt(collision.GetContact(0).point, severity);
                if (impact > 12f)
                    CrashFx.Sparks(collision.GetContact(0).point, collision.GetContact(0).normal, impact);
                if (impact > 16f)
                    BreakLights();
                if (NpcDriver != null && impact > 11f && Game.Instance != null)
                    NpcDriver.Scram(Game.Instance.Player);
            }
            // GTA V: a hard crash hurts the player at the wheel too (belted in: well short of deadly in one hit)
            // and jolts the camera
            if (Driver != null && impact > DriverHurtFrom && Time.time - m_lastDriverHurt > 0.4f
                && (collision.contactCount == 0 || collision.GetContact(0).normal.y < 0.5f))
            {
                m_lastDriverHurt = Time.time;
                LastDriverHurt = Mathf.Min(DriverHurtMax, (impact - DriverHurtFrom) * 1.6f);
                Driver.health = Mathf.Max(1f, Driver.health - LastDriverHurt);
                if (Game.Instance != null && Game.Instance.Rig != null) Game.Instance.Rig.Jolt(Mathf.Clamp(impact / 12f, 0.5f, 3f));
            }
            // a long drop (tests lift the car; kerbs never reach this)
            if (!Exploded && kerb && (impact > 22f || PeakHeight - transform.position.y > 12f))
                Explode();
            if (impact < 5f || Time.time - m_lastCrashTime < 0.25f)
                return;

            // record the hit even when audio is not ready, so steering yields to the collision
            m_lastCrashTime = Time.time;
            if (!Sfx.Ready)
                return;
            Vector3 at = collision.contactCount > 0 ? collision.GetContact(0).point : transform.position;
            if (impact > 13f)
            {
                Sfx.PlayAt("Vehicles/CrashHeavy", at, Mathf.Clamp01(impact / 25f));
                if (impact > 18f) Sfx.PlayAt("Weapons/Glass", at, 0.6f);
            }
            else
                Sfx.PlayAt("Vehicles/CrashLight", at, Mathf.Clamp01(impact / 14f));
            CrashSounds++;
        }

        /// <summary>Smoke test only: the old broken-lamp rule (lamps found by material name alone, tinted rather than replaced), for the "before" half of a check.</summary>
        internal static bool LegacyLampsForTest;

        /// <summary>
        /// A lamp part: named like one (the part or its material), or lit (emission on). Wheel hardware (brake discs, rims) is never a lamp.
        /// A code-built car's "Tail Light" is a plain red paint box: its material name says nothing, so the part name has to be read too.
        /// </summary>
        internal static bool IsLampPart(Renderer r, Material m)
        {
            if (r == null || r is ParticleSystemRenderer) return false;
            string rn = r.name.ToLowerInvariant(), mn = m != null ? m.name.ToLowerInvariant() : "";
            if (CarModel.IsBrakeHardware(rn) || CarModel.IsBrakeHardware(mn) || CarModel.IsWheelPart(r.name)) return false;
            foreach (string token in new[] { "lamp", "light", "lens", "tail", "head", "indicator", "blinker", "brake" })
                if (rn.Contains(token) || mn.Contains(token)) return true;
            if (m != null && m.HasProperty("_EmissionColor") && m.IsKeywordEnabled("_EMISSION"))
                return m.GetColor("_EmissionColor").maxColorComponent > 0.05f;
            return false;
        }

        /// <summary>Breaks the lamps (tests).</summary>
        public void BreakLightsForTest() => BreakLights();

        void BreakLights()
        {
            if (LightsBroken) return;
            LightsBroken = true;
            foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                if (LegacyLampsForTest)
                {
                    string n = r.sharedMaterial != null ? r.sharedMaterial.name.ToLowerInvariant() : r.name.ToLowerInvariant();
                    if (!(n.Contains("lamp") || n.Contains("light") || n.Contains("lens") || n.Contains("tail") || n.Contains("head")))
                        continue;
                    var old = r.materials;
                    for (int i = 0; i < old.Length; i++)
                    {
                        old[i].DisableKeyword("_EMISSION");
                        if (old[i].HasProperty("_EmissionColor")) old[i].SetColor("_EmissionColor", Color.black);
                        if (old[i].HasProperty("_Color")) old[i].color *= 0.25f;
                    }
                    r.materials = old;
                    continue;
                }
                // a smashed lamp is a dark cracked lens, not a red glow: swap the lamp's material for a dark one
                Material[] shared = r.sharedMaterials;
                var mats = new Material[shared.Length];
                bool any = false;
                for (int i = 0; i < shared.Length; i++)
                {
                    bool lamp = IsLampPart(r, shared[i]);
                    mats[i] = lamp ? CarModel.BrokenLens() : shared[i];
                    any |= lamp;
                }
                if (any) r.sharedMaterials = mats;
            }
            if (m_headlights != null) m_headlights.enabled = false;
        }

        /// <summary>Position next to the driver's door where a player can stand.</summary>
        public Vector3 ExitPosition => transform.TransformPoint(m_standLocal);

        public void Repair()
        {
            if (Wrecked) return;
            health = maxHealth;
            EngineDead = false;
            if (Deform != null) Deform.Restore();
        }

        /// <summary>Kills the engine without blowing the car up. Repair brings it back.</summary>
        public void KillEngine()
        {
            if (Wrecked) return;
            EngineDead = true;
        }

        /// <summary>Detonates the car: wrecked, engine gone, a flash at its centre.</summary>
        public void Explode()
        {
            if (Exploded) return;
            Exploded = true;
            EngineDead = true;
            if (!Wrecked) Wreck();
            // whoever is inside does not survive a blast (one death, through the player's state machine)
            if (Driver != null) Driver.Hurt(Driver.health + Driver.armour + 1f, false);
            Sfx.PlayAt("Vehicles/CrashHeavy", transform.position, 1f);
            var flash = new GameObject("Blast");
            flash.transform.position = transform.position + Vector3.up * 0.8f;
            var light = flash.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.65f, 0.25f);
            light.intensity = 8f;
            light.range = 18f;
            Object.Destroy(flash, 0.4f);
        }

        /// <summary>True once the car has been destroyed. A wreck cannot be driven.</summary>
        public bool Wrecked { get; private set; }
        /// <summary>The engine has died: the car will coast and steer, but it will not pull away.</summary>
        public bool EngineDead { get; private set; }
        /// <summary>The car exploded after a long drop or being wrecked from a hard fall.</summary>
        public bool Exploded { get; private set; }
        public float PeakHeight { get; private set; }
        public VehicleDeform Deform { get; private set; }

        /// <summary>Records the current height as a fall peak (used after a test lifts the car).</summary>
        public void RecordHeight()
        {
            PeakHeight = Mathf.Max(PeakHeight, transform.position.y);
        }

        /// <summary>Takes damage from bullets and hard crashes. At zero the car blows up.</summary>
        public void Damage(float amount)
        {
            if (Wrecked || amount <= 0f)
                return;
            health -= amount;
            if (!EngineDead && health <= maxHealth * 0.18f)
            {
                EngineDead = true;
                CrashFx.EnsureSmoke(this);
            }
            if (health <= 0f)
                Wreck();
        }

        void Wreck()
        {
            Wrecked = true;
            health = 0f;
            ai = false;

            Game game = Game.Instance;
            PlayerController player = game != null ? game.Player : null;
            if (player != null)
            {
                if (Driver == player)
                {
                    player.ExitCar();
                    player.health -= 60f;
                }
                else if (player.CurrentCar == null && Vector3.Distance(player.transform.position, transform.position) < 7f)
                {
                    player.health -= 35f;
                }
            }

            // burnt out: everything turns to charcoal
            Material soot = Prims.Mat(new Color(0.05f, 0.05f, 0.05f));
            foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
            {
                Material[] mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = soot;
                r.sharedMaterials = mats;
            }
            if (m_headlights != null) m_headlights.enabled = false;
            if (m_engine != null) m_engine.StopEngine(false);
            if (m_horn != null) m_horn.Stop();
            if (m_skid != null) m_skid.Stop();

            if (Sfx.Ready)
            {
                Sfx.PlayAt("Vehicles/Explosion", transform.position, 1f);
                Sfx.PlayAt("Weapons/Glass", transform.position, 0.8f);
            }
            Weapons.Flash(transform.position + Vector3.up * 1.5f, 6f, new Color(1f, 0.55f, 0.15f), 0.35f);
            if (Body != null)
                Body.AddForce(Vector3.up * 5f + Random.insideUnitSphere * 2f, ForceMode.VelocityChange);
            Destroy(gameObject, 60f);
        }

        Color m_paint;
        public Color PaintColor => m_paint;
        public static int PaintCount => Paints.Length;
        public static Color PaintAt(int index) => Paints[((index % Paints.Length) + Paints.Length) % Paints.Length];

        /// <summary>Repaints the body. Returns false if this car has no paintable body (the taxi keeps its livery).</summary>
        public bool Respray(int paintIndex)
        {
            Color next = Paints[((paintIndex % Paints.Length) + Paints.Length) % Paints.Length];
            Material from = CarModel.PaintMat(m_paint), to = CarModel.PaintMat(next);
            bool changed = false;
            foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
            {
                Material[] mats = r.sharedMaterials;
                bool touched = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == from) { mats[i] = to; touched = true; }
                }
                if (touched) { r.sharedMaterials = mats; changed = true; }
            }
            if (changed)
                m_paint = next;
            return changed;
        }

        /// <summary>Index of the current paint in the palette, or -1 for a special colour.</summary>
        public int PaintIndex => System.Array.IndexOf(Paints, m_paint);

        /// <summary>True when at least one wheel or the body centre has a non-self ground contact.</summary>
        public bool WheelsOnGround { get; private set; }
        Vector3 m_groundNormal = Vector3.up;

        // Ignore Raycast (2), Water (4) and UI (5): roads and scenery stay on Default.
        static readonly int GroundMask = ~((1 << 2) | (1 << 4) | (1 << 5));

        bool IsOwnCollider(Collider col)
        {
            if (col == null) return false;
            if (col.attachedRigidbody != null && col.attachedRigidbody == Body) return true;
            return col.transform == transform || col.transform.IsChildOf(transform);
        }

        bool HitGround(Vector3 origin, float distance, out RaycastHit best)
        {
            best = default;
            RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, distance, GroundMask, QueryTriggerInteraction.Ignore);
            float nearest = float.MaxValue;
            bool found = false;
            for (int i = 0; i < hits.Length; i++)
            {
                RaycastHit hit = hits[i];
                if (IsOwnCollider(hit.collider)) continue;
                // another car's roof is not the road
                if (hit.collider.GetComponentInParent<Car>() != null) continue;
                if (hit.normal.y < 0.35f) continue;
                if (hit.distance < nearest)
                {
                    nearest = hit.distance;
                    best = hit;
                    found = true;
                }
            }
            return found;
        }

        bool IsGrounded()
        {
            int contacts = 0;
            m_groundNormal = Vector3.up;
            float flattest = 0f;
            float wx = Mathf.Max(0.2f, m_size.x * 0.5f - 0.15f);
            float wz = Mathf.Max(0.2f, m_size.z * 0.33f);
            float lift = 0.45f;
            float reach = lift + 0.5f;
            Vector3[] origins =
            {
                transform.TransformPoint(new Vector3(-wx, lift,  wz)),
                transform.TransformPoint(new Vector3( wx, lift,  wz)),
                transform.TransformPoint(new Vector3(-wx, lift, -wz)),
                transform.TransformPoint(new Vector3( wx, lift, -wz)),
                transform.position + Vector3.up * 0.6f
            };
            for (int i = 0; i < origins.Length; i++)
            {
                if (HitGround(origins[i], i == 4 ? 1.2f : reach, out RaycastHit hit))
                {
                    contacts++;
                    // keep the steepest slope we are on (smallest normal.y)
                    if (contacts == 1 || hit.normal.y < flattest)
                    {
                        flattest = hit.normal.y;
                        m_groundNormal = hit.normal;
                    }
                }
            }
            WheelsOnGround = contacts > 0;
            return WheelsOnGround;
        }

        /// <summary>Water above the car's middle: the cabin is flooded (stays true; a flooded car is a write-off).</summary>
        public bool Flooded { get; private set; }
        /// <summary>How deep the car's middle is under the water surface (0 when dry).</summary>
        public float WaterDepth { get; private set; }
        public const float FloodDepth = 0.45f;

        void UpdateFlooding(ref Vector2 move)
        {
            if (Body == null) return;
            Vector3 mid = Body.worldCenterOfMass;
            float? surface = Water.Surface(mid);
            WaterDepth = surface.HasValue ? Mathf.Max(0f, surface.Value - mid.y) : 0f;
            if (!Flooded && WaterDepth > FloodDepth && Water.Depth(mid) > 1.2f)
            {
                Flooded = true;
                if (Sfx.Ready) Sfx.PlayAt("Water/SplashBig", transform.position, 0.8f);
            }
            if (WaterDepth > 0f)
            {
                // water drag on the body: the car's own physics, not a second writer
                Vector3 v = Body.linearVelocity;
                Body.AddForce(-new Vector3(v.x, 0f, v.z) * Body.mass * 0.9f, ForceMode.Force);
            }
            if (!Flooded) return;
            move = Vector2.zero;
            if (Driver != null)
            {
                PlayerController p = Driver;
                if (!p.Busy) p.ExitCar();
            }
            if (NpcDriver != null && NpcDriver.Seated && !NpcDriver.Busy)
                NpcDriver.GetOut();
        }

        void CapCarHitRise(float cap)
        {
            if (!m_carHitGrounded) return;
            Vector3 v = Body.linearVelocity;
            if (v.y > cap) { v.y = cap; Body.linearVelocity = v; }
        }

        void FixedUpdate()
        {
            if (Body != null)
            {
                Body.maxDepenetrationVelocity = LegacyCrashForTest ? 10f : MaxDepenetration;
                if (!LegacyCrashForTest && Time.time - m_carHitTime < 0.6f && !Body.isKinematic) CapCarHitRise(CarHitMaxRise);
                m_preVel = Body.linearVelocity; m_preAng = Body.angularVelocity;
            }
            Vector2 move = Vector2.zero;
            bool handbrake = Time.time >= CoastUntil; // a parked car holds still (one just bailed out of rolls on)

            // every driver (the player, a police officer) goes through the same IVehicleInput command and the same physics below
            IVehicleInput source = InputSource;
            if (source != null)
            {
                VehicleCommand cmd = source.Read(this).Clamped();
                LastCommand = cmd;
                move = cmd.Move;
                handbrake = cmd.handbrake;
            }
            else LastCommand = default;

            // deep water (movement's swimmable sea meets the vehicles): a car that drives into the sea floods, its
            // engine stops answering, and whoever is at the wheel gets out and swims (INT-A1); nobody can get back in
            UpdateFlooding(ref move);

            if (Wrecked)
            {
                move = Vector2.zero;
                // a wreck being towed must roll; the handbrake would fight the hook
                handbrake = !Trailer.IsHooked(this);
            }
            else if (EngineDead)
            {
                // dead engine: you can still steer and coast, but the throttle does nothing
                move = new Vector2(move.x, 0f);
            }

            bool grounded = IsGrounded();
            if (!grounded)
                PeakHeight = Mathf.Max(PeakHeight, transform.position.y);
            else if (Body != null && Body.linearVelocity.y > -1f)
                PeakHeight = transform.position.y;

            // a long drop also blows the car up here if the landing collision was missed
            if (!Exploded && grounded && m_wasAirborne && PeakHeight - transform.position.y > 12f)
                Explode();
            m_wasAirborne = !grounded;

            // curb hops: only clip a pop while the wheels are on almost-flat ground (a kerb top is flat).
            // on a ramp (or in the air) the upward speed is left alone.
            if (grounded && m_groundNormal.y > 0.98f && Body.linearVelocity.y > 2f)
            {
                Vector3 current = Body.linearVelocity;
                current.y = 2f;
                Body.linearVelocity = current;
            }

            if (!grounded)
                return;

            Vector3 v = Body.linearVelocity;
            Vector3 fwd = transform.forward;
            Vector3 right = transform.right;
            float forwardSpeed = Vector3.Dot(v, fwd);
            float sideSpeed = Vector3.Dot(v, right);

            // engine and brakes
            if (Mathf.Abs(move.y) > 0.01f)
            {
                bool braking = Mathf.Sign(move.y) != Mathf.Sign(forwardSpeed) && Mathf.Abs(forwardSpeed) > 1f;
                float limit = move.y > 0f ? maxSpeed : maxSpeed * 0.35f;
                // the torque curve: plenty of push off the line, less as the car nears its top speed
                float push = braking ? 2.2f : Vehicles.Torque(Spec, Mathf.Abs(forwardSpeed) / maxSpeed);
                if (braking || Mathf.Abs(forwardSpeed) < limit)
                    Body.AddForce(fwd * (move.y * acceleration * push), ForceMode.Acceleration);
            }
            else
            {
                // rolling resistance
                Body.AddForce(-fwd * forwardSpeed * 0.6f, ForceMode.Acceleration);
            }

            if (handbrake)
                Body.AddForce(-fwd * forwardSpeed * 3.5f, ForceMode.Acceleration);

            // tyres resist sliding sideways; less so on the handbrake
            float g = handbrake && Driver != null ? grip * (Spec != null ? Spec.drift : 0.35f) : grip;
            // a fresh collision's sideways impulse must stand; grip would cancel the bounce
            bool yieldToCollision = Time.time < m_lastCrashTime + 0.18f;
            if (yieldToCollision) g *= 0.2f;
            Body.AddForce(-right * sideSpeed * g / Time.fixedDeltaTime, ForceMode.Acceleration);

            // steering only works while rolling, and flips in reverse.
            // do not overwrite yaw after a crash: the solver just set it
            SteerYielded = yieldToCollision;
            if (!yieldToCollision)
            {
                float steerFactor = Mathf.Clamp(forwardSpeed / 6f, -1f, 1f);
                float yawRate = move.x * turnRate * steerFactor * Mathf.Deg2Rad;
                Vector3 av = Body.angularVelocity;
                av.y = Mathf.Lerp(av.y, yawRate, Spec != null ? Spec.steerResponse : 0.25f);
                Body.angularVelocity = av;
            }
            YawAfterSteer = Body.angularVelocity.y;
        }
    }

    /// <summary>
    /// A car model's driving position, from the markers the converter bakes into it (Blender/vehicles/tevy_convert.py):
    /// seat cushion, a point up the seat back, roof lining over the head, steering wheel, the two hand holds on its rim
    /// and the floor by the pedals. Shared by parked cars and traffic.
    /// </summary>
    public class Cabin
    {
        public Transform seat, back, roof, wheel, gripL, gripR, footL, footR;
        /// <summary>How big a driver fits (the seat back marker is 0.5 m x this from the seat).</summary>
        public float scale = 1f;

        /// <summary>The seated body's feet-level root in the car's space: hips (0.53 up when seated) just above the cushion.</summary>
        public Vector3 RootLocal(Transform car) =>
            car.InverseTransformPoint(seat.position) + Vector3.up * (CharacterAnimator.HipClearance - CharacterAnimator.SeatedHipHeight);

        /// <summary>Puts a body at this wheel (call with the body's root already at RootLocal).</summary>
        public void Pose(CharacterAnimator body)
        {
            body.SetSeated(0f);
            body.SetRide(1f, 0f, 0f, 0f);
            body.SetDriveTargets(seat, back, roof, footL, footR, gripL, gripR, scale);
        }

        public static Cabin Find(Transform model, Transform car)
        {
            var named = new Dictionary<string, Transform>();
            foreach (Transform t in model.GetComponentsInChildren<Transform>(true))
                if (t.name.StartsWith("anchor cabin") && !named.ContainsKey(t.name)) named[t.name] = t;
            Transform Get(string n) => named.TryGetValue(n, out Transform t) ? t : null;
            void Pair(Transform a, Transform b, out Transform left, out Transform right)
            {
                // left and right by where they are (the car's left is -X)
                if (a != null && b != null && car.InverseTransformPoint(a.position).x > car.InverseTransformPoint(b.position).x) (a, b) = (b, a);
                left = a; right = b;
            }
            var c = new Cabin { seat = Get("anchor cabin seat"), back = Get("anchor cabin back"), roof = Get("anchor cabin roof"), wheel = Get("anchor cabin wheel") };
            if (c.seat == null || c.back == null)
                return null;
            Pair(Get("anchor cabin grip left"), Get("anchor cabin grip right"), out c.gripL, out c.gripR);
            Pair(Get("anchor cabin foot left"), Get("anchor cabin foot right"), out c.footL, out c.footR);
            if (c.gripL == null || c.gripR == null)
                return null;
            c.scale = Mathf.Clamp(Vector3.Distance(c.back.position, c.seat.position) / 0.5f, 0.8f, 1.05f);
            return c;
        }
    }
}
