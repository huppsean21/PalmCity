using System.Collections.Generic;
using UnityEngine;

namespace PalmCity
{
    /// <summary>The kinds of vehicle on the streets, each with its own handling.</summary>
    public enum VehicleClass
    {
        Supercar, Sports, Muscle, Lowrider, Sedan, Compact, Pickup, SUV, Van, BoxTruck, Taxi, Police, Ambulance, Motorbike,
        // San Andreas-style variety: the country, the bikes and the odd jobs
        FarmTruck, Tractor, Combine, Bicycle, MountainBike, DirtBike, Quad, GolfCart, Forklift, Scooter, TowTruck, BMX,
    }

    /// <summary>Parts of the city that favour different vehicles.</summary>
    public enum CityArea { Downtown, Outskirts }

    /// <summary>
    /// Everything that makes one class of vehicle drive and look different from another. One row of
    /// <see cref="Vehicles.All"/> per class, so a new vehicle is a new row, not new code.
    /// </summary>
    public class VehicleSpec
    {
        public VehicleClass cls;
        /// <summary>The name shown in game (parody names only).</summary>
        public string name;
        /// <summary>Downloaded models in Resources/Vehicles this class can wear; one is picked per car.</summary>
        public string[] models;
        /// <summary>The older body type: still used for the code-built fallback and anything not yet class-aware.</summary>
        public CarType body;

        public float mass;
        /// <summary>Top speed in metres per second.</summary>
        public float maxSpeed;
        /// <summary>Peak engine push at low speed, in m/s².</summary>
        public float acceleration;
        /// <summary>Torque curve: how much of the push is gone at top speed (0 = flat, 0.6 = runs out of breath).</summary>
        public float torqueFalloff;
        public float turnRate;
        /// <summary>How hard the tyres hold against sliding sideways (0..1).</summary>
        public float grip;
        /// <summary>Grip left with the handbrake on: lower slides further.</summary>
        public float drift;
        /// <summary>How quickly the car answers the steering (0..1); light cars are twitchy, heavy ones lazy.</summary>
        public float steerResponse;
        /// <summary>Soft suspension leans the body more in corners and under braking (degrees per m/s²).</summary>
        public float bodyRoll;
        /// <summary>Height of the centre of mass above the ground.</summary>
        public float centreOfMass;
        /// <summary>Raises (+) or lowers (-) the body on its wheels.</summary>
        public float rideHeight;
        /// <summary>Collider: width, body height, length.</summary>
        public Vector3 size;
        public float enginePitch = 1f;
        public float health = 1000f;
        public float cameraDistance = 9f;
        /// <summary>False keeps the model's own livery (taxi, police, ambulance).</summary>
        public bool paintable = true;
        /// <summary>Two wheels: narrow, leans into turns instead of rolling out of them.</summary>
        public bool twoWheeler;
        /// <summary>How common it is in traffic and parked, downtown and in the outskirts.</summary>
        public float downtownWeight, outskirtsWeight;
        /// <summary>Paints this class is sprayed in at random (indexes into Car's palette); null = any.</summary>
        public int[] paints;
        /// <summary>False keeps it out of moving traffic: open vehicles with no one aboard would look ghost-driven.</summary>
        public bool inTraffic = true;
        /// <summary>The driver stays visible, sitting astride (bikes, quads, scooters).</summary>
        public bool riderVisible;
        /// <summary>Pedal power: no engine, and the rider's legs turn the cranks.</summary>
        public bool pedal;
        /// <summary>Where the rider's feet-level root sits, in the vehicle's space, while riding astride.</summary>
        public Vector3 saddle;
        /// <summary>How far the rider leans forward over the bars, degrees.</summary>
        public float riderLean = 12f;
        /// <summary>Too big for a car-sized parking bay.</summary>
        public bool oversize;
    }

    public static class Vehicles
    {
        static VehicleSpec V(VehicleClass c, string name, CarType body, string[] models, float mass, float top, float accel, float falloff,
            float turn, float grip, float drift, float response, float roll, float com, Vector3 size, float pitch,
            float downtown, float outskirts)
        {
            return new VehicleSpec
            {
                cls = c, name = name, body = body, models = models, mass = mass, maxSpeed = top, acceleration = accel,
                torqueFalloff = falloff, turnRate = turn, grip = grip, drift = drift, steerResponse = response, bodyRoll = roll,
                centreOfMass = com, size = size, enginePitch = pitch, downtownWeight = downtown, outskirtsWeight = outskirts,
            };
        }

