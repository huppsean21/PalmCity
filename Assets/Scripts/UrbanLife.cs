using System.Collections.Generic;
using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// Urbanize-style signs of life in front of the shops: the things people leave on a pavement. Menu A-boards, plastic
    /// chairs and a cooler where the owner sits out, fruit crates under the window, a hot-dog cart with its umbrella,
    /// bikes against the wall, stacked delivery crates and flattened cardboard, and the odd roadworks pen of cones and
    /// barriers. Laid out in the local frame of a shopfront run: x along the face, z out toward the kerb.
    /// </summary>
    public static class UrbanLife
    {
        public static int Props { get; private set; }
        public static readonly HashSet<string> Kinds = new HashSet<string>();
        public static void ResetCounts() { Props = 0; Kinds.Clear(); }

        static readonly Color[] ChairColours = { new Color(0.92f, 0.92f, 0.88f), new Color(0.75f, 0.12f, 0.1f), new Color(0.15f, 0.35f, 0.65f), new Color(0.2f, 0.45f, 0.2f) };
        static readonly Color[] FruitColours = { new Color(0.85f, 0.45f, 0.05f), new Color(0.75f, 0.08f, 0.06f), new Color(0.85f, 0.75f, 0.1f), new Color(0.35f, 0.55f, 0.12f) };
        static readonly Color Cardboard = new Color(0.55f, 0.42f, 0.28f), Steel = new Color(0.55f, 0.56f, 0.58f), DarkSteel = new Color(0.18f, 0.18f, 0.2f);

        /// <summary>Dress the pavement in front of one shopfront run. faceCentre is ground level at the face, facing points to the street.</summary>
        public static void Dress(Transform parent, Vector3 faceCentre, Vector3 facing, float width, int hash)
        {
            hash &= 0x7fffffff;
            var root = new GameObject("Pavement Life").transform;
            root.SetParent(parent, false);
            root.localPosition = faceCentre;
            root.localRotation = Quaternion.LookRotation(facing, Vector3.up);   // local +z = out toward the street
            var rng = new System.Random(hash);
            float half = width * 0.5f;
            int scenes = Mathf.Clamp(Mathf.RoundToInt(width / 7f), 1, 4);
            for (int s = 0; s < scenes; s++)
            {
                float x = -half + (s + 0.5f) * width / scenes + (float)(rng.NextDouble() - 0.5) * 1.5f;
                int kind = (hash / 7 + s * 5 + rng.Next(3)) % 8;
                switch (kind)
                {
                    case 0: ABoard(root, x, rng); break;
                    case 1: SitOut(root, x, rng); break;
                    case 2: FruitStand(root, x, rng); break;
                    case 3: if (rng.NextDouble() < 0.6) FoodCart(root, x, rng); else ABoard(root, x, rng); break;
                    case 4: Bikes(root, x, rng); break;
                    case 5: Delivery(root, x, rng); break;
                    case 6: if (rng.NextDouble() < 0.35) Roadworks(root, x, rng); else Delivery(root, x, rng); break;
                    default: SitOut(root, x, rng); break;
                }
            }
            Grit.Cull(root, 0.012f);
        }

        static GameObject B(Transform r, string name, Vector3 p, Vector3 size, Color c, Surface s = Surface.Plain, float rotY = 0f)
        {
            GameObject g = Prims.Box(name, r, p, size, c, false, s);
            if (rotY != 0f) g.transform.localRotation = Quaternion.Euler(0f, rotY, 0f);
            g.GetComponent<Renderer>().shadowCastingMode = size.y > 0.5f ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            Props++;
            return g;
        }

        static float Jit(System.Random rng, float a) => (float)(rng.NextDouble() - 0.5) * 2f * a;

        static void ABoard(Transform r, float x, System.Random rng)
        {
            Kinds.Add("menu board");
            float z = 1.2f + (float)rng.NextDouble() * 0.6f, yaw = Jit(rng, 18f);
            var board = new GameObject("A-Board").transform;
            board.SetParent(r, false);
            board.localPosition = new Vector3(x, 0f, z);
            board.localRotation = Quaternion.Euler(0f, yaw, 0f);
            for (int side = -1; side <= 1; side += 2)
            {
                GameObject leaf = B(board, "A-Board Leaf", new Vector3(0f, 0.48f, side * 0.17f), new Vector3(0.62f, 0.95f, 0.035f), new Color(0.08f, 0.09f, 0.08f));
                leaf.transform.localRotation = Quaternion.Euler(side * 10f, 0f, 0f);
                GameObject chalk = B(board, "A-Board Chalk", new Vector3(0f, 0.55f, side * 0.19f), new Vector3(0.48f, 0.55f, 0.01f), new Color(0.7f, 0.68f, 0.6f) * 0.55f);
                chalk.transform.localRotation = Quaternion.Euler(side * 10f, 0f, 0f);
            }
        }

        static void SitOut(Transform r, float x, System.Random rng)
        {
            Kinds.Add("plastic chairs");
            Color c = ChairColours[rng.Next(ChairColours.Length)];
            int n = 2 + rng.Next(2);
            for (int i = 0; i < n; i++)
            {
                float cx = x + (i - (n - 1) * 0.5f) * 0.75f + Jit(rng, 0.12f), cz = 0.75f + Jit(rng, 0.2f), yaw = Jit(rng, 35f) + (i % 2 == 0 ? 0f : 180f) * 0.15f;
                var chair = new GameObject("Plastic Chair").transform;
                chair.SetParent(r, false);
                chair.localPosition = new Vector3(cx, 0f, cz);
                chair.localRotation = Quaternion.Euler(0f, 180f + yaw, 0f);
                B(chair, "Chair Seat", new Vector3(0f, 0.44f, 0f), new Vector3(0.46f, 0.05f, 0.44f), c, Surface.Paint);
                B(chair, "Chair Back", new Vector3(0f, 0.7f, -0.21f), new Vector3(0.46f, 0.5f, 0.04f), c, Surface.Paint);
                for (int l = 0; l < 4; l++)
                    B(chair, "Chair Leg", new Vector3((l % 2 - 0.5f) * 0.4f, 0.21f, (l / 2 - 0.5f) * 0.38f), new Vector3(0.04f, 0.43f, 0.04f), c, Surface.Paint);
            }
            // a cooler and an upturned crate for a table
            B(r, "Cooler", new Vector3(x + (n * 0.45f) + 0.2f, 0.2f, 0.65f), new Vector3(0.6f, 0.4f, 0.38f), new Color(0.1f, 0.35f, 0.75f), Surface.Paint, Jit(rng, 20f));
            B(r, "Cooler Lid", new Vector3(x + (n * 0.45f) + 0.2f, 0.42f, 0.65f), new Vector3(0.62f, 0.05f, 0.4f), new Color(0.9f, 0.9f, 0.88f), Surface.Paint);
            B(r, "Crate Table", new Vector3(x, 0.2f, 1.35f), new Vector3(0.5f, 0.4f, 0.36f), new Color(0.12f, 0.12f, 0.13f), Surface.Rubber, Jit(rng, 25f));
            B(r, "Cans", new Vector3(x + 0.08f, 0.45f, 1.35f), new Vector3(0.07f, 0.11f, 0.07f), new Color(0.75f, 0.1f, 0.12f), Surface.Paint);
        }

        static void FruitStand(Transform r, float x, System.Random rng)
        {
            Kinds.Add("fruit crates");
            int n = 3 + rng.Next(3);
            for (int i = 0; i < n; i++)
            {
                float cx = x + (i - (n - 1) * 0.5f) * 0.52f;
                bool top = i % 2 == 1;
                float y = 0.18f;
                // a tilted wooden crate on a trestle, heaped with one fruit colour
                B(r, "Trestle", new Vector3(cx, 0.28f, 0.55f), new Vector3(0.5f, 0.56f, 0.5f), new Color(0.32f, 0.24f, 0.16f), Surface.Wood);
                GameObject crate = B(r, "Fruit Crate", new Vector3(cx, 0.56f + y * 0.5f, 0.6f), new Vector3(0.5f, y, 0.42f), new Color(0.6f, 0.47f, 0.3f), Surface.Wood);
                crate.transform.localRotation = Quaternion.Euler(top ? -18f : -12f, 0f, 0f);
                GameObject heap = B(r, "Fruit", new Vector3(cx, 0.56f + y + 0.02f, 0.62f), new Vector3(0.44f, 0.09f, 0.36f), FruitColours[(i + rng.Next(4)) % FruitColours.Length], Surface.Paint);
                heap.transform.localRotation = crate.transform.localRotation;
            }
            B(r, "Stand Awning", new Vector3(x, 2.25f, 0.75f), new Vector3(n * 0.55f + 0.4f, 0.04f, 1.3f), new Color(0.15f, 0.45f, 0.2f), Surface.Awning).transform.localRotation = Quaternion.Euler(-14f, 0f, 0f);
        }

        static void FoodCart(Transform r, float x, System.Random rng)
        {
            Kinds.Add("hot-dog cart");
            float z = 3.3f;
            var cart = new GameObject("Hot Dog Cart").transform;
            cart.SetParent(r, false);
            cart.localPosition = new Vector3(x, 0f, z);
            cart.localRotation = Quaternion.Euler(0f, Jit(rng, 10f), 0f);
            B(cart, "Cart Body", new Vector3(0f, 0.62f, 0f), new Vector3(1.6f, 0.75f, 0.8f), Steel, Surface.Glass);
            B(cart, "Cart Panel", new Vector3(0f, 0.62f, 0.41f), new Vector3(1.3f, 0.45f, 0.02f), new Color(0.85f, 0.75f, 0.15f), Surface.Paint);
            B(cart, "Cart Top", new Vector3(0f, 1.02f, 0f), new Vector3(1.65f, 0.06f, 0.85f), DarkSteel, Surface.Paint);
            for (int w = -1; w <= 1; w += 2)
                Prims.Make(PrimitiveType.Cylinder, "Cart Wheel", cart, new Vector3(w * 0.5f, 0.22f, 0.43f), new Vector3(0.44f, 0.03f, 0.44f), DarkSteel, false, Surface.Rubber)
                    .transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            B(cart, "Umbrella Pole", new Vector3(0.55f, 1.6f, 0f), new Vector3(0.04f, 1.2f, 0.04f), Steel, Surface.Paint);
            Color u = rng.NextDouble() < 0.5 ? new Color(0.85f, 0.15f, 0.1f) : new Color(0.15f, 0.4f, 0.8f);
            Canopy(cart, new Vector3(0.55f, 0f, 0f), u, new Color(0.95f, 0.93f, 0.85f));
            Props += 2;
        }

        /// <summary>A cart umbrella: one eight-panel cone over the pole (alternating colours, two-sided), its rim 2.3 m up so it
        /// is clear of heads and the follow camera. (It used to be four flat boards crossed at odd angles.)</summary>
        static void Canopy(Transform cart, Vector3 pole, Color a, Color b)
        {
            const int N = 8; const float R = 0.95f, rim = 2.3f, apex = 2.7f;  // 1.90 m across; was 1.05 (2.10 m), 4 of 38 still baked over 2.4 m
            var v = new List<Vector3>(); var tA = new List<int>(); var tB = new List<int>();
            Vector3 top = new Vector3(pole.x, apex, pole.z);
            for (int i = 0; i < N; i++)
            {
                float a0 = i * Mathf.PI * 2f / N, a1 = (i + 1) * Mathf.PI * 2f / N;
                Vector3 p0 = new Vector3(pole.x + Mathf.Cos(a0) * R, rim, pole.z + Mathf.Sin(a0) * R);
                Vector3 p1 = new Vector3(pole.x + Mathf.Cos(a1) * R, rim, pole.z + Mathf.Sin(a1) * R);
                bool up = Vector3.Cross(p0 - top, p1 - top).y > 0f;
                Vector3 q0 = up ? p0 : p1, q1 = up ? p1 : p0;
                List<int> t = i % 2 == 0 ? tA : tB;
                int s0 = v.Count;
                v.Add(top); v.Add(q0); v.Add(q1);                // top side
                v.Add(top); v.Add(q1); v.Add(q0);                // underside, reversed
                t.Add(s0); t.Add(s0 + 1); t.Add(s0 + 2);
                t.Add(s0 + 3); t.Add(s0 + 4); t.Add(s0 + 5);
            }
            var mesh = new Mesh { name = "Cart Umbrella", subMeshCount = 2 };
            mesh.SetVertices(v);
            var uv = new List<Vector2>();
            for (int i = 0; i < v.Count; i += 3) { uv.Add(new Vector2(0.5f, 1f)); uv.Add(new Vector2(0f, 0f)); uv.Add(new Vector2(1f, 0f)); }
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(tA, 0); mesh.SetTriangles(tB, 1);
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            var go = new GameObject("Umbrella");
            go.transform.SetParent(cart, false);
            // shopfronts are scaled to the face width (non-uniformly, and sometimes after the pavement is dressed), so a local scale cannot
            // keep the canopy at real metres (4 of 38 still came out 2.4 m across): once the hierarchy is final the canopy bakes its
            // real-metre mesh into the cart's space, so its world shape is exact
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<CanopyBake>();
            go.AddComponent<MeshRenderer>().sharedMaterials = new[] { Prims.Mat(a, Surface.Awning), Prims.Mat(b, Surface.Awning) };
            Props++;
        }

        /// <summary>Re-expresses a real-metre mesh (built around the cart's origin) in the cart's possibly squashed space, once the
        /// scaled shopfront hierarchy is final, so a canopy keeps its true size and shape.</summary>
        sealed class CanopyBake : MonoBehaviour
        {
            void Start()
            {
                Transform cart = transform.parent;
                var mf = GetComponent<MeshFilter>();
                if (cart != null && mf != null && mf.sharedMesh != null)
                {
                    Mesh src = mf.sharedMesh, baked = Instantiate(src);
                    baked.name = src.name + " Baked";
                    Vector3[] v = src.vertices;
                    for (int i = 0; i < v.Length; i++)
                        v[i] = cart.InverseTransformPoint(cart.position + cart.rotation * v[i]);
                    baked.vertices = v;
                    // if the cart scale still left the canopy over 2.3 m in world space, shrink it in xz about its centre
                    const float maxSpan = 2.30f;
                    float minX = 1e9f, maxX = -1e9f, minZ = 1e9f, maxZ = -1e9f;
                    for (int i = 0; i < v.Length; i++)
                    {
                        Vector3 w = cart.TransformPoint(v[i]);
                        if (w.x < minX) minX = w.x; if (w.x > maxX) maxX = w.x;
                        if (w.z < minZ) minZ = w.z; if (w.z > maxZ) maxZ = w.z;
                    }
                    float span = Mathf.Max(maxX - minX, maxZ - minZ);
                    if (span > maxSpan)
                    {
                        float shrink = maxSpan / span;
                        Vector3 mid = cart.InverseTransformPoint(new Vector3((minX + maxX) * 0.5f, cart.position.y, (minZ + maxZ) * 0.5f));
                        for (int i = 0; i < v.Length; i++)
                        {
                            Vector3 d = v[i] - mid;
                            v[i] = mid + new Vector3(d.x * shrink, d.y, d.z * shrink);
                        }
                        baked.vertices = v;
                    }
                    baked.RecalculateNormals(); baked.RecalculateBounds();
                    mf.sharedMesh = baked;
                    transform.localPosition = Vector3.zero; transform.localRotation = Quaternion.identity; transform.localScale = Vector3.one;
                }
                Destroy(this);
            }
        }

        static void Bikes(Transform r, float x, System.Random rng)
        {
            Kinds.Add("bikes");
            int n = 1 + rng.Next(3);
            for (int i = 0; i < n; i++)
            {
                var bike = new GameObject("Bike").transform;
                bike.SetParent(r, false);
                bike.localPosition = new Vector3(x + i * 0.65f, 0f, 0.45f);
                bike.localRotation = Quaternion.Euler(-5f + Jit(rng, 2f), Jit(rng, 6f), 0f);
                Color frame = ChairColours[rng.Next(ChairColours.Length)] * 0.8f;
                for (int w = -1; w <= 1; w += 2)
                {
                    Prims.Make(PrimitiveType.Cylinder, "Bike Wheel", bike, new Vector3(w * 0.52f, 0.34f, 0f), new Vector3(0.68f, 0.012f, 0.68f), DarkSteel, false, Surface.Rubber)
                        .transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    Props++;
                }
                B(bike, "Bike Frame", new Vector3(0f, 0.55f, 0f), new Vector3(0.95f, 0.04f, 0.04f), frame, Surface.Paint, 0f).transform.localRotation = Quaternion.Euler(0f, 0f, 8f);
                B(bike, "Bike Down Tube", new Vector3(-0.12f, 0.45f, 0f), new Vector3(0.04f, 0.5f, 0.04f), frame, Surface.Paint).transform.localRotation = Quaternion.Euler(0f, 0f, -30f);
                B(bike, "Bike Seat", new Vector3(-0.25f, 0.82f, 0f), new Vector3(0.24f, 0.05f, 0.1f), DarkSteel, Surface.Rubber);
                B(bike, "Bike Bars", new Vector3(0.42f, 0.9f, 0f), new Vector3(0.04f, 0.04f, 0.5f), DarkSteel, Surface.Paint);
            }
        }

        static void Delivery(Transform r, float x, System.Random rng)
        {
            Kinds.Add("delivery crates");
            int stacks = 1 + rng.Next(2);
            for (int k = 0; k < stacks; k++)
            {
                int h = 2 + rng.Next(4);
                Color c = rng.NextDouble() < 0.5 ? new Color(0.14f, 0.3f, 0.55f) : new Color(0.65f, 0.15f, 0.1f);
                for (int i = 0; i < h; i++)
                    B(r, "Milk Crate", new Vector3(x + k * 0.5f + Jit(rng, 0.03f), 0.15f + i * 0.29f, 0.35f + Jit(rng, 0.03f)), new Vector3(0.36f, 0.28f, 0.36f), c, Surface.Rubber, Jit(rng, 8f));
            }
            // flattened boxes leaning on the wall and a bag of rubbish
            B(r, "Cardboard", new Vector3(x - 0.7f, 0.5f, 0.12f), new Vector3(0.9f, 1.0f, 0.04f), Cardboard, Surface.Plain).transform.localRotation = Quaternion.Euler(-12f, Jit(rng, 10f), 0f);
            B(r, "Cardboard", new Vector3(x - 0.55f, 0.4f, 0.2f), new Vector3(0.7f, 0.8f, 0.04f), Cardboard * 0.9f, Surface.Plain).transform.localRotation = Quaternion.Euler(-16f, Jit(rng, 10f), 0f);
            Prims.Make(PrimitiveType.Sphere, "Trash Bag", r, new Vector3(x + 1.0f, 0.28f, 0.4f), new Vector3(0.6f, 0.55f, 0.55f), new Color(0.05f, 0.05f, 0.06f), false, Surface.Rubber);
            Props++;
        }

        static void Roadworks(Transform r, float x, System.Random rng)
        {
            Kinds.Add("roadworks");
            float z = 2.8f;
            // a dug-up patch of pavement with a steel plate, cones round it and a striped barrier
            B(r, "Dug Patch", new Vector3(x, 0.01f, z), new Vector3(2.2f, 0.02f, 1.6f), new Color(0.28f, 0.22f, 0.17f), Surface.Sand);
            B(r, "Road Plate", new Vector3(x + 0.2f, 0.03f, z), new Vector3(1.2f, 0.03f, 1.0f), new Color(0.3f, 0.28f, 0.25f), Surface.Paint);
            for (int i = 0; i < 4; i++)
            {
                Vector3 p = new Vector3(x + (i % 2 == 0 ? -1.3f : 1.3f), 0f, z + (i < 2 ? -1f : 1f));
                var cone = new GameObject("Traffic Cone").transform;
                cone.SetParent(r, false);
                cone.localPosition = p;
                B(cone, "Cone Base", new Vector3(0f, 0.02f, 0f), new Vector3(0.36f, 0.04f, 0.36f), new Color(0.1f, 0.1f, 0.1f), Surface.Rubber);
                B(cone, "Cone", new Vector3(0f, 0.3f, 0f), new Vector3(0.2f, 0.56f, 0.2f), new Color(0.95f, 0.4f, 0.05f), Surface.Paint);
                B(cone, "Cone Stripe", new Vector3(0f, 0.36f, 0f), new Vector3(0.21f, 0.08f, 0.21f), new Color(0.95f, 0.95f, 0.92f), Surface.Paint);
            }
            var bar = new GameObject("Barrier").transform;
            bar.SetParent(r, false);
            bar.localPosition = new Vector3(x, 0f, z + 1.15f);
            for (int leg = -1; leg <= 1; leg += 2)
                B(bar, "Barrier Leg", new Vector3(leg * 0.9f, 0.45f, 0f), new Vector3(0.06f, 0.9f, 0.4f), new Color(0.9f, 0.9f, 0.88f), Surface.Paint);
            for (int k = 0; k < 6; k++)
                B(bar, "Barrier Stripe", new Vector3(-0.75f + k * 0.3f, 0.8f, 0f), new Vector3(0.3f, 0.22f, 0.04f), k % 2 == 0 ? new Color(0.9f, 0.1f, 0.08f) : new Color(0.95f, 0.95f, 0.92f), Surface.Paint);
        }
    }
}
