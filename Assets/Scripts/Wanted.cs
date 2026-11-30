using System.Collections.Generic;
using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// The wanted level: crimes add stars, stars bring police cars that chase the player,
    /// staying out of their sight loses the stars, and being boxed in gets you busted.
    /// </summary>
    public class Wanted : MonoBehaviour
    {
        public static Wanted Instance { get; private set; }

        public const int MaxStars = 5;
        public int Stars { get; private set; }
        public readonly List<PoliceCar> Cops = new List<PoliceCar>();
        public int TimesBusted { get; private set; }
        /// <summary>Tests switch this off so police only appear when the test asks for them.</summary>
        public bool spawning = true;

        readonly Dictionary<string, float> m_lastCrime = new Dictionary<string, float>();
        float m_unseen, m_bust, m_nextSpawn, m_playerSpeed;
        Vector3 m_lastPlayerPos;
        GUIStyle m_star;

        void Awake() { Instance = this; }

        /// <summary>Where the police are heading: the player, or the car the player is in.</summary>
        public Vector3 TargetPosition
        {
            get
            {
                PlayerController p = Game.Instance.Player;
                return p.CurrentCar != null ? p.CurrentCar.transform.position : p.transform.position;
            }
        }

        /// <summary>Reports a crime. The same kind of crime only counts once every few seconds.</summary>
        public bool Commit(string crime, int stars, float cooldown = 6f)
        {
            if (m_lastCrime.TryGetValue(crime, out float last) && Time.time - last < cooldown)
                return false;
            m_lastCrime[crime] = Time.time;

            int before = Stars;
            Stars = Mathf.Min(MaxStars, Stars + stars);
            m_unseen = 0f;
            if (Stars > before)
            {
                Sfx.Play(Sfx.Horn, 0.25f);
                Game.Instance.Hud.Toast(crime + ": wanted level " + Stars);
            }
            return true;
        }

        public void SetStars(int stars)
        {
            Stars = Mathf.Clamp(stars, 0, MaxStars);
            m_unseen = 0f;
        }

        /// <summary>Drops the wanted level to nothing. The police stop chasing and drift away.</summary>
        public void Clear(string message = null)
        {
            if (Stars > 0 && !string.IsNullOrEmpty(message))
                Game.Instance.Hud.Toast(message);
            Stars = 0;
            m_unseen = 0f;
            m_bust = 0f;
        }

        /// <summary>Removes every police car at once.</summary>
        public void DismissAll()
        {
            foreach (PoliceCar cop in Cops)
            {
                if (cop != null)
                    Destroy(cop.gameObject);
            }
            Cops.Clear();
        }

        void Busted()
        {
            Game game = Game.Instance;
            int fine = Mathf.Min(game.Money, 150 * Mathf.Max(1, Stars));
            game.AddMoney(-fine);
            TimesBusted++;
            Stars = 0;
            m_bust = 0f;
            DismissAll();
            game.Respawn("Busted! The police fined you $" + fine);
        }

        void Update()
        {
            Game game = Game.Instance;
            if (game == null || game.Player == null || game.Paused)
                return;

            Vector3 target = TargetPosition;
            float dt = Mathf.Max(0.0001f, Time.deltaTime);
            m_playerSpeed = Mathf.Lerp(m_playerSpeed, Vector3.Distance(target, m_lastPlayerPos) / dt, 0.2f);
            m_lastPlayerPos = target;

            Cops.RemoveAll(c => c == null || c.Car == null || c.Car.Wrecked);

            if (Stars <= 0)
            {
                // off duty: police cars are cleared away once the player is not close
                for (int i = Cops.Count - 1; i >= 0; i--)
                {
                    PoliceCar cop = Cops[i];
                    if (cop.Taken || Vector3.Distance(cop.transform.position, target) > 70f || cop.IdleFor > 25f)
                    {
                        if (!cop.Taken)
                            Destroy(cop.gameObject);
                        Cops.RemoveAt(i);
                    }
                }
                return;
            }

            // more stars, more cars
            int wanted = Mathf.Min(Stars, 4);
            if (spawning && Cops.Count < wanted && Time.time >= m_nextSpawn)
            {
                m_nextSpawn = Time.time + 2.5f;
                SpawnCop(target);
            }

            bool seen = false, close = false;
            foreach (PoliceCar cop in Cops)
            {
                if (cop.Taken)
                    continue;
                float d = Vector3.Distance(cop.transform.position, target);
                if (d < 55f) seen = true;
                if (d < 6f) close = true;
            }

            // out of sight for long enough: one star fades at a time
            m_unseen = seen ? 0f : m_unseen + Time.deltaTime;
            if (m_unseen > 10f + 4f * Stars)
            {
                m_unseen = 0f;
                Stars--;
                if (Stars == 0)
                    game.Hud.Toast("You lost the police");
            }

            // a police car right beside a player who has stopped: busted
            m_bust = close && m_playerSpeed < 2.5f ? m_bust + Time.deltaTime : 0f;
            if (m_bust > 1.6f)
                Busted();
        }

        void SpawnCop(Vector3 target)
        {
            for (int attempt = 0; attempt < 16; attempt++)
            {
                int i = Random.Range(0, CityBuilder.Blocks + 1), j = Random.Range(0, CityBuilder.Blocks + 1);
                Vector3 node = Traffic.Node(i, j);
                float d = Vector3.Distance(node, target);
                if (d < 75f || d > 190f)
                    continue;
                if (Physics.CheckBox(node + Vector3.up * 1.3f, new Vector3(2.5f, 0.8f, 2.5f)))
                    continue;

                Vector3 toward = target - node;
                toward.y = 0f;
                Cops.Add(PoliceCar.Create(node, Quaternion.LookRotation(Mathf.Abs(toward.x) > Mathf.Abs(toward.z)
                    ? new Vector3(Mathf.Sign(toward.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(toward.z)))));
                return;
            }
        }

        void OnGUI()
        {
            if (Stars <= 0 || Game.Instance == null)
                return;
            if (m_star == null)
                m_star = new GUIStyle(GUI.skin.label) { fontSize = 30, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };

            bool fading = m_unseen > 3f && Mathf.Repeat(Time.unscaledTime * 3f, 1f) < 0.5f;
            float w = Screen.width;
            for (int i = 0; i < MaxStars; i++)
            {
                Rect r = new Rect(w - 196 + i * 35, 184, 34, 34);
                GUI.color = Color.black;
                GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), "★", m_star);
                GUI.color = i < Stars ? (fading ? new Color(1f, 0.95f, 0.7f) : new Color(1f, 0.8f, 0.1f)) : new Color(0.3f, 0.3f, 0.3f, 0.8f);
                GUI.Label(r, "★", m_star);
            }
            GUI.color = Color.white;
        }
    }

    /// <summary>A police car that drives itself after the player along the road grid.</summary>
    public class PoliceCar : MonoBehaviour
    {
        static readonly string[] Models = { "PoliceSedan", "PoliceSUV", "PoliceMuscle", "PoliceSports" };

        public Car Car { get; private set; }
        /// <summary>True once the player has driven off in it.</summary>
        public bool Taken { get; private set; }
        public float IdleFor { get; private set; }
        public float Driven { get; private set; }

        int m_ni = -1, m_nj;
        float m_stuck, m_reverseUntil, m_nextShot;
        Light m_lamp;

        public static PoliceCar Create(Vector3 position, Quaternion rotation)
        {
            CarModel.ForceModel = Models[Random.Range(0, Models.Length)];
            Car car = Car.Spawn(CarType.Sports, position, rotation, 2);
            CarModel.ForceModel = null;
            car.name = "Police Car";
            car.ai = true;
            car.maxSpeed = 38f;
            car.acceleration = 17f;

            var cop = car.gameObject.AddComponent<PoliceCar>();
            cop.Car = car;

            var lampObject = new GameObject("Siren Light");
            lampObject.transform.SetParent(car.transform, false);
            lampObject.transform.localPosition = new Vector3(0f, 2.1f, 0f);
            cop.m_lamp = lampObject.AddComponent<Light>();
            cop.m_lamp.type = LightType.Point;
            cop.m_lamp.range = 16f;
            cop.m_lamp.intensity = 3f;
            cop.m_lamp.shadows = LightShadows.None;
            return cop;
        }

        static int NodeIndex(float coordinate)
        {
            float step = CityBuilder.BlockSize + CityBuilder.RoadWidth;
            return Mathf.Clamp(Mathf.RoundToInt((coordinate - CityBuilder.RoadCentre(0)) / step), 0, CityBuilder.Blocks);
        }

        void FixedUpdate()
        {
            Wanted wanted = Wanted.Instance;
            if (Car == null || wanted == null)
                return;
            if (Car.Wrecked)
            {
                m_lamp.enabled = false;
                return;
            }

            if (Car.Driver != null)
            {
                // the player stole a police car
                if (!Taken)
                {
                    Taken = true;
                    Car.ai = false;
                    wanted.Commit("Stole a police car", 2);
                }
                m_lamp.enabled = false;
                return;
            }
            if (Taken)
                return;

            bool chasing = wanted.Stars > 0;
            m_lamp.enabled = chasing;
            if (chasing)
                m_lamp.color = Mathf.Repeat(Time.time * 3f, 1f) < 0.5f ? new Color(1f, 0.1f, 0.1f) : new Color(0.15f, 0.3f, 1f);

            if (!chasing)
            {
                IdleFor += Time.fixedDeltaTime;
                Car.aiMove = Vector2.zero;
                Car.aiHandbrake = true;
                return;
            }
            IdleFor = 0f;

            Vector3 pos = transform.position, target = wanted.TargetPosition;
            float distance = Vector3.Distance(pos, target);
            Driven += Mathf.Abs(Car.Speed) * Time.fixedDeltaTime;

            // straight at the player when there is a clear run, otherwise junction by junction
            Vector3 destination = target;
            bool direct = distance < 55f;
            if (direct && Physics.Linecast(pos + Vector3.up * 1.2f, target + Vector3.up * 1.2f, out RaycastHit hit, ~0, QueryTriggerInteraction.Ignore)
                && hit.rigidbody == null && !(hit.collider is CharacterController))
                direct = false;

            if (!direct)
            {
                int pi = NodeIndex(target.x), pj = NodeIndex(target.z);
                if (m_ni < 0) { m_ni = NodeIndex(pos.x); m_nj = NodeIndex(pos.z); }
                if (Vector3.Distance(pos, Traffic.Node(m_ni, m_nj)) < 10f && (m_ni != pi || m_nj != pj))
                {
                    int di = pi - m_ni, dj = pj - m_nj;
                    if (Mathf.Abs(di) >= Mathf.Abs(dj)) m_ni += (int)Mathf.Sign(di); else m_nj += (int)Mathf.Sign(dj);
                }
                destination = Traffic.Node(m_ni, m_nj);
            }
            else
            {
                m_ni = -1;
            }

            // two stars and up: officers open fire when they have a clear shot
            if (direct && wanted.Stars >= 2 && distance < 38f && Time.time >= m_nextShot)
            {
                m_nextShot = Time.time + Random.Range(0.7f, 1.3f);
                Game game = Game.Instance;
                PlayerController player = game.Player;
                Vector3 from = pos + Vector3.up * 1.3f;
                bool hits = Random.value < 0.5f;
                Vector3 to = target + Vector3.up * 1.1f + (hits ? Vector3.zero : Random.insideUnitSphere * 1.5f);
                if (Sfx.Ready)
                    Sfx.PlayAt(Sfx.Shot, pos, 0.7f);
                Weapons.Tracer(from, to, new Color(1f, 0.85f, 0.6f));
                if (hits)
                {
                    if (player.CurrentCar != null) player.CurrentCar.Damage(30f);
                    else player.health -= 7f;
                }
            }

            Vector3 local = transform.InverseTransformPoint(new Vector3(destination.x, pos.y, destination.z));
            float angle = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
            float steer = Mathf.Clamp(angle / 35f, -1f, 1f);
            float throttle = Mathf.Abs(angle) > 60f ? 0.55f : 1f;
            bool handbrake = false;

            if (direct && distance < 9f)
            {
                // pull up beside the suspect
                throttle = distance < 5.5f ? 0f : 0.3f;
                handbrake = distance < 5.5f;
            }
            else if (Mathf.Abs(Car.Speed) < 1f)
            {
                m_stuck += Time.fixedDeltaTime;
                if (m_stuck > 1.2f) { m_stuck = 0f; m_reverseUntil = Time.time + 1.4f; }
            }
            else
            {
                m_stuck = 0f;
            }

            if (Time.time < m_reverseUntil)
            {
                steer = -steer;
                throttle = -1f;
                handbrake = false;
            }

            Car.aiMove = new Vector2(steer, throttle);
            Car.aiHandbrake = handbrake;
        }

        void OnCollisionEnter(Collision collision)
        {
            // ramming a police car makes things worse
            Car other = collision.rigidbody != null ? collision.rigidbody.GetComponent<Car>() : null;
            if (!Taken && other != null && other.Driver != null && collision.relativeVelocity.magnitude > 9f && Wanted.Instance != null)
                Wanted.Instance.Commit("Rammed the police", 1, 8f);
        }
    }
}
