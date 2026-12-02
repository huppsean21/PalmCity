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
        /// <summary>How long the legs take to go from the clip's own feet to planted on uneven ground, and back. One frame of
        /// "not flat" (a car's sill or a kerb edge under one foot's probe, say) used to flip the whole IK solve on at full weight
        /// and drop the hips by up to 8 cm in that frame; now it is a ramp, so a probe flicker is a few millimetres.</summary>
        public const float PlantBlendSeconds = 0.15f;
        float m_plant;
        /// <summary>Tests: how much the last frame lowered the hips.</summary>
        public float HipDrop => m_hips;
        /// <summary>Tests: what the last IK pass did. 0 = left alone (not on feet / flat), 1 = flat ground (rigid shift only), 2 = feet planted with the IK solve.</summary>
        public int DbgMode { get; private set; }
        public float DbgDrop { get; private set; }

        bool? m_hasSeated;
        bool HasSeated()
        {
            if (m_hasSeated == null)
            {
                m_hasSeated = false;
                foreach (AnimatorControllerParameter q in m_anim.parameters)
                    if (q.nameHash == CharacterKit.SeatedId) m_hasSeated = true;
            }
            return m_hasSeated.Value;
        }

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
            Transform root = transform;
            // the character controller rests its skin width above the floor: the clips stand on the root, so on
            // foot the whole body comes down by that gap (a rigid shift, no leg IK) to put the soles on the ground
            float gap = 0f;
            bool seated = HasSeated() && m_anim.GetBool(CharacterKit.SeatedId);
            if (!seated && Ground(root.position, out RaycastHit below))
            {
                float g = root.position.y - below.point.y;
                if (g > 0.005f && g < 0.15f) gap = g;
            }
            DbgMode = 0; DbgDrop = 0f;
            if (!onFeet || m_anim.IsInTransition(0) && !st.IsName("Locomotion"))
            {
                if (m_plant > 0f) { m_plant = 0f; SetFootWeights(0f); }
                m_hips = Mathf.MoveTowards(m_hips, -gap, Time.deltaTime);
                if (Mathf.Abs(m_hips) > 0.0005f) m_anim.bodyPosition += Vector3.up * m_hips;
                return;
            }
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
            var ground = new float[2];
            for (int i = 0; i < 2; i++)
            {
                Vector3 p = m_anim.GetIKPosition(goals[i]);
                float lift = p.y - floor;   // the clip's own height of this foot off its flat floor
                if (!Ground(new Vector3(p.x, floor, p.z), out RaycastHit hit)) continue;
                targets[i] = new Vector3(p.x, hit.point.y + lift, p.z);
                rots[i] = Quaternion.FromToRotation(Vector3.up, hit.normal) * m_anim.GetIKRotation(goals[i]);
                ok[i] = true;
                ground[i] = hit.point.y;
                drop = Mathf.Min(drop, targets[i].y - p.y);
            }
            // on flat ground the clip's own feet are already right: leave them alone (the IK solve would nudge the
            // planted foot about and read as sliding)
            // (judged against the ground under the body itself, so the controller's skin gap above the floor
            // doesn't count as uneven ground and pull both legs every frame)
            bool flat = Ground(root.position, out RaycastHit under);
            for (int i = 0; i < 2 && flat; i++)
                if (ok[i] && Mathf.Abs(ground[i] - under.point.y) > 0.015f) flat = false;
            // blend between the clip's own feet (flat) and the planted solve (uneven) instead of switching: a mode flip
            // on one frame (the far-side start of the car entry, a drop of 0.08 m on one frame) was a visible leg pop
            m_plant = Mathf.MoveTowards(m_plant, flat ? 0f : 1f, Time.deltaTime / PlantBlendSeconds);
            if (m_plant <= 0f)
            {
                DbgMode = 1;
                SetFootWeights(0f);
                m_hips = Mathf.MoveTowards(m_hips, -gap, Time.deltaTime);
                m_anim.bodyPosition += Vector3.up * m_hips;
                return;
            }
            // the hips come down as far as the lower foot needs (never up: the legs can't stretch), faded in with the plant
            DbgMode = 2; DbgDrop = drop;
            float wantHips = Mathf.Lerp(-gap, Mathf.Max(drop, -reach), m_plant);
            m_hips = Mathf.MoveTowards(m_hips, wantHips, Time.deltaTime * Mathf.Lerp(1f, 2.5f, m_plant));
            m_anim.bodyPosition += Vector3.up * m_hips;
            float w = weight * Mathf.SmoothStep(0f, 1f, m_plant);
            for (int i = 0; i < 2; i++)
            {
                if (!ok[i]) { m_anim.SetIKPositionWeight(goals[i], 0f); m_anim.SetIKRotationWeight(goals[i], 0f); continue; }
                m_anim.SetIKPositionWeight(goals[i], w);
                m_anim.SetIKRotationWeight(goals[i], w * 0.8f);
                m_anim.SetIKPosition(goals[i], targets[i]);
                m_anim.SetIKRotation(goals[i], rots[i]);
            }
        }

        void SetFootWeights(float w)
        {
            m_anim.SetIKPositionWeight(AvatarIKGoal.LeftFoot, w);
            m_anim.SetIKPositionWeight(AvatarIKGoal.RightFoot, w);
            m_anim.SetIKRotationWeight(AvatarIKGoal.LeftFoot, w);
            m_anim.SetIKRotationWeight(AvatarIKGoal.RightFoot, w);
        }
    }
}
