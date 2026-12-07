using UnityEngine;

public class AuditorDamageZone : MonoBehaviour
{
    public bool isDamage = false;
    public void OnTriggerEnter(Collider other)
    {
        Debug.Log("Collider: " + other.name);
        Debug.Log("Rigidbody: " + other.attachedRigidbody);
        Debug.Log("Parent: " + other.transform.parent.name);
        if (other.tag == "PlayerBody")
        {
            isDamage = true;
        }
    }
    public void OnTriggerExit(Collider other)
    {
        if (other.tag == "PlayerBody")
        {
            isDamage = false;
        }
    }
}
