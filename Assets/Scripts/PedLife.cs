using System.Collections.Generic;
using UnityEngine;

namespace PalmCity
{
    public enum PedDistrict { Downtown, Midtown, Suburbs, Hood, Docks, Beach }
    public enum PedLook { Civilian, Business, Gang, Beach, Dock, Tourist, Elderly, Jogger, Cop }
    public enum PedHeritage { Black, Latino, White, EastAsian, SouthAsian, MiddleEastern, Mixed }
    public enum PedTemper { Nice, Flirty, Attitude, Rude, Thug, Prejudiced, Nervous, Chill }

    /// <summary>
    /// Street life on top of the crowd: district archetypes, a mix of ethnicities, idle business
    /// (phone, smoke, chat, sit), and San-Andreas-style reactions (cower, call the cops, point,
    /// mouth off, shove, start a fight). Prejudice is data-driven per district and is written
    /// through turf, looks and status — never real-world racial or ethnic slurs.
    /// </summary>
    public class PedLife : MonoBehaviour
    {
        public PedDistrict District;
        public PedLook Look;
        public PedHeritage Heritage;
        public PedTemper Temper;
        public bool Gang;
        public string IdleKind = "walk";
        public int PropCount;
        public bool HasHat, HasBag, HasPhone, HasSmoke, HasCane;
        public ClothesLayer Clothes = ClothesLayer.Street;
        /// <summary>Every current pedestrian is an adult. Child archetypes, if added later, must set this false and never undress.</summary>
        public bool IsAdult = true;
        /// <summary>Age / weight / muscle of this same person, picked at dress time and applied as MPFB2 shapekeys when the mesh has them.</summary>
        public PedBuild Build = PedBuild.Average;

        public static int Dressed;
        public static int LastCower, LastCallCops, LastPoint, LastNearMiss, LastBump, LastShove, LastGangHostile, LastTurfLine, LastSnubLine, LastChat;
        static float s_nextChat;
        public static string LastReaction = "";

        static readonly Dictionary<PedLook, int> s_looks = new Dictionary<PedLook, int>();
        static readonly Dictionary<PedHeritage, int> s_heritage = new Dictionary<PedHeritage, int>();
        static readonly Dictionary<PedTemper, int> s_tempers = new Dictionary<PedTemper, int>();
        static bool s_benches;
        static readonly List<Transform> s_seats = new List<Transform>();

        // ---- district tables (weights) ----
        public struct Profile
        {
            public PedLook[] looks; public float[] lookW;
            public PedTemper[] tempers; public float[] temperW;
            public float mouthOff, shove, fight, glare, callCops, snub;
        }

        public static readonly Dictionary<PedDistrict, Profile> Profiles = BuildProfiles();

        static Dictionary<PedDistrict, Profile> BuildProfiles()
        {
            var d = new Dictionary<PedDistrict, Profile>();
            d[PedDistrict.Downtown] = P(
                new[] { PedLook.Business, PedLook.Tourist, PedLook.Civilian, PedLook.Cop, PedLook.Elderly, PedLook.Jogger },
                new[] { 0.34f, 0.14f, 0.28f, 0.08f, 0.08f, 0.08f },
                new[] { PedTemper.Nice, PedTemper.Chill, PedTemper.Attitude, PedTemper.Prejudiced, PedTemper.Flirty, PedTemper.Rude, PedTemper.Nervous },
                new[] { 0.22f, 0.20f, 0.14f, 0.16f, 0.10f, 0.10f, 0.08f },
                mouth: 0.35f, shove: 0.04f, fight: 0.04f, glare: 0.20f, cops: 0.25f, snub: 0.55f);
            d[PedDistrict.Midtown] = P(
                new[] { PedLook.Civilian, PedLook.Business, PedLook.Jogger, PedLook.Elderly, PedLook.Tourist, PedLook.Cop },
                new[] { 0.42f, 0.16f, 0.12f, 0.12f, 0.10f, 0.08f },
                new[] { PedTemper.Chill, PedTemper.Nice, PedTemper.Attitude, PedTemper.Rude, PedTemper.Flirty, PedTemper.Nervous, PedTemper.Prejudiced },
                new[] { 0.24f, 0.18f, 0.14f, 0.12f, 0.12f, 0.10f, 0.10f },
                mouth: 0.30f, shove: 0.08f, fight: 0.08f, glare: 0.22f, cops: 0.20f, snub: 0.25f);
            d[PedDistrict.Hood] = P(
                new[] { PedLook.Gang, PedLook.Civilian, PedLook.Jogger, PedLook.Elderly, PedLook.Cop, PedLook.Business },
                new[] { 0.36f, 0.38f, 0.08f, 0.08f, 0.05f, 0.05f },
                new[] { PedTemper.Thug, PedTemper.Prejudiced, PedTemper.Attitude, PedTemper.Rude, PedTemper.Flirty, PedTemper.Nice, PedTemper.Nervous },
                new[] { 0.24f, 0.18f, 0.16f, 0.14f, 0.10f, 0.10f, 0.08f },
                mouth: 0.55f, shove: 0.28f, fight: 0.32f, glare: 0.50f, cops: 0.08f, snub: 0.15f);
            d[PedDistrict.Docks] = P(
                new[] { PedLook.Dock, PedLook.Civilian, PedLook.Gang, PedLook.Elderly, PedLook.Cop },
                new[] { 0.48f, 0.28f, 0.10f, 0.08f, 0.06f },
                new[] { PedTemper.Rude, PedTemper.Thug, PedTemper.Chill, PedTemper.Attitude, PedTemper.Prejudiced, PedTemper.Nice, PedTemper.Nervous },
                new[] { 0.22f, 0.18f, 0.18f, 0.14f, 0.12f, 0.10f, 0.06f },
                mouth: 0.45f, shove: 0.20f, fight: 0.22f, glare: 0.35f, cops: 0.10f, snub: 0.15f);
            d[PedDistrict.Beach] = P(
                new[] { PedLook.Beach, PedLook.Tourist, PedLook.Civilian, PedLook.Jogger, PedLook.Elderly },
                new[] { 0.50f, 0.22f, 0.14f, 0.08f, 0.06f },
                new[] { PedTemper.Flirty, PedTemper.Nice, PedTemper.Chill, PedTemper.Attitude, PedTemper.Rude, PedTemper.Nervous, PedTemper.Prejudiced },
                new[] { 0.26f, 0.22f, 0.22f, 0.12f, 0.08f, 0.06f, 0.04f },
                mouth: 0.18f, shove: 0.04f, fight: 0.04f, glare: 0.12f, cops: 0.12f, snub: 0.08f);
            d[PedDistrict.Suburbs] = P(
                new[] { PedLook.Civilian, PedLook.Elderly, PedLook.Jogger, PedLook.Business, PedLook.Cop },
                new[] { 0.44f, 0.20f, 0.18f, 0.10f, 0.08f },
                new[] { PedTemper.Nice, PedTemper.Chill, PedTemper.Prejudiced, PedTemper.Nervous, PedTemper.Attitude, PedTemper.Rude, PedTemper.Flirty },
                new[] { 0.28f, 0.22f, 0.18f, 0.12f, 0.08f, 0.06f, 0.06f },
                mouth: 0.22f, shove: 0.03f, fight: 0.03f, glare: 0.18f, cops: 0.40f, snub: 0.60f);
            return d;
        }

