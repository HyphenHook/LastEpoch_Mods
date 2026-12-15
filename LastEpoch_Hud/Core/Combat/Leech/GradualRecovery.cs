using System;
using System.Collections.Generic;

namespace LastEpoch_Hud.Scripts.Core.Leech;

/// <summary>
/// Recovery that is paid out evenly over a time instead of at once, as the game’s leech is. Every amount added is its
/// own instance with its own time, so instances overlap and end one by one.
/// </summary>
public sealed class GradualRecovery
{
    private struct Instance
    {
        internal float Remaining, PerSecond;
    }

    private readonly List<Instance> instances = new();

    public void Add(float amount, float seconds)
    {
        if (!float.IsFinite(amount) || !float.IsFinite(seconds) || amount <= 0 || seconds <= 0) return;
        instances.Add(new Instance { Remaining = amount, PerSecond = amount / seconds });
    }

    /// <summary>What is due for the time that has passed.</summary>
    public float Take(float elapsed)
    {
        if (!(elapsed > 0)) return 0f;
        float due = 0f;
        for (int i = instances.Count - 1; i >= 0; i--)
        {
            var instance = instances[i];
            float share = Math.Min(instance.Remaining, instance.PerSecond * elapsed);
            due += share;
            instance.Remaining -= share;
            if (instance.Remaining <= instance.PerSecond * .0001f) instances.RemoveAt(i);
            else instances[i] = instance;
        }
        return due;
    }

    public void Clear() => instances.Clear();
}
