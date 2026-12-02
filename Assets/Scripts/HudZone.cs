using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// The district name that fades in at the bottom right when the player walks or drives into a new part of town
    /// (like the area names in 90s open-world games): quick fade in, a hold, a slow fade out, and it only
    /// comes back for a different district that has been entered for a moment, not for a step over a border.
    /// A plain class so a test can drive it with made-up times.
    /// </summary>
    public class ZoneTitle
    {
        public const float FadeIn = 0.4f, Hold = 3f, FadeOut = 1f, Debounce = 0.75f;
        public static float Duration => FadeIn + Hold + FadeOut;

        District m_current, m_pending;
        bool m_seen, m_hasPending;
        float m_pendingSince, m_shownAt = -1000f;

        public string Text { get; private set; }
        /// <summary>How many times a title has been started (tests).</summary>
        public int Shows { get; private set; }
        public District Current => m_current;

        /// <summary>The upper-case name drawn for a district.</summary>
        public static string NameOf(District d)
        {
            switch (d)
            {
                case District.Downtown: return "DOWNTOWN";
                case District.Strip: return "BEACH STRIP";
                case District.Suburbs: return "THE SUBURBS";
                case District.Hood: return "THE HOOD";
                case District.Docks: return "THE DOCKS";
                case District.Airport: return "AIRPORT";
                default: return "COUNTRYSIDE";
            }
        }

        /// <summary>Call every frame with the district the player is in and a clock.</summary>
        public void Tick(District d, float now)
        {
            if (!m_seen)
            {
                m_seen = true;
                m_current = d;
                Show(d, now);
                return;
            }
            if (d == m_current)
            {
                m_hasPending = false;
                return;
            }
            if (!m_hasPending || m_pending != d)
            {
                m_pending = d;
                m_pendingSince = now;
                m_hasPending = true;
                return;
            }
            if (now - m_pendingSince >= Debounce)
            {
                m_current = d;
                m_hasPending = false;
                Show(d, now);
            }
        }

        void Show(District d, float now)
        {
            Text = NameOf(d);
            m_shownAt = now;
            Shows++;
        }

        /// <summary>0 to 1: how solid the title is at a time.</summary>
        public float Alpha(float now)
        {
            if (Text == null) return 0f;
            float t = now - m_shownAt;
            if (t < 0f) return 0f;
            if (t < FadeIn) return t / FadeIn;
            if (t < FadeIn + Hold) return 1f;
            if (t < Duration) return 1f - (t - FadeIn - Hold) / FadeOut;
            return 0f;
        }

        public void Reset()
        {
            m_seen = false;
            m_hasPending = false;
            Text = null;
            Shows = 0;
            m_shownAt = -1000f;
        }
    }

    public partial class Hud
    {
        /// <summary>The old HUD had no district title (a test turns the new one off to prove it).</summary>
        public static bool LegacyNoZoneForTest;

        public readonly ZoneTitle Zone = new ZoneTitle();

        /// <summary>The district title showing now, or null.</summary>
        public string ActiveZone => !LegacyNoZoneForTest && Zone.Alpha(Time.unscaledTime) > 0f ? Zone.Text : null;
        public float ZoneAlpha => LegacyNoZoneForTest ? 0f : Zone.Alpha(Time.unscaledTime);

        void LateUpdate()
        {
            Game game = Game.Instance;
            if (game == null || game.Player == null || LegacyNoZoneForTest)
                return;
            Zone.Tick(WorldMap.DistrictAt(game.Player.transform.position), Time.unscaledTime);
        }

        // ---------- the weapon and ammo readout ----------

        public const int LowAmmo = 10;

        /// <summary>What the readout says: the weapon, its rounds (null for fists), and whether to warn that it is nearly empty.</summary>
        public static void WeaponLines(Weapons arms, out string name, out string ammo, out bool low)
        {
            name = "FISTS"; ammo = null; low = false;
            if (arms == null || arms.Current == Weapons.Kind.Unarmed)
                return;
            name = Weapons.Specs[(int)arms.Current].name.ToUpperInvariant();
            int rounds = arms.Ammo[(int)arms.Current];
            ammo = rounds.ToString();
            low = rounds <= LowAmmo;
        }

        GUIStyle m_zoneStyle, m_weaponName, m_weaponAmmo;

        void EnsureGap9Styles()
        {
            if (m_zoneStyle != null)
                return;
            m_zoneStyle = new GUIStyle(GUI.skin.label) { fontSize = 46, fontStyle = FontStyle.BoldAndItalic, alignment = TextAnchor.MiddleRight };
            m_weaponName = new GUIStyle(GUI.skin.label) { fontSize = HudCapture.WeaponNamePx, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleRight };
            m_weaponAmmo = new GUIStyle(GUI.skin.label) { fontSize = HudCapture.WeaponAmmoPx, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleRight };
        }

        void Outlined(Rect rect, string text, GUIStyle style, Color color)
        {
            style.normal.textColor = new Color(0f, 0f, 0f, 0.9f * color.a);
            for (int dx = -1; dx <= 2; dx += 3)
                for (int dy = -1; dy <= 2; dy += 3)
                    GUI.Label(new Rect(rect.x + dx, rect.y + dy, rect.width, rect.height), text, style);
            style.normal.textColor = color;
            GUI.Label(rect, text, style);
        }

        void DrawZoneAndWeapon(Game game, Layout L)
        {
            if (game.Paused)
                return;
            EnsureGap9Styles();
            float a = ZoneAlpha;
            if (a > 0f && Zone.Text != null)
                Outlined(L.zone, Zone.Text, m_zoneStyle, HudCapture.ZoneColor(a));

            WeaponLines(game.Arms, out string wname, out string ammo, out bool low);
            Shadowed(new Rect(L.weapon.x, L.weapon.y, L.weapon.width, L.weapon.height * 0.45f), wname, m_weaponName, new Color(1f, 0.95f, 0.8f));
            if (ammo != null)
                Shadowed(new Rect(L.weapon.x, L.weapon.y + L.weapon.height * 0.45f, L.weapon.width, L.weapon.height * 0.55f), ammo, m_weaponAmmo,
                    low ? new Color(1f, 0.3f, 0.25f) : Color.white);
        }
    }
}
