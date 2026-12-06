using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace LastEpoch_Hud.Scripts.Core.Heorot;

/// <summary>The lines an Essence of Tyranny can roll. The numbers are the stored IDs: never renumber them.</summary>
public enum TyrannyLine : byte
{
    MaxFrenzyPerHeorotEffect = 0,
    ColdDamagePerFrenzy = 1,
    FrenzyOnChill = 2,
    HeorotBuffEffect = 3,
    FrostbiteChance = 4,
    AddedColdPerFrenzy = 5,
    ChillImmunity = 6,
    ReducedColdDamageTaken = 7,
    WardThresholdPerOvercappedColdRes = 8,
    PhysicalToCold = 9,
}

/// <summary>One rolled line of an Essence: what it is and its value (already a fraction or a flat number).</summary>
public readonly record struct TyrannyRoll(TyrannyLine Line, float Value);

/// <summary>
/// Essence of Tyranny, a unique Jewel from the Harbinger of an Empowered Heorot monolith. It rolls three different lines.
/// Its unique rolls store them: bytes 0–2 are the lines, bytes 3–5 their value rolls (0–255 across the line's range).
/// </summary>
public static class EssenceOfTyrannyRules
{
    public const string Name = "Essence of Tyranny";
    public const ushort UniqueId = 509;
    public const int LineCount = 3;
    public const int StoredBytes = LineCount * 2;

    public static readonly TyrannyLine[] Lines = (TyrannyLine[])Enum.GetValues(typeof(TyrannyLine));

    /// <summary>The value range of a line (min = max for a fixed line). Fractions for percentages.</summary>
    public static (float Min, float Max) Range(TyrannyLine line) =>
        line switch
        {
            TyrannyLine.MaxFrenzyPerHeorotEffect => Value(line, 1, 1),
            TyrannyLine.ColdDamagePerFrenzy => Value(line, .25f, .25f),
            TyrannyLine.FrenzyOnChill => Value(line, .15f, .15f),
            TyrannyLine.HeorotBuffEffect => Value(line, .30f, .50f),
            TyrannyLine.FrostbiteChance => Value(line, 1.35f, 1.35f),
            TyrannyLine.AddedColdPerFrenzy => Value(line, 15, 35),
            TyrannyLine.ChillImmunity => Value(line, 1, 1),
            TyrannyLine.ReducedColdDamageTaken => Value(line, .10f, .25f),
            TyrannyLine.WardThresholdPerOvercappedColdRes => Value(line, 50, 75),
            TyrannyLine.PhysicalToCold => Value(line, .25f, 1f),
            _ => (0, 0),
        };

    private static IReadOnlyDictionary<string, float> overrides;

    /// <summary>Values from TyrannyValues.csv ("Line.Min" and "Line.Max", such as "HeorotBuffEffect.Min").</summary>
    public static void Set(IReadOnlyDictionary<string, float> values) => overrides = values;

    private static (float, float) Value(TyrannyLine line, float min, float max)
    {
        float lo = Get(line + ".Min", min),
            hi = Get(line + ".Max", max);
        return lo <= hi ? (lo, hi) : (hi, lo);
    }

    public static float Get(string name, float fallback) =>
        overrides != null && overrides.TryGetValue(name, out float value) && float.IsFinite(value)
            ? value
            : fallback;

    /// <summary>Chance (0–1) the Harbinger drops an Essence. A placeholder until drop rates are decided.</summary>
    public static double DropChance => Math.Clamp(Get("DropChance", .05f), 0, 1);

    public static bool IsEssenceUnique(int uniqueId) => uniqueId == UniqueId;

    /// <summary>The value a stored roll (0–255) gives on a line.</summary>
    public static float ValueOf(TyrannyLine line, byte roll)
    {
        var (min, max) = Range(line);
        return min + (max - min) * roll / 255f;
    }

    /// <summary>Three different lines, each with a value roll, as the item stores them.</summary>
    public static byte[] Roll(Random random)
    {
        if (random == null)
            throw new ArgumentNullException(nameof(random));
        var picks = Lines.OrderBy(_ => random.Next()).Take(LineCount).ToArray();
        var bytes = new byte[StoredBytes];
        for (int i = 0; i < LineCount; i++)
        {
            bytes[i] = (byte)picks[i];
            bytes[LineCount + i] = (byte)random.Next(256);
        }
        return bytes;
    }

