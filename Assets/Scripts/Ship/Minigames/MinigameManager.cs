using UnityEngine;

[DefaultExecutionOrder(300)]
public class MinigameManager : MonoBehaviour
{
    [SerializeField, Range(10,20)] private float scanSeconds=12;
    [SerializeField] private GameObject researchStation;
    private SurveyScan site, deployed;
    private Transform tripod, keyboard;
    private Vector3 hinge;
    private float openAngle;

    // Keep the original FBX pivot intact. Its two connectors define the real fold.
    private void SetLid(float angle)
    {
        if (!keyboard) return;
        keyboard.RotateAround(tripod.TransformPoint(hinge), tripod.right, angle - openAngle);
        openAngle=angle;
    }

    // The instrument travels with the player. Each site retains its own reading.
    public Transform Unpack(SurveyScan next)
    {
        if (!researchStation) return null; // Calibration scenes have a bench instead.
        if (!tripod)
        {
            tripod = Instantiate(researchStation, transform).transform;
            tripod.name = "Survey tripod";
            tripod.localScale = Vector3.one * .32f;
            var glass = tripod.Find("Monitor/Screen")?.GetComponent<Renderer>();
            if (glass)
            {
                var properties = new MaterialPropertyBlock();
                properties.SetColor("_BaseColor", SilentSuns.Menu.TerminalUI.Dark);
                properties.SetColor("_Color", SilentSuns.Menu.TerminalUI.Dark);
                glass.SetPropertyBlock(properties);
            }
            keyboard = tripod.Find("Keyboard");
            var meshes = tripod.GetComponentsInChildren<Renderer>(true);
            var left = System.Array.Find(meshes, part => part.name == "Connector1");
            var right = System.Array.Find(meshes, part => part.name == "Connector2");
            if (keyboard && left && right)
            {
                hinge=tripod.InverseTransformPoint((left.bounds.center + right.bounds.center) * .5f);
            }
        }
        if (deployed && deployed != next) deployed.Stow();
        deployed = next;
        SetLid(next.State == SurveyScan.Phase.Idle ? 0 : 90);
        tripod.gameObject.SetActive(true);
        return tripod;
    }

    public void Pack(SurveyScan previous)
    {
        if (previous != deployed || !tripod) return;
        tripod.gameObject.SetActive(false);
        deployed = null;
    }
    private IMinigame currentMinigame;

    private void Start()
    {
        if (!researchStation) return;
        if (gameObject.scene.name=="AcidSprings") FieldWorkstation.Install(this);
        var tiles = Terrain.activeTerrains;
        foreach(var station in GetComponentsInChildren<Objective>(true))
        {
            if (!(station is IMinigame) || !station.TryGetComponent<BoxCollider>(out var zone) || !zone.isTrigger) continue;
            // Acheron spans multiple terrain tiles. Sampling the first active
            // terrain clamps points on distant tiles to the wrong edge.
            Vector3 pos = station.transform.position;
            TerrainCollider ground = null;
            foreach (var tile in tiles)
            {
                if (tile.gameObject.scene != gameObject.scene || !tile.TryGetComponent(out TerrainCollider surface)) continue;
                Bounds bounds = surface.bounds;
                var ray = new Ray(new Vector3(pos.x, bounds.max.y + 1, pos.z), Vector3.down);
                if (!surface.Raycast(ray, out var hit, bounds.size.y + 2)) continue;
                ground = surface;
                station.transform.position = hit.point;
                break;
            }
            // The storage machine is fixed site equipment. Place it with the
            // marker posts, even on a site that uses authored floor height.
            if (station is StorageMinigame storage) storage.InstallSampler(this,scanSeconds);
            if (!ground) continue;
            var size=zone.size;
            size.y=3;
            zone.size=size;
            zone.center=Vector3.up*.7f;
            if (station.transform.Find("Sphere")?.GetComponent<Renderer>() is Renderer marker)
                marker.enabled=false;
            DrillSiteMarkers.Mark(zone, ground, new Color32(77,193,180,255));
        }
    }

    // Walking past a tripod must never drag the player's camera into a test.
    public void EnterSite(Objective station, Collider body)
    {
        if (!station || !body || !(station is IMinigame)) return;
        var pilot=body.GetComponentInParent<PlayerMovement>();
        if (!pilot || !station.IsRunning || station.IsComplete) return;
        if (researchStation && station is StorageMinigame storage)
        {
            storage.Approach(pilot);
            return;
        }
        if (!station.TryGetComponent(out site)) site=station.gameObject.AddComponent<SurveyScan>();
        site.Approach(this,station,pilot,scanSeconds);
    }

    public void ExitSite(Objective station)
    {
        if (station is StorageMinigame storage && storage.Bench) storage.Bench.Depart();
        if (site && site.gameObject==station.gameObject) { site.Depart(); site=null; }
        if (station is IMinigame game) EndIfActive(game);
    }
    private Camera view;
    private float returnNear;
    private Vector3 focusFrom;
    private Quaternion rotationFrom;
    private float focusTime;
    private Transform seat;
    private RectTransform board;
    private Renderer backing, marker;
    private bool wasHidden;
    private Vector3 returnPosition;
    private Quaternion returnRotation;
    private readonly Vector3[] corners = new Vector3[4];

