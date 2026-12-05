using LastEpoch_Hud.Scripts.Core.Heorot;

namespace LastEpoch_Hud.Tests.Core.Heorot;

public sealed class BuffHoverTextTests
{
    [Theory]
    [InlineData("+20% increased Cold Damage", "Increased Cold Damage")]
    [InlineData("+35% chance to inflict Frostbite on hit", "Chance to inflict Frostbite on hit")]
    [InlineData("+12 Cold Damage", "Cold Damage")]
    [InlineData(
        "8% increased Cold Damage per stack of Chill on the target.",
        "Increased Cold Damage per stack of Chill on the target."
    )]
    [InlineData(
        "You can inflict 1 additional stack of Chill.",
        "You can inflict additional stacks of Chill."
    )]
    [InlineData(
        "You can inflict 2 additional stacks of Chill.",
        "You can inflict additional stacks of Chill."
    )]
    [InlineData(
        "3% of Fire damage dealt is leeched as Health.",
        "Fire damage dealt is leeched as Health."
    )]
    [InlineData(
        "25% chance to Ignite attackers for 50 Fire damage per 1% uncapped Fire Resistance.",
        "Chance to Ignite attackers for Fire damage per uncapped Fire Resistance."
    )]
    [InlineData("1.5% increased Armor", "Increased Armor")]
    public void LinesLoseTheirNumbers(string line, string expected) =>
        Assert.Equal(expected, BuffHoverText.Line(line));

    [Fact]
    public void DescriptionsKeepTheirLines()
    {
        Assert.Equal(
            "Increased Cold Damage\nChance to inflict Frostbite on hit",
            BuffHoverText.Description(
                "+20% increased Cold Damage\n+35% chance to inflict Frostbite on hit"
            )
        );
        Assert.Equal("", BuffHoverText.Description(null));
        Assert.Equal("", BuffHoverText.Description("+20%"));
    }
}
