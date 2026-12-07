using LastEpoch_Hud.Core.Testing;

namespace LastEpoch_Hud.Tests.Core.Testing;

public sealed class SelfDamageRulesTests
{
    [Fact]
    public void TypesFollowTheGamesDamageTypeOrder() =>
        Assert.Equal(new[] { "Physical", "Fire", "Cold", "Lightning", "Necrotic", "Void", "Poison" }, SelfDamageRules.Types);

    [Theory]
    [InlineData(false, 500f, 1000f, 500f)]
    [InlineData(true, 25f, 800f, 200f)]
    [InlineData(true, 250f, 800f, 800f)]
    [InlineData(true, 50f, 0f, 0f)]
    [InlineData(false, -5f, 1000f, 0f)]
    [InlineData(false, float.NaN, 1000f, 0f)]
    [InlineData(true, 10f, float.PositiveInfinity, 0f)]
    public void AmountIsAFlatNumberOrAShareOfMaximumLife(bool percent, float value, float maxLife, float expected) =>
        Assert.Equal(expected, SelfDamageRules.Amount(percent, value, maxLife));

    [Theory]
    [InlineData(0, true)]
    [InlineData(6, true)]
    [InlineData(-1, false)]
    [InlineData(7, false)]
    public void OnlyTheSevenTypesAreValid(int index, bool valid) => Assert.Equal(valid, SelfDamageRules.IsType(index));
}
