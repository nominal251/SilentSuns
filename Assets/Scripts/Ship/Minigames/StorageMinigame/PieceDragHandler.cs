
using UnityEngine;
using UnityEngine.EventSystems;

public class PieceDragHandler : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerClickHandler, IPointerMoveHandler
{
    private GridManager gridManager;

    private RectTransform rectTransform;
    private RectTransform canvasRect;

    private Vector3 originalPosition;
    private Vector3 dragOffset;


    private bool dragging;

    public void OnPointerClick(PointerEventData e)
    {
        if (!gridManager || e.dragging || !e.eligibleForClick || e.button != PointerEventData.InputButton.Left) return;
        var piece = GetComponent<StoragePiece>();
        if (gridManager.HasSelection && piece.isPlaced) gridManager.PointAt(e,true);
        else gridManager.Select(piece);
    }

    public void OnPointerMove(PointerEventData e)
    {
        if (gridManager && gridManager.HasSelection) gridManager.PointAt(e,false);
    }
    private void OnDisable()
    {
        if (!dragging) return;
        dragging = false;
        rectTransform.position = originalPosition;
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

        dragging = true;
        eventData.eligibleForClick = false;
        gridManager.StartDrag(GetComponent<StoragePiece>());
        //remember original position
        originalPosition = rectTransform.position;

        // Keep the original cells reserved until a valid destination is accepted.

        //mouse offset calculations
        RectTransformUtility.ScreenPointToWorldPointInRectangle(canvasRect, eventData.position, eventData.pressEventCamera, out Vector3 pointerWorldPosition);
        dragOffset = rectTransform.position - pointerWorldPosition;

        rectTransform.SetAsLastSibling();
    }

    public void OnDrag(PointerEventData eventData)
    {
        RectTransformUtility.ScreenPointToWorldPointInRectangle(canvasRect, eventData.position, eventData.pressEventCamera, out Vector3 pointerWorldPosition);

        rectTransform.position = pointerWorldPosition + dragOffset;
        gridManager.TryGetGridOrigin(rectTransform.position, out var origin);
        gridManager.Preview(GetComponent<StoragePiece>(), origin);
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        StoragePiece piece = GetComponent<StoragePiece>();

        //find the nearest coordinates
        gridManager.TryGetGridOrigin(rectTransform.position, out Vector2Int newPosition);

        dragging = false;
        gridManager.EndPreview();
        //attempt to place piece
        bool placed = gridManager.TryPlacePiece(piece, newPosition);

        if (!placed)
        {
            rectTransform.position = originalPosition;
            gridManager.RejectDrop(piece,newPosition);
        }
    }
}
