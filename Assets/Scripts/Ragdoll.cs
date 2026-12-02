using System.Collections.Generic;
using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// GTA V-style deaths: the body goes limp and falls under physics instead of playing a canned death clip,
    /// carried the way the blow or the bullet or the car pushed it. Built at the moment of death from the
    /// humanoid bones (hips, chest, head, upper and lower arms and legs: eleven bodies joined by limited joints),
    /// frozen once it has settled so a street of bodies costs nothing, and taken apart again when the person
    /// is reused from the pool.
    /// </summary>
    public class Ragdoll : MonoBehaviour
    {
        public const float Mass = 70f, SettleSpeed = 0.15f, SettleHold = 0.8f, MaxAwake = 7f;

        struct Part { public HumanBodyBones bone, child, parent; public float mass, radius; public bool box, sphere; public float swing; }

        static readonly Part[] Parts =
        {
            new Part { bone = HumanBodyBones.Hips, child = HumanBodyBones.Spine, parent = HumanBodyBones.LastBone, mass = 0.17f, radius = 0.15f, box = true },
            new Part { bone = HumanBodyBones.Spine, child = HumanBodyBones.Neck, parent = HumanBodyBones.Hips, mass = 0.2f, radius = 0.15f, box = true, swing = 25f },
            new Part { bone = HumanBodyBones.Head, child = HumanBodyBones.LastBone, parent = HumanBodyBones.Spine, mass = 0.07f, radius = 0.11f, sphere = true, swing = 35f },
            new Part { bone = HumanBodyBones.LeftUpperArm, child = HumanBodyBones.LeftLowerArm, parent = HumanBodyBones.Spine, mass = 0.035f, radius = 0.055f, swing = 70f },
            new Part { bone = HumanBodyBones.LeftLowerArm, child = HumanBodyBones.LeftHand, parent = HumanBodyBones.LeftUpperArm, mass = 0.03f, radius = 0.045f, swing = 70f },
            new Part { bone = HumanBodyBones.RightUpperArm, child = HumanBodyBones.RightLowerArm, parent = HumanBodyBones.Spine, mass = 0.035f, radius = 0.055f, swing = 70f },
            new Part { bone = HumanBodyBones.RightLowerArm, child = HumanBodyBones.RightHand, parent = HumanBodyBones.RightUpperArm, mass = 0.03f, radius = 0.045f, swing = 70f },
            new Part { bone = HumanBodyBones.LeftUpperLeg, child = HumanBodyBones.LeftLowerLeg, parent = HumanBodyBones.Hips, mass = 0.1f, radius = 0.075f, swing = 50f },
            new Part { bone = HumanBodyBones.LeftLowerLeg, child = HumanBodyBones.LeftFoot, parent = HumanBodyBones.LeftUpperLeg, mass = 0.06f, radius = 0.06f, swing = 70f },
            new Part { bone = HumanBodyBones.RightUpperLeg, child = HumanBodyBones.RightLowerLeg, parent = HumanBodyBones.Hips, mass = 0.1f, radius = 0.075f, swing = 50f },
            new Part { bone = HumanBodyBones.RightLowerLeg, child = HumanBodyBones.RightFoot, parent = HumanBodyBones.RightUpperLeg, mass = 0.06f, radius = 0.06f, swing = 70f },
        };

        readonly List<Rigidbody> m_bodies = new List<Rigidbody>();
        readonly List<Component> m_added = new List<Component>();
        Animator m_anim;
        float m_startAt, m_stillFor;

        /// <summary>The body has come to rest and been frozen in place.</summary>
        public bool Settled { get; private set; }
        /// <summary>The hips' bone (tests).</summary>
        public Transform Hips { get; private set; }
        public int Bodies => m_bodies.Count;
        /// <summary>Fastest the hips went (tests).</summary>
        public float PeakSpeed { get; private set; }

        /// <summary>Lets an animated body fall limp, pushed with this velocity (m/s). Returns null if the body has no humanoid rig.</summary>
        public static Ragdoll Go(Animator anim, Vector3 push)
        {
            if (anim == null || !anim.isHuman || anim.avatar == null) return null;
            Clear(anim);
            var rd = anim.gameObject.AddComponent<Ragdoll>();
            rd.m_anim = anim;
            if (!rd.Build()) { rd.TakeApart(); Destroy(rd); return null; }
            anim.enabled = false;
            foreach (Rigidbody rb in rd.m_bodies)
            {
                rb.linearVelocity = push;
                rb.angularVelocity = Vector3.zero;
            }
            // the top of the body goes a little faster than the legs: it folds and topples rather than sliding
            Rigidbody chest = rd.m_bodies.Count > 1 ? rd.m_bodies[1] : null;
            if (chest != null) chest.linearVelocity = push * 1.25f;
            rd.m_startAt = Time.time;
            return rd;
        }

        /// <summary>Takes a ragdoll apart and gives the body back to its animator (people reused from the pool).</summary>
        public static void Clear(Animator anim)
        {
            if (anim == null) return;
            Ragdoll rd = anim.GetComponent<Ragdoll>();
            if (rd == null) return;
            rd.TakeApart();
            DestroyImmediate(rd);
            anim.enabled = true;
            anim.Rebind();
        }

        bool Build()
        {
            var made = new Dictionary<HumanBodyBones, Rigidbody>();
            foreach (Part part in Parts)
            {
                Transform b = m_anim.GetBoneTransform(part.bone);
                if (b == null) return false;
                Transform c = part.child != HumanBodyBones.LastBone ? m_anim.GetBoneTransform(part.child) : null;
                if (part.bone == HumanBodyBones.Spine && c == null) c = m_anim.GetBoneTransform(HumanBodyBones.Head);
                float scale = Mathf.Max(0.0001f, b.lossyScale.x);
                if (part.sphere)
                {
                    var s = b.gameObject.AddComponent<SphereCollider>();
                    s.radius = part.radius / scale;
                    s.center = b.InverseTransformPoint(b.position + m_anim.transform.up * 0.08f);
                    m_added.Add(s);
                }
                else if (c != null)
                {
                    Vector3 local = b.InverseTransformPoint(c.position);
                    if (part.box)
                    {
                        var bx = b.gameObject.AddComponent<BoxCollider>();
                        Vector3 size = new Vector3(part.radius * 2.2f, part.radius * 1.4f, part.radius * 2.2f) / scale;
                        int axis = Axis(local);
                        size[axis] = Mathf.Max(Mathf.Abs(local[axis]), 0.2f / scale);
                        bx.size = size;
                        bx.center = local * 0.5f;
                        m_added.Add(bx);
                    }
                    else
                    {
                        var cap = b.gameObject.AddComponent<CapsuleCollider>();
                        int axis = Axis(local);
                        cap.direction = axis;
                        cap.radius = part.radius / scale;
                        cap.height = Mathf.Max(local.magnitude, cap.radius * 2f);
                        cap.center = local * 0.5f;
                        m_added.Add(cap);
                    }
                }
                else return false;

                var rb = b.gameObject.AddComponent<Rigidbody>();
                rb.mass = Mass * part.mass;
                rb.linearDamping = 0.05f;
                rb.angularDamping = 0.8f;
                rb.interpolation = RigidbodyInterpolation.Interpolate;
                rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                rb.solverIterations = 12;
                // limbs built overlapping the ground are eased out, not fired up into the air (no 'balloon')
                rb.maxDepenetrationVelocity = 1f;
                m_added.Add(rb);
                m_bodies.Add(rb);
                made[part.bone] = rb;
                if (part.bone == HumanBodyBones.Hips) Hips = b;

                if (part.parent != HumanBodyBones.LastBone && made.TryGetValue(part.parent, out Rigidbody parentBody))
                {
                    var j = b.gameObject.AddComponent<CharacterJoint>();
                    j.connectedBody = parentBody;
                    j.enableProjection = true;
                    j.projectionDistance = 0.05f;
                    j.enablePreprocessing = false;
                    j.lowTwistLimit = new SoftJointLimit { limit = -25f };
                    j.highTwistLimit = new SoftJointLimit { limit = 25f };
                    j.swing1Limit = new SoftJointLimit { limit = part.swing };
                    j.swing2Limit = new SoftJointLimit { limit = part.swing * 0.6f };
                    m_added.Add(j);
                }
            }
            // the limbs overlap where they meet the trunk: they shouldn't push each other apart
            var cols = new List<Collider>();
            foreach (Component c in m_added) if (c is Collider col) cols.Add(col);
            for (int i = 0; i < cols.Count; i++)
                for (int k = i + 1; k < cols.Count; k++)
                    Physics.IgnoreCollision(cols[i], cols[k], true);
            // nor brake the cars round it: a limp body under a wheel stopped a police SUV mid-chase (full_mv12)
            var cars = new List<Collider>();
            foreach (Car car in Car.All) if (car != null) cars.AddRange(car.GetComponentsInChildren<Collider>());
            if (Traffic.Instance != null)
                foreach (TrafficCar tc in Traffic.Instance.Cars) if (tc != null) cars.AddRange(tc.GetComponentsInChildren<Collider>());
            foreach (Collider body in cols)
                foreach (Collider c in cars)
                    if (c != null) Physics.IgnoreCollision(body, c, true);
            return true;
        }

        static int Axis(Vector3 v)
        {
            Vector3 a = new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));
            return a.x > a.y && a.x > a.z ? 0 : a.y > a.z ? 1 : 2;
        }

        void FixedUpdate()
        {
            if (Settled || m_bodies.Count == 0) return;
            float fastest = 0f;
            foreach (Rigidbody rb in m_bodies) fastest = Mathf.Max(fastest, rb.linearVelocity.magnitude);
            if (m_bodies[0] != null) PeakSpeed = Mathf.Max(PeakSpeed, m_bodies[0].linearVelocity.magnitude);
            m_stillFor = fastest < SettleSpeed ? m_stillFor + Time.fixedDeltaTime : 0f;
            if ((m_stillFor > SettleHold && Time.time - m_startAt > 1f) || Time.time - m_startAt > MaxAwake)
            {
                // at rest: frozen where it lies, no more physics cost
                Settled = true;
                foreach (Rigidbody rb in m_bodies) { rb.isKinematic = true; rb.detectCollisions = false; }
            }
        }

        void TakeApart()
        {
            // joints first (they depend on the bodies), then the bodies, then the colliders
            for (int pass = 0; pass < 3; pass++)
                foreach (Component c in m_added)
                {
                    if (c == null) continue;
                    if ((pass == 0 && c is Joint) || (pass == 1 && c is Rigidbody) || (pass == 2 && c is Collider)) DestroyImmediate(c);
                }
            m_added.Clear();
            m_bodies.Clear();
        }
    }
}
