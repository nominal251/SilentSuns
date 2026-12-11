using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Events;
using UnityEngine.EventSystems;

public class GridManager : MonoBehaviour, IPointerClickHandler, IPointerMoveHandler, IPointerExitHandler
{
    private Vector3[] originalPositions;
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

    private static readonly Color32[] CargoColors =
    {
        new Color32(91, 155, 147, 255), new Color32(198, 151, 91, 255), new Color32(108, 154, 185, 255),
        new Color32(173, 134, 155, 255), new Color32(154, 160, 120, 255), new Color32(131, 141, 178, 255)
    };

    // Tracks which piece occupies each grid cell.
    private StoragePiece[,] occupiedCells;

    private StoragePiece selected;
    private CanvasGroup draggedFace;
    private readonly System.Collections.Generic.List<RectTransform> marks = new();
    private bool puzzleSolved;

    private bool Inside(Vector2Int p) => p.x >= 0 && p.x < gridWidth && p.y >= 0 && p.y < gridHeight;

    public void Select(StoragePiece piece)
    {
        ClearPreview();
        selected = selected == piece ? null : piece;
        if (selected) storageMinigame?.SetBayStatus("CLICK A DESTINATION CELL");
        else UpdateBayCount();
    }

    public bool HasSelection => selected;

    public void StartDrag(StoragePiece piece)
    {
        selected = null;
        ClearPreview();
        draggedFace = piece.GetComponent<CanvasGroup>();
        if (!draggedFace) draggedFace = piece.gameObject.AddComponent<CanvasGroup>();
        draggedFace.alpha = .48f;
    }

    public void EndPreview()
    {
        selected = null;
        if (draggedFace) draggedFace.alpha = 1;
        draggedFace = null;
        ClearPreview();
    }

    private void ClearPreview()
    {
        foreach (var mark in marks) mark.gameObject.SetActive(false);
    }

    private string PlacementIssue(StoragePiece piece, Vector2Int origin)
    {
        foreach (var offset in piece.Shape)
        {
            var p = origin + offset;
            if (!Inside(p)) return "EXTENDS PAST BAY EDGE";
            if (occupiedCells[p.x,p.y] && occupiedCells[p.x,p.y] != piece) return "CELL ALREADY OCCUPIED";
        }
        return null;
    }

