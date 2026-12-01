using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// A towed trailer (or a wreck on a hook). Joins to the back of a truck with a flexible hitch,
    /// so it follows the cab around corners instead of sliding as one rigid block.
    /// </summary>
    public class Trailer : MonoBehaviour
    {
        public static readonly System.Collections.Generic.List<Trailer> All = new System.Collections.Generic.List<Trailer>();

        public Car Lead { get; private set; }
        public Car Hooked { get; private set; }
        public Rigidbody Body { get; private set; }
        public ConfigurableJoint Joint { get; private set; }
        public bool IsTow { get; private set; }

        Vector3 m_size = new Vector3(2.1f, 1.1f, 4.2f);

        public static Trailer Attach(Car lead, bool tow = false)
        {
            if (lead == null) return null;
            DetachFrom(lead);
            var go = new GameObject(tow ? "TowHook" : "Trailer");
            var t = go.AddComponent<Trailer>();
            t.IsTow = tow;
            t.Build(lead);
            return t;
        }

        /// <summary>Hooks a wreck (or any car) onto a tow truck.</summary>
        public static Trailer HookWreck(Car towTruck, Car wreck)
        {
            if (towTruck == null || wreck == null || wreck.Body == null) return null;
            Trailer t = Attach(towTruck, true);
            t.Hooked = wreck;
            // park the wreck just behind the truck, then join it
            Vector3 hitch = HitchWorld(towTruck, 0.2f);
            wreck.transform.position = hitch - towTruck.transform.forward * 3.4f + Vector3.up * 0.4f;
            wreck.transform.rotation = towTruck.transform.rotation;
            if (wreck.Body != null)
            {
                wreck.Body.linearVelocity = Vector3.zero;
                wreck.Body.angularVelocity = Vector3.zero;
            }
            wreck.CoastUntil = Time.time + 30f;
            wreck.Body.isKinematic = false;
            wreck.Body.constraints = RigidbodyConstraints.None;
            wreck.Body.linearVelocity = Vector3.zero;
            wreck.Body.angularVelocity = Vector3.zero;
            t.Join(wreck.Body, HitchLocal(towTruck, 0.2f), new Vector3(0f, 0.6f, 2.0f));
            if (towTruck.Body != null)
            {
                foreach (Collider a in towTruck.GetComponentsInChildren<Collider>())
                    foreach (Collider b in wreck.GetComponentsInChildren<Collider>())
                        if (a != null && b != null) Physics.IgnoreCollision(a, b, true);
            }
            return t;
        }

        public static void DetachFrom(Car lead)
        {
            for (int i = All.Count - 1; i >= 0; i--)
            {
                Trailer t = All[i];
                if (t != null && t.Lead == lead) t.Detach();
            }
        }

        public static Trailer Of(Car lead)
        {
            foreach (Trailer t in All)
                if (t != null && t.Lead == lead) return t;
            return null;
        }

        /// <summary>True if this car is on a tow hook (so its brakes must not fight the winch).</summary>
        public static bool IsHooked(Car car)
        {
            if (car == null) return false;
            foreach (Trailer t in All)
                if (t != null && t.Hooked == car) return true;
            return false;
        }

        void Build(Car lead)
        {
            Lead = lead;
            transform.SetParent(null, true);
            Vector3 hitch = HitchWorld(lead, 0.15f);
            if (IsTow)
            {
                transform.position = hitch;
                transform.rotation = lead.transform.rotation;
                // the hook is massless: the wreck is the body
                return;
            }

            transform.position = hitch - lead.transform.forward * (m_size.z * 0.5f + 0.35f);
            transform.rotation = lead.transform.rotation;
            Body = gameObject.AddComponent<Rigidbody>();
            Body.mass = 900f;
            Body.interpolation = RigidbodyInterpolation.Interpolate;
            Body.collisionDetectionMode = CollisionDetectionMode.Continuous;
            var box = gameObject.AddComponent<BoxCollider>();
            box.size = m_size;
            box.center = new Vector3(0f, m_size.y * 0.5f, 0f);

            // a simple box body so the trailer is visible without a borrowed model
            var mesh = GameObject.CreatePrimitive(PrimitiveType.Cube);
            mesh.name = "Bed";
            mesh.transform.SetParent(transform, false);
            mesh.transform.localPosition = new Vector3(0f, m_size.y * 0.5f, 0f);
            mesh.transform.localScale = m_size;
            Object.Destroy(mesh.GetComponent<Collider>());
            var col = lead.Spec != null && lead.PaintColor.a > 0.1f ? lead.PaintColor : new Color(0.45f, 0.35f, 0.22f);
            mesh.GetComponent<Renderer>().sharedMaterial = Prims.Mat(col * 0.85f);
            var axle = GameObject.CreatePrimitive(PrimitiveType.Cube);
            axle.name = "Axle";
            axle.transform.SetParent(transform, false);
            axle.transform.localPosition = new Vector3(0f, 0.28f, -m_size.z * 0.28f);
            axle.transform.localScale = new Vector3(m_size.x * 0.95f, 0.2f, 0.25f);
            Object.Destroy(axle.GetComponent<Collider>());
            axle.GetComponent<Renderer>().sharedMaterial = Prims.Mat(new Color(0.12f, 0.12f, 0.12f));

            Join(Body, HitchLocal(lead, 0.15f), new Vector3(0f, 0.6f, m_size.z * 0.5f + 0.15f));
            if (lead.Body != null)
            {
                foreach (Collider a in lead.GetComponentsInChildren<Collider>())
                    foreach (Collider b in GetComponentsInChildren<Collider>())
                        if (a != null && b != null) Physics.IgnoreCollision(a, b, true);
            }
        }

        void Join(Rigidbody hooked, Vector3 leadLocal, Vector3 hookedLocal)
        {
            if (hooked == null || Lead == null || Lead.Body == null) return;
            if (Joint != null) Destroy(Joint);
            Joint = hooked.gameObject.AddComponent<ConfigurableJoint>();
            Joint.connectedBody = Lead.Body;
            Joint.autoConfigureConnectedAnchor = false;
            Joint.anchor = hookedLocal;
            Joint.connectedAnchor = leadLocal;
            Joint.xMotion = ConfigurableJointMotion.Limited;
            Joint.yMotion = ConfigurableJointMotion.Limited;
            Joint.zMotion = ConfigurableJointMotion.Limited;
            Joint.angularXMotion = ConfigurableJointMotion.Limited;
            Joint.angularYMotion = ConfigurableJointMotion.Limited;
            Joint.angularZMotion = ConfigurableJointMotion.Limited;
            var limit = new SoftJointLimit { limit = 0.35f };
            Joint.linearLimit = limit;
            var spring = new SoftJointLimitSpring { spring = 40000f, damper = 400f };
            Joint.linearLimitSpring = spring;
            var aLimit = new SoftJointLimit { limit = 35f };
            Joint.lowAngularXLimit = new SoftJointLimit { limit = -25f };
            Joint.highAngularXLimit = aLimit;
            Joint.angularYLimit = new SoftJointLimit { limit = 55f };
            Joint.angularZLimit = new SoftJointLimit { limit = 15f };
            Joint.projectionMode = JointProjectionMode.PositionAndRotation;
            Joint.projectionDistance = 0.08f;
            Joint.projectionAngle = 10f;
            Joint.enableCollision = false;
        }

        public void Detach()
        {
            if (Joint != null) Destroy(Joint);
            Joint = null;
            Hooked = null;
            Lead = null;
            All.Remove(this);
            Destroy(gameObject);
        }

        public static Vector3 HitchWorld(Car car, float extra = 0f)
        {
            return car.transform.TransformPoint(HitchLocal(car, extra));
        }

        public static Vector3 HitchLocal(Car car, float extra = 0f)
        {
            float length = 4.2f;
            if (car.Spec != null && car.Spec.size.z > 0.5f) length = car.Spec.size.z;
            return new Vector3(0f, 0.55f, -length * 0.5f - extra);
        }

        void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        void OnDisable() { All.Remove(this); }

        void FixedUpdate()
        {
            // if the cab is gone, drop the trailer
            if (Lead == null || Lead.Body == null)
            {
                if (Joint != null) Destroy(Joint);
                return;
            }

            Rigidbody pulled = IsTow ? (Hooked != null ? Hooked.Body : null) : Body;
            if (pulled == null)
            {
                if (Body != null) Body.WakeUp();
                return;
            }

            pulled.isKinematic = false;
            pulled.WakeUp();
            Lead.Body.WakeUp();
            // a wreck's handbrake is timed off the coast clock
            if (Hooked != null)
                Hooked.CoastUntil = Time.time + 0.5f;

            // EnterCar or a rebuild can replace the cab body; rebind the joint if it went stale
            if (Joint == null || Joint.connectedBody != Lead.Body)
            {
                if (IsTow && Hooked != null && Hooked.Body != null)
                    Join(Hooked.Body, HitchLocal(Lead, 0.2f), new Vector3(0f, 0.6f, 2.0f));
                else if (Body != null)
                    Join(Body, HitchLocal(Lead, 0.15f), new Vector3(0f, 0.6f, m_size.z * 0.5f + 0.15f));
            }

            // keep the tongue on the hitch even if a collider got stuck or the joint went soft
            Vector3 hitch = HitchWorld(Lead, IsTow ? 0.2f : 0.15f);
            Vector3 tongueLocal = IsTow ? new Vector3(0f, 0.6f, 2.0f) : new Vector3(0f, 0.6f, m_size.z * 0.5f + 0.15f);
            Vector3 err = hitch - pulled.transform.TransformPoint(tongueLocal);
            if (err.sqrMagnitude > 0.0004f)
            {
                pulled.MovePosition(pulled.position + err);
                pulled.linearVelocity = Lead.Body.linearVelocity;
            }
            Vector3 look = Lead.transform.position - pulled.position;
            look.y = 0f;
            if (look.sqrMagnitude > 0.25f)
                pulled.MoveRotation(Quaternion.Slerp(pulled.rotation, Quaternion.LookRotation(look), 0.35f));
        }
    }
}
