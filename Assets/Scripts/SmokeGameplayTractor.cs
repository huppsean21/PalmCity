using System.Collections;
using System.Text;
using UnityEngine;

namespace PalmCity
{
    public partial class SmokeTest
    {
        static Vector3 GpTrGround(float x, float z, float lift)
        {
            float y = 0f;
            if (Physics.Raycast(new Vector3(x, 80f, z), Vector3.down, out RaycastHit hit, 200f, ~0, QueryTriggerInteraction.Ignore)) y = hit.point.y;
            return new Vector3(x, y + lift, z);
        }

        static string GpTrColliders(GameObject go)
        {
            var sb = new StringBuilder();
            Collider[] cs = go.GetComponentsInChildren<Collider>(true);
            int solid = 0, trig = 0, disabled = 0;
            foreach (Collider c in cs) { if (!c.enabled) disabled++; else if (c.isTrigger) trig++; else solid++; }
            sb.Append($"layer {LayerMask.LayerToName(go.layer)}, colliders solid {solid} trigger {trig} disabled {disabled}");
            Rigidbody rb = go.GetComponent<Rigidbody>();
            if (rb != null) sb.Append($", rb mass {rb.mass:F0} kinematic {rb.isKinematic} sleeping {rb.IsSleeping()} constraints {rb.constraints}");
            return sb.ToString();
        }

        /// <summary>One bump: driver car at the throttle into a parked sedan 16 m ahead. Returns how the victim moved.</summary>
        IEnumerator GpTrBump(Game game, PlayerController player, VehicleClass cls, string label, float throttle, float secs, System.Action<float, int, float, float> done)
        {
            Vector3 a = GpTrGround(-220f, -40.5f, 0.3f), b = GpTrGround(-204f, -40.5f, 0.3f);
            Quaternion face = Quaternion.LookRotation(Vector3.right);
            player.Teleport(a + new Vector3(-4f, 0f, 8f), Quaternion.identity);
            Car driver = Car.Spawn(cls, a, face, 1);
            Car victim = Car.Spawn(VehicleClass.Sedan, b, face, 3);
            yield return new WaitForSeconds(1.5f);
            Debug.Log($"SMOKE INFO: GP-TRK {label} driver: {GpTrColliders(driver.gameObject)}");
            Debug.Log($"SMOKE INFO: GP-TRK {label} victim: {GpTrColliders(victim.gameObject)}");
            Debug.Log($"SMOKE INFO: GP-TRK {label} layers collide: {!Physics.GetIgnoreLayerCollision(driver.gameObject.layer, victim.gameObject.layer)}");
            Vector3 v0 = victim.transform.position;
            int i0 = victim.Deform != null ? victim.Deform.Impacts : 0;
            player.Teleport(driver.transform.position + Vector3.up, face);
            player.EnterCar(driver);
            yield return new WaitForSeconds(0.5f);
            GameInput.overrideEnabled = true;
            float peak = 0f, minGap = 999f, t = 0f;
            float h0 = victim.health;
            while (t < secs)
            {
                GameInput.overrideMove = new Vector2(0f, throttle);
                yield return new WaitForSeconds(0.5f); t += 0.5f;
                peak = Mathf.Max(peak, driver.Speed * 3.6f);
                float gap = victim.transform.position.x - driver.transform.position.x;
                minGap = Mathf.Min(minGap, gap);
                Debug.Log($"SMOKE INFO: GP-TRK {label} t={t:F1} driver x {driver.transform.position.x:F1} {driver.Speed * 3.6f:F1} km/h, victim x {victim.transform.position.x:F2} z {victim.transform.position.z:F2} impacts {(victim.Deform != null ? victim.Deform.Impacts : 0)} hp {victim.health:F0}, gap {gap:F1}");
            }
            GameInput.overrideMove = Vector2.zero;
            float moved = Vector3.Distance(victim.transform.position, v0);
            int impacts = (victim.Deform != null ? victim.Deform.Impacts : 0) - i0 + (driver.Deform != null ? driver.Deform.Impacts : 0);
            done(moved, impacts, peak, h0 - victim.health);
            if (player.CurrentCar != null) player.ExitCar();
            yield return new WaitForSeconds(0.3f);
            if (driver != null) Destroy(driver.gameObject);
            if (victim != null) Destroy(victim.gameObject);
            yield return new WaitForSeconds(0.3f);
        }

        /// <summary>GP-TRK: B11, the tractor drove straight through a parked car in the recording. A sedan control and the tractor
        /// run the same bump; each must move the parked car or register an impact. Logs colliders, layers and a 0.5 s trace.</summary>
        IEnumerator GpTractorChecks(Game game, PlayerController player)
        {
            Pedestrians people = game.People; Traffic roads = game.Roads;
            // far field, far from the crowd and traffic
            GameInput.overrideEnabled = true;
            float movedC = 0f, movedT = 0f, peakC = 0f, peakT = 0f, dmgC = 0f, dmgT = 0f; int impC = 0, impT = 0;
            yield return StartCoroutine(GpTrBump(game, player, VehicleClass.Sedan, "control-sedan", 0.45f, 8f, (m, i, p, d) => { movedC = m; impC = i; peakC = p; dmgC = d; }));
            yield return StartCoroutine(GpTrBump(game, player, VehicleClass.Tractor, "tractor", 0.45f, 14f, (m, i, p, d) => { movedT = m; impT = i; peakT = p; dmgT = d; }));
            Debug.Log($"SMOKE INFO: GP-TRK summary: control moved {movedC:F2} m impacts {impC} peak {peakC:F0} km/h dmg {dmgC:F0}; tractor moved {movedT:F2} m impacts {impT} peak {peakT:F0} km/h dmg {dmgT:F0}");
            Check("GP-TRK-0 a sedan at the throttle bumps a parked sedan (control: the fixture works)", movedC >= 0.3f || impC > 0, $"(moved {movedC:F2} m, impacts {impC}, peak {peakC:F0} km/h)");
            Check("GP-TRK-1 a tractor at the throttle bumps a parked sedan: it moves or takes an impact", movedT >= 0.3f || impT > 0, $"(moved {movedT:F2} m, impacts {impT}, peak {peakT:F0} km/h)");
            GameInput.overrideEnabled = false;
        }
    }
}
