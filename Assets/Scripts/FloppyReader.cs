using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using SilentSuns.Menu;

public class FloppyReader : MonoBehaviour
{
    [SerializeField] private MasterComputerStation station;
    [Tooltip("Empty child at the slot mouth. Its blue (forward) axis must point INTO the computer.")]
    [SerializeField] private Transform slotPoint;
    [Header("Disk guide (metres from slot)")]
    [SerializeField, Min(.01f)] private float guideReach = .24f;
    [SerializeField] private Vector2 guideHalfSize = new Vector2(.19f,.115f);

    [SerializeField] private float alignTime = 0.25f;
    [SerializeField] [Tooltip("Total time for the drive to seat and read one disk.")]
    private float slideTime = 1.1f;
    [SerializeField] private float slideDistance = 0.22f;
    [Tooltip("Extra rotation applied on top of the slot point's rotation when the disk is inserted.")]
    [SerializeField] private Vector3 diskRotationOffset = new Vector3(0f, -90f, -90f);
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip insertClip;

    private readonly Dictionary<FloppyData, MasterComputerRecord> records = new Dictionary<FloppyData, MasterComputerRecord>();
    private PhysicsInteractor interactor;
    private FloppyDisk readingDisk;
    private Material lensMaterial;
    private Material originalLensMaterial;
    private MeshRenderer lens;
    private MasterComputerRecord readingLog;
    private float logOpenedAt;

    private void Start()
    {
        interactor = FindFirstObjectByType<PhysicsInteractor>();
        if (station == null) return;
        if (slotPoint && TryGetComponent<BoxCollider>(out var slot) && slot.isTrigger)
        {
            // A released disk can settle against the face even if the drive is busy.
            slot.size = new Vector3(guideHalfSize.x * 2, guideHalfSize.y * 2, guideReach);
            slot.center = Vector3.back * (guideReach * .5f);
            var stop = new GameObject("Slot backing");
            stop.layer = gameObject.layer;
            stop.transform.SetParent(slotPoint,false);
            var plate = stop.AddComponent<BoxCollider>();
            plate.size = new Vector3(.51f,.33f,.105f);
            plate.center = Vector3.forward * .062f;
        }
        // The console FBX has a separate lens next to the printed IN USE legend.
        Transform console = station.transform.parent != null ? station.transform.parent : station.transform;
        foreach (var surface in console.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (surface.name != "InUseLight") continue;
            lens = surface;
            break;
        }
    }

    private void LateUpdate()
    {
        // The feed motor owns the lamp until the disk is seated.
        if (readingDisk || !lens) return;
        var ui = station ? station.UI : null;
        var log = ui ? ui.OpenLog : null;
        if (!log || !log.FromFloppy)
        {
            if (readingLog != null) SetLens(false);
            readingLog = null;
            return;
        }
        if (log != readingLog)
        {
            readingLog = log;
            logOpenedAt = Time.time;
        }
        SetLens(GamePreferences.SteadyLights || Mathf.Repeat(Time.time - logOpenedAt, .72f) < .32f);
    }

    private void SetLens(bool lit)
    {
        if (lens == null) return;
        if (!lit)
        {
            if (lensMaterial != null && lens.sharedMaterial == lensMaterial)
                lens.sharedMaterial = originalLensMaterial;
            return;
        }
        // The wake sequence restores the console's material slots. Take the live
        // slot when the drive actually starts, and return it between pulses.
        if (!lens.sharedMaterial || lens.sharedMaterial == lensMaterial) return;
        originalLensMaterial = lens.sharedMaterial;
        if (lensMaterial == null)
        {
            lensMaterial = new Material(originalLensMaterial);
            lensMaterial.EnableKeyword("_EMISSION");
            lensMaterial.color = new Color(1f, .055f, .023f);
            lensMaterial.SetColor("_EmissionColor", new Color(1.45f, .018f, .006f));
        }
        lens.sharedMaterial = lensMaterial;
    }

    private void FixedUpdate()
    {
        if (!interactor || !slotPoint || !interactor.HeldObject || readingDisk) return;
        var carry = interactor.HeldObject;
        if (!carry.IsCarried || !carry.TryGetComponent<FloppyDisk>(out var disk)) return;
        var body = carry.GetComponent<Rigidbody>();
        // Sweep to the next physics position so a thin disk can't skip the slot.
        var from = slotPoint.InverseTransformPoint(body.position);
        var step = slotPoint.InverseTransformVector(body.linearVelocity * Time.fixedDeltaTime);
        var guide = new Bounds(Vector3.back * (guideReach * .5f),
            new Vector3(guideHalfSize.x * 2, guideHalfSize.y * 2, guideReach));
        if (from.z > 0 || (!guide.Contains(from) && (step.sqrMagnitude < 1e-9f ||
            !guide.IntersectRay(new Ray(from,step),out float hit) || hit > step.magnitude))) return;
        Accept(disk, carry);
    }

