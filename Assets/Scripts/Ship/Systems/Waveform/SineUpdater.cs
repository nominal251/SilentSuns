using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

public class SineUpdater : MonoBehaviour
{
    public SineWave sineWave;
    public Button magUpButton, magDownButton;
    public Button freqUpButton, freqDownButton;
    public Button offsetUpButton, offsetDownButton;

    private const float TapStep = .01f;
    private const float HeldStep = .10f;
    private const float FirstRepeatDelay = .48f;
    private const float RepeatInterval = .16f;
    private enum Dial { Magnitude, Frequency, Offset }

    private readonly List<(Button key, UnityAction action)> listeners = new();
    private SineUI readout;
    private Button held;
    private Dial dial;
    private int direction;
    private float nextRepeat;
    private AudioSource detent;

    private void Start()
    {
        foreach (var panel in FindObjectsByType<SineUI>(FindObjectsSortMode.None))
            if (panel.playerSine == sineWave) { readout = panel; break; }

        detent = ShipPanelAudio.Cue(this,"DialStep");
        Bind(magUpButton, Dial.Magnitude, 1);
        Bind(magDownButton, Dial.Magnitude, -1);
        Bind(freqUpButton, Dial.Frequency, 1);
        Bind(freqDownButton, Dial.Frequency, -1);
        Bind(offsetUpButton, Dial.Offset, 1);
        Bind(offsetDownButton, Dial.Offset, -1);
    }

    private void Bind(Button key, Dial channel, int sign)
    {
        if (!key) return;
        if (detent && detent.clip) key.ClickGain = .13f;
        UnityAction press = () =>
        {
            if (!isActiveAndEnabled || SilentSuns.Menu.TerminalPause.BlocksGameplayInput) return;
            held = key;
            dial = channel;
            direction = sign;
            nextRepeat = Time.time + FirstRepeatDelay;
            Nudge(TapStep, false);
        };
        key.onInteracted.AddListener(press);
        listeners.Add((key, press));
    }

    private void Update()
    {
        if (!held) return;
        if (!held.activated || SilentSuns.Menu.TerminalPause.BlocksGameplayInput)
        {
            held = null;
            return;
        }
        if (Time.time < nextRepeat) return;
        // One detent per repeat, even after a long frame.
        nextRepeat = Time.time + RepeatInterval;
        Nudge(HeldStep, true);
    }

    private void Nudge(float step, bool catchTarget)
    {
        float current = dial == Dial.Magnitude ? sineWave.magnitude :
            dial == Dial.Frequency ? sineWave.frequency : sineWave.offset;
        float next = current + direction * step;
        if (dial == Dial.Offset) next = Mathf.Repeat(next, 2 * Mathf.PI);
        else next = Mathf.Max(0, next);

        // Some contacts sit between two detents. Catch the setting when the dial crosses it.
        if (catchTarget && readout && readout.planetManager && readout.planetManager.CurrentPlanet)
        {
            var target = readout.targetSine;
            float wanted = dial == Dial.Magnitude ? target.magnitude :
                dial == Dial.Frequency ? target.frequency : target.offset;
            float gap = dial == Dial.Offset
                ? Mathf.DeltaAngle(current * Mathf.Rad2Deg, wanted * Mathf.Rad2Deg) * Mathf.Deg2Rad
                : wanted - current;
            if (direction * gap > .0001f && direction * gap <= step + .0001f)
            {
                next = dial == Dial.Offset ? Mathf.Repeat(wanted, 2 * Mathf.PI) : wanted;
                held = null;
            }
        }
        if (detent && detent.clip && !Mathf.Approximately(current,next))
        {
            float basePitch = dial == Dial.Magnitude ? .72f : dial == Dial.Frequency ? 1.03f : 1.33f;
            detent.pitch = basePitch + .045f * Mathf.Min(next,7f);
            detent.Play();
        }
        switch (dial)
        {
            case Dial.Magnitude: sineWave.magnitude = next; break;
            case Dial.Frequency: sineWave.frequency = next; break;
            case Dial.Offset: sineWave.offset = next; break;
        }
    }

    private void OnDisable() => held = null;

    private void OnDestroy()
    {
        foreach (var binding in listeners)
            if (binding.key) binding.key.onInteracted.RemoveListener(binding.action);
    }
}