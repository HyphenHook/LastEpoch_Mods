using System;
using LastEpoch_Hud.Scripts.Core.Heorot;
using LastEpoch_Hud.Scripts.Core.Tuning;

namespace LastEpoch_Hud.Scripts.Core.Uhkeiros;

/// <summary>
/// Fossilized Marrow of Uhkeiros: one Jewel unique that grants Uhkeiros’s Blight, Uhkeiros’s Harvest and Uhkeiros’s Undeath
/// in any combination. It works like the boss Cores, so the combination is a protected roll read with their bands.
/// </summary>
public static class UhkeirosMarrowRules
{
    public const string Name = "Fossilized Marrow of Uhkeiros";
    public const ushort UniqueId = 524;
    public const int TimelineLevel = 100;

    public static double DropChance => Math.Clamp(Tunables.Get("UhkeirosMarrow.DropChance", .05), 0, 1);
    public static double[] VariantWeights => Tunables.Series("UhkeirosMarrow.VariantWeight", new[] { 80d, 15d, 5d });

    public static bool IsMarrowUnique(int uniqueId) => uniqueId == UniqueId;

    /// <summary>The buffs (1 Blight, 2 Harvest, 4 Undeath) a stored roll stands for.</summary>
    public static int MaskForRoll(int roll) => HeorotCoreRules.MaskForRoll(roll);

    public static byte RollForMask(int mask, int jitter) => HeorotCoreRules.RollForMask(mask, jitter);

    /// <summary>
    /// Drops from the boss of an Empowered level-100 Reign of Dragons monolith (the caller checks the timeline and Empowered).
    /// </summary>
    public static bool CanDrop(bool offline, bool boss, bool minion, bool timelineBossEncounter,
        bool dragonTimeline, int timelineLevel) =>
        offline && boss && !minion && timelineBossEncounter && dragonTimeline && timelineLevel == TimelineLevel;
}