        static Profile P(PedLook[] looks, float[] lookW, PedTemper[] tempers, float[] temperW,
            float mouth, float shove, float fight, float glare, float cops, float snub)
        {
            return new Profile { looks = looks, lookW = lookW, tempers = tempers, temperW = temperW,
                mouthOff = mouth, shove = shove, fight = fight, glare = glare, callCops = cops, snub = snub };
        }

        public static PedDistrict DistrictOf(Vector3 p)
        {
            float size = CityBuilder.CitySize, half = size * 0.5f, beach = CityBuilder.BeachWidth;
            if ((Mathf.Abs(p.x) > half - 8f || Mathf.Abs(p.z) > half - 8f)
                && Mathf.Abs(p.x) < half + beach && Mathf.Abs(p.z) < half + beach)
                return PedDistrict.Beach;
            float step = CityBuilder.BlockSize + CityBuilder.RoadWidth;
            int mid = CityBuilder.Blocks / 2;
            Vector3 o = CityBuilder.BlockOrigin(0, 0);
            int bx = Mathf.Clamp(Mathf.FloorToInt((p.x - o.x + step * 0.5f) / step), 0, CityBuilder.Blocks - 1);
            int bz = Mathf.Clamp(Mathf.FloorToInt((p.z - o.z + step * 0.5f) / step), 0, CityBuilder.Blocks - 1);
            int dist = Mathf.Max(Mathf.Abs(bx - mid), Mathf.Abs(bz - mid));
            if (dist <= 1) return PedDistrict.Downtown;
            if (p.z < -half * 0.62f && dist >= 2) return PedDistrict.Docks;
            if (p.x < 0f && p.z < half * 0.18f && dist >= 2) return PedDistrict.Hood;
            if (dist == 2) return PedDistrict.Midtown;
            return PedDistrict.Suburbs;
        }

        static T Weighted<T>(T[] items, float[] w)
        {
            float roll = Random.value, acc = 0f, sum = 0f;
            for (int i = 0; i < w.Length; i++) sum += w[i];
            roll *= sum;
            for (int i = 0; i < items.Length; i++)
            {
                acc += w[i];
                if (roll <= acc) return items[i];
            }
            return items[items.Length - 1];
        }

        /// <summary>Every ethnicity shows up everywhere; a slight lean is allowed, never a lock-out.</summary>
        public static PedHeritage PickHeritage(PedDistrict d)
        {
            // city-wide mix, with a light lean that still leaves room for everyone
            var all = new[] { PedHeritage.Black, PedHeritage.Latino, PedHeritage.White, PedHeritage.EastAsian, PedHeritage.SouthAsian, PedHeritage.MiddleEastern, PedHeritage.Mixed };
            float[] w = { 0.20f, 0.20f, 0.20f, 0.12f, 0.09f, 0.09f, 0.10f };
            if (d == PedDistrict.Hood) { w[0] += 0.06f; w[1] += 0.06f; w[2] -= 0.04f; }
            else if (d == PedDistrict.Downtown) { w[3] += 0.04f; w[4] += 0.03f; w[5] += 0.02f; }
            else if (d == PedDistrict.Suburbs) { w[2] += 0.04f; w[0] += 0.02f; }
            else if (d == PedDistrict.Beach) { w[1] += 0.04f; w[2] += 0.02f; w[6] += 0.02f; }
            return Weighted(all, w);
        }

