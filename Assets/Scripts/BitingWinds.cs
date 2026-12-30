using UnityEngine;
using UnityEngine.SceneManagement;

public class BitingWinds : MonoBehaviour
{
    [SerializeField] private GameObject player;
    [SerializeField] private AreaHeater heaterPrefab;
    [SerializeField] private Vector3 heaterOffset = new Vector3(9,0,-7);
    [SerializeField] private float windAngle;
    [SerializeField] private float maxCoverDistance = 25f;
    [SerializeField] private float tickInterval = 5f;
    [SerializeField] private int stacksPerTick = 1;
    [SerializeField, Min(1)] private float stormExposureMultiplier = 1.5f;
    private WeatherIntensityDriver weather;
    private BodyTemp suit;
    private PlayerMovement movement;
    private Vector3 upwind;
    private float untilTick;
    private float retryAt;

    private void Start()
    {
        untilTick=tickInterval;
        foreach (var root in gameObject.scene.GetRootGameObjects())
            if ((weather = root.GetComponentInChildren<WeatherIntensityDriver>())) break;
        upwind=Quaternion.Euler(0,windAngle,0)*Vector3.back;
        if(heaterPrefab)
        {
            var heater=Instantiate(heaterPrefab,transform.position+heaterOffset,Quaternion.identity);
            SceneManager.MoveGameObjectToScene(heater.gameObject,gameObject.scene);
            heater.BuildHousing();
        }
    }

    private void FixedUpdate()
    {
        if (!suit)
        {
            if(Time.time < retryAt) return;
            retryAt=Time.time+.5f;
            movement=player ? player.GetComponent<PlayerMovement>() : FindFirstObjectByType<PlayerMovement>();
            if(!movement && !player) return;
            if (movement && movement.gameObject.scene != gameObject.scene)
            {
                // The standalone ice showcase camera must yield to the landed player's camera.
                foreach(var root in gameObject.scene.GetRootGameObjects())
                foreach(var camera in root.GetComponentsInChildren<Camera>())
                    if(camera.CompareTag("MainCamera"))
                    {
                        camera.enabled=false;
                        if(camera.TryGetComponent<AudioListener>(out var listener)) listener.enabled=false;
                    }
            }
            var owner=player ? player : movement.gameObject;
            if(!owner.TryGetComponent(out suit)) suit=owner.AddComponent<BodyTemp>();
        }
        if ((movement && !movement.IsOnFoot) || gameObject.scene != SceneManager.GetActiveScene())
        {
            suit.LeaveWeather(); untilTick=tickInterval; return;
        }
        if(SilentSuns.Menu.TerminalPause.BlocksGameplayInput) return;
        // Cast toward the wind source from inside the suit. Unity ignores the enclosing collider.
        var origin=suit.transform.position+Vector3.up*.35f;
        bool cover=Physics.Raycast(origin,upwind,out var hit,maxCoverDistance,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)
            && !hit.transform.IsChildOf(suit.transform);
        suit.SetExposure(!cover);
        if(cover || suit.IsWarming) { untilTick=tickInterval; return; }
        float rate = weather && weather.isActiveAndEnabled ? Mathf.Lerp(1,stormExposureMultiplier,weather.Intensity) : 1;
        untilTick-=Time.fixedDeltaTime*rate;
        if(untilTick<=0) { untilTick=Mathf.Max(.1f,tickInterval); suit.changeColdStacks(stacksPerTick); }
    }
    private void OnDisable() { if(suit) suit.LeaveWeather(); }
}