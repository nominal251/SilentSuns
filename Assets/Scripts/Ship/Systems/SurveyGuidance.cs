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

    public static bool SystemComplete(PlanetManager manager)
    {
        if (!manager || manager.planets.Count == 0) return false;
        foreach (var p in manager.planets)
            if (!p || !p.gameObject.activeInHierarchy || MissingScan(p) != null ||
                (p.isLandable && !manager.currentSystemLanderComplete)) return false;
        return true;
    }

    public static Planet Orbit(PlanetManager manager)
    {
        var p = manager.CurrentPlanet;
        return p && p.gameObject.activeInHierarchy && manager.planets.Contains(p) ? p : null;
    }

    public static string SystemLabel(PlanetManager manager)
    {
        // Only include a star name when a discovered record supplies it.
        foreach (var p in manager.planets)
        {
            if (!p || !p.gameObject.activeInHierarchy) continue;
            var id = SurveyReceiptData.ContactName(p).Split(' ');
            if (id.Length >= 3 && id[2].Length == 1 && char.IsLower(id[2][0]))
                return $"{id[0]} {id[1].ToUpperInvariant()}   /   SYS {manager.currentSystem:00}";
        }
        return $"SYS {manager.currentSystem:00}";
    }

    public static string NextStep(PlanetManager manager)
    {
        if (!manager || manager.planets.Count == 0) return "LOCATE A CONTACT";
        var current = Orbit(manager);
        if (current)
        {
            if (MissingScan(current) is string here) return here.ToUpperInvariant();
            if (current.isLandable && !manager.currentSystemLanderComplete)
                return current.landingReady ? "DEPLOY LANDER" : "PREPARING LANDER";
        }
        foreach (var p in manager.planets)
            if (p && p.gameObject.activeInHierarchy && (MissingScan(p) != null ||
                (p.isLandable && !manager.currentSystemLanderComplete)))
                return "ORBIT " + SurveyReceiptData.DisplayName(p);
        return SystemComplete(manager) ? "USE CRYOCHAMBER" : "WIDE-FIELD SCANNER";
    }
}