        public static void Dress(Pedestrian p)
        {
            if (p == null) return;
            PedLife life = p.GetComponent<PedLife>();
            if (life == null) life = p.gameObject.AddComponent<PedLife>();
            life.District = DistrictOf(p.transform.position);
            Profile prof = Profiles[life.District];
            life.Look = Weighted(prof.looks, prof.lookW);
            life.Temper = Weighted(prof.tempers, prof.temperW);
            life.Heritage = PickHeritage(life.District);
            life.Gang = life.Look == PedLook.Gang;
            if (life.Gang && p.mood != Pedestrian.Mood.Aggressive)
                p.mood = Random.value < 0.7f ? Pedestrian.Mood.Aggressive : Pedestrian.Mood.Nervous;
            if (life.Temper == PedTemper.Thug && p.mood == Pedestrian.Mood.Calm)
                p.mood = Pedestrian.Mood.Aggressive;
            if (life.Temper == PedTemper.Nervous) p.mood = Pedestrian.Mood.Nervous;
            if (life.Look == PedLook.Jogger) p.SetJogger(true);
            else if (life.Look == PedLook.Elderly || life.Look == PedLook.Business || life.Look == PedLook.Cop
                     || life.Look == PedLook.Beach || life.Look == PedLook.Dock || life.Look == PedLook.Tourist || life.Look == PedLook.Gang)
                p.SetJogger(false);
            if (life.Look == PedLook.Elderly)
                p.SetPace(Random.Range(0.48f, 0.62f)); // elderly shuffle; not a normal walk

            life.IsAdult = true;
            life.Clothes = PedMature.PickNpcClothes(life, p.female);
            life.Build = PedBody.Pick(life.District, life.Look);
            PedBody.Apply(p, life.Build);
            ApplyLook(p, life);
            AttachProps(p, life);
            Count(s_looks, life.Look);
            Count(s_heritage, life.Heritage);
            Count(s_tempers, life.Temper);
            Dressed++;
            EnsureBenches();
        }

        static void Count<T>(Dictionary<T, int> map, T key)
        {
            map.TryGetValue(key, out int n);
            map[key] = n + 1;
        }

        public static int DistinctLooksOnScreen() => CountOnScreen(l => l.Look);
        public static int DistinctHeritageOnScreen() => CountOnScreen(l => l.Heritage);
        public static int DistinctTempersOnScreen() => CountOnScreen(l => l.Temper);
        public static int PropsOnScreen()
        {
            int n = 0;
            Pedestrians crowd = Pedestrians.Instance;
            if (crowd == null) return 0;
            foreach (Pedestrian p in crowd.All)
            {
                if (p == null || !Pedestrians.InView(p.transform.position)) continue;
                PedLife l = p.GetComponent<PedLife>();
                if (l != null) n += l.PropCount;
            }
            return n;
        }
        public static int GangsOnScreen()
        {
            int n = 0;
            Pedestrians crowd = Pedestrians.Instance;
            if (crowd == null) return 0;
            foreach (Pedestrian p in crowd.All)
            {
                PedLife l = p == null ? null : p.GetComponent<PedLife>();
                if (l != null && l.Gang && Pedestrians.InView(p.transform.position)) n++;
            }
            return n;
        }

        static int CountOnScreen<T>(System.Func<PedLife, T> key)
        {
            var seen = new HashSet<T>();
            Pedestrians crowd = Pedestrians.Instance;
            if (crowd == null) return 0;
            foreach (Pedestrian p in crowd.All)
            {
                if (p == null || !Pedestrians.InView(p.transform.position)) continue;
                PedLife l = p.GetComponent<PedLife>();
                if (l != null) seen.Add(key(l));
            }
            return seen.Count;
        }

        // clothes palettes per archetype; skin/hair handled separately and respectfully
        static readonly Color[] s_civ = {
            new Color(0.85f, 0.12f, 0.15f), new Color(0.10f, 0.12f, 0.15f), new Color(0.92f, 0.92f, 0.90f),
            new Color(0.15f, 0.45f, 0.30f), new Color(0.25f, 0.30f, 0.55f), new Color(0.95f, 0.55f, 0.15f),
            new Color(0.30f, 0.65f, 0.85f), new Color(0.50f, 0.50f, 0.52f)
        };
        static readonly Color[] s_biz = {
            new Color(0.10f, 0.12f, 0.18f), new Color(0.18f, 0.18f, 0.20f), new Color(0.92f, 0.92f, 0.90f),
            new Color(0.15f, 0.18f, 0.28f), new Color(0.35f, 0.12f, 0.12f), new Color(0.55f, 0.55f, 0.56f)
        };
        static readonly Color[] s_gang = {
            new Color(0.45f, 0.10f, 0.55f), new Color(0.10f, 0.45f, 0.22f), new Color(0.10f, 0.12f, 0.15f),
            new Color(0.85f, 0.75f, 0.15f), new Color(0.70f, 0.10f, 0.15f)
        };
        static readonly Color[] s_beach = {
            new Color(0.95f, 0.85f, 0.25f), new Color(0.20f, 0.55f, 0.75f), new Color(0.95f, 0.45f, 0.55f),
            new Color(0.95f, 0.95f, 0.92f), new Color(0.20f, 0.70f, 0.55f)
        };
        static readonly Color[] s_dock = {
            new Color(0.55f, 0.40f, 0.18f), new Color(0.15f, 0.16f, 0.17f), new Color(0.75f, 0.55f, 0.15f),
            new Color(0.25f, 0.35f, 0.40f), new Color(0.70f, 0.25f, 0.10f)
        };
        static readonly Color[] s_tour = {
            new Color(0.90f, 0.35f, 0.15f), new Color(0.20f, 0.45f, 0.70f), new Color(0.95f, 0.90f, 0.35f),
            new Color(0.85f, 0.20f, 0.45f), new Color(0.90f, 0.90f, 0.88f)
        };
        static readonly Color[] s_old = {
            new Color(0.45f, 0.40f, 0.38f), new Color(0.55f, 0.58f, 0.62f), new Color(0.40f, 0.22f, 0.18f),
            new Color(0.88f, 0.86f, 0.80f), new Color(0.20f, 0.28f, 0.35f)
        };
        static readonly Color[] s_jog = {
            new Color(0.15f, 0.15f, 0.16f), new Color(0.85f, 0.20f, 0.15f), new Color(0.20f, 0.50f, 0.85f),
            new Color(0.95f, 0.95f, 0.95f), new Color(0.30f, 0.75f, 0.40f)
        };
        static readonly Color[] s_cop = {
            new Color(0.12f, 0.16f, 0.28f), new Color(0.10f, 0.10f, 0.12f), new Color(0.85f, 0.85f, 0.82f)
        };

