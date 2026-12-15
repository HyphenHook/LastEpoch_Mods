using System;
using System.Collections.Generic;

namespace LastEpoch_Hud.Scripts.Core.Rahyeh;

/// <summary>The named numbers from RahyehValues.csv. Anything missing from the file keeps its built-in default.</summary>
public static class RahyehValues
{
    private static IReadOnlyDictionary<string, float> current;

    public static void Set(IReadOnlyDictionary<string, float> values) => current = values;

    private static float Get(string name, float fallback) =>
        current != null && current.TryGetValue(name, out float value) && float.IsFinite(value) ? value : fallback;

    public static float FireLeech => Math.Max(0f, Get("FireLeech", .006f));
    public static float IgniteAttackersChance => Math.Max(0f, Get("IgniteAttackersChance", 1f));
    /// <summary>Solar Ground: how long a patch burns, how many there can be, its size, and the steps between patches.</summary>
    public static float GroundSeconds => Math.Max(.1f, Get("GroundSeconds", 2f));
    public static int GroundMax => Math.Clamp((int)Get("GroundMax", 8f), 1, 32);
    public static float GroundRadius => Math.Max(.1f, Get("GroundRadius", 1.2f));
    public static float GroundSpacing => Math.Max(.1f, Get("GroundSpacing", 1.2f));
    /// <summary>Solar Ground: seconds between the Ignites of an enemy standing on it.</summary>
    public static float GroundIgniteInterval => Math.Max(.1f, Get("GroundIgniteInterval", 3f));
    /// <summary>Solar Combustion: the Fire damage one burn deals before the character’s bonuses, and how long that takes.</summary>
    public static float CombustionDamage => Math.Max(0f, Get("CombustionDamage", 400f));
    public static float CombustionSeconds => Math.Max(1f, Get("CombustionSeconds", 2f));
    public static float CombustionResistance => Math.Max(0f, Get("CombustionResistance", .1f));
    /// <summary>Fire damage each Ignite on an attacker carries, per 1% of the wearer's uncapped Fire Resistance.</summary>
    public static float IgniteDamagePerResistance => Math.Max(0f, Get("IgniteDamagePerResistance", 50f));

    /// <summary>The Fire damage of one Ignite on an attacker, for a wearer with this uncapped Fire Resistance (0.75 = 75%, 1.2 = 120%).</summary>
    public static float IgniteDamage(float fireResistance) =>
        float.IsFinite(fireResistance) && fireResistance > 0 ? fireResistance * 100f * IgniteDamagePerResistance : 0f;

    /// <summary>Health returned for a hit with the given Fire damage.</summary>
    public static float LeechedHealth(float fireDamage) =>
        float.IsFinite(fireDamage) ? Math.Max(0f, fireDamage) * FireLeech : 0f;

    /// <summary>How many Ignite stacks an attacker gets: the whole part of the chance, plus one more with the chance’s remainder.</summary>
    public static int IgniteStacks(float chance, double roll)
    {
        if (!float.IsFinite(chance) || chance <= 0) return 0;
        int whole = (int)Math.Floor(chance);
        return whole + (roll < chance - whole ? 1 : 0);
    }
}
