using System;
using System.Collections.Generic;
using UnityEngine;

public class ResourceManager : MonoBehaviour
{
    [Header("Starting Resources")]
    [SerializeField, Min(0)] private int startingNitrogenCanisters = 3;
    [SerializeField, Min(0f)] private float startingOxygenSeconds = 300f;
    [SerializeField, Min(0)] private int startingShipParts = 3;
    [SerializeField, Min(0f)] private float startingParanormalEnergy = 0f;

    [Header("Ship Hull")]
    [SerializeField, Min(1)] private int maxHullPips = 5;
    [SerializeField, Min(1)] private int shipPartsPerHullPip = 1;

    public int NitrogenCanisters { get; private set; }
    public float OxygenSeconds { get; private set; }
    public float OxygenCapacity => Mathf.Max(0, startingOxygenSeconds);
    public int ShipParts { get; private set; }
    public float ParanormalEnergy { get; private set; }
    public enum HullSection { Unlocated, Navigation, Habitation, Cryo, Radiators, Reactor, Structure, LandingGear }
    private readonly List<HullSection> hullImpacts = new List<HullSection>();
    public bool SectionDamaged(HullSection section) => hullImpacts.Contains(section);

    public int HullPips { get; private set; }
    public int MaxHullPips => maxHullPips;
    public bool IsOxygenDepleted => OxygenSeconds <= 0f;

    public event Action ResourcesChanged;
    public event Action<int, int> HullChanged;
    public event Action OxygenDepleted;

    [Tooltip("Chance of a seal failure on a completed flight, at most once per run.")]
    [SerializeField, Range(0,1)] private float transitLeakChance = .1f;
    private bool transitLeakOccurred;
    [Tooltip("Chance of one cabin fuse blowing on a completed trip without a leak.")]
    [SerializeField, Range(0,1)] private float breakerChance = .12f;
    public CabinBreaker Breaker { get; private set; } = new CabinBreaker();
    public bool ReadPlantArchive { get; private set; }
    public bool ExaminedSpring { get; private set; }
    public void FilePlantArchive() => ReadPlantArchive = true;
    public void FileSpringSample() => ExaminedSpring = true;

    public bool TryTransitTrip(float distance, float roll, int circuit)
    {
        if (distance < 1 || roll >= breakerChance || SectionDamaged(HullSection.Radiators) ||
            !Breaker.Trip(circuit)) return false;
        NotifyResourcesChanged();
        return true;
    }
    private bool oxygenDepletedRaised;

    private void Awake()
    {
        ResetForNewRun();
    }

    public void ResetForNewRun()
    {
        ReadPlantArchive = ExaminedSpring = false;
        NitrogenCanisters = startingNitrogenCanisters;
        OxygenSeconds = Mathf.Max(0f, startingOxygenSeconds);
        ShipParts = startingShipParts;
        ParanormalEnergy = Mathf.Max(0f, startingParanormalEnergy);
        hullImpacts.Clear();
        transitLeakOccurred = false;
        Breaker = new CabinBreaker();
        HullPips = maxHullPips;
        oxygenDepletedRaised = OxygenSeconds <= 0f;
        ResourcesChanged?.Invoke();
        HullChanged?.Invoke(HullPips, maxHullPips);
    }

    public bool TryConsumeNitrogen(int amount = 1)
    {
        if (amount <= 0 || NitrogenCanisters < amount)
            return false;

        NitrogenCanisters -= amount;
        NotifyResourcesChanged();
        return true;
    }

    public void AddNitrogen(int amount)
    {
        if (amount <= 0) return;
        NitrogenCanisters += amount;
        NotifyResourcesChanged();
    }

    public void DrainOxygen(float seconds)
    {
        if (seconds <= 0f || OxygenSeconds <= 0f) return;

        OxygenSeconds = Mathf.Max(0f, OxygenSeconds - seconds);
        NotifyResourcesChanged();

        if (OxygenSeconds <= 0f && !oxygenDepletedRaised)
        {
            oxygenDepletedRaised = true;
            OxygenDepleted?.Invoke();
        }
    }

    public void AddOxygen(float seconds)
    {
        if (seconds <= 0f || OxygenSeconds >= OxygenCapacity) return;
        OxygenSeconds = Mathf.Min(OxygenCapacity, OxygenSeconds + seconds);
        if (OxygenSeconds > 0f) oxygenDepletedRaised = false;
        NotifyResourcesChanged();
    }

    public bool TryConsumeShipParts(int amount = 1)
    {
        if (amount <= 0 || ShipParts < amount)
            return false;

        ShipParts -= amount;
        NotifyResourcesChanged();
        return true;
    }

    public void AddShipParts(int amount)
    {
        if (amount <= 0) return;
        ShipParts += amount;
        NotifyResourcesChanged();
    }

    public bool TryConsumeParanormalEnergy(float amount)
    {
        if (amount <= 0f || ParanormalEnergy < amount)
            return false;

        ParanormalEnergy = Mathf.Max(0f, ParanormalEnergy - amount);
        NotifyResourcesChanged();
        return true;
    }

    public void AddParanormalEnergy(float amount)
    {
        if (amount <= 0f) return;
        ParanormalEnergy += amount;
        NotifyResourcesChanged();
    }

    // A leak is one repairable fault. Never strand a run or kill the player on a random roll.
    public bool TryRadiatorLeak()
    {
        if (HullPips <= 1 || !HasRepairParts || SectionDamaged(HullSection.Radiators)) return false;
        ApplyHullDamageAtSection(HullSection.Radiators);
        return true;
    }

    public bool TryTransitLeak(float distance, float roll)
    {
        if (distance < 1f || transitLeakOccurred || roll >= transitLeakChance) return false;
        if (!TryRadiatorLeak()) return false;
        transitLeakOccurred = true;
        return true;
    }

    public void ApplyHullDamage(int pips = 1) => ApplyHullDamageAtSection(HullSection.Unlocated, pips);

    public void ApplyHullDamageAtSection(HullSection section, int pips = 1)
    {
        if (pips <= 0) return;
        int previous = HullPips;
        HullPips = Mathf.Max(0, HullPips - pips);
        for (int i = HullPips; i < previous; i++) hullImpacts.Add(section);
        if (previous != HullPips)
            HullChanged?.Invoke(HullPips, maxHullPips);
    }

    //Call only after the repair minigame is a win
    public bool TryRepairHullPip() => RepairAt(hullImpacts.FindIndex(s => s != HullSection.LandingGear));

    // Hydraulic pressure is restored at the hand pump, without consuming a spare part.
    public bool RestoreLandingGear() => RepairAt(hullImpacts.IndexOf(HullSection.LandingGear), true);

    public bool HasRepairParts => ShipParts >= shipPartsPerHullPip;

    public bool TryRepairSection(HullSection section) => RepairAt(hullImpacts.IndexOf(section));

    private bool RepairAt(int index, bool hydraulic = false)
    {
        if (index < 0 || index >= hullImpacts.Count || HullPips >= maxHullPips ||
            hydraulic != (hullImpacts[index] == HullSection.LandingGear) || (!hydraulic && !HasRepairParts))
            return false;

        if (!hydraulic) ShipParts -= shipPartsPerHullPip;
        hullImpacts.RemoveAt(index);
        HullPips = Mathf.Min(maxHullPips, HullPips + 1);
        NotifyResourcesChanged();
        HullChanged?.Invoke(HullPips, maxHullPips);
        return true;
    }

    private void NotifyResourcesChanged()
    {
        ResourcesChanged?.Invoke();
    }
}
