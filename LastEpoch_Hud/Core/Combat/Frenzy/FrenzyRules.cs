using System;
using System.Collections.Generic;

namespace LastEpoch_Hud.Scripts.Core.Frenzy;

/// <summary>The named numbers from FrenzyValues.csv. Anything missing keeps its default.</summary>
public static class FrenzyValues
{
    public const string MaxChargesName = "MaxCharges";
    public const string DurationName = "Duration";
    public const string AttackSpeedName = "AttackSpeedPerStack";
    public const string CastSpeedName = "CastSpeedPerStack";
    public const string ThrowingAttackSpeedName = "ThrowingAttackSpeedPerStack";
    public const string MovementSpeedName = "MovementSpeedPerStack";
    public const string MoreDamageName = "MoreDamagePerStack";
    public const string MirageCooldownMultiplierName = "ShadowMirageCooldownMultiplier";

    private static IReadOnlyDictionary<string, float> current;

    public static void Set(IReadOnlyDictionary<string, float> values) => current = values;

    public static float Get(string name, float fallback) =>
        current != null && current.TryGetValue(name, out float value) && float.IsFinite(value)
            ? value
            : fallback;

    /// <summary>Most Frenzy Charges at once (at least 1).</summary>
    public static int MaxCharges => Math.Max(1, (int)Math.Round(Get(MaxChargesName, 3)));

    /// <summary>Seconds after the last gained charge until every charge is lost.</summary>
    public static float Duration => Math.Max(0.1f, Get(DurationName, 6f));

    public static float AttackSpeed => Get(AttackSpeedName, .12f);
    public static float CastSpeed => Get(CastSpeedName, .12f);
    public static float ThrowingAttackSpeed => Get(ThrowingAttackSpeedName, .12f);
    public static float MovementSpeed => Get(MovementSpeedName, .06f);
    public static float MoreDamage => Get(MoreDamageName, .04f);

    /// <summary>Shadow Mirage Emblem: Lethal Mirage's cooldown is this many times as long (3 = 200% longer).</summary>
    public static float MirageCooldownMultiplier =>
        Math.Max(1f, Get(MirageCooldownMultiplierName, 3f));
}

/// <summary>
/// Frenzy Charges: every gain refreshes the timer of all charges; when the timer runs out every charge is lost.
/// Spending one keeps the timer as it is.
/// </summary>
public static class FrenzyRules
{
    /// <summary>Charges after gaining one, given the charges held now.</summary>
    public static int AfterGain(int charges) => AfterGain(charges, FrenzyValues.MaxCharges);

    /// <summary>Charges after gaining one, with a character's own maximum (raised by Essence of Tyranny).</summary>
    public static int AfterGain(int charges, int max) =>
        Math.Clamp(Math.Max(0, charges) + 1, 1, Math.Max(1, max));

    /// <summary>Most Frenzy Charges anyone can have: the base plus one for each of Heorot's three buffs.</summary>
    public static int AbsoluteMax => FrenzyValues.MaxCharges + 3;

    /// <summary>More Damage for the charges held: additive across charges (3 × 4% = 12%, not 1.04³).</summary>
    public static float MoreDamage(int charges) =>
        Math.Clamp(charges, 0, AbsoluteMax) * FrenzyValues.MoreDamage;

    /// <summary>Charges after spending one; false when there was none to spend.</summary>
    public static bool TrySpend(int charges, out int remaining)
    {
        remaining = Math.Max(0, charges);
        if (remaining == 0)
            return false;
        remaining--;
        return true;
    }

    /// <summary>
    /// Seconds the remaining charges keep after one is spent: the time left on the shared timer, or a full
    /// duration when the timer is unknown or already ran out (charges given by a test command).
    /// </summary>
    public static float RemainingAfterSpend(double expiresAt, double now)
    {
        double left = expiresAt - now;
        return double.IsFinite(left) && left > 0.05
            ? (float)Math.Min(left, FrenzyValues.Duration)
            : FrenzyValues.Duration;
    }

    /// <summary>Penalty text for the Emblem: "200% longer" for a multiplier of 3.</summary>
    public static string LongerPercent(float multiplier) =>
        Math.Round((Math.Max(1f, multiplier) - 1f) * 100f)
            .ToString(System.Globalization.CultureInfo.InvariantCulture);
}
