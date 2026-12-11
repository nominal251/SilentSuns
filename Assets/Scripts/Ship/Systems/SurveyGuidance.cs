using UnityEngine;
public static class SurveyGuidance
{
    public static string MissingScan(Planet planet)
    {
        if (!planet.waveformComplete && !planet.compComplete) return "Run waveform and composition scans";
        if (!planet.waveformComplete) return "Record the waveform";
        if (!planet.compComplete) return "Run the composition scan";
        return null;
    }

    public static string NextStep(PlanetManager manager)
    {
        if (!manager || manager.planets.Count==0) return "Locate a survey contact";
        var current=manager.CurrentPlanet;
        if(current && MissingScan(current) is string here) return here;
        foreach (var planet in manager.planets)
            if (planet && !planet.gameObject.activeInHierarchy) return "Locate the next contact at the wide-field scanner";
        foreach (var planet in manager.planets)
            if (planet && MissingScan(planet) is string scan)
                return "Orbit " + planet.name + ": " + scan;
        foreach (var planet in manager.planets)
            if (planet && planet.isLandable && !manager.currentSystemLanderComplete)
                return "Complete a lander survey and return";
        return "Survey complete. Use the cryochamber";
    }
}