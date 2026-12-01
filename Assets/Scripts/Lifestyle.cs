using System.Collections.Generic;
using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// The player's body, San Andreas style: muscle from lifting weights, stamina from running,
    /// fat from eating. The numbers reshape the body and change how fast and tough the player is.
    /// Also builds the outdoor gym and the burger stand in the central park.
    /// </summary>
    public class Lifestyle : MonoBehaviour
    {
        public enum Kind { Weights, Treadmill, Food, Barber, Clothes, Spray, Guns, Bike, Bench }

        public class Place
        {
            public Kind kind;
            public string prompt;
            public Vector3 position;
            public float facing;
            public Transform marker;
            public float size = 1.3f;
            /// <summary>For food places: what's on the menu (null = the burger stand's).</summary>
            public Meal[] menu;
        }

        public struct Meal
        {
            public string name;
            public int price;
            public float health, fat;
            /// <summary>How much hunger the meal takes away (0..100).</summary>
            public float filling;
        }

        public static readonly Meal[] Menu =
        {
            new Meal { name = "Gator Bites", price = 2, health = 20f, fat = 1.5f, filling = 20f },
            new Meal { name = "Big Chomp Burger", price = 6, health = 45f, fat = 3.5f, filling = 45f },
            new Meal { name = "Swamp Stack Meal", price = 12, health = 100f, fat = 6f, filling = 80f },
        };

        /// <summary>Pluckin' Belle, the fried chicken shack (a parody of San Andreas's chicken chain, not a real brand).</summary>
        public static readonly Meal[] ChickenMenu =
        {
            new Meal { name = "Little Clucker", price = 3, health = 25f, fat = 1.8f, filling = 25f },
            new Meal { name = "Belle Bucket", price = 7, health = 50f, fat = 4f, filling = 50f },
            new Meal { name = "Big Bell Feast", price = 13, health = 100f, fat = 7f, filling = 90f },
        };

        public struct Swatch
        {
            public string name;
            public Color color;
            public Swatch(string name, float r, float g, float b) { this.name = name; color = new Color(r, g, b); }
        }

        public static readonly Swatch[] HairColors =
        {
            new Swatch("Black", 0.07f, 0.06f, 0.05f), new Swatch("Dark brown", 0.20f, 0.12f, 0.07f), new Swatch("Brown", 0.36f, 0.22f, 0.12f),
            new Swatch("Blond", 0.80f, 0.66f, 0.36f), new Swatch("Red", 0.55f, 0.16f, 0.08f), new Swatch("Grey", 0.55f, 0.55f, 0.56f),
            new Swatch("Pink", 0.90f, 0.35f, 0.60f), new Swatch("Green", 0.20f, 0.65f, 0.25f),
        };
        public static readonly Swatch[] Tops =
        {
            new Swatch("White", 0.93f, 0.93f, 0.91f), new Swatch("Black", 0.08f, 0.08f, 0.09f), new Swatch("Green", 0.13f, 0.48f, 0.20f),
            new Swatch("Red", 0.72f, 0.10f, 0.10f), new Swatch("Blue", 0.14f, 0.30f, 0.70f), new Swatch("Yellow", 0.93f, 0.78f, 0.15f),
            new Swatch("Purple", 0.45f, 0.18f, 0.60f), new Swatch("Orange", 0.92f, 0.45f, 0.10f),
        };
        public static readonly Swatch[] Trousers =
        {
            new Swatch("Blue jeans", 0.19f, 0.27f, 0.45f), new Swatch("Black", 0.07f, 0.07f, 0.08f), new Swatch("Khaki", 0.66f, 0.58f, 0.40f),
            new Swatch("Grey", 0.42f, 0.43f, 0.45f), new Swatch("Olive", 0.30f, 0.34f, 0.20f), new Swatch("White", 0.90f, 0.90f, 0.88f),
        };
        public static readonly Swatch[] Shoes =
        {
            new Swatch("White", 0.92f, 0.92f, 0.90f), new Swatch("Black", 0.08f, 0.08f, 0.08f), new Swatch("Red", 0.75f, 0.12f, 0.10f),
            new Swatch("Tan", 0.62f, 0.45f, 0.26f),
        };

        public const int HaircutPrice = 15, HairDyePrice = 10, BeardPrice = 8, TopPrice = 20, TrousersPrice = 30, ShoesPrice = 25, SprayPrice = 100;

        /// <summary>What the player looks like: hairstyle, hair colour, beard (0 or 1), top, trousers, shoes.</summary>
        public readonly int[] Look = new int[6];

        public void SetLook(int[] look)
        {
            for (int i = 0; i < Look.Length; i++)
                Look[i] = look != null && i < look.Length ? Mathf.Max(0, look[i]) : 0;
            ApplyLook();
        }

        void ApplyLook()
        {
            CharacterAnimator body = m_player != null ? m_player.Body : null;
            if (body == null)
                return;
            Look[0] %= CharacterAnimator.HairNames.Length;
            Look[1] %= HairColors.Length;
            Look[2] %= 2;
            Look[3] %= Tops.Length;
            Look[4] %= Trousers.Length;
            Look[5] %= Shoes.Length;
            body.SetHair(Look[0], Look[2] == 1);
            body.SetColor("hair", HairColors[Look[1]].color);
            body.SetColor("shirt", Tops[Look[3]].color);
            body.SetColor("jeans", Trousers[Look[4]].color);
            body.SetColor("shoe", Shoes[Look[5]].color);
        }

        /// <summary>The lines of the menu at the place in use, numbered from 1.</summary>
        public string[] MenuLines()
        {
            if (Active == null)
                return new string[0];
            switch (Active.kind)
            {
                case Kind.Food:
                    Meal[] menu = Active.menu ?? Menu;
                    var lines = new string[menu.Length];
                    for (int i = 0; i < menu.Length; i++)
                        lines[i] = menu[i].name + "   $" + menu[i].price;
                    return lines;
                case Kind.Barber:
                    return new[]
                    {
                        "Next haircut   $" + HaircutPrice + "   (now: " + CharacterAnimator.HairNames[Look[0]] + ")",
                        "Next hair colour   $" + HairDyePrice + "   (now: " + HairColors[Look[1]].name + ")",
                        (Look[2] == 1 ? "Shave the beard" : "Grow a beard") + "   $" + BeardPrice,
                    };
                case Kind.Guns:
                    var guns = new string[3];
                    for (int i = 0; i < 3; i++)
                    {
                        Weapons.Spec spec = Weapons.Specs[i + 1];
                        guns[i] = spec.name + " with " + spec.rounds + " rounds   $" + spec.price + "   (you have " + Game.Instance.Arms.Ammo[i + 1] + ")";
                    }
                    return guns;
                case Kind.Clothes:
                    return new[]
                    {
                        "Next top   $" + TopPrice + "   (now: " + Tops[Look[3]].name + ")",
                        "Next trousers   $" + TrousersPrice + "   (now: " + Trousers[Look[4]].name + ")",
                        "Next shoes   $" + ShoesPrice + "   (now: " + Shoes[Look[5]].name + ")",
                    };
            }
            return new string[0];
        }

        /// <summary>Picks a line of the menu at the place in use (0 = the first line).</summary>
        public bool Choose(int index)
        {
            if (Active == null || index < 0 || index > 2)
                return false;
            if (Active.kind == Kind.Food)
                return Eat(index);
            if (Active.kind == Kind.Guns)
                return Game.Instance.Arms.Buy(index);
            if (Active.kind != Kind.Barber && Active.kind != Kind.Clothes)
                return false;

            bool barber = Active.kind == Kind.Barber;
            int price = barber ? new[] { HaircutPrice, HairDyePrice, BeardPrice }[index] : new[] { TopPrice, TrousersPrice, ShoesPrice }[index];
            Game game = Game.Instance;
            if (!Wallet.TrySpend(price))
            {
                game.Hud.Toast("Not enough money");
                return false;
            }
            Look[(barber ? 0 : 3) + index]++;
            ApplyLook();
            Sfx.Play("UI/Pickup", 0.5f);
            return true;
        }

        /// <summary>True when the player is sitting in a car inside the spray garage, slow enough to be served.</summary>
        public bool SprayReady { get; private set; }

        /// <summary>Repairs and repaints the car the player is driving.</summary>
        public bool Spray()
        {
            Game game = Game.Instance;
            Car car = m_player.CurrentCar;
            if (car == null)
                return false;
            if (!Wallet.TrySpend(SprayPrice))
            {
                game.Hud.Toast("A respray costs $" + SprayPrice);
                return false;
            }
            car.Repair();
            int next = car.PaintIndex + 1 + Random.Range(0, Car.PaintCount - 1);
            bool painted = car.Respray(next);
            Sfx.Play("UI/Pickup", 0.6f);
            Sfx.Play("UI/Confirm", 0.5f);
            bool wasWanted = Wallet.Stars > 0;
            if (wasWanted)
                Wallet.ClearWanted();
            game.Hud.Toast((painted ? "Resprayed and repaired." : "Repaired. This one keeps its paint job.") + (wasWanted ? " The police no longer recognise you." : " Looking fresh."));
            return true;
        }

        public const float DailyWorkoutLimit = 14f;
        const float RepSeconds = 0.85f, BenchRepSeconds = 1.8f;

        /// <summary>All run from 0 to 100. Hunger: 0 = full, 100 = starving.</summary>
        public float Muscle { get; private set; }
        public float Fat { get; private set; }
        public float Stamina { get; private set; }
        public float Strength { get; private set; }
        public float Hunger { get; private set; } = 20f;
        /// <summary>Below this much fat, cardio builds stamina; above it, cardio burns the fat first.</summary>
        public const float LeanFat = 12f;
        /// <summary>Game hours from full to starving.</summary>
        public const float HoursToStarve = 48f;
        /// <summary>The car the player drove last (it counts toward sex appeal while it's near).</summary>
        public Car LastCar { get; private set; }

        public readonly List<Place> Places = new List<Place>();
        public Place Active { get; private set; }
        public Place Near { get; private set; }
        public int RepsDone { get; private set; }
        public bool RepInProgress => m_repTime > 0f;

        PlayerController m_player;
        /// <summary>The money and wanted level of the player using the shops.</summary>
        PlayerState Wallet => PlayerState.Of(m_player);
        Transform m_barbell, m_barbellRest;
        float m_repTime, m_workedToday, m_lastHour = -1f, m_showUntil, m_runBoost;
        readonly List<float> m_mealTimes = new List<float>();
        GUIStyle m_label, m_big;
        float m_rigYaw, m_rigPitch;
        bool m_rigMoved;
        int m_padChoice;

        /// <summary>The shop menu line the gamepad has highlighted (0..2).</summary>
        public int PadChoice => m_padChoice;

        // ---------- stats ----------

        /// <summary>Sets the three visible stats; strength can't outlast the muscle behind it, so it is capped at the new muscle.</summary>
        public void SetStats(float muscle, float fat, float stamina, bool show = true)
            => SetBody(muscle, fat, stamina, Mathf.Min(Strength, muscle), Hunger, show);

        public void SetBody(float muscle, float fat, float stamina, float strength, float hunger, bool show = true)
        {
            Muscle = Mathf.Clamp(muscle, 0f, 100f);
            Fat = Mathf.Clamp(fat, 0f, 100f);
            Stamina = Mathf.Clamp(stamina, 0f, 100f);
            Strength = Mathf.Clamp(strength, 0f, 100f);
            Hunger = Mathf.Clamp(hunger, 0f, 100f);
            if (Hunger < 100f) Starving = false;
            ApplyToPlayer();
            if (show)
                m_showUntil = Time.unscaledTime + 6f;
        }

        /// <summary>Melee damage multiplier: muscle and strength each add up to half again.</summary>
        public float MeleeFactor => 1f + 0.5f * Muscle / 100f + 0.5f * Strength / 100f;
        /// <summary>How long a full sprint lasts, in seconds (San Andreas: stamina stretches the sprint).</summary>
        public float SprintSeconds => 6f + 0.24f * Stamina - 0.03f * Fat;
        /// <summary>How long the player can hold their breath under water, for the swimming code.</summary>
        public float BreathSeconds => 10f + 0.25f * Stamina;

        /// <summary>
        /// Sex appeal, 0..100, as in San Andreas: a fit body, good clothes and a good car. Fat costs appeal past a
        /// little padding. Women on the street react to it.
        /// </summary>
        public float Appeal
        {
            get
            {
                float body = 30f * Muscle / 100f + 15f * Stamina / 100f - 35f * Mathf.Clamp01((Fat - 20f) / 80f);
                int bought = 0;
                for (int i = 0; i < Look.Length; i++) if (Look[i] > 0) bought++;
                float clothes = Mathf.Min(20f, bought * 4f);
                float car = 0f;
                Car c = m_player != null && m_player.CurrentCar != null ? m_player.CurrentCar : LastCar;
                if (c != null && m_player != null && Vector3.Distance(c.transform.position, m_player.transform.position) < 25f)
                    car = CarAppeal(c);
                return Mathf.Clamp(20f + body + clothes + car, 0f, 100f);
            }
        }

        public static float CarAppeal(Car c)
        {
            if (c == null || c.Spec == null) return 4f;
            switch (c.Spec.cls)
            {
                case VehicleClass.Supercar: return 20f;
                case VehicleClass.Sports: return 16f;
                case VehicleClass.Muscle: case VehicleClass.Lowrider: return 13f;
                case VehicleClass.Motorbike: return 10f;
                case VehicleClass.Police: return 2f;
                default: return 5f;
            }
        }

        /// <summary>
        /// The slow drift of the body over game hours, as in San Andreas: you get hungry, hunger burns fat and then
        /// muscle, unused muscle and stamina fade a little, and starving drains health.
        /// </summary>
        public void Advance(float hours)
        {
            if (hours <= 0f) return;
            Hunger = Mathf.Min(100f, Hunger + 100f / HoursToStarve * hours);
            if (Hunger > 40f)
            {
                if (Fat > 0f) Fat = Mathf.Max(0f, Fat - 0.25f * hours);
                else Muscle = Mathf.Max(0f, Muscle - 0.08f * hours);
            }
            Muscle = Mathf.Max(0f, Muscle - 0.02f * hours);
            Strength = Mathf.Max(0f, Mathf.Min(Strength - 0.02f * hours, Muscle + 25f));
            Stamina = Mathf.Max(0f, Stamina - 0.02f * hours);
            if (Hunger >= 100f && m_player != null)
            {
                Starving = true;
                m_player.health = Mathf.Max(1f, m_player.health - StarveDamagePerHour * hours);
                Muscle = Mathf.Max(0f, Muscle - 0.2f * hours);
            }
            else
                Starving = false;
            ApplyToPlayer();
        }

        public const float StarveDamagePerHour = 4f;
        public bool Starving { get; private set; }

        void ApplyToPlayer()
        {
            if (m_player == null)
                return;

            float m = Muscle / 100f, f = Fat / 100f, s = Stamina / 100f;
            if (m_player.Body != null)
                m_player.Body.SetBuild(m, f);

            float oldMax = m_player.maxHealth;
            m_player.maxHealth = 100f + 50f * m;
            if (m_player.health >= oldMax || m_player.health > m_player.maxHealth)
                m_player.health = m_player.maxHealth;

            m_player.sprintSpeed = 9.5f * (1f + 0.15f * s - 0.25f * f);
            m_player.walkSpeed = 5f * (1f - 0.12f * f);
            m_player.jumpSpeed = 6.5f * (1f + 0.10f * m - 0.20f * f);
        }

        // ---------- the gym and the burger stand ----------

        public void Build(Transform cityRoot, PlayerController player)
        {
            m_player = player;
            float y = CityBuilder.CurbHeight;
            Transform root = new GameObject("Lifestyle").transform;
            root.SetParent(cityRoot, false);

            Color steel = new Color(0.62f, 0.64f, 0.67f), black = new Color(0.08f, 0.08f, 0.09f), red = new Color(0.75f, 0.12f, 0.10f);

            // --- outdoor gym, west of the spawn point ---
            Transform gym = new GameObject("Gym").transform;
            gym.SetParent(root, false);
            gym.localPosition = new Vector3(-8.5f, y, 0f);
            Prims.Box("Mat", gym, new Vector3(0f, 0.03f, 0f), new Vector3(GymHalfX * 2f - 0.2f, 0.06f, GymHalfZ * 2f - 0.2f), new Color(0.16f, 0.17f, 0.19f), false, Surface.Rubber, 6f, 7f);

            // bench press with a second barbell on its rack (set dressing)
            Prims.Box("Bench", gym, new Vector3(-1.9f, 0.45f, -2.4f), new Vector3(0.5f, 0.1f, 1.5f), red);
            Prims.Box("Bench Leg", gym, new Vector3(-1.9f, 0.2f, -1.8f), new Vector3(0.4f, 0.4f, 0.08f), steel, false);
            Prims.Box("Bench Leg", gym, new Vector3(-1.9f, 0.2f, -3.0f), new Vector3(0.4f, 0.4f, 0.08f), steel, false);
            Prims.Box("Rack", gym, new Vector3(-2.45f, 0.52f, -2.62f), new Vector3(0.07f, 1.04f, 0.07f), steel);
            Prims.Box("Rack", gym, new Vector3(-1.35f, 0.52f, -2.62f), new Vector3(0.07f, 1.04f, 0.07f), steel);
            m_benchBar = Barbell(gym, new Vector3(-1.9f, 1.06f, -2.62f), steel, black, 0.22f);
            m_benchBar.name = "Bench Barbell";
            m_benchBarRest = m_benchBar.localPosition;

            // dumbbell rack
            Prims.Box("Dumbbell Rack", gym, new Vector3(-2.9f, 0.45f, 1.2f), new Vector3(0.5f, 0.9f, 2.6f), black);
            for (int i = 0; i < 5; i++)
                Barbell(gym, new Vector3(-2.9f, 0.98f, 0.2f + i * 0.5f), steel, black, 0.09f + i * 0.012f, 0.22f).localRotation = Quaternion.Euler(0f, 90f, 0f);

            // punch bag on a frame
            Prims.Box("Bag Post", gym, new Vector3(2.6f, 1.4f, -3.4f), new Vector3(0.12f, 2.8f, 0.12f), steel);
            Prims.Box("Bag Arm", gym, new Vector3(2.0f, 2.75f, -3.4f), new Vector3(1.3f, 0.1f, 0.1f), steel, false);
            Prims.Make(PrimitiveType.Cylinder, "Punch Bag", gym, new Vector3(1.5f, 1.75f, -3.4f), new Vector3(0.42f, 0.6f, 0.42f), red);

            // the barbell the player lifts, resting on a low stand
            Prims.Box("Stand", gym, new Vector3(0.2f, 0.25f, -0.2f), new Vector3(1.0f, 0.5f, 0.3f), black);
            m_barbellRest = new GameObject("Barbell Rest").transform;
            m_barbellRest.SetParent(gym, false);
            m_barbellRest.localPosition = new Vector3(0.2f, 0.62f, -0.2f);
            m_barbell = Barbell(gym, m_barbellRest.localPosition, steel, black, 0.2f);

            // treadmill
            Transform mill = new GameObject("Treadmill").transform;
            mill.SetParent(gym, false);
            mill.localPosition = new Vector3(0.2f, 0f, 2.9f);
            Prims.Box("Deck", mill, new Vector3(0f, 0.1f, 0f), new Vector3(0.85f, 0.2f, 1.9f), black, true, Surface.Rubber);
            Prims.Box("Post", mill, new Vector3(-0.4f, 0.75f, 0.85f), new Vector3(0.06f, 1.2f, 0.06f), steel, false);
            Prims.Box("Post", mill, new Vector3(0.4f, 0.75f, 0.85f), new Vector3(0.06f, 1.2f, 0.06f), steel, false);
            Prims.Box("Console", mill, new Vector3(0f, 1.38f, 0.85f), new Vector3(0.9f, 0.3f, 0.1f), new Color(0.15f, 0.16f, 0.18f), false);
            Prims.Box("Screen", mill, new Vector3(0f, 1.38f, 0.79f), new Vector3(0.5f, 0.18f, 0.02f), new Color(0.2f, 0.7f, 0.9f), false, Surface.Glass);

            AddPlace(root, Kind.Weights, "lift weights", new Vector3(-8.3f, y, 0.55f), 180f);
            AddPlace(root, Kind.Treadmill, "run on the treadmill", new Vector3(-8.3f, y + 0.2f, 2.7f), 0f);

            // the gym's name over the entrance on the east wall, facing the park centre: Iron Grotto (a parody, not a real gym)
            GymRoom(gym, steel, black);
            Sign(gym, "gym_sign", new Vector3(GymHalfX + 0.13f, 3.25f, 0f), Quaternion.Euler(0f, -90f, 0f), new Vector2(5.2f, 1.3f));

            // exercise bike: frame, saddle, cranks that turn, bars
            Transform bike = new GameObject("Exercise Bike").transform;
            bike.SetParent(gym, false);
            bike.localPosition = new Vector3(2.3f, 0f, 2.4f);
            Prims.Box("Base", bike, new Vector3(0f, 0.05f, 0f), new Vector3(0.5f, 0.1f, 1.1f), black, true, Surface.Rubber);
            Prims.Box("Flywheel Housing", bike, new Vector3(0f, 0.38f, 0.32f), new Vector3(0.14f, 0.55f, 0.55f), red, true, Surface.Paint);
            GameObject post = Prims.Box("Seat Post", bike, new Vector3(0f, 0.5f, -0.25f), new Vector3(0.07f, 0.9f, 0.07f), steel, false);
            post.transform.localRotation = Quaternion.Euler(-12f, 0f, 0f);
            Prims.Box("Saddle", bike, new Vector3(0f, 0.95f, -0.32f), new Vector3(0.2f, 0.07f, 0.3f), black, false);
            Prims.Box("Bar Post", bike, new Vector3(0f, 0.75f, 0.42f), new Vector3(0.07f, 0.8f, 0.07f), steel, false);
            Prims.Box("Bars", bike, new Vector3(0f, 1.15f, 0.42f), new Vector3(0.55f, 0.05f, 0.05f), black, false);
            Prims.Box("Console", bike, new Vector3(0f, 1.22f, 0.46f), new Vector3(0.2f, 0.12f, 0.04f), new Color(0.2f, 0.7f, 0.9f), false, Surface.Glass);
            m_crank = new GameObject("Crank").transform;
            m_crank.SetParent(bike, false);
            m_crank.localPosition = new Vector3(0f, 0.36f, 0.05f);
            m_bikePedals = new Transform[2];
            for (int i = 0; i < 2; i++)
            {
                float sx = i == 0 ? -0.17f : 0.17f, phase = i == 0 ? 0f : 180f;
                Transform arm = new GameObject("Crank Arm").transform;
                arm.SetParent(m_crank, false);
                arm.localRotation = Quaternion.Euler(phase, 0f, 0f);
                Prims.Box("Arm", arm, new Vector3(sx * 0.7f, -0.085f, 0f), new Vector3(0.03f, 0.17f, 0.03f), steel, false);
                Transform pedal = new GameObject(i == 0 ? "pedal left" : "pedal right").transform;
                pedal.SetParent(arm, false);
                pedal.localPosition = new Vector3(sx, -0.17f, 0f);
                Prims.Box("Pedal", pedal, Vector3.zero, new Vector3(0.1f, 0.025f, 0.07f), black, false);
                m_bikePedals[i] = pedal;
            }
            m_bikeSeat = new GameObject("anchor seat").transform;
            m_bikeSeat.SetParent(bike, false);
            m_bikeSeat.localPosition = new Vector3(0f, 0.99f, -0.32f);
            m_bikeGrips = new Transform[2];
            for (int i = 0; i < 2; i++)
            {
                m_bikeGrips[i] = new GameObject(i == 0 ? "grip left" : "grip right").transform;
                m_bikeGrips[i].SetParent(bike, false);
                m_bikeGrips[i].localPosition = new Vector3(i == 0 ? -0.24f : 0.24f, 1.15f, 0.42f);
            }
            m_bike = bike;
            AddPlace(root, Kind.Bike, "ride the exercise bike", gym.TransformPoint(new Vector3(2.3f, 0f, 1.45f)) - root.position, 0f);

            // spare dumbbells beside the bench (set dressing); the press itself is a lying barbell bench press
            m_benchBells = new Transform[2];
            for (int i = 0; i < 2; i++)
            {
                m_benchBells[i] = Barbell(gym, new Vector3(-2.15f + i * 0.5f, 0.56f, -2.0f), steel, black, 0.07f, 0.28f);
                m_benchBells[i].name = "Dumbbell";
            }
            m_benchRest = new[] { m_benchBells[0].localPosition, m_benchBells[1].localPosition };
            AddPlace(root, Kind.Bench, "press on the bench", gym.TransformPoint(new Vector3(-1.9f, 0f, -1.95f)) - root.position, 0f);
            DressGym(gym);

            // --- burger stand, east of the spawn point ---
            Transform stand = new GameObject("Burger Stand").transform;
            stand.SetParent(root, false);
            stand.localPosition = new Vector3(9.5f, y, 0f);
            Color cream = new Color(0.95f, 0.90f, 0.78f), green = new Color(0.16f, 0.50f, 0.26f);
            Prims.Box("Kiosk", stand, new Vector3(0f, 1.3f, 0f), new Vector3(2.6f, 2.6f, 3.6f), cream, true, Surface.Paint);
            Prims.Box("Stripe", stand, new Vector3(0f, 0.45f, 0f), new Vector3(2.64f, 0.9f, 3.64f), green, false, Surface.Paint);
            Prims.Box("Window", stand, new Vector3(-1.31f, 1.6f, 0f), new Vector3(0.04f, 0.9f, 2.4f), CarModel.GlassColor, false, Surface.Glass);
            Prims.Box("Counter", stand, new Vector3(-1.55f, 1.05f, 0f), new Vector3(0.5f, 0.08f, 2.8f), new Color(0.8f, 0.8f, 0.82f), false);
            GameObject awning = Prims.Box("Awning", stand, new Vector3(-1.9f, 2.45f, 0f), new Vector3(1.5f, 0.06f, 3.8f), red, false, Surface.Paint);
            awning.transform.localRotation = Quaternion.Euler(0f, 0f, 14f);
            Prims.Box("Roof", stand, new Vector3(0f, 2.66f, 0f), new Vector3(2.9f, 0.14f, 3.9f), green, false, Surface.Paint);

            // a giant burger on the roof, so the stand reads from across the park
            Transform burger = new GameObject("Roof Burger").transform;
            burger.SetParent(stand, false);
            burger.localPosition = new Vector3(0f, 2.75f, 0f);
            Color bun = new Color(0.85f, 0.58f, 0.25f);
            Prims.Make(PrimitiveType.Cylinder, "Bun", burger, new Vector3(0f, 0.2f, 0f), new Vector3(1.9f, 0.2f, 1.9f), bun, false);
            Prims.Make(PrimitiveType.Cylinder, "Lettuce", burger, new Vector3(0f, 0.44f, 0f), new Vector3(2.05f, 0.04f, 2.05f), new Color(0.35f, 0.7f, 0.2f), false);
            Prims.Make(PrimitiveType.Cylinder, "Patty", burger, new Vector3(0f, 0.6f, 0f), new Vector3(1.95f, 0.13f, 1.95f), new Color(0.32f, 0.17f, 0.10f), false);
            Prims.Make(PrimitiveType.Cylinder, "Cheese", burger, new Vector3(0f, 0.75f, 0f), new Vector3(2.0f, 0.025f, 2.0f), new Color(0.98f, 0.75f, 0.15f), false);
            Prims.Make(PrimitiveType.Sphere, "Top Bun", burger, new Vector3(0f, 0.8f, 0f), new Vector3(1.9f, 1.1f, 1.9f), bun, false);

            // picnic table
            Prims.Box("Table", stand, new Vector3(-3.6f, 0.75f, 3.2f), new Vector3(1.8f, 0.08f, 0.8f), new Color(0.5f, 0.33f, 0.2f));
            Prims.Box("Seat", stand, new Vector3(-3.6f, 0.45f, 2.55f), new Vector3(1.8f, 0.06f, 0.3f), new Color(0.5f, 0.33f, 0.2f));
            Prims.Box("Seat", stand, new Vector3(-3.6f, 0.45f, 3.85f), new Vector3(1.8f, 0.06f, 0.3f), new Color(0.5f, 0.33f, 0.2f));
            Prims.Box("Table Leg", stand, new Vector3(-4.3f, 0.37f, 3.2f), new Vector3(0.08f, 0.74f, 1.5f), black, false);
            Prims.Box("Table Leg", stand, new Vector3(-2.9f, 0.37f, 3.2f), new Vector3(0.08f, 0.74f, 1.5f), black, false);

            AddPlace(root, Kind.Food, "order food", new Vector3(7.0f, y, 0f), 90f);

            // --- Pluckin' Belle, the fried chicken shack on the south side ---
            Transform chicken = Hut(root, "Pluckin' Belle", new Vector3(6.5f, y, -22.5f), new Color(0.96f, 0.93f, 0.86f), red);
            chicken.localRotation = Quaternion.Euler(0f, 180f, 0f);
            Sign(chicken, "chicken_sign", new Vector3(0f, 4.15f, -1.0f), Quaternion.identity, new Vector2(6.0f, 1.5f));
            for (int side = -1; side <= 1; side += 2)
                Prims.Box("Sign Leg", chicken, new Vector3(side * 2.6f, 3.6f, -1.0f), new Vector3(0.12f, 0.8f, 0.12f), steel, false);
            AddPlace(root, Kind.Food, "order chicken", new Vector3(6.5f, y, -18.6f), 180f).menu = ChickenMenu;

            // --- barber and clothes shop on the north side of the park ---
            Transform barber = Hut(root, "Barber", new Vector3(-16f, y, 22.5f), new Color(0.90f, 0.88f, 0.84f), new Color(0.15f, 0.25f, 0.55f));
            for (int i = 0; i < 8; i++)   // the striped pole
                Prims.Make(PrimitiveType.Cylinder, "Pole", barber, new Vector3(-3.3f, 0.5f + i * 0.25f, -2.2f), new Vector3(0.22f, 0.125f, 0.22f),
                    i % 3 == 0 ? red : (i % 3 == 1 ? Color.white : new Color(0.15f, 0.25f, 0.7f)), false, Surface.Paint);
            Prims.Make(PrimitiveType.Sphere, "Pole Cap", barber, new Vector3(-3.3f, 2.5f, -2.2f), new Vector3(0.3f, 0.3f, 0.3f), steel, false);
            // giant scissors on the roof
            for (int side = -1; side <= 1; side += 2)
            {
                GameObject blade = Prims.Box("Blade", barber, new Vector3(0.5f, 4.1f, -1.2f), new Vector3(2.6f, 0.22f, 0.06f), steel, false);
                blade.transform.localRotation = Quaternion.Euler(0f, 0f, side * 14f);
                Prims.Make(PrimitiveType.Cylinder, "Handle", barber, new Vector3(-1.1f, 4.1f + side * 0.42f, -1.2f), new Vector3(0.55f, 0.04f, 0.55f), red, false)
                    .transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            }
            AddPlace(root, Kind.Barber, "get a haircut", new Vector3(-16f, y, 18.6f), 180f);

            Transform clothes = Hut(root, "Clothes Shop", new Vector3(16f, y, 22.5f), new Color(0.20f, 0.20f, 0.22f), new Color(0.85f, 0.30f, 0.55f));
            // a giant T-shirt on the roof
            Color tee = new Color(0.95f, 0.75f, 0.1f);
            Prims.Box("Shirt Body", clothes, new Vector3(0f, 4.3f, -1.2f), new Vector3(1.5f, 1.7f, 0.2f), tee, false, Surface.Paint);
            for (int side = -1; side <= 1; side += 2)
                Prims.Box("Sleeve", clothes, new Vector3(side * 1.0f, 4.85f, -1.2f), new Vector3(0.9f, 0.55f, 0.2f), tee, false, Surface.Paint)
                    .transform.localRotation = Quaternion.Euler(0f, 0f, side * -28f);
            AddPlace(root, Kind.Clothes, "buy clothes", new Vector3(16f, y, 18.6f), 180f);

            // --- gun store on the south-west side, facing the park centre ---
            Transform gunStore = Hut(root, "Gun Store", new Vector3(-16f, y, -22.5f), new Color(0.32f, 0.30f, 0.27f), new Color(0.70f, 0.10f, 0.08f));
            gunStore.localRotation = Quaternion.Euler(0f, 180f, 0f);
            // a giant pistol on the roof
            Prims.Box("Sign Barrel", gunStore, new Vector3(0.3f, 4.6f, -1.2f), new Vector3(2.6f, 0.5f, 0.3f), black, false);
            Prims.Box("Sign Grip", gunStore, new Vector3(1.25f, 3.95f, -1.2f), new Vector3(0.6f, 1.1f, 0.3f), new Color(0.35f, 0.2f, 0.1f), false).transform.localRotation = Quaternion.Euler(0f, 0f, -12f);
            Prims.Box("Sign Guard", gunStore, new Vector3(0.65f, 4.25f, -1.2f), new Vector3(0.5f, 0.08f, 0.2f), black, false);
            AddPlace(root, Kind.Guns, "buy guns", new Vector3(-16f, y, -18.6f), 0f);

            // --- spray garage on the east side: drive in from the road ---
            Transform garage = new GameObject("Spray Garage").transform;
            garage.SetParent(root, false);
            garage.localPosition = new Vector3(22f, y, -18f);
            Color wall = new Color(0.78f, 0.74f, 0.66f), trim = new Color(0.10f, 0.45f, 0.75f);
            Prims.Box("Back Wall", garage, new Vector3(-4.6f, 2f, 0f), new Vector3(0.3f, 4f, 7.6f), wall, true, Surface.Concrete, 2f, 1f);
            Prims.Box("Side Wall", garage, new Vector3(0f, 2f, 3.65f), new Vector3(9.5f, 4f, 0.3f), wall, true, Surface.Concrete, 3f, 1f);
            Prims.Box("Side Wall", garage, new Vector3(0f, 2f, -3.65f), new Vector3(9.5f, 4f, 0.3f), wall, true, Surface.Concrete, 3f, 1f);
            Prims.Box("Roof", garage, new Vector3(0f, 4.1f, 0f), new Vector3(9.9f, 0.25f, 7.9f), trim, true, Surface.Paint);
            Prims.Box("Floor", garage, new Vector3(1.5f, 0.02f, 0f), new Vector3(12.5f, 0.04f, 7f), new Color(0.30f, 0.30f, 0.32f), false, Surface.Concrete, 4f, 2f);
            Prims.Box("Door Band", garage, new Vector3(4.8f, 3.6f, 0f), new Vector3(0.2f, 0.8f, 7.6f), trim, false, Surface.Paint);
            // a giant spray can on the roof
            Prims.Make(PrimitiveType.Cylinder, "Can", garage, new Vector3(2.5f, 5.4f, 0f), new Vector3(1.3f, 1.2f, 1.3f), red, false, Surface.Paint);
            Prims.Make(PrimitiveType.Cylinder, "Can Top", garage, new Vector3(2.5f, 6.7f, 0f), new Vector3(0.9f, 0.12f, 0.9f), steel, false);
            Prims.Make(PrimitiveType.Cylinder, "Nozzle", garage, new Vector3(2.5f, 6.95f, 0f), new Vector3(0.3f, 0.15f, 0.3f), Color.white, false);
            AddPlace(root, Kind.Spray, "respray and repair", new Vector3(21.5f, y, -18f), 270f).size = 3.4f;

            ApplyToPlayer();
            ApplyLook();
        }

        /// <summary>A flat painted sign board (its picture under Resources/City/Signs) facing local -z, turned by rot.</summary>
        /// <summary>Half size of the gym room inside its walls (x across, z along), and the wall height.</summary>
        public const float GymHalfX = 5.0f, GymHalfZ = 6.0f, GymWallHeight = 4.2f, GymDoorWidth = 2.0f, GymDoorHeight = 2.5f;
        public static int GymLights { get; private set; }

        /// <summary>
        /// The Iron Grotto as a room, like San Andreas's gyms: brick-red walls, a mirror wall behind the weights,
        /// a ceiling with strip lights, a glass entrance door on the east side under the sign, and posters.
        /// </summary>
        void GymRoom(Transform gym, Color steel, Color black)
        {
            Transform room = new GameObject("Gym Room").transform;
            room.SetParent(gym, false);
            Color wall = new Color(0.78f, 0.75f, 0.68f), trim = new Color(0.12f, 0.12f, 0.13f), ceiling = new Color(0.50f, 0.50f, 0.48f);
            float t = 0.2f, h = GymWallHeight, hx = GymHalfX, hz = GymHalfZ;
            Prims.Box("Wall West", room, new Vector3(-hx, h * 0.5f, 0f), new Vector3(t, h, hz * 2f + t), wall, true, Surface.Concrete, 1.5f, 1f);
            Prims.Box("Wall North", room, new Vector3(0f, h * 0.5f, hz), new Vector3(hx * 2f + t, h, t), wall, true, Surface.Concrete, 1.5f, 1f);
            Prims.Box("Wall South", room, new Vector3(0f, h * 0.5f, -hz), new Vector3(hx * 2f + t, h, t), wall, true, Surface.Concrete, 1.5f, 1f);
            // east wall with the doorway in the middle
            float side = (hz * 2f + t - GymDoorWidth) * 0.5f;
            for (int s = -1; s <= 1; s += 2)
                Prims.Box("Wall East", room, new Vector3(hx, h * 0.5f, s * (GymDoorWidth * 0.5f + side * 0.5f)), new Vector3(t, h, side), wall, true, Surface.Concrete, 1f, 1f);
            Prims.Box("Wall East Lintel", room, new Vector3(hx, (h + GymDoorHeight) * 0.5f, 0f), new Vector3(t, h - GymDoorHeight, GymDoorWidth), wall, true, Surface.Concrete);
            Prims.Box("Roof", room, new Vector3(0f, h + 0.1f, 0f), new Vector3(hx * 2f + 0.6f, 0.2f, hz * 2f + 0.6f), new Color(0.3f, 0.3f, 0.32f), true, Surface.Concrete);
            Prims.Box("Ceiling", room, new Vector3(0f, h - 0.01f, 0f), new Vector3(hx * 2f - t, 0.02f, hz * 2f - t), ceiling, false);
            // painted walls broken up like an SA gym: a dark lower panel and a red stripe round three walls (the mirror has the fourth)
            Color dado = new Color(0.20f, 0.22f, 0.25f), stripe = new Color(0.72f, 0.14f, 0.10f);
            Prims.Box("Dado North", room, new Vector3(0f, 0.6f, hz - 0.12f), new Vector3(hx * 2f - t, 1.2f, 0.03f), dado, false, Surface.Paint);
            Prims.Box("Dado South", room, new Vector3(0f, 0.6f, -hz + 0.12f), new Vector3(hx * 2f - t, 1.2f, 0.03f), dado, false, Surface.Paint);
            Prims.Box("Stripe North", room, new Vector3(0f, 1.28f, hz - 0.12f), new Vector3(hx * 2f - t, 0.14f, 0.03f), stripe, false, Surface.Paint);
            Prims.Box("Stripe South", room, new Vector3(0f, 1.28f, -hz + 0.12f), new Vector3(hx * 2f - t, 0.14f, 0.03f), stripe, false, Surface.Paint);
            for (int s = -1; s <= 1; s += 2)
            {
                float zc = s * (GymDoorWidth * 0.5f + side * 0.5f);
                Prims.Box("Dado East", room, new Vector3(hx - 0.12f, 0.6f, zc), new Vector3(0.03f, 1.2f, side - 0.3f), dado, false, Surface.Paint);
                Prims.Box("Stripe East", room, new Vector3(hx - 0.12f, 1.28f, zc), new Vector3(0.03f, 0.14f, side - 0.3f), stripe, false, Surface.Paint);
            }
            Prims.Box("Skirting", room, new Vector3(-hx + 0.12f, 0.08f, 0f), new Vector3(0.04f, 0.16f, hz * 2f - t), trim, false);

            // the door: a glass door standing open on its hinge, with a dark frame
            Prims.Box("Door Frame", room, new Vector3(hx, GymDoorHeight + 0.04f, 0f), new Vector3(t + 0.04f, 0.08f, GymDoorWidth), trim, false);
            for (int s = -1; s <= 1; s += 2)
                Prims.Box("Door Frame", room, new Vector3(hx, GymDoorHeight * 0.5f, s * (GymDoorWidth * 0.5f - 0.04f)), new Vector3(t + 0.04f, GymDoorHeight, 0.08f), trim, false);
            Transform hinge = new GameObject("Entrance Door").transform;
            hinge.SetParent(room, false);
            hinge.localPosition = new Vector3(hx + t * 0.5f, 0f, GymDoorWidth * 0.5f - 0.08f);
            hinge.localRotation = Quaternion.Euler(0f, -80f, 0f);   // swung open outward
            Prims.Box("Door Glass", hinge, new Vector3(0f, GymDoorHeight * 0.5f - 0.02f, -0.45f), new Vector3(0.04f, GymDoorHeight - 0.12f, 0.86f), new Color(0.55f, 0.7f, 0.75f), false, Surface.Glass);
            Prims.Box("Door Bar", hinge, new Vector3(0.05f, 1.05f, -0.75f), new Vector3(0.04f, 0.04f, 0.3f), steel, false);

            // mirror wall behind the weights (west), framed, with a reflection probe so it shows the room
            Prims.Box("Mirror Frame", room, new Vector3(-hx + 0.11f, 1.45f, 0f), new Vector3(0.02f, 1.9f, hz * 2f - 1.0f), trim, false);
            GameObject mirror = Prims.Box("Mirror", room, new Vector3(-hx + 0.125f, 1.45f, 0f), new Vector3(0.012f, 1.78f, hz * 2f - 1.15f), new Color(0.85f, 0.88f, 0.9f), false);
            Renderer mr = mirror.GetComponent<Renderer>();
            if (mr != null)
            {
                Material m = new Material(mr.sharedMaterial);
                // silvered glass: mostly the reflection, but a pale base so it never reads as a black wall
                m.color = new Color(0.72f, 0.76f, 0.78f);
                if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.7f);
                if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.96f);
                mr.sharedMaterial = m;
            }
            var probeGo = new GameObject("Gym Reflections");
            probeGo.transform.SetParent(room, false);
            probeGo.transform.localPosition = new Vector3(0f, 1.6f, 0f);
            ReflectionProbe probe = probeGo.AddComponent<ReflectionProbe>();
            probe.mode = UnityEngine.Rendering.ReflectionProbeMode.Realtime;
            probe.refreshMode = UnityEngine.Rendering.ReflectionProbeRefreshMode.OnAwake;
            probe.size = new Vector3(hx * 2f, h, hz * 2f);
            probe.boxProjection = true;
            probe.resolution = 128;

            // fluorescent fixtures like SA's gyms: a metal housing with two warm tubes in each, two rows of three, and a
            // warm, dim light under each (the old bright panels against a white ceiling blew out to white)
            GymLights = 0;
            Color housing = new Color(0.32f, 0.33f, 0.34f);
            for (int row = -1; row <= 1; row += 2)
                for (int i = -1; i <= 1; i++)
                {
                    Vector3 at = new Vector3(row * 2.0f, h - 0.09f, i * 3.6f);
                    Prims.Box("Light Housing", room, at + Vector3.up * 0.04f, new Vector3(0.36f, 0.08f, 1.9f), housing, false, Surface.Paint);
                    for (int tube = -1; tube <= 1; tube += 2)
                    {
                        GameObject tb = Prims.Make(PrimitiveType.Cylinder, "Fluorescent Tube", room, at + new Vector3(tube * 0.08f, -0.03f, 0f), new Vector3(0.045f, 0.88f, 0.045f), new Color(1f, 0.97f, 0.9f), false);
                        tb.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                        Renderer tr = tb.GetComponent<Renderer>();
                        if (tr != null)
                        {
                            Material m = new Material(tr.sharedMaterial);
                            m.EnableKeyword("_EMISSION");
                            m.SetColor("_EmissionColor", new Color(1f, 0.93f, 0.8f) * 0.9f);
                            tr.sharedMaterial = m;
                        }
                    }
                    var lightGo = new GameObject("Gym Light");
                    lightGo.transform.SetParent(room, false);
                    lightGo.transform.localPosition = at + Vector3.down * 0.45f;
                    Light l = lightGo.AddComponent<Light>();
                    l.type = LightType.Point; l.range = 8f; l.intensity = 0.85f; l.color = new Color(1f, 0.88f, 0.72f);
                    l.shadows = LightShadows.None;
                    // per-pixel always: the floor is one big slab touched by all six, and with the quality level's few pixel
                    // lights the rest fell to per-vertex light on its corners, so the floor rendered near black (body18 luma 0.03)
                    l.renderMode = LightRenderMode.ForcePixel;
                    GymLights++;
                }

            // (a sign's picture faces away from its rotation's forward, so forward points into the wall)
            // posters: the gym's own name inside over the mirror, and pump-up posters round the walls
            Sign(room, "gym_sign", new Vector3(-hx + 0.13f, 3.15f, 0f), Quaternion.Euler(0f, -90f, 0f), new Vector2(3.6f, 0.9f));
            Sign(room, "poster_nopain", new Vector3(-2.2f, 1.9f, hz - 0.12f), Quaternion.identity, new Vector2(1.0f, 1.5f));
            Sign(room, "poster_lift", new Vector3(1.6f, 1.9f, hz - 0.12f), Quaternion.identity, new Vector2(1.0f, 1.5f));
            Sign(room, "poster_pump", new Vector3(-1.0f, 1.9f, -hz + 0.12f), Quaternion.Euler(0f, 180f, 0f), new Vector2(1.0f, 1.5f));
            Sign(room, "poster_lift", new Vector3(hx - 0.12f, 1.9f, -3.8f), Quaternion.Euler(0f, 90f, 0f), new Vector2(1.0f, 1.5f));

            // more kit, like an SA gym: a squat rack, a cable machine, a second treadmill, kettlebells, a plate tree, a water cooler
            Transform rack = new GameObject("Squat Rack").transform;
            rack.SetParent(room, false);
            rack.localPosition = new Vector3(-3.4f, 0f, 4.6f);
            foreach (Vector2 c in new[] { new Vector2(-0.65f, -0.5f), new Vector2(0.65f, -0.5f), new Vector2(-0.65f, 0.5f), new Vector2(0.65f, 0.5f) })
                Prims.Box("Rack Upright", rack, new Vector3(c.x, 1.15f, c.y), new Vector3(0.08f, 2.3f, 0.08f), steel);
            for (int s = -1; s <= 1; s += 2)
                Prims.Box("Rack Top", rack, new Vector3(0f, 2.28f, s * 0.5f), new Vector3(1.38f, 0.06f, 0.06f), steel, false);
            Barbell(rack, new Vector3(0f, 1.42f, -0.5f), steel, black, 0.24f, 1.9f);
            Transform cable = new GameObject("Cable Machine").transform;
            cable.SetParent(room, false);
            cable.localPosition = new Vector3(3.6f, 0f, 4.8f);
            for (int s = -1; s <= 1; s += 2)
                Prims.Box("Cable Post", cable, new Vector3(s * 0.45f, 1.1f, 0f), new Vector3(0.09f, 2.2f, 0.09f), steel);
            Prims.Box("Cable Top", cable, new Vector3(0f, 2.2f, 0f), new Vector3(1.0f, 0.1f, 0.12f), steel, false);
            Prims.Box("Weight Stack", cable, new Vector3(0f, 0.55f, 0f), new Vector3(0.38f, 0.9f, 0.18f), black);
            Prims.Box("Cable Seat", cable, new Vector3(0f, 0.45f, -0.9f), new Vector3(0.45f, 0.1f, 0.5f), new Color(0.75f, 0.12f, 0.10f));
            Transform mill2 = new GameObject("Treadmill 2").transform;
            mill2.SetParent(room, false);
            mill2.localPosition = new Vector3(-1.4f, 0f, 2.9f);
            Prims.Box("Deck", mill2, new Vector3(0f, 0.1f, 0f), new Vector3(0.85f, 0.2f, 1.9f), black, true, Surface.Rubber);
            Prims.Box("Post", mill2, new Vector3(-0.4f, 0.75f, 0.85f), new Vector3(0.06f, 1.2f, 0.06f), steel, false);
            Prims.Box("Post", mill2, new Vector3(0.4f, 0.75f, 0.85f), new Vector3(0.06f, 1.2f, 0.06f), steel, false);
            Prims.Box("Console", mill2, new Vector3(0f, 1.38f, 0.85f), new Vector3(0.9f, 0.3f, 0.1f), new Color(0.15f, 0.16f, 0.18f), false);
            for (int i = 0; i < 6; i++)
            {
                float r = 0.11f + 0.015f * i;
                Prims.Make(PrimitiveType.Sphere, "Kettlebell", room, new Vector3(-0.6f + i * 0.45f, r, -hz + 0.45f), Vector3.one * r * 2f, black, false);
            }
            Prims.Make(PrimitiveType.Cylinder, "Plate Tree", room, new Vector3(-4.3f, 0.6f, -1.6f), new Vector3(0.08f, 0.6f, 0.08f), steel, false);
            for (int i = 0; i < 4; i++)
                Prims.Make(PrimitiveType.Cylinder, "Plate", room, new Vector3(-4.3f, 0.25f + i * 0.28f, -1.6f), new Vector3(0.45f - i * 0.06f, 0.02f, 0.45f - i * 0.06f), black, false);
            Prims.Box("Water Cooler", room, new Vector3(hx - 0.35f, 0.55f, 2.8f), new Vector3(0.35f, 1.1f, 0.35f), new Color(0.9f, 0.9f, 0.92f));
            Prims.Make(PrimitiveType.Cylinder, "Water Bottle", room, new Vector3(hx - 0.35f, 1.3f, 2.8f), new Vector3(0.26f, 0.2f, 0.26f), new Color(0.45f, 0.7f, 0.95f), false, Surface.Glass);
        }

        /// <summary>
        /// Swaps the box stand-ins for real equipment models (proper proportions, worn finishes) and fills the room the way
        /// SA's gyms are kitted out: power rack, benches, dumbbell and kettlebell racks, treadmills, bikes, a rower,
        /// a leg press, a lat pulldown, a heavy bag, lockers, towels, a fan, a clock and a cooler. The stand-ins keep
        /// their colliders and the anchors the workouts use (seat, grips, pedals, bars); only their boxes stop drawing.
        /// </summary>
        Transform m_gymT; bool m_gymGoers;
        /// <summary>People working out, like SA's gym: one running on the far treadmill, one on the heavy bag, one
        /// resting on the mat, one by the power rack.</summary>
        void MakeGymGoers()
        {
            m_gymGoers = true;
            // the mirror's reflection was captured before the kit and the people were in the room (it read as a black wall):
            // capture it again now the room is furnished
            ReflectionProbe rp = m_gymT.GetComponentInChildren<ReflectionProbe>();
            if (rp != null) { rp.refreshMode = UnityEngine.Rendering.ReflectionProbeRefreshMode.ViaScripting; rp.RenderProbe(); }
            Pedestrians people = Pedestrians.Instance;
            Quaternion r = m_gymT.rotation;
            float yaw = r.eulerAngles.y;
            people.GymGoer(m_gymT.TransformPoint(new Vector3(-1.4f, 0.22f, 2.75f)), yaw, false, "run", 2.6f);
            people.GymGoer(m_gymT.TransformPoint(new Vector3(1.8f, 0f, -2.6f)), yaw + 180f, false, "punch");   // clear of the bag's weighted base
            people.GymGoer(m_gymT.TransformPoint(new Vector3(-3.4f, 0.07f, -3.7f)), yaw + 90f, true, "rest");
            people.GymGoer(m_gymT.TransformPoint(new Vector3(-1.9f, 0f, 4.2f)), yaw + 230f, false, "rest");
        }

        void DressGym(Transform gym)
        {
            m_gymT = gym;
            var hide = new HashSet<string> { "Bench", "Bench Leg", "Dumbbell Rack", "Bag Post", "Bag Arm", "Punch Bag", "Squat Rack",
                "Cable Machine", "Treadmill", "Treadmill 2", "Kettlebell", "Plate Tree", "Plate", "Water Cooler", "Water Bottle",
                "Base", "Flywheel Housing", "Seat Post", "Saddle", "Bar Post", "Bars", "Console", "Arm", "Pedal" };
            var all = new List<Transform>(gym.GetComponentsInChildren<Transform>(true));
            foreach (Transform t in all)
            {
                if (t == gym || t.parent == null) continue;
                bool inRack = t.parent.name == "Dumbbell Rack";
                if (hide.Contains(t.name) && (t.name != "Plate" || t.parent == gym || t.parent.name == "Gym Room")) GymKit.Hide(t);
            }
            foreach (Transform t in all)   // the dumbbells lying on the rack box
                if (t != null && t.name == "Barbell" && t.parent == gym && Mathf.Abs(t.localPosition.x + 2.9f) < 0.01f) GymKit.Hide(t);

            // the barbells the player lifts (and the one on the squat rack) become loaded Olympic bars at real size
            foreach (Transform bar in new[] { m_barbell, m_benchBar })
                if (bar != null) { HideBarParts(bar); GymKit.Put("barbell_loaded", bar, new Vector3(0f, -0.225f * 0.72f, 0f), 0f, 0.72f, false); }
            if (m_benchBells != null)
                foreach (Transform db in m_benchBells)
                    if (db != null) { HideBarParts(db); GymKit.Put("dumbbell_single", db, new Vector3(0f, -0.09f * 0.75f, 0f), 0f, 0.75f, false); }

            // stand-ins swapped one for one (front of each model is +z, so 180 turns a console to the room's +z)
            GymKit.Put("flat_bench", gym, new Vector3(-1.9f, 0f, -2.4f), 0f, 1f, false);
            GymKit.Put("treadmill", gym, new Vector3(0.2f, 0f, 2.9f), 180f, 1f, false);
            GymKit.Put("treadmill", gym, new Vector3(-1.4f, 0f, 2.9f), 180f, 1f, false);
            GymKit.Put("exercise_bike_upright", gym, new Vector3(2.3f, 0f, 2.45f), 180f, 1f, false);
            GymKit.Put("dumbbell_rack_loaded", gym, new Vector3(-3.95f, 0f, 1.2f), 90f);
            GymKit.Put("punching_bag_on_stand", gym, new Vector3(1.8f, 0f, -3.75f), 0f);
            GymKit.Put("power_rack", gym, new Vector3(-3.25f, 0f, 4.85f), 0f);
            GymKit.Put("lat_pulldown_station", gym, new Vector3(3.75f, 0f, 4.95f), 180f);
            GymKit.Put("kettlebell_set", gym, new Vector3(0.6f, 0f, -5.45f), 0f);
            GymKit.Put("weight_plate_tree", gym, new Vector3(-4.3f, 0f, -1.6f), 90f);
            GymKit.Put("water_cooler", gym, new Vector3(4.65f, 0f, 2.8f), -90f);
            // the rest of a working gym floor
            GymKit.Put("spin_bike", gym, new Vector3(3.5f, 0f, 2.45f), 180f);
            GymKit.Put("leg_press_machine", gym, new Vector3(3.85f, 0f, -4.6f), 0f);
            GymKit.Put("rowing_machine", gym, new Vector3(-1.4f, 0f, -5.1f), 90f);
            GymKit.Put("adjustable_bench_incline", gym, new Vector3(-2.65f, 0f, 1.6f), -90f);
            GymKit.Put("medicine_ball_rack", gym, new Vector3(-4.35f, 0f, -5.3f), 90f);
            GymKit.Put("yoga_mat_flat", gym, new Vector3(-3.4f, 0.06f, -3.9f), 90f, 1f, false);
            GymKit.Put("locker_bank", gym, new Vector3(0.2f, 0f, 5.62f), 180f);
            GymKit.Put("changing_bench", gym, new Vector3(0.2f, 0f, 4.75f), 0f);
            GymKit.Put("towel_shelf", gym, new Vector3(4.65f, 0f, -2.2f), -90f);
            GymKit.Put("standing_fan", gym, new Vector3(4.45f, 0f, 3.75f), -120f);
            GymKit.Put("wall_clock", gym, new Vector3(4.86f, 2.95f, 2.0f), -90f, 1f, false);
            GymKit.Put("barbell_loaded", gym, new Vector3(-3.25f, 1.35f - 0.225f * 0.72f, 4.45f), 0f, 0.72f, false);   // racked in the power rack
            // the floor: worn interlocking rubber tiles (1 m, seams, speckle, scuffs) instead of plain black
            Transform floor = gym.Find("Mat");
            if (floor != null)
            {
                Renderer fr = floor.GetComponent<Renderer>();
                fr.SetPropertyBlock(null);
                fr.sharedMaterial = GymKit.RubberFloor(new Vector2(GymHalfX - 0.1f, GymHalfZ - 0.1f));
            }
            // blue training mats in the middle like SA's gym floor: 2 x 1 m panels with seams between them
            Material blue = GymKit.MatMaterial(new Color(0.13f, 0.27f, 0.58f));
            for (int mx = 0; mx < 2; mx++)
                for (int mz = 0; mz < 3; mz++)
                {
                    GameObject panel = Prims.Box("Blue Mat", gym, new Vector3(-0.0f + mx * 2.02f, 0.078f, -1.55f + mz * 1.04f), new Vector3(1.99f, 0.035f, 1.01f), Color.white, false);
                    panel.GetComponent<Renderer>().SetPropertyBlock(null);
                    panel.GetComponent<Renderer>().sharedMaterial = blue;
                }
            GymKit.Put("battle_ropes", gym, new Vector3(3.75f, 0.06f, -0.35f), 0f, 1f, false);
            GymKit.Put("plyo_box", gym, new Vector3(2.55f, 0.095f, -1.25f), 20f);
            GymKit.Put("plyo_box", gym, new Vector3(1.75f, 0.095f, -1.45f), -10f, 0.8f);
            GymKit.Put("bumper_plate_stack", gym, new Vector3(-0.75f, 0.095f, -1.6f), 0f, 1f, false);
            GymKit.Put("foam_roller", gym, new Vector3(-0.65f, 0.095f, 0.85f), 70f, 1f, false);
            GymKit.Put("yoga_mat_rolled", gym, new Vector3(-0.3f, 0.095f, 1.05f), 15f, 1f, false);
            GymKit.Put("towel_folded", gym, new Vector3(-1.9f, 0.47f, -1.85f), 10f, 1f, false);
            GymKit.Put("towel_folded", gym, new Vector3(0.2f, 0.47f, 4.75f), -5f, 1f, false);
            GymKit.Put("water_bottle", gym, new Vector3(-0.85f, 0.06f, 2.0f), 0f, 1f, false);
            GymKit.Put("water_bottle", gym, new Vector3(1.85f, 0.06f, 1.95f), 0f, 1f, false);
            GymKit.Put("water_bottle", gym, new Vector3(1.0f, 0.06f, -2.7f), 0f, 1f, false);
            GymKit.Put("dumbbell_single", gym, new Vector3(-2.6f, 0.06f, -0.9f), 30f, 1f, false);
            GymKit.Put("dumbbell_single", gym, new Vector3(-2.45f, 0.06f, -0.55f), 75f, 1f, false);
        }

        static void HideBarParts(Transform bar)
        {
            for (int i = 0; i < bar.childCount; i++)
            {
                Transform c = bar.GetChild(i);
                if (c.name == "Bar" || c.name == "Plate") foreach (Renderer r in c.GetComponentsInChildren<Renderer>()) r.enabled = false;
            }
        }

        static void Sign(Transform parent, string picture, Vector3 pos, Quaternion rot, Vector2 size)
        {
            Texture2D tex = Resources.Load<Texture2D>("City/Signs/" + picture);
            GameObject board = Prims.Box("Sign Board", parent, pos, new Vector3(size.x + 0.12f, size.y + 0.12f, 0.08f), new Color(0.1f, 0.1f, 0.11f), false);
            board.transform.localRotation = rot;
            GameObject face = GameObject.CreatePrimitive(PrimitiveType.Quad);
            face.name = "Sign " + picture;
            Object.Destroy(face.GetComponent<Collider>());
            face.transform.SetParent(board.transform, false);
            // the quad faces -z; it sits just in front of the board's front face, in board space (unit cube scaled by size)
            face.transform.localPosition = new Vector3(0f, 0f, -0.51f);
            face.transform.localScale = new Vector3(size.x / (size.x + 0.12f), size.y / (size.y + 0.12f), 1f);
            var mat = new Material(Shader.Find("Standard"));
            mat.mainTexture = tex;
            mat.SetFloat("_Glossiness", 0.25f);
            mat.EnableKeyword("_EMISSION");
            mat.SetTexture("_EmissionMap", tex);
            mat.SetColor("_EmissionColor", new Color(0.25f, 0.25f, 0.25f));
            face.GetComponent<Renderer>().sharedMaterial = mat;
            SignsBuilt += tex != null ? 1 : 0;
        }

        /// <summary>Sign boards built with their pictures (for tests).</summary>
        public static int SignsBuilt { get; private set; }

        /// <summary>A small shop: walls, a glass front facing the park centre (-z), an awning and a flat roof.</summary>
        static Transform Hut(Transform root, string name, Vector3 pos, Color wall, Color accent)
        {
            Transform hut = new GameObject(name).transform;
            hut.SetParent(root, false);
            hut.localPosition = pos;
            Prims.Box("Walls", hut, new Vector3(0f, 1.6f, 0f), new Vector3(7f, 3.2f, 5f), wall, true, Surface.Paint);
            Prims.Box("Front", hut, new Vector3(0f, 1.45f, -2.52f), new Vector3(6.4f, 2.5f, 0.06f), Color.white, false, Surface.Storefront, 2f, 1f);
            Prims.Box("Roof", hut, new Vector3(0f, 3.3f, 0f), new Vector3(7.4f, 0.2f, 5.4f), accent, false, Surface.Paint);
            GameObject awning = Prims.Box("Awning", hut, new Vector3(0f, 2.85f, -3.1f), new Vector3(7f, 0.06f, 1.4f), accent, false, Surface.Paint);
            awning.transform.localRotation = Quaternion.Euler(-14f, 0f, 0f);
            Prims.Box("Step", hut, new Vector3(0f, 0.04f, -3.2f), new Vector3(7f, 0.08f, 1.6f), new Color(0.6f, 0.6f, 0.6f), false, Surface.Concrete, 3f, 1f);
            return hut;
        }

        static Transform Barbell(Transform parent, Vector3 pos, Color steel, Color plate, float plateRadius, float length = 1.5f)
        {
            Transform bar = new GameObject("Barbell").transform;
            bar.SetParent(parent, false);
            bar.localPosition = pos;
            GameObject rod = Prims.Make(PrimitiveType.Cylinder, "Bar", bar, Vector3.zero, new Vector3(0.035f, length * 0.5f, 0.035f), steel, false);
            rod.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            for (int side = -1; side <= 1; side += 2)
            {
                GameObject p = Prims.Make(PrimitiveType.Cylinder, "Plate", bar, new Vector3(side * length * 0.42f, 0f, 0f),
                    new Vector3(plateRadius * 2f, 0.03f + plateRadius * 0.1f, plateRadius * 2f), plate, false);
                p.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            }
            return bar;
        }

        Place AddPlace(Transform root, Kind kind, string prompt, Vector3 position, float facing)
        {
            GameObject marker = Prims.Make(PrimitiveType.Cylinder, "Marker " + kind, root, position + Vector3.up * 0.04f,
                new Vector3(0.9f, 0.02f, 0.9f), new Color(0.85f, 0.62f, 0.12f), false);   // a small amber disc, not a glowing red pad
            // SA's gym has no floor pads: you walk up to the machine and the prompt shows, so workout markers stay hidden
            if (IsWorkout(kind)) foreach (Renderer r in marker.GetComponentsInChildren<Renderer>()) r.enabled = false;
            var place = new Place { kind = kind, prompt = prompt, position = position, facing = facing, marker = marker.transform };
            Places.Add(place);
            return place;
        }

        public Place Find(Kind kind) => Places.Find(p => p.kind == kind);
        public static bool IsWorkout(Kind k) => k == Kind.Weights || k == Kind.Treadmill || k == Kind.Bike || k == Kind.Bench;

        // ---------- using a place ----------

        public bool Begin(Place place)
        {
            if (place == null || place.kind == Kind.Spray || Active != null || m_player.CurrentCar != null || m_player.Busy)
                return false;

            if (IsWorkout(place.kind) && m_workedToday >= DailyWorkoutLimit)
            {
                Game.Instance.Hud.Toast("You have worked out enough for today. Come back tomorrow.");
                return false;
            }

            Active = place;
            RepsDone = 0;
            m_padChoice = 0;
            m_repTime = 0f;
            m_player.Frozen = true;
            m_player.Teleport(place.position + Vector3.up * 0.05f, Quaternion.Euler(0f, place.facing, 0f));
            if (place.kind == Kind.Weights && m_player.Body != null)
                m_player.Body.SetLift(1f, 0f);
            if (place.kind == Kind.Bike && m_player.Body != null && m_bikeSeat != null)
            {
                // astride the saddle, feet on the pedals, hands on the bars (the same rider pose as a real bike)
                m_player.Teleport(m_bikeSeat.position, m_bike.rotation);
                m_player.Body.SetSeated(0f);
                m_player.Body.SetRide(1f, 0f, 1f, 10f);
                m_player.Body.SetRideTargets(m_bikeSeat, m_bikePedals[0], m_bikePedals[1], m_bikeGrips[0], m_bikeGrips[1]);
            }
            if (place.kind == Kind.Bench && m_player.Body != null)
            {
                m_player.Body.SetLie(1f, 0f);
            }
            // the mirror view: camera swings round to the front while choosing a look
            CameraRig rig = Game.Instance.Rig;
            if (rig != null && (place.kind == Kind.Barber || place.kind == Kind.Clothes))
            {
                m_rigYaw = rig.yaw; m_rigPitch = rig.pitch; m_rigMoved = true;
                rig.yaw = place.facing + 160f;
                rig.pitch = 6f;
                rig.fixedDistance = place.kind == Kind.Barber ? 1.5f : 2.7f;
                rig.fixedHeight = place.kind == Kind.Barber ? 1.6f : 1.05f;
            }
            Sfx.Play("UI/Click", 0.4f);
            if (place.kind == Kind.Weights && m_player != null) GymAudio.Rack(m_player.transform.position);
            if (IsWorkout(place.kind) || place.kind == Kind.Food)
                m_showUntil = Time.unscaledTime + 6f;
            return true;
        }

        public void End()
        {
            if (Active == null)
                return;
            if (m_player.Body != null)
            {
                m_player.Body.SetLift(0f, 0f);
                if (Active.kind == Kind.Bike)
                {
                    m_player.Body.SetRide(0f);
                    m_player.Body.SetRideTargets(null, null, null, null, null);
                    m_player.Teleport(Active.position + Vector3.up * 0.05f + m_bike.right * 0.6f, Quaternion.Euler(0f, Active.facing, 0f));
                }
                if (Active.kind == Kind.Bench)
                    m_player.Body.SetLie(0f, 0f);
            }
            if (m_benchBells != null)
                for (int i = 0; i < 2; i++) m_benchBells[i].SetLocalPositionAndRotation(m_benchRest[i], Quaternion.identity);
            if (m_benchBar != null)
                m_benchBar.SetLocalPositionAndRotation(m_benchBarRest, Quaternion.identity);
            m_player.TreadmillSpeed = 0f;
            if (m_belt != null) { Destroy(m_belt); m_belt = null; }
            m_player.Frozen = false;
            m_repTime = 0f;
            m_runBoost = 0f;
            if (m_barbell != null)
                m_barbell.SetPositionAndRotation(m_barbellRest.position, m_barbellRest.rotation);
            if (m_rigMoved && Game.Instance.Rig != null)
            {
                CameraRig rig = Game.Instance.Rig;
                rig.fixedDistance = 0f; rig.yaw = m_rigYaw; rig.pitch = m_rigPitch;
            }
            m_rigMoved = false;
            Active = null;
        }

        /// <summary>One lift of the barbell, or one burst on the treadmill. Returns false if busy or not exercising.</summary>
        /// <summary>Starts a fresh day's workout allowance (what midnight does; tests use it to train past the limit).</summary>
        public void NewDay() { m_workedToday = 0f; }

        public bool Rep()
        {
            if (Active == null || !IsWorkout(Active.kind) || m_repTime > 0f)
                return false;
            m_repTime = 0.0001f;
            return true;
        }

        AudioSource m_belt;
        Transform m_bike, m_crank, m_bikeSeat;
        Transform[] m_bikePedals, m_bikeGrips, m_benchBells;
        Vector3[] m_benchRest;
        Transform m_benchBar;
        Vector3 m_benchBarRest;
        /// <summary>The bench press bar (on its rack, or in the player's hands while pressing).</summary>
        public Transform BenchBar => m_benchBar;
        float m_crankAngle;
        /// <summary>Exercise bike crank angle in degrees (turns while pedalling).</summary>
        public float CrankAngle => m_crankAngle;

        void FinishRep()
        {
            RepsDone++;
            float gain;
            Vector3 at = m_player.transform.position;
            if (Active.kind == Kind.Weights || Active.kind == Kind.Bench)
            {
                // weights build muscle and strength (the bench a little more of both); a lifter burns a little fat
                bool bench = Active.kind == Kind.Bench;
                gain = Mathf.Lerp(0.9f, 0.35f, Muscle / 100f) * (bench ? 1.2f : 1f);
                SetBody(Muscle + gain, Fat - 0.25f, Stamina, Strength + gain * 1.3f, Hunger + 0.3f);
                GymAudio.Lift(at);
            }
            else
            {
                // cardio burns fat first; once lean it builds stamina (the bike burns a touch more, builds a touch less)
                bool bike = Active.kind == Kind.Bike;
                gain = Mathf.Lerp(0.9f, 0.35f, Stamina / 100f) * (bike ? 0.9f : 1f);
                if (Fat > LeanFat)
                    SetBody(Muscle, Fat - (bike ? 1.4f : 1.2f), Stamina + gain * 0.15f, Strength, Hunger + 0.4f);
                else
                    SetBody(Muscle, Fat - 0.1f, Stamina + gain, Strength, Hunger + 0.4f);
                if (Random.value < 0.3f) Sfx.PlayAt("Gym/Effort", at + Vector3.up * 1.5f, 0.5f);
            }

            m_workedToday += gain;
            if (m_workedToday >= DailyWorkoutLimit)
            {
                Game.Instance.Hud.Toast("Good session. You have worked out enough for today.");
                End();
            }
        }

        /// <summary>Buys and eats a meal from the menu.</summary>
        public bool Eat(int index)
        {
            if (index < 0 || index >= Menu.Length)
                return false;

            Game game = Game.Instance;
            Meal[] menu = Active != null && Active.menu != null ? Active.menu : Menu;
            if (index >= menu.Length)
                return false;
            Meal meal = menu[index];
            if (!Wallet.TrySpend(meal.price))
            {
                game.Hud.Toast("Not enough money for the " + meal.name);
                return false;
            }

            float now = Time.time;
            m_mealTimes.RemoveAll(t => now - t > 90f);
            m_mealTimes.Add(now);
            if (m_mealTimes.Count > 8)
            {
                // too much, too fast
                m_mealTimes.Clear();
                m_player.health = Mathf.Max(10f, m_player.health - 20f);
                SetStats(Muscle, Fat - 3f, Stamina);
                Sfx.Play("Water/Splash", 0.5f);
                game.Hud.Toast("You ate too much and threw up");
                return true;
            }

            // eating when already full is what makes you fat
            float overeat = Hunger < 25f ? 1.6f : Hunger > 60f ? 0.6f : 1f;
            SetBody(Muscle, Fat + meal.fat * overeat, Stamina, Strength, Hunger - meal.filling);
            m_player.health = Mathf.Min(m_player.maxHealth, m_player.health + meal.health);
            Sfx.Play("UI/Confirm", 0.4f);
            game.Hud.Toast(meal.name + " eaten" + (Fat >= 99.5f ? ". You can't get any fatter" : ""));
            return true;
        }

        // ---------- every frame ----------

        void Update()
        {
            Game game = Game.Instance;
            if (game == null || m_player == null || game.Paused)
                return;
            if (!m_gymGoers && m_gymT != null && Pedestrians.Instance != null && Pedestrians.Instance.Ready) MakeGymGoers();

            // a new day resets the workout limit; going hungry slowly burns fat, then muscle
            float hour = game.Clock.hour;
            if (m_lastHour >= 0f)
            {
                if (hour < m_lastHour - 12f)
                    m_workedToday = 0f;
                float passed = Mathf.Repeat(hour - m_lastHour, 24f);
                if (passed > 0f && passed < 2f)
                    Advance(passed);
            }
            m_lastHour = hour;
            if (m_player.CurrentCar != null) LastCar = m_player.CurrentCar;

            // running around is exercise too
            if (Active == null && m_player.CurrentCar == null && GameInput.Sprint && GameInput.Move.sqrMagnitude > 0.1f)
            {
                Stamina = Mathf.Min(100f, Stamina + 0.03f * Time.deltaTime);
                Fat = Mathf.Max(0f, Fat - 0.04f * Time.deltaTime);
            }

            // markers pulse; find the one the player is standing on
            Near = null;
            float pulse = 0.85f + 0.05f * Mathf.Sin(Time.time * 3f);
            foreach (Place place in Places)
            {
                place.marker.localScale = new Vector3(pulse * place.size / 1.3f, 0.02f, pulse * place.size / 1.3f);
                Vector3 d = m_player.transform.position - place.position;
                d.y = 0f;
                if (place.kind == Kind.Spray)
                    continue;
                if (Active == null && m_player.CurrentCar == null && d.sqrMagnitude < 1.1f * 1.1f)
                    Near = place;
            }

            // GameInput already ignores devices while the test overrides are on, as before
            Place spray = Find(Kind.Spray);
            Car driven = m_player.CurrentCar;
            SprayReady = spray != null && driven != null && !m_player.Busy && Mathf.Abs(driven.Speed) < 5f
                && Vector3.Distance(new Vector3(driven.transform.position.x, spray.position.y, driven.transform.position.z), spray.position) < 3.6f;
            if (SprayReady && GameInput.UseDown)
                Spray();
            if (GameInput.StatsDown)
                StatsOpen = !StatsOpen;
            if (PrivateOffered && GameInput.UseDown)
            {
                StartCoroutine(Private(Partner, m_privateCar));
                return;
            }
            if (!InDate && Active == null && Near == null && GameInput.UseDown && m_player.CurrentCar == null)
            {
                Pedestrian her = FlirtTarget();
                if (her != null) { Flirt(her, Random.value); return; }
            }
            if (Active == null)
            {
                // E / X, or F / Y (when no car is in reach to get into) start using the place underfoot
                if (Near != null && (GameInput.UseDown || (GameInput.EnterExitDown && m_player.FindNearestCar() == null)))
                    Begin(Near);
                if (Time.frameCount % 30 == 0)
                    ApplyToPlayer();
                return;
            }

            // E / F, or X / Y / B on a gamepad, leave
            if (GameInput.UseDown || GameInput.EnterExitDown || GameInput.MenuBack)
            {
                End();
                return;
            }

            if (Active.kind == Kind.Food || Active.kind == Kind.Barber || Active.kind == Kind.Clothes || Active.kind == Kind.Guns)
            {
                if (GameInput.ChooseDown(0)) Choose(0);
                if (GameInput.ChooseDown(1)) Choose(1);
                if (GameInput.ChooseDown(2)) Choose(2);

                // gamepad: d-pad (or left stick) up / down picks a line, A buys it
                if (GameInput.MenuUp) m_padChoice = (m_padChoice + 2) % 3;
                if (GameInput.MenuDown) m_padChoice = (m_padChoice + 1) % 3;
                if (GameInput.MenuConfirm && Active != null) Choose(m_padChoice);
                return;
            }

            // Space or A
            if (GameInput.RepDown)
                Rep();

            float rep = 0f;
            if (m_repTime > 0f)
            {
                m_repTime += Time.deltaTime;
                float dur = Active.kind == Kind.Bench ? BenchRepSeconds : RepSeconds;
                float k = Mathf.Clamp01(m_repTime / dur);
                // the bench press moves like a real lift (rep 0 = bar on the chest, 1 = arms locked out): a firm press up
                // (0.65 s), a short hold at lockout, then a slower controlled lowering back to the chest (about 1 s), easing in
                // and out at both ends (a plain sine started and stopped with a jolt and went up and down at the same speed)
                rep = Active.kind == Kind.Bench
                    ? (k < 0.36f ? Mathf.SmoothStep(0f, 1f, k / 0.36f) : k < 0.46f ? 1f : 1f - Mathf.SmoothStep(0f, 1f, (k - 0.46f) / 0.54f))
                    : Mathf.Sin(k * Mathf.PI);
                if (m_repTime >= dur)
                {
                    m_repTime = 0f;
                    FinishRep();
                    if (Active == null)
                        return;
                }
            }

            if (Active.kind == Kind.Bench)
            {
                // lying bench press: the bar sits across both palms, from the chest to arms' length
                m_player.Body.SetLie(1f, rep);
                if (m_player.Body.Lying > 0.98f)
                    m_benchBar.SetPositionAndRotation((m_player.Body.PalmL + m_player.Body.PalmR) * 0.5f, m_player.transform.rotation);
            }
            else if (Active.kind == Kind.Bike)
            {
                // pedal faster with each burst; the cranks turn and the pedals stay level
                m_runBoost = Mathf.MoveTowards(m_runBoost, m_repTime > 0f ? 1f : 0.25f, Time.deltaTime * 2.5f);
                m_crankAngle = Mathf.Repeat(m_crankAngle + Time.deltaTime * Mathf.Lerp(120f, 520f, m_runBoost), 360f);
                m_crank.localRotation = Quaternion.Euler(m_crankAngle, 0f, 0f);
                foreach (Transform pedal in m_bikePedals) pedal.rotation = m_bike.rotation;
                m_player.transform.SetPositionAndRotation(m_bikeSeat.position, m_bike.rotation);
                m_player.Body.SetRide(1f, m_crankAngle * Mathf.Deg2Rad, 1f, 10f);
                if (m_belt == null && Sfx.Ready) m_belt = GymAudio.Treadmill(m_bike.gameObject);
                if (m_belt != null) { m_belt.volume = 0.12f + 0.25f * m_runBoost; m_belt.pitch = 0.6f + 0.5f * m_runBoost; }
            }
            else if (Active.kind == Kind.Weights)
            {
                m_player.Body.SetLift(1f, rep);
                // the bar rides in the hands: thigh height at rest, chest height at the top of a curl
                Transform t = m_player.transform;
                Vector3 hands = t.position + t.forward * Mathf.Lerp(0.22f, 0.36f, rep) + Vector3.up * Mathf.Lerp(0.80f, 1.34f, rep);
                m_barbell.SetPositionAndRotation(hands, t.rotation);
            }
            else
            {
                m_runBoost = Mathf.MoveTowards(m_runBoost, m_repTime > 0f ? 1f : 0f, Time.deltaTime * 2.5f);
                m_player.TreadmillSpeed = Mathf.Lerp(2.2f, 9f, m_runBoost);
                if (m_belt == null && Sfx.Ready) m_belt = GymAudio.Treadmill(m_player.gameObject);
                if (m_belt != null) { m_belt.volume = 0.25f + 0.04f * m_player.TreadmillSpeed; m_belt.pitch = 0.8f + 0.05f * m_player.TreadmillSpeed; }
            }
        }

        // ---------- romance: flirting, a hug and a kiss, and the fade to black ----------

        public int Flirts { get; private set; }
        public int Dates { get; private set; }
        public bool InDate { get; private set; }
        /// <summary>0 = clear, 1 = the screen is black (the fade-to-black scene).</summary>
        public float FadeAlpha { get; private set; }
        public Pedestrian Partner { get; private set; }
        public IntimateScene LastScene { get; private set; }
        float m_privateUntil;
        Car m_privateCar;

        /// <summary>The woman right in front of the player, close enough to talk to.</summary>
        public Pedestrian FlirtTarget()
        {
            Pedestrians people = Pedestrians.Instance;
            if (people == null || m_player == null) return null;
            Pedestrian best = people.InFront(m_player.transform.position, m_player.transform.forward, 2.4f);
            return best != null && best.female && !best.Dead && best.state == Pedestrian.State.Walk ? best : null;
        }

        /// <summary>
        /// Chats her up. She says yes or no depending on sex appeal (roll 0..1: random in play, fixed in tests).
        /// Yes: a hug and a kiss on screen, and if she likes you enough and your car is near, an offer of somewhere private.
        /// </summary>
        public bool Flirt(Pedestrian p, float roll)
        {
            if (p == null || InDate || !p.female) return false;
            Flirts++;
            bool yes = roll < p.Willingness(Appeal);
            if (!yes)
            {
                p.SayLine("Voice/RefuseF");
                return false;
            }
            StartCoroutine(Embrace(p));
            return true;
        }

        System.Collections.IEnumerator Embrace(Pedestrian p)
        {
            InDate = true;
            Partner = p;
            m_player.Frozen = true;
            // face each other, close enough to hold
            Vector3 to = p.transform.position - m_player.transform.position; to.y = 0f;
            if (to.sqrMagnitude < 0.01f) to = m_player.transform.forward;
            Vector3 spot = p.transform.position - to.normalized * 0.42f;
            spot.y = m_player.transform.position.y;
            m_player.Teleport(spot, Quaternion.LookRotation(to.normalized));
            p.transform.rotation = Quaternion.LookRotation(-to.normalized);
            p.Embrace(m_player.transform, 5.5f);
            if (m_player.Body != null) m_player.Body.SetHug(1f, p.transform);
            p.SayLine("Voice/AcceptF");
            yield return new WaitForSeconds(1.4f);
            for (int i = 0; i < 2; i++)
            {
                Sfx.PlayAt("Intimate/Kiss", (p.transform.position + m_player.transform.position) * 0.5f + Vector3.up * 1.6f, 0.7f);
                yield return new WaitForSeconds(1.1f);
            }
            Car car = m_player.CurrentCar != null ? m_player.CurrentCar : LastCar;
            bool carNear = car != null && Vector3.Distance(car.transform.position, m_player.transform.position) < 30f;
            if (Appeal >= 60f && carNear)
            {
                p.SayLine("Voice/PrivateF");
                m_privateCar = car;
                m_privateUntil = Time.time + 6f;
            }
            yield return new WaitForSeconds(1.2f);
            if (m_player.Body != null) m_player.Body.SetHug(0f);
            p.EndEmbrace();
            m_player.Frozen = false;
            if (Time.time >= m_privateUntil) { InDate = false; Partner = null; }
        }

        /// <summary>True for a few seconds after she suggests somewhere private (E / X to accept).</summary>
        public bool PrivateOffered => Time.time < m_privateUntil && Partner != null && m_privateCar != null;

        /// <summary>
        /// The fade to black, San Andreas style: the screen goes black at the car and you only hear it (rocking,
        /// creaks, muffled voices, kisses, playful lines; never a pain sound). Afterwards: full health.
        /// </summary>
        public System.Collections.IEnumerator Private(Pedestrian p, Car car, float speed = 1f)
        {
            InDate = true;
            Partner = p;
            m_privateUntil = 0f;
            m_player.Frozen = true;
            for (float t = 0f; t < 1f; t += Time.deltaTime * speed * 1.5f) { FadeAlpha = t; yield return null; }
            FadeAlpha = 1f;
            if (p != null) p.gameObject.SetActive(false);
            LastScene = IntimateScene.Play(car.transform.position, true, 12f, speed);
            while (LastScene != null && !LastScene.Finished) yield return null;
            m_player.health = m_player.maxHealth;
            Dates++;
            if (p != null)
            {
                p.gameObject.SetActive(true);
                p.EndEmbrace();
                if (Pedestrians.Instance != null) Pedestrians.Instance.Place(p, m_player.transform.position);
            }
            for (float t = 1f; t > 0f; t -= Time.deltaTime * speed * 1.5f) { FadeAlpha = t; yield return null; }
            FadeAlpha = 0f;
            m_player.Frozen = false;
            InDate = false;
            Partner = null;
            Game.Instance.Hud.Toast("Feeling good. Health restored.");
        }

        // ---------- on screen ----------

        /// <summary>The full body stats screen (Tab / R3), San Andreas style.</summary>
        public bool StatsOpen { get; set; }

        /// <summary>The stats screen's rows, name and value 0..100, top to bottom.</summary>
        public (string name, float value)[] StatRows() => new[]
        {
            ("Fat", Fat), ("Stamina", Stamina), ("Muscle", Muscle), ("Strength", Strength), ("Hunger", Hunger), ("Sex appeal", Appeal),
        };

        void StatsScreen()
        {
            float w = 520f, h = 330f, x = (Screen.width - w) * 0.5f, y = (Screen.height - h) * 0.5f;
            GUI.color = new Color(0f, 0f, 0f, 0.78f);
            GUI.DrawTexture(new Rect(x, y, w, h), Texture2D.whiteTexture);
            GUI.color = Color.white;
            Centre(y + 10f, "STATS", m_big, new Color(1f, 0.9f, 0.4f));
            Color[] colors =
            {
                new Color(0.95f, 0.75f, 0.2f), new Color(0.3f, 0.7f, 0.95f), new Color(0.85f, 0.25f, 0.2f),
                new Color(0.9f, 0.5f, 0.2f), new Color(0.6f, 0.85f, 0.35f), new Color(0.95f, 0.4f, 0.7f),
            };
            var rows = StatRows();
            for (int i = 0; i < rows.Length; i++)
                Bar(x + 40f, y + 56f + i * 34f, rows[i].name, rows[i].value, colors[i], 260f, 120f);
            string extra = $"Sprint {SprintSeconds:F0} s     Lung capacity {BreathSeconds:F0} s     Punch x{MeleeFactor:F2}";
            GUI.Label(new Rect(x + 40f, y + 270f, w - 60f, 24f), extra, m_label);
            GUI.Label(new Rect(x + 40f, y + 296f, w - 60f, 24f), Starving ? "You are starving: eat something!" : (GameInput.PadConnected ? "R3 to close" : "Tab to close"), m_label);
        }

        void Bar(float x, float y, string name, float value, Color color, float width = 160f, float label = 86f)
        {
            GUI.color = Color.black;
            GUI.Label(new Rect(x + 1, y + 1, label + 4, 22), name, m_label);
            GUI.color = Color.white;
            GUI.Label(new Rect(x, y, label + 4, 22), name, m_label);
            GUI.color = new Color(0f, 0f, 0f, 0.6f);
            GUI.DrawTexture(new Rect(x + label, y + 4, width + 4, 14), Texture2D.whiteTexture);
            GUI.color = color;
            GUI.DrawTexture(new Rect(x + label + 2, y + 6, width * Mathf.Clamp01(value / 100f), 10), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        void Centre(float y, string text, GUIStyle style, Color color)
        {
            Rect r = new Rect(0, y, Screen.width, 34);
            GUI.color = Color.black;
            GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), text, style);
            GUI.color = color;
            GUI.Label(r, text, style);
            GUI.color = Color.white;
        }

        void OnGUI()
        {
            Game game = Game.Instance;
            if (game == null || m_player == null)
                return;

            if (m_label == null)
            {
                m_label = new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.Bold };
                m_big = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            }

            if (Active != null || game.Paused || Time.unscaledTime < m_showUntil)
            {
                Bar(20, 20, "Muscle", Muscle, new Color(0.85f, 0.25f, 0.2f));
                Bar(20, 44, "Fat", Fat, new Color(0.95f, 0.75f, 0.2f));
                Bar(20, 68, "Stamina", Stamina, new Color(0.3f, 0.7f, 0.95f));
                Bar(20, 92, "Strength", Strength, new Color(0.9f, 0.5f, 0.2f));
                Bar(20, 116, "Hunger", Hunger, new Color(0.6f, 0.85f, 0.35f));
            }

            if (StatsOpen)
                StatsScreen();
            if (FadeAlpha > 0f)
            {
                GUI.depth = -100;
                GUI.color = new Color(0f, 0f, 0f, FadeAlpha);
                GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
                GUI.color = Color.white;
            }

            if (game.Paused)
                return;

            float h = Screen.height;
            Color gold = new Color(1f, 0.9f, 0.4f);
            bool pad = GameInput.PadConnected;
            if (Active == null)
            {
                string use = pad ? "X or Y" : "E or F";
                if (SprayReady)
                    Centre(h - 120, "Press " + (pad ? "X" : "E") + " to respray and repair   $" + SprayPrice, m_big, gold);
                else if (Near != null)
                    Centre(h - 120, "Press " + use + " to " + Near.prompt, m_big, gold);
                else if (PrivateOffered)
                    Centre(h - 120, "Press " + (pad ? "X" : "E") + " to go somewhere private", m_big, gold);
                else if (!InDate && m_player.CurrentCar == null && FlirtTarget() != null)
                    Centre(h - 120, "Press " + (pad ? "X" : "E") + " to chat her up", m_big, gold);
                return;
            }

            switch (Active.kind)
            {
                case Kind.Weights:
                    Centre(h - 150, (pad ? "Tap SPACE / A to lift      Reps: " : "Tap SPACE to lift      Reps: ") + RepsDone, m_big, gold);
                    Centre(h - 116, pad ? "E / B to stop" : "E to stop", m_big, Color.white);
                    break;
                case Kind.Treadmill:
                case Kind.Bike:
                    Centre(h - 150, (pad ? "Tap SPACE / A to " : "Tap SPACE to ") + (Active.kind == Kind.Bike ? "pedal hard      Bursts: " : "sprint      Bursts: ") + RepsDone, m_big, gold);
                    Centre(h - 116, pad ? "E / B to stop" : "E to stop", m_big, Color.white);
                    Centre(h - 84, Fat > LeanFat ? "Burning fat" : "Building stamina", m_big, new Color(0.6f, 0.9f, 1f));
                    break;
                case Kind.Bench:
                    Centre(h - 150, (pad ? "Tap SPACE / A to press      Reps: " : "Tap SPACE to press      Reps: ") + RepsDone, m_big, gold);
                    Centre(h - 116, pad ? "E / B to stop" : "E to stop", m_big, Color.white);
                    break;
                default:
                    string[] lines = MenuLines();
                    for (int i = 0; i < lines.Length; i++)
                    {
                        string line = (i + 1) + "   " + lines[i];
                        if (pad && i == m_padChoice)
                            line = ">  " + line + "  <";
                        Centre(h - 220 + i * 32, line, m_big, gold);
                    }
                    Centre(h - 116, pad ? "1, 2, 3 or D-pad + A to choose      E / B to leave" : "Press 1, 2 or 3 to choose      E to leave", m_big, Color.white);
                    break;
            }
        }
    }
}
