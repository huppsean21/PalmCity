using System.Collections.Generic;
using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// Small modelled shapes for the gym's outdoor furniture, built in code: a chamfered box, a lathe-turned post and a
    /// bent tube. They have bevels and rounded tops where a prim would be a hard-edged cylinder, and take their own
    /// metal and concrete materials.
    /// </summary>
    public static class GymProps
    {
        // ---------------- meshes ----------------
        class MeshBuilder
        {
            public readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
            public readonly List<Vector2> uv = new List<Vector2>();
            public readonly List<int> t = new List<int>();

            public void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 normal)
            {
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), normal) < 0f) { Vector3 s = b; b = c; c = s; }
                int i = v.Count;
                foreach (Vector3 p in new[] { a, b, c })
                {
                    v.Add(p); n.Add(normal);
                    Vector3 an = new Vector3(Mathf.Abs(normal.x), Mathf.Abs(normal.y), Mathf.Abs(normal.z));
                    uv.Add(an.y >= an.x && an.y >= an.z ? new Vector2(p.x + p.z, p.z - p.x) : an.x >= an.z ? new Vector2(p.z, p.y) : new Vector2(p.x, p.y));
                }
                t.Add(i); t.Add(i + 1); t.Add(i + 2);
            }

            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal) { Tri(a, b, c, normal); Tri(a, c, d, normal); }

            public Mesh Build(string name)
            {
                var m = new Mesh { name = name };
                m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0);
                m.RecalculateBounds();
                return m;
            }
        }

        static readonly Dictionary<string, Mesh> s_meshes = new Dictionary<string, Mesh>();

        static Vector3 Axis(int i) => i == 0 ? Vector3.right : i == 1 ? Vector3.up : Vector3.forward;

        /// <summary>A box with its twelve edges chamfered by b, centred on the origin (flat shaded: a crisp bevel catches the light).</summary>
        public static Mesh BevelBox(Vector3 size, float b)
        {
            string key = $"bb {size.x:F3} {size.y:F3} {size.z:F3} {b:F3}";
            if (s_meshes.TryGetValue(key, out Mesh cached) && cached != null) return cached;
            b = Mathf.Min(b, Mathf.Min(size.x, Mathf.Min(size.y, size.z)) * 0.45f);
            float[] h = { size.x * 0.5f, size.y * 0.5f, size.z * 0.5f };
            var mb = new MeshBuilder();
            float[] sg = { -1f, 1f };
            // the six faces
            for (int i = 0; i < 3; i++)
            {
                int j = (i + 1) % 3, k = (i + 2) % 3;
                foreach (float s in sg)
                {
                    Vector3 c = Axis(i) * (s * h[i]);
                    Vector3 a = Axis(j) * (h[j] - b), bb = Axis(k) * (h[k] - b);
                    mb.Quad(c - a - bb, c + a - bb, c + a + bb, c - a + bb, Axis(i) * s);
                }
            }
            // the twelve edge chamfers
            for (int kAxis = 0; kAxis < 3; kAxis++)
            {
                int i = (kAxis + 1) % 3, j = (kAxis + 2) % 3;
                foreach (float si in sg)
                    foreach (float sj in sg)
                    {
                        Vector3 p0 = Axis(i) * (si * h[i]) + Axis(j) * (sj * (h[j] - b));
                        Vector3 p1 = Axis(i) * (si * (h[i] - b)) + Axis(j) * (sj * h[j]);
                        Vector3 e = Axis(kAxis) * (h[kAxis] - b);
                        mb.Quad(p0 - e, p0 + e, p1 + e, p1 - e, (Axis(i) * si + Axis(j) * sj).normalized);
                    }
            }
            // the eight corners
            foreach (float sx in sg)
                foreach (float sy in sg)
                    foreach (float sz in sg)
                    {
                        Vector3 a = new Vector3(sx * h[0], sy * (h[1] - b), sz * (h[2] - b));
                        Vector3 bq = new Vector3(sx * (h[0] - b), sy * h[1], sz * (h[2] - b));
                        Vector3 c = new Vector3(sx * (h[0] - b), sy * (h[1] - b), sz * h[2]);
                        mb.Tri(a, bq, c, new Vector3(sx, sy, sz).normalized);
                    }
            Mesh m = mb.Build("Gym BevelBox");
            s_meshes[key] = m;
            return m;
        }

        /// <summary>A lathe-turned solid from a profile of (radius, height) points, bottom to top; smooth shaded round.</summary>
        public static Mesh Lathe(string name, (float r, float y)[] profile, int segments = 20)
        {
            if (s_meshes.TryGetValue(name, out Mesh cached) && cached != null) return cached;
            var verts = new List<Vector3>(); var norms = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
            int pn = profile.Length;
            for (int p = 0; p < pn; p++)
            {
                var prev = profile[Mathf.Max(0, p - 1)]; var next = profile[Mathf.Min(pn - 1, p + 1)];
                Vector2 tan = new Vector2(next.r - prev.r, next.y - prev.y).normalized;
                Vector2 nrm = new Vector2(tan.y, -tan.x);
                for (int s = 0; s <= segments; s++)
                {
                    float a = s / (float)segments * Mathf.PI * 2f, ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                    verts.Add(new Vector3(ca * profile[p].r, profile[p].y, sa * profile[p].r));
                    norms.Add(new Vector3(ca * nrm.x, nrm.y, sa * nrm.x).normalized);
                    uvs.Add(new Vector2(s / (float)segments, profile[p].y));
                }
            }
            int row = segments + 1;
            for (int p = 0; p < pn - 1; p++)
                for (int s = 0; s < segments; s++)
                {
                    int a = p * row + s, b = a + 1, c = a + row, d = c + 1;
                    // wind so the face points the way its normal does
                    Vector3 face = Vector3.Cross(verts[c] - verts[a], verts[b] - verts[a]);
                    bool flip = Vector3.Dot(face, norms[a] + norms[b] + norms[c] + norms[d]) < 0f;
                    if (Vector3.Cross(verts[c] - verts[a], verts[b] - verts[a]).sqrMagnitude < 1e-12f) continue;
                    if (!flip) { tris.Add(a); tris.Add(c); tris.Add(b); tris.Add(b); tris.Add(c); tris.Add(d); }
                    else { tris.Add(a); tris.Add(b); tris.Add(c); tris.Add(b); tris.Add(d); tris.Add(c); }
                }
            var m = new Mesh { name = name };
            m.SetVertices(verts); m.SetNormals(norms); m.SetUVs(0, uvs); m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            s_meshes[name] = m;
            return m;
        }

        /// <summary>A round tube of the given radius bent along the points (smooth shaded).</summary>
        public static Mesh Tube(string name, Vector3[] pts, float radius, int sides = 10)
        {
            if (s_meshes.TryGetValue(name, out Mesh cached) && cached != null) return cached;
            var verts = new List<Vector3>(); var norms = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
            Vector3 up = Vector3.right;   // the bends here lie in a plane, so a fixed reference works
            for (int p = 0; p < pts.Length; p++)
            {
                Vector3 dir = ((pts[Mathf.Min(pts.Length - 1, p + 1)] - pts[Mathf.Max(0, p - 1)])).normalized;
                Vector3 side = Vector3.Cross(dir, up).normalized, upv = Vector3.Cross(side, dir).normalized;
                for (int s = 0; s <= sides; s++)
                {
                    float a = s / (float)sides * Mathf.PI * 2f;
                    Vector3 nrm = side * Mathf.Cos(a) + upv * Mathf.Sin(a);
                    verts.Add(pts[p] + nrm * radius); norms.Add(nrm); uvs.Add(new Vector2(s / (float)sides, p * 0.1f));
                }
            }
            int row = sides + 1;
            for (int p = 0; p < pts.Length - 1; p++)
                for (int s = 0; s < sides; s++)
                {
                    int a = p * row + s, b = a + 1, c = a + row, d = c + 1;
                    Vector3 face = Vector3.Cross(verts[c] - verts[a], verts[b] - verts[a]);
                    if (Vector3.Dot(face, norms[a]) >= 0f) { tris.Add(a); tris.Add(c); tris.Add(b); tris.Add(b); tris.Add(c); tris.Add(d); }
                    else { tris.Add(a); tris.Add(b); tris.Add(c); tris.Add(b); tris.Add(d); tris.Add(c); }
                }
            var m = new Mesh { name = name };
            m.SetVertices(verts); m.SetNormals(norms); m.SetUVs(0, uvs); m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            s_meshes[name] = m;
            return m;
        }

        // ---------------- materials ----------------
        static readonly Dictionary<string, Material> s_mats = new Dictionary<string, Material>();

        /// <summary>A painted or bare metal: its own colour, how metallic and how glossy.</summary>
        public static Material Metal(string name, Color c, float metallic, float smooth)
        {
            if (s_mats.TryGetValue(name, out Material m) && m != null) return m;
            m = new Material(Prims.Mat(c, Surface.Paint)) { name = name, color = c };
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smooth);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            s_mats[name] = m;
            return m;
        }

        /// <summary>Poured concrete: the city's concrete texture, its own tint.</summary>
        public static Material Concrete(string name, Color c)
        {
            if (s_mats.TryGetValue(name, out Material m) && m != null) return m;
            m = new Material(Prims.Mat(Color.white, Surface.Concrete)) { name = name, color = c };
            s_mats[name] = m;
            return m;
        }

        /// <summary>A mesh part with a renderer, its material and (optionally) a collider.</summary>
        public static GameObject Part(string name, Transform parent, Mesh mesh, Material mat, Vector3 local, Quaternion rot)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local; go.transform.localRotation = rot;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }
    }
}
