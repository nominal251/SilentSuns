using UnityEngine;

public class FlipSwitch : MonoBehaviour, Interactable
{
    [Header("Switch Components")]
    public Transform lever;

    [Header("Rotation")]
    public Vector3 offRotation;
    public Vector3 onRotation;

    [Header("Object to Toggle")]
    public GameObject objectToToggle;

    [Header("Audio")]
    public AudioSource audioSource;
    public AudioClip switchSound;

    [Header("Starting State")]
    public bool isOn = false;

    private void Start()
    {
        UpdateSwitch();
    }

    public void Interact(GameObject interactionSource)
    {
        isOn = !isOn;
        if (objectToToggle) objectToToggle.SetActive(isOn);
        if (lever)
        {
            start = lever.localRotation;
            elapsed = 0;
        }

        if (audioSource != null && switchSound != null)
        {
            audioSource.PlayOneShot(switchSound);
        }
    }

    private Quaternion start;
    private float elapsed = .26f;
    private void Update()
    {
        if (!lever || elapsed >= .26f) return;
        elapsed += Time.deltaTime;
        lever.localRotation = Quaternion.Slerp(start, Quaternion.Euler(isOn ? onRotation : offRotation),
            Mathf.SmoothStep(0,1,elapsed/.26f));
    }

    public void StopInteract()
    {
        
    }

    private void UpdateSwitch()
    {
        if (lever != null)
        {
            if (isOn)
            {
                lever.localEulerAngles = onRotation;
            }
            else
            {
                lever.localEulerAngles = offRotation;
            }
        }

        if (objectToToggle != null)
        {
            objectToToggle.SetActive(isOn);
        }
    }
}