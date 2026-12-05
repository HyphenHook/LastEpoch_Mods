using LastEpoch_Hud.Scripts.Core.Crafting;

namespace LastEpoch_Hud.Tests.Core.Crafting;

public sealed class ObscurityRulesTests
{
    [Fact]
    public void GearFollowsNormalCraftingLimits()
    {
        Assert.Equal((true, true), ObscurityRules.Room(0, 0, jewel: false));
        Assert.Equal((false, true), ObscurityRules.Room(2, 1, jewel: false));
        Assert.Equal((true, false), ObscurityRules.Room(1, 2, jewel: false));
        Assert.Equal((false, false), ObscurityRules.Room(2, 2, jewel: false));
        Assert.Equal((false, false), ObscurityRules.Room(3, 1, jewel: false)); // an item above the side limit is full too
    }

    [Fact]
    public void JewelsHaveNoSides()
    {
        Assert.Equal((true, true), ObscurityRules.Room(3, 0, jewel: true));
        Assert.Equal((false, false), ObscurityRules.Room(4, 0, jewel: true));
    }

    [Fact]
    public void TierGoesUpToTheItemsHighestAffix()
    {
        var random = new Random(11);
        var seen = new HashSet<int>();
        for (int i = 0; i < 2000; i++)
            seen.Add(ObscurityRules.RollTier(5, random));
        Assert.Equal(new[] { 0, 1, 2, 3, 4 }, seen.OrderBy(t => t)); // stored T1..T5, all possible
        Assert.Equal(0, ObscurityRules.RollTier(0, random)); // no affixes: T1
        for (int i = 0; i < 200; i++)
            Assert.InRange(ObscurityRules.RollTier(9, random), 0, 6); // never above T7
    }
}
