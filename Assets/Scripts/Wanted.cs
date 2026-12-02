using System.Collections.Generic;
using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// The police. Each player carries their own wanted level in a <see cref="PlayerState"/>;
    /// this dispatcher reads those levels, sends police cars after the players who are wanted,
    /// lets stars fade for players out of sight, and busts a player who is boxed in.
    /// Online, only the host runs this (see PlayerState.HasAuthority).
    /// </summary>
    public class Wanted : MonoBehaviour
    {
        public static Wanted Instance { get; private set; }

        public const int MaxStars = PlayerState.MaxStars;
        /// <summary>Seconds outside the search circle before the stars drop.</summary>
        public const float LoseCopsSeconds = 6f;

        /// <summary>How wide the radar search circle is at a given wanted level.</summary>
        public static float SearchRadiusFor(int stars) => 40f + 30f * Mathf.Max(0, stars);
        public readonly List<PoliceCar> Cops = new List<PoliceCar>();
        /// <summary>Tests switch this off so police only appear when the test asks for them.</summary>
        public bool spawning = true;
        /// <summary>Tests: officers neither shoot nor make arrests (so a test can watch a big response).</summary>
        public bool calm;

        /// <summary>Police cars chasing one player at each wanted level, as in San Andreas: one car at one star,
        /// a few more each star after, roadblocks from four stars and SWAT vans at five.</summary>
        public static readonly int[] CarsFor = { 0, 1, 3, 4, 6, 8 };
        public const int RoadblockStars = 4, SwatStars = 5;
        /// <summary>Roadblocks set up so far (two cars across the road each).</summary>
        public int Roadblocks { get; private set; }
        readonly Dictionary<PlayerState, float> m_nextBlock = new Dictionary<PlayerState, float>();

        readonly Dictionary<PlayerState, float> m_nextSpawn = new Dictionary<PlayerState, float>();
        readonly List<PlayerState> m_players = new List<PlayerState>();
        GUIStyle m_star;

        void Awake() { Instance = this; }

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

        /// <summary>Removes the police cars after one player (and any with no one to chase).</summary>
        public void Dismiss(PlayerState player)
        {
            for (int i = Cops.Count - 1; i >= 0; i--)
            {
                PoliceCar cop = Cops[i];
                if (cop != null && cop.Target != player && cop.Target != null)
                    continue;
                if (cop != null)
                    Destroy(cop.gameObject);
                Cops.RemoveAt(i);
            }
        }

        /// <summary>
        /// The police caught a player: they pay $150 a star, lose the wanted level, the cars after
        /// them go away and they start again at the spawn point. Returns the fine, or -1 if refused.
        /// </summary>
        public int Bust(PlayerState player)
        {
            if (player == null)
                return -1;
            // one terminal outcome per life: a player already Wasted in this life cannot also be Busted (INT-C3/C5)
            PlayerFlow flow = player.Controller != null ? PlayerFlow.Of(player.Controller) : null;
            // a controlled player is only booked while held, and never once dead: Wasted wins (INT-C3/C5)
            if ((flow != null && !flow.CanTerminal)
                || (player.Controller != null && (player.Arrest != PlayerState.ArrestState.Held || player.Controller.health <= 0f)))
            {
                player.CancelArrest();
                return -1;
            }
            int fine = player.Bust();
            if (fine < 0)
                return -1;
            if (flow != null) flow.TryTerminal(PlayerMode.Busted, "police");
            Dismiss(player);
            Game game = Game.Instance;
            if (game != null && player.Controller != null && player.Controller == game.Player)
                game.Respawn("Busted! The police fined you $" + fine);
            else if (game != null && player.Controller != null)
            {
                player.Controller.Teleport(game.City.PlayerSpawn, Quaternion.identity);
                if (flow != null) flow.Respawned();
            }
            player.FinishBooking();
            return fine;
        }

        // Ignore Raycast and UI: walls, cars and scenery on Default still block sight
        static readonly int LosMask = ~((1 << 2) | (1 << 5));

        /// <summary>
        /// Clear path from eye height at <paramref name="from"/> to eye height at <paramref name="to"/>.
        /// Hits on either involved body (the officer or the suspect, or a car they are in) do not count as a wall.
        /// </summary>
        public static bool HasLineOfSight(Vector3 from, Vector3 to, Transform watcher = null, Transform subject = null)
        {
            Vector3 a = from + Vector3.up * 1.2f;
            Vector3 b = to + Vector3.up * 1.2f;
            if (!Physics.Linecast(a, b, out RaycastHit hit, LosMask, QueryTriggerInteraction.Ignore))
                return true;
            Transform t = hit.collider.transform;
            if (IsInTree(t, watcher) || IsInTree(t, subject))
                return true;
            // the suspect's car is not cover
            if (subject != null)
            {
                var controller = subject.GetComponent<PlayerController>() ?? subject.GetComponentInParent<PlayerController>();
                if (controller != null && controller.CurrentCar != null && IsInTree(t, controller.CurrentCar.transform))
                    return true;
            }
            return false;
        }

        static bool IsInTree(Transform t, Transform root)
        {
            return root != null && t != null && (t == root || t.IsChildOf(root));
        }

        /// <summary>The most wanted player within range of a point, or null.</summary>
        public static PlayerState WantedNear(Vector3 point, float range)
        {
            PlayerState best = null;
            foreach (PlayerState p in PlayerState.All)
            {
                if (p == null || p.Stars <= 0 || Vector3.Distance(p.Position, point) > range)
                    continue;
                if (best == null || p.Stars > best.Stars)
                    best = p;
            }
            return best;
        }

        void Update()
        {
            Game game = Game.Instance;
            if (game == null || game.Player == null || game.Paused)
                return;

            float dt = Mathf.Max(0.0001f, Time.deltaTime);
            Cops.RemoveAll(c => c == null || c.Car == null || c.Car.Wrecked);

            m_players.Clear();
            m_players.AddRange(PlayerState.All);
            foreach (PlayerState p in m_players)
            {
                if (p == null)
                    continue;
                Vector3 at = p.Position;
                p.speed = Mathf.Lerp(p.speed, Vector3.Distance(at, p.lastPosition) / dt, 0.2f);
                p.lastPosition = at;
            }

            // off duty: a police car whose player is no longer wanted takes up another wanted
            // player close by, or is cleared away once its player is not close
            for (int i = Cops.Count - 1; i >= 0; i--)
            {
                PoliceCar cop = Cops[i];
                if (cop.Target == null)
                    cop.Target = PlayerState.Local;
                if (cop.Target != null && cop.Target.Stars > 0)
                    continue;
                if (!cop.Taken)
                {
                    PlayerState other = WantedNear(cop.transform.position, 55f);
                    if (other != null) { cop.Target = other; continue; }
                }
                if (cop.Taken || cop.Target == null || Vector3.Distance(cop.transform.position, cop.Target.Position) > 70f || cop.IdleFor > 25f)
                {
                    if (!cop.Taken)
                        Destroy(cop.gameObject);
                    Cops.RemoveAt(i);
                }
            }

            // a chase car left far behind is called off (another is sent from nearer); a roadblock the player
            // has left behind is cleared
            for (int i = Cops.Count - 1; i >= 0; i--)
            {
                PoliceCar cop = Cops[i];
                if (cop.Taken || cop.Target == null || cop.Target.Stars <= 0)
                    continue;
                float d = Vector3.Distance(cop.transform.position, cop.Target.Position);
                if (d > (cop.Roadblock ? 170f : 260f) || (cop.Roadblock && Time.time - cop.SetUpAt > 75f && d > 40f))
                {
                    Destroy(cop.gameObject);
                    Cops.RemoveAt(i);
                }
            }

            foreach (PlayerState p in m_players)
            {
                if (p != null && p.Stars > 0 && p.HasAuthority)
                    Pursue(game, p, dt);
            }
            Scanner();
        }

        int m_scannerStars;
        float m_nextScanner;
        /// <summary>Police scanner lines heard (dispatch calls and radio chatter), for tests.</summary>
        public int ScannerLines { get; private set; }

        /// <summary>
        /// The police scanner, as in San Andreas: a dispatch call when the wanted level goes up, then radio
        /// chatter every so often while the chase is on. Heard over the radio, so it is not placed in the world.
        /// </summary>
        void Scanner()
        {
            PlayerState me = PlayerState.Local;
            int stars = me != null ? me.Stars : 0;
            if (stars > m_scannerStars)
            {
                Sfx.Play("Police/Dispatch", 0.75f);
                ScannerLines++;
                m_nextScanner = Time.time + Random.Range(12f, 20f);
            }
            else if (stars > 0 && Time.time >= m_nextScanner)
            {
                Sfx.Play(Random.value < 0.5f ? "Police/Dispatch" : "Police/Radio", 0.6f);
                ScannerLines++;
                m_nextScanner = Time.time + Random.Range(14f, 26f);
            }
            m_scannerStars = stars;
        }

        void Pursue(Game game, PlayerState p, float dt)
        {
            Vector3 target = p.Position;

            // more stars, more cars
            int assigned = 0, blocks = 0;
            foreach (PoliceCar cop in Cops)
            {
                if (cop.Target != p || cop.Taken) continue;
                if (cop.Roadblock) blocks++; else assigned++;
            }
            int stars = Mathf.Clamp(p.Stars, 0, CarsFor.Length - 1);
            m_nextSpawn.TryGetValue(p, out float next);
            if (spawning && assigned < CarsFor[stars] && Time.time >= next)
            {
                m_nextSpawn[p] = Time.time + (stars >= 3 ? 1.2f : 2.5f);
                SpawnCop(target, p, stars >= SwatStars && assigned % 2 == 1);
            }

            // four stars and up: roadblocks across the road ahead
            m_nextBlock.TryGetValue(p, out float nextBlock);
            if (spawning && stars >= RoadblockStars && blocks < (stars >= SwatStars ? 4 : 2) && Time.time >= nextBlock)
            {
                m_nextBlock[p] = Time.time + 8f;
                SpawnRoadblock(p);
            }

            // officers need a clear line of sight; only the unit after this player may arrest them
            bool seen = false, close = false;
            foreach (PoliceCar cop in Cops)
            {
                if (cop.Taken)
                    continue;
                float d = Vector3.Distance(cop.transform.position, target);
                if (d >= 55f) continue;
                if (!HasLineOfSight(cop.transform.position, target, cop.transform, p.Controller != null ? p.Controller.transform : p.transform))
                    continue;
                seen = true;
                if (d < 6f && cop.Target == p) close = true;
            }
            // an officer on foot who has caught up with *this* player, and can see them, may arrest
            foreach (Occupant officer in Occupant.All)
            {
                if (officer == null || officer.role != Occupant.Role.Cop || !officer.OnFootChase
                    || officer.phase != Occupant.Phase.OnFoot || officer.ChaseSuspect != p)
                    continue;
                if (Vector3.Distance(officer.transform.position, target) >= 2.2f) continue;
                if (!HasLineOfSight(officer.transform.position, target, officer.transform, p.Controller != null ? p.Controller.transform : p.transform))
                    continue;
                seen = true;
                close = true;
            }

            // outside the search circle for 6 seconds: the wanted level is gone
            if (p.TickSearch(dt, SearchRadiusFor(p.Stars), seen))
                return;

            // out of sight for long enough: one star fades at a time (even inside the circle)
            if (p.TickWanted(Time.deltaTime, seen) && p.Stars == 0 && p == PlayerState.Local)
                game.Hud.Toast("You lost the police");

            // close, in sight, and almost stopped: hold them, then book them
            if (close && !calm && p.speed < 2.5f)
            {
                p.BeginArrest();
                p.bustTimer += Time.deltaTime;
            }
            else
            {
                p.CancelArrest();
                p.bustTimer = 0f;
            }
            if (p.bustTimer > 1.6f)
                Bust(p);
        }

        /// <summary>
        /// Two police cars parked across a road ahead of the player (in the way they are heading, or anywhere
        /// close when standing still), officers out behind them.
        /// </summary>
        void SpawnRoadblock(PlayerState player)
        {
            Vector3 at = player.Position;
            Vector3 heading = player.Position - player.lastPosition;
            heading.y = 0f;
            Vector3 ahead = heading.sqrMagnitude > 0.0001f ? heading.normalized : Vector3.zero;
            for (int attempt = 0; attempt < 24; attempt++)
            {
                StreetGrid g = RoadNet.Nearest(at) ?? RoadNet.Core;
                int i = Random.Range(0, g.Nx), j = Random.Range(0, g.Nz);
                int ni = i + (Random.value < 0.5f ? 1 : 0), nj = ni == i ? j + 1 : j;
                if (!g.Valid(ni, nj))
                    continue;
                Vector3 a = g.Node(i, j), b = g.Node(ni, nj);
                // long country and highway roads: block them nearest the player, not half a kilometre off
                float t = Vector3.Distance(a, b) > 160f ? Mathf.Clamp01(Vector3.Dot(at - a, (b - a).normalized) / Vector3.Distance(a, b) + Random.Range(-0.08f, 0.08f)) : 0.5f;
                Vector3 centre = Vector3.Lerp(a, b, t);
                float d = Vector3.Distance(centre, at);
                if (d < 45f || d > 120f)
                    continue;
                if (ahead != Vector3.zero && attempt < 18 && Vector3.Dot((centre - at).normalized, ahead) < 0.4f)
                    continue;
                Vector3 along = (b - a).normalized, across = new Vector3(along.z, 0f, -along.x);
                // each car sideways in its lane, nose to nose across the road
                Vector3 p1 = centre + across * 2.4f, p2 = centre - across * 2.4f;
                if (Physics.CheckBox(p1 + Vector3.up * 1.3f, new Vector3(2.4f, 0.8f, 2.4f)) || Physics.CheckBox(p2 + Vector3.up * 1.3f, new Vector3(2.4f, 0.8f, 2.4f)))
                    continue;
                Quaternion face = Quaternion.LookRotation(across);
                Cops.Add(PoliceCar.Create(p1 + Vector3.up * 0.1f, face, player, null, false, true));
                Cops.Add(PoliceCar.Create(p2 + Vector3.up * 0.1f, Quaternion.LookRotation(-across), player, null, false, true));
                Roadblocks++;
                return;
            }
        }

        void SpawnCop(Vector3 target, PlayerState player, bool swat = false)
        {
            // out of the district's police station when it is in range, otherwise from a road round the corner
            foreach (Vector3 station in WorldMap.Stations)
            {
                float ds = Vector3.Distance(station, target);
                if (ds > 75f && ds < 230f && Random.value < 0.35f && !Physics.CheckBox(station + Vector3.up * 1.3f, new Vector3(2.5f, 0.8f, 2.5f)))
                {
                    Vector3 to = target - station; to.y = 0f;
                    Cops.Add(PoliceCar.Create(station, Quaternion.LookRotation(to.normalized), player, swat ? "PoliceSUV" : null, swat));
                    return;
                }
            }
            StreetGrid g = RoadNet.Nearest(target) ?? RoadNet.Core;
            for (int attempt = 0; attempt < 24; attempt++)
            {
                // a point along any road of the grid the player is on (country roads have few junctions)
                int i = Random.Range(0, g.Nx), j = Random.Range(0, g.Nz), dir = Random.Range(0, 4);
                int ni = Traffic.NextI(i, dir), nj = Traffic.NextJ(j, dir);
                if (!g.Valid(ni, nj))
                    continue;
                Vector3 node = Vector3.Lerp(g.Node(i, j), g.Node(ni, nj), Random.value);
                float d = Vector3.Distance(node, target);
                float lo = attempt < 16 ? 75f : 40f, hi = attempt < 16 ? 190f : 260f;
                if (d < lo || d > hi)
                    continue;
                if (Physics.CheckBox(node + Vector3.up * 1.3f, new Vector3(2.5f, 0.8f, 2.5f)))
                    continue;

                Vector3 toward = target - node;
                toward.y = 0f;
                Cops.Add(PoliceCar.Create(node, Quaternion.LookRotation(Mathf.Abs(toward.x) > Mathf.Abs(toward.z)
                    ? new Vector3(Mathf.Sign(toward.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(toward.z))), player, swat ? "PoliceSUV" : null, swat));
                return;
            }
        }

        void OnGUI()
        {
            // the radar draws the stars above the map when it is present
            if (Radar.Instance != null) return;
            PlayerState me = PlayerState.Local;
            if (me == null || me.Stars <= 0 || Game.Instance == null)
                return;
            if (m_star == null)
                m_star = new GUIStyle(GUI.skin.label) { fontSize = 30, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };

            bool fading = me.Unseen > 3f && Mathf.Repeat(Time.unscaledTime * 3f, 1f) < 0.5f;
            float w = Screen.width;
            for (int i = 0; i < MaxStars; i++)
            {
                Rect r = new Rect(w - 196 + i * 35, 184, 34, 34);
                GUI.color = Color.black;
                GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), "★", m_star);
                GUI.color = i < me.Stars ? (fading ? new Color(1f, 0.95f, 0.7f) : new Color(1f, 0.8f, 0.1f)) : new Color(0.3f, 0.3f, 0.3f, 0.8f);
                GUI.Label(r, "★", m_star);
            }
            GUI.color = Color.white;
        }
    }

    /// <summary>A police car that drives itself after one wanted player (its Target) along the road grid.</summary>
    public class PoliceCar : MonoBehaviour
    {
        static readonly string[] Models = Vehicles.Get(VehicleClass.Police).models;

        public Car Car { get; private set; }
        /// <summary>True once the player has driven off in it.</summary>
        public bool Taken { get; private set; }
        /// <summary>The officer at the wheel: gets out to chase a suspect on foot and back in to drive.</summary>
        public Occupant Officer { get; private set; }
        /// <summary>Times the officer has got out to chase on foot.</summary>
        public int FootChases { get; private set; }
        float m_nextFootChase;
        public float IdleFor { get; private set; }
        public float Driven { get; private set; }
        /// <summary>The player this car is after. Online, every police car is assigned to one player.</summary>
        public PlayerState Target;
        /// <summary>True while the target is wanted and this car is after them.</summary>
        public bool Chasing { get; private set; }
        /// <summary>Parked across the road as part of a roadblock: never drives, officers wait behind it.</summary>
        public bool Roadblock { get; private set; }
        /// <summary>A SWAT van (five stars): black-clad officers.</summary>
        public bool Swat { get; private set; }
        public float SetUpAt { get; private set; }

        int m_ni = -1, m_nj;
        float m_stuck, m_reverseUntil, m_nextShot, m_nextHail;
        bool m_replan;
        Light m_lamp;
        AudioSource m_siren;
        /// <summary>True while the siren is wailing.</summary>
        public bool SirenOn => m_siren != null && m_siren.isPlaying;
        public int Hails { get; private set; }
        /// <summary>Times the officer climbed out of this car after it overturned.</summary>
        public int Overturns { get; private set; }
        float m_overturnedFor;

        /// <summary>How many times a police siren has started (for tests).</summary>
        public static int SirensStarted { get; private set; }

        void UpdateSiren(bool on)
        {
            if (on && m_siren == null && Sfx.Ready)
            {
                m_siren = Sfx.AddLoop(gameObject, "Police/Siren", true, 0.85f);
                m_siren.minDistance = 12f;
                m_siren.maxDistance = 260f;
                m_siren.dopplerLevel = 0.6f;
            }
            if (m_siren == null) return;
            if (on && !m_siren.isPlaying) { m_siren.Play(); SirensStarted++; }
            else if (!on && m_siren.isPlaying) m_siren.Stop();
        }

        public static readonly string[] ModelNames = Models;

        /// <summary>Spawns a police car after a player (the local player if none is given). model: one of ModelNames, or random.</summary>
        public static PoliceCar Create(Vector3 position, Quaternion rotation, PlayerState target = null, string model = null, bool swat = false, bool roadblock = false)
        {
            Car car = Car.Spawn(VehicleClass.Police, position, rotation, 2, model ?? Models[Random.Range(0, Models.Length)]);
            car.name = "Police Car";
            car.ai = true;
            car.Locked = false;   // an officer is at the wheel: the door opens (and the car can be jacked)
            car.maxSpeed = 38f;
            car.acceleration = 17f;

            var cop = car.gameObject.AddComponent<PoliceCar>();
            cop.Car = car;
            cop.Target = target != null ? target : PlayerState.Local;
            cop.Swat = swat;
            cop.Roadblock = roadblock;
            cop.SetUpAt = Time.time;
            if (swat) car.name = "SWAT Van";
            // one officer per car: feature/carjack's Occupant (can be dragged out, chases on foot, aims and shoots),
            // wearing feature/characters' Quaternius police model
            cop.Officer = Occupant.SeatIn(car, Occupant.Role.Cop, Car.DriverSide, null, swat);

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

        StreetGrid m_grid;
        /// <summary>The streets this car routes along (the district it is in).</summary>
        public StreetGrid Grid => m_grid;

        void FixedUpdate()
        {
            Wanted wanted = Wanted.Instance;
            Chasing = false;
            if (Car == null || wanted == null)
                return;
            if (Car.Wrecked)
            {
                m_lamp.enabled = false;
                UpdateSiren(false);
                return;
            }

            if (Car.Driver != null)
            {
                // the player stole a police car
                if (!Taken)
                {
                    Taken = true;
                    Car.ai = false;
                    PlayerState thief = PlayerState.Of(Car.Driver);
                    if (thief != null)
                        thief.AddHeat("Stole a police car", 2);
                }
                m_lamp.enabled = false;
                UpdateSiren(false);
                return;
            }
            if (Taken)
                return;

            PlayerState suspect = Target;
            bool chasing = suspect != null && suspect.Stars > 0;
            Chasing = chasing;
            m_lamp.enabled = chasing;
            UpdateSiren(chasing);
            if (chasing)
                m_lamp.color = Mathf.Repeat(Time.time * 3f, 1f) < 0.5f ? new Color(1f, 0.1f, 0.1f) : new Color(0.15f, 0.3f, 1f);

            // if a tumble or crash already knocked the officer out of the seat (or left them mid-flee), this is
            // still an overturn climb-out: count it, stop a flee so they are free to act, then the car waits (INT-B3)
            bool overturned = Car != null && Car.transform.up.y < 0.35f;
            if (overturned && Officer != null && (!Officer.Seated || Officer.Busy) && Overturns == 0)
                Overturns++;
            if (overturned && Officer != null && Officer.Busy && !Officer.OnFootChase)
                Officer.FinishExit();
            // already counted an overturn climb-out: do not let them sit back down and drive the roof (INT-B3)
            if (overturned && Officer != null && Officer.Seated && Overturns >= 1)
            {
                Officer.FinishExit();
                Car.AiInput.Stop();
                return;
            }

            // the officer is out of the car (chasing on foot, or dragged out): the car waits
            if (Officer != null && !Officer.Seated)
            {
                Car.AiInput.Stop();
                return;
            }
            // on its roof or its side and going nowhere: the officer climbs out (and gives chase on foot) (INT-B3)
            if (Officer != null && Officer.Seated && !Officer.Busy && Car.transform.up.y < 0.35f
                && Car.Body != null && Car.Body.linearVelocity.magnitude < 6f)
            {
                m_overturnedFor += Time.fixedDeltaTime;
                if (m_overturnedFor > 1.2f)
                {
                    m_overturnedFor = 0f;
                    Overturns++;
                    if (chasing && suspect.Controller != null && suspect.Controller.CurrentCar == null)
                        Officer.ChaseOnFoot(suspect.Controller, this);
                    else
                        Officer.GetOut();
                    Car.AiInput.Stop();
                    return;
                }
            }
            else
                m_overturnedFor = 0f;

            // pulled up by a suspect on foot: get out and give chase
            if (Officer != null && chasing && suspect.Controller != null && suspect.Controller.CurrentCar == null && !suspect.Controller.Busy
                && Time.time >= m_nextFootChase && Mathf.Abs(Car.Speed) < 1.5f && !Officer.Busy
                && Vector3.Distance(transform.position, suspect.Controller.transform.position) < 14f)
            {
                m_nextFootChase = Time.time + 8f;
                FootChases++;
                Officer.ChaseOnFoot(suspect.Controller, this);
                Car.AiInput.Stop();
                return;
            }

            if (!chasing)
            {
                IdleFor += Time.fixedDeltaTime;
                Car.AiInput.Stop();
                return;
            }
            IdleFor = 0f;

            Vector3 pos = transform.position, target = suspect.Position;
            if (Roadblock)
            {
                Car.AiInput.Stop();
                Shoot(suspect, pos, target, Vector3.Distance(pos, target) < 38f);
                return;
            }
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
                if (m_ni < 0)
                {
                    // route on the suspect's district grid once the car is on or next to it (district edges share the
                    // highway lines), otherwise on whatever road the car is on
                    StreetGrid home = RoadNet.Nearest(target, true);
                    Rect hb = home != null ? home.Bounds : default;
                    bool near = home != null && pos.x > hb.xMin - 25f && pos.x < hb.xMax + 25f && pos.z > hb.yMin - 25f && pos.z < hb.yMax + 25f;
                    m_grid = near || (m_replan && home != null) ? home : RoadNet.Nearest(pos) ?? RoadNet.Core;
                    m_replan = false;
                    m_ni = m_grid.NearestI(pos.x); m_nj = m_grid.NearestJ(pos.z);
                }
                int pi = m_grid.NearestI(target.x), pj = m_grid.NearestJ(target.z);
                if (Vector3.Distance(pos, m_grid.Node(m_ni, m_nj)) < 10f && (m_ni != pi || m_nj != pj))
                {
                    int di = pi - m_ni, dj = pj - m_nj;
                    if (Mathf.Abs(di) >= Mathf.Abs(dj)) m_ni += (int)Mathf.Sign(di); else m_nj += (int)Mathf.Sign(dj);
                }
                destination = m_grid.Node(m_ni, m_nj);
                if (m_ni == pi && m_nj == pj)
                {
                    // at the junction nearest the suspect: drive along the road to the point level with them (long
                    // edges in the outer districts run hundreds of metres), then straight at them
                    Vector3 node = destination;
                    Rect gb = m_grid.Bounds;
                    Vector3 alongZ = new Vector3(node.x, node.y, Mathf.Clamp(target.z, gb.yMin, gb.yMax));
                    Vector3 alongX = new Vector3(Mathf.Clamp(target.x, gb.xMin, gb.xMax), node.y, node.z);
                    Vector3 kerbside = (alongZ - target).sqrMagnitude < (alongX - target).sqrMagnitude ? alongZ : alongX;
                    bool onLine = Mathf.Abs(kerbside.x - node.x) < 0.01f ? Mathf.Abs(pos.x - node.x) < 9f : Mathf.Abs(pos.z - node.z) < 9f;
                    if (Vector3.Distance(pos, node) < 10f || onLine)
                        {
                        bool there = Vector3.Distance(new Vector3(pos.x, 0f, pos.z), new Vector3(kerbside.x, 0f, kerbside.z)) < 8f;
                        destination = there ? target : kerbside;
                        // level with the suspect on a highway or another district's edge, still far off: re-plan on theirs
                        if (there && distance > 45f && m_grid != RoadNet.Nearest(target, true)) { m_ni = -1; m_replan = true; }
                    }
                }
            }
            else
            {
                m_ni = -1;
            }

            // two stars and up: officers open fire when they have a clear shot
            Shoot(suspect, pos, target, direct && distance < 38f);

            // on the loudhailer when right behind a suspect at the wheel
            if (direct && distance < 28f && suspect.Controller != null && suspect.Controller.CurrentCar != null && Time.time >= m_nextHail)
            {
                m_nextHail = Time.time + Random.Range(9f, 16f);
                Hails++;
                Sfx.PlayAt("Police/Megaphone", pos + Vector3.up * 1.5f, 1f);
            }

            float maxThrottle = 1f;
            if (!(direct && distance < 12f))
                destination = PassTraffic(pos, destination, suspect, !direct, ref maxThrottle);

            Vector3 local = transform.InverseTransformPoint(new Vector3(destination.x, pos.y, destination.z));
            float angle = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
            float steer = Mathf.Clamp(angle / 35f, -1f, 1f);
            float throttle = Mathf.Min(Mathf.Abs(angle) > 60f ? 0.55f : 1f, maxThrottle);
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

            // never follow a suspect into the sea: stop at the shore (INT-B4)
            Vector3 ahead = pos + transform.forward * (4f + Mathf.Abs(Car.Speed) * 0.6f);
            AtShore = throttle > 0f && Water.Depth(ahead) > 0.6f;
            if (AtShore)
            {
                throttle = 0f;
                handbrake = true;
            }
            // the officer drives through the same IVehicleInput command and car physics as the player
            Car.AiInput.Set(steer, Mathf.Max(0f, throttle), Mathf.Max(0f, -throttle), handbrake);
        }

        /// <summary>Two stars and up: officers open fire when they have a clear shot.</summary>
        /// <summary>Stopped at the water's edge rather than drive in after the suspect.</summary>
        public bool AtShore { get; private set; }

        void Shoot(PlayerState suspect, Vector3 pos, Vector3 target, bool clearShot)
        {
            Wanted wanted = Wanted.Instance;
            if (!clearShot || suspect.Stars < 2 || Time.time < m_nextShot || (wanted != null && wanted.calm))
                return;
            // an officer on the ground or reeling from a punch doesn't get a shot off
            if (Officer != null && Officer.Incapacitated)
                return;

            m_nextShot = Time.time + Random.Range(0.7f, 1.3f);
            PlayerController player = suspect.Controller;
            Vector3 from = pos + Vector3.up * 1.3f;
            bool hits = Random.value < 0.5f;
            Vector3 to = target + Vector3.up * 1.1f + (hits ? Vector3.zero : Random.insideUnitSphere * 1.5f);
            if (Sfx.Ready)
                Sfx.PlayAt("Weapons/Pistol", from, 0.8f);   // feature/sound's pistol
            Weapons.Tracer(from, to, new Color(1f, 0.85f, 0.6f));
            if (hits && player != null)
            {
                if (player.CurrentCar != null) player.CurrentCar.Damage(30f);
                else if (Cover.Exposed(player, from)) player.health -= 7f;   // behind cover the cover takes it
            }
        }

        void OnDestroy()
        {
            // an officer still in the seat goes with the car; one out on foot walks off on his own (Occupant)
            if (Officer != null && Officer.Seated)
                Destroy(Officer.gameObject);
        }

        /// <summary>
        /// Police cars drive down the middle of the road, but traffic keeps to lanes only 1.8 m either
        /// side of it and a car is 2 m wide, so a car on the centre line clipped every car it met. Each
        /// knock turned a traffic car into a loose physics car in the way, and a chase could stall
        /// (one covered 22 m in 4 s). Now the car picks a line along the road that clears every car
        /// ahead, follows it smoothly, and brakes when both lanes are blocked side by side.
        /// Returns the point to steer at; sets the most throttle allowed.
        /// </summary>
        Vector3 PassTraffic(Vector3 pos, Vector3 destination, PlayerState suspect, bool alongRoad, ref float throttle)
        {
            Vector3 ahead = destination - pos;
            ahead.y = 0f;
            float toGo = ahead.magnitude;
            if (toGo < 12f)
            {
                m_passOffset = 0f;   // turning at a junction or pulling up: no passing
                return destination;
            }
            // on a road the line is the road's own centre line, so the offset stays put as we move
            Vector3 axis = ahead / toGo;
            if (alongRoad)
                axis = Mathf.Abs(axis.x) >= Mathf.Abs(axis.z) ? new Vector3(Mathf.Sign(axis.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(axis.z));
            Vector3 right = new Vector3(axis.z, 0f, -axis.x);
            float speed = Mathf.Abs(Car.Speed);
            // on a road, look past the next junction too: the road usually runs on, and a car just
            // beyond the junction otherwise shows up too late to pass at speed
            float look = alongRoad ? 10f + speed * 1.4f : Mathf.Min(toGo, 10f + speed * 1.4f);
            float myLat = Vector3.Dot(pos - destination, right);

            Car suspectCar = suspect != null && suspect.Controller != null ? suspect.Controller.CurrentCar : null;
            s_blockers.Clear();
            foreach (Car other in Car.All)
            {
                if (other != null && other != Car && other != suspectCar && other.isActiveAndEnabled)
                    AddBlocker(other.transform, pos, destination, axis, right, look);
            }
            if (Traffic.Instance != null)
            {
                foreach (TrafficCar other in Traffic.Instance.Cars)
                {
                    if (other != null && other.isActiveAndEnabled)
                        AddBlocker(other.transform, pos, destination, axis, right, look);
                }
            }

            // the nearest car ahead and any beside it are what count now; cars further on get their
            // turn once these are passed. The line nearest where we are that clears them wins;
            // parked cars sit 3.2 m out, so the line stays within 1.9 m of the middle.
            float first = float.MaxValue;
            foreach (Vector4 bl in s_blockers)
                first = Mathf.Min(first, bl.x);
            for (int i = s_blockers.Count - 1; i >= 0; i--)
            {
                if (s_blockers[i].x > first + 12f)
                    s_blockers.RemoveAt(i);
            }

            float best = float.NaN;
            foreach (float candidate in Candidates())
            {
                if (Mathf.Abs(candidate) > MaxPassOffset || !Clear(candidate, PassMargin))
                    continue;
                if (float.IsNaN(best) || Mathf.Abs(candidate - myLat) < Mathf.Abs(best - myLat) - 0.01f)
                    best = candidate;
            }
            if (float.IsNaN(best))
            {
                // both lanes blocked side by side: keep the line and slow down until there is a gap
                if (!Clear(m_passOffset, 0f) && first < 6f + speed * 0.8f)
                    throttle = Mathf.Min(throttle, speed > 4f ? -0.6f : 0.2f);
            }
            else
            {
                m_passOffset = best;
            }

            // follow the chosen line: aim at a point on it a little ahead of us
            float lead = Mathf.Max(7f, speed * 0.55f);
            float along = Vector3.Dot(pos - destination, axis);
            return destination + axis * Mathf.Min(0f, along + lead) + right * m_passOffset;
        }

        // each car ahead in our way: x = distance ahead, y = offset from the line, z = half its width across the line
        static readonly List<Vector4> s_blockers = new List<Vector4>();
        static readonly List<float> s_candidates = new List<float>();
        float m_passOffset;
        /// <summary>How far from the middle of the road the car is lining up to pass traffic (metres, + is right).</summary>
        public float PassOffset => m_passOffset;

        static void AddBlocker(Transform other, Vector3 pos, Vector3 destination, Vector3 axis, Vector3 right, float look)
        {
            Vector3 p = other.position;
            float along = Vector3.Dot(p - pos, axis);
            float halfLength = Mathf.Abs(Vector3.Dot(other.forward, axis)) * 2.25f + Mathf.Abs(Vector3.Dot(other.right, axis)) * 1.05f;
            if (along + halfLength < -1f || along - halfLength > look)
                return;
            float halfWidth = Mathf.Abs(Vector3.Dot(other.right, right)) * 1.05f + Mathf.Abs(Vector3.Dot(other.forward, right)) * 2.25f;
            float lat = Vector3.Dot(p - destination, right);
            // only cars on our own road count (parallel roads and buildings' car parks are far to the side)
            if (Mathf.Abs(lat) - halfWidth > MaxPassOffset + HalfWidth + 1f)
                return;
            s_blockers.Add(new Vector4(Mathf.Max(0f, along - halfLength), lat, halfWidth, 0f));
        }

        /// <summary>Half the width of a police car, how far its line may stray from the middle, and the room it leaves when passing.</summary>
        // (the body is 2 m wide, but the corner spheres that carry it over kerbs reach 1.25 m out)
        const float HalfWidth = 1.25f, MaxPassOffset = 1.9f, PassMargin = 0.3f;

        static List<float> Candidates()
        {
            s_candidates.Clear();
            s_candidates.Add(0f);
            foreach (Vector4 b in s_blockers)
            {
                // just outside each car, with a little more room than the minimum
                s_candidates.Add(b.y - b.z - HalfWidth - PassMargin - 0.2f);
                s_candidates.Add(b.y + b.z + HalfWidth + PassMargin + 0.2f);
            }
            return s_candidates;
        }

        static bool Clear(float offset, float margin)
        {
            foreach (Vector4 b in s_blockers)
            {
                if (Mathf.Abs(b.y - offset) < b.z + HalfWidth + margin)
                    return false;
            }
            return true;
        }

        void OnCollisionEnter(Collision collision)
        {
            // ramming a police car makes things worse
            Car other = collision.rigidbody != null ? collision.rigidbody.GetComponent<Car>() : null;
            if (!Taken && other != null && other.Driver != null && collision.relativeVelocity.magnitude > 9f && PlayerState.Of(other) != null)
                PlayerState.Of(other).AddHeat("Rammed the police", 1, 8f);
        }
    }
}
