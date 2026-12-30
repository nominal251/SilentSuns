using UnityEngine;
using UnityEngine.UI;

public class StoragePiece : MonoBehaviour
{
    [Header("Piece Shape")]
    [SerializeField] private Vector2Int[] shape;
    [Tooltip("One top-down mineral scan spanning the entire footprint, with its first cell as the numbered anchor.")]
    [SerializeField] private Texture2D specimen;
    [Tooltip("Reserved tray area in canvas units. Leave empty to use the initial piece bounds.")]
    [SerializeField] private Rect trayBounds;
    [Tooltip("Optional rack space for a sideways piece. Zero keeps it in its original slot.")]
    [SerializeField] private Vector2 sidewaysSlotCenter;

    [SerializeField, Min(0)] private float sidewaysSlotWidth;

    [Header("Optional numbered guide")]
    [SerializeField] private Vector2Int correctPosition;
    [SerializeField, Range(0, 3)] private int correctQuarterTurns;

    private Vector2Int[] rotated;
    private Vector2 trayCenter, traySize;
    private float trayDepth;
    private TMPro.TMP_Text number;
    private SurveyInstrumentGraphic numberPlate;
    private Image focusLine;
    public Vector2Int[] Shape => rotated ?? shape;
    public Vector2Int CorrectPosition => correctPosition;
    public int CorrectQuarterTurns => correctQuarterTurns;
    public int QuarterTurns { get; private set; }
    internal int PlacedTurns { get; private set; }
    public bool Aligned => QuarterTurns == correctQuarterTurns;

    public Vector2Int GridOrigin { get; private set; }
    public bool isPlaced { get; private set; }
    public string SpecimenName => specimen ? specimen.name : name;
    Transform model;
    Vector3 socket, grip;
    Quaternion rest;
    bool transferring;
    RectTransform hitArea;
    public bool HasModel => model;
    internal Transform Model => model;
    internal Vector3 TraySocket => socket;
    internal Vector3 TrayCentre => hitArea.TransformPoint(trayCenter);

    internal void ShowTag(bool visible)
    {
        if (!numberPlate) return;
        numberPlate.enabled = number.enabled = visible && SilentSuns.Menu.GamePreferences.PatternCues;
        if (!visible) focusLine.enabled = false;
    }

    internal void BindModel(Transform item, Vector3 handle, Vector3 home,Quaternion orientation)
    {
        model=item;
        socket=home;
        rest=orientation;
        grip=handle;
    }

    internal void ShowTransfer(bool active)
    {
        if(!model) return;
        transferring=active;
        UpdateHandle();
    }

    // Keep the tray handle in its original pocket while the preview turns.
    void UpdateHandle()
    {
        if(!hitArea) return;
        if(model) hitArea.localRotation=!transferring ?
            Quaternion.Inverse(transform.localRotation)*Quaternion.Euler(0,0,-90*PlacedTurns) : Quaternion.identity;
        if(number) number.transform.localRotation=model && !isPlaced && !transferring ?
            Quaternion.identity : Quaternion.Inverse(transform.localRotation);
    }

    private void OnDisable()
    {
        if (!model) return;
        ShowTransfer(false);
        SeatModel();
    }

    private void SeatModel()
    {
        model.SetPositionAndRotation(isPlaced ? transform.position : socket,
            isPlaced ? Quaternion.AngleAxis(90*PlacedTurns,Vector3.up)*rest : rest);
    }

    public static Vector2Int Rotate(Vector2Int p, int turns)
    {
        for (int i = 0; i < turns; i++) p = new Vector2Int(p.y, -p.x);
        return p;
    }

    public void SetTurns(int turns)
    {
        QuarterTurns = turns & 3;
        for (int i = 0; i < shape.Length; i++) rotated[i] = Rotate(shape[i], QuarterTurns);
        transform.localRotation = Quaternion.Euler(0, 0, -90 * QuarterTurns);
        UpdateHandle();
    }