        static Color[] Palette(PedLook look)
        {
            switch (look)
            {
                case PedLook.Business: return s_biz;
                case PedLook.Gang: return s_gang;
                case PedLook.Beach: return s_beach;
                case PedLook.Dock: return s_dock;
                case PedLook.Tourist: return s_tour;
                case PedLook.Elderly: return s_old;
                case PedLook.Jogger: return s_jog;
                case PedLook.Cop: return s_cop;
                default: return s_civ;
            }
        }

        /// <summary>Skin and hair ranges that stay naturalistic. No caricatured features.</summary>
        static void HeritageLook(PedHeritage h, bool elderly, out int skinPick, out Color hair)
        {
            // skinPick 0-2 darker atlases, 3-5 lighter (matches Quaternius texture names)
            switch (h)
            {
                case PedHeritage.Black:
                    skinPick = Random.Range(0, 3); hair = elderly ? Grey() : new Color(0.07f, 0.05f, 0.04f); break;
                case PedHeritage.Latino:
                    skinPick = Random.value < 0.55f ? Random.Range(1, 4) : Random.Range(0, 3);
                    hair = elderly ? Grey() : new Color(0.08f, 0.05f, 0.04f); break;
                case PedHeritage.White:
                    skinPick = Random.Range(3, 6);
                    hair = elderly ? Grey() : (Random.value < 0.18f ? new Color(0.72f, 0.55f, 0.28f)
                        : Random.value < 0.2f ? new Color(0.45f, 0.18f, 0.12f)
                        : new Color(0.18f, 0.12f, 0.08f)); break;
                case PedHeritage.EastAsian:
                    skinPick = Random.Range(3, 6); hair = elderly ? Grey() : new Color(0.06f, 0.05f, 0.05f); break;
                case PedHeritage.SouthAsian:
                    skinPick = Random.Range(1, 4); hair = elderly ? Grey() : new Color(0.07f, 0.05f, 0.04f); break;
                case PedHeritage.MiddleEastern:
                    skinPick = Random.Range(2, 5); hair = elderly ? Grey() : new Color(0.08f, 0.05f, 0.04f); break;
                default:
                    skinPick = Random.Range(0, 6); hair = elderly ? Grey() : (Random.value < 0.5f
                        ? new Color(0.08f, 0.05f, 0.04f) : new Color(0.22f, 0.14f, 0.08f)); break;
            }
        }

        static Color Grey() => new Color(0.62f, 0.62f, 0.64f) * Random.Range(0.85f, 1.05f);

        public static void RefreshLook(Pedestrian p)
        {
            if (p == null) return;
            PedLife life = p.GetComponent<PedLife>();
            if (life != null) ApplyLook(p, life);
        }

        static void ApplyLook(Pedestrian p, PedLife life)
        {
            Pedestrians crowd = Pedestrians.Instance;
            if (crowd == null) return;
            HeritageLook(life.Heritage, life.Look == PedLook.Elderly, out int skin, out Color hair);
            Texture2D tex = crowd.CreateLook(p.female, skin, Palette(life.Look), hair, life.Look == PedLook.Elderly, p.GetInstanceID());
            if (tex == null) return;
            foreach (Renderer r in p.GetComponentsInChildren<Renderer>())
            {
                foreach (Material m in r.materials)
                {
                    m.mainTexture = tex;
                    m.color = Color.white;
                }
            }
        }

        static GameObject Prop(string name, Transform parent, PrimitiveType type, Vector3 localPos, Vector3 scale, Color color, Quaternion? rot = null)
        {
            if (parent == null) return null;
            GameObject go = Prims.Make(type, name, parent, localPos, scale, color, false);
            if (rot.HasValue) go.transform.localRotation = rot.Value;
            return go;
        }