        /// <summary>
        /// The roster. Top speeds: supercar 58 m/s (209 km/h) down to the box truck at 25 m/s (90 km/h).
        /// Masses run from a 230 kg motorbike to a 7 t box truck, which shoves cars aside.
        /// </summary>
        public static readonly VehicleSpec[] All =
        {
            //  class                   name           body            models                                    mass  top  accel fall  turn  grip  drift resp  roll  com   size (w, h, l)                    pitch  down out
            V(VehicleClass.Supercar,  "Vortex",      CarType.Sports, new[] { "Vortex" },                         1350, 58f, 22f, 0.35f, 138f, 0.90f, 0.26f, 0.40f, 0.10f, 0.25f, new Vector3(2.05f, 0.55f, 4.6f), 1.35f, 2f, 1f),
            V(VehicleClass.Sports,    "Kestrel",     CarType.Sports, new[] { "Kestrel" },                        1300, 48f, 18.5f, 0.40f, 126f, 0.92f, 0.32f, 0.33f, 0.18f, 0.30f, new Vector3(1.95f, 0.55f, 4.65f), 1.2f, 3f, 2f),
            V(VehicleClass.Muscle,    "Brawler",     CarType.Sports, new[] { "Brawler" },                        1650, 45f, 19f, 0.55f, 104f, 0.80f, 0.22f, 0.24f, 0.32f, 0.40f, new Vector3(1.95f, 0.6f, 4.85f), 0.85f, 2f, 3f),
            V(VehicleClass.Lowrider,  "Cruzado",     CarType.Sedan,  new[] { "Cruzado" },                        1750, 34f, 10f, 0.50f, 100f, 0.85f, 0.30f, 0.22f, 0.55f, 0.35f, new Vector3(1.85f, 0.6f, 4.6f), 0.8f, 1f, 3f),
            V(VehicleClass.Sedan,     "Mariner",     CarType.Sedan,  new[] { "Mariner", "MarinerEstate" },       1400, 38f, 12.5f, 0.45f, 112f, 0.92f, 0.35f, 0.27f, 0.30f, 0.40f, new Vector3(1.9f, 0.7f, 4.85f), 1f, 6f, 5f),
            V(VehicleClass.Compact,   "Pipsqueak",   CarType.Sedan,  new[] { "Pipsqueak" },                      1000, 34f, 11.5f, 0.50f, 122f, 0.93f, 0.38f, 0.32f, 0.30f, 0.38f, new Vector3(1.85f, 0.7f, 4.05f), 1.15f, 4f, 3f),
            V(VehicleClass.Pickup,    "Bisonte '84", CarType.Truck,  new[] { "Bisonte" },                        2100, 33f, 10f, 0.50f, 92f, 0.86f, 0.35f, 0.18f, 0.50f, 0.60f, new Vector3(2.0f, 0.9f, 5.25f), 0.75f, 1f, 5f),
            V(VehicleClass.SUV,       "Landstrider", CarType.Truck,  new[] { "Landstrider", "Ridgeback" },       2300, 36f, 11f, 0.50f, 98f, 0.88f, 0.38f, 0.20f, 0.45f, 0.60f, new Vector3(1.95f, 0.9f, 4.6f), 0.85f, 3f, 3f),
            V(VehicleClass.Van,       "Haulmaster",  CarType.Truck,  new[] { "Haulmaster", "Caravel" },          2600, 30f, 8.5f, 0.55f, 88f, 0.88f, 0.45f, 0.16f, 0.50f, 0.70f, new Vector3(2.1f, 1.3f, 5.8f), 0.8f, 2f, 3f),
            V(VehicleClass.BoxTruck,  "Cargomax",    CarType.Truck,  new[] { "Cargomax" },                       7000, 25f, 6f, 0.60f, 72f, 0.90f, 0.55f, 0.10f, 0.40f, 0.90f, new Vector3(2.4f, 1.6f, 5.7f), 0.6f, 2f, 1f),
            V(VehicleClass.Taxi,      "Palm Cab",    CarType.Sedan,  new[] { "PalmCab" },                        1450, 37f, 12f, 0.45f, 112f, 0.92f, 0.35f, 0.27f, 0.30f, 0.40f, new Vector3(1.95f, 0.7f, 5.0f), 1f, 4f, 0.5f),
            V(VehicleClass.Police,    "Interceptor", CarType.Sports, new[] { "PoliceCruiser" },
                                                                                                                  1600, 38f, 17f, 0.25f, 120f, 0.94f, 0.30f, 0.27f, 0.25f, 0.35f, new Vector3(1.95f, 0.55f, 5.15f), 1.1f, 0f, 0f),
            V(VehicleClass.Ambulance, "Lifeline",    CarType.Truck,  new[] { "Lifeline" },                       3200, 33f, 9.5f, 0.50f, 90f, 0.90f, 0.45f, 0.15f, 0.40f, 0.75f, new Vector3(2.35f, 1.4f, 7.1f), 0.8f, 0.5f, 0.3f),
            V(VehicleClass.Motorbike, "Hornet",      CarType.Sports, new[] { "Hornet", "Nomad" },                 230, 50f, 20f, 0.40f, 150f, 0.95f, 0.40f, 0.45f, 0f,    0.30f, new Vector3(0.7f, 0.6f, 2.2f), 1.5f, 1.5f, 1.5f),
            // country and odd-job vehicles: mostly out of downtown
            V(VehicleClass.FarmTruck, "Hayseed '79", CarType.Truck,  new[] { "Bisonte" },                        2300, 29f, 9f, 0.55f, 86f, 0.82f, 0.38f, 0.16f, 0.65f, 0.65f, new Vector3(2.0f, 0.9f, 5.25f), 0.65f, 0.2f, 4f),
            V(VehicleClass.Tractor,   "Furrow",      CarType.Truck,  new[] { "Furrow" },                         4200, 11f, 14f, 0.90f, 70f, 0.95f, 0.60f, 0.14f, 0.50f, 1.00f, new Vector3(2.4f, 1.8f, 4.3f), 0.45f, 0f, 1.5f),
            V(VehicleClass.Combine,   "Reaper",      CarType.Truck,  new[] { "Reaper" },                        11000, 8f, 4f, 0.80f, 45f, 0.97f, 0.70f, 0.10f, 0.30f, 1.40f, new Vector3(7.6f, 2.6f, 11.0f), 0.4f, 0f, 0f),
            V(VehicleClass.Bicycle,   "Spoke",       CarType.Sports, new[] { "Spoke", "Promenade" },               90, 12f, 4f, 0.70f, 150f, 0.90f, 0.50f, 0.50f, 0f,    0.60f, new Vector3(0.5f, 0.9f, 1.8f), 1f, 1f, 0.6f),
            V(VehicleClass.MountainBike, "Ridgeline", CarType.Sports, new[] { "Ridgeline" },                     100, 11f, 4.5f, 0.65f, 150f, 0.88f, 0.45f, 0.50f, 0f,   0.60f, new Vector3(0.7f, 0.9f, 1.95f), 1f, 0.3f, 0.8f),
            V(VehicleClass.DirtBike,  "Mudlark",     CarType.Sports, new[] { "Mudlark" },                         200, 38f, 17f, 0.45f, 155f, 0.80f, 0.35f, 0.48f, 0f,    0.45f, new Vector3(0.8f, 0.8f, 2.1f), 1.7f, 0.3f, 1.2f),
            V(VehicleClass.Quad,      "Burrow",      CarType.Sports, new[] { "Burrow" },                          330, 27f, 13f, 0.50f, 130f, 0.85f, 0.40f, 0.40f, 0.40f, 0.45f, new Vector3(1.18f, 0.8f, 2.2f), 1.4f, 0.1f, 1f),
            V(VehicleClass.GolfCart,  "Caddie",      CarType.Sedan,  new[] { "Caddie" },                          450, 11f, 5f, 0.50f, 120f, 0.90f, 0.45f, 0.35f, 0.30f, 0.45f, new Vector3(1.24f, 1.2f, 2.4f), 1.8f, 0.3f, 0.4f),
            V(VehicleClass.Forklift,  "Liftmaster",  CarType.Truck,  new[] { "Liftmaster" },                     4000, 7f, 4f, 0.60f, 120f, 0.95f, 0.60f, 0.30f, 0.20f, 0.50f, new Vector3(1.4f, 1.6f, 3.6f), 1.6f, 0.2f, 0.3f),
            V(VehicleClass.Scooter,   "Zipper",      CarType.Sports, new[] { "Zipper" },                          140, 24f, 9f, 0.55f, 150f, 0.90f, 0.45f, 0.45f, 0f,    0.40f, new Vector3(0.7f, 0.7f, 1.85f), 1.9f, 2f, 0.6f),
            V(VehicleClass.TowTruck,  "Wrecker",     CarType.Truck,  new[] { "Wrecker" },                        6000, 28f, 7f, 0.55f, 75f, 0.88f, 0.50f, 0.12f, 0.45f, 0.90f, new Vector3(2.5f, 1.6f, 8.6f), 0.6f, 0.5f, 0.7f),
            V(VehicleClass.BMX,       "Kickflip",    CarType.Sports, new[] { "Kickflip" },                         85, 11f, 5f, 0.70f, 165f, 0.90f, 0.45f, 0.55f, 0f,    0.55f, new Vector3(0.6f, 0.9f, 1.5f), 1f, 0.8f, 0.6f),
        };

