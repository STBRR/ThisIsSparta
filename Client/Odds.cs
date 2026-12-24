using System;

namespace ThisIsSparta.Client;

/// <summary>The numbers behind a kick. No game types, so it can be tested on its own.</summary>
internal static class Odds
{
    private const double MaxStrengthLevel = 51; // elite

    internal static double StrengthShare(int level) => Math.Clamp(level / MaxStrengthLevel, 0, 1);

    /// <summary>The door keeps its roll (0 to 1), so changing the settings in a raid still works.</summary>
    internal static int HitsNeeded(DoorSettings door, double roll)
    {
        var min = Math.Clamp(door.HitsToOpenMin, 1, 100);
        var max = Math.Clamp(door.HitsToOpenMax, min, 100);
        return Math.Min(max, min + (int)(roll * (max - min + 1)));
    }

    internal static double InstantOpenChance(DoorSettings door, StrengthSettings strength, int level)
    {
        var from = door.InstantOpenChancePercent;
        var share = strength.AffectsOpenChance ? StrengthShare(level) : 0;
        return Math.Clamp(from + (door.InstantOpenChancePercentAtMaxStrength - from) * share, 0, 100);
    }

    internal static double CircleSpeed(DoorSettings door, StrengthSettings strength, int level)
    {
        var slowdown = strength.AffectsCircleSpeed ? Math.Clamp(strength.CircleSlowdownPercentAtMaxStrength, 0, 90) / 100 * StrengthShare(level) : 0;
        return Math.Clamp(door.CircleSpeed * (1 - slowdown), 0.2, 20);
    }
}
