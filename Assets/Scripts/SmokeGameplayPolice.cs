using System.Collections;
using UnityEngine;

namespace PalmCity
{
    public partial class SmokeTest
    {
        /// <summary>GP-COP: the San Andreas police response to fighting in the live game (crowd and police spawning ON,
        /// which the usual smoke freezes): a punch on a bystander earns a star, a squad car shows up within a few seconds
        /// and reaches the player within half a minute. Also logs the timeline so a slow response can be tuned.</summary>
        IEnumerator GpPoliceChecks(Game game, PlayerController player)
        {
            Pedestrians people = game.People; Traffic roads = game.Roads; Wanted police = game.Heat; PlayerState me = game.Me;
            bool pf = people.frozen, rf = roads.frozen, ps = police.spawning; int pt = people.target, rt = roads.target;
            me.ClearWanted(); police.DismissAll();
            Vector3 downtown = Traffic.Node(3, 3) + new Vector3(10f, 0.3f, 10f);
            player.Teleport(downtown, Quaternion.identity);
            people.frozen = false; people.target = -1; roads.frozen = false; roads.target = -1; police.spawning = true;
            // wait for the live crowd to fill in around the player
            Pedestrian foe = null;
            for (float t = 0f; t < 15f && foe == null; t += 0.25f)
            {
                yield return new WaitForSeconds(0.25f);
                float best = 40f;
                foreach (Pedestrian p in people.All)
                {
                    if (p == null || !p.CanBeHit) continue;
                    float d = Vector3.Distance(p.transform.position, player.transform.position);
                    if (d < best) { best = d; foe = p; }
                }
            }
            Check("GP-COP-0 a live bystander is within 40 m of the player downtown", foe != null, $"(people in the world {people.All.Count})");
            if (foe == null) { people.frozen = pf; roads.frozen = rf; police.spawning = ps; people.target = pt; roads.target = rt; yield break; }

            // stand next to the bystander, face them, throw the punch's damage through the same call the fists use
            Vector3 fp = foe.transform.position;
            player.Teleport(fp + new Vector3(0f, 0.1f, -1.4f), Quaternion.identity);
            yield return new WaitForSeconds(0.4f);
            int stars0 = me.Stars;
            float t0 = Time.time;
            foe.Damage(8f, true, me);
            yield return null;
            Check("GP-COP-1 punching a bystander raises a wanted star", me.Stars >= 1 && stars0 == 0, $"(stars {stars0} -> {me.Stars})");

            float firstCop = -1f, arrived = -1f, nearest = 9999f; int seen = 0;
            while (Time.time - t0 < 45f && arrived < 0f)
            {
                yield return new WaitForSeconds(0.25f);
                int n = 0;
                foreach (PoliceCar c in police.Cops)
                {
                    if (c == null || c.Car == null || c.Target != me) continue;
                    n++;
                    float d = Vector3.Distance(c.transform.position, player.transform.position);
                    nearest = Mathf.Min(nearest, d);
                    if (firstCop < 0f) { firstCop = Time.time - t0; Debug.Log($"SMOKE INFO: GP-COP first squad car at +{firstCop:F1} s, {d:F0} m away"); }
                    if (d < 30f && arrived < 0f) arrived = Time.time - t0;
                }
                seen = Mathf.Max(seen, n);
                if (me.Stars < 1) me.ClearWanted();
            }
            Debug.Log($"SMOKE INFO: GP-COP timeline: first car +{firstCop:F1} s, within 30 m +{arrived:F1} s, nearest {nearest:F0} m, cars seen {seen}, stars now {me.Stars}");
            Check("GP-COP-2 a squad car is on the street within 6 s of the punch", firstCop >= 0f && firstCop <= 6f, $"(first car at {firstCop:F1} s)");
            Check("GP-COP-3 a squad car reaches the player (30 m) within 30 s of the punch", arrived >= 0f && arrived <= 30f, $"(arrived {arrived:F1} s, nearest {nearest:F0} m)");

            me.ClearWanted(); police.DismissAll();
            people.frozen = pf; roads.frozen = rf; police.spawning = ps; people.target = pt; roads.target = rt;
        }
    }
}
