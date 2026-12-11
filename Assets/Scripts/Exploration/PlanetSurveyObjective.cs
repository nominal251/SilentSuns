using UnityEngine;

// Uses the scanner results the instruments already write on Planet.
public class PlanetSurveyObjective : Objective
{
    [SerializeField] private Planet planet;
    public bool Located => planet && planet.gameObject.activeInHierarchy;
    public override string Title => Located ? planet.name : "Planet survey";

    public void SetPlanet(Planet target)
    {
        planet = target;
    }

    // The ship tracker calls this after checking pause and startup, not during the menu.
    public void CheckScans()
    {
        if (IsRunning && planet != null && planet.waveformComplete && planet.compComplete)
            Complete();
    }

    public override string GetProgressText()
    {
        if (!Located) return string.Empty;
        return planet.name + "- Signal Scan: [" + (planet.waveformComplete ? "X" : " ") +
            "] - Comp Scan: [" + (planet.compComplete ? "X" : " ") + "]";
    }

    protected override void OnObjectiveReset()
    {
        if (planet == null) return;
        planet.waveformComplete = false;
        planet.compComplete = false;
    }
}
