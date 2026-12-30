using UnityEngine;
public static class SurveyGuidance
{
    public static string MissingScan(Planet planet)
    {
        if (!planet.waveformComplete && !planet.compComplete) return "Run waveform and composition scans";
        if (!planet.waveformComplete) return "Record the waveform";
        if (!planet.compComplete) return "Run the composition scan";
        if (!planet.imageComplete) return "Hold orbit for telescope";
        return null;
    }

    public static bool HasCryoCharge => SilentSuns.Menu.TerminalGameSession.Manager?.Resources?.NitrogenCanisters > 0;

    public static bool GearDamaged
    {
        get
        {
            var session = SilentSuns.Menu.TerminalGameSession.Manager;
            return session && session.Resources && session.Resources.SectionDamaged(ResourceManager.HullSection.LandingGear);
        }
    }

    public static bool Filed(Planet planet, bool surfaceComplete) =>
        MissingScan(planet) == null && (!planet.isLandable || surfaceComplete);

    public static bool SystemComplete(PlanetManager manager)
    {
        if (!manager || manager.planets.Count == 0) return false;
        foreach (var p in manager.planets)
            if (!p || !p.gameObject.activeInHierarchy || !Filed(p, manager.currentSystemLanderComplete)) return false;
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
                return GearDamaged ? "REPAIR LANDING GEAR" : current.landingReady ? "DEPLOY LANDER" : "PREPARING LANDER";
        }
        foreach (var p in manager.planets)
            if (p && p.gameObject.activeInHierarchy && !Filed(p, manager.currentSystemLanderComplete))
                return "ORBIT " + SurveyReceiptData.DisplayName(p);
        if (!SystemComplete(manager)) return "WIDE-FIELD SCANNER";
        return HasCryoCharge ? "USE CRYOCHAMBER" : "NITROGEN REQUIRED";
    }
}
