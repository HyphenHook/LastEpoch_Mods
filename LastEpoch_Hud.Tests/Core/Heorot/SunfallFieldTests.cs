using LastEpoch_Hud.Scripts.Core.Rahyeh;

namespace LastEpoch_Hud.Tests.Core.Heorot;

public sealed class SunfallFieldTests
{
    private static void Walk(SunfallField field, double now, float x, bool trailing = true) =>
        field.Update(now, x, 0, 0, trailing, 1f, 2f, 8);

    [Fact]
    public void WalkingLeavesPatchesAndStandingStillDoesNot()
    {
        var field = new SunfallField();
        Walk(field, 0, 0);
        Walk(field, .1, .5f);
        Assert.Empty(field.Patches);
        Walk(field, .2, 1f);
        Walk(field, .3, 1f);
        Assert.Single(field.Patches);
        Assert.True(field.Contains(1.5f, 0, 1f));
        Assert.False(field.Contains(3f, 0, 1f));
    }

    [Fact]
    public void APatchBurnsForTwoSeconds()
    {
        var field = new SunfallField();
        Walk(field, 0, 0);
        Walk(field, 0, 1f);
        Walk(field, 1.9, 1f);
        Assert.Single(field.Patches);
        Walk(field, 2, 1f);
        Assert.Empty(field.Patches);
    }

    [Fact]
    public void TheOldestPatchMakesRoomPastTheLimit()
    {
        var field = new SunfallField();
        for (int i = 0; i <= 10; i++) Walk(field, i * .1, i);
        Assert.Equal(8, field.Patches.Count);
        Assert.Equal(3f, field.Patches[0].X);
        Assert.Equal(10f, field.Patches[7].X);
    }

    [Fact]
    public void ADashFillsItsPathButATeleportDoesNot()
    {
        var field = new SunfallField();
        Walk(field, 0, 0);
        Walk(field, .1, 4f);
        Assert.Equal(4, field.Patches.Count);
        Walk(field, .2, 100f);
        Assert.Equal(5, field.Patches.Count);
    }

    [Fact]
    public void WithoutTheBuffNoTrailIsLeftAndItStartsAfresh()
    {
        var field = new SunfallField();
        Walk(field, 0, 0, false);
        Walk(field, .1, 5f, false);
        Walk(field, .2, 6f);
        Assert.Empty(field.Patches);
    }
}
