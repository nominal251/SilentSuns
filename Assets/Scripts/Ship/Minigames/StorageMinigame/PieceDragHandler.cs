
using UnityEngine;
using UnityEngine.EventSystems;

public class PieceDragHandler : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerClickHandler, IPointerMoveHandler
{
    private GridManager gridManager;

    private RectTransform rectTransform;
    private RectTransform canvasRect;

    private Vector3 dragOffset;


    private bool dragging;

    public void OnPointerClick(PointerEventData e)
    {
        if (!gridManager || e.dragging || !e.eligibleForClick) return;
        var piece = GetComponent<StoragePiece>();
        if (e.button == PointerEventData.InputButton.Right)
        {
            if (gridManager.HasSelection && piece.isPlaced) gridManager.RotateSelection();
            else gridManager.TurnPiece(piece);
            return;
        }
        if (e.button != PointerEventData.InputButton.Left) return;
        if (gridManager.HasSelection && piece.isPlaced) gridManager.PointAt(e,true);
        else gridManager.Select(piece);
    }

    public void OnPointerMove(PointerEventData e)
    {
        if (gridManager && gridManager.HasSelection && GetComponent<StoragePiece>().isPlaced)
            gridManager.PointAt(e,false);
    }
    private void OnDisable()
    {
        if (!dragging) return;
        dragging = false;
        var piece = GetComponent<StoragePiece>();
        if (!piece.isPlaced) piece.ReturnToTray();
        gridManager.EndPreview();
    }

    private void Awake()
    {
        rectTransform = GetComponent<RectTransform>();
    }

    public void Initialize(GridManager manager, RectTransform canvasTransform) //initialized in grid manager
    {
        gridManager = manager;
        canvasRect = canvasTransform;
    }

    public void OnBeginDrag(PointerEventData eventData)
    {

        if (eventData.button != PointerEventData.InputButton.Left) return;
        if (!gridManager.CanPick(GetComponent<StoragePiece>())) {eventData.eligibleForClick=false;return;}
        dragging = true;
        eventData.eligibleForClick = false;
        float trayScale = rectTransform.localScale.x;
        gridManager.StartDrag(GetComponent<StoragePiece>());

        //mouse offset calculations
        RectTransformUtility.ScreenPointToWorldPointInRectangle(canvasRect, eventData.position, eventData.pressEventCamera, out Vector3 pointerWorldPosition);
        var piece = GetComponent<StoragePiece>();
        dragOffset = piece.isPlaced ? rectTransform.position - pointerWorldPosition :
            piece.HasModel ? Vector3.zero : (rectTransform.position - pointerWorldPosition) / trayScale;

        rectTransform.SetAsLastSibling();
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (!dragging || eventData.button != PointerEventData.InputButton.Left) return;
        RectTransformUtility.ScreenPointToWorldPointInRectangle(canvasRect, eventData.position, eventData.pressEventCamera, out Vector3 pointerWorldPosition);

        var target = pointerWorldPosition + dragOffset;
        if (!GetComponent<StoragePiece>().isPlaced) rectTransform.position = target;
        gridManager.TryGetGridOrigin(target, out var origin);
        gridManager.Preview(GetComponent<StoragePiece>(), origin);
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        if (!dragging || eventData.button != PointerEventData.InputButton.Left) return;
        StoragePiece piece = GetComponent<StoragePiece>();

        //find the nearest coordinates
        RectTransformUtility.ScreenPointToWorldPointInRectangle(canvasRect, eventData.position, eventData.pressEventCamera, out var pointer);
        gridManager.TryGetGridOrigin(pointer + dragOffset, out Vector2Int newPosition);
        dragging = false;
        //attempt to place piece
        bool placed = gridManager.TryPlacePiece(piece, newPosition);

        if (!placed)
        {
            if (!piece.isPlaced) piece.ReturnToTray();
            gridManager.RejectDrop(piece,newPosition);
            gridManager.EndPreview();
        }
    }
}
