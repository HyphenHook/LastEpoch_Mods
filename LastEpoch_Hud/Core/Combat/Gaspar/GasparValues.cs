using System;
using System.Collections.Generic;

namespace LastEpoch_Hud.Scripts.Core.Gaspar;

/// <summary>The named numbers from GasparValues.csv. Anything missing from the file keeps its built-in default.</summary>
public static class GasparValues
{
    private static IReadOnlyDictionary<string, float> current;

    public static void Set(IReadOnlyDictionary<string, float> values) => current = values;

    private static float Get(string name, float fallback) =>
        current != null && current.TryGetValue(name, out float value) ? value : fallback;

    /// <summary>Gaspar’s Trinity: seconds before a new element is picked.</summary>
    public static float TrinityInterval => Math.Max(1f, Get("TrinityInterval", 5f));
    public static float ExplosionRadius => Math.Max(0f, Get("ExplosionRadius", 4f));
    /// <summary>Share of the dead enemy’s maximum health dealt as EACH of Fire, Cold and Lightning (0.01 = 1%).</summary>
    public static float ExplosionHealthShare => Math.Max(0f, Get("ExplosionHealthShare", .01f));
    public static float BarrierPerLevel => Math.Max(0f, Get("BarrierPerLevel", 40f));
    public static float BarrierDelay => Math.Max(0f, Get("BarrierDelay", 5f));
    public static float BarrierRefillSeconds => Math.Max(.1f, Get("BarrierRefillSeconds", 5f));
    public static float AuraRange => Math.Max(0f, Get("AuraRange", 10f));
    /// <summary>How much elemental resistance the aura takes from enemies (0.1 = 10%).</summary>
    public static float AuraResistance => Math.Max(0f, Get("AuraResistance", .1f));
}
