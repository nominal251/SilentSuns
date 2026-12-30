using SilentSuns.Menu;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

// Mounted on the existing lander. The scene swap and the hatch retain their own timing.
public sealed class LanderFeedback : MonoBehaviour
{
    private AudioSource struts, power;
    private Image shutter;
    private Camera rendering;
    private Quaternion savedRotation;
    private float started, duration, vibration, impact;
    private enum Stage { Parked, Descent, Touchdown, Launch, Docked }
    private Stage stage;

    private void Awake()
    {
        struts = SurfaceSound.Add(gameObject,"Struts");
        power = SurfaceSound.Add(gameObject,"Ignition");
        power.volume = .36f;
        var canvas = new GameObject("Lander blackout",typeof(Canvas)).GetComponent<Canvas>();
        canvas.transform.SetParent(transform, false);
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 30060;
        shutter = new GameObject("Shutter",typeof(RectTransform),typeof(Image)).GetComponent<Image>();
        shutter.transform.SetParent(canvas.transform,false);
        shutter.rectTransform.anchorMin = Vector2.zero;
        shutter.rectTransform.anchorMax = Vector2.one;
        shutter.rectTransform.offsetMin = shutter.rectTransform.offsetMax = Vector2.zero;
        shutter.raycastTarget = false;
        shutter.enabled = false;
    }

    private void OnEnable()
    {
        RenderPipelineManager.beginCameraRendering += BeforeRender;
        RenderPipelineManager.endCameraRendering += AfterRender;
    }

    private void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= BeforeRender;
        RenderPipelineManager.endCameraRendering -= AfterRender;
        if (rendering) AfterRender(default, rendering);
        StopFlight();
    }

    public void Begin(bool ascending, float seconds)
    {
        started = Time.time;
        stage = ascending ? Stage.Launch : Stage.Descent;
        duration = Mathf.Max(.01f,seconds);
        power.pitch = ascending ? .68f : .85f;
        power.Play();
    }

    public void Arrive(bool orbit)
    {
        if (stage == Stage.Parked) return;
        stage = orbit ? Stage.Docked : Stage.Touchdown;
        started = Time.time;
        power.pitch = orbit ? .9f : 1.1f;
        power.Play();
        Shade(orbit ? 1 : 0);
    }

    public void StopFlight()
    {
        stage = Stage.Parked;
        impact = vibration = 0;
        struts.Stop();
        power.Stop();
        shutter.enabled = false;
    }

    private void Shade(float opacity)
    {
        shutter.enabled = opacity > 0 && !TerminalPause.BlocksGameplayInput;
        shutter.color = new Color(.004f,.009f,.014f,opacity);
    }

    private void Update()
    {
        if (stage == Stage.Parked) return;
        float t = Time.time - started;
        if (stage == Stage.Descent || stage == Stage.Launch)
        {
            float progress = Mathf.Clamp01(t / duration);
            float ramp = Mathf.SmoothStep(0,1,progress);
            vibration = (.17f + .83f * ramp) * Mathf.Clamp01(t * 3);
            impact = 0;
            SurfaceSound.Loop(struts,.42f * vibration,.77f + .5f * ramp);
            if (stage == Stage.Launch)
                Shade(Mathf.SmoothStep(0,1,Mathf.InverseLerp(duration-.52f,duration-.05f,t)));
        }
        else
        {
            float fade = Mathf.SmoothStep(1,0,t/.52f);
            Shade(stage == Stage.Docked ? fade : 0);
            impact = (stage == Stage.Touchdown ? 1f : .48f) * Mathf.Sin(t * 29) * Mathf.Exp(-5 * t);
            vibration = Mathf.Exp(-5 * t);
            SurfaceSound.Loop(struts,.43f * vibration,.76f);
            if (t >= .95f) StopFlight();
        }
    }

    // Apply rotation for this render only. Repeated flights never change the player's aim.
    private void BeforeRender(ScriptableRenderContext context, Camera cam)
    {
        if (stage == Stage.Parked || rendering || GamePreferences.ReducedMotion ||
            Time.timeScale == 0 || cam != Camera.main) return;
        rendering = cam;
        savedRotation = cam.transform.localRotation;
        float t = Time.time - started;
        float pitch = vibration * (.19f * Mathf.Sin(64*t) + .09f * Mathf.Sin(91*t)) + 1.75f * impact;
        cam.transform.localRotation = savedRotation * Quaternion.Euler(pitch,0,.18f * vibration * Mathf.Sin(44*t));
    }

    private void AfterRender(ScriptableRenderContext context, Camera cam)
    {
        if (rendering != cam) return;
        cam.transform.localRotation = savedRotation;
        rendering = null;
    }
}
