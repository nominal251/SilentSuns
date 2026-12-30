using SilentSuns.Menu;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;

public class GridManager : MonoBehaviour, IPointerClickHandler, IPointerMoveHandler, IPointerExitHandler
{
    [Header("Grid Settings")]
    [SerializeField] private RectTransform gridPanel;
    [SerializeField] private int gridWidth = 4;
    [SerializeField] private int gridHeight = 4;
    [SerializeField] private float cellSize = 80f;
    [SerializeField] private float spacing = 5f;

    [Header("References")]
    [SerializeField] private Canvas canvas;
    [SerializeField] private StoragePiece[] pieces;
    [SerializeField] private StorageMinigame storageMinigame;
    public StoragePiece[] Pieces => pieces;
    private bool Physical => storageMinigame && storageMinigame.Bench;
    public bool CanPick(StoragePiece piece) =>
        piece && !packing && !puzzleSolved && !dragging;

    private static readonly Color32[] MineralColors =
    {
        new Color32(89, 194, 164, 255), new Color32(235, 161, 82, 255), new Color32(96, 166, 225, 255),
        new Color32(215, 132, 155, 255), new Color32(205, 207, 96, 255), new Color32(131, 141, 178, 255)
    };

    // Tracks which piece occupies each grid cell.
    private StoragePiece[,] occupiedCells;
    private GameObject[,] slotGuides;
    private readonly System.Collections.Generic.List<TMPro.TMP_Text> slotNumbers = new();
    private bool numbered;

    private string SampleName(StoragePiece piece)
    {
        string name = piece.SpecimenName.ToUpperInvariant();
        return numbered ? $"{System.Array.IndexOf(pieces, piece) + 1}   {name}" : name;
    }

    private void RefreshCues()
    {
        if (occupiedCells == null || numbered == GamePreferences.PatternCues) return;
        numbered = GamePreferences.PatternCues;
        foreach (var label in slotNumbers) label.enabled = numbered;
        foreach (var guide in slotGuides)
            if (guide) guide.GetComponent<Image>().enabled = numbered;
        foreach (var piece in pieces) piece.ShowTag(!piece.isPlaced && piece != packing);
        storageMinigame?.ControllerLegends(padMode, selected, puzzleSolved, Physical && !focus);
        if (packing || puzzleSolved) return;
        if (focus) focus.Highlight(padMode || selected);
        if (hover.HasValue && (dragging || selected)) Preview(dragging ? dragging : selected, hover.Value);
        else if (selected) ShowSelection(selected);
        else RefreshFocus();
    }

    private StoragePiece selected, dragging;
    private bool mirrored, hasLayout;
    private Vector2Int? hover;
    private CanvasGroup draggedFace;
    private readonly System.Collections.Generic.List<RectTransform> marks = new();
    private bool puzzleSolved;
    private StoragePiece packing;

    private bool Inside(Vector2Int p) => p.x >= 0 && p.x < gridWidth && p.y >= 0 && p.y < gridHeight;

    public void Select(StoragePiece piece)
    {
        if (!CanPick(piece)) return;
        bool clear = selected == piece;
        EndPreview();
        selected = clear ? null : piece;
        if (selected && selected.isPlaced) cursor = selected.GridOrigin;
        if (Physical)
        {
            if (focus) focus.Highlight(false);
            focus = selected;
            if (focus) focus.Highlight(true);
        }
        if (selected)
        {
            ShowSelection(selected);
            ReachForSample();
        }
        else UpdateBayCount();
        storageMinigame?.ControllerLegends(padMode, selected, puzzleSolved, Physical && !focus);
    }

    private void ShowSelection(StoragePiece piece)
    {
        string sample = numbered ? $"SAMPLE {System.Array.IndexOf(pieces, piece) + 1}" :
            Physical ? SampleName(piece) : "SAMPLE";
        storageMinigame?.SetBayStatus($"PLACE {sample}");
    }

    public bool HasSelection => selected;
    internal bool MovingPackedSample => Physical && selected && selected.isPlaced;

    private bool padMode, waitForNeutral;
    private StoragePiece focus;
    private Vector2Int cursor, heldDirection;
    private float repeatAt, resetHeld;

