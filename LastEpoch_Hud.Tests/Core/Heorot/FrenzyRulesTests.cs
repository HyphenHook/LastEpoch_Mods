using LastEpoch_Hud.Scripts.Core.Frenzy;
using LastEpoch_Hud.Scripts.Core.Heorot;
using LastEpoch_Hud.Tests.Support;

namespace LastEpoch_Hud.Tests.Core.Heorot;

public sealed class FrenzyRulesTests
{
    [Fact]
    public void GainsStopAtTheCap()
    {
        FrenzyValues.Set(new Dictionary<string, float>());
        Assert.Equal(1, FrenzyRules.AfterGain(0));
        Assert.Equal(3, FrenzyRules.AfterGain(2));
        Assert.Equal(3, FrenzyRules.AfterGain(3));
        Assert.Equal(1, FrenzyRules.AfterGain(-4));
        Assert.Equal(5, FrenzyRules.AfterGain(4, 6));
        Assert.Equal(4, FrenzyRules.AfterGain(4, 4));
    }

    [Fact]
    public void SpendingNeedsACharge()
    {
        Assert.False(FrenzyRules.TrySpend(0, out int none));
        Assert.Equal(0, none);
        Assert.True(FrenzyRules.TrySpend(3, out int left));
        Assert.Equal(2, left);
    }

    [Fact]
    public void SpendingKeepsTheSharedTimer()
    {
        FrenzyValues.Set(new Dictionary<string, float>());
        Assert.Equal(2.5f, FrenzyRules.RemainingAfterSpend(12.5, 10), 3);
        // An unknown or finished timer (charges from a test command) gives a full duration.
        Assert.Equal(6f, FrenzyRules.RemainingAfterSpend(0, 10));
        Assert.Equal(6f, FrenzyRules.RemainingAfterSpend(double.NaN, 10));
    }

    [Fact]
    public void MoreDamageIsAdditiveAcrossCharges()
    {
        FrenzyValues.Set(new Dictionary<string, float>());
        Assert.Equal(0f, FrenzyRules.MoreDamage(0));
        Assert.Equal(.04f, FrenzyRules.MoreDamage(1), 5);
        Assert.Equal(.12f, FrenzyRules.MoreDamage(3), 5);
        Assert.Equal(.24f, FrenzyRules.MoreDamage(6), 5); // Essence of Tyranny can raise the cap to 6
        Assert.Equal(.24f, FrenzyRules.MoreDamage(9), 5); // never above the largest cap
    }

    [Fact]
    public void ThePenaltyTextFollowsTheMultiplier()
    {
        Assert.Equal("200", FrenzyRules.LongerPercent(3f));
        Assert.Equal("0", FrenzyRules.LongerPercent(0.5f));
    }

    [Fact]
    public void TheShippedTableMatchesTheDefaults()
    {
        var errors = new List<string>();
        var table = HeorotTable.ParseValues(
            File.ReadAllText(
                Path.Combine(GameEnvironment.ModProjectDir, "Data", "FrenzyValues.csv")
            ),
            errors
        );
        Assert.Empty(errors);
        try
        {
            FrenzyValues.Set(new Dictionary<string, float>());
            var defaults = Snapshot();
            FrenzyValues.Set(table);
            Assert.Equal(defaults, Snapshot());
            foreach (string name in table.Keys)
            {
                FrenzyValues.Set(new Dictionary<string, float>(table) { [name] = table[name] + 7 });
                Assert.False(
                    defaults.SequenceEqual(Snapshot()),
                    name + " changes nothing, so the code does not read it."
                );
            }
        }
        finally
        {
            FrenzyValues.Set(new Dictionary<string, float>());
        }
    }

    private static object[] Snapshot() =>
        new object[]
        {
            FrenzyValues.MaxCharges,
            FrenzyValues.Duration,
            FrenzyValues.AttackSpeed,
            FrenzyValues.CastSpeed,
            FrenzyValues.ThrowingAttackSpeed,
            FrenzyValues.MovementSpeed,
            FrenzyValues.MoreDamage,
            FrenzyValues.MirageCooldownMultiplier,
        };
}