        static void AttachProps(Pedestrian p, PedLife life)
        {
            Transform head = p.Bone("Head"), handR = p.Bone("RightHand"), handL = p.Bone("LeftHand");
            Vector3 inv = InverseScale(p.transform);
            int n = 0;
            if (life.Look == PedLook.Business || life.Look == PedLook.Tourist || (life.Look == PedLook.Civilian && Random.value < 0.25f))
            {
                // shoulder bag or briefcase
                Transform hip = p.Bone("Hips") ?? p.transform;
                Color leather = new Color(0.28f, 0.16f, 0.10f);
                if (life.Look == PedLook.Business)
                    Prop("Briefcase", handL, PrimitiveType.Cube, new Vector3(0f, -0.08f, 0.04f), Vector3.Scale(new Vector3(0.28f, 0.22f, 0.08f), inv), leather);
                else
                    Prop("Bag", hip, PrimitiveType.Cube, new Vector3(0.16f, 0.05f, 0.02f), Vector3.Scale(new Vector3(0.16f, 0.22f, 0.08f), inv), leather);
                life.HasBag = true; n++;
            }
            if (life.Look == PedLook.Tourist || life.Look == PedLook.Beach || life.Look == PedLook.Elderly || life.Look == PedLook.Dock || life.Look == PedLook.Cop || life.Look == PedLook.Gang || Random.value < 0.18f)
            {
                Color hat = life.Look == PedLook.Cop ? new Color(0.10f, 0.12f, 0.18f)
                    : life.Look == PedLook.Dock ? new Color(0.25f, 0.22f, 0.18f)
                    : life.Look == PedLook.Gang ? new Color(0.12f, 0.12f, 0.12f)
                    : life.Look == PedLook.Beach || life.Look == PedLook.Tourist ? new Color(0.85f, 0.75f, 0.40f)
                    : new Color(0.25f, 0.20f, 0.15f);
                float brim = (life.Look == PedLook.Beach || life.Look == PedLook.Tourist || life.Look == PedLook.Elderly) ? 0.22f : 0.16f;
                Prop("HatCrown", head, PrimitiveType.Cylinder, new Vector3(0f, 0.12f, 0f), Vector3.Scale(new Vector3(0.16f, 0.05f, 0.16f), inv), hat);
                Prop("HatBrim", head, PrimitiveType.Cylinder, new Vector3(0f, 0.08f, 0f), Vector3.Scale(new Vector3(brim, 0.012f, brim), inv), hat);
                life.HasHat = true; n++;
            }
            if (life.Look == PedLook.Elderly)
            {
                Prop("Cane", handR, PrimitiveType.Cylinder, new Vector3(0.02f, -0.35f, 0.02f), Vector3.Scale(new Vector3(0.02f, 0.45f, 0.02f), inv), new Color(0.35f, 0.22f, 0.10f));
                life.HasCane = true; n++;
            }
            if (life.Look != PedLook.Jogger && Random.value < 0.28f)
            {
                Prop("Phone", handR, PrimitiveType.Cube, new Vector3(0.02f, 0.04f, 0.01f), Vector3.Scale(new Vector3(0.06f, 0.11f, 0.012f), inv), new Color(0.08f, 0.08f, 0.09f));
                life.HasPhone = true; n++;
            }
            if (!life.HasPhone && life.Look != PedLook.Jogger && life.Look != PedLook.Cop && Random.value < 0.16f)
            {
                Prop("Smoke", handR, PrimitiveType.Cylinder, new Vector3(0.02f, 0.05f, 0.02f), Vector3.Scale(new Vector3(0.008f, 0.05f, 0.008f), inv), new Color(0.85f, 0.82f, 0.72f),
                    Quaternion.Euler(80f, 0f, 0f));
                life.HasSmoke = true; n++;
            }
            life.PropCount = n;
        }

        /// <summary>Gym-goers are dressed as street people first, then stationed. Drop bags, hats and phones so nobody runs a treadmill holding a briefcase.</summary>
        public static void ClearStreetProps(Pedestrian p)
        {
            if (p == null) return;
            string[] names = { "Briefcase", "Bag", "HatCrown", "HatBrim", "Phone", "Smoke", "Cane" };
            foreach (Transform bone in p.GetComponentsInChildren<Transform>(true))
            {
                for (int i = bone.childCount - 1; i >= 0; i--)
                {
                    Transform c = bone.GetChild(i);
                    for (int n = 0; n < names.Length; n++)
                    {
                        if (c.name == names[n] || c.name.StartsWith(names[n] + " "))
                        {
                            Object.Destroy(c.gameObject);
                            break;
                        }
                    }
                }
            }
            PedLife life = p.GetComponent<PedLife>();
            if (life != null)
            {
                life.HasHat = life.HasBag = life.HasPhone = life.HasSmoke = life.HasCane = false;
                life.PropCount = 0;
            }
        }

        static Pedestrian NearbyWalker(Pedestrian self, float max)
        {
            Pedestrians crowd = Pedestrians.Instance;
            if (crowd == null) return null;
            Pedestrian best = null;
            float bestD = max;
            foreach (Pedestrian q in crowd.All)
            {
                if (q == null || q == self || q.Dead || q.Jogger || q.state != Pedestrian.State.Walk) continue;
                PedLife other = q.GetComponent<PedLife>();
                if (other != null && (other.IdleKind == "cower" || other.IdleKind == "callcops" || other.IdleKind == "sit")) continue;
                float d = Vector3.Distance(self.transform.position, q.transform.position);
                if (d < bestD) { bestD = d; best = q; }
            }
            return best;
        }

        static Vector3 InverseScale(Transform t)
        {
            Vector3 s = t.lossyScale;
            return new Vector3(s.x > 1e-4f ? 1f / s.x : 1f, s.y > 1e-4f ? 1f / s.y : 1f, s.z > 1e-4f ? 1f / s.z : 1f);
        }

