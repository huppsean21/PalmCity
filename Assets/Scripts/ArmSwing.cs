using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// Running arms the way Vice City and San Andreas run them: elbows bent near a right angle and the upper arms
    /// swinging against the legs (left arm forward with the right leg), hands going back past the hips, shoulders loose.
    /// The run and sprint clips already swing opposite the legs, but keep the hands in front of the body the whole
    /// stride, which reads as arms held stiffly forward. After the animator, this turns each upper arm in the body's
    /// side plane towards a target set by the opposite thigh, and holds the elbow in its running range. It only acts
    /// in plain locomotion at a jog or faster (not aiming, guarding, fighting, swimming or seated).
    /// </summary>
    [DefaultExecutionOrder(200)]
    public class ArmSwing : MonoBehaviour
    {
        /// <summary>Upper arm swing for a given thigh swing (both in degrees from straight down).</summary>
        public const float Gain = 0.85f;
        /// <summary>Where the arm swing is centred: a little behind straight down, so the hands pass the hips.</summary>
        public const float Bias = -12f;
        /// <summary>The elbow's running bend (inside angle), San Andreas run_player / sprint_civi ~ 80-100 degrees.</summary>
        public const float ElbowMin = 78f, ElbowMax = 100f;
        /// <summary>From this pace up the swing is fully on (jog 5.7 m/s); below WalkPace it is off.</summary>
        public const float WalkPace = 2.2f, JogPace = 4.2f;
        /// <summary>How far an upper arm may stand out from the body's side while the player walks, jogs or sprints
        /// (degrees in the side-to-side plane): San Andreas's arms stay close to the body, elbows bent and swinging
        /// fore and aft. The jog clip's shoulders and the airborne pose both hold them wider than that.</summary>
        public const float MaxAbduction = 24f;
        /// <summary>Tests: false switches the limit off so the clip's own abduction can be measured.</summary>
        public static bool LimitAbduction = true;

        Animator m_anim;
        Transform m_root;
        Vector3 m_last;
        float m_speed, m_weight, m_abWeight;
        // each thigh's average swing: sprinting carries the thighs forward on average, the arms swing about straight down
        float m_thighAvgL, m_thighAvgR;
        /// <summary>How much of the swing was applied last frame (0..1), for the smoke test.</summary>
        public float Weight => m_weight;

        void Awake()
        {
            m_anim = GetComponent<Animator>();
            m_root = transform.parent != null ? transform.parent : transform;
            m_last = m_root.position;
        }

        bool Moving()
        {
            if (m_anim == null || !m_anim.isHuman || m_anim.runtimeAnimatorController == null) return false;
            if (m_anim.layerCount > 1 && m_anim.GetLayerWeight(1) > 0.05f) return false;   // aiming or guard up
            AnimatorStateInfo st = m_anim.IsInTransition(0) ? m_anim.GetNextAnimatorStateInfo(0) : m_anim.GetCurrentAnimatorStateInfo(0);
            return st.IsName("Locomotion");
        }

        public const float SprintLean = 6f, SprintFrom = 6.0f, SprintPace = 6.7f;
        float m_lean;

        CharacterAnimator BodyAnim()
        {
            if (m_anim == null) return null;
            CharacterAnimator[] found = m_anim.GetComponentsInParent<CharacterAnimator>(true);
            for (int i = 0; i < found.Length; i++)
                if (found[i] != null && found[i].Anim == m_anim) return found[i];
            return found.Length > 0 ? found[0] : null;
        }

        void LateUpdate()
        {
            CharacterAnimator body = BodyAnim();
            // a door-handle reach (or a climb step) poses the arms after us (execution order 200); don't swing or
            // clamp abduction over it — Hold() would pull a reaching arm back to 24 deg and leave the palm 0.4 m short
            if (body != null && (body.ReachPose > 0.001f || body.StepInPose > 0.001f))
            {
                if (body.ReachPose > 0.001f) body.ApplyReachNow();
                if (body.StepInPose > 0.001f) body.ApplyStepInNow();
                return;
            }
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            Vector3 d = m_root.position - m_last; d.y = 0f;
            m_last = m_root.position;
            m_speed = Mathf.Lerp(m_speed, d.magnitude / dt, 1f - Mathf.Exp(-dt * 10f));
            bool locomotion = Moving();
            float want = locomotion ? Mathf.Clamp01((m_speed - WalkPace) / (JogPace - WalkPace)) : 0f;
            m_weight = Mathf.MoveTowards(m_weight, want, dt * 4f);
            // the arm-width limit holds in any ground locomotion, even a slow walk or pressed into a wall
            m_abWeight = Mathf.MoveTowards(m_abWeight, locomotion && LimitAbduction ? 1f : 0f, dt * 6f);
            Vector3 fwd = m_root.forward; fwd.y = 0f; fwd.Normalize();
            if (m_weight < 0.001f)
            {
                if (m_abWeight > 0.001f)
                {
                    Hold(HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, fwd, -1f);
                    Hold(HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, fwd, 1f);
                }
                return;
            }
            // a sprint leans the trunk into the run like San Andreas's (about 10 degrees at full speed; legs untouched)
            float sprint = Mathf.Clamp01((m_speed - SprintFrom) / (SprintPace - SprintFrom)) * m_weight;
            m_lean = Mathf.MoveTowards(m_lean, sprint, dt * 3f);
            Transform spine = m_anim.GetBoneTransform(HumanBodyBones.Spine);
            if (spine != null && m_lean > 0.001f) spine.rotation = Quaternion.AngleAxis(SprintLean * m_lean, Vector3.Cross(Vector3.up, fwd)) * spine.rotation;
            Arm(HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, fwd, ref m_thighAvgR, dt);
            Arm(HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, fwd, ref m_thighAvgL, dt);
            Hold(HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, fwd, -1f);
            Hold(HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, fwd, 1f);
        }

        /// <summary>Brings an upper arm that stands out from the body further than MaxAbduction back in line, turning it about the
        /// body's forward axis (the fore-and-aft swing is untouched). side is -1 for the left arm, +1 for the right (body's right
        /// is Cross(up, fwd)).</summary>
        void Hold(HumanBodyBones upper, HumanBodyBones lower, Vector3 fwd, float side)
        {
            if (m_abWeight < 0.001f) return;
            Transform u = m_anim.GetBoneTransform(upper), l = m_anim.GetBoneTransform(lower);
            if (u == null || l == null) return;
            Vector3 outward = Vector3.Cross(Vector3.up, fwd) * side;
            float ab = Abduction(u.position, l.position, outward);
            if (ab <= MaxAbduction) return;
            // rotate in the side-to-side plane towards straight down: axis = outward x down, a positive turn takes outward to down
            Vector3 axis = Vector3.Cross(outward, Vector3.down).normalized;
            u.rotation = Quaternion.AngleAxis((ab - MaxAbduction) * m_abWeight, axis) * u.rotation;
        }

        /// <summary>How far the upper arm stands out from the body's side, degrees in the side-to-side plane (0 = hanging
        /// straight down, 90 = straight out, negative = across the chest). <paramref name="outward"/> is the unit flat
        /// direction away from the body on this arm's side.</summary>
        public static float Abduction(Vector3 from, Vector3 to, Vector3 outward)
        {
            Vector3 v = to - from;
            return Mathf.Atan2(Vector3.Dot(v, outward), -v.y) * Mathf.Rad2Deg;
        }

        /// <summary>Angle in the body's side plane from straight down, forward positive.</summary>
        public static float Swing(Vector3 from, Vector3 to, Vector3 fwd)
        {
            Vector3 v = to - from;
            return Mathf.Atan2(Vector3.Dot(v, fwd), -v.y) * Mathf.Rad2Deg;
        }

        void Arm(HumanBodyBones upper, HumanBodyBones lower, HumanBodyBones hand, HumanBodyBones thigh, HumanBodyBones knee, Vector3 fwd, ref float thighAvg, float dt)
        {
            Transform u = m_anim.GetBoneTransform(upper), l = m_anim.GetBoneTransform(lower), h = m_anim.GetBoneTransform(hand);
            Transform t = m_anim.GetBoneTransform(thigh), k = m_anim.GetBoneTransform(knee);
            if (u == null || l == null || h == null || t == null || k == null) return;
            Vector3 side = Vector3.Cross(Vector3.up, fwd);   // the body's right
            // the upper arm: towards the opposite thigh's swing (the opposite leg forward = this arm forward)
            float now = Swing(u.position, l.position, fwd);
            float thighNow = Swing(t.position, k.position, fwd);
            thighAvg = Mathf.Lerp(thighAvg, thighNow, 1f - Mathf.Exp(-dt * 1.5f));   // over about a stride
            float target = Gain * (thighNow - thighAvg) + Bias;
            float turn = Mathf.DeltaAngle(now, target) * m_weight;
            u.rotation = Quaternion.AngleAxis(-turn, side) * u.rotation;   // about the right axis, negative swings forward
            // the elbow: keep the bend in the running range, folding the forearm forward and up
            Vector3 a = u.position - l.position, b = h.position - l.position;
            float bend = Vector3.Angle(a, b);
            float wantBend = Mathf.Clamp(bend, ElbowMin, ElbowMax);
            if (Mathf.Abs(wantBend - bend) > 0.5f)
            {
                Vector3 axis = Vector3.Cross(b, a);
                if (axis.sqrMagnitude < 1e-6f) axis = side;
                l.rotation = Quaternion.AngleAxis((bend - wantBend) * m_weight, axis.normalized) * l.rotation;
            }
        }
    }
}
