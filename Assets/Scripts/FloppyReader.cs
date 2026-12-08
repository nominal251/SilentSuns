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
    private bool busy;
    private PhysicsInteractor interactor;

    private void Start(){interactor = FindFirstObjectByType<PhysicsInteractor>();}

    private void OnTriggerStay(Collider other)
    {
        if (busy) return;
        var disk = other.GetComponentInParent<FloppyDisk>();
        if (disk == null || disk.IsInserted) return;

        // Only insert once the player has let go of it.
        var interactable = disk.GetComponentInParent<PhysicsInteractable>();
        if (interactor != null && interactable != null && interactor.HeldObject == interactable) return;

        TryInsert(disk);
    }

    //Try insert into system
    public bool TryInsert(FloppyDisk disk)
    {
        if (busy || disk == null || disk.floppyData == null || station == null) return false;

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
        busy = true;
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
        for (float ease = 0; ease < slideTime; ease += Time.deltaTime)
        {
            transform.position = Vector3.Lerp(slotPoint.position, inPos, Mathf.SmoothStep(0, 1, ease / slideTime));
            yield return null;
        }

        Destroy(disk.gameObject);
        busy = false;
    }
}