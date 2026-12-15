using LastEpoch_Hud.Scripts.Core.Heorot;

namespace LastEpoch_Hud.Tests.Core.Heorot;

public sealed class BuffHoverTextTests
{
    [Theory]
    [InlineData("+40 Cold Damage", "Added Cold Damage")]
    [InlineData("Gain 5% of Physical Damage as extra Fire Damage", "Gain a percentage of Physical Damage as extra Fire Damage")]
    [InlineData("100% chance to Ignite attackers for 50 Fire damage per 1% uncapped Fire Resistance.", "Ignites attackers, harder with more Fire Resistance")]
    [InlineData("+50% chance to inflict Damned on hit with Fire skills", "Chance to inflict Damned on hit with Fire skills")]
    [InlineData("+1 maximum Witchfire stacks", "Added maximum Witchfire stacks")]
    [InlineData("+2 maximum Minions", "Added maximum Minions")]
    [InlineData("Kills restore 4% of your maximum Health", "Kills restore a percentage of your maximum Health")]
    [InlineData("Hits against enemies at maximum Shock stacks echo 30% of their base damage.", "Hits on fully Shocked enemies echo")]
    [InlineData("Every 1 seconds, apply Critical Vulnerability to enemies within 10 metres.", "Applies Critical Vulnerability to nearby enemies")]
    [InlineData("Gain 50 Ward per 1% uncapped Lightning Resistance when you are hit by Lightning damage (3 second cooldown).", "Gain Ward from your Lightning Resistance when hit by Lightning")]
    [InlineData("Gain 15% of your maximum Health as Thorns", "Gain a percentage of your maximum Health as Thorns")]
    [InlineData("Every 5 seconds, gain the power of one of three elements", "Gain the power of one of three elements")]
    [InlineData("Recharges after 5 seconds without an elemental hit", "Recharges after a delay without an elemental hit")]
    [InlineData("Nearby enemies have -10% Elemental Resistance", "Nearby enemies have reduced Elemental Resistance")]
    [InlineData("+20% increased Cold Damage", "Increased Cold Damage")]
    [InlineData("+35% chance to inflict Frostbite on hit", "Chance to inflict Frostbite on hit")]
    [InlineData("+12 Cold Damage", "Added Cold Damage")]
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
        "Ignites attackers, harder with more Fire Resistance"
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