        static Vehicles()
        {
            Get(VehicleClass.Lowrider).rideHeight = -0.07f;
            Get(VehicleClass.Lowrider).paints = new[] { 0, 1, 4, 5, 6, 7, 8, 9 };
            Get(VehicleClass.Supercar).paints = new[] { 0, 3, 4, 5, 2, 9 };
            Get(VehicleClass.Pickup).paints = new[] { 0, 1, 2, 3, 5, 10, 11 };
            Get(VehicleClass.BoxTruck).paints = new[] { 2, 0, 1, 5 };
            Get(VehicleClass.BoxTruck).cameraDistance = 13f;
            Get(VehicleClass.BoxTruck).health = 1800f;
            Get(VehicleClass.Van).cameraDistance = 11f;
            Get(VehicleClass.Ambulance).cameraDistance = 11f;
            Get(VehicleClass.Motorbike).health = 450f;
            Get(VehicleClass.Motorbike).cameraDistance = 6.5f;
            Get(VehicleClass.Motorbike).twoWheeler = true;
            foreach (VehicleClass c in new[] { VehicleClass.Taxi, VehicleClass.Police, VehicleClass.Ambulance })
                Get(c).paintable = false;

            // farm trucks come in tired workaday colours
            Get(VehicleClass.FarmTruck).paints = new[] { 10, 11, 5, 2, 8, 1 };
            Get(VehicleClass.Tractor).cameraDistance = 10f;
            Get(VehicleClass.Combine).cameraDistance = 18f;
            Get(VehicleClass.Combine).health = 4000f;
            Get(VehicleClass.TowTruck).cameraDistance = 14f;
            Get(VehicleClass.TowTruck).health = 1800f;
            foreach (VehicleClass c in new[] { VehicleClass.Combine, VehicleClass.TowTruck, VehicleClass.Forklift, VehicleClass.BoxTruck, VehicleClass.Ambulance, VehicleClass.Tractor })
                Get(c).oversize = true;

            // ridden astride: the rider stays in view, so these never drive about empty
            foreach (VehicleClass c in new[] { VehicleClass.Motorbike, VehicleClass.Bicycle, VehicleClass.MountainBike, VehicleClass.DirtBike,
                VehicleClass.Scooter, VehicleClass.Quad, VehicleClass.GolfCart, VehicleClass.BMX })
            {
                VehicleSpec s = Get(c);
                s.riderVisible = true;
                s.inTraffic = false;
                s.cameraDistance = Mathf.Min(s.cameraDistance, 7f);
            }
            foreach (VehicleClass c in new[] { VehicleClass.Bicycle, VehicleClass.MountainBike, VehicleClass.DirtBike, VehicleClass.Scooter, VehicleClass.BMX })
            {
                Get(c).twoWheeler = true;
                Get(c).health = 300f;
            }
            Get(VehicleClass.Bicycle).pedal = Get(VehicleClass.MountainBike).pedal = Get(VehicleClass.BMX).pedal = true;
            Get(VehicleClass.BMX).riderLean = 22f;
            // the forklift's open seat sits under its guard; it still never drives about empty
            Get(VehicleClass.Forklift).inTraffic = false;
            Get(VehicleClass.Combine).inTraffic = false;   // far too wide for a street lane
            // saddles: feet-level root of the rider (hips sit about 0.7 m above it)
            Get(VehicleClass.Motorbike).saddle = new Vector3(0f, 0.12f, -0.25f);
            Get(VehicleClass.Bicycle).saddle = new Vector3(0f, 0.26f, -0.32f);
            Get(VehicleClass.MountainBike).saddle = new Vector3(0f, 0.24f, -0.30f);
            Get(VehicleClass.DirtBike).saddle = new Vector3(0f, 0.22f, -0.15f);
            Get(VehicleClass.Scooter).saddle = new Vector3(0f, 0.06f, -0.25f);
            Get(VehicleClass.Quad).saddle = new Vector3(0f, 0.18f, -0.25f);
            Get(VehicleClass.GolfCart).saddle = new Vector3(-0.3f, 0.0f, -0.15f);
            Get(VehicleClass.Forklift).saddle = new Vector3(0f, 0.55f, -0.35f);
            Get(VehicleClass.Bicycle).riderLean = 28f;
            Get(VehicleClass.MountainBike).riderLean = 18f;
            Get(VehicleClass.DirtBike).riderLean = 16f;
            Get(VehicleClass.Scooter).riderLean = 2f;
            Get(VehicleClass.GolfCart).riderLean = 0f;
            Get(VehicleClass.Forklift).riderLean = 0f;
        }

