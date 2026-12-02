using System.Collections.Generic;
using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// People on the pavements. Each walks a circuit of a city block and sometimes crosses the road
    /// to the next one. Each has a temperament that decides how they react to bumps, punches,
    /// gunfire and cars. The bodies are Quaternius's Ultimate Modular Men and Women (CC0): several
    /// body types and outfits, with skin and hair tones mixed for variety, all on the shared Humanoid
    /// animations (see CharacterKit).
    /// </summary>
    public class Pedestrians : MonoBehaviour
    {
        public static Pedestrians Instance { get; private set; }

        public readonly List<Pedestrian> All = new List<Pedestrian>();
        /// <summary>How many people to keep around; below zero, follow the density setting (see Density).</summary>
        public int target = -1;
        /// <summary>The number the streets are filling towards right now.</summary>
        public int TargetNow { get; private set; }
        /// <summary>Bodies ever built, and how many are waiting in the pool. Nobody is ever destroyed:
        /// people who leave the ring go back in the pool and come out again somewhere else.</summary>
        public int Created { get; private set; }
        public int Pooled => m_pool.Count;
        public int Recycled { get; private set; }
        readonly Stack<Pedestrian> m_pool = new Stack<Pedestrian>();
        readonly List<Vector3> m_centres = new List<Vector3>();
        /// <summary>Tests keep the streets empty until they ask for people.</summary>
        public bool frozen;
        public bool Ready { get; private set; }
        public int Killed { get; private set; }
        public string ClipNames { get; private set; } = "";

        GameObject[] m_variants = new GameObject[0];
        float[] m_heights = new float[0];
        int m_spawned;
        float m_nextSpawn;
        /// <summary>How many different people models there are to choose from.</summary>
        public int VariantCount => m_variants.Length;

        void Awake()
        {
            Instance = this;
            GameObject[] all = Resources.LoadAll<GameObject>(CharacterKit.CrowdFolder);
            System.Array.Sort(all, (a, b) => string.CompareOrdinal(a.name, b.name));
            RuntimeAnimatorController controller = CharacterKit.Controller;
            if (all.Length == 0 || controller == null)
            {
                Debug.LogError("PEOPLE no crowd models or animator controller in Resources/" + CharacterKit.CrowdFolder);
                return;
            }

            // measure each body standing in its rest pose
            m_variants = all;
            m_heights = new float[all.Length];
            for (int i = 0; i < all.Length; i++)
            {
                GameObject probe = Instantiate(all[i], Vector3.zero, Quaternion.identity);
                Animator a = probe.GetComponent<Animator>();
                m_heights[i] = CharacterKit.Height(a);
                DestroyImmediate(probe);
            }

            var names = new List<string>();
            foreach (AnimationClip clip in controller.animationClips)
                if (clip != null && !names.Contains(clip.name)) names.Add(clip.name);
            ClipNames = string.Join(", ", names);
            Ready = names.Count >= 3;
            Debug.Log($"PEOPLE variants={all.Length} heights={string.Join("/", System.Array.ConvertAll(m_heights, h => h.ToString("F2")))} clips={ClipNames}");
        }

        void Update()
        {
            Game game = Game.Instance;
            if (!Ready || frozen || game == null || game.Player == null || !Density.HostSpawns)
                return;

            Density.Centres(m_centres);
            All.RemoveAll(p => p == null);
            TargetNow = target >= 0 ? target : Density.Total(m_centres, Density.PeopleNear);

            // people who have left the ring (or lie dead long enough) go back in the pool; with too many
            // about (night falling, density lowered), the furthest unseen ones go first
            int excess = All.Count - TargetNow;
            for (int i = All.Count - 1; i >= 0; i--)
            {
                Pedestrian p = All[i];
                float d = Density.Nearest(m_centres, p.transform.position);
                bool gone = p.Dead ? p.DeadFor > 18f && (d > 40f || !Density.InView(p.transform.position))
                    : d > Density.PeopleDespawn || (d > Density.PeopleUnseen && !Density.InView(p.transform.position))
                    || (excess > 0 && d > 60f && !Density.InView(p.transform.position));
                if (gone)
                {
                    Despawn(p);
                    excess--;
                }
            }

            // fill up quickly when the street is empty (a new game, a teleport), steadily otherwise
            int missing = TargetNow - All.Count;
            if (missing > 0 && Time.time >= m_nextSpawn)
            {
                m_nextSpawn = Time.time + (missing > 15 ? 0f : 0.12f);
                for (int n = Mathf.Min(missing, missing > 15 ? 4 : 1); n > 0; n--)
                    Spawn(m_centres[Random.Range(0, m_centres.Count)]);
            }
        }

        // one overlap query per moving car, not a pedestrian × cars scan (DMG-09, audit M12)
        static readonly Collider[] s_carHits = new Collider[48];
        public const float CarHitMinClosing = 5f;

        void LateUpdate()
        {
            if (!Ready || Game.Instance == null)
                return;
            HitByCars();
        }

        /// <summary>
        /// A car only hurts someone it actually meets, moving toward them. A near miss or a wall
        /// in between does no damage; a light bump knocks them down, a heavy one can kill.
        /// </summary>
        void HitByCars()
        {
            for (int i = 0; i < Car.All.Count; i++)
            {
                Car car = Car.All[i];
                if (car == null || car.Body == null)
                    continue;
                Vector3 velocity = car.Body.linearVelocity;
                if (velocity.sqrMagnitude < CarHitMinClosing * CarHitMinClosing)
                    continue;

                BoxCollider box = car.GetComponent<BoxCollider>();
                if (box == null)
                    continue;
                Vector3 centre = car.transform.TransformPoint(box.center);
                // a thin skin so a flush bumper still counts, not wide enough to catch a near miss
                Vector3 half = box.size * 0.5f + new Vector3(0.08f, 0.08f, 0.08f);
                int n = Physics.OverlapBoxNonAlloc(centre, half, s_carHits, car.transform.rotation, ~0, QueryTriggerInteraction.Ignore);
                for (int h = 0; h < n; h++)
                {
                    Collider col = s_carHits[h];
                    if (col == null || col.transform == car.transform || col.transform.IsChildOf(car.transform))
                        continue;
                    Pedestrian ped = col.GetComponentInParent<Pedestrian>();
                    if (ped == null || ped.Dead || ped.Down)
                        continue;
                    ped.HitByCar(car, velocity);
                }
            }
        }

        void Despawn(Pedestrian p)
        {
            All.Remove(p);
            p.gameObject.SetActive(false);
            m_pool.Push(p);
            Recycled++;
        }

        void Spawn(Vector3 centre)
        {
            Pedestrian p = m_pool.Count > 0 ? m_pool.Pop() : Build();
            p.gameObject.SetActive(true);
            p.Revive();
            All.Add(p);
            Place(p, centre);
        }

        Pedestrian Build()
        {
            // take the models in turn, so the street always shows a mix
            int v = m_spawned++ % m_variants.Length;
            GameObject prefab = m_variants[v];
            var go = new GameObject("Pedestrian");
            var recolour = new Dictionary<string, Color>
            {
                { "Skin", CharacterKit.SkinTones[Random.Range(0, CharacterKit.SkinTones.Length)] },
            };
            Color hair = CharacterKit.HairTones[Random.Range(0, CharacterKit.HairTones.Length)];
            foreach (string h in new[] { "Hair", "Hair_Brown", "Hair_Blond", "Eyebrows", "Moustache" })
                recolour[h] = hair;
            Animator anim = CharacterKit.Spawn(prefab, go.transform, prefab.name, recolour);
            anim.cullingMode = AnimatorCullingMode.CullCompletely;
            float height = Random.Range(1.62f, 1.9f);
            go.transform.localScale = Vector3.one * (height / m_heights[v]);

            var capsule = go.AddComponent<CapsuleCollider>();
            float s = go.transform.localScale.y;
            capsule.height = height / s;
            capsule.radius = 0.3f / s;
            capsule.center = new Vector3(0f, height * 0.5f / s, 0f);
            capsule.direction = 1;
            var body = go.AddComponent<Rigidbody>();
            body.isKinematic = true;

            Pedestrian p = go.AddComponent<Pedestrian>();
            p.Init(this, anim, prefab.name);
            Created++;
            return p;
        }

        /// <summary>Puts a person on a pavement somewhere around the player, not too close.</summary>
        public void Place(Pedestrian p, Vector3 centre)
        {
            // the pavements of the district the player is in (or the nearest one with blocks)
            StreetGrid g = RoadNet.Nearest(centre, true) ?? RoadNet.Core;
            int cbx = g.BlockX(centre.x), cbz = g.BlockZ(centre.z);
            // big country blocks: one block either way is already far
            float pitch = Mathf.Max(1f, (g.Bounds.width / Mathf.Max(1, g.BlocksX) + g.Bounds.height / Mathf.Max(1, g.BlocksZ)) * 0.5f);
            int wide = pitch > 110f ? 1 : 2;

            for (int attempt = 0; attempt < 24; attempt++)
            {
                // mostly the blocks next to the player, so the streets close by look busy
                int reach = attempt < 14 && Random.value < 0.75f ? 1 : wide;
                int bx = Mathf.Clamp(cbx + Random.Range(-reach, reach + 1), 0, g.BlocksX - 1);
                int bz = Mathf.Clamp(cbz + Random.Range(-reach, reach + 1), 0, g.BlocksZ - 1);
                int from = Random.Range(0, 4), dir = Random.value < 0.5f ? 1 : -1;
                p.SetRoute(g, bx, bz, from, dir, Random.value);
                float d = Vector3.Distance(p.transform.position, centre);
                // in the ring, and out of sight unless far off (people don't pop up in front of you)
                bool hidden = d > 80f || !Density.InView(p.transform.position);
                if (d > Density.PeopleSpawnMin && d < Density.PeopleSpawnMax && (hidden || attempt > 16))
                    break;
            }
            // the hood: some of the people on its corners are gang members
            p.SetGang(g.gang && Random.value < 0.4f);
        }

        /// <summary>How many gang members are about.</summary>
        public int GangCount()
        {
            int n = 0;
            foreach (Pedestrian p in All) if (p != null && p.Gang) n++;
            return n;
        }

        /// <summary>A body out of the pool for someone else to move (the beach): not on the pavements, not in All.</summary>
        public Pedestrian Borrow()
        {
            if (!Ready) return null;
            Pedestrian p = m_pool.Count > 0 ? m_pool.Pop() : Build();
            p.gameObject.SetActive(true);
            p.Revive();
            p.Scripted = true;
            return p;
        }

        /// <summary>A borrowed body goes back in the pool.</summary>
        public void Return(Pedestrian p)
        {
            if (p == null) return;
            p.Scripted = false;
            p.transform.rotation = Quaternion.identity;
            p.gameObject.SetActive(false);
            m_pool.Push(p);
            Recycled++;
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

        /// <summary>How many people are on each level of animation detail (0 full, 1 reduced, 2 distant).</summary>
        public int AtDetail(int tier)
        {
            int n = 0;
            foreach (Pedestrian p in All)
                if (p != null && p.Detail == tier) n++;
            return n;
        }

        /// <summary>The nearest living person in front of a point, within reach.</summary>
        public Pedestrian InFront(Vector3 from, Vector3 forward, float reach)
        {
            Pedestrian best = null;
            float bestDist = reach;
            foreach (Pedestrian p in All)
            {
                if (p == null || p.Dead)
                    continue;
                Vector3 d = p.transform.position - from;
                d.y = 0f;
                if (d.magnitude < bestDist && Vector3.Dot(d.normalized, forward) > 0.3f)
                {
                    bestDist = d.magnitude;
                    best = p;
                }
            }
            return best;
        }

        public void Clear()
        {
            for (int i = All.Count - 1; i >= 0; i--)
                if (All[i] != null) Despawn(All[i]);
            All.Clear();
        }
    }

    public class Pedestrian : MonoBehaviour, IMeleeTarget
    {
        public enum Mood { Calm, Nervous, Aggressive }
        public enum State { Walk, Flee, Attack, Dead }

        public Mood mood;
        public State state { get; private set; }
        /// <summary>Speaks with a woman's voice (the "F" voice banks). The current body model is a man's.</summary>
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

        // ---------- taking a beating ----------
        float m_downUntil, m_getUpAt, m_reelUntil;
        /// <summary>Knocked off their feet: lying there, then getting up.</summary>
        public bool Down => !Dead && Time.time < m_downUntil;
        /// <summary>Flinching from a punch.</summary>
        public bool Reeling => !Dead && Time.time < m_reelUntil;
        public Transform Root => transform;
        public bool CanBeHit => !Dead && gameObject.activeInHierarchy;
        public bool IsDown => Down;
        public bool IsPolice => false;

        public void TakeHit(MeleeHit hit)
        {
            if (Dead)
                return;
            m_playing = null;
            if (hit.knockdown || hit.move == Melee.Move.Stomp)
            {
                if (!Down)
                {
                    MeleeReactions.KnockDown(m_anim, transform, hit.from);
                    m_downUntil = Time.time + MeleeReactions.DownSeconds;
                    m_getUpAt = Time.time + MeleeReactions.LieSeconds;
                }
                else m_getUpAt = Mathf.Max(m_getUpAt, Time.time + 0.6f);   // stomped: stays down a little longer
                m_downUntil = Mathf.Max(m_downUntil, m_getUpAt + 1.4f);
            }
            else
            {
                MeleeReactions.Flinch(m_anim, transform, hit.from, hit.move);
                m_reelUntil = Time.time + MeleeReactions.ReelSeconds;
            }
            Damage(hit.damage, hit.by != null, hit.by);
        }
        public float Walked { get; private set; }

        Pedestrians m_owner;
        Animator m_anim;
        const string m_punch = "Punch", m_death = "Death";
        string m_playing;
        /// <summary>Which body model this person wears.</summary>
        public string Variant { get; private set; }
        int m_bx, m_bz, m_from, m_to, m_dir;
        StreetGrid m_grid;
        /// <summary>The district streets this person walks.</summary>
        public StreetGrid Grid => m_grid;
        /// <summary>A gang member: hangs about the hood and fights back.</summary>
        public bool Gang { get; private set; }
        float m_lane, m_speed, m_stateUntil, m_nextPunch, m_pause, m_deadAt;
        bool m_jogger;
        /// <summary>True for people who jog instead of walking.</summary>
        public bool Jogger => m_jogger;
        /// <summary>Tests: keep walking steadily (no stopping for a moment).</summary>
        public bool HoldPace;
        const string m_locomotion = "Locomotion";

        static readonly int[] Sx = { -1, 1, 1, -1 }, Sz = { -1, -1, 1, 1 };

        /// <summary>Animation detail by distance from the camera: full close up, a few updates a second further
        /// out (no shadows, two bones per vertex), very few far away.</summary>
        public const float NearDetail = 40f, MidDetail = 100f;
        public int Detail { get; private set; } = -1;
        /// <summary>Tests and pictures: animate fully whatever the distance.</summary>
        public bool FullDetail;
        /// <summary>Everyone at full detail (for pictures: a headless run has no camera drawing to wake them).</summary>
        public static bool AllFullDetail;
        public float DeadFor => Dead ? Time.time - m_deadAt : 0f;
        SkinnedMeshRenderer[] m_skins = new SkinnedMeshRenderer[0];
        float m_lodTime;
        int m_lodSlot;

        public void Init(Pedestrians owner, Animator anim, string variant)
        {
            m_owner = owner;
            m_anim = anim;
            Variant = variant;
            m_skins = GetComponentsInChildren<SkinnedMeshRenderer>(true);
            // the women's bodies speak in women's voices (the "F" banks)
            female = variant != null && variant.StartsWith("Woman");
            if (m_anim != null)
            {
                // a disabled animator (the cheap levels) keeps its last pose and state instead of snapping to a T-pose
                m_anim.writeDefaultValuesOnDisable = false;
                m_anim.keepAnimatorStateOnDisable = true;
            }
            m_lodSlot = Random.Range(0, 24);
            Revive();
        }

        /// <summary>Fresh out of the pool: a new temperament and pace.</summary>
        public void Revive()
        {
            Scripted = false;
            Ragdoll.Clear(m_anim);
            m_playing = null;
            m_pause = 0f;
            m_downUntil = m_getUpAt = m_reelUntil = 0f;
            HoldPace = false;
            FullDetail = false;
            Detail = -1;
            state = State.Walk;
            health = 100f;
            Collider col = GetComponent<Collider>();
            if (col != null) col.enabled = true;

            float roll = Random.value;
            mood = roll < 0.5f ? Mood.Calm : roll < 0.8f ? Mood.Nervous : Mood.Aggressive;
            m_jogger = Random.value < 0.12f;
            m_speed = m_jogger ? Random.Range(3.6f, 4.3f) : Random.Range(1.2f, 1.8f);
            if (m_anim != null)
            {
                m_anim.enabled = true;
                m_anim.SetBool(CharacterKit.GroundedId, true);
                m_anim.SetBool(CharacterKit.SeatedId, false);
            }
        }

        Vector3 Corner(int bx, int bz, int k)
        {
            StreetGrid g = m_grid ?? RoadNet.Core;
            Vector3 c = g.BlockCentre(bx, bz);
            Vector2 half = g.BlockHalf(bx, bz);
            bool park = bx == g.parkBx && bz == g.parkBz;
            float inset = park ? 1.4f : g.walkInset - m_lane;
            return new Vector3(c.x + Sx[k] * (half.x - inset), g.curb, c.z + Sz[k] * (half.y - inset));
        }

        public void SetRoute(int bx, int bz, int from, int dir, float along) => SetRoute(RoadNet.Core, bx, bz, from, dir, along);

        public void SetGang(bool gang)
        {
            Gang = gang;
            if (gang && mood != Mood.Aggressive)
                mood = Random.value < 0.7f ? Mood.Aggressive : Mood.Nervous;
        }

        public void SetRoute(StreetGrid grid, int bx, int bz, int from, int dir, float along)
        {
            m_grid = grid ?? RoadNet.Core;
            m_bx = bx; m_bz = bz; m_dir = dir;
            m_from = from;
            m_to = ((from + dir) % 4 + 4) % 4;
            m_lane = Random.Range(-0.4f, 0.6f);
            Vector3 a = Corner(bx, bz, m_from), b = Corner(bx, bz, m_to);
            transform.position = Vector3.Lerp(a, b, along);
            transform.rotation = Quaternion.LookRotation((b - a).normalized);
            state = State.Walk;
            health = 100f;
            GetComponent<Collider>().enabled = true;
            Move(m_speed);
        }

        /// <summary>
        /// Walking and running go through the animator's speed blend (the same one the player uses), whose
        /// thresholds are the clips' own ground speeds, so steps match the pace at any speed.
        /// </summary>
        void Move(float speed)
        {
            if (m_anim == null)
                return;
            // people walk at their own pace: the nearest gait, played faster or slower to match (blending a walk
            // with standing still shortens the steps far more than the pace drops, so the feet would skate)
            float gait = speed < 0.05f ? 0f : speed < 2.6f ? CharacterKit.WalkClipSpeed : speed < 7f ? CharacterKit.RunClipSpeed : CharacterKit.SprintClipSpeed;
            m_anim.SetFloat(CharacterKit.SpeedId, gait);
            // a taller person takes longer steps: the gait rates are set for the player's build, so scale by size
            Play(m_locomotion, gait > 0f ? Mathf.Clamp(speed / (gait * Stride()), 0.6f, 1.6f) : 1f);
        }

        static float s_refStride;
        float m_stride;

        public float StrideFactor => Stride();
        static float s_refLeg;
        /// <summary>Leg length (hip to knee to ankle, world metres) of an animator.</summary>
        public static float LegLength(Animator a)
        {
            if (a == null || !a.isHuman) return 0f;
            Transform h = a.GetBoneTransform(HumanBodyBones.LeftUpperLeg), k = a.GetBoneTransform(HumanBodyBones.LeftLowerLeg), f = a.GetBoneTransform(HumanBodyBones.LeftFoot);
            return h != null && k != null && f != null ? Vector3.Distance(h.position, k.position) + Vector3.Distance(k.position, f.position) : 0f;
        }
        public float LegRatio
        {
            get
            {
                if (s_refLeg <= 0f && Game.Instance != null && Game.Instance.Player != null)
                    s_refLeg = LegLength(Game.Instance.Player.GetComponentInChildren<Animator>());
                return s_refLeg > 0f ? LegLength(m_anim) / s_refLeg : 0f;
            }
        }

        /// <summary>This body's step length against the player's (the humanoid's size times its scale).</summary>
        float Stride()
        {
            if (m_stride > 0f)
                return m_stride;
            if (s_refStride <= 0f && Game.Instance != null && Game.Instance.Player != null)
            {
                Animator pa = Game.Instance.Player.GetComponentInChildren<Animator>();
                if (pa != null && pa.isHuman) s_refStride = pa.humanScale * pa.transform.lossyScale.y;
            }
            if (s_refStride <= 0f || m_anim == null || !m_anim.isHuman)
                return 1f;
            // step length goes with leg length; the women's bodies also take ~5% longer strides on the same clip than
            // their legs alone predict (measured by the smoke test's gait checks: 1.64-1.72 against 1.44-1.46 m/s per 1x)
            float legs = LegRatio;
            float factor = legs > 0f ? legs * (Variant != null && Variant.StartsWith("Woman") ? 1.06f : 1f)
                : m_anim.humanScale * m_anim.transform.lossyScale.y / s_refStride;
            m_stride = Mathf.Clamp(factor, 0.7f, 1.4f);
            return m_stride;
        }

        void Play(string clip, float speed)
        {
            if (m_anim == null || string.IsNullOrEmpty(clip))
                return;
            m_anim.speed = speed;
            if (m_playing == clip)
                return;
            m_playing = clip;
            m_anim.CrossFadeInFixedTime(clip, 0.15f, 0);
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
                return;
            }

            float toPlayer = Vector3.Distance(transform.position, player.transform.position);
            Camera cam = Camera.main;
            UpdateDetail(cam != null ? Vector3.Distance(transform.position, cam.transform.position) : toPlayer, dt);

            // knocked down or flinching: the reaction plays out, frozen crowd or not
            if (Down || Reeling)
            {
                if (Down && Time.time >= m_getUpAt && m_anim != null) m_anim.SetFloat(CharacterKit.GetUpSpeedId, 1f);
                return;
            }

            if (m_owner.frozen)
            {
                Move(0f);
                return;
            }

            if (state == State.Dead || Scripted)
                return;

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
                    Move(4.6f);
                    return;
                }
                else
                {
                    Face(player.transform.position, dt);
                    Play(m_punch, 1.3f);
                    if (Time.time >= m_nextPunch)
                    {
                        m_nextPunch = Time.time + 0.9f;
                        Melee.HurtPlayer(player, 6f);
                        Sfx.PlayAt("Melee/Whoosh", transform.position + Vector3.up * 1.3f, 0.5f);
                        Sfx.PlayAt("Melee/Hit", player.transform.position + Vector3.up * 1.3f, 0.8f);
                        if (Random.value < 0.3f) Say("Voice/Insult");
                    }
                    return;
                }
            }

            // in the player's arms: stand, face him (the arms are posed in LateUpdate)
            if (Embracing)
            {
                Face(m_partner.position, dt);
                Move(0f);
                return;
            }

            // now and then someone stops for a moment
            if (m_pause > 0f && !HoldPace)
            {
                m_pause -= dt;
                Move(0f);
                return;
            }
            if (state == State.Walk && !m_jogger && !HoldPace && Random.value < dt * 0.02f)
                m_pause = Random.Range(2f, 6f);

            bool fleeing = state == State.Flee;
            float speed = fleeing ? 4.8f : m_speed;
            Vector3 goal = Corner(m_bx, m_bz, m_to);
            goal.y = transform.position.y;
            if (MoveTowards(goal, speed, dt))
                NextCorner();
            if (!fleeing) StepAroundHugs(dt);
            Move(speed);
        }

        // ---------- a hug with the player ----------
        float m_embraceUntil;
        Transform m_partner;
        Animator m_partnerAnim;
        /// <summary>In the player's arms right now.</summary>
        public bool Embracing => !Dead && m_partner != null && Time.time < m_embraceUntil;
        public Transform EmbracePartner => m_partner;
        public Animator Anim => m_anim;

        /// <summary>Holds her in a hug for a while: she stops, faces him and puts her arms round his shoulders.</summary>
        public void Embrace(Transform partner, float seconds)
        {
            m_partner = partner;
            m_partnerAnim = partner != null ? partner.GetComponentInChildren<Animator>() : null;
            m_embraceUntil = Time.time + seconds;
            m_pause = 0f;
            FullDetail = true;
        }

        public void EndEmbrace() { m_embraceUntil = 0f; m_partner = null; m_partnerAnim = null; FullDetail = false; }

        /// <summary>How likely she is to say yes to the player's advances, 0..1, from his sex appeal and her temperament.</summary>
        public float Willingness(float appeal)
        {
            float t = Mathf.Clamp01((appeal - 35f) / 45f);
            return t * (mood == Mood.Calm ? 1f : mood == Mood.Nervous ? 0.75f : 0.55f);
        }

        /// <summary>A line from one of the reply banks (Voice/AcceptF, Voice/RefuseF), whatever the chatter timer.</summary>
        public void SayLine(string id)
        {
            LinesSpoken++;
            LastLine = id;
            if (Sfx.Ready) Sfx.PlayAt(id, transform.position + Vector3.up * 1.6f, 0.9f);
        }

        /// <summary>Last pose: her palms' miss from the back of his shoulders (metres).</summary>
        public float HugHandError { get; private set; }
        /// <summary>Last pose: how far her head turned in the hug (degrees).</summary>
        public float HugHeadTurn { get; private set; }
        float m_embraceBlend;

        void LateUpdate()
        {
            if (!Embracing) m_embraceBlend = 0f;
            if (!Embracing || m_anim == null || !m_anim.isHuman || m_partnerAnim == null || !m_partnerAnim.isHuman)
                return;
            // her arms round his shoulders: hands on his upper back, either side of his neck
            Transform neck = m_partnerAnim.GetBoneTransform(HumanBodyBones.Neck);
            if (neck == null) return;
            Vector3 hisBack = -m_partner.forward, right = transform.right;
            Vector3 at = neck.position + hisBack * 0.09f - Vector3.up * 0.06f;
            Transform ua = m_anim.GetBoneTransform(HumanBodyBones.LeftUpperArm), la = m_anim.GetBoneTransform(HumanBodyBones.LeftLowerArm), ha = m_anim.GetBoneTransform(HumanBodyBones.LeftHand);
            Transform ub = m_anim.GetBoneTransform(HumanBodyBones.RightUpperArm), lb = m_anim.GetBoneTransform(HumanBodyBones.RightLowerArm), hb = m_anim.GetBoneTransform(HumanBodyBones.RightHand);
            if (ua == null || la == null || ha == null || ub == null || lb == null || hb == null) return;
            Vector3 tL = at - right * 0.08f, tR = at + right * 0.08f;
            // her arms come up into the hug over a quarter of a second, not in one frame
            m_embraceBlend = Mathf.MoveTowards(m_embraceBlend, 1f, Time.deltaTime * 4f);
            Transform[] ab = { ua, la, ha, ub, lb, hb };
            var was = new Quaternion[6];
            for (int i = 0; i < 6; i++) was[i] = ab[i].rotation;
            Vector3 PalmOf(Transform hand, Transform fore) => hand.position + (hand.position - fore.position).normalized * CharacterAnimator.PalmDrop;
            Vector3 fingersL = (right * 0.5f + Vector3.up * 0.7f + hisBack * 0.1f).normalized;
            Vector3 fingersR = (-right * 0.5f + Vector3.up * 0.7f + hisBack * 0.1f).normalized;
            for (int pass = 0; pass < 3; pass++)
            {
                CharacterAnimator.TwoBone(ua, la, ha, tL - (PalmOf(ha, la) - ha.position), ua.position - right * 0.35f + transform.forward * 0.1f);
                CharacterAnimator.TwoBone(ub, lb, hb, tR - (PalmOf(hb, lb) - hb.position), ub.position + right * 0.35f + transform.forward * 0.1f);
                CharacterAnimator.AimPalm(ha, la, fingersL);
                CharacterAnimator.AimPalm(hb, lb, fingersR);
            }
            float eL = Vector3.Distance(PalmOf(ha, la), tL), eR = Vector3.Distance(PalmOf(hb, lb), tR);
            if (m_embraceBlend < 0.999f)
            {
                for (int i = 0; i < 6; i++) ab[i].rotation = Quaternion.Slerp(was[i], ab[i].rotation, m_embraceBlend);
                eL = Vector3.Distance(PalmOf(ha, la), tL); eR = Vector3.Distance(PalmOf(hb, lb), tR);
            }
            // a slight head turn to her left (his goes to his right): cheek by cheek
            Transform head = m_anim.GetBoneTransform(HumanBodyBones.Head);
            if (head != null)
            {
                Quaternion before = head.rotation;
                head.rotation = Quaternion.AngleAxis(-CharacterAnimator.HugHeadDegrees * m_embraceBlend, Vector3.up) * head.rotation;
                HugHeadTurn = Quaternion.Angle(before, head.rotation);
            }
            HugHandError = Mathf.Max(eL, eR);
        }

        /// <summary>Walkers step round a couple in a hug instead of walking through them.</summary>
        void StepAroundHugs(float dt)
        {
            if (m_owner == null) return;
            Vector3 pos = transform.position, fwd = transform.forward; fwd.y = 0f;
            if (fwd.sqrMagnitude < 1e-4f) return;
            fwd.Normalize();
            Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);
            bool moved = false;
            foreach (Pedestrian h in m_owner.All)
            {
                if (h == null || h == this || !h.Embracing) continue;
                Vector3 c = (h.transform.position + h.m_partner.position) * 0.5f - pos; c.y = 0f;
                float ahead = Vector3.Dot(c, fwd), sideways = Vector3.Dot(c, right);
                if (ahead < -0.6f || ahead > 3.5f || Mathf.Abs(sideways) > 1.1f) continue;
                float push = (1.1f - Mathf.Abs(sideways)) * Mathf.Clamp01(1.4f - ahead / 3.5f) * 3f;
                pos -= right * (sideways >= 0f ? 1f : -1f) * Mathf.Min(push * dt, 0.08f);
                moved = true;
            }
            if (moved) transform.position = pos;
        }

        void UpdateDetail(float distance, float dt)
        {
            if (m_anim == null)
                return;
            int tier = distance < NearDetail || FullDetail || AllFullDetail ? 0 : distance < MidDetail ? 1 : 2;
            if (tier != Detail)
            {
                bool first = Detail < 0;
                Detail = tier;
                // fresh out of the pool: evaluate once so the body starts posed, whatever the level
                if (first && tier > 0) { m_anim.enabled = true; m_anim.Update(0f); }
                m_anim.enabled = tier == 0;
                m_lodTime = 0f;
                foreach (SkinnedMeshRenderer r in m_skins)
                {
                    if (r == null) continue;
                    r.shadowCastingMode = tier == 0 ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
                    r.quality = tier == 0 ? SkinQuality.Bone4 : tier == 1 ? SkinQuality.Bone2 : SkinQuality.Bone1;
                }
            }
            // close up: the animator runs itself and skips work off screen; further out it is updated by hand
            // a few times a second, which must pose the bones whether or not a camera sees them
            // (the few people close by are always posed too: culling left anyone the camera had not drawn yet in a T-pose)
            if (m_anim.cullingMode != AnimatorCullingMode.AlwaysAnimate)
                m_anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            if (tier == 0)
                return;

            // by hand, every few frames, with the time saved up (so the stride still matches the pace)
            m_lodTime += dt;
            int every = tier == 1 ? 3 : 8;
            if ((Time.frameCount + m_lodSlot) % every == 0)
            {
                m_anim.Update(m_lodTime);
                m_lodTime = 0f;
            }
        }

        void NextCorner()
        {
            int travelX = Sx[m_to] - Sx[m_from], travelZ = Sz[m_to] - Sz[m_from];
            int nbx = m_bx + (travelX != 0 ? (int)Mathf.Sign(travelX) : 0), nbz = m_bz + (travelZ != 0 ? (int)Mathf.Sign(travelZ) : 0);
            StreetGrid grid = m_grid ?? RoadNet.Core;
            bool canCross = nbx >= 0 && nbz >= 0 && nbx < grid.BlocksX && nbz < grid.BlocksZ;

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
            StreetGrid g = m_grid ?? RoadNet.Core;
            pos.y = Mathf.MoveTowards(pos.y, g.OnBlock(pos) ? g.curb : 0.02f, dt * 2f);
            transform.position = pos;
            Face(goal, dt);
            return false;
        }

        /// <summary>Moved by someone else (BeachLife) instead of walking a block.</summary>
        public bool Scripted;

        /// <summary>Scripted: walks toward a goal at a pace, standing at height y. Returns true on arrival.</summary>
        public bool ScriptedStep(Vector3 goal, float speed, float y, float dt)
        {
            Vector3 pos = transform.position;
            Vector3 flat = goal - pos;
            flat.y = 0f;
            float d = flat.magnitude;
            bool arrived = d < 0.35f;
            if (!arrived)
            {
                float step = Mathf.Min(d, speed * dt);
                pos += flat / d * step;
                Walked += step;
                Face(goal, dt);
            }
            pos.y = y;
            transform.position = pos;
            Move(arrived ? 0f : speed);
            return arrived;
        }

        /// <summary>Scripted: stands still (idle) at a spot, turned toward a point.</summary>
        public void ScriptedHold(Vector3 at, Vector3 lookAt, float dt)
        {
            transform.position = at;
            Face(lookAt, dt);
            Move(0f);
        }

        /// <summary>Scripted: an arm swing (hitting a ball, throwing a frisbee).</summary>
        public void Gesture()
        {
            if (m_anim != null && Detail == 0) m_anim.SetTrigger(CharacterKit.PunchId);
        }

        void Face(Vector3 point, float dt)
        {
            Vector3 flat = point - transform.position;
            flat.y = 0f;
            if (flat.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(flat), 540f * dt);
        }

        /// <summary>
        /// Called by Pedestrians when this body overlaps a moving car. Closing speed is the
        /// component of the car's velocity toward this person; a car sliding past or away does nothing.
        /// </summary>
        public void HitByCar(Car car, Vector3 velocity)
        {
            if (Dead || Down || car == null)
                return;

            Collider mine = GetComponent<Collider>();
            Collider theirs = car.GetComponent<BoxCollider>();
            Vector3 from = theirs != null ? theirs.ClosestPoint(transform.position) : car.transform.position;
            Vector3 to = mine != null ? mine.ClosestPoint(from) : transform.position;
            Vector3 delta = to - from;
            delta.y = 0f;
            Vector3 dir = delta.sqrMagnitude > 0.0001f ? delta.normalized : (transform.position - car.transform.position);
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f)
                dir = car.transform.forward;
            dir.Normalize();

            float closing = Vector3.Dot(velocity, dir);
            if (closing < Pedestrians.CarHitMinClosing)
                return;

            // a wall between the car and the person: the overlap box can still graze around a thin
            // barrier, so a short line check refuses the hit when something solid is in the way
            Vector3 eye = from + Vector3.up * 0.6f;
            Vector3 aim = to + Vector3.up * 0.6f;
            Vector3 span = aim - eye;
            if (span.sqrMagnitude > 0.01f && Physics.Raycast(eye, span.normalized, out RaycastHit block, span.magnitude, ~0, QueryTriggerInteraction.Ignore))
            {
                if (block.collider != null && block.collider != mine && block.collider.GetComponentInParent<Car>() != car
                    && block.collider.GetComponentInParent<Pedestrian>() == null)
                    return;
            }

            float damage = (closing - 4f) * 12f;
            Vector3 push = velocity * 0.7f + Vector3.up * Mathf.Lerp(1.2f, 2.5f, Mathf.InverseLerp(5f, 16f, closing));
            PlayerState driver = PlayerState.Of(car);
            health -= damage;
            if (health <= 0f)
            {
                if (driver != null)
                    driver.AddHeat("Ran someone over", 1, 5f);
                Die(driver, push);
                m_owner.Alarm(transform.position, 25f);
                return;
            }

            if (driver != null)
                driver.AddHeat("Ran someone over", 1, 8f);
            if (!Down)
            {
                MeleeReactions.KnockDown(m_anim, transform, from);
                m_downUntil = Time.time + MeleeReactions.DownSeconds;
            }
            React(car.transform.position, true);
            m_owner.Alarm(transform.position, 16f);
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

        /// <summary>Away from the player, the way a blow or a shot carries the body.</summary>
        Vector3 DeathPush()
        {
            PlayerController pc = Game.Instance != null ? Game.Instance.Player : null;
            Vector3 d = pc != null ? transform.position - pc.transform.position : -transform.forward;
            d.y = 0f;
            if (d.sqrMagnitude < 0.01f) d = -transform.forward;
            return d.normalized * 2.2f + Vector3.up * 0.6f;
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

        void Die(PlayerState byPlayer, Vector3? push = null)
        {
            state = State.Dead;
            m_deadAt = Time.time;
            Say("Voice/Pain", true);
            Sfx.PlayAt("Melee/BodyFall", transform.position, 0.8f);
            health = 0f;
            GetComponent<Collider>().enabled = false;
            if (m_anim != null) m_anim.enabled = true;
            Detail = 0;
            m_playing = null;
            // GTA V: the body goes limp and falls under physics, carried by what killed it (the canned clip if there's no rig)
            if (Ragdoll.Go(m_anim, push ?? DeathPush()) == null) Play(m_death, 1f);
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
