using System.Collections.Generic;
using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// People on the pavements. Each walks a circuit of a city block and sometimes crosses the road
    /// to the next one. Each has a temperament that decides how they react to bumps, punches,
    /// gunfire and cars. The body is Quaternius's "Animated Human" (CC0).
    /// </summary>
    public class Pedestrians : MonoBehaviour
    {
        public static Pedestrians Instance { get; private set; }

        public readonly List<Pedestrian> All = new List<Pedestrian>();
        public int target = 60;   // SA-like: most of them kept within a block or two of the player (see Place)
        /// <summary>Tests keep the streets empty until they ask for people.</summary>
        public bool frozen;
        public bool Ready { get; private set; }
        public int Killed { get; private set; }
        public string ClipNames { get; private set; } = "";

        /// <summary>One body model with its skins and its skeleton height.</summary>
        class Body
        {
            public GameObject prefab;
            public Texture2D[] skins;
            public float height = 1.8f;
            public bool female;
            public string clips = "";
            /// <summary>How fast the walk and run carry the body (world m/s at clip speed 1), measured from the planted foot.</summary>
            public float walkSpeed, runSpeed;
        }

        Body m_man, m_woman;
        float m_nextSpawn;
        /// <summary>Share of new people who are women (San Andreas streets are about half and half).</summary>
        public float femaleShare = 0.5f;
        /// <summary>True once the woman's body has loaded with its walk, run and death.</summary>
        public bool WomenReady { get; private set; }
        public string WomanClipNames => m_woman != null ? m_woman.clips : "";
        public int Women { get { int n = 0; foreach (Pedestrian p in All) if (p != null && p.female) n++; return n; } }

        void Awake()
        {
            Instance = this;
            m_man = LoadBody("People/AnimatedHuman", "People/Textures", false);
            m_woman = LoadBody("People/AnimatedWoman", "People/WomanTextures", true);
            Ready = m_man != null && m_man.clips.Contains("Walk") && m_man.clips.Contains("Death");
            ClipNames = m_man != null ? m_man.clips : "";
            WomenReady = m_woman != null && m_woman.clips.Contains("Walk") && m_woman.clips.Contains("Run") && m_woman.clips.Contains("Death");
        }

        static Body LoadBody(string model, string textures, bool female)
        {
            var body = new Body { prefab = Resources.Load<GameObject>(model), female = female };
            var skins = new List<Texture2D>();
            foreach (Texture2D t in Resources.LoadAll<Texture2D>(textures))
            {
                t.filterMode = FilterMode.Point;
                skins.Add(t);
            }
            // more outfits: each skin's clothes recoloured (skin, hair and tan stay as they are)
            int baseSkins = skins.Count;
            var rng = new System.Random(female ? 4242 : 1717);
            for (int i = 0; i < baseSkins; i++)
                for (int v = 0; v < OutfitsPerSkin; v++)
                {
                    Texture2D outfit = Outfit(skins[i], rng);
                    if (outfit != null) skins.Add(outfit);
                }
            body.skins = skins.ToArray();
            if (body.prefab == null)
                return null;

            GameObject probe = Instantiate(body.prefab, Vector3.zero, Quaternion.identity);
            Renderer r = probe.GetComponentInChildren<Renderer>();
            Animation anim = probe.GetComponentInChildren<Animation>();
            if (r != null && anim != null)
            {
                // measure the skeleton itself: a skinned model's reported bounds can be far too big
                float low = float.MaxValue, high = float.MinValue;
                foreach (Transform bone in probe.GetComponentsInChildren<Transform>())
                {
                    if (bone == probe.transform || bone.GetComponent<Renderer>() != null) continue;
                    low = Mathf.Min(low, bone.position.y);
                    high = Mathf.Max(high, bone.position.y);
                }
                // standing height from the skinned mesh itself as posed (crown to sole), not a guess from the bones
                float meshHeight = MeshHeight(probe);
                Debug.Log($"PEOPLE {model}: crown to sole {meshHeight:F3} (skeleton {high - low:F3})");
                body.height = meshHeight > 0.01f ? meshHeight : high > low ? Mathf.Max(0.01f, (high - low) * 0.72f) : Mathf.Max(0.01f, r.bounds.size.y);
                Debug.Log($"PEOPLE {model}: skeleton from y={low:F3} to y={high:F3}, root scale={probe.transform.localScale}, mesh scale={r.transform.lossyScale}");
                var names = new List<string>();
                foreach (AnimationState state in anim) names.Add(state.name);
                body.clips = string.Join(", ", names);
                foreach (string n in names)
                {
                    string l = n.ToLowerInvariant();
                    if (l.Contains("walk")) body.walkSpeed = StrideSpeed(probe, anim, n);
                    else if (l.Contains("run")) body.runSpeed = StrideSpeed(probe, anim, n);
                }
                Debug.Log($"PEOPLE {model}: walk carries {body.walkSpeed:F2} m/s, run {body.runSpeed:F2} m/s at clip speed 1");
                Debug.Log($"PEOPLE {model}: height={body.height:F2} bounds={r.bounds.size} skins={body.skins.Length} clips={body.clips}");
            }
            DestroyImmediate(probe);
            return body;
        }

        /// <summary>
        /// The ground speed a walk or run clip implies: while a foot is planted (the lower one) it moves back
        /// relative to the hips at exactly the speed the body must move forward for the foot not to slide.
        /// </summary>
        static float StrideSpeed(GameObject probe, Animation anim, string clipName)
        {
            AnimationClip clip = anim[clipName] != null ? anim[clipName].clip : null;
            Transform left = FindBone(probe.transform, "LeftFoot"), right = FindBone(probe.transform, "RightFoot");
            if (clip == null || left == null || right == null || clip.length <= 0f)
                return 0f;
            const int N = 60;
            float dt = clip.length / N, travel = 0f, time = 0f;
            Vector3 lPrev = Vector3.zero, rPrev = Vector3.zero;
            // first pass: how low a foot gets (the ground) and how high the hips sit, so that only frames with a foot
            // actually on the ground count. A run has flight phases where the lower foot is in the air and not carrying
            // the body; counting those made the run look 2-3x slower than it is, so joggers played it too fast and skated.
            Transform hipsBone = FindBone(probe.transform, "Hips");
            float ground = float.MaxValue, hipY = 0f;
            for (int i = 0; i <= N; i++)
            {
                clip.SampleAnimation(anim.gameObject, i * dt);
                ground = Mathf.Min(ground, probe.transform.InverseTransformPoint(left.position).y, probe.transform.InverseTransformPoint(right.position).y);
                if (hipsBone != null) hipY = Mathf.Max(hipY, probe.transform.InverseTransformPoint(hipsBone.position).y);
            }
            float contact = ground + Mathf.Max(0.02f, (hipY - ground) * 0.035f);
            for (int i = 0; i <= N; i++)
            {
                clip.SampleAnimation(anim.gameObject, i * dt);
                Vector3 l = probe.transform.InverseTransformPoint(left.position), r = probe.transform.InverseTransformPoint(right.position);
                if (i > 0)
                {
                    // the lower foot is the planted one; skip the moments both are at the same height (changeover)
                    // and the moments neither is on the ground (flight)
                    float gap = Mathf.Abs(l.y - r.y);
                    if (gap > 0.01f * probe.transform.lossyScale.y + 1e-4f && Mathf.Min(l.y, r.y) <= contact)
                    {
                        Vector3 a = l.y < r.y ? lPrev : rPrev, b = l.y < r.y ? l : r;
                        travel += -(b.z - a.z);
                        time += dt;
                    }
                }
                lPrev = l; rPrev = r;
            }
            return time > 0f ? Mathf.Abs(travel / time) * probe.transform.lossyScale.z : 0f;
        }

        /// <summary>Crown-to-sole height in metres of everything a person's skinned meshes draw, as posed right now.</summary>
        public static float MeshHeight(GameObject person)
        {
            // BakeMesh's handling of the renderer's own scale differs between imported rigs, so both readings are
            // taken and the one that agrees with the skeleton's world height (crown sits below the end bones) is used
            float boneLow = float.MaxValue, boneHigh = float.MinValue;
            foreach (Transform t in person.GetComponentsInChildren<Transform>())
            {
                if (t == person.transform || t.GetComponent<Renderer>() != null) continue;
                boneLow = Mathf.Min(boneLow, t.position.y); boneHigh = Mathf.Max(boneHigh, t.position.y);
            }
            float lowA = float.MaxValue, highA = float.MinValue, lowB = float.MaxValue, highB = float.MinValue;
            var baked = new Mesh();
            foreach (SkinnedMeshRenderer sk in person.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                sk.BakeMesh(baked, true);
                Matrix4x4 a = Matrix4x4.TRS(sk.transform.position, sk.transform.rotation, Vector3.one), b = sk.transform.localToWorldMatrix;
                foreach (Vector3 v in baked.vertices)
                {
                    float ya = a.MultiplyPoint3x4(v).y, yb = b.MultiplyPoint3x4(v).y;
                    lowA = Mathf.Min(lowA, ya); highA = Mathf.Max(highA, ya);
                    lowB = Mathf.Min(lowB, yb); highB = Mathf.Max(highB, yb);
                }
            }
            DestroyImmediate(baked);
            float hA = highA > lowA ? highA - lowA : 0f, hB = highB > lowB ? highB - lowB : 0f;
            float skeleton = boneHigh > boneLow ? boneHigh - boneLow : 0f;
            if (skeleton <= 0f) return hA;
            float want = skeleton * 0.8f;
            return Mathf.Abs(Mathf.Log(Mathf.Max(1e-4f, hA) / want)) <= Mathf.Abs(Mathf.Log(Mathf.Max(1e-4f, hB) / want)) ? hA : hB;
        }

        public const int OutfitsPerSkin = 5;
        static readonly Color[] s_clothes =
        {
            new Color(0.85f, 0.12f, 0.15f), new Color(0.95f, 0.85f, 0.25f), new Color(0.10f, 0.12f, 0.15f), new Color(0.92f, 0.92f, 0.90f),
            new Color(0.55f, 0.15f, 0.55f), new Color(0.95f, 0.45f, 0.65f), new Color(0.15f, 0.45f, 0.30f), new Color(0.25f, 0.30f, 0.55f),
            new Color(0.95f, 0.55f, 0.15f), new Color(0.50f, 0.50f, 0.52f), new Color(0.30f, 0.65f, 0.85f), new Color(0.45f, 0.30f, 0.20f),
            new Color(0.70f, 0.85f, 0.35f), new Color(0.15f, 0.20f, 0.35f), new Color(0.80f, 0.70f, 0.55f), new Color(0.60f, 0.10f, 0.25f),
        };

        /// <summary>
        /// A copy of a person's colour atlas with the clothes in new colours. Skin tones, brown hair and tan cloth
        /// (warm hues), and near-black hair are kept; every other flat colour block becomes a different garment colour.
        /// </summary>
        static Texture2D Outfit(Texture2D source, System.Random rng)
        {
            var rt = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Graphics.Blit(source, rt);
            RenderTexture old = RenderTexture.active;
            RenderTexture.active = rt;
            var copy = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false);
            copy.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0);
            RenderTexture.active = old;
            RenderTexture.ReleaseTemporary(rt);
            Color[] px = copy.GetPixels();
            var map = new Dictionary<Color32, Color>();
            for (int i = 0; i < px.Length; i++)
            {
                Color32 key = px[i];
                if (!map.TryGetValue(key, out Color to))
                {
                    Color.RGBToHSV(px[i], out float h, out float sat, out float val);
                    bool warm = h * 360f >= 15f && h * 360f <= 42f && sat > 0.15f;
                    bool dark = val < 0.22f;
                    to = warm || dark ? px[i] : s_clothes[rng.Next(s_clothes.Length)];
                    map[key] = to;
                }
                px[i] = new Color(to.r, to.g, to.b, px[i].a);
            }
            copy.SetPixels(px);
            copy.filterMode = FilterMode.Point;
            copy.wrapMode = source.wrapMode;
            copy.name = source.name + " outfit";
            copy.Apply(false, true);
            return copy;
        }

        /// <summary>How many different outfits (colour atlases) the people around wear right now.</summary>
        public int OutfitsInCrowd
        {
            get
            {
                var seen = new HashSet<Texture>();
                foreach (Pedestrian p in All)
                {
                    if (p == null) continue;
                    Renderer r = p.GetComponentInChildren<Renderer>();
                    if (r != null && r.sharedMaterial != null && r.sharedMaterial.mainTexture != null) seen.Add(r.sharedMaterial.mainTexture);
                }
                return seen.Count;
            }
        }

        public static Transform FindBone(Transform root, string name)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>())
                if (t.name == name || t.name.EndsWith(":" + name)) return t;
            return null;
        }

        void Update()
        {
            Game game = Game.Instance;
            if (!Ready || frozen || game == null || game.Player == null)
                return;

            Vector3 centre = game.Player.transform.position;
            All.RemoveAll(p => p == null);

            // people far away are moved to somewhere nearer: anyone past 120 m, and anyone past 70 m the camera cannot see
            // (SA keeps its crowd within a block or two of you rather than spread thin over the whole district)
            foreach (Pedestrian p in All)
            {
                if (p.Dead || p.state != Pedestrian.State.Walk || p.Embracing) continue;
                float d = Vector3.Distance(p.transform.position, centre);
                // and, as in SA, people left behind the camera beyond 35 m are recycled to the street ahead
                if (d > 120f || d > 70f && !InView(p.transform.position) || d > 35f && !InView(p.transform.position) && Behind(p.transform.position))
                    Place(p, centre);
                // and, as SA culls its peds at about 50-60 m, anyone 65 m off walking away down the street the camera looks along
                // (a speck by then) is brought back near the player rather than piling up far down the road (body17's pavement
                // was empty for 30 m with its crowd 50 m+ away)
                else if (d > 65f && p.Leader == null && Vector3.Dot(p.transform.forward, (p.transform.position - centre).normalized) > 0.5f)
                    Place(p, centre);
            }

            if (All.Count < target && Time.time >= m_nextSpawn)
            {
                m_nextSpawn = Time.time + 0.15f;
                Spawn(centre);
                Pedestrian p = All[All.Count - 1];
                float roll = Random.value;
                if (!p.Jogger && roll < 0.35f && All.Count + 1 < target)
                {
                    // friends and couples: two or three walking together
                    int friends = Random.value < 0.7f ? 1 : 2;
                    for (int i = 0; i < friends && All.Count < target; i++)
                    {
                        Spawn(centre);
                        Pedestrian f = All[All.Count - 1];
                        f.Join(p, i == 0 ? 0.75f : -0.75f, i == 0 ? 0.1f : 0.35f);
                    }
                }
                else if (!p.Jogger && roll < 0.47f)
                    p.Loiter(Random.Range(10f, 30f));   // (12%: body16 had 11 standing and a third of the street not walking)   // window shopping or waiting at the shopfront
            }
        }

        /// <summary>
        /// Keeps the crowd near the female share: a woman when women are under their share of the crowd (counting
        /// the new arrival), a man when over, a coin toss when it is exactly balanced.
        /// </summary>
        void Spawn(Vector3 centre)
        {
            if (!WomenReady) { Spawn(centre, false); return; }
            int alive = 0;
            foreach (Pedestrian p in All) if (p != null) alive++;
            float want = femaleShare * (alive + 1);
            int women = Women;
            bool woman = women + 1 <= want + 0.25f && (women + 0.5f < want || Random.value < femaleShare);
            Spawn(centre, woman);
        }

        /// <summary>Adds one person (a woman if asked and her body loaded) somewhere around a point.</summary>
        public Pedestrian Spawn(Vector3 centre, bool woman)
        {
            Body kind = woman && WomenReady ? m_woman : m_man;
            GameObject go = Instantiate(kind.prefab);
            go.name = kind.female ? "Pedestrian (woman)" : "Pedestrian";
            float height = kind.female ? Random.Range(1.55f, 1.78f) : Random.Range(1.65f, 1.9f);
            go.transform.localScale = kind.prefab.transform.localScale * (height / kind.height);

            if (kind.skins.Length > 0)
            {
                Texture2D skin = kind.skins[Random.Range(0, kind.skins.Length)];
                foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
                {
                    foreach (Material m in r.materials)
                    {
                        m.mainTexture = skin;
                        m.color = Color.white;
                        if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.15f);
                    }
                }
            }

            foreach (SkinnedMeshRenderer smr in go.GetComponentsInChildren<SkinnedMeshRenderer>())
                smr.updateWhenOffscreen = true;

            var capsule = go.AddComponent<CapsuleCollider>();
            float s = go.transform.localScale.y;
            capsule.height = height / s;
            capsule.radius = 0.3f / s;
            capsule.center = new Vector3(0f, height * 0.5f / s, 0f);
            capsule.direction = 1;
            var body = go.AddComponent<Rigidbody>();
            body.isKinematic = true;

            Pedestrian p = go.AddComponent<Pedestrian>();
            p.female = kind.female;
            p.targetHeight = height;
            p.Init(this, go.GetComponentInChildren<Animation>());
            float k = height / kind.height;
            p.SetGait(kind.walkSpeed * k, kind.runSpeed * k);
            All.Add(p);
            Place(p, centre);
            return p;
        }

        /// <summary>A gym-goer working out at one spot; not part of the street crowd (never recycled or counted in it).</summary>
        public Pedestrian GymGoer(Vector3 pos, float yaw, bool woman, string act, float speed = 2.6f)
        {
            if (!Ready) return null;
            Pedestrian p = Spawn(pos, woman);
            All.Remove(p);
            p.name = "Gym-goer (" + act + ")";
            p.Station(pos, yaw, act, speed);
            GymGoers.Add(p);
            return p;
        }
        public readonly List<Pedestrian> GymGoers = new List<Pedestrian>();

        /// <summary>Puts a person on a pavement somewhere around the player, not too close.</summary>
        public void Place(Pedestrian p, Vector3 centre)
        {
            float step = CityBuilder.BlockSize + CityBuilder.RoadWidth;
            int cbx = Mathf.Clamp(Mathf.FloorToInt((centre.x - CityBuilder.BlockOrigin(0, 0).x + step * 0.5f) / step), 0, CityBuilder.Blocks - 1);
            int cbz = Mathf.Clamp(Mathf.FloorToInt((centre.z - CityBuilder.BlockOrigin(0, 0).z + step * 0.5f) / step), 0, CityBuilder.Blocks - 1);

            // SA-style: two in five go on the street the player is on, both pavements, walking either way, a few blocks
            // up and down it; just beyond the no-pop-in distance where the camera looks (28 m), from 12 m where it does not
            if (Random.value < 0.75f && PlaceOnPlayersStreet(p, centre, cbx, cbz))
                return;

            // mostly the blocks round the player; close in (12 m) where the camera is not looking, further (28 m) where it is,
            // so nobody pops into view
            for (int attempt = 0; attempt < 30; attempt++)
            {
                // two in three on the player's own block or the next one the camera looks towards, most of the rest one block away
                int bx, bz;
                Camera cam = Camera.main;
                if (Random.value < 0.65f)
                {
                    Vector3 look = cam != null ? cam.transform.forward : Vector3.forward;
                    bool ahead = Random.value < 0.5f;
                    bx = Mathf.Clamp(cbx + (ahead && Mathf.Abs(look.x) > Mathf.Abs(look.z) ? (int)Mathf.Sign(look.x) : 0), 0, CityBuilder.Blocks - 1);
                    bz = Mathf.Clamp(cbz + (ahead && Mathf.Abs(look.z) >= Mathf.Abs(look.x) ? (int)Mathf.Sign(look.z) : 0), 0, CityBuilder.Blocks - 1);
                }
                else
                {
                    int reach = Random.value < 0.8f ? 1 : 2;
                    bx = Mathf.Clamp(cbx + Random.Range(-reach, reach + 1), 0, CityBuilder.Blocks - 1);
                    bz = Mathf.Clamp(cbz + Random.Range(-reach, reach + 1), 0, CityBuilder.Blocks - 1);
                }
                int from = Random.Range(0, 4), dir = Random.value < 0.5f ? 1 : -1;
                p.SetRoute(bx, bz, from, dir, Random.value);
                float d = Vector3.Distance(p.transform.position, centre);
                if (d > (InView(p.transform.position) ? 28f : 12f) && d < 95f)
                    return;
            }
            for (int attempt = 0; attempt < 20; attempt++)
            {
                int bx = Mathf.Clamp(cbx + Random.Range(-2, 3), 0, CityBuilder.Blocks - 1);
                int bz = Mathf.Clamp(cbz + Random.Range(-2, 3), 0, CityBuilder.Blocks - 1);
                p.SetRoute(bx, bz, Random.Range(0, 4), Random.value < 0.5f ? 1 : -1, Random.value);
                float d = Vector3.Distance(p.transform.position, centre);
                if (d > 30f && d < 170f)
                    return;
            }
        }

        /// <summary>Puts a person on one of the two pavements of the street the player is standing by. False if no spot fits.</summary>
        bool PlaceOnPlayersStreet(Pedestrian p, Vector3 centre, int cbx, int cbz)
        {
            Vector3 c = CityBuilder.BlockOrigin(cbx, cbz) + new Vector3(CityBuilder.BlockSize * 0.5f, 0f, CityBuilder.BlockSize * 0.5f);
            Vector3 d = centre - c;
            // which side of their block the player is nearest: that side's pavement, and the facing pavement of the
            // block across the road; the street runs along that side
            int a, b, nbx = cbx, nbz = cbz, na, nb; bool alongX;
            if (Mathf.Abs(d.z) >= Mathf.Abs(d.x))
            {
                alongX = true;
                if (d.z < 0f) { a = 0; b = 1; nbz = cbz - 1; na = 3; nb = 2; }
                else { a = 3; b = 2; nbz = cbz + 1; na = 0; nb = 1; }
            }
            else
            {
                alongX = false;
                if (d.x < 0f) { a = 0; b = 3; nbx = cbx - 1; na = 1; nb = 2; }
                else { a = 1; b = 2; nbx = cbx + 1; na = 0; nb = 3; }
            }
            Camera camM = Camera.main;
            Vector3 look = camM != null ? camM.transform.forward : Vector3.forward; look.y = 0f; look.Normalize();
            float mode = Random.value;
            for (int attempt = 0; attempt < 16; attempt++)
            {
                bool across = Random.value < 0.5f;
                if (mode < 0.35f && attempt < 10)
                {
                    // walk-past: 8-24 m behind the player on this street, heading the way the camera looks, so they stroll
                    // past the player into view (nobody appears in front of the camera). The spot is worked out along the
                    // street, on this block's stretch or the one before it: a player near a corner (body17 stood 7.5 m from
                    // one) has hardly any of their own block behind them, so the old random spot nearly always missed
                    int sbx0 = across ? nbx : cbx, sbz0 = across ? nbz : cbz;
                    int fa = across ? na : a, fb = across ? nb : b;
                    if (Vector3.Dot(Corner2(sbx0, sbz0, fb) - Corner2(sbx0, sbz0, fa), look) < 0f) { int t = fa; fa = fb; fb = t; }
                    Vector3 lane = Corner2(sbx0, sbz0, fb) - Corner2(sbx0, sbz0, fa); lane.y = 0f; lane.Normalize();
                    Vector3 want = centre - lane * Random.Range(8f, 24f);
                    int back = -(int)Mathf.Sign(alongX ? lane.x : lane.z);
                    for (int k = 0; k < 2; k++)
                    {
                        int sbx = sbx0 + (alongX ? back * k : 0), sbz = sbz0 + (alongX ? 0 : back * k);
                        if (sbx < 0 || sbz < 0 || sbx >= CityBuilder.Blocks || sbz >= CityBuilder.Blocks) continue;
                        if (sbx == CityBuilder.Blocks / 2 && sbz == CityBuilder.Blocks / 2) continue;
                        Vector3 ca = Corner2(sbx, sbz, fa), cb = Corner2(sbx, sbz, fb);
                        Vector3 e = cb - ca; e.y = 0f;
                        Vector3 w = want - ca; w.y = 0f;
                        float tt = Vector3.Dot(w, e) / e.sqrMagnitude;
                        if (tt < 0.02f || tt > 0.98f) continue;
                        p.SetRoute(sbx, sbz, fa, ((fb - fa + 4) % 4) == 1 ? 1 : -1, tt);
                        float dd = Vector3.Distance(p.transform.position, centre);
                        if (!InView(p.transform.position) && Behind(p.transform.position) && dd > 6f && dd < 26f)
                            return true;
                    }
                    continue;
                }
                if (mode < 0.7f && attempt < 12)
                {
                    // street ahead: 18-40 m in front of the camera on this street (this pavement or the one across
                    // the road), on this block's remaining stretch or the next one. body22's player stood 7.5 m from
                    // a corner looking along it, so a random spot on their own block was almost never 28 m ahead,
                    // and the 60-person crowd mostly stood around a corner or past the 45 m "in view" window (seen=5)
                    int sbx0 = across ? nbx : cbx, sbz0 = across ? nbz : cbz;
                    int fa = across ? na : a, fb = across ? nb : b;
                    if (Vector3.Dot(Corner2(sbx0, sbz0, fb) - Corner2(sbx0, sbz0, fa), look) < 0f) { int t = fa; fa = fb; fb = t; }
                    Vector3 lane = Corner2(sbx0, sbz0, fb) - Corner2(sbx0, sbz0, fa); lane.y = 0f; lane.Normalize();
                    Vector3 want = centre + lane * Random.Range(18f, 40f);
                    int fwd = (int)Mathf.Sign(alongX ? lane.x : lane.z);
                    bool toward = Random.value < 0.55f;   // most walk toward the player, filling the view as they come
                    for (int k = 0; k < 2; k++)
                    {
                        int sbx = sbx0 + (alongX ? fwd * k : 0), sbz = sbz0 + (alongX ? 0 : fwd * k);
                        if (sbx < 0 || sbz < 0 || sbx >= CityBuilder.Blocks || sbz >= CityBuilder.Blocks) continue;
                        if (sbx == CityBuilder.Blocks / 2 && sbz == CityBuilder.Blocks / 2) continue;
                        Vector3 ca = Corner2(sbx, sbz, fa), cb = Corner2(sbx, sbz, fb);
                        Vector3 e = cb - ca; e.y = 0f;
                        Vector3 w = want - ca; w.y = 0f;
                        float tt = Vector3.Dot(w, e) / e.sqrMagnitude;
                        if (tt < 0.02f || tt > 0.98f) continue;
                        int fromA = toward ? fb : fa, toA = toward ? fa : fb;
                        p.SetRoute(sbx, sbz, fromA, ((toA - fromA + 4) % 4) == 1 ? 1 : -1, toward ? 1f - tt : tt);
                        float dd = Vector3.Distance(p.transform.position, centre);
                        if (InView(p.transform.position) && dd > 16f && dd < 44f)
                            return true;
                    }
                    continue;
                }
                if (mode < 0.85f && attempt < 10)   // (after 10 misses, an ordinary place on the street)
                {
                    // side-street entry: on a cross street, heading for the corner where it meets the player's street,
                    // where they turn onto it
                    int shiftS = Random.Range(-1, 2);
                    int sbx = (across ? nbx : cbx) + (alongX ? shiftS : 0), sbz = (across ? nbz : cbz) + (alongX ? 0 : shiftS);
                    if (sbx < 0 || sbz < 0 || sbx >= CityBuilder.Blocks || sbz >= CityBuilder.Blocks) continue;
                    if (sbx == CityBuilder.Blocks / 2 && sbz == CityBuilder.Blocks / 2) continue;
                    int sa = across ? na : a, sb = across ? nb : b;
                    int e = Random.value < 0.5f ? sa : sb, partner = e == sa ? sb : sa;
                    int o1 = (e + 1) % 4, o2 = (e + 3) % 4, o = o1 == partner ? o2 : o1;   // the corner up the cross street
                    p.SetRoute(sbx, sbz, o, ((e - o + 4) % 4) == 1 ? 1 : -1, Random.Range(0.2f, 0.85f));
                    float ds = Vector3.Distance(p.transform.position, centre);
                    if (ds > (InView(p.transform.position) ? 28f : 12f) && ds < 70f)
                        return true;
                    continue;
                }
                int shift = Random.Range(-1, 2);   // this block's stretch of the street or the next one up or down it
                int bx = (across ? nbx : cbx) + (alongX ? shift : 0), bz = (across ? nbz : cbz) + (alongX ? 0 : shift);
                if (bx < 0 || bz < 0 || bx >= CityBuilder.Blocks || bz >= CityBuilder.Blocks) continue;
                if (bx == CityBuilder.Blocks / 2 && bz == CityBuilder.Blocks / 2) continue;   // the park has its own paths
                int from = across ? na : a, to = across ? nb : b;
                if (Random.value < 0.5f) { int t = from; from = to; to = t; }   // walking toward or away from the player
                int dir = ((to - from + 4) % 4) == 1 ? 1 : -1;
                p.SetRoute(bx, bz, from, dir, Random.value);
                float dist = Vector3.Distance(p.transform.position, centre);
                if (dist > (InView(p.transform.position) ? 16f : 8f) && dist < 44f)
                    return true;
            }
            return false;
        }

        static Vector3 Corner2(int bx, int bz, int k)
        {
            Vector3 c = CityBuilder.BlockOrigin(bx, bz) + new Vector3(CityBuilder.BlockSize * 0.5f, 0f, CityBuilder.BlockSize * 0.5f);
            int[] sx = { -1, 1, 1, -1 }, sz = { -1, -1, 1, 1 };
            return new Vector3(c.x + sx[k] * 25.5f, 0f, c.z + sz[k] * 25.5f);
        }

        /// <summary>A person whose running cycle is being checked: out for a run at a jogging pace, on their own.</summary>
        public void MakeJogger(Pedestrian p) => p.StartJogging();

        /// <summary>Whether a point (a person's chest) is inside the main camera's view.</summary>
        static bool Behind(Vector3 at)
        {
            Camera cam = Camera.main;
            if (cam == null) return false;
            Vector3 v = at - cam.transform.position; v.y = 0f;
            Vector3 f = cam.transform.forward; f.y = 0f;
            return Vector3.Dot(v, f) < 0f;
        }

        public static bool InView(Vector3 at)
        {
            Camera cam = Camera.main;
            if (cam == null) return false;
            Vector3 v = cam.WorldToViewportPoint(at + Vector3.up * 1.2f);
            return v.z > 0f && v.x > -0.1f && v.x < 1.1f && v.y > -0.1f && v.y < 1.1f;
        }

        /// <summary>Something frightening happened here: gunfire, a crash.</summary>
        public void Alarm(Vector3 at, float radius)
        {
            foreach (Pedestrian p in All)
            {
                if (p != null && !p.Dead && Vector3.Distance(p.transform.position, at) < radius)
                    p.Frighten(at);
            }
        }

        public void NoteKilled() { Killed++; }

        /// <summary>The nearest living person in front of a point, within reach.</summary>
        public Pedestrian InFront(Vector3 from, Vector3 forward, float reach)
        {
            Pedestrian best = null;
            float bestDist = float.MaxValue;
            foreach (Pedestrian p in All)
            {
                if (p == null || p.Dead)
                    continue;
                Vector3 d = p.transform.position - from;
                d.y = 0f;
                // the one you are facing wins over one at your elbow (as SA locks a punch to who you face): distance
                // counts more the further off your line they stand
                float dot = Vector3.Dot(d.normalized, forward), score = d.magnitude * (2f - dot);
                if (d.magnitude < reach && dot > 0.3f && score < bestDist)
                {
                    bestDist = score;
                    best = p;
                }
            }
            return best;
        }

        public void Clear()
        {
            foreach (Pedestrian p in All)
                if (p != null) Destroy(p.gameObject);
            All.Clear();
        }
    }

    public class Pedestrian : MonoBehaviour
    {
        public enum Mood { Calm, Nervous, Aggressive }
        public enum State { Walk, Flee, Attack, Dead }

        public Mood mood;
        public State state { get; private set; }
        /// <summary>The standing height this person was made at, in metres.</summary>
        public float targetHeight;
        /// <summary>A woman: her body model, and her voice (the "F" voice banks).</summary>
        public bool female;
        public string LastLine { get; private set; }
        float m_nextLine;
        static float s_nextScream, s_nextChatter;
        /// <summary>Lines spoken by people on the street (chatter, insults, screams), for tests.</summary>
        public static int LinesSpoken { get; private set; }

        /// <summary>Says a line from a voice bank in this person's voice, from their head.</summary>
        public bool Say(string bank, bool force = false)
        {
            if (!Sfx.Ready || (!force && Time.time < m_nextLine))
                return false;
            m_nextLine = Time.time + 2f;
            string id = female && bank != "Voice/Grunt" && bank != "Voice/Panic" ? bank + "F" : bank;
            LastLine = id;
            LinesSpoken++;
            Sfx.PlayAt(id, transform.position + Vector3.up * 1.6f, 0.85f);
            return true;
        }
        public float health = 100f;
        public bool Dead => state == State.Dead;
        public float Walked { get; private set; }

        Pedestrians m_owner;
        Animation m_anim;
        string m_walk, m_run, m_idle, m_punch, m_death, m_playing;
        int m_bx, m_bz, m_from, m_to, m_dir;
        float m_lane, m_speed, m_stateUntil, m_nextPunch, m_pause, m_deadAt;
        bool m_jogger;
        /// <summary>Out for a run (plays the run cycle while walking its route).</summary>
        public bool Jogger => m_jogger;

        static readonly int[] Sx = { -1, 1, 1, -1 }, Sz = { -1, -1, 1, 1 };

        // ---- company and loitering, as on SA's busy pavements ----
        Pedestrian m_leader;
        float m_side, m_back, m_along;
        /// <summary>Who this person is walking with (null when alone).</summary>
        public Pedestrian Leader => m_leader;
        /// <summary>Standing still a while (window shopping, waiting), not walking.</summary>
        public bool Loitering => m_pause > 0f && m_leader == null;

        public void StartJogging()
        {
            m_jogger = true; m_leader = null; m_pause = 0f;
            m_speed = Random.Range(3.0f, 3.6f);
        }

        /// <summary>Walks alongside a friend: beside or a step behind them, at their pace, stopping when they stop.</summary>
        public void Join(Pedestrian leader, float side, float back)
        {
            m_bx = leader.m_bx; m_bz = leader.m_bz; m_from = leader.m_from; m_to = leader.m_to; m_dir = leader.m_dir; m_lane = leader.m_lane;
            m_leader = leader; m_side = side; m_back = back;
            m_jogger = false;
            m_speed = leader.m_speed;
            transform.SetPositionAndRotation(leader.transform.position + leader.transform.right * side - leader.transform.forward * back, leader.transform.rotation);
            state = State.Walk;
        }

        /// <summary>Stands at the shopfront side of the pavement for a while, looking in the window or out at the street.</summary>
        public void Loiter(float seconds)
        {
            m_jogger = false;
            m_lane = 24.3f + Random.Range(-0.2f, 0.2f);
            Vector3 a = Corner(m_bx, m_bz, m_from), b = Corner(m_bx, m_bz, m_to);
            transform.position = Vector3.Lerp(a, b, m_along);
            Vector3 c = CityBuilder.BlockOrigin(m_bx, m_bz) + new Vector3(CityBuilder.BlockSize * 0.5f, 0f, CityBuilder.BlockSize * 0.5f);
            Vector3 toShop = c - transform.position; toShop.y = 0f;
            Vector3 along = (b - a).normalized;
            // half look in the window, half lean back against it watching the street
            Vector3 face = Random.value < 0.5f ? toShop.normalized : -toShop.normalized;
            transform.rotation = Quaternion.LookRotation(Vector3.Slerp(face, along, 0.2f));
            m_pause = seconds;
            Play(m_idle, 1f);
        }

        public void Init(Pedestrians owner, Animation anim)
        {
            m_owner = owner;
            m_anim = anim;
            if (anim != null)
            {
                // always animate, as San Andreas does: no frozen pose when someone walks into view, and the
                // walk cycle stays in step with how far they have moved
                anim.cullingType = AnimationCullingType.AlwaysAnimate;
                foreach (AnimationState s in anim)
                {
                    string n = s.name.ToLowerInvariant();
                    if (n.Contains("walk")) m_walk = s.name;
                    else if (n.Contains("run")) m_run = s.name;
                    else if (n.Contains("idle") && !n.Contains("sit") && (m_idle == null || n == "idle")) m_idle = s.name;   // standing, not SitIdle
                    else if (n.Contains("punch")) m_punch = s.name;
                    else if (n.Contains("death")) m_death = s.name;
                    s.wrapMode = n.Contains("death") ? WrapMode.ClampForever : WrapMode.Loop;
                }
                anim.playAutomatically = false;
            }

            float roll = Random.value;
            mood = roll < 0.5f ? Mood.Calm : roll < 0.8f ? Mood.Nervous : Mood.Aggressive;
            m_jogger = Random.value < 0.12f;
            m_speed = m_jogger ? Random.Range(3.0f, 3.6f) : Random.Range(1.2f, 1.8f);
        }

        bool m_station; Vector3 m_stPos; float m_stYaw, m_stRate = 1f; string m_stClip;
        public bool Stationed => m_station;
        public string StationClip => m_stClip;
        /// <summary>Holds this person at a gym station doing an activity: "run" (on a treadmill belt at speed), "punch", or "rest".</summary>
        public void Station(Vector3 pos, float yaw, string act, float speed)
        {
            m_station = true; m_stPos = pos; m_stYaw = yaw;
            m_stClip = act == "run" ? m_run : act == "punch" ? (m_punch ?? m_idle) : m_idle;
            m_stRate = act == "run" ? Rate(true, speed, 1f) : act == "punch" ? 0.9f : 1f;
            transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
        }

        float m_walkNat, m_runNat;
        /// <summary>World speeds the walk and run clips carry this body at clip speed 1 (0 if unknown).</summary>
        public void SetGait(float walk, float run) { m_walkNat = walk; m_runNat = run; }
        public float WalkClipSpeed => m_walkNat;
        public string IdleClip => m_idle;
        public float RunClipSpeed => m_runNat;
        /// <summary>The bones the street checks look at.</summary>
        public Transform Bone(string name) => Pedestrians.FindBone(transform, name);

        // ---- run-cycle calibration against foot slip. The run clip's stride is a model reading and is a few percent
        // off (the men's jog slid at 0.36 of body speed); a planted foot should stand still. Every runner measures how
        // fast its lower foot slides relative to its body over short windows, and the clip-rate trim that slides least
        // is kept per body type (men's run, women's run) and shared, so the whole crowd settles on it.
        // (A feedback version that nudged the rate by the foot's signed creep counted flight frames and ran away: 0.63.)
        Transform m_footBoneL, m_footBoneR;
        Vector3 m_lastFootL, m_lastFootR, m_lastBodyT;
        bool m_footSeeded;
        float m_runTrim = 1f, m_windowT;
        readonly List<float> m_slip = new List<float>();
        static readonly Dictionary<bool, float> s_bestTrim = new Dictionary<bool, float>(), s_bestSlip = new Dictionary<bool, float>();
        static readonly Dictionary<bool, int> s_trials = new Dictionary<bool, int>();
        /// <summary>The shared run-clip trim for men (false) or women (true), and the slip it measured.</summary>
        public static float RunTrim(bool woman) => s_bestTrim.TryGetValue(woman, out float t) ? t : 1f;
        public static float RunSlip(bool woman) => s_bestSlip.TryGetValue(woman, out float s) ? s : -1f;
        public float CurrentRunTrim => m_runTrim;
        Vector3 m_footLocalL, m_footLocalR; bool m_footLocalSeeded;
        void TrimRunToFeet(float speed, float dt)
        {
            if (m_footBoneL == null) { m_footBoneL = Bone("LeftFoot"); m_footBoneR = Bone("RightFoot"); m_footSeeded = false; }
            if (m_footBoneL == null || m_footBoneR == null || dt <= 0f) return;
            Vector3 l = m_footBoneL.position, r = m_footBoneR.position, body = transform.position;
            if (!m_footSeeded) { m_runTrim = RunTrim(female); m_windowT = 0f; m_slip.Clear(); }
            else
            {
                Vector3 bv = (body - m_lastBodyT) / dt; bv.y = 0f;
                Vector3 fv = (l.y < r.y ? l - m_lastFootL : r - m_lastFootR) / dt; fv.y = 0f;
                if (bv.magnitude > 0.5f && bv.magnitude < 8f) m_slip.Add(fv.magnitude / bv.magnitude);
                m_windowT += dt;
                if (m_windowT > 0.8f && m_slip.Count >= 20)
                {
                    m_slip.Sort();
                    float med = m_slip[m_slip.Count / 2];
                    float best = RunTrim(female), bestSlip = s_bestSlip.TryGetValue(female, out float bs) ? bs : 99f;
                    if (Mathf.Abs(m_runTrim - best) < 1e-4f) s_bestSlip[female] = bestSlip > 50f ? med : Mathf.Lerp(bestSlip, med, 0.3f);
                    else if (med < bestSlip - 0.004f) { s_bestTrim[female] = m_runTrim; s_bestSlip[female] = med; }
                    // next window: the best so far, or a trial either side of it (steps narrow as trials add up)
                    int n = s_trials.TryGetValue(female, out int tn) ? tn : 0; s_trials[female] = n + 1;
                    float step = Mathf.Lerp(0.08f, 0.02f, Mathf.Clamp01(n / 30f));
                    best = RunTrim(female);
                    // mostly the best so far, now and then a trial either side; after 40 windows everyone keeps the best
                    // (body16's watched jogger was mid-trial at 0.93 and slid 0.39 while the best, 1.02, slid 0.27)
                    float roll = n >= 40 ? 0f : Random.value;
                    m_runTrim = Mathf.Clamp(roll < 0.6f ? best : best + (roll < 0.8f ? -step : step), 0.7f, 1.4f);
                    m_windowT = 0f; m_slip.Clear();
                }
            }
            m_lastFootL = l; m_lastFootR = r; m_lastBodyT = body; m_footSeeded = true;
        }



        /// <summary>Clip speed that makes the feet keep pace with the ground at this travel speed.</summary>
        float Rate(bool run, float speed, float fallback)
        {
            float nat = run ? m_runNat : m_walkNat;
            return nat > 0.2f ? Mathf.Clamp(speed / nat, 0.2f, 2.2f) : fallback;
        }

        Vector3 Corner(int bx, int bz, int k)
        {
            Vector3 c = CityBuilder.BlockOrigin(bx, bz) + new Vector3(CityBuilder.BlockSize * 0.5f, 0f, CityBuilder.BlockSize * 0.5f);
            bool park = bx == CityBuilder.Blocks / 2 && bz == CityBuilder.Blocks / 2;
            float e = park ? 28.6f : m_lane;
            return new Vector3(c.x + Sx[k] * e, CityBuilder.CurbHeight, c.z + Sz[k] * e);
        }

        public void SetRoute(int bx, int bz, int from, int dir, float along)
        {
            m_bx = bx; m_bz = bz; m_dir = dir;
            m_from = from;
            m_to = ((from + dir) % 4 + 4) % 4;
            m_lane = 25.5f + Random.Range(-0.4f, 0.6f);
            m_leader = null; m_pause = 0f;
            Vector3 a = Corner(bx, bz, m_from), b = Corner(bx, bz, m_to);
            transform.position = Vector3.Lerp(a, b, along);
            m_along = along;
            transform.rotation = Quaternion.LookRotation((b - a).normalized);
            state = State.Walk;
            health = 100f;
            GetComponent<Collider>().enabled = true;
            Play(m_jogger ? m_run : m_walk, Rate(m_jogger, m_speed, 1f));
        }

        void Play(string clip, float speed)
        {
            if (m_anim == null || string.IsNullOrEmpty(clip))
                return;
            m_anim[clip].speed = speed;
            if (m_playing == clip)
                return;
            m_playing = clip;
            m_anim.CrossFade(clip, 0.15f);
        }

        void Update()
        {
            Game game = Game.Instance;
            if (game == null || m_owner == null)
                return;
            PlayerController player = game.Player;
            float dt = Time.deltaTime;

            if (state == State.Dead)
            {
                if (Time.time - m_deadAt > 18f)
                    m_owner.Place(this, player.transform.position);
                return;
            }

            // out of sight: no animation work
            float toPlayer = Vector3.Distance(transform.position, player.transform.position);
            if (m_anim != null)
                m_anim.enabled = toPlayer < 110f;

            if (m_station)
            {
                // a gym-goer at their machine: held on the spot, working out (running on a belt, hitting the bag, resting)
                transform.SetPositionAndRotation(m_stPos, Quaternion.Euler(0f, m_stYaw, 0f));
                Play(m_stClip ?? m_idle, m_stRate);
                return;
            }

            if (m_owner.frozen)
            {
                Play(m_idle, 1f);
                return;
            }

            StruckByCars(player);
            if (state == State.Dead)
                return;

            if (Embracing)
            {
                Face(m_partner.position, dt);
                Play(m_idle, 1f);
                return;
            }

            // women notice an appealing player walking or cruising slowly by
            if (female && state == State.Walk && toPlayer < 6f && Time.time >= m_nextReact && Time.time >= s_nextChatter
                && (player.CurrentCar == null || Mathf.Abs(player.CurrentCar.Speed) < 6f) && game.Life != null)
            {
                m_nextReact = Time.time + 25f;
                if (NoticePlayer(player, game.Life.Appeal, Random.value) >= Interest.Compliment)
                    s_nextChatter = Time.time + Random.Range(7f, 15f);
            }

            // a sprinting player barging into someone
            if (state == State.Walk && player.CurrentCar == null && toPlayer < 0.75f && GameInput.Sprint)
            {
                Say(mood == Mood.Aggressive ? "Voice/Insult" : "Voice/Hey");
                React(player.transform.position, false);
            }

            // street life: someone mutters as you pass, or yells at a car that nearly hits them
            if (state == State.Walk && toPlayer < 7f && Time.time >= s_nextChatter && player.CurrentCar == null)
            {
                s_nextChatter = Time.time + Random.Range(7f, 15f);
                Say("Voice/Chatter");
            }
            if (state == State.Walk && player.CurrentCar != null && toPlayer < 5f && Mathf.Abs(player.CurrentCar.Speed) > 9f)
                Say(Random.value < 0.6f ? "Voice/Insult" : "Voice/Hey");

            if (state != State.Walk && Time.time > m_stateUntil)
                state = State.Walk;

            if (state == State.Attack)
            {
                if (player.CurrentCar != null || toPlayer > 30f)
                {
                    state = State.Walk;
                }
                else if (toPlayer > 1.25f)
                {
                    MoveTowards(player.transform.position, 4.6f, dt);
                    Play(m_run, Rate(true, 4.6f, 1.25f));
                    return;
                }
                else
                {
                    Face(player.transform.position, dt);
                    Play(m_punch, 1.3f);
                    if (Time.time >= m_nextPunch)
                    {
                        m_nextPunch = Time.time + 0.9f;
                        player.health -= 6f;
                        Sfx.PlayAt("Melee/Whoosh", transform.position + Vector3.up * 1.3f, 0.5f);
                        Sfx.PlayAt("Melee/Hit", player.transform.position + Vector3.up * 1.3f, 0.8f);
                        if (Random.value < 0.3f) Say("Voice/Insult");
                    }
                    return;
                }
            }

            // walking with a friend: keep beside them
            if (m_leader != null)
            {
                Pedestrian l = m_leader;
                Vector3 gap = Vector3.zero;
                if (l != null) { gap = l.transform.position + l.transform.right * m_side - l.transform.forward * m_back - transform.position; gap.y = 0f; }
                if (l == null || l.Dead || l.state != State.Walk || gap.magnitude > 6f)
                {
                    m_leader = null;   // lost them: carry on alone along the same block
                }
                else
                {
                    if (l.m_pause > 0f && gap.magnitude < 0.5f)
                    {
                        Face(transform.position + l.transform.forward, dt);
                        Play(m_idle, 1f);
                        return;
                    }
                    float pace = Mathf.Clamp(l.m_speed + gap.magnitude * 1.2f, 0.6f, l.m_speed * 1.4f + 0.2f);
                    Vector3 pos = transform.position, step = gap.magnitude > 0.05f ? gap.normalized * Mathf.Min(gap.magnitude, pace * dt) : Vector3.zero;
                    pos += step;
                    pos.y = Mathf.MoveTowards(pos.y, l.transform.position.y, dt * 2f);
                    transform.position = pos;
                    Walked += step.magnitude;
                    Face(transform.position + (gap.magnitude > 0.3f ? gap : l.transform.forward), dt);
                    m_bx = l.m_bx; m_bz = l.m_bz; m_from = l.m_from; m_to = l.m_to; m_dir = l.m_dir;
                    Play(m_walk, Rate(false, Mathf.Max(0.6f, step.magnitude / Mathf.Max(1e-4f, dt)), 1f));
                    return;
                }
            }

            // now and then someone stops for a moment
            if (m_pause > 0f)
            {
                m_pause -= dt;
                Play(m_idle, 1f);
                return;
            }
            if (state == State.Walk && !m_jogger && Random.value < dt * 0.02f)
                m_pause = Random.Range(2f, 6f);

            bool fleeing = state == State.Flee;
            float speed = fleeing ? 4.8f : m_speed;
            Vector3 goal = Corner(m_bx, m_bz, m_to);
            goal.y = transform.position.y;
            // a jogger's body travels with the planted foot (root motion read off the clip): during contact the body moves as
            // far as that foot sweeps back under it, so the foot stays put on the pavement; in the air it carries on at the
            // set pace. A constant pace on a run cycle (whose push-off speeds up and slows down) left the man's feet skating
            // (body16-18 median slip 0.37-0.42 even at the best clip-speed trim)
            float moveSpeed = speed;
            if (m_jogger && !fleeing && m_footBoneL != null && m_footBoneR != null)
            {
                Vector3 lL = transform.InverseTransformPoint(m_footBoneL.position), lR = transform.InverseTransformPoint(m_footBoneR.position);
                if (m_footLocalSeeded && dt > 0f)
                {
                    bool leftDown = m_footBoneL.position.y < m_footBoneR.position.y;
                    float sweep = ((leftDown ? m_footLocalL.z - lL.z : m_footLocalR.z - lR.z)) * transform.lossyScale.z / dt;
                    if (sweep > 0.4f * speed && sweep < 2f * speed) moveSpeed = Mathf.Lerp(speed, sweep, 0.85f);
                }
                m_footLocalL = lL; m_footLocalR = lR; m_footLocalSeeded = true;
            }
            else m_footLocalSeeded = false;
            if (MoveTowards(goal, moveSpeed, dt))
                NextCorner();
            if (!fleeing) StepAroundHugs(dt);
            bool running = fleeing || m_jogger;
            Play(running ? m_run : m_walk, Rate(running, speed, fleeing ? 1.3f : (m_jogger ? 1f : m_speed / 1.5f)) * (running ? m_runTrim : 1f));
            if (running) TrimRunToFeet(speed, dt);
            else if (!running) m_footSeeded = false;
        }

        void NextCorner()
        {
            int travelX = Sx[m_to] - Sx[m_from], travelZ = Sz[m_to] - Sz[m_from];
            int nbx = m_bx + (travelX != 0 ? (int)Mathf.Sign(travelX) : 0), nbz = m_bz + (travelZ != 0 ? (int)Mathf.Sign(travelZ) : 0);
            bool canCross = nbx >= 0 && nbz >= 0 && nbx < CityBuilder.Blocks && nbz < CityBuilder.Blocks;

            if (canCross && Random.value < 0.3f)
            {
                // straight over the road to the matching corner of the next block
                int oldFrom = m_from;
                m_bx = nbx; m_bz = nbz;
                m_to = oldFrom;
                m_from = ((oldFrom - m_dir) % 4 + 4) % 4;
            }
            else
            {
                m_from = m_to;
                m_to = ((m_to + m_dir) % 4 + 4) % 4;
            }
        }

        /// <summary>
        /// People walk round a couple in a hug instead of through them (body14 had a passer-by walk straight through):
        /// a hug in the walker's path within 3.5 m pushes them sideways to pass at least 1.1 m from its middle.
        /// </summary>
        void StepAroundHugs(float dt)
        {
            if (m_owner == null) return;
            Vector3 pos = transform.position, fwd = transform.forward; fwd.y = 0f;
            if (fwd.sqrMagnitude < 1e-4f) return;
            fwd.Normalize();
            Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);
            foreach (Pedestrian h in m_owner.All)
            {
                if (h == null || h == this || !h.Embracing || h.m_partner == null) continue;
                Vector3 c = (h.transform.position + h.m_partner.position) * 0.5f - pos; c.y = 0f;
                float ahead = Vector3.Dot(c, fwd), side = Vector3.Dot(c, right);
                if (ahead < -0.6f || ahead > 3.5f || Mathf.Abs(side) > 1.1f) continue;
                float push = (1.1f - Mathf.Abs(side)) * Mathf.Clamp01(1.4f - ahead / 3.5f) * 3f;
                pos -= right * (side >= 0f ? 1f : -1f) * Mathf.Min(push * dt, 0.08f);
            }
            transform.position = pos;
        }
        /// <summary>How far a point is from the middle of the nearest couple in a hug (99 if none).</summary>
        public static float NearestHug(Pedestrians owner, Vector3 at)
        {
            float best = 99f;
            foreach (Pedestrian h in owner.All)
            {
                if (h == null || !h.Embracing || h.m_partner == null) continue;
                Vector3 c = (h.transform.position + h.m_partner.position) * 0.5f - at; c.y = 0f;
                best = Mathf.Min(best, c.magnitude);
            }
            return best;
        }

        /// <summary>Walks toward a point. Returns true on arrival.</summary>
        bool MoveTowards(Vector3 goal, float speed, float dt)
        {
            Vector3 pos = transform.position;
            Vector3 flat = goal - pos;
            flat.y = 0f;
            float distance = flat.magnitude;
            if (distance < 0.35f)
                return true;

            float step = Mathf.Min(distance, speed * dt);
            pos += flat / distance * step;
            Walked += step;

            // up on the pavement inside a block, down on the road between blocks
            float span = CityBuilder.BlockSize + CityBuilder.RoadWidth;
            Vector3 origin = CityBuilder.BlockOrigin(0, 0);
            bool onBlock = Mathf.Repeat(pos.x - origin.x, span) < CityBuilder.BlockSize && Mathf.Repeat(pos.z - origin.z, span) < CityBuilder.BlockSize;
            pos.y = Mathf.MoveTowards(pos.y, onBlock ? CityBuilder.CurbHeight : 0.02f, dt * 2f);
            transform.position = pos;
            Face(goal, dt);
            return false;
        }

        void Face(Vector3 point, float dt)
        {
            Vector3 flat = point - transform.position;
            flat.y = 0f;
            if (flat.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(flat), 540f * dt);
        }

        void StruckByCars(PlayerController player)
        {
            foreach (Car car in Car.All)
            {
                if (car.Body == null)
                    continue;
                Vector3 v = car.Body.linearVelocity;
                if (v.sqrMagnitude < 16f)
                    continue;
                Vector3 d = transform.position - car.transform.position;
                if (Mathf.Abs(d.y) > 2f || new Vector2(d.x, d.z).magnitude > 1.9f)
                    continue;

                PlayerState driver = PlayerState.Of(car);
                if (driver != null)
                    driver.AddHeat("Ran someone over", 1, 5f);
                Die(driver);
                m_owner.Alarm(transform.position, 25f);
                return;
            }
        }

        /// <summary>Gunfire or violence nearby.</summary>
        public void Frighten(Vector3 from)
        {
            if (Dead)
                return;
            m_pause = 0f;
            if (mood == Mood.Aggressive && Vector3.Distance(Game.Instance.Player.transform.position, transform.position) < 22f)
            {
                state = State.Attack;
                m_stateUntil = Time.time + 12f;
                return;
            }

            // run along the pavement, away from the trouble, screaming (not everyone at once)
            if (state != State.Flee && Time.time >= s_nextScream && Vector3.Distance(Game.Instance.Player.transform.position, transform.position) < 40f)
            {
                s_nextScream = Time.time + Random.Range(0.6f, 1.4f);
                Say(Random.value < 0.6f ? "Voice/Scream" : "Voice/Flee");
            }
            state = State.Flee;
            m_stateUntil = Time.time + Random.Range(7f, 11f);
            Vector3 ahead = Corner(m_bx, m_bz, m_to), behind = Corner(m_bx, m_bz, m_from);
            if (Vector3.Distance(behind, from) > Vector3.Distance(ahead, from) + 4f)
            {
                int t = m_to; m_to = m_from; m_from = t;
                m_dir = -m_dir;
            }
        }

        /// <summary>How this person takes being pushed or hit by the player.</summary>
        // ---------- sex appeal: how women on the street take to the player ----------

        public enum Interest { None, Glance, Compliment, Diss }
        public Interest LastReaction { get; private set; }
        public static int Glances { get; private set; }
        public static int Compliments { get; private set; }
        public static int Disses { get; private set; }
        float m_nextReact, m_glanceUntil, m_embraceUntil;
        Transform m_partner;
        /// <summary>In someone's arms right now (a hug or a kiss).</summary>
        public bool Embracing => Time.time < m_embraceUntil && m_partner != null;

        /// <summary>
        /// What a woman does as an appealing (or not) player passes: high appeal turns heads and draws compliments,
        /// low appeal draws put-downs. roll is 0..1 (random in play, fixed in tests).
        /// </summary>
        public static Interest ReactionFor(float appeal, float roll)
        {
            if (appeal >= 60f) return roll < Mathf.Lerp(0.35f, 0.9f, (appeal - 60f) / 40f) ? Interest.Compliment : Interest.Glance;
            if (appeal < 30f) return roll < Mathf.Lerp(0.6f, 0.15f, appeal / 30f) ? Interest.Diss : Interest.None;
            return roll < (appeal - 30f) / 30f * 0.6f ? Interest.Glance : Interest.None;
        }

        /// <summary>How likely she is to say yes to the player's advances, 0..1, from appeal and her temperament.</summary>
        public float Willingness(float appeal)
        {
            float t = Mathf.Clamp01((appeal - 35f) / 45f);
            return t * (mood == Mood.Calm ? 1f : mood == Mood.Nervous ? 0.75f : 0.55f);
        }

        /// <summary>Reacts to the player passing by (women only). Returns the reaction.</summary>
        public Interest NoticePlayer(PlayerController player, float appeal, float roll)
        {
            if (!female || Dead || state != State.Walk)
                return Interest.None;
            Interest r = ReactionFor(appeal, roll);
            LastReaction = r;
            switch (r)
            {
                case Interest.Glance: Glances++; m_glanceUntil = Time.time + 2.5f; m_partner = player.transform; break;
                case Interest.Compliment:
                    Compliments++; m_glanceUntil = Time.time + 3f; m_partner = player.transform;
                    LinesSpoken++; LastLine = "Voice/ComplimentF";
                    Sfx.PlayAt("Voice/ComplimentF", transform.position + Vector3.up * 1.6f, 0.85f);
                    break;
                case Interest.Diss:
                    Disses++; m_glanceUntil = Time.time + 1.5f; m_partner = player.transform;
                    LinesSpoken++; LastLine = "Voice/DissF";
                    Sfx.PlayAt("Voice/DissF", transform.position + Vector3.up * 1.6f, 0.85f);
                    break;
            }
            return r;
        }

        /// <summary>Holds her still in the player's arms for a while: she faces them, arms round them, head tilted in.</summary>
        public void Embrace(Transform partner, float seconds)
        {
            m_partner = partner;
            m_embraceUntil = Time.time + seconds;
            m_pause = 0f;
            m_leader = null;   // she stays in the hug, not trailing after the friend she was walking with
            Play(m_idle, 1f);
        }

        public void EndEmbrace() { m_embraceUntil = 0f; }

        /// <summary>A line in her voice from one of the reaction banks (Voice/AcceptF, Voice/RefuseF, ...).</summary>
        public void SayLine(string id)
        {
            LinesSpoken++;
            LastLine = id;
            Sfx.PlayAt(id, transform.position + Vector3.up * 1.6f, 0.9f);
        }

        Transform m_head, m_armL, m_armR, m_foreL, m_foreR, m_handL, m_handR;

        void LateUpdate()
        {
            if (Dead || m_partner == null || (!Embracing && Time.time >= m_glanceUntil))
                return;
            if (m_head == null)
            {
                m_head = Bone("Head"); m_armL = Bone("LeftArm"); m_armR = Bone("RightArm");
                m_foreL = Bone("LeftForeArm"); m_foreR = Bone("RightForeArm"); m_handL = Bone("LeftHand"); m_handR = Bone("RightHand");
            }
            Vector3 partnerHead = m_partner.position + Vector3.up * 1.6f;
            if (m_head != null)
            {
                // turn the head toward them (no more than 70 degrees off the body's facing)
                Vector3 look = partnerHead - m_head.position;
                Vector3 flat = Vector3.ProjectOnPlane(look, Vector3.up);
                if (Vector3.Angle(transform.forward, flat) < 70f || Embracing)
                {
                    Vector3 headUp = m_head.up;
                    Quaternion turn = Quaternion.FromToRotation(Vector3.ProjectOnPlane(transform.forward, Vector3.up), flat);
                    m_head.rotation = Quaternion.Slerp(m_head.rotation, turn * m_head.rotation, Embracing ? 1f : 0.8f);
                }
            }
            if (!Embracing)
                return;
            // arms up round the partner's shoulders: aim each upper arm at their shoulder blade, forearm across their back
            Vector3 back = m_partner.position + Vector3.up * 1.35f - m_partner.forward * 0.12f;
            Aim(m_armL, m_foreL, back + m_partner.right * 0.18f);
            Aim(m_armR, m_foreR, back - m_partner.right * 0.18f);
            Aim(m_foreL, m_handL, back - m_partner.right * 0.05f);
            Aim(m_foreR, m_handR, back + m_partner.right * 0.05f);
        }

        static void Aim(Transform bone, Transform child, Vector3 target)
        {
            if (bone == null || child == null) return;
            Vector3 now = child.position - bone.position, want = target - bone.position;
            if (now.sqrMagnitude < 1e-6f || want.sqrMagnitude < 1e-6f) return;
            bone.rotation = Quaternion.FromToRotation(now, want) * bone.rotation;
        }

        /// <summary>Hand to the partner's back, in metres (for tests: the hug really reaches round them).</summary>
        public float HugReach
        {
            get
            {
                if (m_handL == null || m_partner == null) return 99f;
                Vector3 back = m_partner.position + Vector3.up * 1.35f;
                return Mathf.Min(Vector3.Distance(m_handL.position, back), Vector3.Distance(m_handR.position, back));
            }
        }

        void React(Vector3 from, bool hurt)
        {
            m_pause = 0f;
            if (mood == Mood.Aggressive || (mood == Mood.Calm && hurt && health > 60f && Random.value < 0.35f))
            {
                Say("Voice/Insult");
                state = State.Attack;
                m_stateUntil = Time.time + 12f;
            }
            else if (mood == Mood.Nervous || hurt)
            {
                Frighten(from);
            }
        }

        /// <summary>Hurts this person. byPlayer: a player did it, the attacker if known (else the local player).</summary>
        public void Damage(float amount, bool byPlayer, PlayerState attacker = null)
        {
            if (Dead)
                return;
            PlayerState by = !byPlayer ? null : attacker != null ? attacker : PlayerState.Local;
            health -= amount;
            if (health <= 0f)
            {
                if (by != null)
                    by.AddHeat("Killed someone", 1, 4f);
                Die(by);
            }
            else
            {
                if (by != null)
                    by.AddHeat("Assault", 1, 25f);
                Say("Voice/Pain", true);
                React(Game.Instance.Player.transform.position, true);
            }
        }

        void Die(PlayerState byPlayer)
        {
            state = State.Dead;
            m_deadAt = Time.time;
            Say("Voice/Pain", true);
            Sfx.PlayAt("Melee/BodyFall", transform.position, 0.8f);
            health = 0f;
            GetComponent<Collider>().enabled = false;
            if (m_anim != null) m_anim.enabled = true;
            m_playing = null;
            Play(m_death, 1f);
            m_owner.NoteKilled();

            if (byPlayer != null)
            {
                int cash = Random.Range(15, 140);
                byPlayer.Earn(cash);
                if (byPlayer == PlayerState.Local)
                    Game.Instance.Hud.Toast("Picked up $" + cash, 2.5f);
            }
        }
    }
}