        public static VehicleSpec Get(VehicleClass c) => All[(int)c];

        /// <summary>The class an older car type maps to (cheats and older call sites).</summary>
        public static VehicleSpec ForType(CarType type) =>
            type == CarType.Sports ? Get(VehicleClass.Sports) : type == CarType.Truck ? Get(VehicleClass.Pickup) : type == CarType.Tank ? null : Get(VehicleClass.Sedan);

        /// <summary>Downtown is the middle of the grid; everything else counts as the outskirts.</summary>
        public static CityArea AreaAt(Vector3 position)
        {
            float half = CityBuilder.CitySize * 0.5f;
            return Mathf.Max(Mathf.Abs(position.x), Mathf.Abs(position.z)) < half * 0.45f ? CityArea.Downtown : CityArea.Outskirts;
        }

        static readonly Dictionary<CityArea, List<VehicleClass>> s_bags = new Dictionary<CityArea, List<VehicleClass>>();
        static readonly Dictionary<CityArea, List<VehicleClass>> s_parkedBags = new Dictionary<CityArea, List<VehicleClass>>();

        /// <summary>
        /// The next class to put on the street here. Classes come out of a shuffled bag filled by
        /// their weights, so a dozen cars always show a good mix, and rarer ones still turn up.
        /// </summary>
        public static VehicleSpec PickForStreet(Vector3 position) => PickForStreet(position, true);

