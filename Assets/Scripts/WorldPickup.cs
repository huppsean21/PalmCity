using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// A health, armour, weapon or cash pickup that lies on the ground (it does not hover or spin in the air).
    /// </summary>
    public class WorldPickup : MonoBehaviour
    {
        public enum Kind { Health, Armour, Pistol, Smg, Shotgun, Cash }

        public static readonly System.Collections.Generic.List<WorldPickup> All = new System.Collections.Generic.List<WorldPickup>();

        public Kind kind;
        public int amount = 1;
        public bool OnGround { get; private set; }
        public float GroundClearance { get; private set; }

        bool m_taken;
        Transform m_body;

        public static int Taken { get; private set; }

        public static WorldPickup Spawn(Kind kind, Vector3 position, int amount = 0)
        {
            var go = new GameObject("Pickup " + kind);
            var p = go.AddComponent<WorldPickup>();
            p.kind = kind;
            p.amount = amount > 0 ? amount : DefaultAmount(kind);
            p.Build(position);
            return p;
        }

        public static int DefaultAmount(Kind kind)
        {
            switch (kind)
            {
                case Kind.Health: return 50;
                case Kind.Armour: return 50;
                case Kind.Pistol: return 30;
                case Kind.Smg: return 60;
                case Kind.Shotgun: return 16;
                default: return 200;
            }
        }

        /// <summary>A few packs around the start of town, all sitting on the pavement.</summary>
        public static void SeedCity()
        {
            Vector3 spawn = Game.Instance != null ? Game.Instance.City.PlayerSpawn : Vector3.zero;
            // well away from the start so a short walk in the smoke test cannot collect them
            Spawn(Kind.Health, spawn + new Vector3(32f, 0f, 18f));
            Spawn(Kind.Armour, spawn + new Vector3(-28f, 0f, 22f));
            Spawn(Kind.Pistol, spawn + new Vector3(36f, 0f, -16f));
            Spawn(Kind.Cash, spawn + new Vector3(-24f, 0f, 30f), 250);
        }

        void Build(Vector3 position)
        {
            Vector3 at = SnapToGround(position);
            transform.position = at;
            var body = GameObject.CreatePrimitive(PrimitiveType.Cube);
            body.name = "Mesh";
            body.transform.SetParent(transform, false);
            Object.Destroy(body.GetComponent<Collider>());
            // a low case, lying flat: health and armour are packs, guns are long and flat
            bool gun = kind == Kind.Pistol || kind == Kind.Smg || kind == Kind.Shotgun;
            body.transform.localScale = gun ? new Vector3(0.55f, 0.08f, 0.22f) : new Vector3(0.32f, 0.10f, 0.24f);
            body.transform.localPosition = new Vector3(0f, body.transform.localScale.y * 0.5f, 0f);
            var rend = body.GetComponent<Renderer>();
            rend.sharedMaterial = Prims.Mat(PackColor());
            m_body = body.transform;

            var trigger = gameObject.AddComponent<SphereCollider>();
            trigger.isTrigger = true;
            trigger.radius = 0.9f;

            Measure();
        }

        Color PackColor()
        {
            switch (kind)
            {
                case Kind.Health: return new Color(0.2f, 0.75f, 0.28f);
                case Kind.Armour: return new Color(0.25f, 0.5f, 0.95f);
                case Kind.Pistol: return new Color(0.25f, 0.25f, 0.25f);
                case Kind.Smg: return new Color(0.18f, 0.2f, 0.18f);
                case Kind.Shotgun: return new Color(0.35f, 0.22f, 0.12f);
                default: return new Color(0.2f, 0.55f, 0.25f);
            }
        }

        public static Vector3 SnapToGround(Vector3 position)
        {
            Vector3 origin = position + Vector3.up * 6f;
            if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 20f, ~0, QueryTriggerInteraction.Ignore))
                return hit.point;
            return new Vector3(position.x, 0f, position.z);
        }

        void Measure()
        {
            float bottom = transform.position.y;
            if (m_body != null)
            {
                var rend = m_body.GetComponent<Renderer>();
                if (rend != null) bottom = rend.bounds.min.y;
            }
            GroundClearance = bottom - SnapToGround(transform.position).y;
            OnGround = GroundClearance < 0.2f;
        }

        void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        void OnDisable() { All.Remove(this); }

        void Update()
        {
            // stay put: no hover, no spin. A very small idle is allowed for the camera, but the case stays on the dirt.
            if (m_body != null)
                m_body.localRotation = Quaternion.identity;
            Game game = Game.Instance;
            if (m_taken || game == null || game.Player == null || game.Paused) return;
            Vector3 at = game.Player.CurrentCar != null ? game.Player.CurrentCar.transform.position : game.Player.transform.position;
            if (Vector3.Distance(at, transform.position) < 1.2f)
                Collect(game);
        }

        public bool Collect(Game game)
        {
            if (m_taken || game == null || game.Player == null) return false;
            m_taken = true;
            Taken++;
            switch (kind)
            {
                case Kind.Health:
                    game.Player.health = Mathf.Min(game.Player.maxHealth, game.Player.health + amount);
                    break;
                case Kind.Armour:
                    game.Player.armour = Mathf.Min(game.Player.maxArmour, game.Player.armour + amount);
                    break;
                case Kind.Pistol:
                    game.Arms.Give(Weapons.Kind.Pistol, amount);
                    break;
                case Kind.Smg:
                    game.Arms.Give(Weapons.Kind.Smg, amount);
                    break;
                case Kind.Shotgun:
                    game.Arms.Give(Weapons.Kind.Shotgun, amount);
                    break;
                default:
                    game.Me.Earn(amount);
                    break;
            }
            Sfx.Play("UI/Pickup", 0.7f);
            Destroy(gameObject);
            return true;
        }
    }
}
