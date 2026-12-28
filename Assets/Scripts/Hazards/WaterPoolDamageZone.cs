using UnityEngine;

public class WaterPoolDamageZone : MonoBehaviour
{
    [SerializeField, Min(0)] private float numDamageOverTime = 2f;

    private Collider pool;

    private void Awake() => pool = GetComponent<Collider>();

    private void OnTriggerStay(Collider other)
    {
        if (numDamageOverTime <= 0 || other.isTrigger || other is not CapsuleCollider) return;
        var suit = other.GetComponentInParent<PlayerHealth>();
        if (!suit || suit.health <= 0 || Lander.Shelters(suit.transform.position)) return;
        if (!suit.TryGetComponent<AcidExposure>(out var exposure))
            exposure = suit.gameObject.AddComponent<AcidExposure>();
        exposure.Contact(numDamageOverTime, pool.bounds.max.y);
    }
}
