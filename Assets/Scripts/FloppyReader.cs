using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using SilentSuns.Menu;

public class FloppyReader : MonoBehaviour
{
    [SerializeField] private MasterComputerStation station;
    [Tooltip("Empty child at the slot mouth. Its blue (forward) axis must point INTO the computer.")]
    [SerializeField] private Transform slotPoint;
    [SerializeField] private float alignTime = 0.25f;
    [SerializeField] private float slideTime = 0.45f;
    [SerializeField] private float slideDistance = 0.12f;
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

    private void Start()
    {
        interactor = FindFirstObjectByType<PhysicsInteractor>();
        if (station == null) return;
        // The console FBX has a separate lens next to the printed IN USE legend.
        Transform console = station.transform.parent != null ? station.transform.parent : station.transform;
        foreach (var surface in console.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (surface.name != "InUseLight") continue;
            lens = surface;
            break;
        }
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

    private void OnTriggerStay(Collider other)
    {
        if (readingDisk != null || !isActiveAndEnabled) return;
        var disk = other.GetComponentInParent<FloppyDisk>();
        if (disk != null) TryInsert(disk);
    }

    public bool TryInsert(FloppyDisk disk)
    {
        if (!isActiveAndEnabled || readingDisk != null || slotPoint == null || disk == null || disk.IsInserted || disk.floppyData == null ||
            station == null || !station.DiskReaderOnline) return false;

        if (disk.IsHeld || (interactor != null && interactor.HeldObject != null &&
            interactor.HeldObject == disk.GetComponentInParent<PhysicsInteractable>())) return false;
        var record = GetRecord(disk.floppyData);

        if (!station.InsertDisk(record)) return false;

        StartCoroutine(SlideIn(disk));
        return true;
    }

    private MasterComputerRecord GetRecord(FloppyData data)
    {
        if (records.TryGetValue(data, out var existing) && existing != null) return existing;

        var record = ScriptableObject.CreateInstance<MasterComputerRecord>();
        record.hideFlags = HideFlags.DontSave;
        record.type = MasterComputerRecord.RecordType.Log;
        record.id = string.IsNullOrWhiteSpace(data.diskName) ? data.name : data.diskName;
        record.title = data.logTitle;
        record.author = data.author;
        record.foundOn = data.shipName;
        record.recordedAt = data.dateRecorded;
        record.body = data.logText;
        records[data] = record;
        return record;
    }

    private Quaternion GetDiskRotation(){return slotPoint.rotation * Quaternion.Euler(diskRotationOffset);}

    private IEnumerator SlideIn(FloppyDisk disk)
    {
        readingDisk = disk;
        disk.SetInserted(true);

        //Stop physics and collisions
        var rb = disk.GetComponent<Rigidbody>();
        if (rb != null) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; rb.isKinematic = true; }
        foreach (var collider in disk.GetComponentsInChildren<Collider>()) collider.enabled = false;

        Transform transform = disk.transform;

        Quaternion targetRot = GetDiskRotation();

        //Snap into the slot.
        Vector3 startPos = transform.position;
        Quaternion startRot = transform.rotation;
        for (float ease = 0; ease < alignTime; ease += Time.deltaTime)
        {
            float currentTime = Mathf.SmoothStep(0, 1, ease / alignTime);
            transform.SetPositionAndRotation(Vector3.Lerp(startPos, slotPoint.position, currentTime),
                                     Quaternion.Slerp(startRot, targetRot, currentTime));
            yield return null;
        }
        transform.SetPositionAndRotation(slotPoint.position, targetRot);

        if (audioSource != null && insertClip != null) audioSource.PlayOneShot(insertClip);

        //Slide into the machine
        Vector3 inPos = slotPoint.position + slotPoint.forward * slideDistance;
        bool steady = GamePreferences.ReducedMotion;
        bool lit = true;
        SetLens(true);
        for (float ease = 0; ease < slideTime; ease += Time.deltaTime)
        {
            float phase = Mathf.Repeat(ease, .46f);
            bool next = steady || phase < .14f || (phase >= .23f && phase < .31f);
            if (next != lit)
            {
                SetLens(next);
                lit = next;
            }
            transform.position = Vector3.Lerp(slotPoint.position, inPos, Mathf.SmoothStep(0, 1, ease / slideTime));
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
        FinishRead();
    }

    private void OnDestroy()
    {
        if (lens != null && lens.sharedMaterial == lensMaterial) lens.sharedMaterial = originalLensMaterial;
        if (lensMaterial != null) Destroy(lensMaterial);
    }
}
