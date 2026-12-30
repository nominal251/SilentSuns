using UnityEngine;
using UnityEngine.Events;

public class Button : MonoBehaviour, Interactable
{
    [SerializeField] private AudioClip pressClip;
    private AudioSource pressAudio;
    internal float ClickGain { get; set; } = 1f;

    public bool isToggle = false;
    public bool activated = false;

    public Material inactiveMat;
    public Material activeMat;

    public bool requiresEnable = false;
    private bool buttonActive;

    [Header("Events")]
    public UnityEvent onInteracted;

    private Renderer rend;
    private MaterialPropertyBlock keySurface;
    private Texture2D keyGrain, keyBacklight;
    private Vector4 wearTile;
    private bool lampPowered = true;
    private bool pressed;
    private bool highlighted;
    private Mesh depressedCap;
    private TMPro.TMP_Text[] legends;
    private Vector3[] legendRest;
    private Vector3 travel;
    private bool capDown;
    private float rejectedUntil;
    public bool ShowingRejection => Time.unscaledTime < rejectedUntil;

    public ShipInstrumentStation FocusStation { get; private set; }

    public void RegisterStation(ShipInstrumentStation station)
    {
        // A shared key can sit between two screens. Approach it through the nearest glass.
        Vector3 position = transform.position;
        if (!FocusStation || (station.transform.position - position).sqrMagnitude <
            (FocusStation.transform.position - position).sqrMagnitude) FocusStation = station;
    }

    public void FinishConsoleKey()
    {
        if (keySurface != null || !TryGetComponent(out rend)) return;
        keySurface = new MaterialPropertyBlock();
        keyGrain = Resources.Load<Texture2D>("ConsoleKeyGrain");
        keyBacklight = Resources.Load<Texture2D>("ConsoleKeySeam");
        // Keep wear stable between launches and vary adjacent keys on the same panel.
        uint pattern = 2166136261u;
        foreach (char c in name) pattern = unchecked((pattern ^ c) * 16777619u);
        float tileX = (pattern & 1) * .5f;
        float tileY = ((pattern >> 1) & 1) * .5f;
        bool mirror = ((pattern >> 8) & 1) != 0;
        wearTile = new Vector4(mirror ? -.5f : .5f, .5f, tileX + (mirror ? .5f : 0), tileY);
        var terminal = SilentSuns.Menu.TerminalUIAssets.Current;
        var printFinish = Resources.Load<Material>("ConsolePrintedInk");
        var labels = GetComponentsInChildren<TMPro.TMP_Text>(true);
        var confirm = System.Array.Find(labels, t => t.text.Trim() == "CONFIRM");
        bool centerConfirm = false;
        foreach (var print in labels)
        {
            // One confirm switch also inherits the prefab’s default left-arrow legend.
            if (confirm && print.text.Trim() == "←")
            {
                centerConfirm = true;
                print.enabled = false;
            }
            if (terminal && terminal.font)
            {
                print.font = terminal.font;
                if (printFinish)
                {
                    print.fontSharedMaterial = printFinish;
                    print.horizontalMapping = TMPro.TextureMappingOptions.Line;
                    print.verticalMapping = TMPro.TextureMappingOptions.Line;
                    var ink = print.fontMaterial;
                    ink.SetTextureScale("_FaceTex", new Vector2(wearTile.x, wearTile.y));
                    ink.SetTextureOffset("_FaceTex", new Vector2(wearTile.z, wearTile.w));
                }
                if (!print.enableAutoSizing)
                {
                    print.fontSizeMax = print.fontSize;
                    print.fontSizeMin = print.fontSize * .67f;
                    print.enableAutoSizing = true;
                }
            }
        }
        if (centerConfirm && TryGetComponent<MeshFilter>(out var cap) && cap.sharedMesh)
        {
            confirm.ForceMeshUpdate();
            var rect = confirm.rectTransform;
            var capCenter = rect.InverseTransformPoint(transform.TransformPoint(cap.sharedMesh.bounds.center));
            float delta = capCenter.y - confirm.textBounds.center.y;
            rect.position += rect.TransformVector(Vector3.up * delta);
        }
        legends = System.Array.FindAll(labels, label => label.enabled);
        if (legends.Length > 0 && rend is MeshRenderer && TryGetComponent<MeshFilter>(out var filter) &&
            filter.sharedMesh && filter.sharedMesh.isReadable)
        {
            var normal = legends[0].transform.forward;
            var toCenter = transform.TransformPoint(filter.sharedMesh.bounds.center) - legends[0].transform.position;
            travel = normal * (Mathf.Sign(Vector3.Dot(normal, toCenter)) * .0035f);
            legendRest = System.Array.ConvertAll(legends, label => label.transform.localPosition);
            var vertices = filter.sharedMesh.vertices;
            var localTravel = transform.InverseTransformVector(travel);
            for (int i = 0; i < vertices.Length; i++) vertices[i] += localTravel;
            depressedCap = new Mesh { name = "Depressed keycap positions", vertices = vertices };
            depressedCap.UploadMeshData(true);
        }
        RefreshKeyColor();
    }

    // The collision volume stays still while the printed keycap moves.
    internal Vector3 PressDirection(Vector3 forward) =>
        Vector3.Dot(travel, forward) > 0 ? travel.normalized : forward;