        /// <summary>
        /// As above. <paramref name="moving"/> = false picks for a parked spot, where bikes, quads and carts may
        /// stand too; moving traffic only gets vehicles whose driver is hidden in a cab.
        /// </summary>
        public static VehicleSpec PickForStreet(Vector3 position, bool moving)
        {
            CityArea area = AreaAt(position);
            var bags = moving ? s_bags : s_parkedBags;
            if (!bags.TryGetValue(area, out List<VehicleClass> bag))
                bags[area] = bag = new List<VehicleClass>();
            if (bag.Count == 0)
            {
                foreach (VehicleSpec spec in All)
                {
                    if (moving && !spec.inTraffic)
                        continue;
                    float w = area == CityArea.Downtown ? spec.downtownWeight : spec.outskirtsWeight;
                    int copies = Mathf.RoundToInt(w * 2f);
                    for (int i = 0; i < copies; i++)
                        bag.Add(spec.cls);
                }
                for (int i = bag.Count - 1; i > 0; i--)
                {
                    int k = Random.Range(0, i + 1);
                    (bag[i], bag[k]) = (bag[k], bag[i]);
                }
            }
            VehicleClass pick = bag[bag.Count - 1];
            bag.RemoveAt(bag.Count - 1);
            return Get(pick);
        }

        /// <summary>A random paint for this class, as an index into Car's palette.</summary>
        public static int PickPaint(VehicleSpec spec)
        {
            if (spec != null && spec.paints != null && spec.paints.Length > 0)
                return spec.paints[Random.Range(0, spec.paints.Length)];
            return Random.Range(0, Car.PaintCount);
        }

        /// <summary>How much of the engine's push is left at this fraction of top speed (the torque curve).</summary>
        public static float Torque(VehicleSpec spec, float speedFraction)
        {
            float f = Mathf.Clamp01(speedFraction);
            return spec == null ? 1f : 1f - spec.torqueFalloff * f * f;
        }
    }
}
