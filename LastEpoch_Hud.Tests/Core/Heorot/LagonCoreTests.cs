using LastEpoch_Hud.Scripts.Core.Heorot;
using LastEpoch_Hud.Scripts.Core.Lagon;

namespace LastEpoch_Hud.Tests.Core.Heorot;

[Collection("HeorotValuesState")]
public sealed class LagonCoreTests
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
        var rows = HeorotTable.ParseStats(ShippedFile("LagonStats.csv"), errors);
        Assert.Empty(errors);
        float Value(string buff, string property) => rows.Single(r => r.Buff == buff && r.Property == property).Value;
        Assert.Equal(55f, Value("Tempest", "Damage"));
        Assert.Equal(1.35f, Value("Tempest", "Shock"));
        Assert.Equal(.45f, Value("Conduit", "Damage"));
        Assert.Equal(.45f, Value("Grounding", "LightningResistance"));
        Assert.Equal(.25f, Value("Grounding", "WardDecayThreshold"));
        Assert.Equal(5, rows.Count);
        Assert.All(rows, r => Assert.Contains(r.Kind, new[] { "Added", "Increased", "AilmentChance" }));
    }

    [Fact]
    public void TheShippedValuesFileMatchesTheBuiltInDefaults()
    {
        var errors = new List<string>();
        var values = HeorotTable.ParseValues(ShippedFile("LagonValues.csv"), errors);
        Assert.Empty(errors);
        LagonValues.Set(values);
        try
        {
            Assert.Equal(.3f, LagonValues.EchoShare);
            Assert.Equal(.006f, LagonValues.LeechedWardShare);
            Assert.Equal(10f, LagonValues.CriticalVulnerabilityRange);
            Assert.Equal(1f, LagonValues.CriticalVulnerabilityInterval);
            Assert.Equal(50f, LagonValues.WardPerResistance);
            Assert.Equal(3f, LagonValues.WardCooldown);
        }
        finally { LagonValues.Set(new Dictionary<string, float>()); }
    }

    [Fact]
    public void ADefaultFileGivesTheSameNumbersAsNoFile()
    {
        LagonValues.Set(new Dictionary<string, float>());
        Assert.Equal(.3f, LagonValues.EchoShare);
        Assert.Equal(3f, LagonValues.WardCooldown);
    }

    [Fact]
    public void AnEchoIsThirtyPercentOfTheHit()
    {
        LagonValues.Set(new Dictionary<string, float>());
        Assert.Equal(30f, LagonValues.Echo(100), 4);
        Assert.Equal(0f, LagonValues.Echo(-5));
        Assert.Equal(0f, LagonValues.Echo(float.NaN));
    }

    [Theory]
    [InlineData(10, 10, true)]
    [InlineData(12, 10, true)]
    [InlineData(9, 10, false)]
    [InlineData(5, 0, false)] // a limit of 0 means no limit
    [InlineData(5, -1, false)]
    [InlineData(float.NaN, 10, false)]
    public void MaximumShockIsReachedAtTheLimit(float stacks, int limit, bool expected) =>
        Assert.Equal(expected, LagonValues.AtMaximumShock(stacks, limit));

    [Fact]
    public void ConduitLeechesPointSixPercentOfLightningAsWard()
    {
        LagonValues.Set(new Dictionary<string, float>());
        Assert.Equal(1.2f, LagonValues.LeechedWard(200), 4);
        Assert.Equal(0f, LagonValues.LeechedWard(-1));
    }

    [Theory]
    [InlineData(.6f, 3000f)]
    [InlineData(.75f, 3750f)]
    [InlineData(0f, 0f)]
    [InlineData(-.2f, 0f)]
    [InlineData(float.NaN, 0f)]
    public void GroundingGivesFiftyWardPerPointOfUncappedResistance(float resistance, float expected)
    {
        LagonValues.Set(new Dictionary<string, float>());
        Assert.Equal(expected, LagonValues.WardWhenHit(resistance), 2);
    }

    [Fact]
    public void ResistanceAboveTheCapKeepsCounting() // Herkir’s Vessel counts it the same way
    {
        LagonValues.Set(new Dictionary<string, float>());
        Assert.Equal(6000f, LagonValues.WardWhenHit(1.2f), 2);
    }

    [Fact]
    public void ACooldownAllowsOneUseUntilItIsOver()
    {
        var cooldown = new Cooldown();
        Assert.True(cooldown.TryUse(10, 3));
        Assert.False(cooldown.TryUse(11, 3));
        Assert.False(cooldown.TryUse(12.9, 3));
        Assert.True(cooldown.TryUse(13, 3));
        cooldown.Reset();
        Assert.True(cooldown.TryUse(13, 3));
    }

    [Fact]
    public void TheCoreDropsFromLagonOnlyInTheAgreedFight()
    {
        bool Drops(bool offline = true, bool boss = true, bool minion = false, bool encounter = true,
            bool timeline = true, int level = 100, string name = "Lagon Boss") =>
            LagonCoreRules.CanDrop(offline, boss, minion, encounter, timeline, level, name);
        Assert.True(Drops());
        Assert.True(Drops(name: "lagon"));
        Assert.False(Drops(offline: false));
        Assert.False(Drops(boss: false));
        Assert.False(Drops(minion: true));
        Assert.False(Drops(encounter: false));
        Assert.False(Drops(timeline: false));
        Assert.False(Drops(level: 99));
        Assert.False(Drops(name: "Heorot Boss"));
        Assert.False(Drops(name: null));
    }

    [Fact]
    public void TheCoreRollsKeepHeorotsLayout()
    {
        for (int mask = 1; mask <= HeorotCoreRules.CombinationCount; mask++)
            Assert.Equal(mask, LagonCoreRules.MaskForRoll(LagonCoreRules.RollForMask(mask, 17)));
    }

    [Fact]
    public void TheCoreHasItsOwnUniqueId()
    {
        Assert.Equal(521, LagonCoreRules.UniqueId);
        Assert.NotEqual(HeorotCoreRules.UniqueId, LagonCoreRules.UniqueId);
        Assert.True(LagonCoreRules.IsCoreUnique(521));
        Assert.False(LagonCoreRules.IsCoreUnique(520));
    }
}
