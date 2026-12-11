using UnityEngine;

[DefaultExecutionOrder(300)]
public class MinigameManager : MonoBehaviour
{
    private IMinigame currentMinigame;
    private Camera view;
    private Transform seat;
    private RectTransform board;
    private Renderer backing;
    private Vector3 returnPosition;
    private Quaternion returnRotation;
    private readonly Vector3[] corners = new Vector3[4];

    public void StartMinigame(IMinigame minigame)
    {
        if (currentMinigame == minigame) return;
        EndCurrentMinigame();
        currentMinigame = minigame;
        minigame.StartMinigame();
    }

    public void FrameBoard(GameObject cameraObject, Transform anchor, Component station)
    {
        view = cameraObject.GetComponent<Camera>();
        if (!view) return;
        seat = anchor;
        returnPosition = view.transform.localPosition;
        returnRotation = view.transform.localRotation;
        var canvas = station.GetComponentInChildren<Canvas>(true);
        board = canvas ? canvas.transform as RectTransform : null;
        backing = station.transform.Find("Plane")?.GetComponent<Renderer>();
        Canvas.ForceUpdateCanvases();
        LateUpdate();
    }

    private void LateUpdate()
    {
        if (!view || !seat) return;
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
        if (view) view.transform.SetLocalPositionAndRotation(returnPosition, returnRotation);
        view = null;
        currentMinigame = null;
    }

    private void OnDisable() => EndCurrentMinigame();
}
