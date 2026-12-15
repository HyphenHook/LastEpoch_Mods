using LastEpoch_Hud.Scripts.Core.Heorot;
using LastEpoch_Hud.Scripts.Core.Rahyeh;

namespace LastEpoch_Hud.Tests.Core.Heorot;

[Collection("HeorotValuesState")]
public sealed class RahyehHeartTests
{
    [Fact]
    public void GloryLeechesPointSixPercentOfFireDamage()
    {
        RahyehValues.Set(new Dictionary<string, float>());
        Assert.Equal(1.2f, RahyehValues.LeechedHealth(200), 4);
        Assert.Equal(0f, RahyehValues.LeechedHealth(-5));
        Assert.Equal(0f, RahyehValues.LeechedHealth(float.NaN));
    }

    [Fact]
    public void IgniteDamageScalesWithFireResistance()
    {
        RahyehValues.Set(new Dictionary<string, float>());
        Assert.Equal(3750f, RahyehValues.IgniteDamage(.75f), 1);
        Assert.Equal(1500f, RahyehValues.IgniteDamage(.3f), 1);
        Assert.Equal(6000f, RahyehValues.IgniteDamage(1.2f), 1); // uncapped: above the game's 75% cap still counts
        Assert.Equal(0f, RahyehValues.IgniteDamage(-.2f));
        Assert.Equal(0f, RahyehValues.IgniteDamage(float.NaN));
        RahyehValues.Set(new Dictionary<string, float> { ["IgniteDamagePerResistance"] = 2.5f });
        try { Assert.Equal(187.5f, RahyehValues.IgniteDamage(.75f), 3); }
        finally { RahyehValues.Set(new Dictionary<string, float>()); }
    }

    [Theory]
    [InlineData(1.2f, .1, 2)]
    [InlineData(1.2f, .5, 1)]
    [InlineData(1f, .99, 1)]
    [InlineData(.4f, .3, 1)]
    [InlineData(.4f, .6, 0)]
    [InlineData(0f, 0, 0)]
    public void EndlessSkyIgnitesAttackersWithTheWholePartAndARemainderChance(float chance, double roll, int stacks) =>
        Assert.Equal(stacks, RahyehValues.IgniteStacks(chance, roll));

    [Fact]
    public void TheHeartUsesItsOwnUniqueAndTheSameBuffBandsAsTheCores()
    {
        Assert.NotEqual(HeorotCoreRules.UniqueId, RahyehHeartRules.UniqueId);
        Assert.True(RahyehHeartRules.IsHeartUnique(525));
        foreach (int mask in Enumerable.Range(1, 7))
            Assert.Equal(mask, RahyehHeartRules.MaskForRoll(RahyehHeartRules.RollForMask(mask, 17)));
    }

    [Theory]
    [InlineData(true, true, false, true, true, 100, true)]
    [InlineData(true, true, false, true, false, 100, false)]
    [InlineData(true, true, false, false, true, 100, false)]
    [InlineData(true, true, false, true, true, 90, false)]
    [InlineData(true, true, true, true, true, 100, false)]
    public void TheHeartDropsFromTheBlackSunBossAtLevel100(bool offline, bool boss, bool minion, bool timelineBoss,
        bool blackSun, int level, bool expected) =>
        Assert.Equal(expected, RahyehHeartRules.CanDrop(offline, boss, minion, timelineBoss, blackSun, level));
}