    private void OnTriggerStay(Collider other)
    {
        if (readingDisk != null || !isActiveAndEnabled) return;
        var disk = other.GetComponentInParent<FloppyDisk>();
        if (disk != null) TryInsert(disk);
    }

    public bool TryInsert(FloppyDisk disk) => Accept(disk, null);

    private bool Accept(FloppyDisk disk, PhysicsInteractable handoff)
    {
        if (!isActiveAndEnabled || readingDisk != null || slotPoint == null || disk == null || disk.IsInserted || disk.floppyData == null ||
            station == null || !station.DiskReaderOnline) return false;

        if (disk.IsHeld || (!handoff && interactor != null && interactor.HeldObject != null &&
            interactor.HeldObject == disk.GetComponentInParent<PhysicsInteractable>())) return false;
        var record = GetRecord(disk.floppyData);

        if (!station.InsertDisk(record)) return false;

        // Release only after acceptance. Busy drives and duplicate logs leave it in hand.
        if (handoff) handoff.StopInteract();
        StartCoroutine(SlideIn(disk));
        return true;
    }

    private MasterComputerRecord GetRecord(FloppyData data)
    {
        if (records.TryGetValue(data, out var existing) && existing != null) return existing;

        var record = ScriptableObject.CreateInstance<MasterComputerRecord>();
        record.hideFlags = HideFlags.DontSave;
        record.type = MasterComputerRecord.RecordType.Log;
        record.FromFloppy = true;
        record.id = string.IsNullOrWhiteSpace(data.diskName) ? data.name : data.diskName;
        record.title = data.logTitle;
        record.author = data.author;
        record.foundOn = data.shipName;
        record.recordedAt = data.dateRecorded;
        record.body = data.logText;
        records[data] = record;
        return record;
    }

    private AudioSource drive;
    private Quaternion GetDiskRotation(){return slotPoint.rotation * Quaternion.Euler(diskRotationOffset);}

    private IEnumerator SlideIn(FloppyDisk disk)
    {
        readingDisk = disk;
        readingLog = null;
        SetLens(false);
        if (!drive) drive=ShipPanelAudio.Cue(this,"DiskDrive");
        disk.SetInserted(true);

        //Stop physics and collisions
        var rb = disk.GetComponent<Rigidbody>();
        if (rb != null && !rb.isKinematic) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; rb.isKinematic = true; }
        foreach (var collider in disk.GetComponentsInChildren<Collider>()) collider.enabled = false;

        Transform transform = disk.transform;

        Quaternion targetRot = GetDiskRotation();

        // Correct the angle outside the reader, then feed the shutter straight in.
        bool guided=disk.Stand && disk.Stand.InHand;
        Vector3 guide = slotPoint.position - slotPoint.forward * (guided ? .263f : .062f);
        Vector3 startPos = transform.position;
        Quaternion startRot = transform.rotation;
        float align=guided ? Mathf.Max(.4f,alignTime) : alignTime;
        for (float ease = 0; ease < align; ease += Time.deltaTime)
        {
            float currentTime = Mathf.SmoothStep(0, 1, ease / align);
            transform.SetPositionAndRotation(Vector3.Lerp(startPos, guide, currentTime),
                                     Quaternion.Slerp(startRot, targetRot, currentTime));
            yield return null;
        }
        transform.SetPositionAndRotation(guide, targetRot);
        if(guided)disk.Stand.Feed();

        if (drive.clip) drive.Play();
        else if (audioSource != null && insertClip != null) audioSource.PlayOneShot(insertClip);

        //Slide into the machine
        Vector3 inPos = slotPoint.position + slotPoint.forward * (slideDistance-.062f);
        float travel = Mathf.Min(.35f, slideTime);
        bool steady = GamePreferences.SteadyLights;
        bool lit = true;
        SetLens(true);
        for (float ease = 0; ease < slideTime; ease += Time.deltaTime)
        {
            float phase = Mathf.Repeat(ease-travel, .39f);
            bool next = steady || ease < travel || phase < .14f || (phase >= .23f && phase < .31f);
            if (next != lit)
            {
                SetLens(next);
                lit = next;
            }
            transform.position = Vector3.Lerp(guide, inPos, Mathf.SmoothStep(0, 1, ease / travel));
            yield return null;
        }

        FinishRead();
    }

    private void FinishRead()
    {
        SetLens(false);
        if (readingDisk != null) Destroy(readingDisk.gameObject);
        readingDisk = null;
    }

    private void OnDisable()
    {
        StopAllCoroutines();
        readingLog = null;
        if (drive) drive.Stop();
        FinishRead();
    }

    private void OnDestroy()
    {
        if (lens != null && lens.sharedMaterial == lensMaterial) lens.sharedMaterial = originalLensMaterial;
        if (lensMaterial != null) Destroy(lensMaterial);
    }
}