        static void EnsureBenches()
        {
            if (s_benches) return;
            s_benches = true;
            s_seats.Clear();
            int mid = CityBuilder.Blocks / 2;
            Vector3 park = CityBuilder.BlockOrigin(mid, mid) + new Vector3(CityBuilder.BlockSize * 0.5f, CityBuilder.CurbHeight, CityBuilder.BlockSize * 0.5f);
            Transform root = new GameObject("Street Benches").transform;
            Color wood = new Color(0.38f, 0.24f, 0.12f), iron = new Color(0.12f, 0.12f, 0.13f);
            Vector3[] spots = {
                park + new Vector3(8f, 0f, 8f), park + new Vector3(-8f, 0f, 8f),
                park + new Vector3(8f, 0f, -8f), park + new Vector3(-8f, 0f, -8f),
                park + new Vector3(0f, 0f, 12f), park + new Vector3(0f, 0f, -12f)
            };
            for (int i = 0; i < spots.Length; i++)
            {
                Transform b = new GameObject("StreetBench").transform;
                b.SetParent(root, false);
                b.position = spots[i];
                Prims.Box("Seat", b, new Vector3(0f, 0.42f, 0f), new Vector3(1.4f, 0.08f, 0.42f), wood, false);
                Prims.Box("Back", b, new Vector3(0f, 0.72f, -0.18f), new Vector3(1.4f, 0.4f, 0.06f), wood, false);
                Prims.Box("Leg", b, new Vector3(-0.6f, 0.2f, 0f), new Vector3(0.06f, 0.4f, 0.36f), iron, false);
                Prims.Box("Leg", b, new Vector3(0.6f, 0.2f, 0f), new Vector3(0.06f, 0.4f, 0.36f), iron, false);
                s_seats.Add(b);
            }
        }

        public static Transform NearestBench(Vector3 at, float max)
        {
            Transform best = null; float bestD = max;
            foreach (Transform t in s_seats)
            {
                if (t == null) continue;
                float d = Vector3.Distance(t.position, at);
                if (d < bestD) { bestD = d; best = t; }
            }
            return best;
        }

        public static string VoiceFor(Pedestrian p, string bank, bool toPlayer = true)
        {
            if (string.IsNullOrEmpty(bank)) return bank;
            PedLife life = p != null ? p.GetComponent<PedLife>() : null;
            string id = bank;
            // keep a few banks unisex (Grunt, Panic, Jacker, Cop, Compliment/Diss male banks)
            bool female = p != null && p.female;
            if (female && !bank.EndsWith("F") && bank != "Voice/Grunt" && bank != "Voice/Panic" && bank != "Voice/Jacker" && bank != "Voice/Cop")
                id = bank + "F";
            // in-group hood banter only: Black speaker, Black-majority district, Black addressee
            if (life != null && (bank == "Voice/Chatter" || bank == "Voice/Nice" || bank == "Voice/Hey" || bank == "Voice/HoodIn")
                && PedSpeech.CanHoodVernacular(p, toPlayer))
            {
                string hood = female ? "Voice/HoodInF" : "Voice/HoodIn";
                if (Sfx.HasClips(hood) && (bank == "Voice/HoodIn" || bank == "Voice/Chatter" || Random.value < 0.45f))
                    id = hood;
            }
            if (life != null && bank == "Voice/Chatter" && id != "Voice/HoodIn" && id != "Voice/HoodInF")
            {
                if (life.Look == PedLook.Gang) id = female ? "Voice/GangF" : "Voice/Gang";
                else if (life.Temper == PedTemper.Nice) id = female ? "Voice/NiceF" : "Voice/Nice";
                else if (life.Temper == PedTemper.Flirty && female) id = "Voice/FlirtyF";
                else if (life.Temper == PedTemper.Attitude && female) id = "Voice/AttitudeF";
                else if (life.Temper == PedTemper.Thug) id = female ? "Voice/ThugF" : "Voice/Thug";
                else if (life.Temper == PedTemper.Prejudiced)
                    id = Random.value < 0.5f
                        ? (female ? "Voice/TurfF" : "Voice/Turf")
                        : (female ? "Voice/SnubF" : "Voice/Snub");
            }
            if (!Sfx.HasClips(id) && id.EndsWith("F"))
            {
                string stub = id.Substring(0, id.Length - 1);
                if (Sfx.HasClips(stub)) id = stub;
            }
            if (!Sfx.HasClips(id)) id = bank;
            if (id == "Voice/Turf" || id == "Voice/TurfF") LastTurfLine++;
            if (id == "Voice/Snub" || id == "Voice/SnubF") LastSnubLine++;
            return PedSpeech.PickUnused(id);
        }

