using LastEpoch_Hud.Scripts.Core.Abomination;
using LastEpoch_Hud.Scripts.Core.Heorot;

namespace LastEpoch_Hud.Tests.Core.Heorot;

[Collection("HeorotValuesState")]
public sealed class AmalgamatedSoulstoneTests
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
        var rows = HeorotTable.ParseStats(ShippedFile("AbominationStats.csv"), errors);
        Assert.Empty(errors);
        float Value(string buff, string kind, string property) =>
            rows.Single(r => r.Buff == buff && r.Kind == kind && r.Property == property).Value;
        Assert.Equal(.3f, Value("Amalgamation", "Increased", "Health"));
        Assert.Equal(.3f, Value("Amalgamation", "Increased", "Armour"));
        Assert.Equal(40f, Value("Assimilation", "Added", "Damage"));
        Assert.Equal(.3f, Value("Assimilation", "Increased", "Damage"));
        Assert.Equal(.05f, Value("Assimilation", "Added", "IncreasedAreaForAreaSkills"));
        Assert.Equal(.85f, Value("Convulsion", "AilmentChance", "Bleed"));
        Assert.Equal(.35f, Value("Convulsion", "AilmentChance", "PhysicalResShred"));
        Assert.DoesNotContain(rows, r => r.Property == "HealthLeech"); // the Physical-only leech is in the values file
        Assert.Equal(.1f, Value("Convulsion", "MoreAgainst", "ToBleedingEnemies"));
        Assert.Equal(8, rows.Count);
    }

    [Fact]
    public void ThornsFollowMaximumHealth()
    {
        var errors = new List<string>();
        var values = HeorotTable.ParseValues(ShippedFile("AbominationValues.csv"), errors);
        Assert.Empty(errors);
        AbominationValues.Set(values);
        try
        {
            Assert.Equal(.05f, AbominationValues.CharacterSize);
            Assert.Equal(300f, AbominationValues.Thorns(2000));
            Assert.Equal(0f, AbominationValues.Thorns(float.NaN));
        }
        finally { AbominationValues.Set(new Dictionary<string, float>()); }
    }

    [Fact]
    public void TheSoulstoneDropsOnlyFromTheAgreedFight()
    {
        bool Drops(bool offline = true, bool boss = true, bool minion = false, bool encounter = true,
            bool timeline = true, int level = 100) =>
            AmalgamatedSoulstoneRules.CanDrop(offline, boss, minion, encounter, timeline, level);
        Assert.True(Drops());
        Assert.False(Drops(offline: false));
        Assert.False(Drops(boss: false));
        Assert.False(Drops(minion: true));
        Assert.False(Drops(encounter: false));
        Assert.False(Drops(timeline: false));
        Assert.False(Drops(level: 99));
    }

    [Fact]
    public void TheSoulstoneHasItsOwnUniqueIdAndKeepsTheCoresRollLayout()
    {
        Assert.Equal(523, AmalgamatedSoulstoneRules.UniqueId);
        Assert.False(AmalgamatedSoulstoneRules.IsSoulstoneUnique(522));
        for (int mask = 1; mask <= HeorotCoreRules.CombinationCount; mask++)
            Assert.Equal(mask, AmalgamatedSoulstoneRules.MaskForRoll(AmalgamatedSoulstoneRules.RollForMask(mask, 17)));
    }
}
