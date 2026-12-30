using UnityEngine;

// The trigger follows the solid capsule with a small allowance for physics contact offsets.
[RequireComponent(typeof(WeepingEnemy))]
public sealed class AuditorDamageZone : MonoBehaviour
{
    [SerializeField, Min(0)] private float initialDamagePerSecond = 4f;
    [SerializeField, Min(0)] private float peakDamagePerSecond = 20f;
    [SerializeField, Min(.01f)] private float rampSeconds = 5f;
    private const float TickSeconds = .25f;

    private WeepingEnemy auditor;
    private Collider suit;
    private PlayerHealth health;
    private double began, nextTick;

    private void Awake() => auditor = GetComponent<WeepingEnemy>();

    private void OnTriggerEnter(Collider other) => CheckContact(other);
    private void OnTriggerStay(Collider other) => CheckContact(other);

    private void CheckContact(Collider other)
    {
        if (!isActiveAndEnabled || !auditor.isActiveAndEnabled || other.isTrigger ||
            other is not CapsuleCollider) return;

        if (other != suit)
        {
            var target = other.GetComponentInParent<PlayerHealth>();
            if (!target) return;
            suit = other;
            health = target;
            began = nextTick = Time.fixedTimeAsDouble;
        }

        if (!health || health.health <= 0 || Lander.Shelters(health.transform.position) ||
            auditor.BellProtects(health.transform.position) || SilentSuns.Menu.TerminalPause.BlocksGameplayInput)
        {
            ClearContact();
            return;
        }

        if (Time.fixedTimeAsDouble < nextTick) return;
        float elapsed = (float)(nextTick - began);
        float rate = Mathf.Lerp(initialDamagePerSecond, peakDamagePerSecond, elapsed / rampSeconds);
        nextTick += TickSeconds;
        ((IDamageable)health).TakeDamage(Mathf.Min(health.health, rate * TickSeconds), "Auditor contact");
    }

    private void OnTriggerExit(Collider other)
    {
        if (other == suit) ClearContact();
    }

    private void OnDisable() => ClearContact();

    private void ClearContact()
    {
        suit = null;
        health = null;
    }
}
