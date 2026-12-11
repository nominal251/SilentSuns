using UnityEngine;
using SilentSuns.Menu;

public class NavScreen : MonoBehaviour
{
    public Transform horizontalLine;
    public Transform verticalLine;
    public Transform reticleCenter;
    public Transform shipPos;

    [SerializeField] private TMPro.TMP_Text coordinates;
    private SpriteRenderer courseLine;
    private bool plotted, stopped;
    private bool isMoving = false;
    private bool startWasPressed;

    [SerializeField] private AudioClip steeringClip;
    private AudioSource steeringAudio;
    private float steeringHoldTime;
    private const float SteeringVolume = .43f;

    public Button leftButton;
    public Button rightButton;
    public Button upButton;
    public Button downButton;

    public Button startButton;
    public Button stopButton;

    public float reticleMoveSpeed = 5f;
    public float shipMoveSpeed = 1f;

    public float movingOpacity = 0.25f;
    public float normalOpacity = 1f;

    private Renderer horizontalRenderer;
    private Renderer verticalRenderer;

    void Awake()
    {
        horizontalRenderer = horizontalLine.GetComponent<Renderer>();
        verticalRenderer = verticalLine.GetComponent<Renderer>();
        if (steeringClip != null)
        {
            steeringAudio = ShipPanelAudio.CreateEmitter(upButton);
            steeringAudio.clip = steeringClip;
            steeringAudio.loop = true;
            steeringAudio.volume = 0f;
        }
    }

    private void Start()
    {
        foreach (var arrow in new[] { leftButton, rightButton, upButton, downButton })
            if (arrow) arrow.SetConsoleAvailability(() => !isMoving, "STOP TO STEER");
        if (!(verticalRenderer is SpriteRenderer template) || !template.sprite) return;
        courseLine = PlotStroke("Course track", template, new Color(.46f,.72f,.8f), transform);
        courseLine.enabled = false;
        var ring = reticleCenter;
        const float radius = .24f;
        Vector2[] corners = {Vector2.up, Vector2.right, Vector2.down, Vector2.left};
        for (int i = 0; i < corners.Length; i++)
        {
            var edge = PlotStroke("Destination edge", template, new Color(.93f,.81f,.55f), ring);
            Stroke(edge, ring.position + (Vector3)(radius * corners[i]),
                ring.position + (Vector3)(radius * corners[(i + 1) % 4]), .055f);
        }
    }

    private static SpriteRenderer PlotStroke(string name, SpriteRenderer template, Color color, Transform mount)
    {
        var go = new GameObject(name);
        go.layer = template.gameObject.layer;
        go.transform.SetParent(mount, false);
        var renderer = go.AddComponent<SpriteRenderer>();
        renderer.sprite = template.sprite;
        renderer.sharedMaterial = template.sharedMaterial;
        renderer.sortingLayerID = template.sortingLayerID;
        renderer.sortingOrder = template.sortingOrder + 1;
        renderer.color = color;
        return renderer;
    }