    // The rack is smaller than the bay. Keep a turned sample inside its original slot.
    public void ReturnToTray()
    {
        if(model)
        {
            transform.localScale=Vector3.one;
            ((RectTransform)transform).anchoredPosition3D=grip;
            return;
        }
        bool sideways = (QuarterTurns & 1) != 0;
        bool alternate = sideways && sidewaysSlotCenter != Vector2.zero;
        Vector2 size = sideways ? new Vector2(traySize.y, traySize.x) : traySize;
        float scale = alternate
            ? (sidewaysSlotWidth > 0 ? Mathf.Min(1, sidewaysSlotWidth / size.x) : 1)
            : Mathf.Min(1, Mathf.Min(trayBounds.width / size.x, trayBounds.height / size.y));
        transform.localScale = Vector3.one * scale;
        var center = (Vector2)(transform.localRotation * new Vector3(trayCenter.x, trayCenter.y));
        Vector2 position = (alternate ? sidewaysSlotCenter : trayBounds.center) - center * scale;
        ((RectTransform)transform).anchoredPosition3D = new Vector3(position.x, position.y, trayDepth);
    }

    public void BuildVisuals(float cellSize, float spacing, Color pieceColor, int sample, bool mirrored)
    {
        Vector3 home = ((RectTransform)transform).anchoredPosition3D;
        trayDepth = home.z;
        rotated = (Vector2Int[])shape.Clone();
        float step = cellSize + spacing;
        Vector2Int min = shape[0], max = shape[0];
        foreach (var cell in shape)
        {
            min = Vector2Int.Min(min, cell);
            max = Vector2Int.Max(max, cell);
        }
        trayCenter = (Vector2)(min + max) * (.5f * step);
        traySize = (Vector2)(max - min) * step + Vector2.one * cellSize;
        if (trayBounds.width <= 0 || trayBounds.height <= 0)
            trayBounds = new Rect((Vector2)home + trayCenter - traySize * .5f, traySize);
        ReturnToTray();

        // One continuous scan rotates with the sample. Keep the actual footprint
        // as separate hit areas so an empty corner never catches the pointer.
        if (specimen && !model)
        {
            var scan = new GameObject("Mineral scan", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            scan.texture = specimen;
            scan.raycastTarget = false;
            SurveyInstrumentPanel.Place(scan.rectTransform, transform, trayCenter.x, trayCenter.y,
                traySize.x + spacing, traySize.y + spacing);
        }

        hitArea=(RectTransform)transform;
        if(model)
        {
            hitArea=new GameObject("Grip",typeof(RectTransform)).GetComponent<RectTransform>();
            hitArea.SetParent(transform,false);
        }
        foreach (var cell in shape)
        {
            var surface = SurveyInstrumentPanel.Plate(hitArea, "PieceCell", cell.x * step, cell.y * step,
                step, step, specimen ? Color.clear : pieceColor);
            surface.raycastTarget = true;
            if (cell != shape[0]) continue;
            var anchor = surface.rectTransform;
            numberPlate = SurveyInstrumentGraphic.Fit(anchor, SurveyInstrumentGraphic.Motif.SpecimenTag,
                0, 0, cellSize * .5f, cellSize * .5f, SurveyInstrumentPanel.Well);
            number = SurveyInstrumentPanel.Label(anchor, sample.ToString(), 0, 0, cellSize, cellSize,
                cellSize * .44f, SurveyInstrumentPanel.Ink, TMPro.TextAlignmentOptions.Center);
            // Keep the active specimen identifiable without a numeric badge.
            focusLine = SurveyInstrumentPanel.Plate(anchor, "Tray focus", 0, -.32f * cellSize,
                .78f * cellSize, .10f * cellSize, SurveyInstrumentPanel.Ink);
            focusLine.enabled = false;
            ShowTag(!isPlaced);
            if (mirrored) number.transform.localScale = new Vector3(-1, 1, 1);
        }
    }

    public void Highlight(bool visible)
    {
        if (!numberPlate) return;
        focusLine.enabled = visible && !isPlaced && !number.enabled;
        numberPlate.color = visible ? SurveyInstrumentPanel.Ink : SurveyInstrumentPanel.Well;
        number.color = visible ? SurveyInstrumentPanel.Well : SurveyInstrumentPanel.Ink;
    }

    public void SetPlacement(Vector2Int origin, bool placed)
    {
        GridOrigin = origin;
        isPlaced = placed;
        PlacedTurns = placed ? QuarterTurns : 0;
        ShowTag(!placed);
        if(!model)return;
        UpdateHandle();
        SeatModel();
    }
}
