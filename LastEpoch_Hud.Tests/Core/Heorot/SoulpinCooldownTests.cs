using System;
using LastEpoch_Hud.Scripts.Core.Uhkeiros;
using Xunit;

namespace LastEpoch_Hud.Tests.Core.Heorot;

public class SoulpinCooldownTests
{
    [Fact]
    public void StacksBuildFreelyUntilABurst()
    {
        var counter = new SoulpinCounter();
        var enemy = new IntPtr(1);
        Assert.False(counter.Resting(enemy, 0));
        Assert.Equal(0, counter.Add(enemy, 0, 3, 10f));
        Assert.Equal(0, counter.Add(enemy, 0, 3, 10f));
        Assert.False(counter.Resting(enemy, 0));
        Assert.Equal(3, counter.Add(enemy, 0, 3, 10f));
    }

    [Fact]
    public void ABurstEnemyRestsOnItsOwn()
    {
        var counter = new SoulpinCounter();
        var enemy = new IntPtr(1);
        counter.Rest(enemy, 1, 3f);
        Assert.True(counter.Resting(enemy, 3.9));
        Assert.False(counter.Resting(new IntPtr(2), 2));
        counter.Prune(2);
        Assert.True(counter.Resting(enemy, 3.9));
        Assert.False(counter.Resting(enemy, 4));
    }
}