    /// <summary>The lines stored on an item; empty when the rolls are missing or not an Essence's.</summary>
    public static IReadOnlyList<TyrannyRoll> Decode(IReadOnlyList<byte> rolls)
    {
        var result = new List<TyrannyRoll>();
        if (rolls == null || rolls.Count < StoredBytes)
            return result;
        var seen = new HashSet<byte>();
        for (int i = 0; i < LineCount; i++)
        {
            byte id = rolls[i];
            if (!Enum.IsDefined(typeof(TyrannyLine), id) || !seen.Add(id))
                return new List<TyrannyRoll>();
            var line = (TyrannyLine)id;
            result.Add(new TyrannyRoll(line, ValueOf(line, rolls[LineCount + i])));
        }
        return result;
    }

    /// <summary>A line whose value has a range (fixed lines have nothing to reroll).</summary>
    public static bool IsRanged(TyrannyLine line)
    {
        var (min, max) = Range(line);
        return max > min;
    }

    /// <summary>
    /// The stored bytes the Orb of Echoes may reroll: the value rolls of ranged lines. The line choices (bytes 0–2) and
    /// fixed lines never change.
    /// </summary>
    public static IReadOnlyList<int> RerollableBytes(IReadOnlyList<byte> rolls)
    {
        var lines = Decode(rolls);
        var result = new List<int>();
        for (int i = 0; i < lines.Count; i++)
            if (IsRanged(lines[i].Line))
                result.Add(LineCount + i);
        return result;
    }

    /// <summary>
    /// Attunement's multiplier (0.70–1.30) applied to the ranged lines; fixed lines keep their value. The result may go
    /// past a line's normal range; conversion is still capped at 100% where it is used.
    /// </summary>
    public static IReadOnlyList<TyrannyRoll> Attuned(IReadOnlyList<TyrannyRoll> lines, float factor)
    {
        if (lines == null)
            return new List<TyrannyRoll>();
        if (!float.IsFinite(factor) || factor <= 0f || factor == 1f)
            return lines;
        return lines
            .Select(roll => IsRanged(roll.Line) ? roll with { Value = roll.Value * factor } : roll)
            .ToList();
    }

    /// <summary>The tooltip line, worded as designed.</summary>
    public static string Text(TyrannyRoll roll) =>
        roll.Line switch
        {
            TyrannyLine.MaxFrenzyPerHeorotEffect => "+"
                + Flat(roll.Value)
                + " maximum Frenzy Charge per active Heorot effect",
            TyrannyLine.ColdDamagePerFrenzy => Percent(roll.Value)
                + "% increased Cold Damage per active Frenzy Charge while affected by Heorot's Power",
            TyrannyLine.FrenzyOnChill => Percent(roll.Value)
                + "% chance to gain a Frenzy Charge when you Chill an enemy while affected by Heorot's Energy",
            TyrannyLine.HeorotBuffEffect => Percent(roll.Value)
                + "% increased effect of Heorot's buffs",
            TyrannyLine.FrostbiteChance => "+"
                + Percent(roll.Value)
                + "% chance to inflict Frostbite on hit while affected by Heorot's Energy",
            TyrannyLine.AddedColdPerFrenzy => "+"
                + Flat(roll.Value)
                + " added Cold Damage per Frenzy Charge while affected by Heorot's Power",
            TyrannyLine.ChillImmunity =>
                "You are immune to Chill while affected by Heorot's Defence",
            TyrannyLine.ReducedColdDamageTaken => "You take "
                + Percent(roll.Value)
                + "% reduced Cold Damage while affected by Heorot's Defence",
            TyrannyLine.WardThresholdPerOvercappedColdRes => "+"
                + Flat(roll.Value)
                + " Ward Decay Threshold per 2% overcapped Cold Resistance while affected by Heorot's Defence",
            TyrannyLine.PhysicalToCold => Percent(roll.Value)
                + "% of Physical Damage converted to Cold Damage while affected by Heorot's Power",
            _ => "",
        };

