using UnityEngine;

namespace PalmCity
{
    /// <summary>Tests: remembers what a body ran into (name and kind of the first few colliders, with the impact speed).</summary>
    public class SmokeCollisionLog : MonoBehaviour
    {
        readonly System.Text.StringBuilder m_log = new System.Text.StringBuilder();
        int m_count;
        public string Log => m_count == 0 ? "nothing" : m_log.ToString();
        // the police-chase form (fix/known-issues): name@speed of the first eight hard knocks
        readonly System.Collections.Generic.List<string> m_hits = new System.Collections.Generic.List<string>();
        public string Summary => m_hits.Count == 0 ? "none" : string.Join(",", m_hits);

        void OnCollisionEnter(Collision c)
        {
            if (c.collider != null && c.relativeVelocity.magnitude >= 4f && m_hits.Count < 8)
                m_hits.Add($"{c.collider.name}@{c.relativeVelocity.magnitude:F0}");
            if (c.collider == null || c.relativeVelocity.magnitude < 1.5f || m_count >= 6) return;
            m_count++;
            Transform t = c.collider.transform;
            string kind = c.collider.GetComponentInParent<Car>() != null ? "car" : c.collider.GetComponentInParent<Pedestrian>() != null ? "pedestrian" : c.collider.GetType().Name;
            m_log.Append($"{t.root.name}/{t.name} ({kind}) at {Time.time:F1}s {c.relativeVelocity.magnitude:F1} m/s at {transform.position.x:F0},{transform.position.z:F0}; ");
        }
    }
}
