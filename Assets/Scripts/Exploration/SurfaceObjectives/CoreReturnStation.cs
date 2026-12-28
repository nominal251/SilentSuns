using UnityEngine;

// All moving parts, printed legends and sound belong to the machine.
public sealed class CoreReturnStation : MonoBehaviour
{
    public FlipSwitch2 handle;
    public Transform socket, leftJaw, rightJaw, receiver;
    public Renderer beacon;
    public Renderer[] lamps;
    public GameObject[] legends;
    public Material dark, amber, green;
    public AudioClip clampSound, storedSound;
    private Vector3 leftOpen, rightOpen, receiverHome;
    private Collider handleHit;
    private float closure;
    private int currentLegend = -1, litCount = -1;

    private void Awake()
    {
        receiverHome = receiver.localPosition;
        leftOpen = leftJaw.localPosition;
        rightOpen = rightJaw.localPosition;
        handleHit = handle.GetComponent<Collider>();
        ResetDock();
    }

    public void ResetDock()
    {
        handle.StopAllCoroutines();
        handle.isOn = false;
        handle.lever.localRotation = Quaternion.Euler(handle.offRotation);
        closure = 0;
        MoveJaws();
        Indicate(0, 0);
    }

    public void Open()
    {
        if (currentLegend == 0) Indicate(1, 0);
    }

    public void Latch()
    {
        Indicate(2, 0);
        handle.audioSource.PlayOneShot(clampSound, .6f);
    }

    private void Update()
    {
        if (closure >= 1 || currentLegend < 2) return;
        closure = Mathf.MoveTowards(closure, 1, Time.deltaTime * 3.5f);
        MoveJaws();
    }

    private void MoveJaws()
    {
        var offset = (rightOpen - leftOpen) * (.06f * Mathf.SmoothStep(0, 1, closure));
        leftJaw.localPosition = leftOpen + offset;
        rightJaw.localPosition = rightOpen - offset;
        // The sleeve comes up only once the feet are seated in both shoes.
        var lift = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.48f, 1f, closure));
        receiver.localPosition = receiverHome + receiver.parent.InverseTransformVector(socket.up * (.057f * lift));
    }

    public void Unload(float progress)
    {
        if (progress < 1)
        {
            Indicate(3, Mathf.FloorToInt(progress * lamps.Length));
            return;
        }
        Indicate(4, lamps.Length);
        handle.audioSource.PlayOneShot(storedSound, .5f);
    }

    private void Indicate(int index, int count)
    {
        if (index == currentLegend && count == litCount) return;
        currentLegend = index;
        litCount = count;
        handleHit.enabled = index == 2;
        for (int i = 0; i < legends.Length; i++) legends[i].SetActive(i == index);
        beacon.sharedMaterial = index == 4 ? green : index == 0 ? dark : amber;
        for (int i = 0; i < lamps.Length; i++)
            lamps[i].sharedMaterial = i < count ? (index == 4 ? green : amber) : dark;
    }
}
