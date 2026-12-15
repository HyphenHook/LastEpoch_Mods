using System;

namespace LastEpoch_Hud.Scripts.Core.ExtraDamage;

/// <summary>
/// "Gain X% of damage as extra damage": the source damage with all its increases and more multipliers, the share of that,
/// then the increases and more multipliers of the resulting element. Generic bonuses are already in the source damage, so
/// only the element's own apply the second time.
/// </summary>
public static class GainAsExtra
{
    /// <summary>What the resulting element's own bonuses multiply by.</summary>
    /// <param name="ownIncreased">Increases that apply to the element and are not generic (2 = 200%).</param>
    /// <param name="ownMore">The product of the element's own more multipliers (1.3 = 30% more).</param>
    public static float ElementMultiplier(float ownIncreased, float ownMore)
    {
        float multiplier = (1f + ownIncreased) * ownMore;
        return float.IsFinite(multiplier) ? Math.Max(0f, multiplier) : 1f;
    }

    /// <summary>The damage gained from a hit's damage of one type.</summary>
    /// <param name="damage">That type's damage in the built hit, every bonus included.</param>
    /// <param name="share">The share gained (0.05 = 5%).</param>
    /// <param name="multiplier">From <see cref="ElementMultiplier" />, or 1 for damage gained as its own type.</param>
    public static float Gain(float damage, float share, float multiplier)
    {
        if (!(damage > 0f) || !(share > 0f) || !(multiplier > 0f)) return 0f;
        float gain = damage * share * multiplier;
        return float.IsFinite(gain) ? gain : 0f;
    }
}
