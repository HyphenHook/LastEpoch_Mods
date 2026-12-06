using LastEpoch_Hud.Scripts.Core.Heorot;
using LastEpoch_Hud.Tests.Support;

namespace LastEpoch_Hud.Tests.Core.Heorot;

public sealed class EssenceOfTyrannyRulesTests
{
    [Fact]
    public void AnEssenceRollsThreeDifferentLines()
    {
        EssenceOfTyrannyRules.Set(new Dictionary<string, float>());
        var random = new Random(7);
        for (int i = 0; i < 500; i++)
        {
            var lines = EssenceOfTyrannyRules.Decode(EssenceOfTyrannyRules.Roll(random));
            Assert.Equal(3, lines.Count);
            Assert.Equal(3, lines.Select(l => l.Line).Distinct().Count());
        }
    }

    [Fact]
    public void EveryLineCanRoll()
    {
        var random = new Random(3);
        var seen = new HashSet<TyrannyLine>();
        for (int i = 0; i < 2000; i++)
            foreach (var roll in EssenceOfTyrannyRules.Decode(EssenceOfTyrannyRules.Roll(random)))
                seen.Add(roll.Line);
        Assert.Equal(EssenceOfTyrannyRules.Lines.Length, seen.Count);
        Assert.Equal(10, EssenceOfTyrannyRules.Lines.Length); // max Cold Resistance was dropped: the game has no such stat
    }

    [Fact]
    public void BadRollsDecodeToNothing()
    {
        Assert.Empty(EssenceOfTyrannyRules.Decode(null));
        Assert.Empty(EssenceOfTyrannyRules.Decode(new byte[] { 0, 1 }));
        Assert.Empty(EssenceOfTyrannyRules.Decode(new byte[] { 0, 0, 1, 9, 9, 9 })); // a line twice
        Assert.Empty(EssenceOfTyrannyRules.Decode(new byte[] { 0, 1, 99, 9, 9, 9 })); // an unknown line
    }

    [Fact]
    public void ValuesSpanTheirRanges()
    {
        EssenceOfTyrannyRules.Set(new Dictionary<string, float>());
        Assert.Equal(.30f, EssenceOfTyrannyRules.ValueOf(TyrannyLine.HeorotBuffEffect, 0), 4);
        Assert.Equal(.50f, EssenceOfTyrannyRules.ValueOf(TyrannyLine.HeorotBuffEffect, 255), 4);
        Assert.Equal(15f, EssenceOfTyrannyRules.ValueOf(TyrannyLine.AddedColdPerFrenzy, 0), 4);
        Assert.Equal(35f, EssenceOfTyrannyRules.ValueOf(TyrannyLine.AddedColdPerFrenzy, 255), 4);
        Assert.Equal(1.35f, EssenceOfTyrannyRules.ValueOf(TyrannyLine.FrostbiteChance, 77), 4);
    }

    [Fact]
    public void LinesReadAsDesigned()
    {
        EssenceOfTyrannyRules.Set(new Dictionary<string, float>());
        Assert.Equal(
            "You take 65% reduced Cold Damage while affected by Heorot's Defence",
            EssenceOfTyrannyRules.Text(new TyrannyRoll(TyrannyLine.ReducedColdDamageTaken, .65f))
        );
        Assert.Equal(
            "+135% chance to inflict Frostbite on hit while affected by Heorot's Energy",
            EssenceOfTyrannyRules.Text(new TyrannyRoll(TyrannyLine.FrostbiteChance, 1.35f))
        );
        Assert.All(
            EssenceOfTyrannyRules.Lines,
            line => Assert.NotEmpty(EssenceOfTyrannyRules.Text(new TyrannyRoll(line, 1)))
        );
    }

    [Fact]
    public void ConvertedPhysicalAddsPhysicalAndColdIncreases()
    {
        // 100 base Physical, 20 base Cold, 40% increased Physical, 60% increased Cold, 50% converted.
        var (physical, cold) = EssenceOfTyrannyRules.Convert(140f, 32f, .5f, 1.4f, 1.6f);
        Assert.Equal(70f, physical, 3); // the kept half keeps only its Physical increase
        Assert.Equal(132f, cold, 3); // 32 native Cold + 50 base x (1 + 0.4 + 0.6)
    }

