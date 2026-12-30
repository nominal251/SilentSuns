using UnityEngine;

[CreateAssetMenu(menuName = "Silent Suns/Suit endurance")]
public sealed class SuitEndurance : ScriptableObject
{
    [Min(.01f)] public float oxygenPerSecond = 1;
    [Tooltip("Conservative walking pace in metres per second for the map's return estimate.")]
    [Min(.1f)] public float walkingPace = 3;
    [Min(.1f)] public float sprintSeconds = 12;
    [Min(.1f)] public float recoverySeconds = 9;
    [Min(1)] public float exhaustedDrainMultiplier = 2;
    [Range(0,1)] public float remainingSprintBonus = .15f;
    [Min(.5f)] public float blackoutSeconds = 4;

    public float DrainRate(float fatigue) =>
        oxygenPerSecond * Mathf.Lerp(1, exhaustedDrainMultiplier, fatigue * fatigue);
}
