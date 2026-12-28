using UnityEngine;

// One independent service hatch. The only resource transaction is a successful pressure test.
public sealed class RadiatorService
{
    public enum Part { Inlet, Outlet, Bleed, Left, Right, Cover, Spare }
    public enum Phase { Online, Isolate, Vent, Draining, Release, Remove, Replace, Tighten, Reopen, Test, NoSpare }
    public const ResourceManager.HullSection Sector = ResourceManager.HullSection.Radiators;
    public Phase State { get; private set; }
    public bool InClosed { get; private set; }
    public bool OutClosed { get; private set; }
    public int L { get; private set; }
    public int R { get; private set; }
    public float Pressure { get; private set; }
    public bool Broken => State >= Phase.Isolate && State <= Phase.Remove;
    public bool Empty => State == Phase.Replace;
    public float Progress { get; private set; }
    private readonly ResourceManager resources;
    private float drainStart;
    public RadiatorService(ResourceManager resources)
    {
        this.resources = resources;
        Reset();
    }

    public void Reset()
    {
        bool damaged = resources.SectionDamaged(Sector);
        State = damaged ? Phase.Isolate : Phase.Online;
        Pressure = damaged ? 1.8f : 2.4f;
        InClosed = OutClosed = false;
        L = R = 3;
        Progress = 0;
    }

    public bool CanUse(Part part)
    {
        switch (State)
        {
            case Phase.Isolate:
                return (part == Part.Inlet && !InClosed) || (part == Part.Outlet && !OutClosed);
            case Phase.Vent: return part == Part.Bleed;
            case Phase.Release: return part == Part.Left && L > 0 || part == Part.Right && R > 0;
            case Phase.Remove: return part == Part.Cover;
            case Phase.Replace: return part == Part.Spare && resources.HasRepairParts;
            case Phase.Tighten: return part == Part.Left && L <= R && L < 3 || part == Part.Right && R <= L && R < 3;
            case Phase.Reopen: return part == Part.Inlet && InClosed || part == Part.Outlet && OutClosed;
            default: return false;
        }
    }

    public bool Use(Part part)
    {
        if (!CanUse(part)) return false;
        switch (State)
        {
            case Phase.Isolate:
                if (part == Part.Inlet) InClosed = true; else OutClosed = true;
                if (InClosed && OutClosed) State = Phase.Vent;
                break;
            case Phase.Vent:
                drainStart = Pressure;
                State = Phase.Draining;
                break;
            case Phase.Release:
                if (part == Part.Left) L = 0; else R = 0;
                if (L + R == 0) State = Phase.Remove;
                break;
            case Phase.Remove: State = Phase.Replace; break;
            case Phase.Replace: State = Phase.Tighten; break;
            case Phase.Tighten:
                if (part == Part.Left) L++; else R++;
                if (L + R == 6) State = Phase.Reopen;
                break;
            case Phase.Reopen:
                if (part == Part.Inlet) InClosed = false; else OutClosed = false;
                Pressure = 1.2f;
                if (!InClosed && !OutClosed) State = Phase.Test;
                break;
        }
        Progress = 0;
        return true;
    }

    public void Tick(float dt)
    {
        if (resources.SectionDamaged(Sector) == (State == Phase.Online)) Reset();
        switch (State)
        {
            case Phase.Vent:
                Pressure = Mathf.MoveTowards(Pressure, .65f, dt * .5f);
                break;
            case Phase.Draining:
                Progress = Mathf.Clamp01(Progress + dt / 1.3f);
                Pressure = drainStart * (1 - Progress);
                if (Progress >= 1) State = Phase.Release;
                break;
            case Phase.NoSpare:
                if (resources.HasRepairParts) { State = Phase.Test; Progress = 0; }
                break;
            case Phase.Test:
                Progress = Mathf.Clamp01(Progress + dt / 2.5f);
                Pressure = Mathf.Lerp(1.2f, 2.4f, Progress * 2.5f);
                if (Progress < 1) return;
                if (resources.TryRepairSection(Sector)) Reset();
                else State = Phase.NoSpare;
                break;
        }
    }
}
