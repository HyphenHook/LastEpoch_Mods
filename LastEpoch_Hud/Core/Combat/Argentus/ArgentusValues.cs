using System;
using System.Collections.Generic;

namespace LastEpoch_Hud.Scripts.Core.Argentus;

/// <summary>The named numbers from ArgentusValues.csv.</summary>
public static class ArgentusValues
{
    private static IReadOnlyDictionary<string, float> current;

    public static void Set(IReadOnlyDictionary<string, float> values) => current = values;

    private static float Get(string name, float fallback) =>
        current != null && current.TryGetValue(name, out float value) && float.IsFinite(value) ? value : fallback;

    public static float PhysicalAsExtraFire => Math.Max(0f, Get("PhysicalAsExtraFire", .05f));
    public static float PhysicalAsExtraCold => Math.Max(0f, Get("PhysicalAsExtraCold", .05f));
}
