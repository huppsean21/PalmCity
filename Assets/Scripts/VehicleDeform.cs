using System.Collections.Generic;
using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// Dynamic body damage: vertices around an impact bend in, the engine can die, and a hard
    /// landing from a long drop blows the car up. Built on our own meshes, never a borrowed wreck.
    /// </summary>
    public class VehicleDeform : MonoBehaviour
    {
        public float Dent { get; private set; }
        public int Impacts { get; private set; }
        public float LastImpact { get; private set; }

        struct MeshSnap
        {
            public MeshFilter filter;
            public Vector3[] original;
            public Vector3[] work;
        }

        readonly List<MeshSnap> m_meshes = new List<MeshSnap>();
        Car m_car;
        bool m_ready;

        public static VehicleDeform Of(Car car)
        {
            if (car == null) return null;
            var d = car.GetComponent<VehicleDeform>();
            if (d == null) d = car.gameObject.AddComponent<VehicleDeform>();
            return d;
        }

        void Awake()
        {
            m_car = GetComponent<Car>();
            Capture();
        }

        void Capture()
        {
            if (m_ready) return;
            m_meshes.Clear();
            foreach (MeshFilter filter in GetComponentsInChildren<MeshFilter>(true))
            {
                Mesh src = filter.sharedMesh;
                if (src == null || src.vertexCount < 4 || src.vertexCount > 20000) continue;
                // imported vehicle meshes start unreadable; Instantiating them does not
                // make vertices readable, and throwing here floods the log and can stall play
                if (!src.isReadable) continue;
                try
                {
                    Mesh copy = Object.Instantiate(src);
                    copy.name = src.name + " (dent)";
                    Vector3[] verts = copy.vertices;
                    filter.sharedMesh = copy;
                    m_meshes.Add(new MeshSnap
                    {
                        filter = filter,
                        original = verts,
                        work = (Vector3[])verts.Clone()
                    });
                }
                catch (System.Exception)
                {
                    continue;
                }
            }
            m_ready = true;
        }

        /// <summary>Most a panel may be pushed in from its factory shape, in metres.</summary>
        public const float MaxCrumple = 0.32f;

        static bool IsWheelPart(Transform t)
        {
            string n = t.name.ToLowerInvariant();
            return n.Contains("wheel") || n.Contains("tyre") || n.Contains("tire") || n.Contains("rim") || n.Contains("brake");
        }

        /// <summary>
        /// RecalculateNormals leaves a zero normal on a vertex whose triangles collapsed in the dent (it lights as blown-out
        /// white): those keep the normal they had before.
        /// </summary>
        static void KeepNormals(Mesh mesh, Vector3[] before)
        {
            Vector3[] now = mesh.normals;
            if (now == null || before == null || before.Length != now.Length) return;
            bool fixedAny = false;
            for (int i = 0; i < now.Length; i++)
                if (now[i].sqrMagnitude < 0.25f || float.IsNaN(now[i].x))
                {
                    now[i] = before[i].sqrMagnitude > 0.25f ? before[i] : Vector3.up;
                    fixedAny = true;
                }
            if (fixedAny) mesh.normals = now;
        }

        public void DentAt(Vector3 worldPoint, float strength)
        {
            Capture();
            Impacts++;
            LastImpact = strength;
            // all distances are in world metres: model parts are often scaled (0.01 for centimetre FBX,
            // or up), and doing this in mesh space flung whole parts metres away
            float radius = Mathf.Clamp(0.35f + strength * 0.015f, 0.35f, 1.8f);
            // a contact point can lie in the air beside the visible body (the collider is a box round it): pull it onto
            // the nearest part of the shape, so every real hit leaves a dent
            {
                float best = float.MaxValue; Vector3 nearest = worldPoint;
                for (int m = 0; m < m_meshes.Count; m++)
                {
                    MeshSnap sn = m_meshes[m];
                    if (sn.filter == null || IsWheelPart(sn.filter.transform)) continue;
                    Matrix4x4 tw = sn.filter.transform.localToWorldMatrix;
                    for (int i = 0; i < sn.work.Length; i += 3)
                    {
                        Vector3 w = tw.MultiplyPoint3x4(sn.work[i]);
                        float d2 = (w - worldPoint).sqrMagnitude;
                        if (d2 < best) { best = d2; nearest = w; }
                    }
                }
                if (best > radius * radius * 0.25f && best < 2.5f * 2.5f) worldPoint = nearest;
            }
            float push = Mathf.Clamp(strength * 0.0045f, 0.02f, 0.28f);
            float added = 0f;
            Vector3 centre = m_car != null ? m_car.transform.position : transform.position;
            Vector3 inwardWorld = centre - worldPoint;
            inwardWorld.y *= 0.3f;
            if (inwardWorld.sqrMagnitude < 0.0001f) inwardWorld = -transform.forward;
            inwardWorld.Normalize();
            for (int m = 0; m < m_meshes.Count; m++)
            {
                MeshSnap snap = m_meshes[m];
                if (snap.filter == null) continue;
                Transform t = snap.filter.transform;
                if (IsWheelPart(t)) continue;
                Matrix4x4 toWorld = t.localToWorldMatrix;
                Matrix4x4 toLocal = t.worldToLocalMatrix;
                bool changed = false;
                for (int i = 0; i < snap.work.Length; i++)
                {
                    Vector3 w0 = toWorld.MultiplyPoint3x4(snap.work[i]);
                    float d = Vector3.Distance(w0, worldPoint);
                    if (d > radius) continue;
                    float k = 1f - d / radius;
                    Vector3 moved = w0 + inwardWorld * (push * k * k);
                    // never crumple further than MaxCrumple from the original shape
                    Vector3 orig = toWorld.MultiplyPoint3x4(snap.original[i]);
                    Vector3 off = moved - orig;
                    if (off.magnitude > MaxCrumple) moved = orig + off.normalized * MaxCrumple;
                    Vector3 nl = toLocal.MultiplyPoint3x4(moved);
                    float step = Vector3.Distance(moved, w0);
                    if (step < 1e-5f) continue;
                    snap.work[i] = nl;
                    added += step;
                    changed = true;
                }
                if (changed)
                {
                    Mesh mesh = snap.filter.sharedMesh;
                    Vector3[] normalsBefore = mesh.normals;
                    mesh.vertices = snap.work;
                    mesh.RecalculateNormals();
                    KeepNormals(mesh, normalsBefore);
                    mesh.RecalculateBounds();
                }
            }
            Dent += added * 100f;
        }

        /// <summary>Largest distance any panel vertex has moved from its original shape, in metres.</summary>
        public float MaxOffset()
        {
            float worst = 0f;
            for (int m = 0; m < m_meshes.Count; m++)
            {
                MeshSnap snap = m_meshes[m];
                if (snap.filter == null) continue;
                Matrix4x4 toWorld = snap.filter.transform.localToWorldMatrix;
                for (int i = 0; i < snap.work.Length; i++)
                {
                    float d = (toWorld.MultiplyVector(snap.work[i] - snap.original[i])).magnitude;
                    if (d > worst) worst = d;
                }
            }
            return worst;
        }

        public void Restore()
        {
            for (int m = 0; m < m_meshes.Count; m++)
            {
                MeshSnap snap = m_meshes[m];
                if (snap.filter == null || snap.original == null) continue;
                snap.work = (Vector3[])snap.original.Clone();
                Vector3[] normalsBefore = snap.filter.sharedMesh.normals;
                snap.filter.sharedMesh.vertices = snap.work;
                snap.filter.sharedMesh.RecalculateNormals();
                KeepNormals(snap.filter.sharedMesh, normalsBefore);
                snap.filter.sharedMesh.RecalculateBounds();
            }
            Dent = 0f;
            Impacts = 0;
        }
    }
}
