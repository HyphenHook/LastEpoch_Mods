using System;
using System.Collections.Generic;

namespace LastEpoch_Hud.Scripts.Core.Uhkeiros;

/// <summary>The named numbers from UhkeirosValues.csv. Anything missing from the file keeps its built-in default.</summary>
public static class UhkeirosValues
{
    private static IReadOnlyDictionary<string, float> current;

    public static void Set(IReadOnlyDictionary<string, float> values) => current = values;

    private static float Get(string name, float fallback) =>
        current != null && current.TryGetValue(name, out float value) && float.IsFinite(value) ? value : fallback;

    /// <summary>Soulpin stacks an enemy holds before they burst.</summary>
    public static int SoulpinStacks => Math.Clamp((int)Math.Round(Get("SoulpinStacks", 6f)), 1, 100);
    /// <summary>How long the stacks last after the latest one.</summary>
    public static float SoulpinSeconds => Math.Max(.5f, Get("SoulpinSeconds", 10f));

    /// <summary>How long after a burst an enemy takes no new Soulpin stacks.</summary>
    public static float SoulpinCooldown => Math.Max(0f, Get("SoulpinCooldown", 3f));
    /// <summary>Share of the enemy’s maximum Health each consumed stack deals, before the wearer’s bonuses (0.0003 = 0.03%).</summary>
    public static float HealthSharePerStack => Math.Max(0f, Get("HealthSharePerStack", .0003f));
    /// <summary>Share of maximum Health a kill restores with Undeath.</summary>
    public static float KillHealShare => Math.Clamp(Get("KillHealShare", .04f), 0f, 1f);
    /// <summary>Extra minions each limited summon may have with Harvest.</summary>
    public static int ExtraMinions => Math.Clamp((int)Math.Round(Get("ExtraMinions", 2f)), 0, 20);

    /// <summary>Extra totems each limited totem skill may have with Harvest.</summary>
    public static int ExtraTotems => Math.Clamp((int)Math.Round(Get("ExtraTotems", 2f)), 0, 20);

    /// <summary>The burst’s share of the enemy’s Health, before bonuses and added damage.</summary>
    public static float BurstDamage(float maximumHealth, int stacks) =>
        float.IsFinite(maximumHealth) && maximumHealth > 0 && stacks > 0 ? maximumHealth * HealthSharePerStack * stacks : 0f;
}
