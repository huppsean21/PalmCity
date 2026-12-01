using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// A vehicle's engine, San Andreas style: four looped recordings of the same engine at rising revs
    /// (idle, low, mid, high) are cross-faded and pitched by a simulated rev counter, which climbs with road
    /// speed through a gearbox. Each upshift drops the revs with a clunk; lifting off the throttle lets the
    /// note fall back and quieten. Each vehicle class has its own recordings and pitch.
    /// </summary>
    public class EngineSound : MonoBehaviour
    {
        /// <summary>Revs at which each layer was recorded (measured from the firing frequency: 28, 49, 67 and 85 Hz on a four-cylinder).</summary>
        public static readonly float[] LayerRpm = { 850f, 1450f, 2000f, 2550f };
        public const float IdleRpm = 850f;
        public float redline = 4800f;
        /// <summary>Top speed in each gear, as a fraction of the vehicle's top speed.</summary>
        public float[] gearTops = { 0.2f, 0.38f, 0.57f, 0.78f, 1f };

        public string Set { get; private set; } = "Sedan";
        public float Rpm { get; private set; } = IdleRpm;
        public int Gear { get; private set; } = 1;
        public int Shifts { get; private set; }
        public bool Running { get; private set; }
        /// <summary>The engine note's pitch on the old 0.6-at-idle scale: 0.6 × revs / idle revs.</summary>
        public float NotePitch => Running ? 0.6f * Rpm / IdleRpm : 0f;
        /// <summary>The playback pitch of the loudest layer right now.</summary>
        public float LoudestLayerPitch { get; private set; }
        public float Volume01 { get; private set; }

        public float maxSpeed = 32f;
        public float pitchScale = 1f;
        public float volume = 0.75f;

        readonly AudioSource[] m_layers = new AudioSource[4];
        float m_shiftDip, m_shiftCooldown;

        /// <summary>Which recording set a class uses.</summary>
        public static string SetFor(VehicleSpec spec, CarType type)
        {
            if (spec == null)
                return type == CarType.Tank || type == CarType.Truck ? "Truck" : type == CarType.Sports ? "Sports" : "Sedan";
            switch (spec.cls)
            {
                case VehicleClass.Supercar: case VehicleClass.Sports: case VehicleClass.Police: return "Sports";
                case VehicleClass.Muscle: case VehicleClass.Lowrider: return "Muscle";
                case VehicleClass.Pickup: case VehicleClass.Van: case VehicleClass.BoxTruck: case VehicleClass.FarmTruck:
                case VehicleClass.Tractor: case VehicleClass.Combine: case VehicleClass.TowTruck: case VehicleClass.Ambulance:
                case VehicleClass.Forklift: return "Truck";
                case VehicleClass.Motorbike: case VehicleClass.DirtBike: case VehicleClass.Quad: return "Bike";
                case VehicleClass.Scooter: case VehicleClass.GolfCart: return "Scooter";
                default: return "Sedan";
            }
        }

        public void Setup(string set, float topSpeed, float pitch)
        {
            Set = set;
            maxSpeed = Mathf.Max(5f, topSpeed);
            pitchScale = pitch;
            redline = 4800f;
            gearTops = new[] { 0.2f, 0.38f, 0.57f, 0.78f, 1f };
            if (set == "Truck") { redline = 3500f; gearTops = new[] { 0.16f, 0.3f, 0.48f, 0.7f, 1f }; }
            else if (set == "Bike") { redline = 5800f; gearTops = new[] { 0.16f, 0.3f, 0.45f, 0.6f, 0.8f, 1f }; }
            else if (set == "Scooter") { redline = 5000f; gearTops = new[] { 1f }; }   // automatic: one long rise
            else if (set == "Sports") redline = 5300f;
            else if (set == "Muscle") { redline = 4600f; gearTops = new[] { 0.26f, 0.5f, 0.75f, 1f }; }
            for (int i = 0; i < 4; i++)
            {
                if (m_layers[i] == null)
                    m_layers[i] = Sfx.AddLoop(gameObject, Sfx.Pick("Vehicles/Engine/" + set + "/" + Sfx.EngineLayers[i]), true, 0f, Sfx.Group.Vehicles);
                else
                    m_layers[i].clip = Sfx.Pick("Vehicles/Engine/" + set + "/" + Sfx.EngineLayers[i]);
                m_layers[i].minDistance = set == "Truck" ? 9f : 6f;
                m_layers[i].maxDistance = 110f;
            }
        }

        public AudioSource Layer(int i) => m_layers[i];

        public void StartEngine(bool withStarter)
        {
            if (Running) return;
            Running = true;
            Rpm = withStarter ? 400f : IdleRpm;
            Gear = 1;
            foreach (AudioSource s in m_layers)
                if (s != null) { s.volume = 0f; s.Play(); }
            if (withStarter)
                Sfx.PlayAt("Vehicles/EngineStart", transform.position, 0.8f, Set == "Bike" || Set == "Scooter" ? 1.3f : Set == "Truck" ? 0.8f : 1f);
        }

        public void StopEngine(bool withSound)
        {
            if (!Running) return;
            Running = false;
            foreach (AudioSource s in m_layers)
                if (s != null) s.Stop();
            if (withSound)
                Sfx.PlayAt("Vehicles/EngineStop", transform.position, 0.6f, Set == "Bike" || Set == "Scooter" ? 1.3f : Set == "Truck" ? 0.8f : 1f);
        }

        /// <summary>Revs the gearbox would give at this road speed in this gear (no throttle blips or wheelspin).</summary>
        public float RoadRpm(float speed, int gear)
        {
            float top = gearTops[Mathf.Clamp(gear, 1, gearTops.Length) - 1] * maxSpeed;
            return Mathf.Lerp(IdleRpm, redline, Mathf.Clamp01(Mathf.Abs(speed) / top));
        }

        /// <summary>Moves the engine on by dt at this road speed and throttle (0..1). Called every frame, and by tests.</summary>
        public void Simulate(float speed, float throttle, float dt)
        {
            speed = Mathf.Abs(speed);
            m_shiftCooldown -= dt;

            // gearbox: shift up near the redline, down when the revs sag
            if (Gear < gearTops.Length && RoadRpm(speed, Gear) > redline * 0.93f && m_shiftCooldown <= 0f)
            {
                Gear++;
                Shifts++;
                m_shiftCooldown = 0.35f;
                m_shiftDip = 0.18f;
                if (Running && Set != "Scooter")
                    Sfx.PlayAt("Vehicles/Gear", transform.position, 0.25f);
            }
            else if (Gear > 1 && RoadRpm(speed, Gear) < IdleRpm + (redline - IdleRpm) * 0.28f && m_shiftCooldown <= 0f)
            {
                Gear--;
                m_shiftCooldown = 0.35f;
            }

            float target = RoadRpm(speed, Gear);
            // revving on the spot, or the wheels spinning up from a standstill
            if (throttle > 0.1f && speed < 3f)
                target = Mathf.Max(target, Mathf.Lerp(IdleRpm, redline * 0.55f, throttle));
            // on the throttle the revs lead the road a little; off it they hang just above
            target += throttle * 250f;
            float rate = target > Rpm ? 9000f : 5000f;
            if (m_shiftDip > 0f) { m_shiftDip -= dt; rate = 14000f; }
            Rpm = Mathf.MoveTowards(Rpm, target, rate * dt);
            Rpm = Mathf.Clamp(Rpm, 300f, redline * 1.02f);

            // cross-fade the four recordings (equal power) and pitch each to the revs
            float load = Mathf.Lerp(0.55f, 1f, throttle);
            float loudest = 0f;
            for (int i = 0; i < 4; i++)
            {
                AudioSource s = m_layers[i];
                float w = LayerWeight(i, Rpm);
                float pitch = Mathf.Clamp(Rpm / LayerRpm[i] * pitchScale, 0.4f, 2.6f);
                if (w > loudest) { loudest = w; LoudestLayerPitch = pitch; }
                if (s == null) continue;
                s.pitch = pitch;
                float dip = m_shiftDip > 0f ? 0.6f : 1f;
                // the top two layers are the engine under load; off throttle they fade more
                float layerLoad = i >= 2 ? load : Mathf.Lerp(1f, load, 0.4f);
                s.volume = Running ? volume * w * layerLoad * dip : 0f;
            }
            Volume01 = Running ? volume * load : 0f;
        }

        /// <summary>Equal-power cross-fade weight of layer i at these revs.</summary>
        public static float LayerWeight(int i, float rpm)
        {
            if (i == 0 && rpm <= LayerRpm[0]) return 1f;
            if (i == 3 && rpm >= LayerRpm[3]) return 1f;
            if (i > 0 && rpm > LayerRpm[i - 1] && rpm <= LayerRpm[i])
                return Mathf.Sin(0.5f * Mathf.PI * Mathf.InverseLerp(LayerRpm[i - 1], LayerRpm[i], rpm));
            if (i < 3 && rpm >= LayerRpm[i] && rpm < LayerRpm[i + 1])
                return Mathf.Cos(0.5f * Mathf.PI * Mathf.InverseLerp(LayerRpm[i], LayerRpm[i + 1], rpm));
            return 0f;
        }
    }
}
