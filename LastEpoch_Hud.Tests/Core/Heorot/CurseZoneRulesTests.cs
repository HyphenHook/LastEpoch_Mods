using LastEpoch_Hud.Scripts.Core.Curses;
using Xunit;

namespace LastEpoch_Hud.Tests.Core.Heorot;

public class CurseZoneRulesTests
{
    [Theory]
    [InlineData(0f, 0f, false)]
    [InlineData(10f, 0f, false)]
    [InlineData(10.9f, 0f, false)] // just past the edge: still cursed
    [InlineData(11.1f, 0f, true)]
    [InlineData(-8f, -8f, true)]
    public void ACursedEnemyLeavesOnlyOnceClearOfTheEdge(float dx, float dz, bool left) =>
        Assert.Equal(left, CurseZoneRules.HasLeft(dx, dz, 10f));
}