    internal void BeginInput()
    {
        if (occupiedCells == null) return; // First activation precedes Start.
        var pad = Gamepad.current;
        padMode = pad != null && (pad.rightTrigger.isPressed ||
            (pad.lastUpdateTime > (Keyboard.current?.lastUpdateTime ?? 0) &&
             pad.lastUpdateTime >= (Mouse.current?.lastUpdateTime ?? 0)));
        cursor = new Vector2Int((gridWidth - 1) / 2, (gridHeight - 1) / 2);
        heldDirection = Vector2Int.zero;
        waitForNeutral = false;
        resetHeld = 0;
        RefreshFocus();
    }

    private void RefreshFocus()
    {
        if (packing) return;
        if (focus) focus.Highlight(false);
        if (Physical)
        {
            ClearPreview();
            if (!padMode) focus = selected;
        }
        else if (!focus) focus = System.Array.Find(pieces, p => !p.isPlaced);
        if (focus && (padMode || Physical)) focus.Highlight(true);
        storageMinigame?.ControllerLegends(padMode, selected, puzzleSolved, Physical && !focus);
        if (Physical && !puzzleSolved && !selected && !dragging)
        {
            if (padMode && focus)
            {
                if (focus.isPlaced) Preview(focus,focus.GridOrigin);
                storageMinigame.SetBayStatus(SampleName(focus));
            }
            else UpdateBayCount();
            return;
        }
        if (!padMode || puzzleSolved) return;
        if (selected) Preview(selected, cursor);
        else if (focus) ShowSelection(focus);
    }

    // Aim at the nearest sample in the requested screen direction.
    // If there is no piece beyond this one, wrap to the far edge of the tray.
    private void MoveFocus(Vector2Int step)
    {
        if (selected)
        {
            cursor += step;
            cursor.Clamp(Vector2Int.zero, new Vector2Int(gridWidth - 1, gridHeight - 1));
            Preview(selected, cursor);
            return;
        }
        if (Physical)
        {
            // Cycle all five samples, including stacked rows sharing an x or y.
            // Sort by the other axis on ties so none can be skipped.
            int Compare(StoragePiece a, StoragePiece b)
            {
                Vector2 pa = gridPanel.InverseTransformPoint(a.TrayCentre);
                Vector2 pb = gridPanel.InverseTransformPoint(b.TrayCentre);
                int sign = step.x != 0 ? step.x : step.y;
                int primary = step.x != 0 ? Mathf.RoundToInt(pa.x).CompareTo(Mathf.RoundToInt(pb.x))
                                          : Mathf.RoundToInt(pa.y).CompareTo(Mathf.RoundToInt(pb.y));
                if (primary != 0) return primary * sign;
                int other = step.x != 0 ? pa.y.CompareTo(pb.y) : pa.x.CompareTo(pb.x);
                return sign * (other != 0 ? other : System.Array.IndexOf(pieces,a).CompareTo(System.Array.IndexOf(pieces,b)));
            }
            StoragePiece nearest = null, edge = null;
            foreach (var rock in pieces)
            {
                if (!edge || (focus ? Compare(rock,edge) < 0 : Compare(rock,edge) > 0)) edge = rock;
                if (focus && Compare(rock,focus) > 0 && (!nearest || Compare(rock,nearest) < 0)) nearest = rock;
            }
            if (focus) focus.Highlight(false);
            focus = focus ? (nearest ? nearest : edge) : edge;
            RefreshFocus();
            return;
        }
        if (!focus) return;
        StoragePiece next = null;
        float best = float.PositiveInfinity;
        foreach (var piece in pieces)
        {
            if (piece == focus) continue;
            Vector2 delta = gridPanel.InverseTransformVector(piece.transform.position - focus.transform.position);
            float along = Vector2.Dot(delta, step);
            float across = Mathf.Abs(delta.x * step.y - delta.y * step.x);
            float score = (along > .01f ? along : gridPanel.rect.width * 6 + along) + across * 1.6f;
            if (score >= best) continue;
            best = score;
            next = piece;
        }
        if (!next) return;
        focus.Highlight(false);
        focus = next;
        RefreshFocus();
    }

