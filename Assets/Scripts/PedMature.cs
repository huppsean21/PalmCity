using System.Collections.Generic;
using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// GTA / Saints Row style adult nudity: a "Mature nudity" option (on by default), clothing
    /// layers that can be removed, and cosmetic body sliders. Non-sexual: no sex acts, no arousal,
    /// no explicit focus, and fade-to-black still covers intimacy. Every person is an adult.
    /// The player can strip anywhere from the pause menu; police may add one indecent-exposure
    /// star outside nudity-allowed areas (the beach, for now).
    /// </summary>
    public enum ClothesLayer { Street, Swim, Underwear, Topless, Nude }

    public static class PedMature
    {
        const string PrefKey = "PalmCity.MatureNudity";

        public static bool Enabled
        {
            get
            {
                if (!s_prefLoaded)
                {
                    s_enabled = !PlayerPrefs.HasKey(PrefKey) || PlayerPrefs.GetInt(PrefKey, 1) != 0;
                    s_prefLoaded = true;
                }
                return s_enabled;
            }
        }

        static bool s_enabled = true, s_prefLoaded;

        public static void SetEnabled(bool on)
        {
            s_enabled = on;
            s_prefLoaded = true;
            PlayerPrefs.SetInt(PrefKey, on ? 1 : 0);
            PlayerPrefs.Save();
            if (!on)
            {
                Lifestyle life = Game.Instance != null ? Game.Instance.Life : null;
                if (life != null) life.SetClothes(ClothesLayer.Street);
                ClampCrowd();
            }
            else if (Game.Instance != null && Game.Instance.Life != null)
                Game.Instance.Life.ApplyClothes();
        }

        public static bool AllowedZone(Vector3 pos)
        {
            return PedLife.DistrictOf(pos) == PedDistrict.Beach;
        }

        /// <summary>The player is showing skin the setting allows, in a way bystanders would notice.</summary>
        public static bool PlayerShowing
        {
            get
            {
                if (!Enabled) return false;
                Lifestyle life = Game.Instance != null ? Game.Instance.Life : null;
                if (life == null) return false;
                return life.Clothes == ClothesLayer.Topless || life.Clothes == ClothesLayer.Nude;
            }
        }

        public static bool PlayerIndecent
        {
            get
            {
                if (!PlayerShowing || Game.Instance == null || Game.Instance.Player == null) return false;
                return !AllowedZone(Game.Instance.Player.transform.position);
            }
        }

        public static int LastExposure, LastLaugh, LastPoint, LastFilm, LastGasp;

        /// <summary>One wanted star for walking around undressed off the beach. Does not stack on its own.</summary>
        public static void TickExposure()
        {
            if (!PlayerIndecent) return;
            PlayerState me = Game.Instance != null ? Game.Instance.Me : null;
            if (me == null) return;
            if (me.AddHeat("Indecent exposure", 1, 45f))
                LastExposure++;
        }

        public static void ReactToPlayer(Pedestrian p, PedLife life)
        {
            if (p == null || p.Dead || !PlayerShowing) return;
            if (!Enabled) return;
            float roll = Random.value;
            if (roll < 0.28f)
            {
                p.Say("Voice/Laugh");
                LastLaugh++;
                PedLife.LastReaction = "laugh";
            }
            else if (roll < 0.52f)
            {
                PedLife.TriggerPoint(p, Game.Instance.Player.transform);
                LastPoint++;
            }
            else if (roll < 0.72f)
            {
                p.Say("Voice/Hey");
                LastGasp++;
                PedLife.LastReaction = "gasp";
            }
            else
            {
                // film it on a phone, San Andreas rubbernecking
                if (!life.HasPhone)
                {
                    // a small phone in the hand is enough; street props already know how
                }
                life.IdleKind = "phone";
                p.Hold(Random.Range(2f, 5f));
                if (Game.Instance != null && Game.Instance.Player != null)
                {
                    Vector3 dir = Game.Instance.Player.transform.position - p.transform.position;
                    dir.y = 0f;
                    if (dir.sqrMagnitude > 0.01f)
                        p.transform.rotation = Quaternion.LookRotation(dir.normalized);
                }
                p.Say("Voice/Chatter");
                LastFilm++;
                PedLife.LastReaction = "film";
            }
        }

        public static ClothesLayer PickNpcClothes(PedLife life, bool female)
        {
            if (!Enabled || life == null || !life.IsAdult) return ClothesLayer.Street;
            if (life.Look == PedLook.Beach || life.District == PedDistrict.Beach)
            {
                float r = Random.value;
                if (female && r < 0.28f) return ClothesLayer.Topless;
                if (r < 0.12f) return ClothesLayer.Nude;
                if (r < 0.55f) return ClothesLayer.Swim;
                return ClothesLayer.Street;
            }
            // a rare streaker in town
            if ((life.District == PedDistrict.Downtown || life.District == PedDistrict.Midtown)
                && life.Look == PedLook.Jogger && Random.value < 0.04f)
                return ClothesLayer.Nude;
            return ClothesLayer.Street;
        }

        public static void ClampCrowd()
        {
            Pedestrians crowd = Pedestrians.Instance;
            if (crowd == null) return;
            foreach (Pedestrian p in crowd.All)
            {
                if (p == null) continue;
                PedLife life = p.GetComponent<PedLife>();
                if (life != null && life.Clothes != ClothesLayer.Street)
                {
                    life.Clothes = ClothesLayer.Street;
                    PedLife.RefreshLook(p);
                }
            }
        }

        public static ClothesLayer Cycle(ClothesLayer layer)
        {
            switch (layer)
            {
                case ClothesLayer.Street: return ClothesLayer.Underwear;
                case ClothesLayer.Swim: return ClothesLayer.Underwear;
                case ClothesLayer.Underwear: return ClothesLayer.Topless;
                case ClothesLayer.Topless: return ClothesLayer.Nude;
                default: return ClothesLayer.Street;
            }
        }

        public static string Label(ClothesLayer layer)
        {
            switch (layer)
            {
                case ClothesLayer.Swim: return "swimwear";
                case ClothesLayer.Underwear: return "underwear";
                case ClothesLayer.Topless: return "topless";
                case ClothesLayer.Nude: return "nude";
                default: return "street clothes";
            }
        }

        /// <summary>Original, non-sexual comedy lines people shout when the player is undressed. Scanned for slurs.</summary>
        public static readonly string[] WrittenLines =
        {
            "Put some clothes on!",
            "Oh my God, I did not need to see that!",
            "Is this a bit?",
            "Someone's getting a ticket.",
            "I'm not looking. I'm not looking.",
            "That is... a choice.",
            "Get a load of this!",
            "I'm filming this.",
            "Whoa, keep walking, pal!",
            "That's hardly fair.",
            "Lady, a towel. Please.",
            "Sir, a towel. Please.",
            "My eyes!",
            "Do you need a coat? I have a coat.",
            "The cops are going to love this.",
        };

        static Transform s_comedy;
        static Color s_shirt, s_jeans, s_shoe;
        static bool s_stored;

        /// <summary>Applies or hides clothing layers and cosmetic body sliders on the player. No-op when Mature nudity is off (street clothes, no comedy mesh).</summary>
        public static void ApplyPlayerVisuals(Lifestyle life)
        {
            if (life == null) return;
            Game g = Game.Instance;
            CharacterAnimator body = g != null && g.Player != null ? g.Player.Body : null;
            if (body == null) return;
            if (!s_stored)
            {
                s_shirt = body.ColorOf("shirt");
                s_jeans = body.ColorOf("jeans");
                s_shoe = body.ColorOf("shoe");
                if (s_shirt.a < 0.1f) s_shirt = new Color(0.93f, 0.93f, 0.91f);
                if (s_jeans.a < 0.1f) s_jeans = new Color(0.19f, 0.27f, 0.45f);
                s_stored = true;
            }
            Color skin = body.ColorOf("skin");
            if (skin.a < 0.1f) skin = Lifestyle.SkinTones[life.SkinTone % Lifestyle.SkinTones.Length].color;
            ClothesLayer layer = Enabled ? life.Clothes : ClothesLayer.Street;
            if (!Enabled) layer = ClothesLayer.Street;

            bool bareTop = layer == ClothesLayer.Topless || layer == ClothesLayer.Nude;
            bool bareLegs = layer == ClothesLayer.Nude;
            bool undies = layer == ClothesLayer.Underwear;
            body.SetColor("shirt", bareTop || undies ? (undies ? new Color(0.82f, 0.82f, 0.84f) : skin) : s_shirt);
            body.SetColor("jeans", bareLegs ? skin : (undies || layer == ClothesLayer.Topless ? new Color(0.12f, 0.12f, 0.14f) : (layer == ClothesLayer.Swim ? new Color(0.10f, 0.28f, 0.45f) : s_jeans)));
            if (bareLegs) body.SetColor("shoe", skin); else body.SetColor("shoe", s_shoe);

            // cosmetic comedy mesh: stylized, not detailed, only when nude and the setting is on
            bool show = Enabled && layer == ClothesLayer.Nude && !life.Female;
            if (show)
            {
                if (s_comedy == null)
                {
                    var go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                    go.name = "BodyComedy";
                    Object.Destroy(go.GetComponent<Collider>());
                    s_comedy = go.transform;
                    var r = go.GetComponent<Renderer>();
                    if (r != null) r.sharedMaterial = Prims.Mat(skin);
                }
                Transform hips = body.Hips != null ? body.Hips : body.transform;
                s_comedy.SetParent(hips, false);
                float s = Mathf.Lerp(0.08f, 0.55f, life.Package);
                s_comedy.localPosition = new Vector3(0f, -0.08f, 0.12f);
                s_comedy.localRotation = Quaternion.identity;
                s_comedy.localScale = new Vector3(s, s * (0.6f + 0.8f * life.Package), s);
                s_comedy.gameObject.SetActive(true);
                var rend = s_comedy.GetComponent<Renderer>();
                if (rend != null) rend.sharedMaterial = Prims.Mat(skin);
            }
            else if (s_comedy != null)
                s_comedy.gameObject.SetActive(false);

            // female chest scale is a mild bone/torso stretch, only with the setting on
            if (body.gameObject != null)
            {
                Transform chest = Pedestrians.FindBone(body.transform, "Chest") ?? Pedestrians.FindBone(body.transform, "Torso");
                if (chest != null)
                {
                    float c = (!Enabled || !life.Female) ? 1f : Mathf.Lerp(0.85f, 1.45f, life.ChestSize);
                    chest.localScale = new Vector3(c, 1f, Mathf.Lerp(c, c * (0.9f + 0.3f * life.ChestShape), life.Female && Enabled ? 1f : 0f));
                    if (!Enabled || !life.Female) chest.localScale = Vector3.one;
                }
            }
        }

    }
}