    private static void Stroke(SpriteRenderer renderer, Vector3 from, Vector3 to, float width)
    {
        var t = renderer.transform;
        Vector3 a = t.parent.InverseTransformPoint(from);
        Vector3 b = t.parent.InverseTransformPoint(to);
        var delta = (Vector2)(b - a);
        t.localPosition = (a + b) * .5f;
        t.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(delta.y,delta.x) * Mathf.Rad2Deg);
        var size = renderer.sprite.bounds.size;
        t.localScale = new Vector3(delta.magnitude / size.x, width / size.y, 1f);
    }

    void Update()
    {
        bool pressed = startButton.activated;
        bool started = pressed && !startWasPressed;
        startWasPressed = pressed;
        bool steering = (leftButton.activated != rightButton.activated) || (upButton.activated != downButton.activated);
        UpdateSteeringAudio(steering && !isMoving && !pressed && !DerelictShipEvent.PowerInterrupted
            && !TerminalPause.BlocksGameplayInput && (!TerminalToolInput.BlocksInput || TerminalToolInput.CurrentTool is ShipInstrumentStation) && Time.timeScale > 0f);
        if (DerelictShipEvent.PowerInterrupted) return;
        if (started)
        {
            plotted = true;
            stopped = false;
            isMoving = true;
            if (SilentSuns.Menu.DerelictShipEvent.TryStartNavigation(transform)) return;
        }

        // horizontal line up/down
        if (steering && !isMoving) { plotted = false; stopped = false; }

        if (upButton.activated && !isMoving)
            horizontalLine.position += Vector3.up * reticleMoveSpeed * Time.deltaTime;

        if (downButton.activated && !isMoving)
            horizontalLine.position += Vector3.down * reticleMoveSpeed * Time.deltaTime;

        // vertical line left/right
        if (leftButton.activated && !isMoving)
            verticalLine.position += Vector3.left * reticleMoveSpeed * Time.deltaTime;

        if (rightButton.activated && !isMoving)
            verticalLine.position += Vector3.right * reticleMoveSpeed * Time.deltaTime;

        // central dot position
        reticleCenter.position = new Vector3(
            verticalLine.position.x,
            horizontalLine.position.y,
            reticleCenter.position.z
        );

        if (startButton.activated)
        {
            isMoving = true;
        }

        if (stopButton.activated)
        {
            if (isMoving) stopped = true;
            isMoving = false;
        }

        // change line opacity
        Color horizontalColor = horizontalRenderer.material.color;
        horizontalColor.a = isMoving ? movingOpacity : normalOpacity;
        horizontalRenderer.material.color = horizontalColor;

        Color verticalColor = verticalRenderer.material.color;
        verticalColor.a = isMoving ? movingOpacity : normalOpacity;
        verticalRenderer.material.color = verticalColor;

        if (isMoving)
        {
            Vector3 targetPosition = new Vector3(
                reticleCenter.position.x,
                reticleCenter.position.y,
                shipPos.position.z
            );

            shipPos.position = Vector3.MoveTowards(
                shipPos.position,
                targetPosition,
                shipMoveSpeed * Time.deltaTime
            );

            if (Mathf.Approximately(shipPos.position.x, targetPosition.x) &&
                Mathf.Approximately(shipPos.position.y, targetPosition.y))
            {
                isMoving = false;
            }
        }
        Vector2 ship = shipPos.position;
        Vector2 dest = reticleCenter.position;
        float remaining = Vector2.Distance(ship, dest);
        if (courseLine)
        {
            courseLine.enabled = plotted && remaining > .06f;
            if (courseLine.enabled) Stroke(courseLine, shipPos.position, reticleCenter.position, .045f);
        }
        if (coordinates)
        {
            string state = isMoving ? "IN TRANSIT" : stopped ? "STOPPED" : plotted ? "ARRIVED" : "PLOT COURSE";
            bool steeringLocked = isMoving && (leftButton.ShowingRejection || rightButton.ShowingRejection ||
                upButton.ShowingRejection || downButton.ShowingRejection);
            if (steeringLocked) coordinates.text = "IN TRANSIT - STOP TO STEER";
            else coordinates.SetText(state + "   {0:1} TO GO", remaining);
        }
    }
    private void UpdateSteeringAudio(bool steering)
    {
        if (steeringAudio == null) return;
        steeringHoldTime = steering ? steeringHoldTime + Time.deltaTime : 0f;
        bool sustained = steeringHoldTime >= .185f;
        float fadeTime = sustained ? .24f : .16f;
        steeringAudio.volume = Mathf.MoveTowards(steeringAudio.volume, sustained ? SteeringVolume : 0f,
            SteeringVolume * Time.unscaledDeltaTime / fadeTime);
        if (sustained && !steeringAudio.isPlaying) steeringAudio.Play();
        else if (!sustained && steeringAudio.volume == 0f && steeringAudio.isPlaying) steeringAudio.Stop();
    }

    private void OnDisable()
    {
        steeringHoldTime = 0f;
        if (steeringAudio == null) return;
        steeringAudio.Stop();
        steeringAudio.volume = 0f;
    }
}
