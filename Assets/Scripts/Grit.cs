using System.Collections.Generic;
using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// The lived-in layer that makes the city read as a real place: shop signs with parody names,
    /// posters, window air conditioners, dumpsters, trash bags and empty dirt lots behind plywood.
    /// Every placement uses its own random numbers, so the shared city layout (and online play) is unchanged.
    /// </summary>
    public static class Grit
    {
        /// <summary>Signs in Assets/Resources/Signs/ShopSigns (2 across, 4 down).</summary>
        public const int ShopSignCount = 8;
        public static int SignsPlaced { get; private set; }
        public static int PropsPlaced { get; private set; }

        static readonly Dictionary<string, Material> s_signs = new Dictionary<string, Material>();
        static MaterialPropertyBlock s_block;
        static readonly int s_st = Shader.PropertyToID("_MainTex_ST");

        public static void Reset()
        {
            s_signs.Clear();
            SignsPlaced = 0;
            PropsPlaced = 0;
            NeonPlaced = 0;
        }

        /// <summary>A material for a sign picture in Resources/Signs. Lit signs glow after dark like the windows do.</summary>
        public static Material SignMaterial(string name, bool glows = true)
        {
            if (s_signs.TryGetValue(name, out Material m) && m != null)
                return m;
            Texture2D tex = Resources.Load<Texture2D>("Signs/" + name);
            m = new Material(Prims.Mat(Color.white).shader) { name = "Sign " + name, color = Color.white };
            if (tex != null)
                m.mainTexture = tex;
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.35f);
            if (glows && tex != null && m.HasProperty("_EmissionMap"))
            {
                m.SetTexture("_EmissionMap", tex);
                m.SetColor("_EmissionColor", Color.black);
                m.EnableKeyword("_EMISSION");
                Prims.FacadeMaterials.Add(m);
                Prims.GlowColor[m] = new Color(0.95f, 0.9f, 0.82f);   // backlit sign boxes: lit, but still readable under bloom
            }
            m.enableInstancing = true;
            s_signs[name] = m;
            return m;
        }

        /// <summary>A flat picture facing outward; cell picks one tile of an atlas (columns x rows, row 0 at the top).</summary>
        public static GameObject Picture(Transform parent, string name, Material mat, Vector3 localPos, float width, float height, Vector3 outward,
            int cell = 0, int columns = 1, int rows = 1)
        {
            GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = name;
            Object.Destroy(quad.GetComponent<Collider>());
            quad.transform.SetParent(parent, false);
            quad.transform.localPosition = localPos;
            quad.transform.localRotation = Quaternion.LookRotation(-outward.normalized, Vector3.up);
            quad.transform.localScale = new Vector3(width, height, 1f);
            var r = quad.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (columns > 1 || rows > 1)
            {
                if (s_block == null) s_block = new MaterialPropertyBlock();
                s_block.Clear();
                int cx = cell % columns, cy = cell / columns;
                s_block.SetVector(s_st, new Vector4(1f / columns, 1f / rows, cx / (float)columns, (rows - 1 - cy) / (float)rows));
                r.SetPropertyBlock(s_block);
            }
            return quad;
        }

        public static int NeonPlaced { get; private set; }
        static readonly Color[] Neon =
        {
            new Color(1f, 0.12f, 0.55f), new Color(0.10f, 0.85f, 1f), new Color(0.30f, 1f, 0.35f), new Color(1f, 0.10f, 0.06f),
            new Color(1f, 0.55f, 0.08f), new Color(0.62f, 0.25f, 1f),
        };

        /// <summary>A neon tube bent round a sign, glowing a saturated colour after dark (dull glass tube by day).</summary>
        public static void NeonFrame(Transform parent, Vector3 centre, float width, float height, Vector3 outward, int pick)
        {
            Vector3 o = outward.normalized;
            Vector3 along = Vector3.Cross(Vector3.up, o).normalized;
            Color c = Neon[(pick & 0x7fffffff) % Neon.Length];
            Material tube = Prims.GlowVariant(Prims.Mat(Color.Lerp(c, Color.white, 0.55f) * 0.6f), c * 2.0f);
            Quaternion rot = Quaternion.LookRotation(o);
            Vector3 front = centre + o * 0.09f;
            const float t = 0.045f;
            foreach ((Vector3 p, Vector3 sc) in new[]
            {
                (front + Vector3.up * (height * 0.5f + 0.1f), new Vector3(width + 0.2f + t, t, t)),
                (front - Vector3.up * (height * 0.5f + 0.1f), new Vector3(width + 0.2f + t, t, t)),
                (front + along * (width * 0.5f + 0.1f), new Vector3(t, height + 0.2f, t)),
                (front - along * (width * 0.5f + 0.1f), new Vector3(t, height + 0.2f, t)),
            })
            {
                GameObject g = Prims.Box("Neon", parent, p, sc, Color.white, false);
                g.transform.localRotation = rot;
                var r = g.GetComponent<Renderer>();
                r.sharedMaterial = tube;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            NeonPlaced++;
        }

        /// <summary>A lit shop sign on a dark metal backing, 4:1, on the face of a building.</summary>
        public static void ShopSign(Transform parent, Vector3 localPos, float width, Vector3 outward, int cell)
        {
            float height = width / 4f;
            Vector3 o = outward.normalized;
            Vector3 along = Vector3.Cross(Vector3.up, o);
            GameObject back = Prims.Box("Sign Backing", parent, localPos - o * 0.04f, Vector3.one, new Color(0.10f, 0.10f, 0.11f), false);
            back.transform.localRotation = Quaternion.LookRotation(o);
            back.transform.localScale = new Vector3(width + 0.12f, height + 0.12f, 0.08f);
            Picture(parent, "Shop Sign", SignMaterial("ShopSigns"), localPos + o * 0.005f, width, height, o, cell, 2, 4);
            if ((SignsPlaced * 7 + cell) % 5 < 2)   // about two signs in five get a neon outline
                NeonFrame(parent, localPos, width, height, o, SignsPlaced * 3 + cell);
            SignsPlaced++;
        }

        /// <summary>A named storefront sign (Resources/Signs/Sign_name, 5:1) on a backing board.</summary>
        public static GameObject StoreSign(Transform parent, string sign, Vector3 localPos, float width, Vector3 outward)
        {
            float height = width / 5f;
            Vector3 o = outward.normalized;
            GameObject back = Prims.Box("Sign Board " + sign, parent, localPos - o * 0.06f, Vector3.one, new Color(0.12f, 0.12f, 0.13f), false);
            back.transform.localRotation = Quaternion.LookRotation(o);
            back.transform.localScale = new Vector3(width + 0.2f, height + 0.2f, 0.1f);
            GameObject face = Picture(parent, "Sign " + sign, SignMaterial("Sign_" + sign), localPos + o * 0.005f, width, height, o);
            if (sign == "Barber" || sign == "Clothes" || sign == "Food" || sign == "Guns" || sign == "Liquor" || sign == "Diner")
                NeonFrame(parent, localPos, width, height, o, sign.Length * 5 + sign[0]);
            SignsPlaced++;
            return face;
        }

        /// <summary>Window air conditioners hanging out of a few windows on the two long faces.</summary>
        public static void WallUnits(Transform block, Vector3 basePos, float w, float d, float h, int seed)
        {
            var rng = new System.Random(4400 + seed);
            int across = Mathf.Max(1, Mathf.RoundToInt((w + d) * 0.5f / 3.4f));   // same window count as the facade texture
            int floors = Mathf.Max(1, Mathf.RoundToInt(h / 3.2f));
            float fh = h / floors, spacing = w / across;
            Color metal = new Color(0.66f, 0.64f, 0.58f);
            Transform root = new GameObject("Wall Units").transform;
            root.SetParent(block, false);
            for (int side = -1; side <= 1; side += 2)
            {
                for (int f = 2; f < Mathf.Min(floors, 12); f++)
                {
                    for (int i = 0; i < across; i++)
                    {
                        if (rng.Next(100) >= 9)
                            continue;
                        float x = basePos.x - w * 0.5f + (i + 0.5f) * spacing;
                        float y = basePos.y + f * fh + fh * 0.33f;
                        float z = basePos.z + side * (d * 0.5f + 0.22f);
                        GameObject unit = Prims.Box("AC Unit", root, new Vector3(x, y, z), new Vector3(0.66f, 0.42f, 0.46f), metal, false, Surface.Paint);
                        unit.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        PropsPlaced++;
                    }
                }
            }
            Cull(root, 0.02f);
        }

        /// <summary>Dumpster and trash bags in the gap between a building and its neighbour.</summary>
        public static void BackAlley(Transform block, Vector3 basePos, float w, float d, int outerSide, int seed)
        {
            var rng = new System.Random(5500 + seed);
            int inner = -outerSide;
            float face = basePos.x + inner * w * 0.5f;
            float space = Mathf.Abs(face);   // lots split at the block's centre line
            if (space < 1.4f || rng.Next(100) < 35)
                return;
            Transform root = new GameObject("Back Alley").transform;
            root.SetParent(block, false);
            float x = face + inner * Mathf.Min(space * 0.5f, 0.75f);
            float z = basePos.z + ((float)rng.NextDouble() - 0.5f) * d * 0.5f;
            Color bin = rng.Next(2) == 0 ? new Color(0.14f, 0.24f, 0.17f) : new Color(0.18f, 0.22f, 0.30f);
            Prims.Box("Dumpster", root, new Vector3(x, basePos.y + 0.6f, z), new Vector3(1.1f, 1.2f, 1.9f), bin, true, Surface.Paint);
            Prims.Box("Dumpster Lid", root, new Vector3(x, basePos.y + 1.23f, z), new Vector3(1.16f, 0.06f, 1.96f), new Color(0.08f, 0.08f, 0.08f), false);
            int bags = 2 + rng.Next(4);
            for (int i = 0; i < bags; i++)
            {
                float s = 0.45f + 0.25f * (float)rng.NextDouble();
                Prims.Make(PrimitiveType.Sphere, "Trash Bag", root, new Vector3(x + ((float)rng.NextDouble() - 0.5f) * 0.6f, basePos.y + s * 0.4f, z + 1.3f + i * 0.45f),
                    new Vector3(s, s * 0.8f, s), new Color(0.05f, 0.05f, 0.06f), false, Surface.Rubber);
            }
            PropsPlaced += 2 + bags;
            Cull(root, 0.015f);
        }

        /// <summary>An empty lot: dirt, plywood hoarding on the street sides with layered posters, and some junk.</summary>
        public static void EmptyLot(Transform block, Vector3 centre, float size, int sideX, int sideZ, int seed)
        {
            var rng = new System.Random(6600 + seed);
            Transform root = new GameObject("Empty Lot").transform;
            root.SetParent(block, false);
            Prims.Box("Dirt", root, centre + new Vector3(0f, 0.015f, 0f), new Vector3(size, 0.03f, size), new Color(0.66f, 0.56f, 0.44f), false, Surface.Sand, size / 6f, size / 6f);
            Material posters = SignMaterial("Posters", false);
            Color ply = new Color(0.60f, 0.50f, 0.38f);
            float half = size * 0.5f;
            for (int k = 0; k < 2; k++)
            {
                // k = 0: the side facing the x street, k = 1: the side facing the z street
                Vector3 outward = k == 0 ? new Vector3(sideX, 0f, 0f) : new Vector3(0f, 0f, sideZ);
                Vector3 mid = centre + outward * half + Vector3.up * 1.2f;
                GameObject board = Prims.Box("Hoarding", root, mid, Vector3.one, ply, true, Surface.Stucco);
                board.transform.localRotation = Quaternion.LookRotation(outward);
                board.transform.localScale = new Vector3(size, 2.4f, 0.08f);
                Vector3 along = Vector3.Cross(Vector3.up, outward);
                int count = 3 + rng.Next(4);
                for (int i = 0; i < count; i++)
                {
                    float t = ((float)rng.NextDouble() - 0.5f) * (size - 2f);
                    float ph = 1.05f + 0.25f * (float)rng.NextDouble();
                    Picture(root, "Poster", posters, mid + along * t + outward * (0.045f + 0.002f * i) + Vector3.up * (((float)rng.NextDouble() - 0.5f) * 0.4f),
                        ph / 1.5f, ph, outward, rng.Next(8), 4, 2);
                }
                PropsPlaced += 1 + count;
            }
            // junk on the dirt
            Prims.Make(PrimitiveType.Cylinder, "Old Tyre", root, centre + new Vector3(((float)rng.NextDouble() - 0.5f) * size * 0.5f, 0.12f, ((float)rng.NextDouble() - 0.5f) * size * 0.5f),
                new Vector3(0.7f, 0.1f, 0.7f), new Color(0.05f, 0.05f, 0.05f), false, Surface.Rubber);
            for (int i = 0; i < 4; i++)
            {
                float s = 0.4f + 0.3f * (float)rng.NextDouble();
                Prims.Make(PrimitiveType.Sphere, "Trash Bag", root, centre + new Vector3(((float)rng.NextDouble() - 0.5f) * size * 0.7f, s * 0.35f, ((float)rng.NextDouble() - 0.5f) * size * 0.7f),
                    new Vector3(s, s * 0.75f, s), new Color(0.06f, 0.06f, 0.07f), false, Surface.Rubber);
            }
            PropsPlaced += 5;
            Cull(root, 0.01f);
        }

        /// <summary>Small things are not drawn from far away, which keeps the frame rate up.</summary>
        internal static void Cull(Transform root, float screenSize)
        {
            Renderer[] rs = root.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return;
            LODGroup lod = root.gameObject.AddComponent<LODGroup>();
            lod.SetLODs(new[] { new LOD(screenSize, rs) });
            lod.RecalculateBounds();
        }
    }
}
