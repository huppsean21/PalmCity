using System.Collections.Generic;
using UnityEngine;

namespace PalmCity
{
    /// <summary>Something a fist or a boot can land on: a person on the pavement or an officer out of his car.</summary>
    public interface IMeleeTarget
    {
        Transform Root { get; }
        /// <summary>Standing (or lying) there and alive, so a hit counts.</summary>
        bool CanBeHit { get; }
        /// <summary>On the ground: only a stomp reaches.</summary>
        bool IsDown { get; }
        bool IsPolice { get; }
        void TakeHit(MeleeHit hit);
    }

    public struct MeleeHit
    {
        public float damage;
        public bool knockdown;
        public Vector3 from;
        public PlayerState by;
        public Melee.Move move;
    }

    /// <summary>Shared hit reactions on the human controller (a flinch, or a knockdown, a moment lying there and getting up).</summary>
    public static class MeleeReactions
    {
        // San Andreas: HIT_front 0.6 s, KO_skid_front 1.1 s, getup_front 1.4 s
        public const float ReelSeconds = 0.6f, LieSeconds = 1.9f, DownSeconds = LieSeconds + 1.4f;

        public static void KnockDown(Animator anim, Transform body, Vector3 from)
        {
            Vector3 to = from - body.position;
            to.y = 0f;
            if (to.sqrMagnitude > 0.01f) body.rotation = Quaternion.LookRotation(to);   // knocked over backwards, away from the hit
            if (anim == null) return;
            anim.speed = 1f;
            anim.SetFloat(CharacterKit.GetUpSpeedId, 0f);
            anim.CrossFadeInFixedTime("Knockdown", 0.08f, 0);
        }

        public static void Flinch(Animator anim) => Flinch(anim, null, Vector3.zero, Melee.Move.None);

        /// <summary>A flinch that reads where the blow came from, like San Andreas's HIT_front / HIT_back / HIT_L /
        /// HIT_R: punches to the face snap the head, a blow from behind or a body shot folds the trunk, and the
        /// upper body gives way away from the fist (HitReact bends spine and neck over the clip).</summary>
        public static void Flinch(Animator anim, Transform body, Vector3 from, Melee.Move move)
        {
            if (anim == null) return;
            anim.speed = 1f;
            string clip = Random.value < 0.5f ? "HitHead" : "Hit";
            if (body != null)
            {
                Vector3 toFist = from - body.position; toFist.y = 0f;
                float front = toFist.sqrMagnitude > 0.0001f ? Vector3.Dot(body.forward, toFist.normalized) : 1f;
                // a face-high jab or cross from in front snaps the head; from behind, or a hook, is a body reel
                clip = front > 0.3f && (move == Melee.Move.Jab || move == Melee.Move.Cross) ? "HitHead" : front > 0.3f && move == Melee.Move.None ? clip : "Hit";
                HitReact hr = body.GetComponent<HitReact>();
                if (hr == null) hr = body.gameObject.AddComponent<HitReact>();
                hr.Struck(anim, from, move);
            }
            anim.CrossFadeInFixedTime(clip, 0.05f, 0);
        }
    }

    /// <summary>
    /// Fighting on foot, San Andreas style (standard fist style, timings from its ped.ifp fight data):
    /// attack chains a three-hit combo, jab 0.43 s / cross 0.77 s / hook 0.87 s (6 / 9 / 15 damage, the hook knocks
    /// down), pressed again in the second half of a move or just after it; too early is ignored, too late starts over
    /// with the jab. Running and attacking (or sprint while locked on) is a kick (20, knocks down); attacking a body on
    /// the ground is a stomp (25). Holding aim bare handed locks on to the nearest person in front (the body squares up
    /// and circles them); jump while locked on is a block that turns aside most of a hit. Muscle hits harder.
    /// Hitting an officer is a crime: it raises the wanted level.
    /// </summary>
    public class Melee : MonoBehaviour
    {
        public enum Move { None, Jab, Cross, Hook, Kick, Stomp }

        public struct Spec
        {
            public Move move;
            public string state;
            public float duration, hitAt, damage, reach;
            /// <summary>The chamber: the fist is drawn back and the trunk coils for this long before the blow travels (MEL-02).</summary>
            public float windUp;
            public bool knockdown;
        }

