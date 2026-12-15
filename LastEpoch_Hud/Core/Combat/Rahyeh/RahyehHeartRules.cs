using System;
using LastEpoch_Hud.Scripts.Core.Heorot;
using LastEpoch_Hud.Scripts.Core.Tuning;

namespace LastEpoch_Hud.Scripts.Core.Rahyeh;

/// <summary>
/// Heart of Solarum: one Jewel unique that grants Rahyeh’s Sunfall, Rahyeh’s Glory and Rahyeh’s Endless Sky in any
/// combination. It works like the boss Cores, so the combination is a protected roll read with their bands.
/// </summary>
public static class RahyehHeartRules
{
    public const string Name = "Heart of Solarum";
    public const ushort UniqueId = 525;
    public const int TimelineLevel = 100;

    public static double DropChance => Math.Clamp(Tunables.Get("RahyehHeart.DropChance", .05), 0, 1);
    public static double[] VariantWeights => Tunables.Series("RahyehHeart.VariantWeight", new[] { 80d, 15d, 5d });

    public static bool IsHeartUnique(int uniqueId) => uniqueId == UniqueId;

    /// <summary>The buffs (1 Sunfall, 2 Glory, 4 Endless Sky) a stored roll stands for.</summary>
    public static int MaskForRoll(int roll) => HeorotCoreRules.MaskForRoll(roll);

    public static byte RollForMask(int mask, int jitter) => HeorotCoreRules.RollForMask(mask, jitter);

    /// <summary>Drops from the boss of an Empowered level-100 The Black Sun monolith (the caller checks the timeline and Empowered).</summary>
    public static bool CanDrop(bool offline, bool boss, bool minion, bool timelineBossEncounter,
        bool blackSunTimeline, int timelineLevel) =>
        offline && boss && !minion && timelineBossEncounter && blackSunTimeline && timelineLevel == TimelineLevel;
}
