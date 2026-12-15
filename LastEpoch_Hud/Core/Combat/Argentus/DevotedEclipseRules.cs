using System;
using LastEpoch_Hud.Scripts.Core.Heorot;
using LastEpoch_Hud.Scripts.Core.Tuning;

namespace LastEpoch_Hud.Scripts.Core.Argentus;

/// <summary>
/// Devoted Eclipse: one Jewel unique that grants Power of Solarum, Fragment of Heorot and Arrogance of Osprix in any
/// combination. It works like the boss Cores, so the combination is a protected roll read with their bands.
/// </summary>
public static class DevotedEclipseRules
{
    public const string Name = "Devoted Eclipse";
    public const ushort UniqueId = 526;
    public const int TimelineLevel = 100;

    public static double DropChance => Math.Clamp(Tunables.Get("DevotedEclipse.DropChance", .05), 0, 1);
    public static double[] VariantWeights => Tunables.Series("DevotedEclipse.VariantWeight", new[] { 80d, 15d, 5d });

    public static bool IsEclipseUnique(int uniqueId) => uniqueId == UniqueId;

    /// <summary>The buffs (1 Solarum, 2 Heorot, 4 Osprix) a stored roll stands for.</summary>
    public static int MaskForRoll(int roll) => HeorotCoreRules.MaskForRoll(roll);

    public static byte RollForMask(int mask, int jitter) => HeorotCoreRules.RollForMask(mask, jitter);

    /// <summary>Drops from the boss of an Empowered level-100 The Stolen Lance monolith (the caller checks the timeline and Empowered).</summary>
    public static bool CanDrop(bool offline, bool boss, bool minion, bool timelineBossEncounter,
        bool stolenLanceTimeline, int timelineLevel) =>
        offline && boss && !minion && timelineBossEncounter && stolenLanceTimeline && timelineLevel == TimelineLevel;
}