        public static bool Tick(Pedestrian p, float dt, PlayerController player)
        {
            if (p == null || p.Dead || p.state != Pedestrian.State.Walk || p.Embracing || p.Jogger) return false;
            PedLife life = p.GetComponent<PedLife>();
            if (life == null) return false;
            if (player == null) return false;
            float dist = Vector3.Distance(p.transform.position, player.transform.position);
            Profile prof = Profiles[life.District];

            MaybeHostile(p, life, player, dist, prof);
            PedMature.TickExposure();
            if (PedMature.PlayerShowing && dist < 12f && dist > 1.2f && Random.value < dt * 0.55f
                && life.IsAdult && life.IdleKind != "cower" && life.IdleKind != "callcops")
            {
                PedMature.ReactToPlayer(p, life);
            }

            // two people chatting (statement and reply), including in-group hood banter when it applies
            if (life.IdleKind == "walk" && Time.time >= s_nextChat && Random.value < dt * 0.12f)
            {
                Pedestrian other = NearbyWalker(p, 4.5f);
                if (other != null && PedSpeech.TryStreetChat(p, other))
                {
                    s_nextChat = Time.time + 5f;
                    LastChat++;
                    p.Hold(1.4f);
                    other.Hold(1.4f);
                    return true;
                }
            }

            if (life.IdleKind == "cower")
            {
                p.Hold(0.2f);
                PlayAnim(p, SitOrIdle(p), 1f);
                return true;
            }
            if (life.IdleKind == "point" || life.IdleKind == "callcops")
            {
                p.transform.rotation = Quaternion.Slerp(p.transform.rotation, Quaternion.LookRotation(Flat(player.transform.position - p.transform.position)), dt * 6f);
                PlayAnim(p, SitOrIdle(p, idleOnly: true), 1f);
                return true;
            }
            if (life.IdleKind == "sit")
            {
                PlayAnim(p, SitOrIdle(p), 1f);
                return true;
            }

            // glare at the player from turf / thugs / snobs; friendlier to in-group, harder on outsiders
            PlayerStanding stand = PedAttitude.StandingForNpc(p);
            float heat = stand == PlayerStanding.Hostile ? 1.7f : stand == PlayerStanding.Wary ? 1.2f : stand == PlayerStanding.Friendly ? 0.35f : 0.8f;
            if (dist < 9f && dist > 1.2f && Random.value < prof.glare * dt * 0.6f * heat
                && (life.Temper == PedTemper.Thug || life.Temper == PedTemper.Prejudiced || life.Gang || life.Temper == PedTemper.Attitude)
                && stand != PlayerStanding.Friendly)
            {
                life.IdleKind = "glare";
                p.Hold(Random.Range(1.2f, 2.8f));
                p.transform.rotation = Quaternion.LookRotation(Flat(player.transform.position - p.transform.position));
                PlayAnim(p, SitOrIdle(p, idleOnly: true), 1f);
                if (Random.value < prof.mouthOff) MouthOff(p, life);
                return true;
            }

            // sit on a nearby bench (women have a sit clip; men loiter beside it)
            if (life.IdleKind == "walk" && Random.value < dt * 0.04f)
            {
                Transform bench = NearestBench(p.transform.position, 8f);
                if (bench != null)
                {
                    p.transform.position = bench.position + bench.forward * 0.15f;
                    p.transform.rotation = bench.rotation;
                    p.Hold(Random.Range(4f, 10f));
                    life.IdleKind = p.female ? "sit" : "phone";
                    PlayAnim(p, SitOrIdle(p, idleOnly: !p.female), 1f);
                    return true;
                }
            }

            if (life.IdleKind == "walk" && (life.HasPhone || life.HasSmoke) && Random.value < dt * 0.03f)
            {
                life.IdleKind = life.HasPhone ? "phone" : "smoke";
                p.Hold(Random.Range(2.5f, 6f));
                PlayAnim(p, SitOrIdle(p, idleOnly: true), 1f);
                return true;
            }

            if (p.Loitering && (life.IdleKind == "phone" || life.IdleKind == "smoke" || life.IdleKind == "glare" || life.IdleKind == "sit"))
            {
                PlayAnim(p, SitOrIdle(p, idleOnly: life.IdleKind != "sit"), 1f);
                return true;
            }
            if (!p.Loitering && life.IdleKind != "walk")
                life.IdleKind = "walk";
            return false;
        }

        static string SitOrIdle(Pedestrian p, bool idleOnly = false)
        {
            Animation anim = p.Anim;
            if (anim == null) return p.IdleClip;
            if (!idleOnly)
            {
                foreach (AnimationState s in anim)
                {
                    string n = s.name.ToLowerInvariant();
                    if (n.Contains("sitidle") || n == "armature|sitting" || n.EndsWith("|sitting")) return s.name;
                }
            }
            return p.IdleClip;
        }

        static void PlayAnim(Pedestrian p, string clip, float speed)
        {
            if (p.Anim == null || string.IsNullOrEmpty(clip)) return;
            AnimationState s = p.Anim[clip];
            if (s == null) return;
            s.speed = speed;
            if (!p.Anim.IsPlaying(clip)) p.Anim.Play(clip);
        }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v.sqrMagnitude > 1e-6f ? v.normalized : Vector3.forward; }

        static void MouthOff(Pedestrian p, PedLife life)
        {
            string bank = "Voice/Insult";
            if (life.Temper == PedTemper.Prejudiced || life.Gang)
                bank = Random.value < 0.5f ? "Voice/Turf" : "Voice/Snub";
            else if (life.Temper == PedTemper.Thug) bank = "Voice/Thug";
            else if (life.Temper == PedTemper.Attitude && p.female) bank = "Voice/Attitude";
            p.Say(bank);
            LastReaction = bank;
        }

        public static void MaybeHostile(Pedestrian p, PedLife life, PlayerController player, float dist, Profile prof)
        {
            if (dist > 8f || player == null) return;
            bool armed = Game.Instance != null && Game.Instance.Arms != null && Game.Instance.Arms.Current != Weapons.Kind.Unarmed;
            bool provoked = s_gangHurt > 0 && life.Gang;
            bool turf = life.Gang || life.Temper == PedTemper.Thug || life.Temper == PedTemper.Prejudiced;
            if (!turf && !provoked) return;
            PlayerStanding stand = PedAttitude.StandingForNpc(p);
            // in-group warmth: no unprovoked turf fight or shove
            if (!provoked && stand == PlayerStanding.Friendly) return;
            float heat = stand == PlayerStanding.Hostile ? 1.7f : stand == PlayerStanding.Wary ? 1.2f : 0.7f;

            if (dist < 1.1f && Random.value < prof.shove * heat)
            {
                Shove(p, player);
                return;
            }
            bool startFight = (provoked || (armed && life.Gang) || (life.Temper == PedTemper.Thug && dist < 2.2f && Random.value < 0.4f))
                              && Random.value < Mathf.Max(prof.fight * heat, provoked ? 0.8f : 0f);
            if (startFight && p.mood == Pedestrian.Mood.Aggressive)
            {
                p.StartAttack(8f);
                p.Say("Voice/Thug");
                LastGangHostile++;
                LastReaction = "fight";
            }
        }

        static int s_gangHurt;

