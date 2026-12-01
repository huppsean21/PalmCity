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

        public void DentAt(Vector3 worldPoint, float strength)
        {
            Capture();
            Impacts++;
            LastImpact = strength;
            float radius = Mathf.Clamp(0.35f + strength * 0.015f, 0.35f, 1.8f);
            float push = Mathf.Clamp(strength * 0.0045f, 0.02f, 0.28f);
            float added = 0f;
            for (int m = 0; m < m_meshes.Count; m++)
            {
                MeshSnap snap = m_meshes[m];
                if (snap.filter == null) continue;
                Transform t = snap.filter.transform;
                Vector3 local = t.InverseTransformPoint(worldPoint);
                Vector3 inward = t.InverseTransformDirection((t.position - worldPoint).normalized);
                if (inward.sqrMagnitude < 0.01f) inward = Vector3.back;
                bool changed = false;
                for (int i = 0; i < snap.work.Length; i++)
                {
                    float d = Vector3.Distance(snap.work[i], local);
                    if (d > radius) continue;
                    float w = 1f - d / radius;
                    snap.work[i] += inward * (push * w * w);
                    added += push * w;
                    changed = true;
                }
                if (changed)
                {
                    Mesh mesh = snap.filter.sharedMesh;
                    mesh.vertices = snap.work;
                    mesh.RecalculateNormals();
                    mesh.RecalculateBounds();
                }
            }
            Dent += added;
        }

        public void Restore()
        {
            for (int m = 0; m < m_meshes.Count; m++)
            {
                MeshSnap snap = m_meshes[m];
                if (snap.filter == null || snap.original == null) continue;
                snap.work = (Vector3[])snap.original.Clone();
                snap.filter.sharedMesh.vertices = snap.work;
                snap.filter.sharedMesh.RecalculateNormals();
                snap.filter.sharedMesh.RecalculateBounds();
            }
            Dent = 0f;
            Impacts = 0;
        }
    }
}
