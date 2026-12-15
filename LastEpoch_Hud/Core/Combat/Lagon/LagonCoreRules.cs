using System;
using LastEpoch_Hud.Scripts.Core.Heorot;
using LastEpoch_Hud.Scripts.Core.Tuning;

namespace LastEpoch_Hud.Scripts.Core.Lagon;

/// <summary>
/// Lagon’s Core: one Jewel unique that grants Lagon’s Tempest, Lagon’s Conduit and Lagon’s Grounding in any combination.
/// It works like Heorot’s Core, so the combination is stored as a protected roll and read with the same bands.
/// </summary>
public static class LagonCoreRules
{
    public const string Name = "Coralized Stormpearl";
    public const ushort UniqueId = 521;
    public const int TimelineLevel = 100;

    public static double DropChance => Math.Clamp(Tunables.Get("LagonCore.DropChance", .05), 0, 1);
    public static double[] VariantWeights => Tunables.Series("LagonCore.VariantWeight", new[] { 80d, 15d, 5d });

    public static bool IsCoreUnique(int uniqueId) => uniqueId == UniqueId;

    /// <summary>The buffs (1 Tempest, 2 Conduit, 4 Grounding) a stored roll stands for. The roll layout is Heorot’s Core’s.</summary>
    public static int MaskForRoll(int roll) => HeorotCoreRules.MaskForRoll(roll);

    public static byte RollForMask(int mask, int jitter) => HeorotCoreRules.RollForMask(mask, jitter);

    /// <summary>The Core drops from Lagon at the end of an Empowered level-100 monolith fight (the caller checks Empowered).</summary>
    public static bool CanDrop(bool offline, bool boss, bool minion, bool timelineBossEncounter,
        bool lagonTimeline, int timelineLevel, string actorName) =>
        offline && boss && !minion && timelineBossEncounter && lagonTimeline && timelineLevel == TimelineLevel
        && actorName != null && actorName.IndexOf("Lagon", StringComparison.OrdinalIgnoreCase) >= 0;
}
