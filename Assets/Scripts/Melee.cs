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
    /// The upper body giving way to a blow, laid over the hit clip: spine, chest and neck bend away from the fist
    /// with a quick spring (peak about 0.1 s in, gone by 0.55 s), harder for heavier moves, so a punch from the
    /// left throws the head to the right and one from behind pitches the body forward.
    /// </summary>
    public class HitReact : MonoBehaviour
    {
        public const float Seconds = 0.55f;
        Animator m_anim;
        Vector3 m_away;
        float m_at = -10f, m_power;
        /// <summary>Reactions played, and the biggest measured shift of the head away from the fist in the last one (m).</summary>
        public int Reactions { get; private set; }
        public float AwayShiftPeak { get; private set; }

        public void Struck(Animator anim, Vector3 from, Melee.Move move)
        {
            m_anim = anim;
            m_away = transform.position - from; m_away.y = 0f;
            m_away = m_away.sqrMagnitude > 0.0001f ? m_away.normalized : -transform.forward;
            m_power = move == Melee.Move.Hook ? 1.3f : move == Melee.Move.Cross ? 1.1f : 0.9f;
            m_at = Time.time;
            Reactions++;
            AwayShiftPeak = 0f;
        }

        void LateUpdate()
        {
            float t = Time.time - m_at;
            if (m_anim == null || t < 0f || t > Seconds) return;
            Transform hips = m_anim.GetBoneTransform(HumanBodyBones.Hips), head = m_anim.GetBoneTransform(HumanBodyBones.Head);
            if (hips == null || head == null) return;
            float before = Vector3.Dot(head.position - hips.position, m_away);
            // fast in, springy out: t*e^(1-t/k)/k peaks at 1 when t = k
            float k = 0.09f, env = (t / k) * Mathf.Exp(1f - t / k);
            Vector3 axis = Vector3.Cross(Vector3.up, m_away);
            Bend(HumanBodyBones.Spine, axis, 9f * env * m_power);
            Bend(HumanBodyBones.Chest, axis, 9f * env * m_power);
            Bend(HumanBodyBones.Neck, axis, 10f * env * m_power);
            float after = Vector3.Dot(head.position - hips.position, m_away);
            AwayShiftPeak = Mathf.Max(AwayShiftPeak, after - before);
        }

        void Bend(HumanBodyBones b, Vector3 axis, float deg)
        {
            Transform t = m_anim.GetBoneTransform(b);
            if (t != null) t.rotation = Quaternion.AngleAxis(deg, axis) * t.rotation;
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
            public bool knockdown;
        }

        // damage is San Andreas's figure times 1.5 (its peds take 100 health in more hits than ours were tuned for)
        public static readonly Spec[] Specs =
        {
            new Spec { move = Move.None },
            new Spec { move = Move.Jab,   state = "Jab",   duration = 0.43f, hitAt = 0.17f, damage = 9f,    reach = 1.6f },
            new Spec { move = Move.Cross, state = "Cross", duration = 0.77f, hitAt = 0.30f, damage = 13.5f, reach = 1.65f },
            new Spec { move = Move.Hook,  state = "Hook",  duration = 0.87f, hitAt = 0.40f, damage = 22.5f, reach = 1.75f, knockdown = true },
            new Spec { move = Move.Kick,  state = "Kick",  duration = 0.77f, hitAt = 0.32f, damage = 30f,   reach = 1.95f, knockdown = true },
            new Spec { move = Move.Stomp, state = "Stomp", duration = 0.93f, hitAt = 0.45f, damage = 37.5f, reach = 1.7f },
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
            if (m != null && m.Blocking)
            {
                m.BlockedDamage += amount * (1f - BlockLetsThrough);
                amount *= BlockLetsThrough;
            }
            player.health -= amount;
        }
    }
}
