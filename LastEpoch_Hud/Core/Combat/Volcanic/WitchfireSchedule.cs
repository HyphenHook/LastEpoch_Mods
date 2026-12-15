using System;
using System.Collections.Generic;
using System.Linq;

namespace LastEpoch_Hud.Scripts.Core.Volcanic;

/// <summary>Keeps each enemy from being given Witchfire again before the interval is over.</summary>
public sealed class WitchfireSchedule
{
    private readonly Dictionary<IntPtr, double> ready = new();

    public int Count => ready.Count;

    /// <summary>True when this enemy may be given a stack now, which also starts its wait.</summary>
    public bool Take(IntPtr enemy, double now, double interval)
    {
        if (ready.TryGetValue(enemy, out double at) && now < at)
            return false;
        ready[enemy] = now + interval;
        return true;
    }

    public void Prune(double now)
    {
        foreach (var enemy in ready.Where(pair => now >= pair.Value).Select(pair => pair.Key).ToList())
            ready.Remove(enemy);
    }

    public void Clear() => ready.Clear();
}