        // damage is San Andreas's figure times 1.5 (its peds take 100 health in more hits than ours were tuned for)
        public static readonly Spec[] Specs =
        {
            new Spec { move = Move.None },
            new Spec { move = Move.Jab,   state = "Jab",   duration = 0.43f, hitAt = 0.17f, windUp = 0.11f, damage = 9f,    reach = 1.6f },
            new Spec { move = Move.Cross, state = "Cross", duration = 0.77f, hitAt = 0.30f, windUp = 0.15f, damage = 13.5f, reach = 1.65f },
            new Spec { move = Move.Hook,  state = "Hook",  duration = 0.87f, hitAt = 0.40f, windUp = 0.24f, damage = 22.5f, reach = 1.75f, knockdown = true },
            new Spec { move = Move.Kick,  state = "Kick",  duration = 0.77f, hitAt = 0.32f, windUp = 0.18f, damage = 30f,   reach = 1.95f, knockdown = true },
            new Spec { move = Move.Stomp, state = "Stomp", duration = 0.93f, hitAt = 0.45f, windUp = 0.20f, damage = 37.5f, reach = 1.7f },
        };

        /// <summary>The next attack counts from this share of a combo move and up to ChainGrace after it ends.</summary>
        public const float ChainOpens = 0.45f, ChainGrace = 0.25f;
        public const float LockRange = 8f, LockKeep = 12f, LockCone = 75f;
        /// <summary>What a block lets through.</summary>
        public const float BlockLetsThrough = 0.25f;
        /// <summary>Fighters keep this far apart (root to root) while a punch or kick plays, so a lunging cross or hook
        /// lands the fist on the target instead of stepping the attacker's body into theirs.</summary>
        public const float MinGap = 1.05f;

        public Move Current { get; private set; }
        public int ComboStep { get; private set; }
        public bool Attacking => Current != Move.None && Time.time < m_moveEnds;
        public float MoveTime => Attacking ? Time.time - m_moveStarted : -1f;
        public IMeleeTarget Target { get; private set; }
        public bool LockedOn => Target != null;
        public bool Blocking { get; private set; }
        /// <summary>The sprint button kicks while locked on, so the movement code leaves it alone.</summary>
        public bool WantsKick => LockedOn;

        // for tests and the HUD
        public int HitsLanded { get; private set; }
        public float LastDamage { get; private set; }
        public IMeleeTarget LastHit { get; private set; }
        public Move LastMove { get; private set; }
        public float BlockedDamage { get; private set; }

        public const float AlarmRadius = 15f;
        float m_nextAlarm;
        PlayerController m_player;
        float m_moveStarted, m_moveEnds;
        bool m_hitDone, m_queued, m_sprintWas, m_fists;
        /// <summary>Tests: hold the lock-on without the aim button.</summary>
        public bool forceLock;

        void Awake() { m_player = GetComponent<PlayerController>(); }

        bool CanFight => m_player != null && m_player.CurrentCar == null && !m_player.Busy && !m_player.Frozen && m_player.health > 0f && (m_player.Swim == null || !m_player.Swim.Swimming)
            && (Game.Instance == null || Game.Instance.Arms == null || Game.Instance.Arms.Current == Weapons.Kind.Unarmed);

        void Update()
        {
            if (!CanFight)
            {
                Target = null;
                Blocking = false;
                if (m_player != null && m_player.Body != null) m_player.Body.SetBlock(false);
                return;
            }

            UpdateDodge();
            UpdateLock();
            bool jumpHeld = GameInput.Handbrake;
            Blocking = LockedOn && jumpHeld && !Attacking;
            Body?.SetBlock(Blocking);

            bool sprint = GameInput.Sprint;
            if (LockedOn && sprint && !m_sprintWas) Kick();
            m_sprintWas = sprint;

            if (Attacking) KeepGap();

            if (Current != Move.None)
            {
                Spec spec = Specs[(int)Current];
                float t = Time.time - m_moveStarted;
                if (!m_hitDone && t >= spec.hitAt)
                {
                    m_hitDone = true;
                    Strike(spec);
                }
                if (t >= spec.duration)
                {
                    if (m_queued && ComboStep > 0 && ComboStep < 3)
                    {
                        Begin(ComboStep == 1 ? Move.Cross : Move.Hook);
                        ComboStep++;
                    }
                    else if (t >= spec.duration + ChainGrace)
                    {
                        Current = Move.None;
                        ComboStep = 0;
                    }
                }
            }

            // fists clench while fighting (only on a change, so a vehicle or a test can set the grip in between)
            bool fists = LockedOn || Attacking || Blocking;
            if (fists != m_fists && Body != null && Body.Anim != null)
            {
                m_fists = fists;
                CharacterKit.SetGrip(Body.Anim, CharacterKit.Hand.Both, fists ? 1f : 0f);
            }
        }


