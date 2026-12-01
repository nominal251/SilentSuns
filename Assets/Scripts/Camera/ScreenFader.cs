using System.Collections;
using UnityEngine;

//Fades a full-screen black overlay in and out
public class ScreenFader : MonoBehaviour
{
    [Tooltip("CanvasGroup on a full-screen black Image, on a Canvas that renders above everything else")]
    [SerializeField] private CanvasGroup blackOverlay;

    private float amount;

    private void Awake()
    {
        SetAmount(0f);
    }

    //Fades the screen to fully black
    public IEnumerator FadeOut(float duration)
    {
        return Fade(1f, duration);
    }

    //Fades the screen back to clear
    public IEnumerator FadeIn(float duration)
    {
        return Fade(0f, duration);
    }

    private IEnumerator Fade(float target, float duration)
    {
        float start = amount;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            //Unscaled time so the fade still plays if timeScale is changed
            elapsed += Time.unscaledDeltaTime;
            SetAmount(Mathf.Lerp(start, target, Mathf.SmoothStep(0f, 1f, elapsed / duration)));
            yield return null;
        }

        SetAmount(target);
    }

    private void SetAmount(float value)
    {
        amount = value;

        if (blackOverlay != null)
            blackOverlay.alpha = value;
    }
}