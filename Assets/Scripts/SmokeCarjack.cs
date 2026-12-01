using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// Doors, getting in and out, and carjacking: every car model's front doors swing on real hinges and close
    /// again; the player gets in by either door and out again (and bails out at speed); a driver is dragged
    /// out of their car; locked cars stay shut; a witnessing cop adds a star; people and police use doors too.
    /// </summary>
    public partial class SmokeTest
    {
        static bool ShouldHaveDoors(VehicleSpec spec) =>
            !spec.riderVisible && spec.cls != VehicleClass.Tractor && spec.cls != VehicleClass.Combine && spec.cls != VehicleClass.Forklift;

        IEnumerator DoorChecks(Game game, PlayerController player)
        {
            Vector3 origin = new Vector3(600f, 160f, 6000f);
            var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.name = "Smoke Door Ground";
            ground.transform.position = origin + new Vector3(0f, -0.5f, 0f);
            ground.transform.localScale = new Vector3(300f, 1f, 300f);
            ground.GetComponent<Renderer>().enabled = false;

            var missing = new List<string>();
            var stuck = new List<string>();
            int models = 0;
            float x = -120f;
            foreach (VehicleSpec spec in Vehicles.All)
            {
                if (!ShouldHaveDoors(spec))
                    continue;
                foreach (string model in spec.models)
                {
                    models++;
                    Car car = Car.Spawn(spec, origin + new Vector3(x, 0f, 0f), Quaternion.identity, 0, model);
                    x += 9f;
                    yield return null;
                    for (int side = 0; side < 2; side++)
                    {
                        if (!car.HasDoorOn(side)) { missing.Add($"{model}/{(side == 0 ? "L" : "R")}"); continue; }
                    }
                    if (!car.HasDoorOn(0) || !car.HasDoorOn(1)) { Destroy(car.gameObject); continue; }
                    float shutL = Mathf.Abs(car.transform.InverseTransformPoint(car.DoorPanelCentre(0)).x);
                    float shutR = Mathf.Abs(car.transform.InverseTransformPoint(car.DoorPanelCentre(1)).x);
                    car.SetDoor(0, true); car.SetDoor(1, true);
                    yield return new WaitForSeconds(0.45f);
                    float openL = Mathf.Abs(car.transform.InverseTransformPoint(car.DoorPanelCentre(0)).x);
                    float openR = Mathf.Abs(car.transform.InverseTransformPoint(car.DoorPanelCentre(1)).x);
                    bool opened = car.DoorAngleOf(0) > Car.DoorOpenAngle - 1f && car.DoorAngleOf(1) > Car.DoorOpenAngle - 1f
                        && openL > shutL + 0.2f && openR > shutR + 0.2f;
                    car.SetDoor(0, false); car.SetDoor(1, false);
                    yield return new WaitForSeconds(0.45f);
                    float backL = Mathf.Abs(car.transform.InverseTransformPoint(car.DoorPanelCentre(0)).x);
                    float backR = Mathf.Abs(car.transform.InverseTransformPoint(car.DoorPanelCentre(1)).x);
                    bool closed = car.DoorAngleOf(0) < 1f && car.DoorAngleOf(1) < 1f && Mathf.Abs(backL - shutL) < 0.03f && Mathf.Abs(backR - shutR) < 0.03f;
                    if (!opened || !closed)
                        stuck.Add($"{model}(open {car.DoorAngleOf(0):F0}/{car.DoorAngleOf(1):F0}deg, panel out {openL - shutL:F2}/{openR - shutR:F2}m, back {backL - shutL:F2}/{backR - shutR:F2}m)");
                    car.gameObject.SetActive(false);
                    Destroy(car.gameObject);
                }
            }
            Check("every car model has both front doors on hinges", missing.Count == 0, $"models={models} missing: {string.Join(" ", missing)}");
            Check("doors swing open (about 64 degrees, panel swings out) and close flush again", stuck.Count == 0, string.Join(" | ", stuck));
            Destroy(ground);
            yield return null;
        }
    }
}
