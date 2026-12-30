using UnityEngine;
using UnityEngine.Audio;

[DisallowMultipleComponent]
public sealed class SuitFall : MonoBehaviour
{
    // The suit's sideways damping is useful for steering, but makes falls stall at walking speed.
    private const float DownwardGravity = 1.35f;
    private const float SafeImpactSpeed = 9f;
    private Rigidbody body;
    private PlayerHealth health;
    private PlayerMovement movement;
    private PlayerMovementOnPlanet planetMovement;
    private AudioSource voice;
    private float descent;

    private void Awake()
    {
        body = GetComponent<Rigidbody>();
        health = GetComponent<PlayerHealth>();
        movement = GetComponent<PlayerMovement>();
        planetMovement = GetComponent<PlayerMovementOnPlanet>();
        voice = gameObject.AddComponent<AudioSource>();
        voice.playOnAwake = false;
        voice.clip = Resources.Load<AudioClip>("SuitImpactGrunt");
        var mixer = Resources.Load<AudioMixer>("SilentSunsAudio");
        if (mixer && mixer.FindMatchingGroups("FX") is { Length: > 0 } groups)
            voice.outputAudioMixerGroup = groups[0];
    }

    private bool CanFall => body && body.useGravity && !body.isKinematic &&
        (movement ? movement.isActiveAndEnabled && movement.IsOnFoot && !movement.movementLocked :
            planetMovement && planetMovement.isActiveAndEnabled);

    private void FixedUpdate()
    {
        descent = CanFall ? Mathf.Max(0, -body.linearVelocity.y) : 0;
        if (descent < .2f) return;
        float retained = Mathf.Max(.1f, 1f - body.linearDamping * Time.fixedDeltaTime);
        float downward = descent * body.linearDamping / retained + Mathf.Abs(Physics.gravity.y) * (DownwardGravity / retained - 1f);
        body.AddForce(Vector3.down * downward, ForceMode.Acceleration);
    }

    private void OnCollisionEnter(Collision collision) => Land(collision);
    private void OnCollisionStay(Collision collision) => Land(collision);

    private void Land(Collision collision)
    {
        if (!CanFall || descent < SafeImpactSpeed || !health || health.health <= 0) return;
        for (int i = 0; i < collision.contactCount; i++)
        {
            var contact = collision.GetContact(i);
            if (contact.normal.y < .55f || contact.separation > .025f) continue;
            float speed = Mathf.Min(descent, Mathf.Abs(Vector3.Dot(collision.relativeVelocity, contact.normal)));
            if (speed <= SafeImpactSpeed) continue;
            float damage = Mathf.Min(65f, (speed - SafeImpactSpeed) * 4f);
            descent = 0;
            ((IDamageable)health).TakeDamage(Mathf.Min(health.health, damage), "Fall impact");
            if (voice.clip)
            {
                voice.volume = Mathf.Lerp(.40f, .68f, damage / 65f);
                voice.Play();
            }
            return;
        }
    }
}
