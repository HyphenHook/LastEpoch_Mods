using LastEpoch_Hud.Scripts.Core.Leech;
using Xunit;

namespace LastEpoch_Hud.Tests.Core.Heorot;

public class GradualRecoveryTests
{
    [Fact]
    public void AnAmountIsPaidEvenlyAndNeverAtOnce()
    {
        var recovery = new GradualRecovery();
        recovery.Add(30f, 3f);
        Assert.Equal(0f, recovery.Take(0f));
        Assert.Equal(10f, recovery.Take(1f), 4);
        Assert.Equal(10f, recovery.Take(1f), 4);
        Assert.Equal(10f, recovery.Take(5f), 4);
        Assert.Equal(0f, recovery.Take(1f));
    }

    [Fact]
    public void InstancesOverlapAndBadAmountsAreIgnored()
    {
        var recovery = new GradualRecovery();
        recovery.Add(30f, 3f);
        recovery.Add(60f, 3f);
        recovery.Add(float.NaN, 3f);
        recovery.Add(5f, 0f);
        Assert.Equal(30f, recovery.Take(1f), 4);
        recovery.Clear();
        Assert.Equal(0f, recovery.Take(1f));
    }
}
