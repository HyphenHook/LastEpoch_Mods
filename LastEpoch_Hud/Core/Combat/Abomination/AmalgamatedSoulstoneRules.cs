using System;
using LastEpoch_Hud.Scripts.Core.Heorot;
using LastEpoch_Hud.Scripts.Core.Tuning;

namespace LastEpoch_Hud.Scripts.Core.Abomination;

/// <summary>
/// Amalgamated Soulstone: one Jewel unique that grants Amalgamation of Flesh, Assimilation of Strength and Abomination’s
/// Convulsion in any combination. It works like the boss Cores, so the combination is a protected roll read with their bands.
/// </summary>
public static class AmalgamatedSoulstoneRules
{
    public const string Name = "Amalgamated Soulstone";
    public const ushort UniqueId = 523;
    public const int TimelineLevel = 100;

    public static double DropChance => Math.Clamp(Tunables.Get("AmalgamatedSoulstone.DropChance", .05), 0, 1);
    public static double[] VariantWeights => Tunables.Series("AmalgamatedSoulstone.VariantWeight", new[] { 80d, 15d, 5d });

    public static bool IsSoulstoneUnique(int uniqueId) => uniqueId == UniqueId;

    /// <summary>The buffs (1 Amalgamation, 2 Assimilation, 4 Convulsion) a stored roll stands for.</summary>
    public static int MaskForRoll(int roll) => HeorotCoreRules.MaskForRoll(roll);

    public static byte RollForMask(int mask, int jitter) => HeorotCoreRules.RollForMask(mask, jitter);

    /// <summary>
    /// Drops from the boss of an Empowered level-100 Fall of the Outcasts monolith (the caller checks the timeline and
    /// Empowered).
    /// </summary>
    public static bool CanDrop(bool offline, bool boss, bool minion, bool timelineBossEncounter,
        bool outcastsTimeline, int timelineLevel) =>
        offline && boss && !minion && timelineBossEncounter && outcastsTimeline && timelineLevel == TimelineLevel;
}
