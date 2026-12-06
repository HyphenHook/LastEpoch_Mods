using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace LastEpoch_Hud.Core.Runtime;

/// <summary>
/// An ordered list of work that is done a little at a time. Each step does as much as fits in a time budget but
/// always at least one item, so the queue cannot stall behind a budget smaller than a single item.
/// A failed item is counted and skipped, never retried.
/// </summary>
public sealed class PreloadQueue
{
    private readonly Queue<string> pending;

    public PreloadQueue(IEnumerable<string> orderedKeys)
    {
        if (orderedKeys == null) throw new ArgumentNullException(nameof(orderedKeys));
        var keys = orderedKeys.Where(key => !string.IsNullOrEmpty(key)).Distinct(StringComparer.Ordinal).ToList();
        pending = new Queue<string>(keys);
        Total = keys.Count;
    }

    public int Total { get; }
    public int Done { get; private set; }
    public int Failed { get; private set; }
    public TimeSpan Spent { get; private set; }
    public bool IsComplete => pending.Count == 0;

    /// <summary>Loads items until the budget is used up. Returns how many were processed.</summary>
    public int Step(Func<string, bool> load, TimeSpan budget)
    {
        if (load == null) throw new ArgumentNullException(nameof(load));
        var clock = Stopwatch.StartNew();
        int processed = 0;
        while (pending.Count > 0 && (processed == 0 || clock.Elapsed < budget))
        {
            string key = pending.Dequeue();
            bool loaded;
            try { loaded = load(key); }
            catch (Exception) { loaded = false; }
            if (!loaded) Failed++;
            Done++;
            processed++;
        }
        Spent += clock.Elapsed;
        return processed;
    }
}

/// <summary>Orders what to preload so the small art that panels and icons need arrives before the large effect sheets.</summary>
public static class PreloadOrder
{
    /// <summary>Smallest first (so most panels are ready soonest), ties broken by name so the order is stable.</summary>
    public static IReadOnlyList<string> SmallestFirst(IEnumerable<KeyValuePair<string, long>> sizes)
    {
        if (sizes == null) throw new ArgumentNullException(nameof(sizes));
        return sizes
            .OrderBy(pair => pair.Value)
            .ThenBy(pair => pair.Key, StringComparer.Ordinal)
            .Select(pair => pair.Key)
            .ToList();
    }
}
