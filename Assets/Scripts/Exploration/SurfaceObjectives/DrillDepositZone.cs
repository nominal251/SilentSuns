using UnityEngine;

public class DrillDepositZone : MonoBehaviour
{
    private void OnTriggerEnter(Collider other)
    {
        ExcavationDrillObjective drill =
            other.GetComponentInParent<ExcavationDrillObjective>();

        if (drill != null)
        {
            drill.SetInsideDepositZone(true);
            Debug.Log("Drill entered deposit zone");
        }
    }

    private void OnTriggerExit(Collider other)
    {
        ExcavationDrillObjective drill =
            other.GetComponentInParent<ExcavationDrillObjective>();

        if (drill != null)
        {
            drill.SetInsideDepositZone(false);
            Debug.Log("Drill exited deposit zone");
        }
    }
}