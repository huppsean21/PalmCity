using System;
using UnityEngine;

namespace PalmCity
{
    public enum PlayerStanding { Friendly, Neutral, Wary, Hostile }

    /// <summary>
    /// How people treat the player in each district, based on the player's chosen appearance
    /// (ethnicity and skin tone), blended with respect, wanted level and sex appeal.
    /// Tunable in one ScriptableObject (Resources/People/PedAttitude). Prejudice shows up as
    /// attitude and behaviour, not as out-group slurs.
    /// </summary>
    [CreateAssetMenu(menuName = "PalmCity/Ped Attitude", fileName = "PedAttitude")]
    public class PedAttitude : ScriptableObject
    {
        public float appealWeight = 0.25f;
        public float wantedWeight = 0.22f;
        public float respectWeight = 0.20f;

        [Serializable]
        public class Row
        {
            public PedDistrict district;
            public PedHeritage[] inGroup;
            public PedHeritage[] majority;          // districts where in-group vernacular may play
            public float inWarmth = 0.55f;
            public float outSuspicion = 0.45f;
            public float outPriceMarkup = 1.20f;
            public float stare, follow, rude, callCops, fight, greet, help;
        }

        public Row[] districts;

        static PedAttitude s_loaded;
        static PedHeritage? s_testHeritage;

        public static PedAttitude Current
        {
            get
            {
                if (s_loaded == null)
                {
                    s_loaded = Resources.Load<PedAttitude>("People/PedAttitude");
                    if (s_loaded == null)
                    {
                        s_loaded = CreateInstance<PedAttitude>();
                        s_loaded.districts = DefaultRows();
                    }
                }
                return s_loaded;
            }
        }

        /// <summary>Tests may override the player's heritage without changing their saved look.</summary>
        public static void SetTestHeritage(PedHeritage? heritage) { s_testHeritage = heritage; }

        public static PedHeritage PlayerHeritage()
        {
            if (s_testHeritage.HasValue) return s_testHeritage.Value;
            Lifestyle life = Game.Instance != null ? Game.Instance.Life : null;
            return life != null ? life.Heritage : PedHeritage.Mixed;
        }

        public static float PlayerRespect()
        {
            Lifestyle life = Game.Instance != null ? Game.Instance.Life : null;
            return life != null ? life.Respect : 50f;
        }

        public static PedDistrict PlayerDistrict()
        {
            Game g = Game.Instance;
            if (g == null || g.Player == null) return PedDistrict.Downtown;
            return PedLife.DistrictOf(g.Player.transform.position);
        }

        public Row For(PedDistrict d)
        {
            if (districts != null)
                foreach (Row r in districts)
                    if (r != null && r.district == d) return r;
            foreach (Row r in DefaultRows())
                if (r.district == d) return r;
            return DefaultRows()[0];
        }

        public bool IsInGroup(PedDistrict d, PedHeritage h)
        {
            Row r = For(d);
            if (r.inGroup == null || r.inGroup.Length == 0) return true;
            foreach (PedHeritage x in r.inGroup)
                if (x == h || h == PedHeritage.Mixed) return true;
            return false;
        }

        /// <summary>Black-majority hood (and any row that lists Black under majority): in-group vernacular may play here.</summary>
        public bool IsMajority(PedDistrict d, PedHeritage h)
        {
            Row r = For(d);
            if (r.majority == null) return d == PedDistrict.Hood && h == PedHeritage.Black;
            foreach (PedHeritage x in r.majority)
                if (x == h) return true;
            return false;
        }

        public static PlayerStanding Standing(PedDistrict d, PedHeritage player, float appeal, int stars, float respect)
        {
            PedAttitude cfg = Current;
            Row r = cfg.For(d);
            bool inside = cfg.IsInGroup(d, player);
            float score = inside ? r.inWarmth : -r.outSuspicion;
            score += cfg.appealWeight * Mathf.Clamp((appeal - 50f) / 50f, -1f, 1f);
            score += cfg.respectWeight * Mathf.Clamp((respect - 50f) / 50f, -1f, 1f);
            score -= cfg.wantedWeight * Mathf.Clamp01(stars / 5f);
            if (score >= 0.25f) return PlayerStanding.Friendly;
            if (score >= 0.0f) return PlayerStanding.Neutral;
            if (score >= -0.35f) return PlayerStanding.Wary;
            return PlayerStanding.Hostile;
        }

