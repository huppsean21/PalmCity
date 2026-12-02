using System.Collections.Generic;
using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// Cars that drive themselves around the road grid: they keep to the right-hand inner lane,
    /// stop for red lights and for anything in front of them, and turn at junctions.
    /// A traffic car is light (no physics); the moment the player takes it or something hits it,
    /// it turns into a normal car.
    /// </summary>
    public class Traffic : MonoBehaviour
    {
        public static Traffic Instance { get; private set; }

        public readonly List<TrafficCar> Cars = new List<TrafficCar>();
        /// <summary>How many cars to keep driving; below zero, follow the density setting (see Density).</summary>
        public int target = -1;
        public int TargetNow { get; private set; }
        /// <summary>Cars ever built and cars waiting in the pool. Cars that leave the ring go back in the pool
        /// and are reused somewhere else; only a car that turns into a normal car is gone for good.</summary>
        public int Created { get; private set; }
        public int Pooled => m_pool.Count;
        /// <summary>The cars this spawner built that are waiting in the pool (tests also add cars of their own, which it never counted).</summary>
        public int PooledSpawned { get { int n = 0; foreach (TrafficCar c in m_pool) if (c != null && c.Spawned) n++; return n; } }
        /// <summary>Of the cars now driving, those the spawner built (not ones a test put on the road).</summary>
        public int ActiveSpawned { get { int n = 0; foreach (TrafficCar c in Cars) if (c != null && c.Spawned) n++; return n; } }
        public int ConvertedSpawned { get; private set; }
        public int Recycled { get; private set; }
        readonly List<TrafficCar> m_pool = new List<TrafficCar>();
        readonly List<Vector3> m_centres = new List<Vector3>();
        /// <summary>Tests hold the traffic still so it cannot get in the way.</summary>
        public bool frozen;
        public float minSpawnDistance = 110f;
        public int Converted { get; private set; }

        public const float LaneOffset = 1.8f;
        static readonly int[] Dx = { 1, 0, -1, 0 }, Dz = { 0, 1, 0, -1 };
        float m_nextSpawn, m_nextCull;

        public static Vector3 Forward(int dir) => new Vector3(Dx[dir], 0f, Dz[dir]);
        public static Vector3 Right(int dir) => new Vector3(Dz[dir], 0f, -Dx[dir]);
        public static Vector3 Node(int i, int j) => new Vector3(CityBuilder.RoadCentre(i), 0f, CityBuilder.RoadCentre(j));
        public static bool Valid(int i, int j) => i >= 0 && j >= 0 && i <= CityBuilder.Blocks && j <= CityBuilder.Blocks;
        public static int NextI(int i, int dir) => i + Dx[dir];
        public static int NextJ(int j, int dir) => j + Dz[dir];

        void Awake() { Instance = this; }

        void Update()
        {
            Cars.RemoveAll(c => c == null);
            Density.Centres(m_centres);
            if (m_centres.Count == 0)
                m_centres.Add(Vector3.zero);

            if (Density.HostSpawns)
            {
                TargetNow = target >= 0 ? target : Density.Total(m_centres, Density.CarsNear);

                // cars that have left the ring go back in the pool (the furthest unseen first when there are too many)
                int excess = Cars.Count - TargetNow;
                for (int i = Cars.Count - 1; i >= 0; i--)
                {
                    TrafficCar car = Cars[i];
                    float d = Density.Nearest(m_centres, car.transform.position);
                    if (d > Density.CarsDespawn || (excess > 0 && d > 130f && !Density.InView(car.transform.position)))
                    {
                        Despawn(car);
                        excess--;
                    }
                }

                int missing = TargetNow - Cars.Count;
                if (missing > 0 && Time.time >= m_nextSpawn)
                {
                    bool filling = Time.timeSinceLevelLoad < 2f || missing > 4;
                    m_nextSpawn = Time.time + (filling ? 0f : 0.4f);
                    for (int n = filling ? Mathf.Min(missing, 3) : 1; n > 0; n--)
                        TrySpawn(m_centres[Random.Range(0, m_centres.Count)]);
                }
            }

            // far cars cast no shadows; very far ones are not drawn
            if (Time.time >= m_nextCull && Camera.main != null)
            {
                m_nextCull = Time.time + 0.5f;
                Vector3 eye = Camera.main.transform.position;
                foreach (TrafficCar car in Cars)
                    car.SetDetail(Vector3.Distance(eye, car.transform.position));
            }
        }

        void Despawn(TrafficCar car)
        {
            Cars.Remove(car);
            car.gameObject.SetActive(false);
            m_pool.Add(car);
            Recycled++;
        }

        /// <summary>Puts every car back in the pool (tests, a new game).</summary>
        public void Clear()
        {
            for (int i = Cars.Count - 1; i >= 0; i--)
                if (Cars[i] != null) Despawn(Cars[i]);
            Cars.Clear();
        }

        readonly List<StreetGrid> m_grids = new List<StreetGrid>();

        void TrySpawn(Vector3 centre)
        {
            float near = Mathf.Max(minSpawnDistance, Density.CarsSpawnMin);
            RoadNet.Within(centre, Density.CarsSpawnMax, m_grids);
            if (m_grids.Count == 0)
                return;
            StreetGrid home = RoadNet.Nearest(centre);

            for (int attempt = 0; attempt < 16; attempt++)
            {
                // mostly the streets of the district the player is in, some on the roads and bridges nearby
                StreetGrid g = Random.value < 0.7f && home != null && m_grids.Contains(home) ? home : m_grids[Random.Range(0, m_grids.Count)];
                int ci = g.NearestI(centre.x), cj = g.NearestJ(centre.z);
                int i = Mathf.Clamp(ci + Random.Range(-3, 4), 0, g.Nx - 1), j = Mathf.Clamp(cj + Random.Range(-3, 4), 0, g.Nz - 1), dir = Random.Range(0, 4);
                int ni = NextI(i, dir), nj = NextJ(j, dir);
                if (!g.Valid(ni, nj))
                    continue;

                // anywhere along the road between the two junctions (long country and highway roads too)
                Vector3 a = g.Node(i, j), b = g.Node(ni, nj);
                float len = Vector3.Distance(a, b);
                float lo = Mathf.Min(0.45f, 12f / Mathf.Max(1f, len)), t = Random.Range(lo, 1f - lo);
                Vector3 pos = Vector3.Lerp(a, b, t) + Right(dir) * LaneOffset;
                float d = Density.Nearest(m_centres, pos);
                if (d < near || d > Density.CarsSpawnMax)
                    continue;
                float dist = d;
                if (d < 140f && attempt < 12 && Density.InView(pos))
                    continue;
                if (Camera.main != null)
                {
                    Vector3 to = pos - Camera.main.transform.position;
                    to.y = 0f;
                    // don't pop in beside or behind the camera at mid range
                    if (to.sqrMagnitude > 1f && Vector3.Dot(Camera.main.transform.forward, to.normalized) < 0.2f && dist < 160f)
                        continue;
                }
                bool tight = false;
                for (int c = 0; c < Cars.Count; c++)
                    if (Cars[c] != null && Vector3.Distance(Cars[c].transform.position, pos) < 14f)
                    { tight = true; break; }
                if (tight)
                    continue;
                if (Physics.CheckBox(pos + Vector3.up * 1.2f, new Vector3(2.6f, 0.7f, 3.4f)))
                    continue;

                // downtown sees more cabs and fast cars, the outskirts more pickups, vans and lowriders (feature/vehicles);
                // a parked-away car of the same class comes back out of the pool before a new one is built (feature/density)
                VehicleSpec spec = Vehicles.PickForStreet(pos);
                // world map (feature/world): farmland is mostly pickups and farm trucks, the docks lorries
                float trucks = g.farm ? 0.75f : g.district == District.Docks ? 0.5f : 0f;
                if (Random.value < trucks)
                    spec = Vehicles.Get(g.farm ? (Random.value < 0.5f ? VehicleClass.FarmTruck : VehicleClass.Pickup) : VehicleClass.BoxTruck);
                CarType type = spec.body;
                TrafficCar car = null;
                for (int k = m_pool.Count - 1; k >= 0; k--)
                {
                    if (m_pool[k] == null) { m_pool.RemoveAt(k); continue; }
                    // only a car of the same class comes back (feature/world found that handing back any spare turned
                    // farm trucks into downtown sedans; with per-class models it would also swap models)
                    if (m_pool[k].Spec == spec) { car = m_pool[k]; m_pool.RemoveAt(k); break; }
                }
                if (car != null)
                {
                    car.Reuse(g, pos, dir, ni, nj);
                    // a car a test put on the road and the spawner has now taken in: from here it is the spawner's, and counted
                    if (!car.Spawned) Created++;
                }
                else
                {
                    car = TrafficCar.Create(this, g, spec, Vehicles.PickPaint(spec), pos, dir, ni, nj);
                    Created++;
                }
                car.Spawned = true;
                Cars.Add(car);
                return;
            }
        }

        /// <summary>Turns the nearest traffic car within reach into a normal car the player can take.</summary>
        public Car ConvertNear(Vector3 position, float reach)
        {
            TrafficCar best = null;
            float bestDist = reach;
            foreach (TrafficCar car in Cars)
            {
                if (car == null)
                    continue;
                float d = Vector3.Distance(car.transform.position, position);
                if (d < bestDist) { bestDist = d; best = car; }
            }
            return best != null ? best.Convert() : null;
        }

        public void NoteConverted(TrafficCar car)
        {
            Cars.Remove(car);
            Converted++;
            if (car != null && car.Spawned) ConvertedSpawned++;
            m_nextSpawn = Time.time + 6f;
        }
    }

    public class TrafficCar : MonoBehaviour
    {
        public CarType type;
        /// <summary>True for a car the traffic spawner built or reused, false for one a test put on the road itself.</summary>
        public bool Spawned { get; set; }
        public VehicleSpec Spec { get; private set; }
        public string ModelName { get; private set; }
        public int paintIndex;
        public float Speed { get; private set; }
        public bool Fleeing { get; private set; }
        public bool SlowingForTurn { get; private set; }
        public float LastAccel { get; private set; }
        /// <summary>How quickly this car's heading is changing, in degrees a second (for the no-snap check).</summary>
        public float YawRate { get; private set; }

        public static int Fled { get; private set; }

        /// <summary>The driver floors it and ignores red lights, trying to get away from the player.</summary>
        public void Flee()
        {
            if (Fleeing) return;
            Fleeing = true;
            Fled++;
            m_cruise = (Spec != null ? Spec.maxSpeed : 28f) * 0.95f;
        }
        public float Travelled { get; private set; }
        public bool Waiting { get; private set; }

        Traffic m_traffic;
        StreetGrid m_grid;
        /// <summary>The streets this car is driving on.</summary>
        public StreetGrid Grid => m_grid;
        Rigidbody m_body;
        Transform[] m_spin;
        Renderer[] m_renderers;
        float m_wheelRadius = 0.35f, m_halfLength = 2.2f, m_cruise, m_yaw, m_blocked, m_ignoreUntil;
        int m_dir, m_ni, m_nj, m_nextDir, m_detail = -1;
        bool m_turning, m_planned, m_gone;
        Vector3 m_goal;

        // the driver, in plain view behind the wheel while the car is near (a pooled body, posed once and then frozen)
        Cabin m_cabin;
        Occupant.Role m_driverRole;
        CharacterAnimator m_driver;
        Vector3 m_driverRoot;
        /// <summary>Distance within which a traffic car's driver is drawn.</summary>
        public const float DriverRange = 65f;
        public CharacterAnimator DriverBody => m_driver;
        public bool HasCabin => m_cabin != null;
        public Cabin Cabin => m_cabin;

        public static TrafficCar Create(Traffic traffic, CarType type, int paintIndex, Vector3 position, int dir, int ni, int nj)
            => Create(traffic, null, Vehicles.ForType(type), paintIndex, position, dir, ni, nj);

        public static TrafficCar Create(Traffic traffic, VehicleSpec spec, int paintIndex, Vector3 position, int dir, int ni, int nj, string model = null)
            => Create(traffic, null, spec, paintIndex, position, dir, ni, nj, model);

        public static TrafficCar Create(Traffic traffic, StreetGrid grid, CarType type, int paintIndex, Vector3 position, int dir, int ni, int nj)
            => Create(traffic, grid, Vehicles.ForType(type), paintIndex, position, dir, ni, nj);

        public static TrafficCar Create(Traffic traffic, StreetGrid grid, VehicleSpec spec, int paintIndex, Vector3 position, int dir, int ni, int nj, string model = null)
        {
            CarType type = spec.body;
            var go = new GameObject("Traffic " + spec.name);
            go.transform.SetPositionAndRotation(new Vector3(position.x, 0.03f, position.z), Quaternion.LookRotation(Traffic.Forward(dir)));
            var car = go.AddComponent<TrafficCar>();
            car.m_traffic = traffic;
            car.m_grid = grid ?? RoadNet.Core;
            car.type = type;
            car.Spec = spec;
            car.paintIndex = paintIndex;
            car.m_dir = dir; car.m_ni = ni; car.m_nj = nj;
            car.m_yaw = go.transform.eulerAngles.y;
            // heavy vehicles keep to a gentler pace, quick ones a little brisker; highways run fast (feature/world)
            car.m_cruise = (car.m_grid.highway ? Random.Range(17f, 24f) : Random.Range(9f, 13f)) * Mathf.Clamp(spec.maxSpeed / 38f, 0.8f, 1.12f);

            Vector3 size = spec.size;
            car.m_halfLength = size.z * 0.5f;
            model = model ?? spec.models[Random.Range(0, spec.models.Length)];
            CarModel.Build(go.transform, type, Car.PaintAt(paintIndex), size, out car.m_spin, out _, out car.m_wheelRadius, out _, out _, out _, paintIndex,
                model, spec.paintable || spec.cls == VehicleClass.Police);
            car.ModelName = CarModel.LastModelName;
            if (CarModel.LastModelRoot != null)
                CarModel.LastModelRoot.localPosition += Vector3.up * spec.rideHeight;
            NightLights.AddCar(go.transform, size);
            car.m_renderers = go.GetComponentsInChildren<Renderer>();
            var lod = go.AddComponent<LODGroup>();
            lod.fadeMode = LODFadeMode.CrossFade;
            lod.animateCrossFading = true;
            Renderer[] all = car.m_renderers;
            lod.SetLODs(new[]
            {
                new LOD(0.14f, all),
                new LOD(0.04f, all),
                new LOD(0.008f, all)
            });
            lod.RecalculateBounds();
            if (CarModel.LastModelRoot != null && !spec.riderVisible)
                car.m_cabin = Cabin.Find(CarModel.LastModelRoot, go.transform);
            if (car.m_cabin != null)
                car.m_driverRoot = car.m_cabin.RootLocal(go.transform);
            car.m_driverRole = Occupant.RoleFor(spec);
            // drawn at the right detail (and with its driver) from the first frame, not the next half-second check
            if (Camera.main != null)
                car.SetDetail(Vector3.Distance(Camera.main.transform.position, go.transform.position));

            var box = go.AddComponent<BoxCollider>();
            box.size = size;
            box.center = new Vector3(0f, 0.35f + size.y * 0.5f, 0f);
            car.m_body = go.AddComponent<Rigidbody>();
            car.m_body.isKinematic = true;
            car.m_body.interpolation = RigidbodyInterpolation.Interpolate;
            // speculative CCD so a kinematic MovePosition still sees the player's car instead of passing through
            car.m_body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

            car.m_goal = car.ExitPoint();
            return car;
        }

        /// <summary>Back out of the pool: a new place on the road, ready to drive.</summary>
        public void Reuse(StreetGrid grid, Vector3 position, int dir, int ni, int nj)
        {
            m_grid = grid ?? RoadNet.Core;
            Vector3 at = new Vector3(position.x, 0.03f, position.z);
            Quaternion rotation = Quaternion.LookRotation(Traffic.Forward(dir));
            transform.SetPositionAndRotation(at, rotation);
            m_dir = dir; m_ni = ni; m_nj = nj;
            m_yaw = rotation.eulerAngles.y;
            m_cruise = (m_grid.highway ? Random.Range(17f, 24f) : Random.Range(9f, 13f)) * (Spec != null ? Mathf.Clamp(Spec.maxSpeed / 38f, 0.8f, 1.12f) : 1f);
            Speed = 0f;
            m_turning = false;
            m_planned = false;   // a turn planned on the last trip (maybe on another grid) is forgotten
            m_gone = false;
            m_blocked = 0f;
            m_ignoreUntil = 0f;
            m_detail = -1;
            m_goal = ExitPoint();
            gameObject.SetActive(true);
            if (m_body != null)
            {
                m_body.position = at;
                m_body.rotation = rotation;
            }
        }

        Vector3 ExitPoint() => m_grid.Node(m_ni, m_nj) - Traffic.Forward(m_dir) * 10f + Traffic.Right(m_dir) * Traffic.LaneOffset;

        public void SetDetail(float distance)
        {
            // never snap renderers off at a hard distance — LODGroup cross-fades the far end
            int detail = distance < 65f ? 0 : distance < 260f ? 1 : 2;
            if (detail == m_detail)
                return;
            m_detail = detail;
            foreach (Renderer r in m_renderers)
            {
                if (r == null) continue;
                r.shadowCastingMode = detail == 0 ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            ShowDriver(detail == 0);
        }

        /// <summary>Draws the driver at the wheel (or puts the body back in the pool).</summary>
        public void ShowDriver(bool show)
        {
            if (show && m_driver == null && m_cabin != null && !m_gone)
            {
                m_driver = TrafficDrivers.Take(m_driverRole);
                // riding in the car itself, so it moves with it exactly
                Transform holder = TrafficDrivers.Holder(m_driver);
                holder.SetParent(transform, false);
                holder.SetLocalPositionAndRotation(m_driverRoot, Quaternion.identity);
                m_driver.enabled = true;
                m_cabin.Pose(m_driver);
                m_driver.SnapRide();
                m_driver.ApplyRidePose();
                // the pose never changes relative to the car: freeze it, and the body just rides along
                m_driver.enabled = false;
            }
            else if (!show && m_driver != null)
            {
                TrafficDrivers.Give(m_driver);
                m_driver = null;
            }
        }

        // engine note for the handful of traffic cars close to the ear, so the street sounds busy as they pass
        EngineSound m_engine;
        float m_lastSpeed;
        static int s_engines;
        /// <summary>Traffic cars currently making an engine sound.</summary>
        public static int EnginesRunning => s_engines;
        public const float EngineRange = 40f;
        public EngineSound EngineAudio => m_engine;

        void LateUpdate()
        {
            if (m_gone || !Sfx.Ready)
                return;
            float d = (Sfx.Ear - transform.position).sqrMagnitude;
            if (m_engine == null)
            {
                if (d < EngineRange * EngineRange && s_engines < 6 && !(Spec != null && Spec.pedal))
                {
                    m_engine = gameObject.AddComponent<EngineSound>();
                    m_engine.volume = 0.5f;
                    m_engine.Setup(EngineSound.SetFor(Spec, type), Spec != null ? Spec.maxSpeed : 28f, 1f);
                    m_engine.StartEngine(false);
                    s_engines++;
                }
                return;
            }
            if (d > (EngineRange + 10f) * (EngineRange + 10f))
            {
                DropEngine();
                return;
            }
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            float throttle = Speed > m_lastSpeed + 0.01f ? 0.8f : Speed > 0.5f ? 0.3f : 0f;
            m_lastSpeed = Speed;
            m_engine.Simulate(Speed, throttle, dt);
        }

        void DropEngine()
        {
            if (m_engine == null) return;
            m_engine.StopEngine(false);
            Destroy(m_engine);
            m_engine = null;
            s_engines--;
        }

        void OnDisable() => DropEngine();

        void OnDestroy()
        {
            DropEngine();
            // the body goes with the car (it is a child of it)
            if (m_driver != null) TrafficDrivers.Adopted(m_driver);
            m_driver = null;
        }

        void PickNextDirection()
        {
            // straight on is three times as likely as each turn; never a U-turn
            int[] options = { m_dir, m_dir, m_dir, (m_dir + 1) % 4, (m_dir + 3) % 4 };
            for (int attempt = 0; attempt < 20; attempt++)
            {
                int d = options[Random.Range(0, options.Length)];
                if (m_grid.Valid(Traffic.NextI(m_ni, d), Traffic.NextJ(m_nj, d))) { m_nextDir = d; return; }
            }
            m_nextDir = (m_dir + 2) % 4;
        }

        bool m_convertNext;
        float m_hornAt;

        void FixedUpdate()
        {
            if (m_gone || m_traffic == null)
                return;
            if (m_convertNext)
            {
                Convert();
                return;
            }
            float dt = Time.fixedDeltaTime;
            Vector3 pos = m_body.position;
            Vector3 forward = Quaternion.Euler(0f, m_yaw, 0f) * Vector3.forward;

            Vector3 toGoal = m_goal - pos;
            toGoal.y = 0f;
            float goalDistance = toGoal.magnitude;

            // reached the end of the block, or the start of the next one
            if (goalDistance < 2.5f || (!m_turning && Vector3.Dot(toGoal, Traffic.Forward(m_dir)) < 0f))
            {
                if (!m_turning)
                {
                    if (!m_planned) PickNextDirection();
                    m_turning = true;
                    m_goal = m_grid.Node(m_ni, m_nj) + Traffic.Forward(m_nextDir) * 10f + Traffic.Right(m_nextDir) * Traffic.LaneOffset;
                }
                else
                {
                    m_turning = false;
                    m_planned = false;
                    m_dir = m_nextDir;
                    m_ni = Traffic.NextI(m_ni, m_dir);
                    m_nj = Traffic.NextJ(m_nj, m_dir);
                    m_goal = ExitPoint();
                }
                toGoal = m_goal - pos;
                toGoal.y = 0f;
                goalDistance = toGoal.magnitude;
            }

            // plan the next turn early so we can brake for it instead of snapping the heading
            if (!m_turning && !m_planned && goalDistance < 20f)
            {
                PickNextDirection();
                m_planned = true;
            }

            SlowingForTurn = m_turning || (m_planned && m_nextDir != m_dir);
            float want = SlowingForTurn ? 5.5f : (goalDistance < 14f ? 6f : m_cruise);
            Waiting = false;

            // red or amber light at the junction ahead (fleeing drivers run it)
            if (m_grid.signals && !Fleeing && !m_turning && goalDistance < 7f && TrafficSignals.State[m_dir % 2] != 2)
            {
                want = 0f;
                Waiting = true;
            }

            // anything in the way: other cars, the player, a wall. Leave a gap so they don't pile up.
            bool blocked = false;
            bool carAhead = false;
            Vector3 origin = pos + Vector3.up * 0.8f + forward * (m_halfLength - 0.5f);
            if (Physics.SphereCast(origin, 0.85f, forward, out RaycastHit hit, Speed * 1.5f + 8f, ~0, QueryTriggerInteraction.Ignore)
                && hit.rigidbody != m_body)
            {
                bool person = hit.collider is CharacterController || hit.collider.GetComponent<Pedestrian>() != null;
                carAhead = hit.collider.GetComponentInParent<TrafficCar>() != null
                    || hit.collider.GetComponentInParent<Car>() != null
                    || hit.collider.GetComponentInParent<PlayerController>() != null;
                if (person || carAhead || Time.time >= m_ignoreUntil)
                {
                    blocked = true;
                    float gap = hit.distance - 3.2f;
                    want = gap < 0.4f ? 0f : Mathf.Min(want, Mathf.Max(0f, gap * 1.6f));
                    if (person) want = 0f;
                }
            }

            // only squeeze past scenery, never other cars — that was clipping through traffic
            if (blocked && Speed < 0.3f && !Waiting && !carAhead)
            {
                m_blocked += dt;
                if (m_blocked > 12f) { m_blocked = 0f; m_ignoreUntil = Time.time + 3f; }
            }
            else if (!blocked)
            {
                m_blocked = 0f;
            }

            if (m_traffic.frozen)
                want = 0f;

            float accel = want < Speed ? 8f : 3.2f;   // smoother than a snap: ease on the gas, brake in time
            if (Fleeing && want > Speed) accel = 6f;
            float before = Speed;
            Speed = Mathf.MoveTowards(Speed, want, accel * dt);
            LastAccel = (Speed - before) / Mathf.Max(0.0001f, dt);

            if (goalDistance > 0.5f && Speed > 0.2f)
            {
                float desired = Mathf.Atan2(toGoal.x, toGoal.z) * Mathf.Rad2Deg;
                float maxYaw = Mathf.Lerp(40f, 90f, Mathf.InverseLerp(16f, 4f, Speed));
                float yawBefore = m_yaw;
                m_yaw = Mathf.MoveTowardsAngle(m_yaw, desired, maxYaw * dt);
                YawRate = Mathf.Abs(Mathf.DeltaAngle(yawBefore, m_yaw)) / Mathf.Max(0.0001f, dt);
            }
            else YawRate = 0f;

            Quaternion rotation = Quaternion.Euler(0f, m_yaw, 0f);
            float step = Speed * dt;
            // never MovePosition through the player, another car, or a wall: sweep the step and
            // become a real rigidbody if we would hit one
            Vector3 delta = rotation * Vector3.forward * step;
            if (WouldHitSolidCar(pos, rotation, step, out Car hitCar))
            {
                if (hitCar != null && hitCar.Driver != null)
                    Honk();
                Convert();
                return;
            }
            if (step > 0.01f && Physics.BoxCast(pos + new Vector3(0f, 0.8f, 0f),
                    new Vector3(0.85f, 0.55f, m_halfLength * 0.6f), delta.normalized, out RaycastHit sweep, rotation,
                    step + 0.15f, ~0, QueryTriggerInteraction.Ignore)
                && sweep.rigidbody != m_body)
            {
                TrafficCar other = sweep.collider.GetComponentInParent<TrafficCar>();
                if (other != null && other != this)
                {
                    Honk();
                    step = Mathf.Max(0f, sweep.distance - 0.2f);
                    Speed = Mathf.Min(Speed, 1f);
                }
                else if (sweep.collider.GetComponentInParent<Car>() != null || sweep.collider.GetComponentInParent<PlayerController>() != null)
                {
                    Convert();
                    return;
                }
                else
                    step = Mathf.Max(0f, sweep.distance - 0.08f);
            }
            Travelled += step;
            m_body.MovePosition(pos + rotation * Vector3.forward * step);
            m_body.MoveRotation(rotation);

            if (m_detail < 2 && m_spin != null && step > 0f)
            {
                float degrees = step / Mathf.Max(0.1f, m_wheelRadius) * Mathf.Rad2Deg;
                foreach (Transform wheel in m_spin)
                {
                    if (wheel != null)
                        wheel.localRotation *= Quaternion.Euler(degrees, 0f, 0f);
                }
            }
        }

        void OnCollisionEnter(Collision collision)
        {
            // hit by something with real weight: become a normal car and take the knock.
            // Convert is deferred — CarModel.Build uses DestroyImmediate, which is illegal in a physics callback.
            if (!m_gone && collision.rigidbody != null && !collision.rigidbody.isKinematic && collision.relativeVelocity.magnitude > 2.5f)
            {
                Car other = collision.rigidbody.GetComponent<Car>();
                PlayerState hitter = PlayerState.Of(other);
                if (hitter != null && collision.relativeVelocity.magnitude > 7f)
                    hitter.AddHeat("Hit and run", 1);
                if (collision.relativeVelocity.magnitude > 4f)
                    Honk();
                m_convertNext = true;
            }
        }

        bool WouldHitSolidCar(Vector3 pos, Quaternion rotation, float step, out Car hitCar)
        {
            hitCar = null;
            Vector3 centre = pos + new Vector3(0f, 0.8f, 0f);
            var box = GetComponent<BoxCollider>();
            Vector3 half = box != null ? Vector3.Scale(box.size, new Vector3(0.48f, 0.48f, 0.48f)) : new Vector3(0.9f, 0.6f, m_halfLength);
            Collider[] hits = Physics.OverlapBox(centre, half, rotation, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits.Length; i++)
            {
                if (hits[i] == null || hits[i].transform.IsChildOf(transform) || hits[i].gameObject == gameObject)
                    continue;
                Rigidbody rb = hits[i].attachedRigidbody;
                if (rb == null || rb.isKinematic) continue;
                Car c = rb.GetComponent<Car>();
                if (c != null) { hitCar = c; return true; }
            }
            return false;
        }

        void Honk()
        {
            if (Time.time < m_hornAt) return;
            m_hornAt = Time.time + 1.1f;
            if (Sfx.Ready)
                Sfx.PlayAt("Vehicles/HornCar", transform.position, 0.7f);
        }

        /// <summary>Swaps this traffic car for a normal one in the same place, moving at the same speed.</summary>
        public Car Convert()
        {
            if (m_gone)
                return null;
            m_gone = true;
            Vector3 velocity = transform.forward * Speed;
            Car car = Spec != null ? Car.Spawn(Spec, transform.position + Vector3.down * 0.36f, transform.rotation, paintIndex, ModelName)
                : Car.Spawn(type, transform.position + Vector3.down * 0.36f, transform.rotation, paintIndex);
            if (car.Body != null)
                car.Body.linearVelocity = velocity;
            // whoever was driving is still in the seat (and can be dragged out of it)
            CharacterAnimator keep = m_driver;
            m_driver = null;
            if (keep != null) TrafficDrivers.Adopted(keep);
            Occupant.SeatIn(car, m_driverRole, Car.DriverSide, keep);
            if (m_traffic != null)
                m_traffic.NoteConverted(this);
            gameObject.SetActive(false);
            Destroy(gameObject);
            return car;
        }
    }
}
