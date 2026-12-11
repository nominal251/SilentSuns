using UnityEngine;
using UnityEngine.SceneManagement;

public class StorageMinigame : Objective, IMinigame
{
    [SerializeField] private GameObject camera;
    [SerializeField] private GameObject cameraToMinigame;
    [SerializeField] private PlayerMovement playerMovement;
    [SerializeField] private MinigameManager minigameManager;
    [SerializeField] private GameObject playerObjectiveHUD; //Temp
    [SerializeField] private GameObject plane;

    private bool hudWasActive;
    private TMPro.TMP_Text bayStatus;

    void Awake()
    {
        plane.SetActive(false);

        if (minigameManager == null)
        {
            GameObject tmp = GameObject.Find("Minigame Manager");
            minigameManager = tmp.GetComponent<MinigameManager>();
        }

        if (camera == null)
        {
            camera = GameObject.Find("Player Camera");
        }

        if (cameraToMinigame == null)
        {
            cameraToMinigame = GameObject.Find("Storage Minigame/Storage Cam Spot");
        }

        if (playerMovement == null)
        {
            GameObject tmp = GameObject.Find("Player");
            playerMovement = tmp.GetComponent<PlayerMovement>();
        }
    }

    //Searches every loaded scene
    private static GameObject FindInLoadedScenes(string objectName)
    {
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene scene = SceneManager.GetSceneAt(i);
            if (!scene.isLoaded) continue;

            foreach (GameObject root in scene.GetRootGameObjects())
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                    if (t.name == objectName) return t.gameObject;
        }
        return null;
    }

    private void HideHUD()
    {
        if (playerObjectiveHUD == null)
            playerObjectiveHUD = FindInLoadedScenes("SurveyMinimap(Clone)");

        if (playerObjectiveHUD == null) return;

        hudWasActive = playerObjectiveHUD.activeSelf;
        playerObjectiveHUD.SetActive(false);
    }

    private void RestoreHUD()
    {
        if (playerObjectiveHUD != null && hudWasActive)
            playerObjectiveHUD.SetActive(true);
        hudWasActive = false;
    }

    public override string Title => "Organize cargo";

    public override string GetProgressText() =>
        IsComplete ? "Storage organized" : "Organize the storage";

    public void StartMinigame()
    {
        plane.SetActive(true);
        HideHUD();

        playerMovement.MinigameOnOff(); //turns camera rotation off

        Cursor.lockState = CursorLockMode.Confined;
        Cursor.visible = true;

        minigameManager.FrameBoard(camera, cameraToMinigame.transform, this);
        if (!bayStatus)
        {
            var reset = plane.GetComponentInChildren<UnityEngine.UI.Button>(true);
            var panel = SurveyInstrumentPanel.Mount(plane, camera.GetComponent<Camera>());
            SurveyInstrumentPanel.Plate(panel, "Bay nameplate", 0, 184, 290, 44, SilentSuns.Menu.TerminalUI.Blue);
            SurveyInstrumentPanel.Plate(panel, "Bay readout rule", 0, -159, 284, 2, SurveyInstrumentPanel.Face);
            SurveyInstrumentPanel.Label(panel, "CARGO STOWAGE", 0, 184, 282, 44, 29, SurveyInstrumentPanel.Ink, TMPro.TextAlignmentOptions.Center);
            bayStatus = SurveyInstrumentPanel.Label(panel, "", -5, -185, 320, 40, 20, SurveyInstrumentPanel.Signal, TMPro.TextAlignmentOptions.Center);
            if (reset)
            {
                foreach (var text in reset.GetComponentsInChildren<TMPro.TMP_Text>()) text.gameObject.SetActive(false);
                SurveyInstrumentPanel.StyleKey(reset, panel, 311, -177, 169, 44, "RESET BAY", SurveyInstrumentPanel.Amber);
            }
            SurveyInstrumentPanel.LeaveKey(panel, 311, -110, () => minigameManager.EndIfActive(this));
            SetBayStatus("Bay empty");
        }
    }

    public void SetBayStatus(string message)
    {
        if (bayStatus) bayStatus.text = message;
    }

    public void EndMinigame()
    {
        plane.SetActive(false);
        RestoreHUD();

        playerMovement.MinigameOnOff(); //turns camera rotation back on

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        minigameManager.ReleaseView(this);
    }

    void OnTriggerEnter(Collider collider)
    {
        if (collider.name != "Player Body") return;
        if (IsComplete || !IsRunning) return;
        minigameManager.StartMinigame(this);
    }

    void OnTriggerExit(Collider collider)
    {
        if (collider.name != "Player Body") return;
        minigameManager.EndIfActive(this);
    }

    public void CompletePuzzle()
    {
        Complete();
    }
}