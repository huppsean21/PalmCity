using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// Crash damage scales with the hit, San Andreas / GTA V style: a slow bump (a tractor too) dents at most, only a
    /// hard hit does heavy damage, running people over never wrecks the car, and crashes log no particle errors.
    /// </summary>
    public partial class SmokeTest
    {
        /// <summary>Each renderer's centre in the car's own space, to spot parts knocked off or flung.</summary>
        static Dictionary<Renderer, Vector3> PartSnapshot(Car car)
        {
            var d = new Dictionary<Renderer, Vector3>();
            foreach (Renderer r in car.GetComponentsInChildren<Renderer>())
                if (r != null && r.enabled && !(r is ParticleSystemRenderer))
                    d[r] = car.transform.InverseTransformPoint(r.bounds.center);
            return d;
        }

        static int PartsMoved(Car car, Dictionary<Renderer, Vector3> before, float limit = 0.35f)
        {
            int moved = 0;
            foreach (var kv in before)
            {
                Renderer r = kv.Key;
                if (r == null || !r.enabled) { moved++; continue; }
                if (Vector3.Distance(car.transform.InverseTransformPoint(r.bounds.center), kv.Value) > limit) moved++;
            }
            return moved;
        }

        int m_scaleFrame;
        float m_scaleNextFrame;

        void ScaleFrame(Camera cam, Vector3 eye, Vector3 look)
        {
            if (cam == null || Time.time < m_scaleNextFrame || m_scaleFrame > 600) return;
            m_scaleNextFrame = Time.time + 1f / 15f;
            string dir = Path.Combine(ShotFolder, "video", "crashscale");
            m_scaleFrame = WriteCrashFrame(dir, m_scaleFrame, cam, eye, look);
        }

        IEnumerator CrashScaleChecks(Game game, PlayerController player)
        {
            game.Me.ClearWanted();
            game.Heat.DismissAll();
            var errors = new List<string>();
            Application.LogCallback onLog = (msg, stack, type) =>
            {
                if (type != LogType.Log && type != LogType.Warning && (msg.Contains("ParticleSystem") || msg.Contains("duration")))
                    errors.Add(msg.Length > 120 ? msg.Substring(0, 120) : msg);
            };
            Application.logMessageReceived += onLog;
            string frames = Path.Combine(ShotFolder, "video", "crashscale");
            try { Directory.CreateDirectory(frames); foreach (string f in Directory.GetFiles(frames, "frame_*.jpg")) File.Delete(f); } catch (System.Exception) { }
            m_scaleFrame = 0;

            Vector3 origin = new Vector3(-1500f, 240f, 7800f);
            var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.name = "Smoke Crash Floor";
            ground.transform.position = origin + new Vector3(0f, -0.5f, 0f);
            ground.transform.localScale = new Vector3(400f, 1f, 400f);
            ground.GetComponent<Renderer>().sharedMaterial = Prims.Mat(new Color(0.3f, 0.3f, 0.32f));
            Physics.SyncTransforms();
            player.Teleport(origin + new Vector3(0f, 0.2f, -30f), Quaternion.identity);
            Camera cam = Camera.main;
            yield return new WaitForSeconds(0.3f);

            // ---- slow and fast bumps ----
            var cases = new (VehicleClass atk, float kmh, bool headOn, string label)[]
            {
                (VehicleClass.Tractor, 10f, false, "tractor 10 km/h"),
                (VehicleClass.Tractor, 25f, false, "tractor 25 km/h"),
                (VehicleClass.Tractor, 40f, false, "tractor flat out 40 km/h"),
                (VehicleClass.Sedan, 10f, false, "car 10 km/h"),
                (VehicleClass.Sedan, 25f, false, "car 25 km/h"),
                (VehicleClass.Sedan, 90f, true, "car 90 km/h head-on"),
            };
            var slowFails = new List<string>();
            string heavy = "not run";
            bool heavyOk = false;
            float lane = -150f;
            foreach (var c in cases)
            {
                Vector3 at = origin + new Vector3(lane, 0.4f, 0f);
                lane += 30f;
                Quaternion north = Quaternion.identity, south = Quaternion.Euler(0f, 180f, 0f);
                Car atk = Car.Spawn(c.atk, at, north, 0);
                Car tgt = Car.Spawn(VehicleClass.Sedan, at + Vector3.forward * 14f, c.headOn ? south : north, 1);
                atk.Locked = tgt.Locked = false;
                yield return new WaitForSeconds(0.5f);
                var atkParts = PartSnapshot(atk);
                var tgtParts = PartSnapshot(tgt);
                float atkHp = atk.health, tgtHp = tgt.health;
                float v = c.kmh / 3.6f;
                float va = c.headOn ? v * 0.5f : v, vt = c.headOn ? v * 0.5f : 0f;
                PlaceCar(atk, atk.transform.position, north, Vector3.forward * va);
                PlaceCar(tgt, tgt.transform.position, c.headOn ? south : north, Vector3.back * vt);
                bool touched = false;
                Vector3 eye = at + new Vector3(-9f, 3.5f, 2f), look = at + Vector3.forward * 9f;
                for (float t = 0f; t < 3f; t += Time.deltaTime)
                {
                    touched |= atk.LastCrashSeverity > 0f || tgt.LastCrashSeverity > 0f
                        || Vector3.Distance(atk.transform.position, tgt.transform.position) < (atk.Size.z + tgt.Size.z) * 0.5f + 0.2f;
                    if (!touched)
                    {
                        // hold the speed until the hit, like a driver on the throttle
                        atk.Body.linearVelocity = Vector3.forward * va;
                        if (c.headOn) tgt.Body.linearVelocity = Vector3.back * vt;
                    }
                    if (c.atk == VehicleClass.Tractor && c.kmh >= 25f || c.headOn) ScaleFrame(cam, eye, look);
                    yield return null;
                }
                int movedA = PartsMoved(atk, atkParts), movedT = PartsMoved(tgt, tgtParts);
                string info = $"{c.label}: touched={touched} parts atk={movedA} tgt={movedT} exploded={atk.Exploded || tgt.Exploded} wrecked={atk.Wrecked || tgt.Wrecked} "
                    + $"hp atk {atkHp:F0}->{atk.health:F0} tgt {tgtHp:F0}->{tgt.health:F0} sev={tgt.LastCrashSeverity:F1}";
                if (!c.headOn)
                {
                    if (!touched || movedA > 1 || movedT > 1 || atk.Exploded || tgt.Exploded || atk.Wrecked || tgt.Wrecked)
                        slowFails.Add(info);
                }
                else
                {
                    float lostA = 1f - atk.health / atk.maxHealth, lostT = 1f - tgt.health / tgt.maxHealth;
                    bool dented = (atk.Deform != null && atk.Deform.Dent > 0f) && (tgt.Deform != null && tgt.Deform.Dent > 0f);
                    heavyOk = touched && lostA >= 0.12f && lostT >= 0.12f && dented && (atk.LightsBroken || tgt.LightsBroken)
                        && !CarsInterpenetrate(atk, tgt, 0.35f);
                    heavy = info + $" lost {lostA:P0}/{lostT:P0} dented={dented} lights={atk.LightsBroken || tgt.LightsBroken}";
                }
                Debug.Log("SMOKE INFO: crash scale " + info);
                Tidy(atk);
                Tidy(tgt);
                yield return null;
            }
            Check("DMG-03 DMG-07 tractor and car bumps at 10, 25 and 40 km/h: at most 1 part knocked off, no explosion, no wreck",
                slowFails.Count == 0, string.Join(" | ", slowFails));
            Check("DMG-03 a 90 km/h head-on does heavy damage to both cars (health, dents, lights) without ghosting", heavyOk, heavy);

            // ---- running people over: 5 walkers at 60 km/h ----
            {
                Vector3 at = origin + new Vector3(60f, 0.4f, -120f);
                Car car = Car.Spawn(VehicleClass.Sedan, at, Quaternion.identity, 2);
                car.Locked = false;
                yield return new WaitForSeconds(0.5f);
                player.Teleport(car.ExitPosition, Quaternion.identity);
                yield return null;
                player.EnterCar(car);
                yield return new WaitForSeconds(0.3f);
                var peds = new List<Pedestrian>();
                Pedestrians people = game.People;
                // the private floor is far from the city, where nobody walks: borrow five bodies from the pool
                if (people != null)
                    for (int i = 0; i < 5; i++)
                    {
                        Pedestrian p = people.Borrow();
                        if (p != null) peds.Add(p);
                    }
                for (int i = 0; i < peds.Count; i++)
                {
                    Vector3 pos = at + new Vector3(0f, -0.4f, 30f + i * 9f);
                    peds[i].transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, 90f, 0f));
                    Rigidbody rb = peds[i].GetComponent<Rigidbody>();
                    if (rb != null) rb.position = pos;
                }
                Physics.SyncTransforms();
                var parts = PartSnapshot(car);
                float hp0 = car.health;
                int hit0 = car.PeopleHit;
                float v = 60f / 3.6f, minSpeed = v;
                for (float t = 0f; t < 5.5f; t += Time.deltaTime)
                {
                    if (car.Body != null && !car.Wrecked)
                    {
                        // hold 60 km/h straight ahead, as a driver flooring it through a crowd would
                        Vector3 vel = car.Body.linearVelocity;
                        Vector3 flat = new Vector3(0f, vel.y, v);
                        car.Body.linearVelocity = flat;
                        car.Body.angularVelocity = new Vector3(car.Body.angularVelocity.x, 0f, car.Body.angularVelocity.z);
                        minSpeed = Mathf.Min(minSpeed, vel.z);
                    }
                    ScaleFrame(cam, car.transform.position + new Vector3(-7f, 3.2f, -6f), car.transform.position + Vector3.forward * 6f);
                    yield return null;
                }
                int down = 0;
                foreach (Pedestrian p in peds) if (p != null && (p.Dead || p.Down)) down++;
                int moved = PartsMoved(car, parts);
                float frac = car.health / car.maxHealth;
                Check("DMG-09 running over 5 people at 60 km/h: car health over 90%, no explosion, no part knocked off",
                    peds.Count == 5 && (car.PeopleHit - hit0 >= 4 || down >= 4) && frac > 0.9f && !car.Exploded && !car.Wrecked && moved == 0,
                    $"peds={peds.Count} hit={car.PeopleHit - hit0} down={down} hp {hp0:F0}->{car.health:F0} ({frac:P0}) exploded={car.Exploded} parts={moved}");
                if (player.CurrentCar != null) player.ExitCar();
                yield return new WaitForSeconds(0.4f);
                foreach (Pedestrian p in peds) if (p != null) people.Return(p);
                Tidy(car);
            }

            Application.logMessageReceived -= onLog;
            Check("crashes log no particle system errors (sparks, smoke)", errors.Count == 0, string.Join(" | ", errors));
            Debug.Log("SMOKE INFO: crash scale clip frames=" + m_scaleFrame);
            Destroy(ground);
            player.Teleport(game.City.PlayerSpawn, Quaternion.identity);
            yield return new WaitForSeconds(0.3f);
        }
    }
}
