using System;
using System.Collections.Generic;
using System.Linq;
using LastEpoch_Hud.Core.Runtime;
using Xunit;

namespace LastEpoch_Hud.Tests.Core.Runtime;

public class PreloadQueueTests
{
    [Fact]
    public void EmptyQueueIsCompleteAndStepDoesNothing()
    {
        var queue = new PreloadQueue(Array.Empty<string>());
        Assert.True(queue.IsComplete);
        Assert.Equal(0, queue.Step(_ => true, TimeSpan.FromMilliseconds(5)));
        Assert.Equal(0, queue.Total);
    }

    [Fact]
    public void LoadsInTheGivenOrderAndCompletes()
    {
        var seen = new List<string>();
        var queue = new PreloadQueue(new[] { "a", "b", "c" });
        queue.Step(key => { seen.Add(key); return true; }, TimeSpan.FromSeconds(10));
        Assert.Equal(new[] { "a", "b", "c" }, seen);
        Assert.True(queue.IsComplete);
        Assert.Equal(3, queue.Done);
        Assert.Equal(0, queue.Failed);
    }

    [Fact]
    public void ZeroBudgetStillMakesProgressOneItemPerStep()
    {
        var queue = new PreloadQueue(new[] { "a", "b", "c" });
        Assert.Equal(1, queue.Step(_ => true, TimeSpan.Zero));
        Assert.Equal(1, queue.Done);
        Assert.False(queue.IsComplete);
        queue.Step(_ => true, TimeSpan.Zero);
        queue.Step(_ => true, TimeSpan.Zero);
        Assert.True(queue.IsComplete);
    }

    [Fact]
    public void BudgetLimitsHowMuchOneStepDoes()
    {
        var queue = new PreloadQueue(Enumerable.Range(0, 50).Select(i => "k" + i));
        int processed = queue.Step(_ => { System.Threading.Thread.Sleep(5); return true; }, TimeSpan.FromMilliseconds(12));
        Assert.InRange(processed, 1, 10);
        Assert.False(queue.IsComplete);
    }

    [Fact]
    public void FailedAndThrowingItemsAreCountedAndNeverRetried()
    {
        var calls = new List<string>();
        var queue = new PreloadQueue(new[] { "ok", "missing", "boom" });
        queue.Step(key =>
        {
            calls.Add(key);
            if (key == "boom") throw new InvalidOperationException();
            return key == "ok";
        }, TimeSpan.FromSeconds(10));
        queue.Step(key => { calls.Add(key); return true; }, TimeSpan.FromSeconds(10));
        Assert.Equal(new[] { "ok", "missing", "boom" }, calls);
        Assert.Equal(3, queue.Done);
        Assert.Equal(2, queue.Failed);
        Assert.True(queue.IsComplete);
    }

    [Fact]
    public void DuplicatesAndBlanksAreDroppedKeepingFirstPosition()
    {
        var queue = new PreloadQueue(new[] { "a", "", "b", "a", null, "c", "b" });
        Assert.Equal(3, queue.Total);
        var seen = new List<string>();
        queue.Step(key => { seen.Add(key); return true; }, TimeSpan.FromSeconds(10));
        Assert.Equal(new[] { "a", "b", "c" }, seen);
    }

    [Fact]
    public void SmallestFirstOrdersBySizeThenName()
    {
        var order = PreloadOrder.SmallestFirst(new Dictionary<string, long>
        {
            ["big"] = 900, ["b_small"] = 10, ["a_small"] = 10, ["mid"] = 100,
        });
        Assert.Equal(new[] { "a_small", "b_small", "mid", "big" }, order);
    }

    [Fact]
    public void SmallestFirstIsStableAcrossInputOrder()
    {
        var one = PreloadOrder.SmallestFirst(new[] { new KeyValuePair<string, long>("x", 5), new KeyValuePair<string, long>("y", 5) });
        var two = PreloadOrder.SmallestFirst(new[] { new KeyValuePair<string, long>("y", 5), new KeyValuePair<string, long>("x", 5) });
        Assert.Equal(one, two);
    }

    [Fact]
    public void NullArgumentsAreRejected()
    {
        Assert.Throws<ArgumentNullException>(() => new PreloadQueue(null));
        Assert.Throws<ArgumentNullException>(() => new PreloadQueue(new[] { "a" }).Step(null, TimeSpan.Zero));
        Assert.Throws<ArgumentNullException>(() => PreloadOrder.SmallestFirst(null));
    }
}
