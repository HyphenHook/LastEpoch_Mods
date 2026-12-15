using System;
using System.Collections.Generic;

namespace LastEpoch_Hud.Scripts.Core.Uhkeiros;

/// <summary>Soulpin stacks on each enemy: they build up, run out together if not renewed, and are used up at the maximum.</summary>
public sealed class SoulpinCounter
{
    private readonly Dictionary<IntPtr, (int Stacks, double Until)> pinned = new();

    // Enemies that have just burst, and when they can be pinned again.
    private readonly Dictionary<IntPtr, double> ready = new();

    public int Count => pinned.Count;

    /// <summary>Whether this enemy has burst so lately that it takes no new stacks yet.</summary>
    public bool Resting(IntPtr enemy, double now) => ready.TryGetValue(enemy, out double at) && now < at;

    /// <summary>Starts the wait that follows a burst.</summary>
    public void Rest(IntPtr enemy, double now, float cooldown) => ready[enemy] = now + cooldown;

    public int StacksOn(IntPtr enemy, double now) =>
        pinned.TryGetValue(enemy, out var pin) && now < pin.Until ? pin.Stacks : 0;

    /// <summary>
    /// Adds one stack. Returns the stacks consumed: 0 while they are still building, or all of them once the maximum is
    /// reached, which leaves the enemy with none.
    /// </summary>
    public int Add(IntPtr enemy, double now, int maximum, float seconds)
    {
        int stacks = StacksOn(enemy, now) + 1;
        if (stacks >= maximum)
        {
            pinned.Remove(enemy);
            return stacks;
        }
        pinned[enemy] = (stacks, now + seconds);
        return 0;
    }

    public void Remove(IntPtr enemy)
    {
        pinned.Remove(enemy);
        ready.Remove(enemy);
    }

    /// <summary>Forgets the enemies whose stacks ran out.</summary>
    public void Prune(double now)
    {
        var expired = new List<IntPtr>();
        foreach (var pair in pinned)
            if (now >= pair.Value.Until) expired.Add(pair.Key);
        foreach (var enemy in expired) pinned.Remove(enemy);
        expired.Clear();
        foreach (var pair in ready)
            if (now >= pair.Value) expired.Add(pair.Key);
        foreach (var enemy in expired) ready.Remove(enemy);
    }

    public void Clear()
    {
        pinned.Clear();
        ready.Clear();
    }
}