    private void Update()
    {
        if (Time.timeScale <= 0 || SilentSuns.Menu.TerminalPause.BlocksGameplayInput ||
            SilentSuns.Menu.TerminalModal.BlocksInput || SilentSuns.Menu.TerminalBindings.Listening)
        {
            resetHeld = 0;
            return;
        }
        if (packing)
        {
            if (Gamepad.current?.buttonEast.wasPressedThisFrame == true) storageMinigame.LeaveBay();
            return;
        }
        var pad = Gamepad.current;
        var mouse = Mouse.current;
        if (padMode && (pad == null || mouse != null && (mouse.delta.ReadValue().sqrMagnitude > 4 ||
            mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame)))
        {
            padMode = false;
            resetHeld = 0;
            ClearPreview();
            RefreshFocus();
        }
        if ((selected || dragging) && Keyboard.current?.rKey.wasPressedThisFrame == true) RotateSelection();
        if (pad == null || dragging) return;
        if (puzzleSolved)
        {
            if (pad.buttonEast.wasPressedThisFrame) storageMinigame?.LeaveBay();
            return;
        }

        Vector2 axis = pad.dpad.ReadValue();
        if (axis == Vector2.zero) axis = pad.leftStick.ReadValue();
        Vector2Int step = Vector2Int.zero;
        if (axis.sqrMagnitude >= .25f)
            step = Mathf.Abs(axis.x) > Mathf.Abs(axis.y)
                ? new Vector2Int((axis.x > 0 ? 1 : -1) * (mirrored ? -1 : 1), 0)
                : new Vector2Int(0, axis.y > 0 ? 1 : -1);
        if (!padMode)
        {
            if (step == Vector2Int.zero && !pad.buttonSouth.wasPressedThisFrame && !pad.buttonEast.wasPressedThisFrame &&
                !pad.buttonWest.wasPressedThisFrame && !pad.buttonNorth.wasPressedThisFrame) return;
            padMode = true;
            if (selected) focus = selected;
            RefreshFocus();
        }

        if (pad.buttonEast.wasPressedThisFrame)
        {
            if (!selected) { storageMinigame?.LeaveBay(); return; }
            EndPreview();
            RefreshFocus();
            return;
        }
        if (pad.buttonNorth.isPressed)
        {
            if (MovingPackedSample)
            {
                if (pad.buttonNorth.wasPressedThisFrame) ReturnOrReset();
                resetHeld = 1f; // Holding unpack must not also clear the case.
                return;
            }
            float prev = resetHeld;
            resetHeld += Time.unscaledDeltaTime;
            if (prev < .8f && resetHeld >= .8f) ResetPieces();
            return;
        }
        resetHeld = 0;
        if (step == Vector2Int.zero) waitForNeutral = false;
        if (!waitForNeutral && step != Vector2Int.zero && (step != heldDirection || Time.unscaledTime >= repeatAt))
        {
            MoveFocus(step);
            repeatAt = Time.unscaledTime + (step != heldDirection ? .35f : .15f);
        }
        heldDirection = step;
        if (!focus) return;
        if (pad.buttonWest.wasPressedThisFrame) TurnPiece(focus);
        else if (pad.buttonSouth.wasPressedThisFrame)
        {
            if (!selected) Select(focus);
            else if (!TryPlacePiece(selected, cursor))
            {
                RejectDrop(selected, cursor);
                return;
            }
        }
        else return;
        RefreshFocus();
    }

    public void TurnPiece(StoragePiece piece)
    {
        if (!CanPick(piece)) return;
        if (selected != piece) Select(piece);
        RotateSelection();
    }

    public void RotateSelection()
    {
        var piece = dragging ? dragging : selected;
        if (puzzleSolved || packing) return;
        if (!piece)
        {
            storageMinigame?.SetBayStatus("SELECT A SAMPLE");
            return;
        }
        if (piece.Shape.Length > 1)
        {
            piece.SetTurns(piece.QuarterTurns + 1);
            if (!dragging && !piece.isPlaced) piece.ReturnToTray();
        }
        if (hover.HasValue) Preview(piece, hover.Value);
        else ShowSelection(piece);
    }

    public void StartDrag(StoragePiece piece)
    {
        if (Physical && focus) { focus.Highlight(false); focus = null; }
        if (piece != selected) EndPreview();
        selected = null;
        ClearPreview();
        dragging = piece;
        ReachForSample();
        piece.ShowTransfer(true);
        piece.transform.localScale = Vector3.one;
        draggedFace = piece.GetComponent<CanvasGroup>();
        if (!draggedFace) draggedFace = piece.gameObject.AddComponent<CanvasGroup>();
        draggedFace.alpha = .48f;
    }

    public void EndPreview()
    {
        var active = dragging ? dragging : selected;
        if (active && active.isPlaced && active != packing)
            active.SetTurns(active.PlacedTurns);
        if(dragging) dragging.ShowTransfer(false);
        selected = null;
        dragging = null;
        if (draggedFace) draggedFace.alpha = 1;
        draggedFace = null;
        ClearPreview();
    }

