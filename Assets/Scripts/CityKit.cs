using System.Collections.Generic;
using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// Places downloaded building models (Kenney's City Kits, CC0, in Assets/Resources/City) on a lot:
    /// scaled to fit the footprint, sat on the ground, with a simple box to bump into.
    /// </summary>
    public static class CityKit
    {
        struct Entry { public GameObject prefab; public Bounds bounds; }
        static readonly Dictionary<string, Entry> s_cache = new Dictionary<string, Entry>();
        public static int Placed { get; private set; }

        public static void Reset() { Placed = 0; }

        static bool Load(string path, out Entry entry)
        {
            if (s_cache.TryGetValue(path, out entry))
                return entry.prefab != null;

            entry = new Entry { prefab = Resources.Load<GameObject>(path) };
            if (entry.prefab != null)
            {
                GameObject probe = Object.Instantiate(entry.prefab, Vector3.zero, Quaternion.identity);
                Renderer[] renderers = probe.GetComponentsInChildren<Renderer>();
                if (renderers.Length == 0)
                {
                    entry.prefab = null;
                }
                else
                {
                    Bounds b = renderers[0].bounds;
                    foreach (Renderer r in renderers) b.Encapsulate(r.bounds);
                    entry.bounds = b;
                    Debug.Log($"CITYKIT {path} size={b.size.x:F2} x {b.size.y:F2} x {b.size.z:F2} centre={b.center}");
                }
                Object.DestroyImmediate(probe);
            }
            s_cache[path] = entry;
            return entry.prefab != null;
        }

        /// <summary>
        /// Puts a model on a lot. width and depth are the lot's size along x and z; yaw must be a multiple of 90.
        /// Returns null if the model is missing. size is the finished building's size in metres.
        /// </summary>
        public static GameObject Place(Transform parent, string path, Vector3 localPos, float width, float depth, float yaw, out Vector3 size, float maxScale = 100f)
        {
            size = Vector3.zero;
            if (!Load(path, out Entry entry))
                return null;

            Bounds b = entry.bounds;
            bool turned = Mathf.Abs(Mathf.DeltaAngle(yaw, 90f)) < 1f || Mathf.Abs(Mathf.DeltaAngle(yaw, 270f)) < 1f;
            float bx = turned ? b.size.z : b.size.x, bz = turned ? b.size.x : b.size.z;
            float scale = Mathf.Min(maxScale, Mathf.Min(width / Mathf.Max(0.01f, bx), depth / Mathf.Max(0.01f, bz)));

            GameObject go = Object.Instantiate(entry.prefab, parent);
            Quaternion rotation = Quaternion.Euler(0f, yaw, 0f);
            Vector3 centre = rotation * new Vector3(b.center.x, 0f, b.center.z) * scale;
            go.transform.localRotation = rotation * entry.prefab.transform.localRotation;
            go.transform.localScale = entry.prefab.transform.localScale * scale;
            go.transform.localPosition = new Vector3(localPos.x - centre.x, localPos.y - b.min.y * scale, localPos.z - centre.z);

            // one box to bump into, in the parent's space so the model's own import rotation does not matter
            var solid = new GameObject("Solid");
            solid.transform.SetParent(parent, false);
            solid.transform.localPosition = new Vector3(localPos.x, localPos.y + b.size.y * scale * 0.5f, localPos.z);
            size = new Vector3(bx * scale, b.size.y * scale, bz * scale);
            solid.AddComponent<BoxCollider>().size = size * 0.96f;

            Placed++;
            return go;
        }
    }
}
