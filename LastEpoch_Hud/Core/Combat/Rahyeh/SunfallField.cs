using System;
using System.Collections.Generic;

namespace LastEpoch_Hud.Scripts.Core.Rahyeh;

/// <summary>One patch of Solar Ground.</summary>
public readonly record struct SunfallPatch(int Id, float X, float Y, float Z, double Born);

/// <summary>
/// The Solar Ground trail of Rahyeh’s Sunfall: a patch is left every few steps, each burns for a short while, and there
/// are never more than a set number of them (the oldest goes first). Engine-independent, so it can be tested.
/// </summary>
public sealed class SunfallField
{
    // A longer jump in one step is a teleport or a new place, not a path to set alight.
    private const float LongestPath = 10f;
    private readonly List<SunfallPatch> patches = new();
    private bool placed;
    private float lastX, lastZ;
    private int nextId;

    /// <summary>Oldest first.</summary>
    public IReadOnlyList<SunfallPatch> Patches => patches;

    public void Clear()
    {
        patches.Clear();
        placed = false;
    }

    /// <summary>Ages the patches and, while leaving a trail, adds those for the ground walked since the last one.</summary>
    public void Update(double now, float x, float y, float z, bool trailing, float spacing, float seconds, int most)
    {
        patches.RemoveAll(patch => now - patch.Born >= seconds);
        if (!trailing) { placed = false; return; }
        if (!placed)
        {
            placed = true;
            lastX = x;
            lastZ = z;
            return;
        }
        float dx = x - lastX, dz = z - lastZ, distance = MathF.Sqrt(dx * dx + dz * dz);
        spacing = Math.Max(.1f, spacing);
        if (distance < spacing) return;
        if (distance > LongestPath) Add(x, y, z, now, most);
        else
        {
            // A dash covers several patches’ worth of ground at once.
            int steps = (int)(distance / spacing);
            for (int i = 1; i <= steps; i++)
            {
                float along = i / (float)steps;
                Add(lastX + dx * along, y, lastZ + dz * along, now, most);
            }
        }
        lastX = x;
        lastZ = z;
    }

    public bool Contains(float x, float z, float radius)
    {
        foreach (var patch in patches)
        {
            float dx = x - patch.X, dz = z - patch.Z;
            if (dx * dx + dz * dz <= radius * radius) return true;
        }
        return false;
    }

    private void Add(float x, float y, float z, double now, int most)
    {
        patches.Add(new SunfallPatch(++nextId, x, y, z, now));
        while (patches.Count > Math.Max(0, most)) patches.RemoveAt(0);
    }
}