    private void ClearPreview()
    {
        hover = null;
        foreach (var mark in marks) mark.gameObject.SetActive(false);
    }

    private string PlacementIssue(StoragePiece piece, Vector2Int origin)
    {
        foreach (var offset in piece.Shape)
        {
            var p = origin + offset;
            if (!Inside(p)) return Physical ? "OUTSIDE CASE" : "OUTSIDE TRAY";
            if (occupiedCells[p.x,p.y] && occupiedCells[p.x,p.y] != piece) return "SLOT OCCUPIED";
        }
        return null;
    }

    public void Preview(StoragePiece piece, Vector2Int origin)
    {
        ClearPreview();
        hover = origin;
        string issue = PlacementIssue(piece, origin);
        for (int i = 0; i < piece.Shape.Length; i++)
        {
            if (marks.Count <= i)
            {
                var mark = SurveyInstrumentPanel.Plate(gridPanel, "Placement footprint", 0, 0, cellSize, cellSize, Color.clear);
                float e = cellSize * .46f;
                foreach (float side in new[]{-e,e})
                {
                    SurveyInstrumentPanel.Plate(mark.transform, "Edge", side, 0, 3, 2*e, Color.white);
                    SurveyInstrumentPanel.Plate(mark.transform, "Edge", 0, side, 2*e, 3, Color.white);
                }
                var hatches=SurveyInstrumentPanel.Plate(mark.transform,"Blocked cell",0,0,cellSize,cellSize,Color.clear);
                for(int stripe=-1;stripe<=1;stripe++)
                    SurveyInstrumentPanel.Plate(hatches.transform,"Hatch",stripe*cellSize*.21f,0,3,cellSize*.47f,SurveyInstrumentPanel.Amber).rectTransform.localRotation=Quaternion.Euler(0,0,-27);
                // Draw the placement marks over samples, while pointer events still reach the grid.
                var overlay = mark.gameObject.AddComponent<Canvas>();
                overlay.overrideSorting = true;
                overlay.sortingLayerID = canvas.sortingLayerID;
                overlay.sortingOrder = canvas.sortingOrder + 1;
                marks.Add(mark.rectTransform);
            }
            var pos = origin + piece.Shape[i];
            var marker = marks[i];
            marker.anchoredPosition = GetCellLocalPosition(pos);
            // Keep the preview inside the bay, clear of the station controls.
            if (!Inside(pos)) continue;
            marker.gameObject.SetActive(true);
            bool blocked = issue != null;
            if (Physical)
            {
                Color tint = blocked ? SurveyInstrumentPanel.Amber : SurveyInstrumentPanel.Signal;
                tint.a = .18f;
                marker.GetComponent<Image>().color = tint;
            }
            for(int edge=0;edge<4;edge++) marker.GetChild(edge).GetComponent<Image>().color = blocked ? SurveyInstrumentPanel.Amber : SurveyInstrumentPanel.Signal;
            marker.GetChild(4).gameObject.SetActive(blocked);
        }
        storageMinigame?.SetBayStatus(Physical ? $"{SampleName(piece)}   {issue ?? "FITS HERE"}" : issue ?? "FITS HERE");
    }

    public void PointAt(PointerEventData e, bool place)
    {
        if (padMode || !selected || !RectTransformUtility.ScreenPointToWorldPointInRectangle(gridPanel,e.position,e.pressEventCamera ?? e.enterEventCamera,out var world)) return;
        TryGetGridOrigin(world,out var origin);
        Preview(selected,origin);
        if (!place) return;
        if (!TryPlacePiece(selected,origin)) RejectDrop(selected, origin);
    }

    public void OnPointerMove(PointerEventData e) => PointAt(e,false);
    public void OnPointerClick(PointerEventData e)
    {
        if (e.button == PointerEventData.InputButton.Left) PointAt(e, true);
        if (e.button == PointerEventData.InputButton.Right) RotateSelection();
    }
    public void OnPointerExit(PointerEventData e) { if(selected && !padMode) ClearPreview(); }
    private void OnEnable()
    {
        GamePreferences.Changed += RefreshCues;
        RefreshCues();
        if (occupiedCells == null) return;
        foreach (var piece in pieces)
            if (piece.isPlaced) piece.transform.localScale = Vector3.one;
        UpdateBayCount();
    }