        // ---------- dodge (MEL-06): a sidestep or a duck, brief invulnerability to melee, then a cooldown ----------
        public const float DodgeSeconds = 0.32f, DodgeInvulnerable = 0.4f, DodgeCooldown = 0.6f, DodgeDistance = 1.7f;
        float m_dodgeStart = -10f, m_invulUntil, m_nextDodge;
        Vector3 m_dodgeDir;
        float m_dodgeMoved;
        /// <summary>Melee blows pass through the player right now.</summary>
        public bool Invulnerable => Time.time < m_invulUntil;
        public bool Dodging => Time.time < m_dodgeStart + DodgeSeconds;
        public int Dodges { get; private set; }
        /// <summary>Blows that were turned aside by a dodge.</summary>
        public int Dodged { get; private set; }

        /// <summary>Sidesteps (toward the stick, else away from a locked-on opponent's line, else back) and ducks.</summary>
        public bool Dodge()
        {
            if (!CanFight || Attacking || Time.time < m_nextDodge) return false;
            Vector2 stick = GameInput.Move;
            Vector3 dir;
            if (stick.sqrMagnitude > 0.1f)
                dir = (Quaternion.Euler(0f, m_player.lookYaw, 0f) * new Vector3(stick.x, 0f, stick.y)).normalized;
            else if (Target != null && Target.Root != null)
            {
                Vector3 to = Target.Root.position - transform.position; to.y = 0f;
                dir = Vector3.Cross(Vector3.up, to.normalized);   // out of the line of the fist
            }
            else dir = -transform.forward;
            m_dodgeDir = dir;
            m_dodgeStart = Time.time;
            m_dodgeMoved = 0f;
            m_invulUntil = Time.time + DodgeInvulnerable;
            m_nextDodge = Time.time + DodgeCooldown;
            Dodges++;
            Blocking = false;
            Body?.PlayLanding(true);            // ducks low as he slips the blow
            Body?.SetMotion(0f, true);
            return true;
        }

        void UpdateDodge()
        {
            if (GameInput.DodgeDown) Dodge();
            if (!Dodging) return;
            float u = Mathf.Clamp01((Time.time - m_dodgeStart) / DodgeSeconds);
            float want = DodgeDistance * (1f - (1f - u) * (1f - u));
            float step = want - m_dodgeMoved;
            if (step > 0f)
            {
                var cc = GetComponent<CharacterController>();
                if (cc != null && cc.enabled) cc.Move(m_dodgeDir * step); else transform.position += m_dodgeDir * step;
                m_dodgeMoved = want;
            }
        }

        CharacterAnimator Body => m_player != null ? m_player.Body : null;

        void KeepGap()
        {
            if (Current == Move.Stomp || Target == null || Target.Root == null || Target.IsDown) return;
            Vector3 away = transform.position - Target.Root.position;
            away.y = 0f;
            float d = away.magnitude;
            if (d >= MinGap || d < 0.001f) return;
            Vector3 push = away / d * (MinGap - d);
            var cc = GetComponent<CharacterController>();
            if (cc != null && cc.enabled) cc.Move(push); else transform.position += push;
        }

        void UpdateLock()
        {
            bool want = forceLock || GameInput.Aim;
            if (!want) { Target = null; return; }
            if (Target != null)
            {
                bool keep = Target.Root != null && Target.CanBeHit && Vector3.Distance(Target.Root.position, transform.position) < LockKeep;
                if (keep) return;
                Target = null;
            }
            Target = Nearest(transform.position, transform.forward, LockRange, LockCone, true);
        }

        /// <summary>Everyone who can be hit right now.</summary>
        public static IEnumerable<IMeleeTarget> Targets()
        {
            if (Pedestrians.Instance != null)
                foreach (Pedestrian p in Pedestrians.Instance.All)
                    if (p != null && p.isActiveAndEnabled && p.CanBeHit) yield return p;
            foreach (Officer o in Officer.All)
                if (o != null && o.CanBeHit) yield return o;
            foreach (Occupant o in Occupant.All)
                if (o != null && o.isActiveAndEnabled && o.CanBeHit) yield return o;
        }

        /// <summary>The nearest target within range whose bearing is within cone degrees of forward.</summary>
        public static IMeleeTarget Nearest(Vector3 from, Vector3 forward, float range, float cone, bool includeDown)
        {
            IMeleeTarget best = null;
            float bestDist = range;
            forward.y = 0f;
            foreach (IMeleeTarget t in Targets())
            {
                if (!includeDown && t.IsDown) continue;
                Vector3 to = t.Root.position - from;
                to.y = 0f;
                float d = to.magnitude;
                if (d > bestDist) continue;
                if (d > 0.3f && forward.sqrMagnitude > 0.01f && Vector3.Angle(forward, to) > cone) continue;
                best = t;
                bestDist = d;
            }
            return best;
        }

