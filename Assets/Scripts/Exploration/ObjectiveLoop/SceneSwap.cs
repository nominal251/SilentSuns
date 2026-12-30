using UnityEngine;
using UnityEngine.SceneManagement;

public static class SceneSwap
{
    //Variables for loading the scene in
    public static Vector3 SurfaceOffset = Vector3.zero;
    public static bool OnSurface { get; private set; }
    public static bool IsBusy { get; private set; }
    public static bool Approaching => approaching != null;
    public static bool IsIdle => !OnSurface && !IsBusy;
    public static Scene SurfaceScene => surfaceScene;

    public static event System.Action SurfaceEntered;
    public static event System.Action ReturnedToShip;

    private static Scene shipScene;
    private static Scene surfaceScene;
    private static string approaching;
    private static readonly System.Collections.Generic.List<Behaviour> waitingForLanding = new();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetState()
    {
        OnSurface = false;
        IsBusy = false;
        approaching = null;
        waitingForLanding.Clear();
        SceneManager.sceneLoaded -= StageLanding;
        SceneManager.sceneLoaded += StageLanding;
        SceneManager.sceneUnloaded -= SceneUnloaded;
        SceneManager.sceneUnloaded += SceneUnloaded;
    }

    private static void SceneUnloaded(Scene scene)
    {
        if (scene == shipScene && approaching != null)
        {
            approaching = null;
            waitingForLanding.Clear();
            IsBusy = false;
        }
        // Restart or main menu can unload the planet without using the launch button.
        if (scene != surfaceScene) return;
        OnSurface = false;
        IsBusy = false;
        surfaceScene = default;
        waitingForLanding.Clear();
        approaching = null;
    }

    public static void GoToSurface(string sceneName)
    {
        LoadSurface(sceneName, false);
    }

    internal static AsyncOperation PrepareLanding(string sceneName) => LoadSurface(sceneName, true);

    private static AsyncOperation LoadSurface(string sceneName, bool inFlight)
    {
        if (!IsIdle) return null;

        if (string.IsNullOrEmpty(sceneName) || !Application.CanStreamedLevelBeLoaded(sceneName))
        {
            Debug.LogError($"SceneSwap: '{sceneName}' is empty or not in Build Settings.");
            return null;
        }

        IsBusy = true;
        shipScene = SceneManager.GetActiveScene();

        if (inFlight) approaching = sceneName;
        var shipCamera = Camera.main;
        void KeepShipView(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Additive || scene.name != sceneName) return;
            SceneManager.sceneLoaded -= KeepShipView;
            // Keep standalone surface cameras available when opening a planet by itself.
            if (shipCamera && shipCamera.isActiveAndEnabled &&
                shipCamera.gameObject.scene == shipScene &&
                shipCamera.TryGetComponent<AudioListener>(out var shipListener) && shipListener.isActiveAndEnabled)
            {
                foreach (var root in scene.GetRootGameObjects())
                {
                    if (!root.activeInHierarchy || !root.CompareTag("MainCamera") ||
                        !root.TryGetComponent<Camera>(out var camera) || camera.targetTexture ||
                        !root.TryGetComponent<AudioListener>(out var listener)) continue;
                    listener.enabled = false;
                    camera.enabled = false;
                }
            }
        }
        SceneManager.sceneLoaded += KeepShipView;
        var origin = shipScene;
        AsyncOperation load = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Additive);
        if (load == null)
        {
            SceneManager.sceneLoaded -= KeepShipView;
            IsBusy = false;
            approaching = null;
            return null;
        }
        if (!inFlight) load.completed += _ =>
        {
            if (!origin.isLoaded || origin != shipScene) return;
            surfaceScene = SceneManager.GetSceneByName(sceneName);
            ApplySurfaceOffset();
            TouchDown();
        };
        return load;
    }

    // SceneLoaded runs before Start. Let the ground render, but don't spawn
    // enemies or test the oxygen connector against the still-airborne hull.
    private static void StageLanding(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Additive || scene.name != approaching) return;
        surfaceScene = scene;
        ApplySurfaceOffset();
        foreach (var root in scene.GetRootGameObjects())
            foreach (var b in root.GetComponentsInChildren<MonoBehaviour>(true))
                if ((b is ResetOxygen || b is EnemySpawner || b is ObjectiveSystem) && b.enabled)
                {
                    b.enabled = false;
                    waitingForLanding.Add(b);
                }
        // Use the destination's sky, sunlight and haze as soon as the ground is visible.
        SceneManager.SetActiveScene(scene);
    }

    // Discard the staged planet without starting objectives or firing launch rewards.
    internal static AsyncOperation AbortLanding()
    {
        if (!Approaching || !surfaceScene.isLoaded || OnSurface) return null;
        SceneManager.SetActiveScene(shipScene);
        foreach (var root in surfaceScene.GetRootGameObjects()) root.SetActive(false);
        waitingForLanding.Clear();
        return SceneManager.UnloadSceneAsync(surfaceScene);
    }

    internal static void TouchDown()
    {
        if (!IsBusy || !surfaceScene.isLoaded) return;
        approaching = null;
        if (SceneManager.GetActiveScene() != surfaceScene) SceneManager.SetActiveScene(surfaceScene);
        OnSurface = true;
        IsBusy = false;
        SilentSuns.Menu.TerminalGameSession.Manager?.EnterPlanetaryExploration();
        foreach (var b in waitingForLanding) if (b) b.enabled = true;
        waitingForLanding.Clear();
        SurfaceEntered?.Invoke();
    }

    private static void ApplySurfaceOffset()
    {
        if (SurfaceOffset == Vector3.zero)
            return;

        foreach (GameObject root in surfaceScene.GetRootGameObjects())
            root.transform.position += SurfaceOffset;
        Physics.SyncTransforms();
    }

    //Same as ReturnToShip; the string keeps ship scene
    public static void ReturnToSpace() => ReturnToShip();
    public static void ReturnToSpace(string surfaceSceneName) => ReturnToShip();

    //Unloads the surface scene and hands control back to the ship.
    public static void ReturnToShip()
    {
        if (IsBusy || !OnSurface)
            return;

        IsBusy = true;

        //active at the same time as the ship's player.
        foreach (GameObject root in surfaceScene.GetRootGameObjects())
            root.SetActive(false);

        SceneManager.SetActiveScene(shipScene);
        ReturnedToShip?.Invoke();

        AsyncOperation unload = SceneManager.UnloadSceneAsync(surfaceScene);
        unload.completed += _ =>
        {
            OnSurface = false;
            IsBusy = false;
        };
    }
}
