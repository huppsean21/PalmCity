using System.Collections.Generic;
using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// Shopfronts modelled in Blender (Tools/blender/storefront.py: CC0 textures, parody signs, a lit interior with
    /// stocked shelves behind real glass), loaded from Resources/Shopfronts. Each model is split once into one readable
    /// mesh per material, so the city's per-cell merge batches them like any other part; glass and lights get the game's
    /// own materials. Placed flush on a street face with its interior facing into the building.
    /// </summary>
    public static class StorefrontKit
    {
        public const string Folder = "Shopfronts";
        public const float ModuleWidth = 10f, ModuleHeight = 4.6f, InteriorDepth = 6.6f;

        class Kit { public List<(Mesh mesh, Material mat, string name)> parts = new List<(Mesh, Material, string)>(); public bool interiorPlusZ; public float width = ModuleWidth; }

        static List<Kit> s_kits;
        public static int Loaded => Kits.Count;
        public static int Placed { get; private set; }
        /// <summary>World centre (ground) and outward street normal of every shopfront run, for cameras and video.</summary>
        public static readonly List<Vector3> FrontCentres = new List<Vector3>(), FrontFacings = new List<Vector3>();

        static List<Kit> Kits
        {
            get
            {
                if (s_kits != null) return s_kits;
                s_kits = new List<Kit>();
                foreach (GameObject model in Resources.LoadAll<GameObject>(Folder))
                {
                    var kit = new Kit();
                    // the FBX keeps Blender's Z-up axes (bakeAxisConversion is off) and puts a -90 X rotation on the
                    // root. Baking through world (not root-local) applies that rotation so the mesh is Y-up, interiors
                    // along Z, and a Y-only Place() rotation faces them at the street.
                    var bounds = new Bounds(); bool first = true;
                    Matrix4x4 toWorld = Matrix4x4.Translate(-model.transform.position);
                    foreach (MeshFilter mf in model.GetComponentsInChildren<MeshFilter>())
                    {
                        Mesh src = mf.sharedMesh;
                        var mr = mf.GetComponent<MeshRenderer>();
                        if (src == null || mr == null || !src.isReadable) continue;
                        Matrix4x4 m = toWorld * mf.transform.localToWorldMatrix;
                        Vector3[] v = src.vertices; Vector3[] n = src.normals; Vector2[] uv = src.uv;
                        for (int s = 0; s < src.subMeshCount && s < mr.sharedMaterials.Length; s++)
                        {
                            int[] tri = src.GetTriangles(s);
                            var map = new Dictionary<int, int>();
                            var nv = new List<Vector3>(); var nn = new List<Vector3>(); var nuv = new List<Vector2>(); var nt = new int[tri.Length];
                            for (int i = 0; i < tri.Length; i++)
                            {
                                if (!map.TryGetValue(tri[i], out int j))
                                {
                                    j = nv.Count; map[tri[i]] = j;
                                    Vector3 p = m.MultiplyPoint3x4(v[tri[i]]);
                                    nv.Add(p); nn.Add(n.Length > 0 ? m.MultiplyVector(n[tri[i]]).normalized : Vector3.up);
                                    nuv.Add(uv.Length > 0 ? uv[tri[i]] : Vector2.zero);
                                    if (first) { bounds = new Bounds(p, Vector3.zero); first = false; } else bounds.Encapsulate(p);
                                }
                                nt[i] = j;
                            }
                            var part = new Mesh { name = "Shopfront " + mr.sharedMaterials[s].name };
                            part.SetVertices(nv); part.SetNormals(nn); part.SetUVs(0, nuv); part.SetTriangles(nt, 0);
                            part.RecalculateBounds();
                            kit.parts.Add((part, Remap(mr.sharedMaterials[s]), mr.sharedMaterials[s].name));
                        }
                    }
                    if (kit.parts.Count == 0) continue;
                    // the interior (6.4 m deep) is the long side of the bounds; the awning only reaches 1.7 m the other way
                    // the shop floor sits behind the glass on the interior side
                    float floorZ = float.NaN, glassZ = float.NaN;
                    foreach (var part in kit.parts)
                    {
                        if (part.name.StartsWith("ShopFloor") || part.name.StartsWith("Shop Floor")) floorZ = part.mesh.bounds.center.z;
                        else if (part.name == "Glass" || part.name.StartsWith("Glass")) glassZ = part.mesh.bounds.center.z;
                    }
                    if (!float.IsNaN(floorZ) && !float.IsNaN(glassZ)) kit.interiorPlusZ = floorZ > glassZ;
                    else kit.interiorPlusZ = bounds.center.z > 0f;
                    kit.width = Mathf.Max(1f, bounds.size.x);
                    Debug.Log($"STOREFRONT {model.name} interiorPlusZ={kit.interiorPlusZ} bounds={bounds.center} size={bounds.size} floor z={floorZ:F2} glass z={glassZ:F2}");
                    s_kits.Add(kit);
                }
                return s_kits;
            }
        }

        static readonly Dictionary<string, Material> s_mats = new Dictionary<string, Material>();

        static Material s_glass;
        /// <summary>Shop-window glass you can see through: premultiplied transparent Standard, so the sky and street still
        /// reflect at full strength on top while the lit, stocked interior shows behind it (the old shared glass was an
        /// opaque near-metal mirror that hid the interior behind a flat dark-blue panel).</summary>
        public static Material Glass
        {
            get
            {
                if (s_glass != null) return s_glass;
                var m = new Material(Shader.Find("Standard")) { name = "Shopfront Glass" };
                m.color = new Color(0.62f, 0.70f, 0.74f, GlassAlpha);
                m.SetFloat("_Mode", 3f);
                m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.One);
                m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                m.SetInt("_ZWrite", 0);
                m.DisableKeyword("_ALPHATEST_ON");
                m.DisableKeyword("_ALPHABLEND_ON");
                m.EnableKeyword("_ALPHAPREMULTIPLY_ON");
                m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                m.SetFloat("_Glossiness", 0.95f);
                m.SetFloat("_Metallic", 0f);
                m.enableInstancing = true;
                return s_glass = m;
            }
        }
        public const float GlassAlpha = 0.16f;

        static Material Remap(Material imported)
        {
            string n = imported.name.Replace(" (Instance)", "");
            if (s_mats.TryGetValue(n, out Material m)) return m;
            Color tint = imported.HasProperty("_Color") ? imported.color : Color.white;
            tint.a = 1f;
            if (n.Contains("Glass")) m = Glass;
            // masonry gets the game's own weathered surfaces (the Blender previews' mixed textures do not survive FBX)
            else if (n.StartsWith("Wall_")) m = Prims.Mat(tint, n.Contains("brick") ? Surface.FacadeBrick : n.Contains("concrete") ? Surface.Concrete : Surface.Stucco);
            else if (n.StartsWith("BaseTile")) m = Prims.Mat(new Color(0.75f, 0.6f, 0.55f), Surface.FacadeBrick);
            else if (n.StartsWith("Trim") || n.StartsWith("ShopWall")) m = Prims.Mat(tint, Surface.Concrete);
            else if (n.StartsWith("ShopFloor")) m = Prims.Mat(new Color(0.8f, 0.72f, 0.6f), Surface.Wood);
            else if (n.StartsWith("Awning")) m = Prims.Mat(tint, Surface.Awning);
            else if (n.StartsWith("Light"))
            {
                m = new Material(imported) { name = "Shopfront Light" };
                m.color = Color.white;
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", new Color(1.0f, 0.95f, 0.85f) * 1.6f);
            }
            else
            {
                m = new Material(imported) { name = "Shopfront " + n };
                m.enableInstancing = true;
            }
            s_mats[n] = m;
            return m;
        }

        /// <summary>Lays shopfronts along a street face: centre of the face at faceCentre (ground level), outward
        /// normal facing (unit, horizontal), width of the face; picks models by hash. Returns how many were placed.</summary>
        public static int Place(Transform parent, Vector3 faceCentre, Vector3 facing, float width, float height, int hash)
        {
            List<Kit> kits = Kits;
            if (kits.Count == 0 || width < 7f) return 0;
            int count = Mathf.Max(1, Mathf.RoundToInt(width / ModuleWidth));
            float each = width / count;
            Vector3 along = Vector3.Cross(Vector3.up, facing).normalized;
            hash &= 0x7fffffff;
            FrontCentres.Add(parent.TransformPoint(faceCentre));
            FrontFacings.Add(parent.TransformDirection(facing).normalized);
            for (int k = 0; k < count; k++)
            {
                Kit kit = kits[(hash / 3 + k * 7) % kits.Count];
                var go = new GameObject("Shopfront");
                go.transform.SetParent(parent, false);
                go.transform.localPosition = faceCentre + along * ((k + 0.5f) * each - width * 0.5f);
                // the model's street side faces local -z when its interior is +z: turn it so the street side faces out
                Vector3 street = kit.interiorPlusZ ? Vector3.back : Vector3.forward;
                go.transform.localRotation = Quaternion.Euler(0f, Vector3.SignedAngle(street, facing, Vector3.up), 0f);
                // scale to the real mesh width, then a 3 cm inset so neighbouring side walls don't share a plane
                go.transform.localScale = new Vector3(each / kit.width * 0.97f, height / ModuleHeight, 1f);
                foreach (var part in kit.parts)
                {
                    var child = new GameObject(part.name.StartsWith("Light") ? "Shop Ceiling Strip" : "Shopfront Part");
                    child.transform.SetParent(go.transform, false);
                    child.AddComponent<MeshFilter>().sharedMesh = part.mesh;
                    child.AddComponent<MeshRenderer>().sharedMaterial = part.mat;
                    child.isStatic = true;
                }
                // you cannot walk through the glass
                var col = go.AddComponent<BoxCollider>();
                col.center = new Vector3(0f, ModuleHeight * 0.5f, kit.interiorPlusZ ? 0.3f : -0.3f);
                col.size = new Vector3(ModuleWidth, ModuleHeight, 0.4f);
                Placed++;
            }
            UrbanLife.Dress(parent, faceCentre, facing, width, hash);
            return count;
        }

        public static void ResetCounts() { Placed = 0; FrontCentres.Clear(); FrontFacings.Clear(); UrbanLife.ResetCounts(); }
    }
}
