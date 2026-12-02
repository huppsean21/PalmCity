using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// Guns: bought at the gun store, fired with the left mouse button where the camera points.
    /// Bullets damage cars; a car with no health left is wrecked.
    /// </summary>
    [DefaultExecutionOrder(900)]
    public class Weapons : MonoBehaviour
    {
        public enum Kind { Unarmed, Pistol, Smg, Shotgun }

        public struct Spec
        {
            public string name;
            public int price, rounds, pellets;
            public float damage, interval, range, spread, length;
            public bool auto;
        }

        public static readonly Spec[] Specs =
        {
            new Spec { name = "Unarmed" },
            new Spec { name = "Pistol", price = 200, rounds = 60, pellets = 1, damage = 35f, interval = 0.28f, range = 150f, spread = 0.4f, length = 0.20f },
            new Spec { name = "SMG", price = 500, rounds = 150, pellets = 1, damage = 22f, interval = 0.09f, range = 120f, spread = 1.6f, length = 0.34f, auto = true },
            new Spec { name = "Shotgun", price = 600, rounds = 30, pellets = 8, damage = 24f, interval = 0.9f, range = 45f, spread = 4.5f, length = 0.62f },
        };

        public readonly int[] Ammo = new int[4];
        public Kind Current { get; private set; }
        public int ShotsFired { get; private set; }

        // GTA V-style bloom: each shot opens the cone a little, moving opens it more, aiming steadies it, and it
        // closes again within a second or two of letting off; a careful first shot from standing still is true
        public static readonly float[] Kick = { 0f, 0.7f, 0.45f, 1.6f };
        public const float BloomMax = 4f, BloomRecover = 2f, MovingSpread = 1.2f, AimSteady = 0.7f;
        /// <summary>Extra cone from sustained fire, degrees.</summary>
        public float Bloom { get; private set; }
        /// <summary>Half-angle of the cone the next shot goes in, degrees.</summary>
        public float SpreadNow
        {
            get
            {
                float s = Specs[(int)Current].spread + Bloom;
                if (m_player != null && m_player.GroundSpeed > 1.5f) s += MovingSpread * Mathf.Clamp01(m_player.GroundSpeed / 5.7f);
                if (Aiming) s *= AimSteady;
                return s;
            }
        }
        /// <summary>How far the last bullet went off the line to the target, degrees (tests).</summary>
        public float LastDeviation { get; private set; }
        /// <summary>A gun is up (held aim or fired in the last moment): the camera zooms for it.</summary>
        public bool Aiming => Current != Kind.Unarmed && Time.time < m_aimUntil && CanShoot;

        PlayerController m_player;
        Transform m_gun;
        float m_nextShot, m_aimUntil;
        GUIStyle m_text;

        public void Init(PlayerController player)
        {
            m_player = player;
        }

        public void SetAmmo(int[] ammo)
        {
            for (int i = 0; i < Ammo.Length; i++)
                Ammo[i] = ammo != null && i < ammo.Length && i > 0 ? Mathf.Max(0, ammo[i]) : 0;
            Current = Kind.Unarmed;
            for (int i = Ammo.Length - 1; i > 0; i--)
                if (Ammo[i] > 0) Current = (Kind)i;
            RefreshGun();
        }

        /// <summary>Takes a weapon in hand (fists always; a gun only with rounds for it).</summary>
        public void Select(Kind kind)
        {
            if (kind != Kind.Unarmed && Ammo[(int)kind] <= 0)
                return;
            Current = kind;
            RefreshGun();
        }

        public void Give(Kind kind, int rounds)
        {
            if (kind == Kind.Unarmed)
                return;
            Ammo[(int)kind] += rounds;
            Current = kind;
            RefreshGun();
        }

        /// <summary>Buys a gun (or more ammunition for it) from the store menu: 0 pistol, 1 SMG, 2 shotgun.</summary>
        public bool Buy(int index)
        {
            Kind kind = (Kind)(index + 1);
            if (index < 0 || index > 2)
                return false;
            Game game = Game.Instance;
            Spec spec = Specs[(int)kind];
            if (!PlayerState.Of(m_player).TrySpend(spec.price))
            {
                game.Hud.Toast("Not enough money for the " + spec.name);
                return false;
            }
            Give(kind, spec.rounds);
            Sfx.Play("UI/Pickup", 0.6f);
            Sfx.Play("Weapons/Reload", 0.7f);
            game.Hud.Toast(spec.name + " bought: " + Ammo[(int)kind] + " rounds");
            return true;
        }

        /// <summary>Steps back to the previous weapon that has ammunition (or bare fists).</summary>
        // GTA V-style switch: the old weapon goes down to the hip, the new one comes up from it; no shooting
        // until it is up (holster 0.2 s, draw 0.25 s)
        public const float HolsterSeconds = 0.2f, DrawSeconds = 0.25f;
        float m_switchAt = -10f;
        /// <summary>A weapon change is under way (can't fire yet).</summary>
        public bool Switching => Time.time - m_switchAt < HolsterSeconds + DrawSeconds;
        /// <summary>How far the switching arm has dropped toward the hip, 0..1 (tests).</summary>
        public float SwitchDrop { get; private set; }

        void StartSwitch(Kind was)
        {
            if (Current != was) m_switchAt = Time.time;
        }

        void LateUpdate()
        {
            float t = Time.time - m_switchAt;
            if (t < 0f || t > HolsterSeconds + DrawSeconds) { SwitchDrop = 0f; return; }
            SwitchDrop = t < HolsterSeconds ? Mathf.SmoothStep(0f, 1f, t / HolsterSeconds) : Mathf.SmoothStep(1f, 0f, (t - HolsterSeconds) / DrawSeconds);
            if (m_gun != null) m_gun.gameObject.SetActive(Current != Kind.Unarmed && t >= HolsterSeconds);
            if (m_player == null || m_player.Body == null || m_player.Body.Anim == null) return;
            Animator a = m_player.Body.Anim;
            Transform upper = a.GetBoneTransform(HumanBodyBones.RightUpperArm), lower = a.GetBoneTransform(HumanBodyBones.RightLowerArm);
            Vector3 axis = m_player.transform.right;
            if (upper != null) upper.rotation = Quaternion.AngleAxis(60f * SwitchDrop, axis) * upper.rotation;
            if (lower != null) lower.rotation = Quaternion.AngleAxis(-25f * SwitchDrop, axis) * lower.rotation;
        }

        public void CyclePrevious()
        {
            Kind was = Current;
            int count = Ammo.Length;
            for (int step = 1; step <= count; step++)
            {
                int i = (((int)Current - step) % count + count) % count;
                if (i == 0 || Ammo[i] > 0)
                {
                    Current = (Kind)i;
                    break;
                }
            }
            StartSwitch(was);
            RefreshGun();
            Sfx.Play("Weapons/Switch", 0.5f);
        }

        public void Cycle()
        {
            Kind was = Current;
            for (int step = 1; step <= Ammo.Length; step++)
            {
                int i = ((int)Current + step) % Ammo.Length;
                if (i == 0 || Ammo[i] > 0)
                {
                    Current = (Kind)i;
                    break;
                }
            }
            StartSwitch(was);
            RefreshGun();
            Sfx.Play("Weapons/Switch", 0.5f);
        }

        void RefreshGun()
        {
            if (m_player == null || m_player.Body == null || m_player.Body.RightHand == null)
                return;
            if (m_gun == null)
            {
                // a simple gun in the right hand; its barrel runs down the forearm, which points forward when aiming
                m_gun = new GameObject("Gun").transform;
                m_gun.SetParent(m_player.Body.RightHand, false);
                m_gun.localPosition = Vector3.zero;   // the mount keeps the grip in the palm
                Color metal = new Color(0.09f, 0.09f, 0.10f);
                Prims.Box("Barrel", m_gun, new Vector3(0f, -0.5f, 0.02f), new Vector3(0.035f, 1f, 0.05f), metal, false);
                Prims.Box("Grip", m_gun, new Vector3(0f, 0f, -0.035f), new Vector3(0.035f, 0.05f, 0.11f), metal, false);
            }
            Spec spec = Specs[(int)Current];
            m_gun.gameObject.SetActive(Current != Kind.Unarmed);
            Transform barrel = m_gun.Find("Barrel");
            barrel.localScale = new Vector3(0.035f, spec.length, Current == Kind.Shotgun ? 0.06f : 0.05f);
            barrel.localPosition = new Vector3(0f, -spec.length * 0.5f, 0.02f);
        }

        /// <summary>Tests arm this so Fire() works from a car without holding aim.</summary>
        public bool DriveByEnabled;
        public int DriveByShots { get; private set; }
        public int DriversFled { get; private set; }

        bool InCar => m_player != null && m_player.CurrentCar != null;
        bool CanShoot => m_player != null && !m_player.Busy && !m_player.Frozen
            && (!InCar || GameInput.Aim || DriveByEnabled);

        void Update()
        {
            Game game = Game.Instance;
            if (game == null || m_player == null)
                return;

            if (m_player.Body != null)
            {
                m_player.Body.SetAim((Current != Kind.Unarmed || Time.time < m_punching) && Time.time < m_aimUntil && CanShoot ? 1f : 0f);
                // a gun in hand: the right hand grips it (bare handed, Melee clenches or relaxes the fists)
                if (Current != Kind.Unarmed) CharacterKit.SetGrip(m_player.Body.Anim, CharacterKit.Hand.Right, 1f);
            }

            Bloom = Mathf.MoveTowards(Bloom, 0f, BloomRecover * Time.deltaTime);
            if (game.Paused || GameInput.overrideEnabled)
                return;

            // Q or RB next weapon, LB previous
            if (GameInput.WeaponNextDown)
                Cycle();
            if (GameInput.WeaponPrevDown)
                CyclePrevious();

            // LT holds the aiming pose (the shot still goes where the camera points)
            if (GameInput.Aim && CanShoot)
            {
                m_aimUntil = Mathf.Max(m_aimUntil, Time.time + 0.15f);
                if (InCar) ScareAimedDrivers();
            }

            Spec spec = Specs[(int)Current];
            // the mouse only fires while the cursor is captured (so clicking into the window does not shoot);
            // the right trigger fires whenever the player is on foot
            bool mouse = GameInput.FireMouse(spec.auto) && Cursor.lockState == CursorLockMode.Locked;
            bool trigger = mouse || GameInput.FirePad(spec.auto);
            if (trigger)
            {
                // bare handed: the San Andreas combo, kicks and stomps (Melee); Punch() stays as the one-off jab
                if (Current == Kind.Unarmed) { if (m_player.Fists != null) m_player.Fists.Attack(); else Punch(); }
                else Fire();
            }
        }

        /// <summary>Bare fists: hits whoever is right in front. More muscle hits harder.</summary>
        public bool Punch()
        {
            if (!CanShoot || Time.time < m_nextShot)
                return false;
            m_nextShot = Time.time + 0.45f;
            m_aimUntil = Time.time + 0.3f;
            m_punching = Time.time + 0.3f;
            if (m_player.Body != null)
                m_player.Body.PlayPunch();
            Sfx.PlayAt("Melee/Whoosh", m_player.transform.position + Vector3.up * 1.3f, 0.55f);
            if (Random.value < 0.35f) Sfx.PlayAt("Voice/Grunt", m_player.transform.position + Vector3.up * 1.6f, 0.45f);

            Pedestrian target = Pedestrians.Instance != null
                ? Pedestrians.Instance.InFront(m_player.transform.position, m_player.transform.forward, 1.7f) : null;
            float muscle = Game.Instance.Life != null ? Game.Instance.Life.Muscle / 100f : 0f;
            // muscle and strength each add up to half again (a fully built, fully trained fighter hits twice as hard)
            float damage = 14f * (Game.Instance.Life != null ? Game.Instance.Life.MeleeFactor : 1f);
            if (target == null)
            {
                // a driver through the window or the open door (one in passing traffic is in a real car from then on)
                Occupant person = Occupant.InReach(m_player.transform.position, m_player.transform.forward, 1.9f);
                if (person == null && Traffic.Instance != null)
                    foreach (TrafficCar tc in Traffic.Instance.Cars)
                    {
                        if (tc == null || tc.DriverBody == null) continue;
                        Vector3 to = tc.DriverBody.Hips.position - m_player.transform.position; to.y = 0f;
                        if (to.magnitude > 1.9f || Vector3.Dot(to.normalized, m_player.transform.forward) < 0.45f) continue;
                        Vector3 l = tc.transform.InverseTransformPoint(m_player.transform.position);
                        if (l.x > -0.5f) continue;   // from the driver's side only
                        Car car = tc.Convert();
                        person = car != null ? car.NpcDriver : null;
                        break;
                    }
                if (person == null)
                    return false;
                person.Hurt(damage, true, PlayerState.Of(m_player), m_player.transform.position);
                PunchesLanded++;
                return true;
            }

            target.Damage(damage, true, PlayerState.Of(m_player));
            Sfx.PlayAt(muscle > 0.5f ? "Melee/HitHeavy" : "Melee/Hit", target.transform.position + Vector3.up * 1.4f, 0.9f);
            return true;
        }

        float m_punching;
        /// <summary>Punches that landed on a driver or officer (for tests).</summary>
        public int PunchesLanded { get; private set; }
        /// <summary>Bullets that hit a driver or officer (for tests).</summary>
        public int ShotsOnPeople { get; private set; }

        /// <summary>Fires where the camera is pointing.</summary>
        public bool Fire()
        {
            Camera cam = Camera.main;
            if (cam == null || m_player == null)
                return false;
            Vector3 eye = cam.transform.position, forward = cam.transform.forward;
            float skip = Mathf.Max(0f, Vector3.Dot(m_player.transform.position + Vector3.up * 1.4f - eye, forward)) + 0.7f;
            Vector3 aim = eye + forward * 300f;
            if (Physics.Raycast(eye + forward * skip, forward, out RaycastHit hit, 300f, ~0, QueryTriggerInteraction.Ignore))
                aim = hit.point;
            return FireAt(aim);
        }

        /// <summary>Fires the gun in hand at a point in the world. Returns false if it cannot fire right now.</summary>
        public bool FireAt(Vector3 point)
        {
            Spec spec = Specs[(int)Current];
            if (Current == Kind.Unarmed || !CanShoot || Time.time < m_nextShot || Switching)
                return false;
            if (Ammo[(int)Current] <= 0)
            {
                Sfx.Play("Weapons/DryFire", 0.6f);
                Cycle();
                return false;
            }

            m_nextShot = Time.time + spec.interval;
            m_aimUntil = Time.time + 1.5f;
            Ammo[(int)Current]--;
            ShotsFired++;
            if (m_player.Body != null)
                m_player.Body.PlayShoot();
            if (InCar) DriveByShots++;

            // turn to face the shot
            Vector3 flat = point - m_player.transform.position;
            flat.y = 0f;
            if (flat.sqrMagnitude > 0.01f)
                m_player.transform.rotation = Quaternion.LookRotation(flat);

            Vector3 muzzle = m_player.transform.position + Vector3.up * 1.42f + m_player.transform.forward * 0.6f;
            if (Pedestrians.Instance != null)
                Pedestrians.Instance.Alarm(m_player.transform.position, 45f);
            Sfx.PlayAt(Current == Kind.Shotgun ? "Weapons/Shotgun" : Current == Kind.Smg ? "Weapons/SMG" : "Weapons/Pistol", muzzle, 1f);
            Sfx.Duck(0.6f, 0.4f);
            Flash(muzzle, 2.5f, new Color(1f, 0.8f, 0.4f), 0.05f);

            Vector3 direction = (point - muzzle).normalized;
            float cone = SpreadNow;
            Bloom = Mathf.Min(BloomMax, Bloom + Kick[(int)Current]);
            Quaternion toAim = Quaternion.LookRotation(direction);
            for (int i = 0; i < spec.pellets; i++)
            {
                // a random point in the cone (uniform over its disc), not a square
                Vector2 r = Random.insideUnitCircle * cone;
                Vector3 d = toAim * (Quaternion.Euler(r.y, r.x, 0f) * Vector3.forward);
                if (spec.pellets == 1 && cone < 0.45f) d = direction;
                if (i == 0) LastDeviation = Vector3.Angle(d, direction);
                Vector3 end = muzzle + d * spec.range;
                bool solid = Physics.Raycast(muzzle, d, out RaycastHit hit, spec.range, ~0, QueryTriggerInteraction.Ignore);
                // people at the wheel (through the glass) and drivers on foot have no collider: test the ray against their bodies
                Occupant person = Occupant.RayHit(muzzle, d, solid ? hit.distance : spec.range, solid ? hit.collider : null, out float at);
                if (person == null && solid)
                {
                    TrafficCar tc = hit.collider.GetComponentInParent<TrafficCar>();
                    if (tc != null && tc.DriverBody != null)
                    {
                        float t = Occupant.RayToBody(muzzle, d, tc.DriverBody);
                        if (t >= 0f && t < hit.distance + 4f)
                        {
                            Car car = tc.Convert();
                            person = car != null ? car.NpcDriver : null;
                            at = t;
                        }
                    }
                }
                if (person != null)
                {
                    end = muzzle + d * at;
                    person.Hurt(spec.damage * 1.6f, false, PlayerState.Of(m_player), muzzle);
                    ShotsOnPeople++;
                }
                else if (solid)
                {
                    end = hit.point;
                    Strike(hit, spec.damage, PlayerState.Of(m_player));
                }
                if (i < 3)
                    Tracer(muzzle, end, new Color(1f, 0.9f, 0.5f));
            }

            if (Ammo[(int)Current] <= 0)
                Game.Instance.Hud.Toast(spec.name + " is empty");
            return true;
        }

        static void Strike(RaycastHit hit, float damage, PlayerState shooter)
        {
            Pedestrian person = hit.collider.GetComponent<Pedestrian>();
            if (person != null)
            {
                person.Damage(damage * 1.6f, true, shooter);
                return;
            }
            // the bullet lands: a smack on a car body, a whine off stone now and then
            bool onCar = hit.collider.GetComponentInParent<Car>() != null || hit.collider.GetComponentInParent<TrafficCar>() != null;
            if (onCar) Sfx.PlayAt("Weapons/Impact", hit.point, 0.7f);
            else if (Random.value < 0.3f) Sfx.PlayAt("Weapons/Ricochet", hit.point, 0.5f);

            Car car = hit.collider.GetComponentInParent<Car>();
            if (car == null)
            {
                TrafficCar traffic = hit.collider.GetComponentInParent<TrafficCar>();
                if (traffic != null)
                    car = traffic.Convert();
            }
            if (car == null)
                return;

            bool police = car.GetComponent<PoliceCar>() != null;
            car.Damage(damage);
            if (shooter != null)
            {
                if (police) shooter.AddHeat("Shot at the police", 2, 10f);
                else shooter.AddHeat("Shot a vehicle", 1, 10f);
            }
        }

        /// <summary>A brief streak of light along a bullet's path.</summary>
        public static void Tracer(Vector3 from, Vector3 to, Color color)
        {
            var go = new GameObject("Tracer");
            var line = go.AddComponent<LineRenderer>();
            line.positionCount = 2;
            line.SetPosition(0, from);
            line.SetPosition(1, to);
            line.startWidth = 0.035f;
            line.endWidth = 0.015f;
            line.sharedMaterial = Prims.Mat(color);
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Destroy(go, 0.06f);
        }

        /// <summary>A short flash of light: muzzle flashes and explosions.</summary>
        public static void Flash(Vector3 position, float range, Color color, float seconds)
        {
            var go = new GameObject("Flash");
            go.transform.position = position;
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = range * 4f;
            light.intensity = range;
            light.color = color;
            light.shadows = LightShadows.None;
            Destroy(go, seconds);
        }

        void OnGUI()
        {
            Game game = Game.Instance;
            if (game == null || m_player == null || game.Paused || Current == Kind.Unarmed)
                return;
            if (m_text == null)
                m_text = new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleRight };

            string text = Specs[(int)Current].name + "   " + Ammo[(int)Current];
            Rect r = new Rect(Screen.width - 420, 222, 400, 28);
            GUI.color = Color.black;
            GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), text, m_text);
            GUI.color = Color.white;
            GUI.Label(r, text, m_text);

            if (CanShoot)
            {
                // crosshair
                float cx = Screen.width * 0.5f, cy = Screen.height * 0.5f;
                GUI.color = new Color(1f, 1f, 1f, 0.85f);
                GUI.DrawTexture(new Rect(cx - 9, cy - 1, 6, 2), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(cx + 3, cy - 1, 6, 2), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(cx - 1, cy - 9, 2, 6), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(cx - 1, cy + 3, 2, 6), Texture2D.whiteTexture);
                GUI.color = Color.white;
            }
        }

        /// <summary>Aiming at a driver makes them floor it and try to get away.</summary>
        public int ScareAimedDrivers(Vector3 origin, Vector3 direction, float range = 45f)
        {
            int scared = 0;
            Game game = Game.Instance;
            if (game == null || game.Roads == null) return 0;
            direction = direction.sqrMagnitude > 0.01f ? direction.normalized : Vector3.forward;
            foreach (TrafficCar car in game.Roads.Cars)
            {
                if (car == null || car.Fleeing) continue;
                Vector3 to = car.transform.position + Vector3.up * 1.1f - origin;
                float d = to.magnitude;
                if (d < 1.5f || d > range) continue;
                float aim = Vector3.Dot(to.normalized, direction);
                if (aim < 0.88f) continue; // about 28 degrees
                car.Flee();
                scared++;
                DriversFled++;
            }
            return scared;
        }

        public int ScareAimedDrivers()
        {
            Camera cam = Camera.main;
            if (cam == null) return 0;
            return ScareAimedDrivers(cam.transform.position, cam.transform.forward);
        }
    }
}
