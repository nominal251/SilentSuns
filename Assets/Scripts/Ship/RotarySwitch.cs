using UnityEngine;
using System.Collections;

public class RotarySwitch : MonoBehaviour, Interactable
{
    [Header("Rotary Dial")]
    public Transform dial;

    [Header("Notch Settings")]
    public Vector3[] stateRotations = { new Vector3(0, -45, 0), Vector3.zero, new Vector3(0, 45, 0) };

    [Header("Animation")]
    [Tooltip("Time in seconds to move between states.")]
    public float animationDuration = 0.25f;
    [Tooltip("Lets the computer return its dial while the game is paused.")]
    public bool useUnscaledTime;

    [Header("Switch State")]
    public int currentState;

    [Header("State GameObjects")]
    public GameObject[] stateObjects = new GameObject[0];

    [Header("Audio")]
    public AudioSource audioSource;
    public AudioClip switchSound;

    private Coroutine turn;

    private void Start()
    {
        if (stateRotations == null || stateRotations.Length == 0) return;
        currentState = Mathf.Clamp(currentState, 0, stateRotations.Length - 1);
        if (dial != null) dial.localRotation = Quaternion.Euler(stateRotations[currentState]);
        UpdateStateObjects();
    }

    public void Interact(GameObject interactionSource)
    {
        if (turn != null || stateRotations == null || stateRotations.Length == 0) return;
        int next = (currentState + 1) % stateRotations.Length;
        // A return across two detents needs a longer stroke than a single click.
        if (dial) TurnByHand(next);
        else ApplyState(next, 0);
    }

    // The master computer calls this when its page changes or it returns to Status.
    public void SetState(int state) => ApplyState(state, animationDuration);

    internal bool Turning => turn != null;

    // The station calls this after contact. Allow longer for the three-stop return.
    internal void TurnByHand(int state)
    {
        if (!dial || stateRotations == null || state < 0 || state >= stateRotations.Length) return;
        float angle = Quaternion.Angle(dial.localRotation, Quaternion.Euler(stateRotations[state]));
        ApplyState(state, Mathf.Max(animationDuration, .12f + angle / 300f), byHand: true);
    }

    private void ApplyState(int state, float duration, bool byHand = false)
    {
        if (stateRotations == null || stateRotations.Length == 0) return;
        state = Mathf.Clamp(state, 0, stateRotations.Length - 1);
        if (currentState == state) return;
        currentState = state;
        if (turn != null) { StopCoroutine(turn); turn = null; }
        UpdateStateObjects();
        Click();
        if (dial == null) return;
        if (duration <= 0) dial.localRotation = Quaternion.Euler(stateRotations[currentState]);
        else turn = StartCoroutine(AnimateSwitch(duration, byHand));
    }

    private void Click()
    {
        if (audioSource && switchSound) audioSource.PlayOneShot(switchSound);
    }

    public void StopInteract() { }

    private IEnumerator AnimateSwitch(float duration, bool byHand)
    {
        // The hand advances on gameplay time. Automatic returns also run while paused.
        float Step() => useUnscaledTime && (!byHand || Time.timeScale == 0)
            ? Time.unscaledDeltaTime : Time.deltaTime;
        Quaternion startRotation = dial.localRotation;
        Quaternion targetRotation = Quaternion.Euler(stateRotations[currentState]);
        float elapsedTime = 0;
        while (elapsedTime < duration)
        {
            elapsedTime += Step();
            float progress = Mathf.SmoothStep(0, 1, Mathf.Clamp01(elapsedTime / duration));
            dial.localRotation = Quaternion.Slerp(startRotation, targetRotation, progress);
            yield return null;
        }
        dial.localRotation = targetRotation;
        turn = null;
    }

    private void UpdateStateObjects()
    {
        if (stateObjects == null) return;
        for (int i = 0; i < stateObjects.Length; i++)
            if (stateObjects[i] != null) stateObjects[i].SetActive(currentState == i);
    }

    private void OnDisable()
    {
        if (turn != null) StopCoroutine(turn);
        turn = null;
    }
}
