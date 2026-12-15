using LastEpoch_Hud.Scripts.Core.Argentus;
using LastEpoch_Hud.Scripts.Core.ExtraDamage;
using LastEpoch_Hud.Scripts.Core.Heorot;

namespace LastEpoch_Hud.Tests.Core.Heorot;

[Collection("HeorotValuesState")]
public sealed class DevotedEclipseTests
{
    [Fact]
    public void TheEclipseUsesItsOwnUniqueAndTheSameBuffBandsAsTheCores()
    {
        Assert.True(DevotedEclipseRules.IsEclipseUnique(526));
        foreach (int mask in Enumerable.Range(1, 7))
            Assert.Equal(mask, DevotedEclipseRules.MaskForRoll(DevotedEclipseRules.RollForMask(mask, 17)));
    }

    [Theory]
    [InlineData(true, true, false, true, true, 100, true)]
    [InlineData(true, true, false, true, false, 100, false)]
    [InlineData(true, true, false, false, true, 100, false)]
    [InlineData(true, true, false, true, true, 90, false)]
    [InlineData(true, true, true, true, true, 100, false)]
    public void TheEclipseDropsFromTheStolenLanceBossAtLevel100(bool offline, bool boss, bool minion, bool timelineBoss,
        bool stolenLance, int level, bool expected) =>
        Assert.Equal(expected, DevotedEclipseRules.CanDrop(offline, boss, minion, timelineBoss, stolenLance, level));

    // 100 base Physical with +100% is a 200 hit; 5% of that is 10; +200% Fire makes it 30.
    [Fact]
    public void ExtraDamageTakesTheBoostedSourceThenTheElementsBonuses() =>
        Assert.Equal(30f, GainAsExtra.Gain(200f, .05f, GainAsExtra.ElementMultiplier(2f, 1f)), 3);

    [Theory]
    [InlineData(2f, 1.3f, 3.9f)]
    [InlineData(0f, 1f, 1f)]
    [InlineData(-2f, 1f, 0f)]
    public void TheElementsIncreasesAndMoreMultiply(float increased, float more, float expected) =>
        Assert.Equal(expected, GainAsExtra.ElementMultiplier(increased, more), 3);

    [Theory]
    [InlineData(0f, .05f, 3f)]
    [InlineData(200f, 0f, 3f)]
    [InlineData(200f, .05f, 0f)]
    public void ExtraDamageNeedsDamageAShareAndAMultiplier(float damage, float share, float multiplier) =>
        Assert.Equal(0f, GainAsExtra.Gain(damage, share, multiplier));
}