    /// <summary>
    /// The Alt tooltip's context line under a line: how it works, with an example at <paramref name="charges" /> Frenzy
    /// Charges (the base maximum).
    /// </summary>
    public static string Explanation(TyrannyRoll roll, int charges) =>
        roll.Line switch
        {
            TyrannyLine.MaxFrenzyPerHeorotEffect =>
                "Heorot's Power, Energy and Defence each count. With all three active you can hold "
                    + (charges + 3 * (int)Math.Round(roll.Value))
                    + " Frenzy Charges instead of "
                    + charges
                    + ".",
            TyrannyLine.ColdDamagePerFrenzy => "With "
                + charges
                + " Frenzy Charges this is "
                + Percent(roll.Value * charges)
                + "% increased Cold Damage.",
            TyrannyLine.FrenzyOnChill =>
                "Rolls each time you apply or refresh Chill on an enemy, even one already at its maximum Chill. "
                    + "Gaining a charge refreshes the duration of all your Frenzy Charges.",
            TyrannyLine.HeorotBuffEffect =>
                "Increases every stat granted by Heorot's Power, Energy and Defence.",
            TyrannyLine.FrostbiteChance => FrostbiteExplanation(roll.Value),
            TyrannyLine.AddedColdPerFrenzy => "With "
                + charges
                + " Frenzy Charges this is +"
                + Flat(roll.Value * charges)
                + " added Cold Damage.",
            TyrannyLine.ChillImmunity => "Enemies cannot Chill you.",
            TyrannyLine.ReducedColdDamageTaken =>
                "Reduces all Cold Damage you take, on top of your Cold Resistance.",
            TyrannyLine.WardThresholdPerOvercappedColdRes =>
                "Counts each full 2% of Cold Resistance above your cap. With 85% Cold Resistance and a 75% cap that is 5 steps, for +"
                    + Flat(roll.Value * 5)
                    + " Ward Decay Threshold.",
            TyrannyLine.PhysicalToCold =>
                "Converted damage becomes Cold Damage and is increased by both your Physical and Cold Damage modifiers. "
                    + "Physical Damage that is not converted is only increased by Physical modifiers.",
            _ => "",
        };

    // Every full 100% inflicts a stack; the rest is the chance of one more.
    private static string FrostbiteExplanation(float chance)
    {
        int sure = (int)Math.Floor(chance + 1e-4f);
        float rest = chance - sure;
        string stacks = sure == 1 ? "1 stack" : sure + " stacks";
        if (sure <= 0)
            return "Each full 100% chance inflicts one stack of Frostbite.";
        return rest < .005f
            ? "Each full 100% chance inflicts one stack of Frostbite: this always inflicts "
                + stacks
                + "."
            : "Each full 100% chance inflicts one stack of Frostbite: this inflicts "
                + stacks
                + ", with a "
                + Percent(rest)
                + "% chance of one more.";
    }

    /// <summary>Ward Decay Threshold from overcapped Cold Resistance: whole 2% steps only. Resistances are fractions.</summary>
    public static float WardThreshold(float perStep, float uncappedResistance, float cap)
    {
        if (
            !float.IsFinite(uncappedResistance)
            || !float.IsFinite(cap)
            || uncappedResistance <= cap
        )
            return 0f;
        int steps = (int)Math.Floor((uncappedResistance - cap) * 100f / 2f + 1e-4f);
        return Math.Max(0, steps) * perStep;
    }

    /// <summary>
    /// Physical to Cold conversion of one hit, PoE style. The game has already scaled the hit: <paramref name="physical" />
    /// and <paramref name="cold" /> are its finished amounts. <paramref name="physicalScale" /> and <paramref name="coldScale" />
    /// are how much the hit scales 1 base Physical and 1 base Cold (1 + increased, times any more multipliers).
    /// Physical that stays Physical keeps its own scaling; converted Physical scales by increased Physical and increased
    /// Cold added together (1 + incP + incC = physicalScale + coldScale - 1). The share is capped at 100%.
    /// </summary>
    public static (float Physical, float Cold) Convert(
        float physical,
        float cold,
        float share,
        float physicalScale,
        float coldScale
    )
    {
        share = Math.Clamp(float.IsFinite(share) ? share : 0f, 0f, 1f);
        if (
            share <= 0f
            || !(physical > 0f)
            || !float.IsFinite(physical)
            || !(physicalScale > 0f)
            || !float.IsFinite(coldScale)
        )
            return (physical, cold);
        float combined = Math.Max(0f, physicalScale + coldScale - 1f);
        float converted = share * physical * combined / physicalScale;
        return (physical * (1f - share), cold + converted);
    }

    /// <summary>
    /// Whether one Chill gives a Frenzy Charge: <paramref name="roll" /> is a uniform 0–1 draw, so the charge comes with
    /// exactly the line's chance (capped at 100%). Every Chill you apply rolls once, including one on an enemy already at
    /// its most Chill stacks (the game still applies it, replacing the oldest stack).
    /// </summary>
    public static bool ChillGivesFrenzy(float chance, double roll) =>
        float.IsFinite(chance) && chance > 0f && roll < Math.Min(1f, chance);

    private static string Percent(float fraction) =>
        Math.Round(fraction * 100f).ToString(CultureInfo.InvariantCulture);

    private static string Flat(float value) =>
        Math.Round(value).ToString(CultureInfo.InvariantCulture);
}