        /// <summary>The attack button: the next hit of the combo, a running kick, or a stomp on someone down.</summary>
        public bool Attack()
        {
            if (!CanFight || Blocking)
                return false;
            IMeleeTarget near = LockedOn ? Target : Nearest(transform.position, transform.forward, 2.2f, 60f, true);
            bool downThere = near != null && near.IsDown && Vector3.Distance(near.Root.position, transform.position) < 2.2f;

            if (!Attacking && Current == Move.None || Current == Move.Kick || Current == Move.Stomp)
            {
                if (Attacking) return false;
                if (downThere) return Begin(Move.Stomp);
                if (m_player.GroundSpeed > CharacterKit.RunClipSpeed + 0.4f) return Begin(Move.Kick);
                ComboStep = 1;
                return Begin(Move.Jab);
            }

            // in a combo: inside the window queues the next hit
            Spec spec = Specs[(int)Current];
            float t = Time.time - m_moveStarted;
            if (ComboStep >= 3)
            {
                if (t < spec.duration) return false;
                ComboStep = 1;   // after the hook, a fresh combo
                return downThere ? Begin(Move.Stomp) : Begin(Move.Jab);
            }
            if (t < spec.duration * ChainOpens)
                return false;   // too early: ignored
            if (t <= spec.duration)
            {
                m_queued = true;
                return true;
            }
            if (t <= spec.duration + ChainGrace)
            {
                Begin(ComboStep == 1 ? Move.Cross : Move.Hook);
                ComboStep++;
                return true;
            }
            ComboStep = 1;
            return Begin(Move.Jab);
        }

        /// <summary>A front kick (sprint while locked on, or attacking at a run).</summary>
        public bool Kick()
        {
            if (!CanFight || Attacking || Blocking)
                return false;
            ComboStep = 0;
            return Begin(Move.Kick);
        }

        bool Begin(Move move)
        {
            Spec spec = Specs[(int)move];
            Current = move;
            LastMove = move;
            m_moveStarted = Time.time;
            m_moveEnds = Time.time + spec.duration;
            m_hitDone = false;
            m_queued = false;
            if (Target != null && Target.Root != null)
            {
                Vector3 to = Target.Root.position - transform.position;
                to.y = 0f;
                if (to.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(to);
            }
            Body?.PlayMove(spec.state);
            Body?.PlayChamber(spec.windUp, move == Move.Cross ? 1 : -1, move == Move.Hook ? 1.3f : 1f);
            return true;
        }

        void Strike(Spec spec)
        {
            IMeleeTarget t = null;
            bool stomp = spec.move == Move.Stomp;
            if (Target != null && Target.CanBeHit && Target.IsDown == stomp
                && Vector3.Distance(Target.Root.position, transform.position) <= spec.reach + (stomp ? 0.4f : 0f))
                t = Target;
            if (t == null)
            {
                IMeleeTarget n = Nearest(transform.position, transform.forward, spec.reach + (stomp ? 0.4f : 0f), 55f, stomp);
                if (n != null && n.IsDown == stomp) t = n;
            }
            if (t == null)
                return;
            float muscle = Game.Instance != null && Game.Instance.Life != null ? Game.Instance.Life.Muscle / 100f : 0f;
            var hit = new MeleeHit
            {
                damage = spec.damage * (1f + muscle),
                knockdown = spec.knockdown,
                from = transform.position,
                by = PlayerState.Of(m_player),
                move = spec.move,
            };
            t.TakeHit(hit);
            // a fight is trouble: people within earshot panic, flee or join in (MEL-10)
            if (Pedestrians.Instance != null && Time.time >= m_nextAlarm) { m_nextAlarm = Time.time + 0.6f; Pedestrians.Instance.Alarm(transform.position, AlarmRadius); }
            HitsLanded++;
            LastDamage = hit.damage;
            LastHit = t;
            if (Sfx.Ready) Sfx.Play(Sfx.Land, spec.knockdown ? 0.9f : 0.7f);
        }

        /// <summary>Someone's fist reaching the player: a block turns most of it aside.</summary>
        public static void HurtPlayer(PlayerController player, float amount)
        {
            if (player == null) return;
            Melee m = player.Fists;
            if (m != null && m.Invulnerable) { m.Dodged++; return; }
            if (m != null && m.Blocking)
            {
                m.BlockedDamage += amount * (1f - BlockLetsThrough);
                amount *= BlockLetsThrough;
            }
            player.health -= amount;
        }
    }
}
