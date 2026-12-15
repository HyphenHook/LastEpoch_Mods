using System;
using LastEpoch_Hud.Scripts.Core.Uhkeiros;
using Xunit;

namespace LastEpoch_Hud.Tests.Core.Heorot;

public class SoulpinCounterTests
{
    private static readonly IntPtr Enemy = new(1);

    [Fact]
    public void StacksAreUsedUpAtTheMaximum()
    {
        var counter = new SoulpinCounter();
        for (int i = 1; i < 6; i++)
            Assert.Equal(0, counter.Add(Enemy, 0, 6, 10));
        Assert.Equal(5, counter.StacksOn(Enemy, 0));
        Assert.Equal(6, counter.Add(Enemy, 0, 6, 10));
        Assert.Equal(0, counter.StacksOn(Enemy, 0));
    }

    [Fact]
    public void StacksRunOutUnlessRenewed()
    {
        var counter = new SoulpinCounter();
        counter.Add(Enemy, 0, 6, 10);
        counter.Add(Enemy, 9, 6, 10);
        Assert.Equal(2, counter.StacksOn(Enemy, 18));
        Assert.Equal(0, counter.StacksOn(Enemy, 19));
        counter.Prune(19);
        Assert.Equal(0, counter.Count);
    }

    [Fact]
    public void ABurstTakesAShareOfHealthPerStack()
    {
        UhkeirosValues.Set(null);
        Assert.Equal(18f, UhkeirosValues.BurstDamage(10000, 6), 3);
        Assert.Equal(0f, UhkeirosValues.BurstDamage(float.NaN, 6));
    }
}
