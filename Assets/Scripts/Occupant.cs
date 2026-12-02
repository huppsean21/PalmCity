using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// A person who drives or rides: a driver sitting behind the wheel of a car taken out of the traffic,
    /// a rider on a bike, or a police officer in a cruiser. They get in and out through the doors the
    /// San Andreas way (walk to the door, open it, climb in, close it; the reverse to get out). The player
    /// can drag them out of their seat (a carjack): they land on the ground, get up and flee, fight back,
    /// or (gang members) pull a gun. All of it is animated in code on the same body rig as the player.
    /// </summary>
    public class Occupant : MonoBehaviour, IMeleeTarget
    {
        public enum Role { Civilian, Gang, Cop }
        public enum Reaction { Flee, Fight, Weapon }
        public enum Phase { Seated, Climbing, Dragged, Down, OnFoot }

        public static readonly List<Occupant> All = new List<Occupant>();
        /// <summary>Gang colours: a gang member's shirt (green, purple, yellow).</summary>
        static readonly Color[] GangColours = { new Color(0.12f, 0.45f, 0.16f), new Color(0.36f, 0.16f, 0.46f), new Color(0.78f, 0.66f, 0.12f) };

        public Role role;
        public Reaction reaction;
        public float health = 100f;
        public Phase phase { get; private set; } = Phase.OnFoot;
        /// <summary>The car they sit in (or last sat in).</summary>
        public Car Car { get; private set; }
        public int Side { get; private set; }
        public CharacterAnimator Body { get; private set; }
        /// <summary>True once the player has dragged (or knocked) them out of their seat.</summary>
        public bool Jacked { get; private set; }
        /// <summary>Speaks with a woman's voice (the "F" voice banks).</summary>
        public bool female;
        /// <summary>Lines spoken (victim shouts, insults, screams), for tests.</summary>
        public int LinesSpoken { get; private set; }
        public string LastLine { get; private set; }
        float m_nextLine;

        /// <summary>Shouts a line from a voice bank ("Voice/Victim" and so on) in this person's voice, from their head.</summary>
        public void Say(string bank, bool force = false)
        {
            if (!Sfx.Ready || (!force && Time.time < m_nextLine)) return;
            m_nextLine = Time.time + 1.2f;
            string id = female && bank.StartsWith("Voice/") && bank != "Voice/Grunt" && bank != "Voice/Jacker" && bank != "Voice/Panic" ? bank + "F" : bank;
            LinesSpoken++;
            LastLine = id;
            Sfx.PlayAt(id, transform.position + Vector3.up * 1.6f, 0.9f);
        }
        /// <summary>When they last hit the ground (for tests and pictures).</summary>
        public float LandedAt { get; private set; } = -100f;
        /// <summary>What they did after being thrown out: "flee", "fight", "weapon", or "" before.</summary>
        public string ReactedWith { get; private set; } = "";
        public bool Busy => m_routine != null;
        // what feature/characters' officer checks look at, now on the occupant that drives the police car
        public Animator Anim => Body != null ? Body.Anim : null;
        public string Variant => Body != null ? Body.Variant : "";
        /// <summary>Out of the car on foot (chasing, aiming).</summary>
        public bool Out => phase == Phase.OnFoot;
        /// <summary>True at any time since spawning that this officer stood aiming a pistol.</summary>
        public bool HasAimed { get; private set; }
        /// <summary>A police officer's pistol, in the right hand while aiming.</summary>
        public Transform Gun { get; private set; }
        public Transform Hand => Body != null ? Body.HandBone : null;

        // ---- fighting on foot (feature/movement's melee, written for the old Officer; police are Occupants now) ----
        public Transform Root => transform;
        public bool CanBeHit => phase != Phase.Seated && !Dead && Body != null;
        public bool IsDown => Down;
        public bool IsPolice => role == Role.Cop;
        /// <summary>Knocked off his feet (a hook, a kick, thrown from the car): lying there, then getting up.</summary>
        public bool Down => Time.time < m_downUntil || phase == Phase.Down;
        /// <summary>Can't shoot right now: down, reeling from a punch, or dead.</summary>
        public bool Incapacitated => Dead || Down || Time.time < m_reelUntil;
        /// <summary>Tests and pictures: stay standing beside the car whatever the wanted level.</summary>
        public bool HoldOut;
        float m_downUntil, m_reelUntil;

        public void TakeHit(MeleeHit hit)
        {
            if (!CanBeHit) return;
            Hurt(hit.damage, true, hit.by, hit.from);   // health, heat (assaulting an officer) and death, as for any blow
            if (Dead || Anim == null) return;
            if (hit.knockdown)
            {
                MeleeReactions.KnockDown(Anim, transform, hit.from);
                m_downUntil = Time.time + MeleeReactions.DownSeconds;
            }
            else
            {
                MeleeReactions.Flinch(Anim, transform, hit.from, hit.move);
                m_reelUntil = Time.time + MeleeReactions.ReelSeconds;
            }
        }

        /// <summary>Tests and pictures: get out and stand at the car door.</summary>
        public void StepOut()
        {
            HoldOut = true;
            if (phase == Phase.Seated && !Busy) GetOut();
        }
        public bool Seated => phase == Phase.Seated;
        public bool Lying => phase == Phase.Down;
        public int Punches { get; private set; }
        public int Shots { get; private set; }

        Transform m_visual;
        Coroutine m_routine;
        float m_lie;          // 0 standing .. 1 lying on the back
        float m_lieDir;       // which way they fell (yaw)
        float m_bornAt;
        bool m_riding, m_driving;

        /// <summary>How high above the car's seat point the body's feet sit when seated.</summary>
        public const float SeatLift = 0f;
        /// <summary>Stars a cop adds for a carjacking they saw, and how far they see.</summary>
        public const float WitnessRange = 45f;

        // ---- making people ----

        public static Occupant Create(Role role, Vector3 position, Quaternion rotation, CharacterAnimator body = null, bool swat = false)
        {
            var go = new GameObject(role == Role.Cop ? "Police Officer" : role == Role.Gang ? "Gang Driver" : "Driver");
            go.transform.SetPositionAndRotation(position, rotation);
            var o = go.AddComponent<Occupant>();
            o.role = role;
            o.m_bornAt = Time.time;
            if (body != null && body.transform.parent != null)
            {
                // the traffic driver who was already at the wheel: same person, same clothes
                Transform holder = body.transform.parent.parent;
                o.m_visual = body.transform.parent;
                o.m_visual.SetParent(go.transform, false);
                o.m_visual.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                body.enabled = true;
                foreach (Renderer r in o.m_visual.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                if (holder != null) Destroy(holder.gameObject);
                o.Body = body;
            }
            else
            {
                o.m_visual = new GameObject("Visual").transform;
                o.m_visual.SetParent(go.transform, false);
                if (role == Role.Cop)
                {
                    // feature/characters' Quaternius police model, in the (SWAT) uniform
                    o.Body = CharacterAnimator.Build(o.m_visual, CharacterKit.OfficerPath, swat ? "SWAT" : "Officer", new Dictionary<string, Color>
                    {
                        { "Swat", swat ? Officer.SwatUniform : Officer.Uniform }, { "Swat_Black", new Color(0.04f, 0.04f, 0.05f) }, { "Visor", new Color(0.05f, 0.07f, 0.10f) },
                    });
                    if (o.Body.Anim != null) o.Body.Anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    o.Gun = CharacterKit.MakePistol(o.Body.HandBone != null ? o.Body.HandBone : o.Body.transform);
                    o.Gun.gameObject.SetActive(false);
                }
                else
                {
                    o.Body = CharacterAnimator.Build(o.m_visual);
                    o.Dress();
                }
            }
            o.reaction = role == Role.Cop ? Reaction.Weapon
                : role == Role.Gang ? (Random.value < 0.8f ? Reaction.Weapon : Reaction.Fight)
                : (Random.value < 0.68f ? Reaction.Flee : Reaction.Fight);
            All.Add(o);
            return o;
        }

        void Dress() => Dress(Body, role);

        /// <summary>Skin, hair and clothes for a driver: officers in uniform, gang members in their colours.</summary>
        public static void Dress(CharacterAnimator Body, Role role)
        {
            if (Body == null) return;
            Color[] skins = { new Color(0.93f, 0.76f, 0.62f), new Color(0.78f, 0.57f, 0.42f), new Color(0.55f, 0.38f, 0.26f), new Color(0.36f, 0.24f, 0.16f) };
            Color[] hairs = { new Color(0.08f, 0.06f, 0.05f), new Color(0.3f, 0.2f, 0.1f), new Color(0.6f, 0.45f, 0.25f), new Color(0.55f, 0.55f, 0.55f) };
            Body.SetColor("skin", skins[Random.Range(0, skins.Length)]);
            Body.SetColor("hair", hairs[Random.Range(0, hairs.Length)]);
            Body.SetHair(Random.Range(0, Mathf.Max(1, Body.HairStylesAvailable)), Random.value < 0.3f);
            if (role == Role.Cop)
            {
                Body.SetColor("shirt", new Color(0.13f, 0.18f, 0.34f));
                Body.SetColor("jeans", new Color(0.08f, 0.09f, 0.14f));
                Body.SetColor("shoe", new Color(0.05f, 0.05f, 0.05f));
            }
            else if (role == Role.Gang)
            {
                Body.SetColor("shirt", GangColours[Random.Range(0, GangColours.Length)]);
                Body.SetColor("jeans", new Color(0.2f, 0.24f, 0.32f));
                Body.SetColor("shoe", new Color(0.9f, 0.9f, 0.88f));
            }
            else
            {
                Body.SetColor("shirt", Random.ColorHSV(0f, 1f, 0.2f, 0.7f, 0.3f, 0.85f));
                Body.SetColor("jeans", Random.ColorHSV(0.55f, 0.7f, 0.2f, 0.6f, 0.15f, 0.5f));
            }
        }

        /// <summary>Who drives this kind of car: officers in police cars, gang members in lowriders and muscle cars.</summary>
        public static Role RoleFor(VehicleSpec spec)
        {
            if (spec == null) return Role.Civilian;
            if (spec.cls == VehicleClass.Police) return Role.Cop;
            if ((spec.cls == VehicleClass.Lowrider || spec.cls == VehicleClass.Muscle) && Random.value < 0.6f) return Role.Gang;
            return Role.Civilian;
        }

        /// <summary>Puts a new driver straight into a car's seat (behind the wheel, or astride a bike).</summary>
        public static Occupant SeatIn(Car car, Role role, int side = Car.DriverSide, CharacterAnimator body = null, bool swat = false)
        {
            if (car == null) return null;
            Occupant o = Create(role, car.SeatPositionOf(side), car.transform.rotation, body, swat);
            o.Sit(car, side);
            return o;
        }

        void Sit(Car car, int side)
        {
            Car = car;
            Side = side;
            m_riding = car.Spec != null && car.Spec.riderVisible;
            if (side == Car.DriverSide) car.NpcDriver = this;
            phase = Phase.Seated;
            m_lie = 0f;
            m_driving = !m_riding && side == Car.DriverSide && car.HasCabin;
            if (m_riding)
            {
                Body.SetSeated(0f);
                Body.SetRide(1f, 0f, car.Spec.pedal ? 1f : 0f, car.Spec.riderLean);
                Body.SetRideTargets(car.AnchorSeat, car.AnchorFootL, car.AnchorFootR, car.AnchorGripL, car.AnchorGripR);
            }
            else if (m_driving)
            {
                AtWheel(Body, car);
                FollowSeat();
                Body.SnapRide();
            }
            else
            {
                Body.SetSeated(1f);
            }
            FollowSeat();
        }

        void LeaveSeat()
        {
            if (Car != null && Car.NpcDriver == this) Car.NpcDriver = null;
            if (m_riding || m_driving)
            {
                Body.SetRide(0f);
                Body.SetRideTargets(null, null, null, null, null);
            }
            m_riding = m_driving = false;
        }

        /// <summary>Puts a body behind a car's wheel in plain view (the same pose as the player's).</summary>
        public static void AtWheel(CharacterAnimator body, Car car)
        {
            body.SetSeated(0f);
            body.SetRide(1f, 0f, 0f, 0f);
            body.SetDriveTargets(car.CabinSeat, car.CabinBack, car.CabinRoof, car.CabinFootL, car.CabinFootR, car.CabinGripL, car.CabinGripR, car.CabinScale);
        }

        /// <summary>Sitting behind the wheel in plain view (a car with cab markers).</summary>
        public bool AtTheWheel => m_driving;

        void FollowSeat()
        {
            if (Car == null) return;
            if (m_riding)
                transform.SetPositionAndRotation(Car.RiderSeatPosition, Car.RiderRotation);
            else if (m_driving)
                transform.SetPositionAndRotation(Car.SeatPosition, Car.transform.rotation);
            else
                transform.SetPositionAndRotation(Car.SeatPositionOf(Side) + Car.transform.up * SeatLift, Car.transform.rotation);
        }

        void OnDestroy() { All.Remove(this); if (Car != null && Car.NpcDriver == this) Car.NpcDriver = null; }

        void Update()
        {
            if (phase == Phase.Seated)
            {
                if (Car == null) { Destroy(gameObject); return; }   // the car was tidied away
                if (Car.Wrecked) { phase = Phase.OnFoot; LeaveSeat(); Body.SetSeated(0f); SnapToGround(); }
                else
                {
                    FollowSeat();
                    if (m_riding) Body.SetRide(1f, Car.PedalPhase, Car.Spec.pedal ? 1f : 0f, Car.Spec.riderLean);
                }
            }
            m_visual.localRotation = Quaternion.Euler(0f, m_lieDir, 0f) * Quaternion.Euler(-88f * m_lie, 0f, 0f) * Quaternion.Euler(0f, -m_lieDir, 0f);
            if (m_flinch > 0f)
            {
                // a jolt away from the blow that settles back in a third of a second
                m_flinch = Mathf.MoveTowards(m_flinch, 0f, Time.deltaTime * 3f);
                FlinchAngle = 11f * Mathf.Sin(m_flinch * Mathf.PI * 0.5f) * (Dead ? 0f : 1f);
                m_visual.localRotation = Quaternion.AngleAxis(FlinchAngle, m_flinchAxis) * m_visual.localRotation;
            }
            else FlinchAngle = 0f;
            m_visual.localPosition = new Vector3(0f, 0.12f * m_lie, 0f);

            // people left behind far from everyone tidy themselves away
            if (phase != Phase.Seated && m_routine == null && Time.time - m_bornAt > 8f)
            {
                Camera cam = Camera.main;
                if (cam == null || Vector3.Distance(cam.transform.position, transform.position) > 90f) Destroy(gameObject);
            }
        }

        // ---- getting hurt: punched through the window or the open door, or shot ----

        public bool Dead { get; private set; }
        public int HitsTaken { get; private set; }
        public float HitAt { get; private set; } = -100f;
        /// <summary>"punch" or "shot": what last hurt them.</summary>
        public string HitBy { get; private set; } = "";
        /// <summary>True once a hit made them jump out of their seat.</summary>
        public bool BailedOut { get; private set; }
        /// <summary>How far the body is jolted by the last hit right now, degrees (0 when still).</summary>
        public float FlinchAngle { get; private set; }
        float m_flinch;
        Vector3 m_flinchAxis = Vector3.right;

        /// <summary>
        /// A punch or a bullet. They flinch away from it; at the wheel they then bail out of the car and react
        /// (run, fight, or shoot back); with no health left they slump out of the car or fall where they stand.
        /// </summary>
        public void Hurt(float damage, bool punch, PlayerState by, Vector3 from)
        {
            if (Dead) return;
            health -= damage;
            HitsTaken++;
            HitAt = Time.time;
            HitBy = punch ? "punch" : "shot";
            Vector3 away = transform.position - from; away.y = 0f;
            Vector3 local = transform.InverseTransformDirection(away.sqrMagnitude > 0.001f ? away.normalized : -transform.forward);
            // tip away from the blow: about the axis square to it
            m_flinchAxis = new Vector3(local.z, 0f, -local.x);
            if (m_flinchAxis.sqrMagnitude < 0.01f) m_flinchAxis = Vector3.right;
            m_flinchAxis.Normalize();
            m_flinch = 1f;
            Sfx.PlayAt(punch ? (damage >= 20f ? "Melee/HitHeavy" : "Melee/Hit") : "Weapons/Impact", transform.position + Vector3.up * 1.2f, punch ? 0.9f : 0.6f);
            Say("Voice/Pain", health <= 0f);
            PlayerController foe = by != null ? by.GetComponent<PlayerController>() : null;
            if (by != null)
            {
                if (health <= 0f) by.AddHeat(role == Role.Cop ? "Killed a police officer" : "Killed someone", role == Role.Cop ? 2 : 1, 4f);
                else if (role == Role.Cop) by.AddHeat("Assaulted a police officer", 2, 10f);
                else by.AddHeat("Assault", 1, 25f);
            }
            if (health <= 0f) { Die(); return; }
            if (phase == Phase.Seated) Run(BailOut(foe));
        }

        IEnumerator BailOut(PlayerController foe)
        {
            BailedOut = true;
            yield return new WaitForSeconds(0.25f);   // the flinch first
            yield return GetOutRoutine(null);
            yield return React(foe);
        }

        void Die()
        {
            Dead = true;
            health = 0f;
            if (m_routine != null) { StopCoroutine(m_routine); m_routine = null; }
            Car car = Car;
            int side = Side;
            bool inSeat = phase == Phase.Seated || phase == Phase.Climbing;
            LeaveSeat();
            Body.SetSeated(0f);
            Body.SetAim(0f);
            Body.SetMotion(0f, true);
            if (inSeat && car != null)
            {
                // slumps out through the door
                car.SetDoor(side, true);
                transform.SetPositionAndRotation(Grounded(car.ExitPositionOf(side)), FacingOut(car, side));
            }
            m_lieDir = Random.Range(-30f, 30f);
            Run(Collapse());
        }

        IEnumerator Collapse()
        {
            phase = Phase.Down;
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.5f)
            {
                m_lie = Mathf.SmoothStep(0f, 1f, t);
                yield return null;
            }
            m_lie = 1f;
            LandedAt = Time.time;
        }

        /// <summary>The person a punch thrown from here lands on: in front, within range, and reachable (a seated one only through their window or open door).</summary>
        public static Occupant InReach(Vector3 from, Vector3 forward, float range)
        {
            Occupant best = null;
            float bestD = range;
            forward.y = 0f;
            forward.Normalize();
            foreach (Occupant o in All)
            {
                if (o == null || o.Dead || o.Body == null) continue;
                Vector3 to = o.Body.Hips.position - from; to.y = 0f;
                float d = to.magnitude;
                if (d > bestD || (d > 0.1f && Vector3.Dot(to / d, forward) < 0.45f)) continue;
                if (o.phase == Phase.Seated && (o.Car == null || !o.Car.CanReachIn(o.Side, from))) continue;
                best = o; bestD = d;
            }
            return best;
        }

        /// <summary>
        /// The person a bullet hits: the closest whose body (hips to head) passes within a torso's width of the ray,
        /// before anything solid; a seated one is also hit through their own car's glass and doors.
        /// </summary>
        public static Occupant RayHit(Vector3 origin, Vector3 dir, float solidDistance, Collider solid, out float at)
        {
            Occupant best = null;
            at = float.MaxValue;
            Car shell = solid != null ? solid.GetComponentInParent<Car>() : null;
            foreach (Occupant o in All)
            {
                if (o == null || o.Dead || o.Body == null) continue;
                float t = RayToBody(origin, dir, o.Body);
                if (t < 0f) continue;
                float limit = solidDistance + (shell != null && shell == o.Car ? 4f : 0f);
                if (t <= limit && t < at) { best = o; at = t; }
            }
            return best;
        }

        /// <summary>How far along a ray it passes through a body (hips to the top of the head, about a torso wide); -1 if it misses.</summary>
        public static float RayToBody(Vector3 origin, Vector3 dir, CharacterAnimator body, float radius = 0.26f)
        {
            Vector3 a = body.Hips.position, b = body.HeadTopPosition;
            Vector3 u = dir.normalized, v = b - a, w = origin - a;
            float aa = 1f, bb = Vector3.Dot(u, v), cc = Vector3.Dot(v, v), dd = Vector3.Dot(u, w), ee = Vector3.Dot(v, w);
            float den = aa * cc - bb * bb;
            float sc = den < 1e-6f ? 0f : (bb * ee - cc * dd) / den;
            float tc = den < 1e-6f ? 0f : (aa * ee - bb * dd) / den;
            tc = Mathf.Clamp01(tc);
            sc = Mathf.Max(0f, Vector3.Dot(a + v * tc - origin, u));
            float dist = Vector3.Distance(origin + u * sc, a + v * tc);
            return dist <= radius ? sc : -1f;
        }

        // ---- getting in and out ----

        /// <summary>
        /// Stops a flee or other long exit and leaves them standing, free to act. An officer knocked out of an
        /// overturned car (INT-B3) must not stay Busy fleeing for 10 s.
        /// </summary>
        public void FinishExit()
        {
            if (m_routine != null) { StopCoroutine(m_routine); m_routine = null; }
            if (phase == Phase.Seated || phase == Phase.Climbing)
            {
                LeaveSeat();
                Body.SetSeated(0f);
                SnapToGround();
            }
            if (phase != Phase.Down && !Dead)
                phase = Phase.OnFoot;
        }

        /// <summary>Climbs out through their door and stands beside the car.</summary>
        public void GetOut(System.Action then = null) { Run(GetOutRoutine(then)); }

        /// <summary>Walks to a car's door, opens it, climbs in and closes it.</summary>
        public void GetIn(Car car, int side = Car.DriverSide, System.Action then = null) { Run(GetInRoutine(car, side, then)); }

        /// <summary>Gets out in a hurry and runs from the player (someone climbing in by the other door).</summary>
        public void Scram(PlayerController from) { Run(ScramRoutine(from)); }

        IEnumerator ScramRoutine(PlayerController from)
        {
            Jacked = true;
            yield return GetOutRoutine(null);
            ReactedWith = "flee";
            yield return Flee(from, 10f);
        }

        void Run(IEnumerator routine)
        {
            if (m_routine != null) StopCoroutine(m_routine);
            m_routine = StartCoroutine(Wrap(routine));
        }

        IEnumerator Wrap(IEnumerator routine)
        {
            yield return routine;
            m_routine = null;
        }

        IEnumerator Glide(System.Func<Vector3> target, System.Func<Quaternion> facing, float seconds)
        {
            Vector3 fromPos = transform.position;
            Quaternion fromRot = transform.rotation;
            for (float t = 0f; t < 1f; t += Time.deltaTime / seconds)
            {
                float k = Mathf.SmoothStep(0f, 1f, t);
                transform.SetPositionAndRotation(Vector3.Lerp(fromPos, target(), k), Quaternion.Slerp(fromRot, facing(), k));
                yield return null;
            }
            transform.SetPositionAndRotation(target(), facing());
        }

        Quaternion FacingDoor(Car car, int side) => Quaternion.LookRotation(car.transform.right * (side == Car.DriverSide ? 1f : -1f), Vector3.up);
        Quaternion FacingOut(Car car, int side) => Quaternion.LookRotation(car.transform.right * (side == Car.DriverSide ? -1f : 1f), Vector3.up);

        IEnumerator GetOutRoutine(System.Action then)
        {
            Car car = Car;
            if (car == null || phase != Phase.Seated) { then?.Invoke(); yield break; }
            phase = Phase.Climbing;
            int side = Side;
            if (!m_riding)
            {
                car.SetDoor(side, true);
                for (float w = 0f; w < 0.6f && car.DoorAngleOf(side) < Car.DoorOpenAngle * 0.8f; w += Time.deltaTime) yield return null;
            }
            bool riding = m_riding;
            LeaveSeat();
            Body.SetSeated(0f);
            Body.SetMotion(1.5f, true);
            Vector3 stand = car.ExitPositionOf(side);
            yield return Glide(() => Grounded(stand), () => FacingOut(car, side), riding ? 0.35f : 0.5f);
            Body.SetMotion(0f, true);
            if (!riding)
            {
                car.SetDoor(side, false);
                yield return new WaitForSeconds(0.25f);
            }
            phase = Phase.OnFoot;
            then?.Invoke();
        }

        IEnumerator GetInRoutine(Car car, int side, System.Action then)
        {
            if (car == null || car.Wrecked || car.Overturned || phase == Phase.Seated) { then?.Invoke(); yield break; }
            phase = Phase.OnFoot;
            yield return WalkTo(() => car != null ? car.ExitPositionOf(side) : transform.position, 3.2f, 6f);
            if (car == null || car.Wrecked || car.Overturned || (side == Car.DriverSide && (car.NpcDriver != null || car.Driver != null))) { then?.Invoke(); yield break; }
            phase = Phase.Climbing;
            bool riding = car.Spec != null && car.Spec.riderVisible;
            yield return Glide(() => car.ExitPositionOf(side), () => FacingDoor(car, side), 0.2f);
            if (!riding)
            {
                car.SetDoor(side, true);
                for (float w = 0f; w < 0.6f && car.DoorAngleOf(side) < Car.DoorOpenAngle * 0.8f; w += Time.deltaTime) yield return null;
                Body.SetSeated(1f);
                yield return Glide(() => car.SeatPositionOf(side) + car.transform.up * SeatLift, () => car.transform.rotation, 0.45f);
            }
            else
            {
                Body.SetRide(1f, 0f, 0f, car.Spec.riderLean);
                yield return Glide(() => car.RiderSeatPosition, () => car.RiderRotation, 0.35f);
            }
            Sit(car, side);
            if (!riding)
            {
                car.SetDoor(side, false);
                yield return new WaitForSeconds(0.25f);
            }
            then?.Invoke();
        }

        /// <summary>Walks (or runs) to a point on the ground, going round the car rather than through it.</summary>
        IEnumerator WalkTo(System.Func<Vector3> target, float speed, float timeout)
        {
            Body.SetSeated(0f);
            for (float t = 0f; t < timeout; t += Time.deltaTime)
            {
                Vector3 to = target() - transform.position;
                to.y = 0f;
                if (to.magnitude < 0.2f) break;
                Vector3 step = to.normalized * Mathf.Min(to.magnitude, speed * Time.deltaTime);
                transform.position = Grounded(transform.position + step);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to.normalized), 540f * Time.deltaTime);
                Body.SetMotion(speed, true);
                yield return null;
            }
            Body.SetMotion(0f, true);
        }

        // ---- carjacking ----

        /// <summary>
        /// The player pulls them out of the seat by the open door and throws them down. They lie on the ground
        /// a moment, get up, and react. dragSeconds: how long the pull takes.
        /// </summary>
        public void BeDraggedOut(PlayerController by, float dragSeconds = 0.6f) { Run(DraggedOut(by, dragSeconds)); }

        IEnumerator DraggedOut(PlayerController by, float dragSeconds)
        {
            Car car = Car;
            int side = Side;
            bool riding = m_riding;
            Jacked = true;
            phase = Phase.Dragged;
            LeaveSeat();
            Body.SetSeated(0f);
            Body.SetAim(0f);
            Vector3 outward = car != null ? car.transform.right * (side == Car.DriverSide ? -1f : 1f) : -transform.right;
            Vector3 back = car != null ? -car.transform.forward : -transform.forward;
            Vector3 door = car != null ? car.ExitPositionOf(side) : transform.position;
            // the scuffle: grabbed clothes, a grunt, and the owner yelling about their car
            Sfx.PlayAt("Vehicles/Struggle", transform.position + Vector3.up, 0.9f);
            Sfx.PlayAt("Voice/Grunt", transform.position + Vector3.up * 1.5f, 0.6f);
            Say(role == Role.Cop ? "Voice/Insult" : "Voice/Victim", true);
            // out of the seat to the door, still facing forward, as if hauled by the collar
            Vector3 from = transform.position;
            Quaternion fromRot = transform.rotation;
            for (float t = 0f; t < 1f; t += Time.deltaTime / dragSeconds)
            {
                float k = Mathf.SmoothStep(0f, 1f, t);
                Vector3 p = Vector3.Lerp(from, door + outward * 0.3f, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * (riding ? 0.1f : 0.25f);
                transform.SetPositionAndRotation(p, Quaternion.Slerp(fromRot, Quaternion.LookRotation(-outward), k));
                yield return null;
            }
            // thrown to the ground: a short arc and a fall onto the back
            Sfx.PlayAt("Vehicles/Struggle", transform.position + Vector3.up, 0.6f);
            Vector3 start = transform.position;
            Vector3 land = Grounded(door + outward * 1.9f + back * 0.7f);
            m_lieDir = 0f;
            transform.rotation = Quaternion.LookRotation(-outward);   // facing the car, falling away from it
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.42f)
            {
                Vector3 p = Vector3.Lerp(start, land, t) + Vector3.up * Mathf.Sin(t * Mathf.PI) * 0.35f;
                transform.position = p;
                m_lie = Mathf.SmoothStep(0f, 1f, t);
                yield return null;
            }
            transform.position = land;
            m_lie = 1f;
            phase = Phase.Down;
            LandedAt = Time.time;
            Sfx.PlayAt("Melee/BodyFall", land, 1f);
            Run(GetUpAndReact(by));
        }

        /// <summary>Knocked straight out of the seat without the drag (a crash, a shove off a bike, a test).</summary>
        public void Throw(PlayerController by, Vector3 outward)
        {
            if (m_routine != null) { StopCoroutine(m_routine); m_routine = null; }
            Jacked = true;
            LeaveSeat();
            Body.SetSeated(0f);
            transform.SetPositionAndRotation(Grounded(transform.position + outward.normalized * 1.6f), Quaternion.LookRotation(-outward));
            m_lie = 1f;
            phase = Phase.Down;
            LandedAt = Time.time;
            Run(GetUpAndReact(by));
        }

        IEnumerator GetUpAndReact(PlayerController foe)
        {
            yield return new WaitForSeconds(1.3f);
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.55f)
            {
                m_lie = 1f - Mathf.SmoothStep(0f, 1f, t);
                yield return null;
            }
            m_lie = 0f;
            phase = Phase.OnFoot;
            yield return React(foe);
        }

        /// <summary>What they do about the player once on their feet: run, fight, or (gang members, officers) shoot.</summary>
        IEnumerator React(PlayerController foe)
        {
            if (foe == null) { ReactedWith = "flee"; Say("Voice/Flee"); yield return Flee(null, 10f); yield break; }
            Say(reaction == Reaction.Flee ? (Random.value < 0.5f ? "Voice/Scream" : "Voice/Flee") : "Voice/Insult", true);
            switch (reaction)
            {
                case Reaction.Fight: ReactedWith = "fight"; yield return Fight(foe, 14f); break;
                case Reaction.Weapon: ReactedWith = "weapon"; yield return Shoot(foe, 10f); break;
                default: ReactedWith = "flee"; yield return Flee(foe, 12f); break;
            }
            if (role != Role.Cop) yield return Flee(foe, 8f);
        }

        IEnumerator Flee(PlayerController from, float seconds)
        {
            Vector3 away = from != null ? transform.position - from.transform.position : transform.forward;
            away.y = 0f;
            if (away.sqrMagnitude < 0.01f) away = transform.forward;
            away.Normalize();
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                if (from != null && t > 1f)
                {
                    Vector3 a = transform.position - from.transform.position; a.y = 0f;
                    if (a.sqrMagnitude > 0.01f) away = Vector3.Slerp(away, a.normalized, Time.deltaTime);
                }
                transform.position = Grounded(transform.position + away * 6.2f * Time.deltaTime);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(away), 360f * Time.deltaTime);
                Body.SetMotion(6.2f, true);
                yield return null;
            }
            Body.SetMotion(0f, true);
        }

        /// <summary>Runs at the player and throws punches (an angry driver, or a cop without the will to shoot).</summary>
        public IEnumerator Fight(PlayerController foe, float seconds, bool hit = true)
        {
            float nextPunch = 0f;
            for (float t = 0f; t < seconds && foe != null && health > 0f; t += Time.deltaTime)
            {
                Vector3 to = foe.transform.position - transform.position; to.y = 0f;
                float d = to.magnitude;
                if (foe.CurrentCar != null && d > 12f) break;   // drove off
                if (d > 0.05f) transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to / d), 540f * Time.deltaTime);
                if (d > 1.3f)
                {
                    float speed = d > 4f ? 5.8f : 2.5f;
                    transform.position = Grounded(transform.position + to / d * Mathf.Min(d - 1.2f, speed * Time.deltaTime));
                    Body.SetMotion(speed, true);
                    Body.SetAim(0f);
                }
                else
                {
                    Body.SetMotion(0f, true);
                    // a jab: the arm snaps out and back
                    float since = t - (nextPunch - 0.9f);
                    Body.SetAim(hit && since < 0.25f ? 1f : 0f);
                    if (hit && t >= nextPunch)
                    {
                        nextPunch = t + 0.9f;
                        Punches++;
                        Sfx.PlayAt("Melee/Whoosh", transform.position + Vector3.up * 1.3f, 0.5f);
                        Sfx.PlayAt("Melee/Hit", foe.transform.position + Vector3.up * 1.3f, 0.8f);
                        if (Random.value < 0.3f) Say("Voice/Insult");
                        if (foe.CurrentCar == null) foe.health -= 5f;
                        else foe.CurrentCar.Damage(8f);
                    }
                }
                yield return null;
            }
            Body.SetAim(0f);
            Body.SetMotion(0f, true);
        }

        /// <summary>Pulls a pistol and shoots at the player (gang members and police).</summary>
        public IEnumerator Shoot(PlayerController foe, float seconds)
        {
            float nextShot = 0.6f;
            for (float t = 0f; t < seconds && foe != null && health > 0f; t += Time.deltaTime)
            {
                Vector3 to = foe.transform.position - transform.position; to.y = 0f;
                float d = to.magnitude;
                if (d > 40f) break;
                if (d > 0.05f) transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to / d), 540f * Time.deltaTime);
                Body.SetAim(1f);
                if (Gun != null && !Gun.gameObject.activeSelf) Gun.gameObject.SetActive(true);
                if (t > 0.2f) HasAimed = true;
                if (d > 14f)
                {
                    transform.position = Grounded(transform.position + to / d * 4.5f * Time.deltaTime);
                    Body.SetMotion(4.5f, true);
                }
                else Body.SetMotion(0f, true);
                if (t >= nextShot && d < 30f)
                {
                    nextShot = t + Random.Range(0.6f, 1.1f);
                    Shots++;
                    Vector3 muzzle = Body.RightHand != null ? Body.RightHand.position : transform.position + Vector3.up * 1.3f;
                    bool hits = Random.value < 0.4f;
                    Vector3 aim = foe.transform.position + Vector3.up * 1.1f + (hits ? Vector3.zero : Random.insideUnitSphere * 1.4f);
                    if (Sfx.Ready) Sfx.PlayAt("Weapons/Pistol", muzzle, 0.8f);
                    Weapons.Tracer(muzzle, aim, new Color(1f, 0.85f, 0.6f));
                    if (hits)
                    {
                        if (foe.CurrentCar != null) foe.CurrentCar.Damage(25f);
                        else foe.health -= 6f;
                    }
                }
                yield return null;
            }
            Body.SetAim(0f);
            Body.SetMotion(0f, true);
            if (Gun != null) Gun.gameObject.SetActive(false);
        }

        // ---- police on foot ----

        /// <summary>An officer out of the car: chases the suspect on foot, then walks back and gets in again.</summary>
        public void ChaseOnFoot(PlayerController suspect, PoliceCar unit)
        {
            Run(ChaseRoutine(suspect, unit));
        }

        public bool OnFootChase { get; private set; }
        public PlayerState ChaseSuspect { get; private set; }

        IEnumerator ChaseRoutine(PlayerController suspect, PoliceCar unit)
        {
            OnFootChase = true;
            Car car = Car;
            yield return GetOutRoutine(null);
            PlayerState state = PlayerState.Of(suspect);
            ChaseSuspect = state;
            float onFoot = 0f;
            while (suspect != null && state != null && state.Stars > 0 && onFoot < 40f)
            {
                Vector3 to = suspect.transform.position - transform.position; to.y = 0f;
                if (suspect.CurrentCar != null || to.magnitude > 30f) break;   // back to the car to give chase
                if (state.Stars >= 2) yield return Shoot(suspect, 1.5f);
                else yield return Fight(suspect, 1.5f, false);   // one star: just closes in to make the arrest
                onFoot += 1.5f;
            }
            // an overturned car cannot be driven; stay on foot rather than climbing back in (INT-B3)
            if (car != null && !car.Wrecked && !car.Overturned && car.Driver == null && car.NpcDriver == null)
                yield return GetInRoutine(car, Car.DriverSide, null);
            OnFootChase = false;
            ChaseSuspect = null;
            if (!Seated)
            {
                // no car to go back to (called off, or taken): walk away and go off duty
                yield return Flee(null, 4f);
                Destroy(gameObject);
            }
        }

        // ---- helpers ----

        static readonly RaycastHit[] s_hits = new RaycastHit[8];

        /// <summary>The point on the ground below (or just above) p, ignoring cars and people.</summary>
        public static Vector3 Grounded(Vector3 p)
        {
            int n = Physics.RaycastNonAlloc(p + Vector3.up * 1.6f, Vector3.down, s_hits, 4f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.NegativeInfinity;
            for (int i = 0; i < n; i++)
            {
                if (s_hits[i].rigidbody != null || s_hits[i].collider is CharacterController) continue;
                if (s_hits[i].point.y > best) best = s_hits[i].point.y;
            }
            if (!float.IsNegativeInfinity(best)) p.y = best;
            return p;
        }

        void SnapToGround() { transform.position = Grounded(transform.position); transform.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized + Vector3.forward * 0.0001f); }

        /// <summary>
        /// Did a police officer see something happen at this point? Officers in their cars or on foot within
        /// WitnessRange with nothing solid (buildings) between them. Returns the officer's position.
        /// </summary>
        public static bool CopSees(Vector3 at, out Vector3 witness)
        {
            witness = Vector3.zero;
            var eyes = new List<Vector3>();
            if (Wanted.Instance != null)
                foreach (PoliceCar cop in Wanted.Instance.Cops)
                    if (cop != null && cop.Car != null && !cop.Car.Wrecked && !cop.Taken) eyes.Add(cop.transform.position + Vector3.up * 1.3f);
            foreach (Occupant o in All)
                if (o != null && o.role == Role.Cop && o.phase != Phase.Down && !o.Jacked) eyes.Add(o.transform.position + Vector3.up * 1.6f);
            Vector3 target = at + Vector3.up * 1.2f;
            foreach (Vector3 eye in eyes)
            {
                if (Vector3.Distance(eye, target) > WitnessRange) continue;
                if (Blocked(eye, target)) continue;
                witness = eye;
                return true;
            }
            return false;
        }

        static readonly RaycastHit[] s_line = new RaycastHit[16];

        static bool Blocked(Vector3 a, Vector3 b)
        {
            Vector3 d = b - a;
            int n = Physics.RaycastNonAlloc(a, d.normalized, s_line, d.magnitude, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                Collider c = s_line[i].collider;
                if (s_line[i].rigidbody != null || c is CharacterController) continue;   // cars and people don't block the view
                if (c.bounds.size.y < 1.2f) continue;                                   // kerbs, low walls, the ground
                return true;
            }
            return false;
        }
    }
}
