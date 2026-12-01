using System.Collections.Generic;
using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// What the camera sees once it goes under, San Andreas style: a murky blue-green haze that swallows anything past
    /// a few metres, the surface a bright ceiling overhead, and a sandy bed with weed and rocks below. Sits on the main
    /// camera and only changes the fog and clear colour for the frames it renders below the surface.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class UnderwaterView : MonoBehaviour
    {
        public static readonly Color Tint = new Color(0.07f, 0.29f, 0.31f);
        public const float Density = 0.075f;
        /// <summary>The colour the haze turns toward a few metres down.</summary>
        public static readonly Color Deep = new Color(0.04f, 0.17f, 0.30f);

        /// <summary>The last frame rendered was under the surface (tests).</summary>
        public bool Under { get; private set; }

        Camera m_cam;
        bool m_fog;
        Color m_fogColor, m_bg, m_ambient;
        FogMode m_mode;
        float m_density;
        CameraClearFlags m_clear;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Application.isPlaying) new GameObject("Underwater").AddComponent<UnderwaterBoot>();
        }

        void OnPreCull()
        {
            if (m_cam == null) m_cam = GetComponent<Camera>();
            float? s = Water.Surface(transform.position);
            Under = s.HasValue && transform.position.y < s.Value - 0.03f;
            if (!Under) return;
            m_fog = RenderSettings.fog; m_fogColor = RenderSettings.fogColor; m_mode = RenderSettings.fogMode;
            m_density = RenderSettings.fogDensity; m_ambient = RenderSettings.ambientLight;
            m_clear = m_cam.clearFlags; m_bg = m_cam.backgroundColor;
            // bluer, darker and thicker the deeper you go, like San Andreas's sea
            float below = s.Value - transform.position.y;
            float deep = Mathf.Clamp01(below / 25f);
            float blue = Mathf.Clamp01(below / 8f);
            Color tint = Color.Lerp(Tint, Deep, blue);
            tint = Color.Lerp(tint, tint * 0.4f, deep); tint.a = 1f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = tint;
            RenderSettings.fogDensity = Density * (1f + 0.6f * blue);
            m_cam.clearFlags = CameraClearFlags.SolidColor;
            m_cam.backgroundColor = tint;
        }

        void OnPostRender()
        {
            if (!Under || m_cam == null) return;
            RenderSettings.fog = m_fog; RenderSettings.fogColor = m_fogColor; RenderSettings.fogMode = m_mode;
            RenderSettings.fogDensity = m_density; RenderSettings.ambientLight = m_ambient;
            m_cam.clearFlags = m_clear; m_cam.backgroundColor = m_bg;
        }
    }

    /// <summary>Puts the underwater view on the main camera and lays the sea bed once the city is up.</summary>
    public class UnderwaterBoot : MonoBehaviour
    {
        void Update()
        {
            Camera cam = Camera.main;
            if (cam != null && cam.GetComponent<UnderwaterView>() == null) cam.gameObject.AddComponent<UnderwaterView>();
            if (SeaBed.Instance == null && Game.Instance != null && Water.BedProvider == null && CityBuilder.CitySize > 0f)
                SeaBed.Build();
        }
    }

    /// <summary>
    /// The bottom of the stub sea (until the world's water volumes bring their own): sand shelving away from the
    /// beach along Water.Bed, with clumps of weed and a few rocks to swim around.
    /// </summary>
    public class SeaBed : MonoBehaviour
    {
        public static SeaBed Instance { get; private set; }
        public int Weed { get; private set; }
        public int Rocks { get; private set; }

        static readonly float[] Out = { 0f, 4f, 10f, 20f, 35f, 60f, 100f, 150f, 260f };

        public static void Build()
        {
            var go = new GameObject("Sea Bed");
            Instance = go.AddComponent<SeaBed>();
            float edge = CityBuilder.CitySize * 0.5f + CityBuilder.BeachWidth;
            var verts = new List<Vector3>(); var tris = new List<int>(); var uv = new List<Vector2>();
            // a square ring, one band per shelf step; each side shares its corners
            for (int side = 0; side < 4; side++)
            {
                for (int i = 0; i + 1 < Out.Length; i++)
                {
                    float r0 = edge + Out[i], r1 = edge + Out[i + 1];
                    Vector3 a0 = Corner(side, r0, -1f), b0 = Corner(side, r0, 1f), a1 = Corner(side, r1, -1f), b1 = Corner(side, r1, 1f);
                    int v = verts.Count;
                    foreach (Vector3 p in new[] { a0, b0, a1, b1 })
                    {
                        verts.Add(new Vector3(p.x, Water.Bed(p), p.z));
                        uv.Add(new Vector2(p.x, p.z) * 0.08f);
                    }
                    tris.AddRange(new[] { v, v + 2, v + 1, v + 1, v + 2, v + 3 });
                }
            }
            var mesh = new Mesh { name = "Sea Bed", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(verts); mesh.SetTriangles(tris, 0); mesh.SetUVs(0, uv);
            mesh.RecalculateNormals();
            // the winding has to face up whichever side it is
            Vector3[] n = mesh.normals;
            if (n.Length > 0 && n[0].y < 0f) { tris.Reverse(); mesh.SetTriangles(tris, 0); mesh.RecalculateNormals(); }
            mesh.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = Prims.Mat(new Color(0.62f, 0.56f, 0.42f), Surface.Sand);
            Instance.Plant(edge);
        }

        // a point on one side of the square ring at distance r from the centre; t from -1 to 1 runs along the side
        static Vector3 Corner(int side, float r, float t)
        {
            switch (side)
            {
                case 0: return new Vector3(t * r, 0f, r);
                case 1: return new Vector3(r, 0f, -t * r);
                case 2: return new Vector3(-t * r, 0f, -r);
                default: return new Vector3(-r, 0f, t * r);
            }
        }

        void Plant(float edge)
        {
            var rng = new System.Random(1986 + 7);
            var verts = new List<Vector3>(); var tris = new List<int>(); var cols = new List<Color>();
            for (int i = 0; i < 1400; i++)
            {
                int side = rng.Next(4);
                float r = edge + 6f + (float)rng.NextDouble() * 90f;
                Vector3 p = Corner(side, r, (float)rng.NextDouble() * 1.6f - 0.8f);
                p.y = Water.Bed(p);
                float h = 0.6f + (float)rng.NextDouble() * Mathf.Min(2.6f, (Water.SeaLevel - p.y) * 0.4f);
                Color c = Color.Lerp(new Color(0.16f, 0.36f, 0.14f), new Color(0.34f, 0.42f, 0.16f), (float)rng.NextDouble());
                int blades = 3 + rng.Next(3);
                for (int k = 0; k < blades; k++)
                {
                    float ang = (float)rng.NextDouble() * Mathf.PI * 2f;
                    Vector3 off = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * 0.18f;
                    Vector3 w = new Vector3(-off.z, 0f, off.x).normalized * 0.09f;
                    Vector3 lean = off * 1.2f + new Vector3((float)rng.NextDouble() - 0.5f, 0f, (float)rng.NextDouble() - 0.5f) * 0.4f;
                    // both faces, each with its own vertices: sharing them made the two sides' normals cancel to
                    // zero, which lit the blades as NaN (blown-out white that the bloom spread into big blobs)
                    var blade = new[] { p + off - w, p + off + w,
                        p + off * 0.5f + lean * 0.5f + Vector3.up * h * 0.55f - w * 0.7f, p + off * 0.5f + lean * 0.5f + Vector3.up * h * 0.55f + w * 0.7f,
                        p + lean + Vector3.up * h };
                    int v = verts.Count;
                    verts.AddRange(blade);
                    for (int q = 0; q < 5; q++) cols.Add(c * (q < 2 ? 0.7f : 1f));
                    tris.AddRange(new[] { v, v + 2, v + 1, v + 1, v + 2, v + 3, v + 2, v + 4, v + 3 });
                    int b = verts.Count;
                    verts.AddRange(blade);
                    for (int q = 0; q < 5; q++) cols.Add(c * (q < 2 ? 0.7f : 1f));
                    tris.AddRange(new[] { b, b + 1, b + 2, b + 1, b + 3, b + 2, b + 2, b + 3, b + 4 });
                }
                Weed++;
            }
            var mesh = new Mesh { name = "Sea Weed", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(verts); mesh.SetTriangles(tris, 0); mesh.SetColors(cols);
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            var weed = new GameObject("Weed");
            weed.transform.SetParent(transform, false);
            weed.AddComponent<MeshFilter>().sharedMesh = mesh;
            weed.AddComponent<MeshRenderer>().sharedMaterial = Prims.Mat(new Color(0.24f, 0.40f, 0.16f), Surface.Grass);

            for (int i = 0; i < 120; i++)
            {
                int side = rng.Next(4);
                float r = edge + 8f + (float)rng.NextDouble() * 100f;
                Vector3 p = Corner(side, r, (float)rng.NextDouble() * 1.6f - 0.8f);
                float s = 0.5f + (float)rng.NextDouble() * 1.6f;
                p.y = Water.Bed(p) + s * 0.25f;
                GameObject rock = Prims.Box("Rock", transform, p, new Vector3(s * 1.3f, s * 0.7f, s), new Color(0.38f, 0.37f, 0.33f), true, Surface.Concrete);
                rock.transform.rotation = Quaternion.Euler((float)rng.NextDouble() * 30f, (float)rng.NextDouble() * 360f, (float)rng.NextDouble() * 30f);
                Rocks++;
            }
        }
    }
}