        public static PlayerStanding StandingForNpc(Pedestrian npc)
        {
            if (npc == null) return PlayerStanding.Neutral;
            PedLife life = npc.GetComponent<PedLife>();
            PedDistrict d = life != null ? life.District : PlayerDistrict();
            Game g = Game.Instance;
            float appeal = g != null && g.Life != null ? g.Life.Appeal : 50f;
            int stars = g != null && g.Me != null ? g.Me.Stars : 0;
            PlayerStanding s = Standing(d, PlayerHeritage(), appeal, stars, PlayerRespect());
            // a prejudiced or thug NPC is harder on out-group players
            if (life != null && !Current.IsInGroup(d, PlayerHeritage())
                && (life.Temper == PedTemper.Prejudiced || life.Temper == PedTemper.Thug || life.Gang)
                && s != PlayerStanding.Hostile)
                s = s == PlayerStanding.Wary ? PlayerStanding.Hostile : PlayerStanding.Wary;
            return s;
        }

        public static float PriceMultiplier()
        {
            PedDistrict d = PlayerDistrict();
            PedHeritage h = PlayerHeritage();
            Row r = Current.For(d);
            if (Current.IsInGroup(d, h)) return 1f;
            Game g = Game.Instance;
            int stars = g != null && g.Me != null ? g.Me.Stars : 0;
            float m = r.outPriceMarkup;
            if (stars >= 2) m += 0.08f * stars;
            return Mathf.Clamp(m, 1f, 1.6f);
        }

        public static int ShopPrice(int basePrice)
        {
            return Mathf.Max(1, Mathf.RoundToInt(basePrice * PriceMultiplier()));
        }

        public static Row[] DefaultRows()
        {
            return new[]
            {
                R(PedDistrict.Hood, new[] { PedHeritage.Black, PedHeritage.Latino, PedHeritage.Mixed },
                    new[] { PedHeritage.Black }, 0.70f, 0.55f, 1.25f, 0.50f, 0.45f, 0.40f, 0.10f, 0.28f, 0.45f, 0.35f),
                R(PedDistrict.Docks, new[] { PedHeritage.Black, PedHeritage.Latino, PedHeritage.White, PedHeritage.Mixed },
                    new PedHeritage[0], 0.50f, 0.40f, 1.18f, 0.30f, 0.22f, 0.30f, 0.12f, 0.20f, 0.25f, 0.20f),
                R(PedDistrict.Downtown, new[] { PedHeritage.Black, PedHeritage.Latino, PedHeritage.White, PedHeritage.EastAsian, PedHeritage.SouthAsian, PedHeritage.MiddleEastern, PedHeritage.Mixed },
                    new PedHeritage[0], 0.40f, 0.18f, 1.08f, 0.15f, 0.10f, 0.16f, 0.20f, 0.05f, 0.20f, 0.15f),
                R(PedDistrict.Midtown, new[] { PedHeritage.Black, PedHeritage.Latino, PedHeritage.White, PedHeritage.EastAsian, PedHeritage.SouthAsian, PedHeritage.MiddleEastern, PedHeritage.Mixed },
                    new PedHeritage[0], 0.42f, 0.22f, 1.10f, 0.18f, 0.12f, 0.18f, 0.18f, 0.08f, 0.22f, 0.18f),
                R(PedDistrict.Beach, new[] { PedHeritage.Black, PedHeritage.Latino, PedHeritage.White, PedHeritage.EastAsian, PedHeritage.Mixed },
                    new PedHeritage[0], 0.48f, 0.15f, 1.06f, 0.10f, 0.08f, 0.12f, 0.10f, 0.04f, 0.30f, 0.20f),
                R(PedDistrict.Suburbs, new[] { PedHeritage.White, PedHeritage.EastAsian, PedHeritage.Mixed },
                    new PedHeritage[0], 0.50f, 0.50f, 1.28f, 0.35f, 0.28f, 0.30f, 0.42f, 0.04f, 0.22f, 0.18f),
            };
        }

        static Row R(PedDistrict d, PedHeritage[] inn, PedHeritage[] maj,
            float warm, float sus, float price, float stare, float follow, float rude, float cops, float fight, float greet, float help)
        {
            return new Row
            {
                district = d, inGroup = inn, majority = maj, inWarmth = warm, outSuspicion = sus, outPriceMarkup = price,
                stare = stare, follow = follow, rude = rude, callCops = cops, fight = fight, greet = greet, help = help
            };
        }
    }
}
