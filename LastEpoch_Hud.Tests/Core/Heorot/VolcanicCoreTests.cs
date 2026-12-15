using LastEpoch_Hud.Scripts.Core.Heorot;
using LastEpoch_Hud.Scripts.Core.Volcanic;

namespace LastEpoch_Hud.Tests.Core.Heorot;

[Collection("HeorotValuesState")]
public sealed class VolcanicCoreTests
{
    private static string ShippedFile(string name)
    {
        string folder = AppContext.BaseDirectory;
        while (folder != null && !File.Exists(Path.Combine(folder, "LastEpoch_Hud", "Data", name)))
            folder = Path.GetDirectoryName(folder);
        Assert.NotNull(folder);
        return File.ReadAllText(Path.Combine(folder, "LastEpoch_Hud", "Data", name));
    }

    [Fact]
    public void TheShippedStatsFileHasTheAgreedBuffs()
    {
        var errors = new List<string>();
        var rows = HeorotTable.ParseStats(ShippedFile("VolcanicStats.csv"), errors);
        Assert.Empty(errors);
        float Value(string buff, string kind, string property, string tags) =>
            rows.Single(r => r.Buff == buff && r.Kind == kind && r.Property == property && r.Tags == tags).Value;
        Assert.Equal(20f, Value("Wrath", "Added", "Damage", "Necrotic"));
        Assert.Equal(15f, Value("Wrath", "Added", "Damage", "Fire"));
        Assert.Equal(.5f, Value("Wrath", "AilmentChance", "Damned", "None"));
        Assert.Equal(.5f, Value("Wrath", "AilmentChance", "Ignite", "None"));
        Assert.Equal(.2f, Value("Hunger", "Increased", "Damage", "Necrotic"));
        Assert.Equal(.15f, Value("Hunger", "Increased", "Damage", "Fire"));
        Assert.DoesNotContain(rows, r => r.Property == "HealthLeech"); // the Necrotic-only leech is in the values file
        Assert.Equal(.2f, Value("Hunger", "AilmentChance", "FireResShred", "None"));
        Assert.Equal(.2f, Value("Hunger", "AilmentChance", "NecroticResShred", "None"));
        Assert.Equal(.25f, Value("Vessel", "Added", "FireResistance", "None"));
        Assert.Equal(.25f, Value("Vessel", "Added", "NecroticResistance", "None"));
        Assert.Equal(.1f, Value("Vessel", "More", "Health", "None"));
        Assert.Equal(11, rows.Count);
    }

    [Fact]
    public void TheShippedValuesFileMatchesTheBuiltInDefaults()
    {
        var errors = new List<string>();
        var values = HeorotTable.ParseValues(ShippedFile("VolcanicValues.csv"), errors);
        Assert.Empty(errors);
        VolcanicValues.Set(values);
        try
        {
            Assert.Equal(10f, VolcanicValues.WitchfireRadius);
            Assert.Equal(3f, VolcanicValues.WitchfireInterval);
            Assert.Equal(1, VolcanicValues.WitchfireExtraStacks);
        }
        finally { VolcanicValues.Set(new Dictionary<string, float>()); }
    }

    [Fact]
    public void AnEnemyWaitsBeforeItsNextWitchfire()
    {
        var schedule = new WitchfireSchedule();
        var enemy = new IntPtr(1);
        Assert.True(schedule.Take(enemy, 0, 3));
        Assert.False(schedule.Take(enemy, 2.9, 3));
        Assert.True(schedule.Take(new IntPtr(2), 1, 3));
        Assert.True(schedule.Take(enemy, 3, 3));
        schedule.Prune(10);
        Assert.Equal(0, schedule.Count);
    }

    [Fact]
    public void TheCoreUsesItsOwnUniqueAndTheSameBuffBandsAsHeorotsCore()
    {
        Assert.NotEqual(HeorotCoreRules.UniqueId, VolcanicCoreRules.UniqueId);
        Assert.True(VolcanicCoreRules.IsCoreUnique(VolcanicCoreRules.UniqueId));
        Assert.False(VolcanicCoreRules.IsCoreUnique(HeorotCoreRules.UniqueId));
        foreach (int mask in Enumerable.Range(1, 7))
            Assert.Equal(mask, VolcanicCoreRules.MaskForRoll(VolcanicCoreRules.RollForMask(mask, 17)));
    }

    [Theory]
    [InlineData(true, true, false, true, true, 100, 3, true)]
    [InlineData(true, true, false, true, true, 100, 2, false)]
    [InlineData(true, true, false, true, true, 90, 3, false)]
    [InlineData(true, true, false, false, true, 100, 3, false)]
    [InlineData(true, true, false, true, false, 100, 3, false)]
    [InlineData(true, true, true, true, true, 100, 3, false)]
    [InlineData(false, true, false, true, true, 100, 3, false)]
    public void TheCoreDropsOnlyWhenTheThirdShamanFallsAtLevel100(bool offline, bool boss, bool minion, bool timelineBoss,
        bool volcano, int level, int down, bool expected) =>
        Assert.Equal(expected, VolcanicCoreRules.CanDrop(offline, boss, minion, timelineBoss, volcano, level, down));
}
