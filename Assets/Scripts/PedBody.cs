using System.Collections.Generic;
using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// Body variants of the same person: young / middle-aged / old, skinny / average / fat, muscled.
    /// Driven by MPFB2 shapekeys on a shared skeleton (PC_AgeYoung, PC_AgeOld, PC_WeightSkinny,
    /// PC_WeightFat, PC_MuscleMin, PC_MuscleMax, plus the older "Muscle" alias). All ages are
    /// clearly adult — there is no child variant. Peds pick a build at dress time, weighted by
    /// district and look. The player's gym and food sliders write the same keys.
    /// </summary>
    public enum BodyAge { Young, Middle, Old }

    public struct PedBuild
    {
        public BodyAge Age;
        /// <summary>0 skinny, 0.5 average, 1 fat.</summary>
        public float Weight;
        /// <summary>0 soft, 0.5 average, 1 muscled.</summary>
        public float Muscle;

        public static PedBuild Average => new PedBuild { Age = BodyAge.Middle, Weight = 0.5f, Muscle = 0.5f };
    }

    public static class PedBody
    {
        public const string KeyAgeYoung = "PC_AgeYoung";
        public const string KeyAgeOld = "PC_AgeOld";
        public const string KeyWeightSkinny = "PC_WeightSkinny";
        public const string KeyWeightFat = "PC_WeightFat";
        public const string KeyMuscleMin = "PC_MuscleMin";
        public const string KeyMuscleMax = "PC_MuscleMax";
        public const string KeyMuscleAlias = "Muscle";
        public const string KeyFatAlias = "Fat";

        public static int Applied;
        public static int Picked;
        public static readonly Dictionary<BodyAge, int> AgeCounts = new Dictionary<BodyAge, int>();
        public static int LastShapeKeysUsed;
        public static PedBuild LastPick;

        /// <summary>District weights for age: young, middle, old. Always sums to 1.</summary>
        public static float[] AgeWeights(PedDistrict d, PedLook look)
        {
            if (look == PedLook.Elderly) return new[] { 0f, 0.08f, 0.92f };
            if (look == PedLook.Jogger) return new[] { 0.55f, 0.40f, 0.05f };
            if (look == PedLook.Beach) return new[] { 0.62f, 0.30f, 0.08f };
            if (look == PedLook.Cop) return new[] { 0.22f, 0.63f, 0.15f };
            if (look == PedLook.Business) return new[] { 0.28f, 0.58f, 0.14f };
            switch (d)
            {
                case PedDistrict.Downtown: return new[] { 0.42f, 0.48f, 0.10f };
                case PedDistrict.Midtown: return new[] { 0.36f, 0.48f, 0.16f };
                case PedDistrict.Suburbs: return new[] { 0.18f, 0.42f, 0.40f };
                case PedDistrict.Hood: return new[] { 0.48f, 0.38f, 0.14f };
                case PedDistrict.Docks: return new[] { 0.22f, 0.58f, 0.20f };
                case PedDistrict.Beach: return new[] { 0.60f, 0.32f, 0.08f };
                default: return new[] { 0.34f, 0.48f, 0.18f };
            }
        }

        /// <summary>Weight-slider means (skinny, average, fat) plus a muscle mean, 0..1.</summary>
        public static void BuildMeans(PedDistrict d, PedLook look, out float skinny, out float average, out float fat, out float muscle)
        {
            skinny = 0.25f; average = 0.50f; fat = 0.25f; muscle = 0.45f;
            if (look == PedLook.Jogger) { skinny = 0.40f; average = 0.50f; fat = 0.10f; muscle = 0.78f; }
            else if (look == PedLook.Elderly) { skinny = 0.40f; average = 0.40f; fat = 0.20f; muscle = 0.22f; }
            else if (look == PedLook.Beach) { skinny = 0.38f; average = 0.48f; fat = 0.14f; muscle = 0.55f; }
            else if (look == PedLook.Business) { skinny = 0.22f; average = 0.58f; fat = 0.20f; muscle = 0.35f; }
            else if (look == PedLook.Cop) { skinny = 0.18f; average = 0.62f; fat = 0.20f; muscle = 0.55f; }
            else if (look == PedLook.Gang) { skinny = 0.22f; average = 0.50f; fat = 0.28f; muscle = 0.62f; }
            else if (look == PedLook.Dock) { skinny = 0.16f; average = 0.50f; fat = 0.34f; muscle = 0.58f; }
            else
            {
                switch (d)
                {
                    case PedDistrict.Downtown: skinny = 0.30f; average = 0.50f; fat = 0.20f; muscle = 0.42f; break;
                    case PedDistrict.Midtown: skinny = 0.25f; average = 0.50f; fat = 0.25f; muscle = 0.45f; break;
                    case PedDistrict.Suburbs: skinny = 0.16f; average = 0.46f; fat = 0.38f; muscle = 0.32f; break;
                    case PedDistrict.Hood: skinny = 0.22f; average = 0.48f; fat = 0.30f; muscle = 0.52f; break;
                    case PedDistrict.Docks: skinny = 0.16f; average = 0.48f; fat = 0.36f; muscle = 0.55f; break;
                    case PedDistrict.Beach: skinny = 0.38f; average = 0.48f; fat = 0.14f; muscle = 0.55f; break;
                }
            }
        }

        public static PedBuild Pick(PedDistrict district, PedLook look)
        {
            float[] aw = AgeWeights(district, look);
            float r = Random.value;
            BodyAge age = r < aw[0] ? BodyAge.Young : r < aw[0] + aw[1] ? BodyAge.Middle : BodyAge.Old;
            // Adult floor: Young is a young adult, never a child.
            BuildMeans(district, look, out float sk, out float av, out float ft, out float musMean);
            float bucket = Random.value;
            float weight;
            if (bucket < sk) weight = Random.Range(0.00f, 0.28f);
            else if (bucket < sk + av) weight = Random.Range(0.38f, 0.62f);
            else weight = Random.Range(0.75f, 1.00f);
            float muscle = Mathf.Clamp01(musMean + Random.Range(-0.18f, 0.18f));
            var build = new PedBuild { Age = age, Weight = weight, Muscle = muscle };
            LastPick = build;
            Picked++;
            AgeCounts.TryGetValue(age, out int n);
            AgeCounts[age] = n + 1;
            return build;
        }

        /// <summary>Map player gym/food stats (0..100) onto the same shapekeys. Age is identity, not a gym slider.</summary>
        public static PedBuild FromStats(float muscle, float fat, BodyAge age = BodyAge.Young)
        {
            return new PedBuild
            {
                Age = age,
                Weight = Mathf.Clamp01(fat / 100f),
                Muscle = Mathf.Clamp01(muscle / 100f)
            };
        }

        public static int Apply(Component root, PedBuild build)
        {
            if (root == null) return 0;
            int used = 0;
            // Age: mutually exclusive young/old around a middle-aged basis.
            float young = build.Age == BodyAge.Young ? 1f : 0f;
            float old = build.Age == BodyAge.Old ? 1f : 0f;
            used += SetKey(root, KeyAgeYoung, young * 100f);
            used += SetKey(root, KeyAgeOld, old * 100f);
            // Weight: skinny and fat are opposite sides of the basis.
            float w = Mathf.Clamp01(build.Weight);
            float fat = Mathf.InverseLerp(0.5f, 1f, w);
            float skinny = Mathf.InverseLerp(0.5f, 0f, w);
            used += SetKey(root, KeyWeightFat, fat * 100f);
            used += SetKey(root, KeyFatAlias, fat * 100f);
            used += SetKey(root, KeyWeightSkinny, skinny * 100f);
            // Muscle: min and max around the basis.
            float m = Mathf.Clamp01(build.Muscle);
            float musMax = Mathf.InverseLerp(0.5f, 1f, m);
            float musMin = Mathf.InverseLerp(0.5f, 0f, m);
            used += SetKey(root, KeyMuscleMax, musMax * 100f);
            used += SetKey(root, KeyMuscleAlias, musMax * 100f);
            used += SetKey(root, KeyMuscleMin, musMin * 100f);
            LastShapeKeysUsed = used;
            if (used > 0) Applied++;
            return used;
        }

        static int SetKey(Component root, string name, float weight0to100)
        {
            int n = 0;
            foreach (SkinnedMeshRenderer r in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (r == null || r.sharedMesh == null) continue;
                int i = r.sharedMesh.GetBlendShapeIndex(name);
                if (i < 0) continue;
                r.SetBlendShapeWeight(i, Mathf.Clamp(weight0to100, 0f, 100f));
                n++;
            }
            return n;
        }

        /// <summary>True when this renderer (or its children) carries the shared-skeleton body keys.</summary>
        public static bool HasKeys(Component root)
        {
            if (root == null) return false;
            foreach (SkinnedMeshRenderer r in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (r == null || r.sharedMesh == null) continue;
                if (r.sharedMesh.GetBlendShapeIndex(KeyAgeOld) >= 0 ||
                    r.sharedMesh.GetBlendShapeIndex(KeyWeightFat) >= 0 ||
                    r.sharedMesh.GetBlendShapeIndex(KeyMuscleMax) >= 0 ||
                    r.sharedMesh.GetBlendShapeIndex(KeyMuscleAlias) >= 0)
                    return true;
            }
            return false;
        }
    }
}
