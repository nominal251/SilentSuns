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

    void LateUpdate()
    {
        GenerateWave();
    }

    public void GenerateWave()
    {
        // The CRT sweeps both traces on the same time base. The dial setting must stay still.
        float sweep = (float)((Time.timeAsDouble * scrollSpeed) % (2.0 * System.Math.PI));

        lineRenderer.positionCount = resolution;

        for (int i = 0; i < resolution; i++)
        {
            float t = (float)i / (resolution - 1);

            float x = t * xLength;

            float y = Mathf.Sin(x * frequency + offset - sweep) * magnitude * DisplayGain;

            lineRenderer.SetPosition(i, new Vector3(x, y, 0f) + transform.position);
        }
    }
}