using UnityEngine;
using UnityEngine.UI;

public class StoragePiece : MonoBehaviour
{
    [Header("Piece Shape")]
    [SerializeField] private Vector2Int[] shape;

    [Header("Correct Placement")]
    [SerializeField] private Vector2Int correctPosition;


    public Vector2Int[] Shape => shape;
    public Vector2Int CorrectPosition => correctPosition;

    public Vector2Int GridOrigin { get; private set; }
    public bool isPlaced { get; private set; }

    public void BuildVisuals(float cellSize, float spacing, Color pieceColor)
    {
        //calculates the distance between starting position and squares to build the pieces
        float step = cellSize + spacing;

        foreach (Vector2Int cell in shape)
        {
            GameObject square = new GameObject("PieceCell", typeof(RectTransform), typeof(Image)); //creates new gameobject with recttransform and image

            square.transform.SetParent(transform, false);

            RectTransform rect = square.GetComponent<RectTransform>();

            //sets anchor to center of parent
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);

            //sets height and width of square
            rect.sizeDelta = new Vector2(cellSize, cellSize);

            rect.anchoredPosition = new Vector2(cell.x * step, cell.y * step);

            Image image = square.GetComponent<Image>();
            image.color = Color.Lerp(pieceColor, Color.black, .42f);
            SurveyInstrumentGraphic.Fit(rect, SurveyInstrumentGraphic.Motif.Crate, 0, 0, cellSize, cellSize, pieceColor);

            // Join neighboring panels to make the silhouette of each draggable load readable.
            foreach (var direction in new[] { Vector2Int.right, Vector2Int.up })
            {
                if (System.Array.IndexOf(shape, cell + direction) < 0) continue;
                Vector2 midpoint = ((Vector2)cell + (Vector2)direction * .5f) * step;
                bool horizontal = direction == Vector2Int.right;
                var join = SurveyInstrumentPanel.Plate(transform, "Connecting plate", midpoint.x, midpoint.y,
                    horizontal ? spacing + 6 : cellSize - 4, horizontal ? cellSize - 4 : spacing + 6, pieceColor);
                join.transform.SetAsFirstSibling();
                join.raycastTarget = true;
            }
            if (cell == shape[0])
            {
                var grip = SurveyInstrumentPanel.Plate(rect, "Recessed handle", 0, 0, cellSize * .34f, 6, image.color);
                SurveyInstrumentPanel.Plate(grip.transform, "Handle lip", 0, -2, cellSize * .29f, 1, pieceColor);
            }

            // Allows the parent piece to receive drag events.
            image.raycastTarget = true;

            Debug.Log("Created raycastable square: " + square.name);
        }
    }

    public void SetPlacement(Vector2Int origin, bool placed)
    {
        GridOrigin = origin;
        isPlaced = placed;
    }
}
