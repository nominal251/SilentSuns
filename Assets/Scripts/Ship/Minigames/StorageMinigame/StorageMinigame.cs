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
    private TMPro.TMP_Text bayStatus, pickHint, turnHint, exitHint, resetHint;
    private GridManager grid;
    public MineralSampler Bench { get; private set; }
    public StoragePiece[] Pieces => plane.GetComponentInChildren<GridManager>(true).Pieces;

    // Field equipment stays in the world even while disconnected. Bench is
    // the instrument bound to the puzzle once the player visits the site.
    internal void InstallSampler(MinigameManager manager, float seconds)
    {
        if (!TryGetComponent(out MineralSampler fixture))
            fixture=gameObject.AddComponent<MineralSampler>();
        fixture.Install(this, manager, seconds);
    }

    internal void Approach(PlayerMovement pilot)
    {
        if (!Bench) Bench=GetComponent<MineralSampler>();
        if (Bench) Bench.Approach(pilot);
    }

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

    public override string TrackerLabel => "Sample storage";
    public override string Title => TrackerLabel;

    public override string GetProgressText() =>
        IsComplete ? "Mineral samples stored" : !Bench ? "Load samples from suit pouch" :
        Bench.State == MineralSampler.Phase.Stowed ? $"In pouch {Bench.InPouch}   In tray {Bench.Loaded}" :
        Bench.State == MineralSampler.Phase.Loading ? "Loading tray" :
        Bench.State == MineralSampler.Phase.Opening ? "Opening storage case" :
        Bench.State == MineralSampler.Phase.Scanning ? "Analyzing minerals" : "Fill the sample case";

    public void StartMinigame()
    {
        plane.SetActive(true);
        HideHUD();

        playerMovement.SetInstrumentFocus(true);

        Cursor.lockState = CursorLockMode.Confined;
        Cursor.visible = true;

        minigameManager.FrameBoard(camera, cameraToMinigame.transform, this, plane);
        if (Bench && !bayStatus)
        {
            var reset=plane.GetComponentInChildren<UnityEngine.UI.Button>(true);
            grid=plane.GetComponentInChildren<GridManager>(true);
            var panel=Bench.Mount(plane,grid.Pieces);
            bayStatus=SurveyInstrumentPanel.Label(panel,"",0,44,874,64,49,SurveyInstrumentPanel.Signal,TMPro.TextAlignmentOptions.Center);
            pickHint=SurveyInstrumentPanel.Label(panel,"",215,112,420,58,37,SurveyInstrumentPanel.Ink,TMPro.TextAlignmentOptions.Right);
            TMPro.TMP_Text Key(string title,float x,UnityEngine.Events.UnityAction callback)
            {
                var face=SurveyInstrumentPanel.Plate(panel,title,x,-36,272,60,SurveyInstrumentPanel.Face);
                var key=face.gameObject.AddComponent<UnityEngine.UI.Button>();
                key.targetGraphic=face;
                key.onClick.AddListener(callback);
                return SurveyInstrumentPanel.StyleKey(key,panel,x,-36,272,60,title,SurveyInstrumentPanel.Signal);
            }
            turnHint=Key("Turn sample",-290,grid.RotateSelection);
            exitHint=Key("Leave instrument",290,LeaveBay);
            if(reset) reset.gameObject.SetActive(false);
            resetHint=Key("Reset case",0,grid.ReturnOrReset);
            foreach(var key in panel.GetComponentsInChildren<UnityEngine.UI.Button>())
                key.navigation=new UnityEngine.UI.Navigation { mode=UnityEngine.UI.Navigation.Mode.None };
        }
        else if(Bench) Bench.Resume();
        else if (!bayStatus)
        {
            var reset = plane.GetComponentInChildren<UnityEngine.UI.Button>(true);
            var panel = SurveyInstrumentPanel.Mount(plane, camera.GetComponent<Camera>());
            SurveyInstrumentPanel.Plate(panel, "Station heading", 0, 181, 830, 48, SilentSuns.Menu.TerminalUI.Blue);
            SurveyInstrumentPanel.Plate(panel, "Header rule", 0, 149, 830, 2, SurveyInstrumentPanel.Signal);
            SurveyInstrumentPanel.Label(panel, Title.ToUpperInvariant(), -269, 181, 268, 46, 32, SurveyInstrumentPanel.Ink);
            bayStatus = SurveyInstrumentPanel.Label(panel, "", 33, 181, 339, 42, 26, SurveyInstrumentPanel.Signal, TMPro.TextAlignmentOptions.Center);
            pickHint = SurveyInstrumentPanel.Label(panel, "", 302, 181, 196, 42, 25, SurveyInstrumentPanel.Ink, TMPro.TextAlignmentOptions.Right);
            if (reset)
            {
                foreach (var text in reset.GetComponentsInChildren<TMPro.TMP_Text>()) text.gameObject.SetActive(false);
                resetHint = SurveyInstrumentPanel.StyleKey(reset, panel, 308, -177, 207, 44, "RESET TRAY", SurveyInstrumentPanel.Amber);
            }
            grid = plane.GetComponentInChildren<GridManager>(true);
            var rotateFace = SurveyInstrumentPanel.Plate(panel, "Turn sample", 308, -65, 207, 42, SurveyInstrumentPanel.Face);
            var rotate = rotateFace.gameObject.AddComponent<UnityEngine.UI.Button>();
            rotate.targetGraphic = rotateFace;
            turnHint = SurveyInstrumentPanel.StyleKey(rotate, panel, 308, -65, 207, 42, "ROTATE", SurveyInstrumentPanel.Signal);
            rotate.onClick.AddListener(grid.RotateSelection);
            var leave = SurveyInstrumentPanel.Plate(panel, "Leave instrument", 308, -121, 207, 42, SurveyInstrumentPanel.Face);
            var exit = leave.gameObject.AddComponent<UnityEngine.UI.Button>();
            exit.targetGraphic = leave;
            exitHint = SurveyInstrumentPanel.StyleKey(exit, panel, 308, -121, 207, 42, "LEAVE", SurveyInstrumentPanel.Signal);
            exit.onClick.AddListener(LeaveBay);
            // The grid owns pad navigation. A must never submit a mouse-selected
            // reset or leave button while also dropping a piece.
            foreach (var key in panel.GetComponentsInChildren<UnityEngine.UI.Button>())
                key.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.None };
            SetBayStatus("FIT THE SAMPLES");
        }
        grid.BeginInput();
    }

    internal void LeaveBay() => minigameManager.EndIfActive(this);

    internal void ControllerLegends(bool pad, bool carrying, bool solved, bool choosing = false)
    {
        if (!pickHint) return;
        bool ps = UnityEngine.InputSystem.Gamepad.current is UnityEngine.InputSystem.DualShock.DualShockGamepad;
        turnHint.transform.parent.gameObject.SetActive(!solved);
        if (resetHint) resetHint.transform.parent.gameObject.SetActive(!solved);
        pickHint.text = pad && !solved ? (ps ? "[CROSS] " : "[A] ") + (carrying ? "PLACE" : "PICK UP") : "";
        turnHint.text = pad ? (ps ? "SQUARE TURN" : "X  TURN") : "ROTATE";
        exitHint.text = pad ? (ps ? "O " : "B  ") + (carrying ? "BACK" : "LEAVE") : "LEAVE";
        if (resetHint) resetHint.text = pad ? (ps ? "HOLD TRI" : "HOLD Y RESET") : "RESET TRAY";
        if (resetHint) resetHint.fontSize = pad ? 23 : 25.6f;
        turnHint.fontSize = pad && ps ? 23 : 25.6f;
        if(Bench)
        {
            if (pad && choosing && !solved) pickHint.text = "D-PAD SELECT";
            resetHint.text=pad ? (ps ? "HOLD TRI" : "HOLD Y RESET") : "RESET CASE";
            if (grid && grid.MovingPackedSample)
                resetHint.text=pad ? (ps ? "TRI UNPACK" : "Y UNPACK") : "UNPACK";
            turnHint.fontSize=resetHint.fontSize=exitHint.fontSize=34;
        }
    }

    public void SetBayStatus(string message)
    {
        if (bayStatus) bayStatus.text = message;
    }

    public void EndMinigame()
    {
        if(Bench) Bench.Leave();
        plane.SetActive(false);
        RestoreHUD();

        playerMovement.SetInstrumentFocus(false);

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        minigameManager.ReleaseView(this);
    }

    void OnTriggerEnter(Collider collider)
    {
        if (collider.name != "Player Body") return;
        if (IsComplete || !IsRunning) return;
        playerMovement=collider.GetComponentInParent<PlayerMovement>();
        if (!playerMovement) return;
        camera=playerMovement.GetComponentInChildren<Camera>().gameObject;
        minigameManager.EnterSite(this, collider);
    }

    void OnTriggerExit(Collider collider)
    {
        if (collider.name != "Player Body") return;
        minigameManager.ExitSite(this);
    }

    public void CompletePuzzle()
    {
        Complete();
    }
}
