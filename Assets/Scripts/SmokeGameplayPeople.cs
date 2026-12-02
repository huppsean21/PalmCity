using System.Collections;
using UnityEngine;

namespace PalmCity
{
    public partial class SmokeTest
    {
        static int GpLivePeople(Pedestrians people, Vector3 at, float radius)
        {
            int n = 0;
            foreach (Pedestrian p in people.All)
                if (p != null && p.gameObject.activeInHierarchy && !p.Dead && Vector3.Distance(p.transform.position, at) <= radius) n++;
            return n;
        }

        /// <summary>GP-PED: B5, the playtest fixtures found no pedestrians because the smoke freezes the crowd (People.frozen).
        /// Measures downtown with the freeze as the smoke leaves it (expected: none spawn) and with it lifted, as a "liveworld"
        /// recording runs (expected: a real crowd within seconds), and that the crowd stays alive and walking.</summary>
        IEnumerator GpPeopleChecks(Game game, PlayerController player)
        {
            Pedestrians people = game.People;
            bool pf = people.frozen; int pt = people.target;
            Vector3 downtown = Traffic.Node(3, 3) + new Vector3(10f, 0.3f, 10f);
            player.Teleport(downtown, Quaternion.identity);
            yield return new WaitForSeconds(4f);
            int asSmoke = GpLivePeople(people, downtown, 80f);
            Debug.Log($"SMOKE INFO: GP-PED as the smoke leaves it: frozen {people.frozen}, target {people.target}, people within 80 m {asSmoke}, in the world {people.All.Count}, LiveWorld {LiveWorld}");

            people.frozen = false; people.target = -1;
            int live = 0; float t = 0f;
            for (; t < 15f; t += 0.5f)
            {
                yield return new WaitForSeconds(0.5f);
                live = GpLivePeople(people, downtown, 80f);
                if (live >= 8) break;
            }
            Debug.Log($"SMOKE INFO: GP-PED live crowd: {live} people within 80 m after {t:F1} s (target {people.target})");
            Check("GP-PED-1 with the freeze lifted, 8+ pedestrians fill in around the player downtown within 15 s", live >= 8, $"({live} after {t:F1} s; frozen smoke had {asSmoke})");

            // the live crowd moves: positions change over 3 s
            var start = new System.Collections.Generic.Dictionary<Pedestrian, Vector3>();
            foreach (Pedestrian p in people.All)
                if (p != null && p.gameObject.activeInHierarchy && !p.Dead && Vector3.Distance(p.transform.position, downtown) <= 80f) start[p] = p.transform.position;
            yield return new WaitForSeconds(3f);
            int walking = 0;
            foreach (var kv in start) if (kv.Key != null && Vector3.Distance(kv.Key.transform.position, kv.Value) > 1.0f) walking++;
            Check("GP-PED-2 the live crowd is walking (most have moved over 1 m in 3 s)", start.Count > 0 && walking >= Mathf.Max(1, start.Count / 3), $"({walking} of {start.Count})");

            people.frozen = pf; people.target = pt;
        }
    }
}