    internal Vector3 FingerContact(Vector3 forward)
    {
        if (!rend) return transform.position;
        if (legends != null && legends.Length > 0 && travel.sqrMagnitude > 0)
        {
            var center = rend.bounds.center;
            return center + Vector3.Project(legends[0].transform.position - center, travel);
        }
        var ray = new Ray(rend.bounds.center - forward, forward);
        return TryGetComponent<Collider>(out var key) && key.Raycast(ray, out var hit, 2f)
            ? hit.point : rend.bounds.center;
    }

    private void SetTravel(bool down)
    {
        if (!depressedCap || capDown == down) return;
        capDown = down;
        ((MeshRenderer)rend).additionalVertexStreams = down ? depressedCap : null;
        for (int i = 0; i < legends.Length; i++)
        {
            var t = legends[i].transform;
            t.localPosition = legendRest[i] + (down ? t.parent.InverseTransformVector(travel) : Vector3.zero);
        }
    }

    private void OnDestroy()
    {
        if (depressedCap) Destroy(depressedCap);
    }

    private void Start()
    {
        // Some labelled physical switches are independent of the station camera.
        if (keySurface == null && GetComponentInChildren<TMPro.TMP_Text>(true)) FinishConsoleKey();
    }

    public void SetConsoleLampPower(bool on)
    {
        lampPowered = on;
        RefreshKeyColor();
    }

    public void HighlightConsoleKey(bool selected, bool directional = false)
    {
        highlighted = selected;
        if (legends != null)
            foreach (var label in legends)
                if (directional && selected) label.fontStyle |= TMPro.FontStyles.Underline;
                else label.fontStyle &= ~TMPro.FontStyles.Underline;
        RefreshKeyColor();
    }

    private void RefreshKeyColor()
    {
        if (keySurface == null || !rend.sharedMaterial) return;
        Material surface = rend.sharedMaterial;
        rend.GetPropertyBlock(keySurface);
        if (surface.HasProperty("_BaseMap") && keyGrain)
        {
            var artwork = surface.GetTexture("_BaseMap");
            if (!artwork || artwork == Texture2D.whiteTexture)
            {
                keySurface.SetTexture("_BaseMap", keyGrain);
                keySurface.SetVector("_BaseMap_ST", wearTile);
            }
            else
            {
                keySurface.SetTexture("_BaseMap", artwork);
                Vector2 scale = surface.GetTextureScale("_BaseMap"), offset = surface.GetTextureOffset("_BaseMap");
                keySurface.SetVector("_BaseMap_ST", new Vector4(scale.x, scale.y, offset.x, offset.y));
            }
        }
        if (surface.HasProperty("_BaseColor"))
        {
            Color authored = surface.GetColor("_BaseColor");
            if (keyBacklight && surface.HasProperty("_EmissionMap"))
            {
                keySurface.SetTexture("_EmissionMap", keyBacklight);
                keySurface.SetColor("_EmissionColor", lampPowered && pressed ? Color.Lerp(authored, Color.white, .075f) * .90f : Color.black);
            }
            keySurface.SetColor("_BaseColor", highlighted ? Color.Lerp(authored, Color.black, .08f) : authored);
        }
        rend.SetPropertyBlock(keySurface);
    }
    private System.Func<bool> consoleReady;
    public string WaitingLabel { get; private set; }
    public bool CanPressOnScreen => isActiveAndEnabled && (!requiresEnable || buttonActive) &&
        (consoleReady == null || consoleReady());

    public void SetConsoleAvailability(System.Func<bool> ready, string waitingLabel)
    {
        consoleReady = ready;
        WaitingLabel = waitingLabel;
    }

    private void Awake() => rend = GetComponentInChildren<Renderer>();

    public void Interact(GameObject interactionSource)
    {
        Debug.Log($"Button '{name}' Interact called", this);

        if (!CanPressOnScreen)
        {
            rejectedUntil = Time.unscaledTime + 2.25f;
            pressed = true;
            SetTravel(true);
            RefreshKeyColor();
            PlayClick(.32f);
            return;
        }
        rejectedUntil = 0;
        SetTravel(true);

        pressed = true;
        activated = isToggle ? !activated : true;
        RefreshMat();
        PlayClick(.85f);

        if (requiresEnable)
            buttonActive = false;

        onInteracted?.Invoke();
    }

    private void PlayClick(float volume)
    {
        if (!pressClip) return;
        if (!pressAudio) pressAudio = ShipPanelAudio.CreateEmitter(this);
        pressAudio.PlayOneShot(pressClip, volume * ClickGain);
    }

    public void StopInteract()
    {
        SetTravel(false);
        pressed = false;
        if (!isToggle) activated = false;
        RefreshMat();
    }

    private void OnDisable()
    {
        if (pressed) StopInteract();
    }

    void RefreshMat()
    {
        Material mat = activated ? activeMat : inactiveMat;
        if (rend && mat) rend.sharedMaterial = mat;
        RefreshKeyColor();
    }

    public void ResetButton()
    {
        SetTravel(false);
        rejectedUntil = 0;
        pressed = false;
        activated = false;
        RefreshMat();
    }

    public void LanderDoorDown()
    {
        buttonActive = true;
        RefreshMat();
    }
}