    private void OnDisable()
    {
        GamePreferences.Changed -= RefreshCues;
        StopReach();
        if (packing)
        {
            StopAllCoroutines();
            if (!packing.isPlaced)
            {
                packing.SetPlacement(Vector2Int.zero,false);
                packing.ReturnToTray();
            }
            else packing.SetTurns(packing.PlacedTurns);
            packing=null;
        }
        if (focus) focus.Highlight(false);
        if (Physical) focus = null;
        EndPreview();
    }

    private float CellStep => cellSize + spacing;

    private void Start()
    {
        gridPanel = GetComponent<RectTransform>();
        canvas = GetComponentInParent<Canvas>();

        occupiedCells = new StoragePiece[gridWidth, gridHeight];
        slotGuides = new GameObject[gridWidth, gridHeight];

        // Early test boards predate the authored solution and use all-zero coordinates.
        hasLayout = System.Array.Exists(pieces, piece => piece.CorrectPosition != Vector2Int.zero);
        var eye = canvas.worldCamera ? canvas.worldCamera : Camera.main;
        mirrored = eye && Vector3.Dot(canvas.transform.right, eye.transform.right) < 0;

        numbered = GamePreferences.PatternCues;
        CreateGrid();

        // Initialize all pieces.
        for (int i = 0; i < pieces.Length; i++)
        {
            var piece = pieces[i];
            piece.BuildVisuals(cellSize, spacing, MineralColors[i % MineralColors.Length], i + 1, mirrored);

            PieceDragHandler dragHandler =
                piece.GetComponent<PieceDragHandler>();

            dragHandler.Initialize(
                this,
                canvas.GetComponent<RectTransform>()
            );
        }
        BeginInput();
    }

    private void CreateGrid()
    {
        for (int x = 0; x < gridWidth; x++)
        {
            for (int y = 0; y < gridHeight; y++)
            {
                GameObject cell = new GameObject(
                    "GridCell",
                    typeof(RectTransform),
                    typeof(Image)
                );

                cell.transform.SetParent(gridPanel, false);

                RectTransform rect =
                    cell.GetComponent<RectTransform>();

                rect.anchorMin = new Vector2(0.5f, 0.5f);
                rect.anchorMax = new Vector2(0.5f, 0.5f);
                rect.pivot = new Vector2(0.5f, 0.5f);

                rect.sizeDelta = new Vector2(cellSize, cellSize);

                rect.anchoredPosition = GetCellLocalPosition(
                    new Vector2Int(x, y)
                );

                Image image = cell.GetComponent<Image>();
                image.color = SurveyInstrumentPanel.Face;
                SurveyInstrumentGraphic.Fit(rect, SurveyInstrumentGraphic.Motif.Socket, 0, 0, cellSize, cellSize, SurveyInstrumentPanel.Face);

                if (hasLayout)
                    DrawSlot(rect, new Vector2Int(x, y));

                // Empty cells receive the second click when placing selected samples.
                image.raycastTarget = true;
            }
        }
    }

    private void DrawSlot(RectTransform rect, Vector2Int pos)
    {
        for (int i = 0; i < pieces.Length; i++)
        {
            var piece = pieces[i];
            foreach (var offset in piece.Shape)
            {
                if (pos != piece.CorrectPosition + StoragePiece.Rotate(offset, piece.CorrectQuarterTurns)) continue;
                var tint = MineralColors[i % MineralColors.Length];
                var stripe = SurveyInstrumentPanel.Plate(rect, "Slot guide", 0, -cellSize * .36f, cellSize * .65f, 4, tint);
                slotGuides[pos.x, pos.y] = stripe.gameObject;
                stripe.enabled = numbered;
                if (pos == piece.CorrectPosition)
                {
                    var number = SurveyInstrumentPanel.Label(stripe.transform, (i + 1).ToString(), 0, cellSize * .36f, cellSize, cellSize,
                        cellSize * .52f, SurveyInstrumentPanel.Ink, TMPro.TextAlignmentOptions.Center);
                    slotNumbers.Add(number);
                    number.enabled = numbered;
                    if (mirrored) number.transform.localScale = new Vector3(-1, 1, 1);
                }
                return;
            }
        }
    }

