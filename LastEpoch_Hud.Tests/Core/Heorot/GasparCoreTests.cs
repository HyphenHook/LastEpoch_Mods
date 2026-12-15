using LastEpoch_Hud.Scripts.Core.Gaspar;
using LastEpoch_Hud.Scripts.Core.Heorot;

namespace LastEpoch_Hud.Tests.Core.Heorot;

[Collection("HeorotValuesState")]
public sealed class GasparCoreTests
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
        var rows = HeorotTable.ParseStats(ShippedFile("GasparStats.csv"), errors);
        Assert.Empty(errors);
        foreach (var (buff, element, ailment) in new[] { ("TrinityFire", "Fire", "Ignite"), ("TrinityCold", "Cold", "Chill"), ("TrinityLightning", "Lightning", "Shock") })
        {
            Assert.Equal(25f, rows.Single(r => r.Buff == buff && r.Kind == "Added" && r.Tags == element).Value);
            Assert.Equal(.3f, rows.Single(r => r.Buff == buff && r.Kind == "Increased" && r.Tags == element).Value);
            Assert.Equal(.4f, rows.Single(r => r.Buff == buff && r.Property == ailment).Value);
            Assert.Equal(.1f, rows.Single(r => r.Buff == "Divergence" && r.Property == "Penetration" && r.Tags == element).Value);
            Assert.Equal(.3f, rows.Single(r => r.Buff == "Divergence" && r.Property == element + "ResShred").Value);
        }
        Assert.Equal(15, rows.Count);
    }

    [Fact]
    public void TheShippedValuesFileMatchesTheBuiltInDefaults()
    {
        static float[] Numbers() => new[] { GasparValues.TrinityInterval, GasparValues.ExplosionRadius, GasparValues.ExplosionHealthShare,
            GasparValues.BarrierPerLevel, GasparValues.BarrierDelay, GasparValues.BarrierRefillSeconds,
            GasparValues.AuraRange, GasparValues.AuraResistance };
        GasparValues.Set(new Dictionary<string, float>());
        var defaults = Numbers();
        var errors = new List<string>();
        var values = HeorotTable.ParseValues(ShippedFile("GasparValues.csv"), errors);
        Assert.Empty(errors);
        Assert.Equal(defaults.Length, values.Count);
        GasparValues.Set(values);
        try { Assert.Equal(defaults, Numbers()); }
        finally { GasparValues.Set(new Dictionary<string, float>()); }
    }

    [Fact]
    public void TheCoreDropsOnlyFromTheAgreedFight()
    {
        bool Drops(bool offline = true, bool boss = true, bool minion = false, bool encounter = true,
            bool timeline = true, int level = 100) =>
            GasparCoreRules.CanDrop(offline, boss, minion, encounter, timeline, level);
        Assert.True(Drops());
        Assert.False(Drops(offline: false));
        Assert.False(Drops(boss: false));
        Assert.False(Drops(minion: true));
        Assert.False(Drops(encounter: false));
        Assert.False(Drops(timeline: false));
        Assert.False(Drops(level: 99));
    }

    [Fact]
    public void TheCoreHasItsOwnUniqueIdAndKeepsHeorotsRollLayout()
    {
        Assert.Equal(522, GasparCoreRules.UniqueId);
        Assert.True(GasparCoreRules.IsCoreUnique(522));
        Assert.False(GasparCoreRules.IsCoreUnique(521));
        for (int mask = 1; mask <= HeorotCoreRules.CombinationCount; mask++)
            Assert.Equal(mask, GasparCoreRules.MaskForRoll(GasparCoreRules.RollForMask(mask, 17)));
    }

    [Fact]
    public void TheBarrierStartsEmptyAndRefillsEvenly()
    {
        var barrier = new ElementalBarrier();
        barrier.Update(100, 4000, 5, 5);
        Assert.Equal(0f, barrier.Amount);
        barrier.Update(101, 4000, 5, 5);
        Assert.Equal(800f, barrier.Amount, 2);
        barrier.Update(200, 4000, 5, 5);
        Assert.Equal(4000f, barrier.Amount);
        barrier.Reset();
        Assert.Equal(0f, barrier.Amount);
    }

    [Fact]
    public void AnElementalHitDrainsItAndDelaysTheRefill()
    {
        var barrier = new ElementalBarrier();
        barrier.Update(0, 4000, 5, 5);
        barrier.Update(10, 4000, 5, 5);
        // 2000 raw at 75% resistance lands as 500, all of it absorbed.
        Assert.Equal(0f, barrier.Absorb(10, 2000, .75f), 4);
        Assert.Equal(3500f, barrier.Amount, 2);
        barrier.Update(14.9, 4000, 5, 5);
        Assert.Equal(3500f, barrier.Amount, 2);
        barrier.Update(15.5, 4000, 5, 5); // only the half second after the delay counts
        Assert.Equal(3900f, barrier.Amount, 1);
    }

    [Fact]
    public void ABigHitKeepsWhatTheBarrierCannotPayFor()
    {
        var barrier = new ElementalBarrier();
        barrier.Update(0, 100, 5, 5);
        barrier.Update(10, 100, 5, 5);
        Assert.Equal(.75f, barrier.Absorb(10, 400, 0), 4);
        Assert.Equal(0f, barrier.Amount);
        Assert.Equal(1f, barrier.Absorb(11, 400, 0));
        Assert.Equal(1f, barrier.Absorb(11, float.NaN, 0));
    }
}
