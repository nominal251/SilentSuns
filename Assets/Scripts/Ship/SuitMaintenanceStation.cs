using SilentSuns.Menu;
using UnityEngine;

// Root pivot is on the back plate. The open side faces local -Z.
// The pad checks the centre of the pilot, so an arm brushing the arch cannot engage it.
[DisallowMultipleComponent]
public sealed class SuitMaintenanceStation : MonoBehaviour
{
    [Min(1f)] public float cycleSeconds = 6f;
    public Transform left, right, medical, polymer;
    public Renderer amber, green;
    public Renderer[] rails;
    public AudioClip press, inject, seal, done;

    private SuitMaintenanceReadout crt;
    private AudioSource speaker;
    private PlayerHealth suit;
    private PlayerMovement pilot;
    private Rigidbody body;
    private RigidbodyConstraints previous;
    private Vector3 leftRest, rightRest, medicalRest, polymerRest;
    private float progress, completedUntil;
    private bool latched, usedMedical, usedSeal;
    private MaterialPropertyBlock lights;
    private static readonly Color Ready = new(.09f,1,.51f), Working = new(1,.43f,.05f);
    public bool Servicing => latched;

    private void Start()
    {
        gameObject.AddComponent<CabinClock>();
        lights = new MaterialPropertyBlock();
        speaker = ShipPanelAudio.CreateEmitter(this);
        crt = gameObject.AddComponent<SuitMaintenanceReadout>();
        crt.Initialize();
        leftRest = left.localPosition;
        rightRest = right.localPosition;
        medicalRest = medical.localPosition;
        polymerRest = polymer.localPosition;
    }

    private void FindPilot()
    {
        if (pilot && pilot.isActiveAndEnabled && suit && body) return;
        var view = Camera.main;
        if (!view) return;
        pilot = view.GetComponentInParent<PlayerMovement>();
        if (!pilot) return;
        suit = pilot.GetComponent<PlayerHealth>();
        body = pilot.GetComponent<Rigidbody>();
    }

    private bool InsidePad()
    {
        Vector3 p = transform.InverseTransformPoint(body.position);
        return Mathf.Abs(p.x) <= .34f && Mathf.Abs(p.y) <= .55f && p.z >= -1.32f && p.z < -.715f;
    }

    private void Begin()
    {
        previous = body.constraints;
        if (!body.isKinematic) body.linearVelocity = Vector3.zero;
        body.constraints = previous | RigidbodyConstraints.FreezePosition;
        pilot.InServiceBay = latched = true;
        progress = 0;
        usedMedical = suit.health < 100;
        usedSeal = suit.LensDamage > 0;
        speaker.PlayOneShot(press);
        EquipmentCaption.Play("Service arms engage");
        speaker.PlayOneShot(usedMedical ? inject : seal, .65f);
    }

    private void Release()
    {
        if (!latched) return;
        if (body) body.constraints = previous;
        if (pilot) pilot.InServiceBay = false;
        latched = false;
        progress = 0;
    }

    private void OnDisable() => Release();

    private void Update()
    {
        if (!latched) FindPilot();
        if (!pilot || !body || !suit || suit.health <= 0 || SceneSwap.IsBusy)
        {
            Release();
            return;
        }
        bool power = !DerelictShipEvent.PowerInterrupted;
        bool paused = TerminalPause.BlocksGameplayInput || Time.timeScale == 0;
        if (!latched && power && !paused && suit.NeedsMaintenance && !pilot.InServiceBay &&
            !pilot.movementLocked && !TerminalToolInput.BlocksInput && InsidePad())
            Begin();

        if (latched && power && !paused)
        {
            float before = progress;
            progress = Mathf.MoveTowards(before, 1, Time.deltaTime / Mathf.Max(1,cycleSeconds));
            if (before < .5f && progress >= .5f && usedSeal && usedMedical)
                speaker.PlayOneShot(seal,.63f);
            // Apply the fraction of the remaining work. Even fresh damage is serviced
            // before the restraint opens. Looking around remains available throughout.
            suit.ServiceSuit((progress-before)/(1-before));
            if (!suit.NeedsMaintenance)
            {
                completedUntil = Time.time + 2.6f;
                Release();
                speaker.PlayOneShot(done,.58f);
                EquipmentCaption.Play("Chime - service complete");
            }
        }

        bool needed = suit.NeedsMaintenance;
        string message = latched ? (usedSeal && (!usedMedical || progress >= .5f) ? "Sealing visor" : "Treating injuries")
            : needed ? "Step inside" : Time.time < completedUntil ? "Service complete" : "Suit ready";
        crt.Display(suit.health,suit.LensDamage,needed ? progress : 1,message);
        float sweep = Mathf.SmoothStep(0,1,1-Mathf.Abs(2*progress-1));
        Slide(left,leftRest,sweep*1.55f);
        Slide(right,rightRest,sweep*1.55f);
        Slide(medical,medicalRest,usedMedical ? sweep*.036f : 0);
        Slide(polymer,polymerRest,usedSeal ? sweep*.036f : 0);
        Color active = needed ? Working : Ready;
        Tint(amber,Working,power && needed ? 1f : .04f);
        Tint(green,Ready,power && !needed ? 1f : .04f);
        foreach (var rail in rails) Tint(rail,active,power ? (latched ? 1f : .74f) : .02f);
    }

    private void Slide(Transform part, Vector3 rest, float distance)
    {
        part.localPosition = rest + part.parent.InverseTransformVector(transform.TransformVector(Vector3.down * distance));
    }

    private void Tint(Renderer part, Color color, float strength)
    {
        lights.SetColor("_BaseColor",color*strength);
        part.SetPropertyBlock(lights);
    }
}