    [Fact]
    public void ConversionIsCappedAndSafe()
    {
        var (physical, cold) = EssenceOfTyrannyRules.Convert(140f, 0f, 1.5f, 1.4f, 1.6f);
        Assert.Equal(0f, physical, 3);
        Assert.Equal(200f, cold, 3); // 100% at most
        Assert.Equal((140f, 5f), EssenceOfTyrannyRules.Convert(140f, 5f, 0f, 1.4f, 1.6f));
        Assert.Equal((140f, 5f), EssenceOfTyrannyRules.Convert(140f, 5f, .5f, 0f, 1.6f)); // unknown scaling: unchanged
        Assert.Equal((0f, 5f), EssenceOfTyrannyRules.Convert(0f, 5f, .5f, 1.4f, 1.6f));
    }

    [Fact]
    public void EchoesOnlyRerollTheValuesOfRangedLines()
    {
        EssenceOfTyrannyRules.Set(new Dictionary<string, float>());
        // Lines: max Frenzy (fixed), Heorot buff effect (30-50%), reduced Cold taken (10-25%).
        var rolls = new byte[] { 0, 3, 7, 10, 20, 30 };
        Assert.Equal(new[] { 4, 5 }, EssenceOfTyrannyRules.RerollableBytes(rolls));
        // All fixed lines: nothing to reroll. The line bytes 0-2 are never rerollable.
        Assert.Empty(EssenceOfTyrannyRules.RerollableBytes(new byte[] { 0, 1, 2, 9, 9, 9 }));
        Assert.Empty(EssenceOfTyrannyRules.RerollableBytes(new byte[] { 0, 0, 0, 0, 0, 0 }));
        Assert.True(EssenceOfTyrannyRules.IsRanged(TyrannyLine.PhysicalToCold));
        Assert.False(EssenceOfTyrannyRules.IsRanged(TyrannyLine.ChillImmunity));
    }

    [Fact]
    public void AttunementScalesOnlyRangedLines()
    {
        EssenceOfTyrannyRules.Set(new Dictionary<string, float>());
        var lines = new[]
        {
            new TyrannyRoll(TyrannyLine.MaxFrenzyPerHeorotEffect, 1f),
            new TyrannyRoll(TyrannyLine.ReducedColdDamageTaken, .25f),
            new TyrannyRoll(TyrannyLine.AddedColdPerFrenzy, 20f),
        };
        var attuned = EssenceOfTyrannyRules.Attuned(lines, 1.3f);
        Assert.Equal(1f, attuned[0].Value); // fixed: untouched
        Assert.Equal(.325f, attuned[1].Value, 4); // may pass the normal 25% maximum
        Assert.Equal(26f, attuned[2].Value, 4);
        Assert.Same(lines, EssenceOfTyrannyRules.Attuned(lines, 1f));
        Assert.Same(lines, EssenceOfTyrannyRules.Attuned(lines, float.NaN));
    }

    [Fact]
    public void WardThresholdCountsWholeStepsOfOvercap()
    {
        Assert.Equal(0f, EssenceOfTyrannyRules.WardThreshold(60, .75f, .75f));
        Assert.Equal(0f, EssenceOfTyrannyRules.WardThreshold(60, .76f, .75f));
        Assert.Equal(60f, EssenceOfTyrannyRules.WardThreshold(60, .77f, .75f));
        Assert.Equal(300f, EssenceOfTyrannyRules.WardThreshold(60, .85f, .75f));
        Assert.Equal(0f, EssenceOfTyrannyRules.WardThreshold(60, float.NaN, .75f));
    }

    [Fact]
    public void TheShippedTableMatchesTheDefaultsAndIsRead()
    {
        var errors = new List<string>();
        var table = HeorotTable.ParseValues(
            File.ReadAllText(
                Path.Combine(GameEnvironment.ModProjectDir, "Data", "TyrannyValues.csv")
            ),
            errors
        );
        Assert.Empty(errors);
        try
        {
            EssenceOfTyrannyRules.Set(new Dictionary<string, float>());
            var defaults = Snapshot();
            EssenceOfTyrannyRules.Set(table);
            Assert.Equal(defaults, Snapshot());
            foreach (string name in table.Keys)
            {
                EssenceOfTyrannyRules.Set(
                    new Dictionary<string, float>(table) { [name] = table[name] + 0.01f }
                );
                Assert.False(
                    defaults.SequenceEqual(Snapshot()),
                    name + " changes nothing, so the code does not read it."
                );
            }
        }
        finally
        {
            EssenceOfTyrannyRules.Set(new Dictionary<string, float>());
        }
    }

