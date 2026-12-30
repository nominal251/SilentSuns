using UnityEngine;

// Keep the trigger on the root. Only the supporting collider disappears, so
// survivors can leave the trigger when an authored acid pool takes over.
public class FragileGround : MonoBehaviour
{
    public enum Collapse { FallIntoHazard, Kill }
    [SerializeField] private Collapse consequence = Collapse.FallIntoHazard;
    [SerializeField] private bool onStep;
    [SerializeField, Min(.1f)] private float timeToBreak = 5f;
    [SerializeField, Min(.1f)] private float warningSeconds = 1.25f;
    [SerializeField] private Collider support;
    [SerializeField] private GameObject intact, cracked, broken;
    [SerializeField] private AudioSource creak;
    [SerializeField] private ParticleSystem fragments;
    [HideInInspector] public float timer;
    public bool Collapsed { get; private set; }
    protected virtual string Cause => "Unstable crust";
    protected virtual bool Lethal => consequence == Collapse.Kill;

    private bool warning;
    private Collider occupant;
    private IDamageable victim;

    protected void Start() => Show(intact);

    private void Show(GameObject state)
    {
        if (intact && (state || !Collapsed)) intact.SetActive(!state || intact == state);
        if (cracked) cracked.SetActive(cracked == state);
        if (broken) broken.SetActive(broken == state);
        if (Collapsed && intact) intact.SetActive(false);
    }

    public void OnTriggerEnter(Collider other)
    {
        if (Collapsed || !other.CompareTag("PlayerBody")) return;
        var suit = other.GetComponentInParent<PlayerHealth>();
        if (!suit) return;
        occupant = other;
        victim = suit;
    }

    public void OnTriggerExit(Collider other)
    {
        if (occupant != other) return;
        occupant = null;
        victim = null;
    }

    protected void Update() => Logic();

    public void Logic()
    {
        if (Collapsed || Time.deltaTime <= 0) return;
        if (!warning)
        {
            if (!occupant)
            {
                timer = Mathf.Max(0, timer - Time.deltaTime / 3);
                return;
            }
            timer += Time.deltaTime;
            if (!onStep && timer < Mathf.Max(0, timeToBreak - warningSeconds)) return;
            warning = true;
            timer = 0;
            Show(cracked);
            if (creak) creak.Play();
            return;
        }

        timer += Time.deltaTime;
        if (timer < warningSeconds) return;
        Collapsed = true;
        var hit = occupant ? victim : null;
        if (support && !support.isTrigger) support.enabled = false;
        Show(broken);
        if (fragments) fragments.Play();
        if (Lethal) hit?.Kill(Cause);
    }
}
