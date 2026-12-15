using System;
using LastEpoch_Hud.Scripts.Core.Heorot;
using LastEpoch_Hud.Scripts.Core.Tuning;

namespace LastEpoch_Hud.Scripts.Core.Gaspar;

/// <summary>
/// Gaspar’s Core: one Jewel unique that grants Gaspar’s Trinity, Gaspar’s Divergence and Gaspar’s Convergence in any
/// combination. It works like Heorot’s Core, so the combination is stored as a protected roll and read with the same bands.
/// </summary>
public static class GasparCoreRules
{
    public const string Name = "Voidspired Trinity";
    public const ushort UniqueId = 522;
    public const int TimelineLevel = 100;

    public static double DropChance => Math.Clamp(Tunables.Get("GasparCore.DropChance", .05), 0, 1);
    public static double[] VariantWeights => Tunables.Series("GasparCore.VariantWeight", new[] { 80d, 15d, 5d });

    public static bool IsCoreUnique(int uniqueId) => uniqueId == UniqueId;

    /// <summary>The buffs (1 Trinity, 2 Divergence, 4 Convergence) a stored roll stands for. The layout is Heorot’s Core’s.</summary>
    public static int MaskForRoll(int roll) => HeorotCoreRules.MaskForRoll(roll);

    public static byte RollForMask(int mask, int jitter) => HeorotCoreRules.RollForMask(mask, jitter);

    /// <summary>
    /// The Core drops from the boss of an Empowered level-100 monolith on Gaspar’s timeline (the caller checks the timeline
    /// and Empowered). The boss’s internal name is not known for certain, so it is not checked.
    /// </summary>
    public static bool CanDrop(bool offline, bool boss, bool minion, bool timelineBossEncounter,
        bool gasparTimeline, int timelineLevel) =>
        offline && boss && !minion && timelineBossEncounter && gasparTimeline && timelineLevel == TimelineLevel;
}
