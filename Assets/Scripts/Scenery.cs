using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// Far-off scenery: a ring of dry hills across the water, so the distance fades into smoggy ridgelines
    /// like the hills behind Los Santos instead of an empty horizon. One mesh, no collider, no shadows.
    /// </summary>
    public static class Scenery
    {
        public static GameObject Hills { get; private set; }

        public static GameObject BuildHills(Transform parent, int seed, float inner = 620f, float outer = 1500f)
        {
            const int segments = 320, rings = 28;
            var rng = new System.Random(seed + 77);
            float ox = (float)rng.NextDouble() * 100f, oy = (float)rng.NextDouble() * 100f;
            var verts = new Vector3[(segments + 1) * (rings + 1)];
            var uvs = new Vector2[verts.Length];
            var colors = new Color[verts.Length];
            for (int s = 0; s <= segments; s++)
            {
                float a = s / (float)segments * Mathf.PI * 2f;
                float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                // some stretches are low so the open sea shows between ranges
                float range = Mathf.Clamp01(Mathf.PerlinNoise(ox + ca * 1.6f, oy + sa * 1.6f) * 1.9f - 0.45f);
                for (int r = 0; r <= rings; r++)
                {
                    float t = r / (float)rings;
                    float radius = Mathf.Lerp(inner, outer, t);
                    float x = ca * radius, z = sa * radius;
                    float ridge = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t * 1.25f));                      // rises from the shore, falls away behind
                    float n = Mathf.PerlinNoise(ox + x * 0.004f, oy + z * 0.004f) * 0.65f
                            + Mathf.PerlinNoise(ox + x * 0.013f, oy + z * 0.013f) * 0.25f
                            + Mathf.PerlinNoise(ox + x * 0.04f, oy + z * 0.04f) * 0.10f;
                    float h = -6f + ridge * (20f + 210f * range * n);
                    if (r == 0) h = -6f;
                    int i = s * (rings + 1) + r;
                    verts[i] = new Vector3(x, h, z);
                    uvs[i] = new Vector2(x / 60f, z / 60f);
                    // greener in the folds low down, bleached and rocky up top
                    float up = Mathf.Clamp01(h / 160f);
                    colors[i] = Color.Lerp(new Color(0.62f, 0.62f, 0.46f), new Color(0.80f, 0.72f, 0.58f), up);
                }
            }
            var tris = new int[segments * rings * 6];
            int k = 0;
            for (int s = 0; s < segments; s++)
                for (int r = 0; r < rings; r++)
                {
                    int a0 = s * (rings + 1) + r, a1 = a0 + 1, b0 = a0 + rings + 1, b1 = b0 + 1;
                    tris[k++] = a0; tris[k++] = a1; tris[k++] = b0;
                    tris[k++] = b0; tris[k++] = a1; tris[k++] = b1;
                }
            var mesh = new Mesh { name = "Distant Hills" };
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.colors = colors;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            Hills = new GameObject("Distant Hills");
            Hills.transform.SetParent(parent, false);
            Hills.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = Hills.AddComponent<MeshRenderer>();
            mr.sharedMaterial = Prims.Mat(new Color(0.70f, 0.66f, 0.52f), Surface.Grass);
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return Hills;
        }
    }
}