    public void StartMinigame(IMinigame minigame)
    {
        if (minigame == null || currentMinigame == minigame) return;
        if (minigame is StorageMinigame storage && storage.Bench && storage.Bench.State!=MineralSampler.Phase.Ready) return;
        EndCurrentMinigame();
        currentMinigame = minigame;
        if (minigame is Component owner && owner.TryGetComponent<SurveyScan>(out var cycle))
            cycle.Analyze();
        minigame.StartMinigame();
    }

    public void FrameBoard(GameObject cameraObject, Transform anchor, Component station, GameObject plate)
    {
        view = cameraObject.GetComponent<Camera>();
        if (!view) return;
        seat = anchor;
        returnNear = view.nearClipPlane;
        returnPosition = view.transform.localPosition;
        returnRotation = view.transform.localRotation;
        var canvas = plate.GetComponentInChildren<Canvas>(true);
        board = canvas ? canvas.transform as RectTransform : null;
        backing = plate.GetComponent<Renderer>();
        if (station is StorageMinigame storage && storage.Bench)
        {
            focusFrom=view.transform.position;
            rotationFrom=view.transform.rotation;
            focusTime=0;
            view.nearClipPlane=Mathf.Min(returnNear,.05f);
            storage.Bench.Frame(view);
            return;
        }
        if (deployed && deployed.gameObject == station.gameObject)
        {
            deployed.Mount(plate.transform);
            if (station is StorageMinigame || station is FieldWorkstation) view.nearClipPlane = Mathf.Min(returnNear, .05f);
        }
        // Legacy test scenes still use the station marker without a portable display.
        marker = station.transform.Find("Sphere")?.GetComponent<Renderer>();
        if (marker) { wasHidden=marker.forceRenderingOff; marker.forceRenderingOff=true; }
        Canvas.ForceUpdateCanvases();
        if (deployed && deployed.gameObject == station.gameObject)
        {
            // Mount() builds the face using the final camera axes. Start the
            // visible movement in LateUpdate, once that face has been built.
            focusFrom=view.transform.position;
            rotationFrom=view.transform.rotation;
            focusTime=0;
            deployed.Frame(view,backing);
        }
        else LateUpdate();
    }

    private void LateUpdate()
    {
        if (deployed && deployed.State!=SurveyScan.Phase.Idle && openAngle<90)
            SetLid(Mathf.MoveTowards(openAngle,90,Time.deltaTime*260f));
        if (!view || !seat) return;
        // Keep the completed board in view until Leave (or the success timer)
        // releases it. The objective finishes before the latches have closed.
        var bench=(currentMinigame as StorageMinigame)?.Bench;
        if (bench || (deployed && backing && currentMinigame is Component owner && deployed.gameObject == owner.gameObject))
        {
            if(bench) bench.Frame(view);
            else deployed.Frame(view, backing);
            if (focusTime < 1 && !SilentSuns.Menu.GamePreferences.ReducedMotion)
            {
                focusTime=Mathf.Min(1,focusTime+Time.deltaTime/.32f);
                float t=Mathf.SmoothStep(0,1,focusTime);
                view.transform.SetPositionAndRotation(Vector3.Lerp(focusFrom,view.transform.position,t),
                    Quaternion.Slerp(rotationFrom,view.transform.rotation,t));
            }
            return;
        }
        var rotation = seat.rotation;
        var origin = seat.position;
        if (board)
        {
            board.GetWorldCorners(corners);
            Quaternion inverse = Quaternion.Inverse(rotation);
            Bounds bounds = new Bounds(inverse * (corners[0] - origin), Vector3.zero);
            foreach (var corner in corners) bounds.Encapsulate(inverse * (corner - origin));
            if (backing)
            {
                Bounds mesh = backing.localBounds;
                for (int i = 0; i < 8; i++)
                {
                    var sign = new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1);
                    var corner = backing.transform.TransformPoint(mesh.center + Vector3.Scale(mesh.extents, sign));
                    bounds.Encapsulate(inverse * (corner - origin));
                }
            }
            float tangent = Mathf.Tan(view.fieldOfView * .5f * Mathf.Deg2Rad);
            float distance = Mathf.Max(bounds.extents.x / (tangent * view.aspect), bounds.extents.y / tangent) / .74f;
            origin += rotation * new Vector3(bounds.center.x, bounds.center.y, Mathf.Min(0, bounds.min.z - distance));
        }
        view.transform.SetPositionAndRotation(origin, rotation);
    }

    public void EndCurrentMinigame()
    {
        if (currentMinigame is Behaviour game && game) currentMinigame.EndMinigame();
        currentMinigame = null;
    }

    public void EndIfActive(IMinigame station)
    {
        if (station == currentMinigame) EndCurrentMinigame();
    }

    public void ReleaseView(IMinigame owner)
    {
        if (currentMinigame != owner) return;
        if (view)
        {
            view.nearClipPlane = returnNear;
            view.transform.SetLocalPositionAndRotation(returnPosition, returnRotation);
        }
        if (marker) marker.forceRenderingOff=wasHidden;
        marker=null;
        if (owner is Component module && module.TryGetComponent<SurveyScan>(out var cycle))
            cycle.LeaveAnalysis();
        view = null;
        currentMinigame = null;
    }

    private void OnDisable() => EndCurrentMinigame();
}