    private Vector2 GetCellLocalPosition(Vector2Int position)
    {
        float startX = -gridPanel.rect.width / 2f + cellSize / 2f;
        float startY = -gridPanel.rect.height / 2f + cellSize / 2f;

        return new Vector2(
            startX + position.x * CellStep,
            startY + position.y * CellStep
        );
    }

    private Vector3 GetCellWorldPosition(Vector2Int position)
    {
        Vector2 localPosition = GetCellLocalPosition(position);

        return gridPanel.TransformPoint(localPosition);
    }

    // Converts a piece's world position into a grid coordinate.
    public bool TryGetGridOrigin(
        Vector3 worldPosition,
        out Vector2Int origin)
    {
        Vector3 localPosition =
            gridPanel.InverseTransformPoint(worldPosition);

        float startX = -gridPanel.rect.width / 2f + cellSize / 2f;
        float startY = -gridPanel.rect.height / 2f + cellSize / 2f;

        int x = Mathf.RoundToInt(
            (localPosition.x - startX) / CellStep
        );

        int y = Mathf.RoundToInt(
            (localPosition.y - startY) / CellStep
        );

        origin = new Vector2Int(x, y);

        return true;
    }

    public bool CanPlacePiece(StoragePiece piece, Vector2Int origin) =>
        !puzzleSolved && !packing && piece && (!piece.isPlaced || piece == selected || piece == dragging) &&
        System.Array.IndexOf(pieces, piece) >= 0 &&
        PlacementIssue(piece, origin) == null;

    // Places a piece into the grid.
    public bool TryPlacePiece(
        StoragePiece piece,
        Vector2Int origin)
    {
        if (!CanPlacePiece(piece, origin))
            return false;

        if (Physical && piece.HasModel)
        {
            StartTransfer(piece,origin);
        }
        else Commit(piece, origin);
        return true;
    }

    internal void ReturnOrReset()
    {
        if (packing || dragging || puzzleSolved) return;
        if (!MovingPackedSample) { ResetPieces(); return; }
        selected.SetTurns(0);
        StartTransfer(selected,null);
    }

    private void StartTransfer(StoragePiece piece, Vector2Int? origin)
    {
        packing = piece;
        waitForNeutral = padMode;
        if (focus) focus.Highlight(false);
        focus = null;
        EndPreview();
        if (!piece.isPlaced) piece.ReturnToTray();
        piece.ShowTag(false);
        storageMinigame.SetBayStatus(piece.SpecimenName.ToUpperInvariant());
        packOrigin = origin;
        ReachForSample();
    }

    private Coroutine reach;
    private Vector2Int? packOrigin;
    private StoragePiece Requested => packing ? packing : dragging ? dragging : selected;

    // One glove handles clicks, dragging and controller input. If the player
    // changes their mind, return the previous sample before taking the new one.
    private void ReachForSample()
    {
        if (Physical && Requested && Requested.HasModel && reach == null)
            reach = StartCoroutine(HandleSamples());
    }

    private System.Collections.IEnumerator HandleSamples()
    {
        while (Requested)
        {
            var piece = Requested;
            Vector3? Aim() => Requested == piece && hover.HasValue && Inside(hover.Value)
                ? GetCellWorldPosition(hover.Value) : (Vector3?)null;
            Vector3? Destination() => packing != piece ? (Vector3?)null :
                packOrigin.HasValue ? GetCellWorldPosition(packOrigin.Value) : piece.TraySocket;
            bool committed = false;
            yield return storageMinigame.Bench.Pack(piece,
                () => !packing && Requested == piece, Aim, Destination, () =>
                {
                    if (packOrigin.HasValue) Commit(piece,packOrigin.Value);
                    else
                    {
                        ReleaseCells(piece);
                        piece.SetPlacement(Vector2Int.zero,false);
                        piece.ReturnToTray();
                        SurveyFeedback.Tone(this,"snap",.75f);
                        UpdateBayCount();
                    }
                    committed = true;
                });
            if (committed)
            {
                packing = null;
                RefreshFocus();
            }
        }
        reach = null;
    }

    private void StopReach()
    {
        if (reach != null) StopCoroutine(reach);
        reach = null;
        if (Physical) storageMinigame.Bench.StopPacking();
    }

    private void ReleaseCells(StoragePiece piece)
    {
        // Reserve the old footprint until touchdown. A move can overlap
        // its own cells, and an interrupted move cannot lose a sample.
        if (piece.isPlaced)
        {
            for (int x=0; x<gridWidth; x++)
                for (int y=0; y<gridHeight; y++)
                    if (occupiedCells[x,y] == piece)
                    {
                        occupiedCells[x,y] = null;
                        slotGuides[x,y]?.SetActive(true);
                    }
        }
    }

