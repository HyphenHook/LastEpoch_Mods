using System;

namespace LastEpoch_Hud.Scripts.Core.Gaspar;

/// <summary>
/// Gaspar’s Convergence: a pool that absorbs only Fire, Cold and Lightning damage. It starts empty and, once no elemental
/// hit has landed for the delay, refills evenly. The caller supplies the clock, so it can be tested.
/// </summary>
public sealed class ElementalBarrier
{
    private double lastHit = double.NegativeInfinity;
    private double updated = double.NaN;

    public float Amount { get; private set; }

    public void Reset()
    {
        Amount = 0f;
        lastHit = double.NegativeInfinity;
        updated = double.NaN;
    }

    /// <summary>Refills for the time since the last call, counting only the part after the quiet delay.</summary>
    public void Update(double now, float maximum, float delay, float refillSeconds)
    {
        if (!float.IsFinite(maximum) || maximum < 0) maximum = 0;
        double from = Math.Max(double.IsNaN(updated) ? now : updated, lastHit + delay);
        if (now > from) Amount += (float)(maximum / Math.Max(.1f, refillSeconds) * (now - from));
        Amount = Math.Min(Amount, maximum);
        updated = now;
    }

    /// <summary>
    /// Takes an elemental hit: returns the share of <paramref name="raw" /> the barrier does not absorb (1 = all of it).
    /// The barrier pays the damage as it would land after <paramref name="resistance" /> (0.75 = 75%).
    /// </summary>
    public float Absorb(double now, float raw, float resistance)
    {
        if (!float.IsFinite(raw) || raw <= 0) return 1f;
        lastHit = now;
        float resisted = float.IsFinite(resistance) ? Math.Clamp(resistance, -1f, .99f) : 0f;
        float landed = raw * (1f - resisted);
        float absorbed = Math.Min(Amount, landed);
        Amount -= absorbed;
        return 1f - absorbed / landed;
    }
}