    private static object[] Snapshot() =>
        EssenceOfTyrannyRules
            .Lines.SelectMany(line =>
                new object[]
                {
                    EssenceOfTyrannyRules.Range(line).Min,
                    EssenceOfTyrannyRules.Range(line).Max,
                }
            )
            .Append(EssenceOfTyrannyRules.DropChance)
            .ToArray();

    [Fact]
    public void FrenzyOnChillIsFifteenPercent()
    {
        var (min, max) = EssenceOfTyrannyRules.Range(TyrannyLine.FrenzyOnChill);
        Assert.Equal(.15f, min, 4);
        Assert.Equal(.15f, max, 4);
        Assert.False(EssenceOfTyrannyRules.IsRanged(TyrannyLine.FrenzyOnChill));
    }

    [Fact]
    public void ChillGivesFrenzyAtTheLinesChanceOnly()
    {
        Assert.True(EssenceOfTyrannyRules.ChillGivesFrenzy(.15f, 0));
        Assert.True(EssenceOfTyrannyRules.ChillGivesFrenzy(.15f, .1499));
        Assert.False(EssenceOfTyrannyRules.ChillGivesFrenzy(.15f, .1501));
        Assert.False(EssenceOfTyrannyRules.ChillGivesFrenzy(.15f, .99));
        Assert.False(EssenceOfTyrannyRules.ChillGivesFrenzy(0f, 0));
        Assert.False(EssenceOfTyrannyRules.ChillGivesFrenzy(float.NaN, 0));

        var random = new Random(5);
        int gains = 0;
        const int Rolls = 100_000;
        for (int i = 0; i < Rolls; i++)
            if (EssenceOfTyrannyRules.ChillGivesFrenzy(.15f, random.NextDouble()))
                gains++;
        Assert.InRange(gains / (double)Rolls, .14, .16); // about 15%, never every time
    }

    [Fact]
    public void EveryLineHasAnAltExplanation()
    {
        foreach (var line in EssenceOfTyrannyRules.Lines)
            Assert.False(
                string.IsNullOrWhiteSpace(
                    EssenceOfTyrannyRules.Explanation(
                        new TyrannyRoll(line, EssenceOfTyrannyRules.Range(line).Max),
                        3
                    )
                ),
                line.ToString()
            );
    }

    [Fact]
    public void AltExplanationsGiveWorkedNumbers()
    {
        Assert.Equal(
            "Heorot's Power, Energy and Defence each count. With all three active you can hold 6 Frenzy Charges instead of 3.",
            EssenceOfTyrannyRules.Explanation(
                new TyrannyRoll(TyrannyLine.MaxFrenzyPerHeorotEffect, 1),
                3
            )
        );
        Assert.Equal(
            "With 3 Frenzy Charges this is 75% increased Cold Damage.",
            EssenceOfTyrannyRules.Explanation(
                new TyrannyRoll(TyrannyLine.ColdDamagePerFrenzy, .25f),
                3
            )
        );
        Assert.Equal(
            "With 3 Frenzy Charges this is +96 added Cold Damage.",
            EssenceOfTyrannyRules.Explanation(
                new TyrannyRoll(TyrannyLine.AddedColdPerFrenzy, 32),
                3
            )
        );
        Assert.Equal(
            "Each full 100% chance inflicts one stack of Frostbite: this inflicts 1 stack, with a 35% chance of one more.",
            EssenceOfTyrannyRules.Explanation(
                new TyrannyRoll(TyrannyLine.FrostbiteChance, 1.35f),
                3
            )
        );
        Assert.Contains(
            "+290 Ward Decay Threshold",
            EssenceOfTyrannyRules.Explanation(
                new TyrannyRoll(TyrannyLine.WardThresholdPerOvercappedColdRes, 58),
                3
            )
        );
    }
}
