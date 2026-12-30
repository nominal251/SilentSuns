using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace SilentSuns.Menu
{
    // Connects the terminal menus to Danny's run, resource, and event managers.
    public class TerminalGameSession : MonoBehaviour
    {
        private static TerminalGameSession instance;
        private GameManager game;
        private EventManager events;
        private bool waitingForIntro;
        private bool introShipLoaded;
        private bool sceneAlreadyLoading;
        private bool failurePending;

        [SerializeField] private GameEventDefinition corruptionTestEvent;
        [SerializeField] private GameEventDefinition derelictTestEvent;

        private void CheckShipTestKeys()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return;
            bool corruption = keyboard.digit1Key.wasPressedThisFrame;
            if (!corruption && !keyboard.digit2Key.wasPressedThisFrame) return;
            var scene = SceneManager.GetActiveScene();
            if (scene.name != TerminalShipIntro.ShipScene || events.Suspended || failurePending ||
                TerminalShipIntro.BlocksInput || TerminalTransition.IsActive ||
                (game.Phase != GameManager.GamePhase.SystemExploration && game.Phase != GameManager.GamePhase.SystemComplete)) return;

            var data = game.GetComponent<MasterComputerData>();
            if (data != null && data.CorruptionActive) return;
            if (corruption)
            {
                foreach (var display in FindObjectsByType<MasterComputerDisplay>(FindObjectsSortMode.None))
                {
                    if (display.gameObject.scene != scene || display.UI == null || display.UI.Data == null) continue;
                    events.TryDevTestSpecific(corruptionTestEvent, MasterComputerCorruption.TriggerId, display.transform);
                    return;
                }
            }
            else if (Camera.main != null)
            {
                var window = DerelictShipEvent.FindWindow(scene);
                if (window != null)
                    events.TryDevTestSpecific(derelictTestEvent, DerelictShipEvent.TriggerId, window.transform);
            }
        }


        public static string RestartScene { get; private set; } = "PreDANMerge";
        public static bool IsSurveyScene(string name) => name == "PreDANMerge"
        || name == "PlanetSurfaceTest" || name == "ObjectiveCheck" || name == "AcidSprings"
        || name == "Brian_Level_Design_Blockout";
        

        public static GameManager Manager => instance != null ? instance.game : null;
        public static EventManager Events => instance != null ? instance.events : null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
            instance = null;
            SceneManager.sceneLoaded -= SceneLoaded;
            SceneManager.sceneLoaded += SceneLoaded;
            SceneManager.activeSceneChanged -= ActiveSceneChanged;
            SceneManager.activeSceneChanged += ActiveSceneChanged;
        }

        private static TerminalGameSession EnsureSession()
        {
            if (instance != null) return instance;
            instance = Instantiate(Resources.Load<TerminalGameSession>("SurveySystems"));
            DontDestroyOnLoad(instance.gameObject);
            return instance;
        }

        private void Awake()
        {
            game = GetComponent<GameManager>();
            events = GetComponent<EventManager>();
            events.Suspended = true;
            game.SystemLoadRequested += LoadSystem;
            game.Resources.HullChanged += HullChanged;
        }

        private static void SceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name == "MainMenu")
            {
                var session = EnsureSession();
                RestartScene = TerminalShipIntro.ShipScene;
                session.waitingForIntro = true;
                session.introShipLoaded = false;
                session.failurePending = false;
                session.game.ReturnToBoot();
                session.events.Suspended = true;
            }
            else if (IsSurveyScene(scene.name))
            {
                // An additive surface can be visible through the hull windows before landing.
                if (mode == LoadSceneMode.Additive && scene.name != TerminalShipIntro.ShipScene) return;
                var session = EnsureSession();
                // MainMenu loads the ship early so it can use the master computer.
                // That does not start the run. Begin Survey and the handoff do that.
                if (scene.name == TerminalShipIntro.ShipScene && session.waitingForIntro && !session.introShipLoaded)
                {
                    session.introShipLoaded = true;
                    return;
                }
                session.waitingForIntro = false;
                // Landing adds a planet to the running ship. Restart still needs that ship and player.
                if (mode != LoadSceneMode.Additive) RestartScene = scene.name;
                if (session.game.Phase == GameManager.GamePhase.Boot ||
                    session.game.Phase == GameManager.GamePhase.Ending)
                    StartNewRun();
                ShipReady();
                if (scene.name != TerminalShipIntro.ShipScene) session.game.EnterPlanetaryExploration();
                else session.game.ReturnToSystemExploration();
            }
            else if (scene.name == "GameOverScene" || scene.name == "VictoryScene")
            {
                EndRun();
            }
        }

        private static void ActiveSceneChanged(Scene previous, Scene next)
        {
            if (next.name == TerminalShipIntro.ShipScene && instance != null && !instance.waitingForIntro)
                instance.game.ReturnToSystemExploration();
        }

        public static void StartNewRun()
        {
            var session = EnsureSession();
            session.failurePending = false;
            session.events.Suspended = true;
            SurveyReceipt.Clear();
            session.game.ReturnToBoot();
            // StartNewRun resets resources. Its RunStarted event clears event history.
            session.sceneAlreadyLoading = true;
            session.game.StartNewRun();
            session.sceneAlreadyLoading = false;
        }

        private void LoadSystem(int systemNumber)
        {
            // The intro already loaded the ship; restart already has a scene transition.
            if (waitingForIntro || sceneAlreadyLoading || TerminalTransition.IsActive) return;
            TerminalTransition.LoadScene(TerminalShipIntro.ShipScene);
        }

        // The live bridge reuses its scene and swaps the planet set behind the shutter.
        public static void FinishInPlaceCryosleep()
        {
            if (!instance) return;
            instance.sceneAlreadyLoading = true;
            try { instance.game.FinishCryosleepTransition(); }
            finally { instance.sceneAlreadyLoading = false; }
            ShipReady();
        }

        public static void ShipReady()
        {
            if (instance == null) return;
            instance.waitingForIntro = false;
            instance.game.NotifySystemLoaded();
            instance.RefreshEventGate();
        }

        public static void EndRun()
        {
            if (instance == null) return;
            instance.game.SetEnding();
            instance.events.Suspended = true;
        }

        private bool IsPlaying => game.Phase == GameManager.GamePhase.SystemExploration ||
            game.Phase == GameManager.GamePhase.SystemComplete ||
            game.Phase == GameManager.GamePhase.PlanetaryExploration;

        private void RefreshEventGate()
        {
            events.Suspended = !IsPlaying || TerminalPause.BlocksGameplayInput || DerelictShipEvent.PowerInterrupted;
        }

        private void QueueFailure() { failurePending = true; }
        private void HullChanged(int remaining, int maximum)
        {
            if (remaining == 0) QueueFailure();
        }

        private void Update()
        {
            RefreshEventGate();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            CheckShipTestKeys();
#endif
            if (!failurePending || events.Suspended) return;
            failurePending = false;
            if (game.Resources.HullPips == 0)
                TerminalFailure.Report("GameOverScene", "Hull breach");
        }

        private void OnDestroy()
        {
            if (game != null && game.Resources != null)
            {
                game.SystemLoadRequested -= LoadSystem;
                game.Resources.HullChanged -= HullChanged;
            }
            if (instance == this) instance = null;
        }
    }
}
