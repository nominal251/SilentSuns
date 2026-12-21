using UnityEngine;

[RequireComponent(typeof(LineRenderer))]
public class SineWave : MonoBehaviour
{

    public float scrollSpeed = 2f;

    public float frequency = 2f;
    public float magnitude = 1f;
    public float offset = 0f;

    public float xLength = 10f;
    public int resolution = 100;

    public float magButtonSens = 0.1f;
    public float freqButtonSens = 0.1f;
    public float offsetButtonSens = 0.1f;

    private LineRenderer lineRenderer;
    public float DisplayGain { get; set; } = 1f;

    [ContextMenu("VisualizeSineWave")]
    public void EditorVisualize()
    {
        lineRenderer = GetComponent<LineRenderer>();
        GenerateWave();
    }

    void Awake()
    {
        lineRenderer = GetComponent<LineRenderer>();
    }

    void Start()
    {
        GenerateWave();
    }

    private LineRenderer tail;
    private bool reference;

    public void SetReferencePen()
    {
        reference = true;
        if (!lineRenderer) lineRenderer = GetComponent<LineRenderer>();
        lineRenderer.startColor = lineRenderer.endColor = new Color32(88,214,224,215);
        lineRenderer.sortingOrder = -1;
        if (tail) tail.enabled = false;
    }

    void LateUpdate()
    {
        if (!reference && !tail)
        {
            var root = new GameObject("Afterglow");
            root.layer = gameObject.layer;
            root.transform.SetParent(transform,false);
            tail = root.AddComponent<LineRenderer>();
            tail.sharedMaterial = lineRenderer.sharedMaterial;
            // Copy the actual pen profile. A new LineRenderer defaults to a one-unit stroke.
            tail.widthCurve = lineRenderer.widthCurve;
            tail.widthMultiplier = lineRenderer.widthMultiplier * .82f;
            tail.startColor = tail.endColor = new Color(.36f,.64f,.86f,.24f);
            tail.sortingOrder = -2;
        }
        GenerateWave();
    }

    public void GenerateWave()
    {
        // The CRT sweeps both traces on the same time base. The dial setting must stay still.
        float sweep = (float)((Time.timeAsDouble * scrollSpeed) % (2.0 * System.Math.PI));

        lineRenderer.positionCount = resolution;
        if (tail) tail.positionCount = resolution;

        for (int i = 0; i < resolution; i++)
        {
            float t = (float)i / (resolution - 1);

            float x = t * xLength;

            // Tune spacing around the middle crosshair, leaving phase to OFFSET.
            float phase = (x - .5f * xLength) * frequency + offset - sweep;
            float amplitude = magnitude * DisplayGain;
            Vector3 origin = transform.position + Vector3.right * x;
            if (tail) tail.SetPosition(i, origin + Vector3.up * (Mathf.Sin(phase + .075f) * amplitude));
            lineRenderer.SetPosition(i, origin + Vector3.up * (Mathf.Sin(phase) * amplitude));
        }
    }
}
