using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Serialization;

public class CryoStation : MonoBehaviour
{
    private enum Stage { Locked, PrepareReady, FinalReady, Transitioning }

    public PlanetManager planetManager;
    public Transform player;
    public Transform playerSpawn;
    public string victoryScene;

    [Header("Cryo Sequence")]
    [FormerlySerializedAs("readyCryoButton")] public Button prepareCryoButton;
    public Button finalCryoButton;
    [FormerlySerializedAs("blinkyLight")] public BlinkyLight prepareBlinkyLight;
    public BlinkyLight finalBlinkyLight;

    [Header("Transition")]
    public ScreenFader screenFader;
    [Min(0f)] public float fadeOutDuration = 1.5f;
    [Min(0f)] public float blackHoldDuration = 0.5f;
    [Min(0f)] public float fadeInDuration = 1.5f;

    private Stage stage = Stage.Locked;

    void Start()
    {
        ResetSequence();
    }

    void OnEnable()
    {
        if (prepareCryoButton != null) prepareCryoButton.onInteracted.AddListener(OnPrepareInteracted);
        if (finalCryoButton != null) finalCryoButton.onInteracted.AddListener(OnFinalInteracted);
    }

    void OnDisable()
    {
        if (prepareCryoButton != null) prepareCryoButton.onInteracted.RemoveListener(OnPrepareInteracted);
        if (finalCryoButton != null) finalCryoButton.onInteracted.RemoveListener(OnFinalInteracted);
    }

    void Update()
    {
        // Later stages are driven by the button presses, so only the first two need checking
        if (stage != Stage.Locked && stage != Stage.PrepareReady)
            return;

        bool complete = SystemComplete();

        if (stage == Stage.Locked && complete)
        {
            // All objectives completed -> prepare button starts counting
            stage = Stage.PrepareReady;
            SetBlinking(prepareBlinkyLight, true);
        }
        else if (stage == Stage.PrepareReady && !complete)
        {
            // Objectives no longer complete, so go back to ignoring presses
            ResetSequence();
        }
    }

    // Prepare button pressed -> final button starts counting
    void OnPrepareInteracted()
    {
        if (stage != Stage.PrepareReady)
        {
            IgnorePress(prepareCryoButton);
            return;
        }

        stage = Stage.FinalReady;

        SetBlinking(prepareBlinkyLight, false);
        SetBlinking(finalBlinkyLight, true);
    }

    // Final button pressed -> start the system change
    void OnFinalInteracted()
    {
        if (stage != Stage.FinalReady)
        {
            IgnorePress(finalCryoButton);
            return;
        }

        stage = Stage.Transitioning;

        SetBlinking(finalBlinkyLight, false);
        StartCoroutine(AdvanceSequence());
    }

    // The button can always be pressed; a press at the wrong time just does nothing here
    void IgnorePress(Button button)
    {
        // Toggle buttons would otherwise stay switched on after an ignored press
        if (button.isToggle)
            button.ResetButton();
    }

    // Fade out, switch system, move the player, then fade back in
    IEnumerator AdvanceSequence()
    {
        if (screenFader != null)
            yield return screenFader.FadeOut(fadeOutDuration);

        if (planetManager.HasNextSystem)
        {
            planetManager.AdvanceToNextSystem();
            MovePlayerToSpawn();

            // Give the new system a frame to initialise, then hold on black briefly
            yield return null;
            yield return new WaitForSecondsRealtime(blackHoldDuration);

            if (screenFader != null)
                yield return screenFader.FadeIn(fadeInDuration);

            // Back to the start of the sequence for the new system
            ResetSequence();
        }
        else
        {
            // Stay faded out; the victory scene takes over
            SceneManager.LoadScene(victoryScene);
        }
    }

    // Resets both buttons, stops both lights and returns to the first stage
    void ResetSequence()
    {
        stage = Stage.Locked;

        prepareCryoButton.ResetButton();
        finalCryoButton.ResetButton();

        SetBlinking(prepareBlinkyLight, false);
        SetBlinking(finalBlinkyLight, false);
    }

    // BlinkyLight stops toggling when blink is false, so switch the lamp off explicitly
    static void SetBlinking(BlinkyLight blinky, bool blinking)
    {
        if (blinky == null)
            return;

        blinky.blink = blinking;

        if (!blinking && blinky.light != null)
            blinky.light.SetActive(false);
    }

    void MovePlayerToSpawn()
    {
        if (player == null || playerSpawn == null)
        {
            Debug.LogWarning("[CryoStation] Player or player spawn is not assigned, player was not moved", this);
            return;
        }

        // A CharacterController overwrites direct position changes unless it is disabled first
        CharacterController controller = player.GetComponent<CharacterController>();
        if (controller != null) controller.enabled = false;

        player.SetPositionAndRotation(playerSpawn.position, playerSpawn.rotation);

        if (controller != null) controller.enabled = true;

        Rigidbody body = player.GetComponent<Rigidbody>();
        if (body != null)
        {
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
        }
    }

    bool SystemComplete()
    {
        // A system with no planets must not count as complete
        if (planetManager.planets.Count == 0)
            return false;

        bool hasLandable = false;

        foreach (Planet planet in planetManager.planets)
        {
            if (planet.isLandable)
                hasLandable = true;

            if (!planet.gameObject.activeInHierarchy ||
                !planet.waveformComplete ||
                !planet.compComplete)
                return false;
        }

        // If the system has a landable planet, the player must have landed and launched
        if (hasLandable && !planetManager.currentSystemLanderComplete)
            return false;

        return true;
    }
}