    public void Preview(StoragePiece piece, Vector2Int origin)
    {
        ClearPreview();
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
                // Draw the placement marks over cargo, while pointer events still reach the grid.
                var overlay = mark.gameObject.AddComponent<Canvas>();
                overlay.overrideSorting = true;
                overlay.sortingLayerID = canvas.sortingLayerID;
                overlay.sortingOrder = canvas.sortingOrder + 1;
                marks.Add(mark.rectTransform);
            }
            var pos = origin + piece.Shape[i];
            var marker = marks[i];
            marker.anchoredPosition = GetCellLocalPosition(pos);
            // Limit the overlay to the immediate perimeter of the bay.
            if (pos.x < -1 || pos.x > gridWidth || pos.y < -1 || pos.y > gridHeight) continue;
            marker.gameObject.SetActive(true);
            bool blocked = !Inside(pos) || (occupiedCells[pos.x,pos.y] && occupiedCells[pos.x,pos.y] != piece);
            for(int edge=0;edge<4;edge++) marker.GetChild(edge).GetComponent<Image>().color = blocked ? SurveyInstrumentPanel.Amber : SurveyInstrumentPanel.Signal;
            marker.GetChild(4).gameObject.SetActive(blocked);
        }
        storageMinigame?.SetBayStatus(issue ?? "FITS HERE");
    }

    public void PointAt(PointerEventData e, bool place)
    {
        if (!selected || !RectTransformUtility.ScreenPointToWorldPointInRectangle(gridPanel,e.position,e.pressEventCamera ?? e.enterEventCamera,out var world)) return;
        TryGetGridOrigin(world,out var origin);
        Preview(selected,origin);
        if (place && TryPlacePiece(selected,origin)) EndPreview();
    }

    public void OnPointerMove(PointerEventData e) => PointAt(e,false);
    public void OnPointerClick(PointerEventData e) { if(e.button==PointerEventData.InputButton.Left) PointAt(e,true); }
    public void OnPointerExit(PointerEventData e) { if(selected) ClearPreview(); }
    private void OnEnable()
    {
        if (occupiedCells != null) UpdateBayCount();
    }

    private void OnDisable() => EndPreview();

    private float CellStep => cellSize + spacing;

    private void Start()
    {
        gridPanel = GetComponent<RectTransform>();
        canvas = GetComponentInParent<Canvas>();

        occupiedCells = new StoragePiece[gridWidth, gridHeight];

        originalPositions = new Vector3[pieces.Length];

        for (int i = 0; i < pieces.Length; i++)
        {
            originalPositions[i] = pieces[i].transform.position;
        }

        CreateGrid();

        // Initialize all pieces.
        for (int i = 0; i < pieces.Length; i++)
        {
            var piece = pieces[i];
            piece.BuildVisuals(cellSize, spacing, CargoColors[i % CargoColors.Length]);

            PieceDragHandler dragHandler =
                piece.GetComponent<PieceDragHandler>();

            dragHandler.Initialize(
                this,
                canvas.GetComponent<RectTransform>()
            );
        }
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

                // Empty cells receive the second click when placing selected cargo.
                image.raycastTarget = true;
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

    // Checks whether a piece can occupy a particular position.
    public bool CanPlacePiece(
        StoragePiece piece,
        Vector2Int origin)
    {
        foreach (Vector2Int cell in piece.Shape)
        {
            Vector2Int position = origin + cell;

            // Check grid boundaries.
            if (position.x < 0 || position.x >= gridWidth ||
                position.y < 0 || position.y >= gridHeight)
            {
                return false;
            }

            // Check whether another piece occupies this cell.
            if (occupiedCells[position.x, position.y] != null && occupiedCells[position.x, position.y] != piece)
            {
                return false;
            }
        }

        return true;
    }

    // Places a piece into the grid.
    public bool TryPlacePiece(
        StoragePiece piece,
        Vector2Int origin)
    {
        if (!CanPlacePiece(piece, origin))
            return false;

        RemovePiece(piece);
        foreach (Vector2Int cell in piece.Shape)
        {
            Vector2Int position = origin + cell;

            occupiedCells[position.x, position.y] = piece;
        }

        piece.SetPlacement(origin, true);

        // Snap the piece to the grid.
        piece.transform.position = GetCellWorldPosition(origin);
        UpdateBayCount();
        CheckPuzzleComplete();

        return true;
    }

    // Removes a piece from its current grid position.
    public void RemovePiece(StoragePiece piece)
    {
        if (!piece.isPlaced)
            return;

        foreach (Vector2Int cell in piece.Shape)
        {
            Vector2Int position = piece.GridOrigin + cell;

            if (position.x >= 0 && position.x < gridWidth &&
                position.y >= 0 && position.y < gridHeight)
            {
                if (occupiedCells[position.x, position.y] == piece)
                {
                    occupiedCells[position.x, position.y] = null;
                }
            }
        }

        piece.SetPlacement(piece.GridOrigin, false);
    }

    // Checks whether every piece is in its correct position.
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
        storageMinigame?.SetBayStatus("BAY SECURED");

        UnityEngine.Debug.Log("Puzzle completed!");

        if (storageMinigame != null)
        {
            storageMinigame.CompletePuzzle();
        }
    }

    public void RejectDrop(StoragePiece piece, Vector2Int origin)
    {
        storageMinigame?.SetBayStatus(PlacementIssue(piece,origin));
    }

    private void UpdateBayCount()
    {
        int used = 0;
        foreach (var cell in occupiedCells) if (cell) used++;
        storageMinigame?.SetBayStatus(used + " / " + occupiedCells.Length + " CELLS FILLED");
    }

    public void ResetPieces()
    {
        EndPreview();
        // Clear the occupied grid cells.
        for (int x = 0; x < gridWidth; x++)
        {
            for (int y = 0; y < gridHeight; y++)
            {
                occupiedCells[x, y] = null;
            }
        }

        // Return every piece to its original position.
        for (int i = 0; i < pieces.Length; i++)
        {
            pieces[i].SetPlacement(Vector2Int.zero, false);

            pieces[i].transform.position = originalPositions[i];
        }

        // Allow the puzzle to be completed again.
        puzzleSolved = false;
        UpdateBayCount();
    }
}
