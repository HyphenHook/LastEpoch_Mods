using System;
using System.Collections.Generic;

namespace LastEpoch_Hud.Scripts.Core.Lagon;

/// <summary>
/// The named numbers from LagonValues.csv, and the arithmetic of the lines no native stat can express.
/// Anything missing from the file keeps its built-in default.
/// </summary>
public static class LagonValues
{
    public const string EchoShareName = "EchoShare";
    public const string LeechedWardShareName = "LeechedWardShare";
    public const string CriticalVulnerabilityRangeName = "CriticalVulnerabilityRange";
    public const string CriticalVulnerabilityIntervalName = "CriticalVulnerabilityInterval";
    public const string WardPerResistanceName = "WardPerResistance";
    public const string WardCooldownName = "WardCooldown";

    private static IReadOnlyDictionary<string, float> current;

    public static void Set(IReadOnlyDictionary<string, float> values) => current = values;

    public static float Get(string name, float fallback) =>
        current != null && current.TryGetValue(name, out float value) ? value : fallback;

    /// <summary>Lagon’s Tempest: the share of a hit that echoes when the target is at its maximum Shock stacks (0.3 = 30%).</summary>
    public static float EchoShare => Math.Max(0f, Get(EchoShareName, .3f));

    /// <summary>Lagon’s Conduit: the share of Lightning damage dealt that comes back as Ward (0.006 = 0.6%).</summary>
    public static float LeechedWardShare => Math.Max(0f, Get(LeechedWardShareName, .006f));

    /// <summary>Lagon’s Conduit: how far from the wearer enemies are made Critically Vulnerable, in metres.</summary>
    public static float CriticalVulnerabilityRange => Math.Max(0f, Get(CriticalVulnerabilityRangeName, 10f));

    /// <summary>Lagon’s Conduit: seconds between those pulses.</summary>
    public static float CriticalVulnerabilityInterval => Math.Max(.1f, Get(CriticalVulnerabilityIntervalName, 1f));

    /// <summary>Lagon’s Grounding: Ward gained per 1% of uncapped Lightning Resistance, when hit by Lightning damage.</summary>
    public static float WardPerResistance => Math.Max(0f, Get(WardPerResistanceName, 50f));

    /// <summary>Lagon’s Grounding: seconds before it can grant Ward again.</summary>
    public static float WardCooldown => Math.Max(0f, Get(WardCooldownName, 3f));

    /// <summary>The damage of an echo of a hit that dealt <paramref name="damage" />.</summary>
    public static float Echo(float damage) => float.IsFinite(damage) && damage > 0 ? damage * EchoShare : 0f;

    /// <summary>Whether a target with these Shock stacks is at its maximum. A limit of 0 or less means no limit, so never.</summary>
    public static bool AtMaximumShock(float stacks, int limit) => limit > 0 && float.IsFinite(stacks) && stacks >= limit;

    /// <summary>The Ward a hit with this Lightning damage gives the attacker.</summary>
    public static float LeechedWard(float lightningDamage) =>
        float.IsFinite(lightningDamage) && lightningDamage > 0 ? lightningDamage * LeechedWardShare : 0f;

    /// <summary>The Ward gained when hit by Lightning, for a wearer with this uncapped Lightning Resistance (0.75 = 75%, 1.2 = 120%).</summary>
    public static float WardWhenHit(float lightningResistance) =>
        float.IsFinite(lightningResistance) && lightningResistance > 0 ? lightningResistance * 100f * WardPerResistance : 0f;
}

/// <summary>Lets something happen at most once per cooldown. The caller supplies the clock, so it can be tested.</summary>
public sealed class Cooldown
{
    private double readyAt = double.NegativeInfinity;

    /// <summary>True, and starts the cooldown, if it is over at <paramref name="now" />.</summary>
    public bool TryUse(double now, double seconds)
    {
        if (now < readyAt) return false;
        readyAt = now + Math.Max(0, seconds);
        return true;
    }

    public void Reset() => readyAt = double.NegativeInfinity;
}
