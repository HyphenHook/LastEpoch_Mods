using System;

namespace LastEpoch_Hud.Core.Testing;

/// <summary>The damage types a developer can hit the character with, in the game's own order, and how much one hit deals.</summary>
public static class SelfDamageRules
{
    /// <summary>Names in the game's DamageType order: the position is the index into a damage array.</summary>
    public static readonly string[] Types = { "Physical", "Fire", "Cold", "Lightning", "Necrotic", "Void", "Poison" };

    /// <summary>The damage of one hit: a flat number, or a share of maximum life (50 = half). Never negative or not a number.</summary>
    public static float Amount(bool percentOfMaxLife, float value, float maxLife)
    {
        if (!float.IsFinite(value) || value <= 0) return 0f;
        if (!percentOfMaxLife) return value;
        if (!float.IsFinite(maxLife) || maxLife <= 0) return 0f;
        return maxLife * Math.Min(value, 100f) / 100f;
    }

    public static bool IsType(int index) => index >= 0 && index < Types.Length;
}