    private void Commit(StoragePiece piece, Vector2Int origin)
    {
        ReleaseCells(piece);
        piece.transform.localScale = Vector3.one;
        foreach (Vector2Int cell in piece.Shape)
        {
            Vector2Int position = origin + cell;

            occupiedCells[position.x, position.y] = piece;
            slotGuides[position.x, position.y]?.SetActive(false);
        }

        piece.transform.position = GetCellWorldPosition(origin);
        piece.SetPlacement(origin, true);
        EndPreview();
        SurveyFeedback.Tone(this,"snap");
        StartCoroutine(Seat(piece));

        UpdateBayCount();
        CheckPuzzleComplete();
        if(Physical && !padMode) RefreshFocus();
    }

    // Any complete tiling counts. The numbered layout is just an optional hint.
    private void CheckPuzzleComplete()
    {
        if (puzzleSolved)
            return;

        //Make sure every piece has been placed.
        foreach (StoragePiece piece in pieces)
        {
            if (!piece.isPlaced)
                return;
        }

        //Check whether every grid cell is occupied.
        for (int x = 0; x < gridWidth; x++)
        {
            for (int y = 0; y < gridHeight; y++)
            {
                if (occupiedCells[x, y] == null)
                    return;
            }
        }

        puzzleSolved = true;
        StartCoroutine(Secure());
        storageMinigame?.SetBayStatus("SAMPLES SECURED");
        storageMinigame?.ControllerLegends(padMode, false, true);
        storageMinigame?.CompletePuzzle();
    }

    private System.Collections.IEnumerator Seat(StoragePiece piece){
      for(float t=0;t<.22f;t+=Time.deltaTime){
        piece.transform.localScale=Vector3.one*(1f+.06f*Mathf.Sin(t*32f)*Mathf.Exp(-t*11));
        yield return null;
      }
      piece.transform.localScale=Vector3.one;
    }
    private System.Collections.IEnumerator Secure()
    {
        SurveyFeedback.Tone(this,"lock");
        Vector2 first = GetCellLocalPosition(Vector2Int.zero);
        float left = first.x - cellSize / 2 - 6;
        float right = first.x + (gridWidth - 1) * CellStep + cellSize / 2 + 6;
        for (int row = 0; row < gridHeight; row++)
        {
            float center = first.y + row * CellStep;
            SurveyInstrumentPanel.Plate(gridPanel, "Latch", left, center, 6, cellSize / 2, SurveyInstrumentPanel.Signal);
            SurveyInstrumentPanel.Plate(gridPanel, "Latch", right, center, 6, cellSize / 2, SurveyInstrumentPanel.Signal);
            yield return new WaitForSeconds(.095f);
        }
    }
    public void RejectDrop(StoragePiece piece, Vector2Int origin)
    {
        string issue = PlacementIssue(piece, origin);
        SurveyFeedback.Tone(this,"wrong");
        storageMinigame?.SetBayStatus(issue);
    }

    private void UpdateBayCount()
    {
        if (Physical)
        {
            int packed = 0;
            foreach (var piece in pieces) if (piece.isPlaced) packed++;
            storageMinigame.SetBayStatus($"PACKED   {packed} / {pieces.Length}");
            return;
        }
        int used = 0;
        foreach (var cell in occupiedCells) if (cell) used++;
        storageMinigame?.SetBayStatus(used + " / " + occupiedCells.Length + " CELLS FILLED");
    }

    public void ResetPieces()
    {
        if (puzzleSolved || packing) return;
        StopReach();
        StopAllCoroutines();
        EndPreview();
        if (focus) focus.Highlight(false);
        focus = null;
        // Clear the occupied grid cells.
        for (int x = 0; x < gridWidth; x++)
        {
            for (int y = 0; y < gridHeight; y++)
            {
                occupiedCells[x, y] = null;
                slotGuides[x, y]?.SetActive(true);
            }
        }

        // Return every piece to its original position.
        for (int i = 0; i < pieces.Length; i++)
        {
            pieces[i].SetPlacement(Vector2Int.zero, false);

            pieces[i].SetTurns(0);
            pieces[i].ReturnToTray();
        }

        UpdateBayCount();
        RefreshFocus();
    }
}
