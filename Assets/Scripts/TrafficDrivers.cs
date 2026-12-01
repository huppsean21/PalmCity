using System.Collections.Generic;
using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// Bodies for the drivers seen at the wheel of passing traffic, kept in a pool: a car near the camera borrows one,
    /// poses it once (hips on the seat, hands on the wheel) and freezes it, so it costs only its drawing; a car that
    /// drives off hands it back. Taking a car out of the traffic keeps its driver (the same person gets dragged out).
    /// </summary>
    public static class TrafficDrivers
    {
        static readonly Stack<CharacterAnimator> s_pool = new Stack<CharacterAnimator>();
        static Transform s_root;
        /// <summary>Bodies made so far, and how many are at a wheel right now (for tests and the fps budget).</summary>
        public static int Built { get; private set; }
        public static int InUse { get; private set; }

        /// <summary>The object that carries a pooled body (Holder / Visual / Body).</summary>
        public static Transform Holder(CharacterAnimator body) => body.transform.parent.parent;

        public static CharacterAnimator Take(Occupant.Role role)
        {
            CharacterAnimator body = null;
            while (body == null && s_pool.Count > 0)
                body = s_pool.Pop();
            if (body == null)
            {
                if (s_root == null) s_root = new GameObject("Traffic Drivers").transform;
                var holder = new GameObject("Traffic Driver").transform;
                holder.SetParent(s_root, false);
                var visual = new GameObject("Visual").transform;
                visual.SetParent(holder, false);
                body = CharacterAnimator.Build(visual);
                // small and inside a car: not worth a shadow
                foreach (Renderer r in holder.GetComponentsInChildren<Renderer>(true))
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                Built++;
            }
            Holder(body).gameObject.SetActive(true);
            Occupant.Dress(body, role);
            InUse++;
            return body;
        }

        public static void Give(CharacterAnimator body)
        {
            if (body == null) return;
            InUse = Mathf.Max(0, InUse - 1);
            body.enabled = true;
            body.SetRide(0f);
            body.SetRideTargets(null, null, null, null, null);
            Transform holder = Holder(body);
            if (s_root == null) s_root = new GameObject("Traffic Drivers").transform;
            holder.SetParent(s_root, false);
            holder.gameObject.SetActive(false);
            s_pool.Push(body);
        }

        /// <summary>A body that has left the pool for good (its driver became a full Occupant, or went with its car).</summary>
        public static void Adopted(CharacterAnimator body)
        {
            InUse = Mathf.Max(0, InUse - 1);
        }
    }
}
