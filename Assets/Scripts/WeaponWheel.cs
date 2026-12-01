using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// A circular weapon wheel, GTA V old-gen style, drawn with our own shapes.
    /// Hold Tab (or R3 on a pad) to open; the highlighted weapon is picked on release.
    /// </summary>
    public class WeaponWheel : MonoBehaviour
    {
        public static WeaponWheel Instance { get; private set; }

        public bool Open { get; private set; }
        public int Highlight { get; private set; }
        public Weapons.Kind Selected { get; private set; }
        public int OpenCount { get; private set; }

        float m_held;
        GUIStyle m_title, m_small;
        Texture2D m_white;

        public static WeaponWheel Create(Transform parent)
        {
            var go = new GameObject("WeaponWheel");
            go.transform.SetParent(parent, false);
            return go.AddComponent<WeaponWheel>();
        }

        void Awake() { Instance = this; }

        /// <summary>Tests and cheats can force the wheel open or shut without holding a key.</summary>
        public void SetOpen(bool open, int highlight = -1)
        {
            if (open && !Open) OpenCount++;
            Open = open;
            if (highlight >= 0) Highlight = highlight;
            if (!open) m_held = 0f;
        }

        void Update()
        {
            Game game = Game.Instance;
            if (game == null || game.Player == null || game.Arms == null || game.Paused)
            {
                if (game != null && game.Paused) Open = false;
                return;
            }

            GameInput.Frame f = GameInput.Current;
            if (f.weaponWheelHeld)
            {
                m_held += Time.unscaledDeltaTime;
                if (!Open && m_held >= 0.18f)
                {
                    Open = true;
                    OpenCount++;
                    Highlight = SlotOf(game.Arms.Current);
                }
                if (Open)
                    SteerHighlight(f);
            }
            else
            {
                if (Open)
                {
                    Apply(game.Arms, Highlight);
                    Open = false;
                }
                m_held = 0f;
            }
        }

        void SteerHighlight(GameInput.Frame f)
        {
            Vector2 dir = f.look.sqrMagnitude > 0.04f ? f.look : f.move;
            if (dir.sqrMagnitude < 0.25f) return;
            float ang = Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg;
            if (ang < 0f) ang += 360f;
            Highlight = Mathf.Clamp(Mathf.RoundToInt(ang / (360f / 4f)) % 4, 0, 3);
        }

        public static int SlotOf(Weapons.Kind kind)
        {
            switch (kind)
            {
                case Weapons.Kind.Pistol: return 1;
                case Weapons.Kind.Smg: return 2;
                case Weapons.Kind.Shotgun: return 3;
                default: return 0;
            }
        }

        public static Weapons.Kind KindOf(int slot)
        {
            switch (Mathf.Clamp(slot, 0, 3))
            {
                case 1: return Weapons.Kind.Pistol;
                case 2: return Weapons.Kind.Smg;
                case 3: return Weapons.Kind.Shotgun;
                default: return Weapons.Kind.Unarmed;
            }
        }

        public void Apply(Weapons arms, int slot)
        {
            if (arms == null) return;
            Weapons.Kind kind = KindOf(slot);
            if (kind != Weapons.Kind.Unarmed && arms.Ammo[(int)kind] <= 0)
                kind = Weapons.Kind.Unarmed;
            arms.Select(kind);
            Selected = kind;
            Highlight = SlotOf(kind);
        }

        void OnGUI()
        {
            if (!Open || Event.current.type != EventType.Repaint) return;
            Game game = Game.Instance;
            if (game == null || game.Arms == null) return;
            Ensure();

            float w = Screen.width, h = Screen.height;
            Vector2 c = new Vector2(w * 0.5f, h * 0.48f);
            float radius = Mathf.Min(w, h) * 0.22f;
            GUI.color = new Color(0f, 0f, 0f, 0.45f);
            GUI.DrawTexture(new Rect(c.x - radius - 30, c.y - radius - 30, radius * 2 + 60, radius * 2 + 60), m_white);

            string[] names = { "Unarmed", "Pistol", "SMG", "Shotgun" };
            for (int i = 0; i < 4; i++)
            {
                float a = i * 90f * Mathf.Deg2Rad;
                Vector2 p = c + new Vector2(Mathf.Sin(a), -Mathf.Cos(a)) * radius;
                bool sel = i == Highlight;
                bool have = i == 0 || game.Arms.Ammo[i] > 0;
                GUI.color = sel ? new Color(1f, 0.82f, 0.2f, 0.95f) : new Color(0.12f, 0.14f, 0.12f, 0.9f);
                GUI.DrawTexture(new Rect(p.x - 58, p.y - 28, 116, 56), m_white);
                GUI.color = Color.white;
                string label = names[i];
                if (i > 0) label += have ? ("  " + game.Arms.Ammo[i]) : "  —";
                m_title.normal.textColor = have ? (sel ? Color.black : Color.white) : new Color(0.6f, 0.6f, 0.6f);
                GUI.Label(new Rect(p.x - 56, p.y - 22, 112, 44), label, m_title);
            }

            m_small.normal.textColor = Color.white;
            GUI.Label(new Rect(c.x - 140, c.y - 16, 280, 32), "Weapon", m_small);
            GUI.color = Color.white;
        }

        void Ensure()
        {
            if (m_white == null) m_white = Texture2D.whiteTexture;
            if (m_title == null)
                m_title = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            if (m_small == null)
                m_small = new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        }
    }
}