        public static void Shove(Pedestrian p, PlayerController player)
        {
            Vector3 dir = Flat(player.transform.position - p.transform.position);
            player.transform.position += dir * 0.45f;
            p.Say(p.GetComponent<PedLife>() != null && p.GetComponent<PedLife>().Temper == PedTemper.Prejudiced ? "Voice/Turf" : "Voice/Thug");
            LastShove++;
            LastReaction = "shove";
        }

        public static void OnBumped(Pedestrian p)
        {
            if (p == null) return;
            PedLife life = p.GetComponent<PedLife>();
            p.Say(life != null && (life.Temper == PedTemper.Thug || life.Temper == PedTemper.Rude || p.mood == Pedestrian.Mood.Aggressive) ? "Voice/Insult" : "Voice/Bump");
            LastBump++;
            LastReaction = "bump";
            if (life != null && (life.Temper == PedTemper.Thug || life.Gang) && p.mood == Pedestrian.Mood.Aggressive)
                p.StartAttack(5f);
        }

        public static void OnNearMiss(Pedestrian p)
        {
            if (p == null) return;
            p.Say("Voice/NearMiss");
            LastNearMiss++;
            LastReaction = "nearmiss";
        }

        public static void OnFrighten(Pedestrian p, Vector3 from)
        {
            if (p == null || p.Dead) return;
            PedLife life = p.GetComponent<PedLife>();
            float dist = Game.Instance != null ? Vector3.Distance(p.transform.position, Game.Instance.Player.transform.position) : 99f;
            Profile prof = life != null ? Profiles[life.District] : Profiles[PedDistrict.Midtown];
            if (p.mood == Pedestrian.Mood.Nervous && dist < 12f && Random.value < 0.45f)
            {
                TriggerCower(p);
                return;
            }
            if (life != null && life.HasPhone && Random.value < prof.callCops && dist > 6f)
                TriggerCallCops(p);
        }

        public static void OnDamaged(Pedestrian p, bool byPlayer)
        {
            if (p == null || !byPlayer) return;
            PedLife life = p.GetComponent<PedLife>();
            if (life != null && life.Gang) s_gangHurt++;
        }

        public static void TriggerCower(Pedestrian p)
        {
            if (p == null || p.Dead) return;
            PedLife life = p.GetComponent<PedLife>() ?? p.gameObject.AddComponent<PedLife>();
            life.IdleKind = "cower";
            p.Hold(3f);
            p.Say("Voice/Flee");
            LastCower++;
            LastReaction = "cower";
        }

        public static void TriggerCallCops(Pedestrian p)
        {
            if (p == null || p.Dead) return;
            PedLife life = p.GetComponent<PedLife>() ?? p.gameObject.AddComponent<PedLife>();
            life.IdleKind = "callcops";
            p.Hold(4f);
            p.Say("Voice/CallCops");
            LastCallCops++;
            LastReaction = "callcops";
        }

        public static void TriggerPoint(Pedestrian p, Transform at)
        {
            if (p == null || p.Dead) return;
            PedLife life = p.GetComponent<PedLife>() ?? p.gameObject.AddComponent<PedLife>();
            life.IdleKind = "point";
            p.Hold(3f);
            if (at != null)
                p.transform.rotation = Quaternion.LookRotation(Flat(at.position - p.transform.position));
            p.Say("Voice/Point");
            LastPoint++;
            LastReaction = "point";
        }

        public static void TriggerNearMiss(Pedestrian p) => OnNearMiss(p);
        public static void TriggerTurf(Pedestrian p)
        {
            if (p == null) return;
            p.Say("Voice/Turf");
            LastReaction = "turf";
        }
        public static void TriggerSnub(Pedestrian p)
        {
            if (p == null) return;
            p.Say("Voice/Snub");
            LastReaction = "snub";
        }
        public static void TriggerGangHostile(Pedestrian p, PlayerController player)
        {
            if (p == null || p.Dead) return;
            p.StartAttack(6f);
            p.Say("Voice/Thug");
            LastGangHostile++;
            LastReaction = "fight";
        }

        /// <summary>
        /// Written lines used by the turf and snub banks. The smoke test scans these so a real-world
        /// racial or ethnic slur cannot sneak in. Bigotry, when it appears, is about turf, clothes, jobs and status.
        /// </summary>
        public static readonly string[] WrittenAttitudeLines =
        {
            "You don't belong on this block.", "Get the hell off our turf.", "This is a quiet street. We like it that way.",
            "This ain't your side of town, asshole.", "Take your fancy ass back downtown.", "We don't want trouble hanging around here.",
            "Nice shoes. Wrong street.", "Go back to the strip, tourist.",
            "You don't belong here.", "This is our neighborhood. Keep walking.", "Take that attitude somewhere else.",
            "We don't want suits on this block.", "Wrong part of town for you, honey.", "Go back downtown where you came from.",
            "This ain't a welcome wagon.", "People like you don't last on this street.",
            "God, look at this guy. Do you even have a job?", "This is a business district, not a playground.",
            "Some of us have work to do. Move along.", "You look like you crawled out of an alley.",
            "I don't want your kind of trouble on this street.", "Scram. You're lowering the property value.",
            "I'm calling the cops if you hang around.", "Go wait tables somewhere else, pal.",
            "Ugh. This is a respectable street.", "Do you even own a real shirt?",
            "Please don't loiter in front of the shops.", "You look like trouble, and I don't need it.",
            "I'm sure there's a better block for... whatever this is.", "Move along. You're scaring the customers.",
            "We have standards around here.", "Don't even think about hanging around."
        };
    }
}
