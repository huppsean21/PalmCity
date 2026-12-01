using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace PalmCity
{
    /// <summary>One drop in the player's health: how much, from what, and where the player was.</summary>
    public struct DamageEvent
    {
        public float time, amount, healthAfter;
        public string source;     // the code that took the health ("Car.Explode", "Swim.Tick" ...)
        public string cause;      // plain words ("car exploded", "drowning" ...)
        public Vector3 position;
        public bool inCar, inWater;
        public float carSpeed;

        public override string ToString() =>
            $"t={time:F1} -{amount:F1} ({cause}; {source}) hp->{healthAfter:F1} at ({position.x:F0},{position.y:F1},{position.z:F0})"
            + (inCar ? $" in car {carSpeed:F0} m/s" : "") + (inWater ? " in water" : "");
    }

    /// <summary>
    /// Every drop in the player's health is recorded here with the code that caused it, so every death has a
    /// cause in the log (Sean and Michael's "I keep randomly dying", Dec 1). The source is read off the call
    /// stack only when health goes down, so the cost is paid per hit, not per frame.
    /// </summary>
    public static class DamageLog
    {
        public const int Keep = 64;
        static readonly List<DamageEvent> s_recent = new List<DamageEvent>();
        public static IReadOnlyList<DamageEvent> Recent => s_recent;
        public static int Count { get; private set; }

        public static void Record(PlayerController player, float amount, float after)
        {
            string source = Source();
            Car car = player != null ? player.CurrentCar : null;
            Vector3 pos = player != null ? player.transform.position : Vector3.zero;
            var e = new DamageEvent
            {
                time = Time.time, amount = amount, healthAfter = after, source = source, cause = Cause(source),
                position = pos, inCar = car != null,
                carSpeed = car != null && car.Body != null ? car.Body.linearVelocity.magnitude : 0f,
                inWater = player != null && player.Swim != null && player.Swim.Swimming,
            };
            s_recent.Add(e);
            if (s_recent.Count > Keep) s_recent.RemoveAt(0);
            Count++;
        }

        public static void Clear() { s_recent.Clear(); }

        /// <summary>Plain words for the code that hurt the player. "unexplained" means nothing known did.</summary>
        public static string Cause(string source)
        {
            if (string.IsNullOrEmpty(source)) return "unexplained";
            if (source.StartsWith("Swim.")) return "drowning";
            if (source == "Car.Explode") return "car exploded";
            if (source == "Car.Wreck") return "car wrecked nearby";
            if (source.StartsWith("Car.OnCollision")) return "car crash";
            if (source == "PlayerController.HitByCars") return "hit by a car";
            if (source.StartsWith("PlayerController.BailOut")) return "bailed out of a moving car";
            if (source.StartsWith("PlayerController.ThrowOff")) return "thrown off a bike";
            if (source.StartsWith("Melee.")) return "melee";
            if (source.StartsWith("Wanted.") || source.StartsWith("PoliceCar.") || source.StartsWith("Occupant.")) return "police / occupant gunfire";
            if (source.StartsWith("Pedestrian") || source.StartsWith("Characters.")) return "pedestrian";
            if (source.StartsWith("Fire") || source.Contains("Burn")) return "fire";
            if (source.StartsWith("Lifestyle.")) return "overeating";
            if (source.StartsWith("Weapon") || source.StartsWith("Projectile") || source.StartsWith("Grenade")) return "weapon";
            if (source.StartsWith("Smoke") || source.StartsWith("IntegrationTour")) return "test harness";
            return source;
        }

        /// <summary>The health drops in the last <paramref name="window"/> seconds, biggest cause first.</summary>
        public static string Explain(float window = 8f)
        {
            var sums = new Dictionary<string, float>();
            var counts = new Dictionary<string, int>();
            float now = Time.time;
            foreach (DamageEvent e in s_recent)
            {
                if (now - e.time > window) continue;
                string k = e.cause + " (" + e.source + ")";
                sums[k] = (sums.TryGetValue(k, out float s) ? s : 0f) + e.amount;
                counts[k] = (counts.TryGetValue(k, out int c) ? c : 0) + 1;
            }
            if (sums.Count == 0) return "unexplained (no damage recorded in the last " + window + "s)";
            var keys = new List<string>(sums.Keys);
            keys.Sort((a, b) => sums[b].CompareTo(sums[a]));
            var sb = new StringBuilder();
            foreach (string k in keys)
            {
                if (sb.Length > 0) sb.Append(", ");
                sb.Append(k).Append(" -").Append(sums[k].ToString("F0"));
                if (counts[k] > 1) sb.Append(" x").Append(counts[k]);
            }
            return sb.ToString();
        }

        /// <summary>The main cause of the last few seconds of damage, in plain words.</summary>
        public static string MainCause(float window = 8f)
        {
            float now = Time.time, best = 0f;
            string cause = "unexplained";
            var sums = new Dictionary<string, float>();
            foreach (DamageEvent e in s_recent)
            {
                if (now - e.time > window) continue;
                sums[e.cause] = (sums.TryGetValue(e.cause, out float s) ? s : 0f) + e.amount;
                if (sums[e.cause] > best) { best = sums[e.cause]; cause = e.cause; }
            }
            return cause;
        }

        static string Source()
        {
            var st = new System.Diagnostics.StackTrace(1, false);
            for (int i = 0; i < st.FrameCount; i++)
            {
                var m = st.GetFrame(i).GetMethod();
                if (m == null || m.DeclaringType == null) continue;
                System.Type t = m.DeclaringType;
                string method = m.Name;
                // coroutine and lambda bodies live in compiler-made nested types: <BailOutRoutine>d__12.MoveNext
                if (t.Name.StartsWith("<") && t.DeclaringType != null)
                {
                    int end = t.Name.IndexOf('>');
                    method = end > 1 ? t.Name.Substring(1, end - 1) : method;
                    t = t.DeclaringType;
                }
                else if (method.StartsWith("<"))
                {
                    int end = method.IndexOf('>');
                    if (end > 1) method = method.Substring(1, end - 1);
                }
                if (t == typeof(DamageLog)) continue;
                if (t == typeof(PlayerController) && (method == "set_health" || method == "Hurt")) continue;
                return t.Name + "." + method;
            }
            return "";
        }
    }
}
