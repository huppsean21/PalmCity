using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// Plants the feet on the real ground: the clips step on a flat floor at the body's root, so on a slope or a kerb
    /// the uphill foot would sink in and the downhill one hang in the air. Each foot keeps its height off the floor
    /// from the clip but measured from the ground under it, the hips drop as far as the lower foot needs, and the
    /// soles tilt with the surface. Runs in the base layer's IK pass (on the same object as the Animator).
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public class FootIK : MonoBehaviour
    {
        public float weight = 1f;
        /// <summary>How far a foot may be pulled up or down to meet the ground.</summary>
        public float reach = 0.5f;
        /// <summary>The body the feet belong to (its colliders are ignored by the ground probe).</summary>
        public Transform owner;

        Animator m_anim;
        float m_hips, m_ankle = -1f;
        // foot locking: a foot that touches down stays where it landed until it lifts (no skating)
        readonly float[] m_lowest = { 1f, 1f }, m_lockW = new float[2];
        readonly bool[] m_locked = new bool[2];
        readonly Vector3[] m_lockAt = new Vector3[2];
        Vector3 m_lastRoot;
        /// <summary>Feet held where they landed this frame (tests).</summary>
        public int LockedFeet => (m_lockW[0] > 0.5f ? 1 : 0) + (m_lockW[1] > 0.5f ? 1 : 0);
        public const float LockBand = 0.025f, LockSlack = 0.16f;
        /// <summary>Tests: how much the last frame lowered the hips.</summary>
        public float HipDrop => m_hips;

        void Awake() { m_anim = GetComponent<Animator>(); if (owner == null) owner = transform.root; }

        bool Ground(Vector3 at, out RaycastHit hit)
        {
            hit = default;
            float best = float.MaxValue;
            bool found = false;
            foreach (RaycastHit h in Physics.RaycastAll(at + Vector3.up * reach, Vector3.down, reach * 2f + 0.3f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (h.collider.transform.root == owner) continue;
                if (h.collider.GetComponentInParent<Pedestrian>() != null) continue;
                if (h.distance < best) { best = h.distance; hit = h; found = true; }
            }
            return found;
        }

        void OnAnimatorIK(int layer)
        {
            if (layer != 0 || m_anim == null || !m_anim.isHuman || weight <= 0f)
                return;
            AnimatorStateInfo st = m_anim.GetCurrentAnimatorStateInfo(0);
            bool onFeet = st.IsName("Locomotion") || st.IsName("Idle") || st.IsName("Walk") || st.IsName("Run") || st.IsName("Sprint")
                || st.IsName("Jab") || st.IsName("Cross") || st.IsName("Talk");
            if (!onFeet || m_anim.IsInTransition(0) && !st.IsName("Locomotion"))
            {
                m_hips = Mathf.MoveTowards(m_hips, 0f, Time.deltaTime);
                return;
            }
            Transform root = transform;
            float floor = root.position.y;
            if (m_ankle < 0f)
            {
                Transform f = m_anim.GetBoneTransform(HumanBodyBones.LeftFoot);
                m_ankle = f != null ? Mathf.Clamp(m_anim.leftFeetBottomHeight, 0.03f, 0.2f) : 0.08f;
            }

            float drop = 0f;
            var goals = new[] { AvatarIKGoal.LeftFoot, AvatarIKGoal.RightFoot };
            var targets = new Vector3[2];
            var rots = new Quaternion[2];
            var ok = new bool[2];
            for (int i = 0; i < 2; i++)
            {
                Vector3 p = m_anim.GetIKPosition(goals[i]);
                float lift = p.y - floor;   // the clip's own height of this foot off its flat floor
                if (!Ground(new Vector3(p.x, floor, p.z), out RaycastHit hit)) continue;
                targets[i] = new Vector3(p.x, hit.point.y + lift, p.z);
                rots[i] = Quaternion.FromToRotation(Vector3.up, hit.normal) * m_anim.GetIKRotation(goals[i]);
                ok[i] = true;
                drop = Mathf.Min(drop, targets[i].y - p.y);
            }
            // lock a planted foot in place while the body moves over it (on foot, moving, base locomotion only)
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            Vector3 mv = root.position - m_lastRoot; mv.y = 0f;
            m_lastRoot = root.position;
            bool moving = st.IsName("Locomotion") && !m_anim.IsInTransition(0) && mv.magnitude / dt > 0.6f && mv.magnitude / dt < 12f;
            bool anyLock = false;
            for (int i = 0; i < 2; i++)
            {
                if (!ok[i]) { m_locked[i] = false; m_lockW[i] = 0f; continue; }
                Vector3 anim = m_anim.GetIKPosition(goals[i]);
                float h = anim.y - floor;
                m_lowest[i] = Mathf.Min(m_lowest[i] + dt * 0.05f, h);   // the clip's own floor for this foot, drifting up slowly
                bool down = moving && h < m_lowest[i] + LockBand;
                Vector3 flatAnim = new Vector3(anim.x, 0f, anim.z);
                if (down && !m_locked[i]) { m_locked[i] = true; m_lockAt[i] = flatAnim; }
                if (!down || (flatAnim - m_lockAt[i]).magnitude > LockSlack) m_locked[i] = false;
                m_lockW[i] = Mathf.MoveTowards(m_lockW[i], m_locked[i] ? 1f : 0f, dt * (m_locked[i] ? 30f : 12f));
                if (m_lockW[i] > 0f)
                {
                    Vector3 held = Vector3.Lerp(flatAnim, m_lockAt[i], m_lockW[i]);
                    targets[i] = new Vector3(held.x, targets[i].y, held.z);
                    anyLock = true;
                }
            }

            // on flat ground with no foot held, the clip's own feet are already right: leave them alone
            bool flat = !anyLock;
            for (int i = 0; i < 2; i++)
                if (ok[i] && Mathf.Abs(targets[i].y - m_anim.GetIKPosition(goals[i]).y) > 0.015f) flat = false;
            if (flat && Mathf.Abs(m_hips) < 0.005f)
            {
                m_hips = 0f;
                return;
            }
            // the hips come down as far as the lower foot needs (never up: the legs can't stretch)
            m_hips = Mathf.MoveTowards(m_hips, Mathf.Max(drop, -reach), Time.deltaTime * 2.5f);
            m_anim.bodyPosition += Vector3.up * m_hips;
            for (int i = 0; i < 2; i++)
            {
                if (!ok[i]) continue;
                m_anim.SetIKPositionWeight(goals[i], weight);
                m_anim.SetIKRotationWeight(goals[i], weight * 0.8f);
                m_anim.SetIKPosition(goals[i], targets[i]);
                m_anim.SetIKRotation(goals[i], rots[i]);
            }
        }
    }
}
