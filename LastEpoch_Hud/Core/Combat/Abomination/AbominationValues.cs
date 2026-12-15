using System;
using System.Collections.Generic;

namespace LastEpoch_Hud.Scripts.Core.Abomination;

/// <summary>The named numbers from AbominationValues.csv. Anything missing from the file keeps its built-in default.</summary>
public static class AbominationValues
{
    private static IReadOnlyDictionary<string, float> current;

    public static void Set(IReadOnlyDictionary<string, float> values) => current = values;

    private static float Get(string name, float fallback) =>
        current != null && current.TryGetValue(name, out float value) ? value : fallback;

    /// <summary>Amalgamation of Flesh: share of maximum Health gained as Thorns (0.15 = 15%).</summary>
    public static float ThornsHealthShare => Math.Max(0f, Get("ThornsHealthShare", .15f));
    /// <summary>Abomination’s Convulsion: share of Physical damage dealt that is leeched as Health.</summary>
    public static float PhysicalLeech => Math.Max(0f, Get("PhysicalLeech", .006f));
    /// <summary>Assimilation of Strength: how much bigger the character gets (0.05 = 5%).</summary>
    public static float CharacterSize => Math.Clamp(Get("CharacterSize", .05f), 0f, 1f);

    public static float Thorns(float maximumHealth) =>
        float.IsFinite(maximumHealth) && maximumHealth > 0 ? (float)Math.Round(maximumHealth * ThornsHealthShare) : 0f;
}
