using UnityEngine;

namespace PalmCity
{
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
}
