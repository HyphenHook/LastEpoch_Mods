using System;
using System.Collections.Generic;
using Il2Cpp;
using LastEpoch_Hud.Scripts.Core.Curses;
using LastEpoch_Hud.Scripts.Mods.Diagnostics;
using UnityEngine;

namespace LastEpoch_Hud.Scripts.Mods.Character.Buffs;

/// <summary>
/// "Curse nearby enemies": a circle around the character. An enemy that walks in is cursed once, with a status that does not
/// run out, and is freed when it leaves. Each curse mod owns one zone and passes it its own negative status.
/// </summary>
internal sealed class CurseZone
{
    // Far longer than any fight, and finite so the game can still scale it.
    private const float Endless = 1e9f;
    private const float ScanInterval = .25f;
    // Applying or removing a status makes the game recalculate that enemy's stats, so a crowd is spread over frames.
    private const int ChangesPerFrame = 2;
    private readonly string name;
    private readonly Func<Actor, string> describe;
    private readonly Dictionary<IntPtr, Actor> cursed = new();
    private readonly Queue<Actor> entering = new();
    private readonly Queue<Actor> leaving = new();
    private readonly List<IntPtr> gone = new();
    private float nextScan;
    private int loggedIn, loggedOut;

    /// <param name="name">For the log.</param>
    /// <param name="describe">What the curse changes on an enemy, to log before and after the first few.</param>
    internal CurseZone(string name, Func<Actor, string> describe)
    {
        this.name = name;
        this.describe = describe;
    }

    internal void Tick(Actor player, Ailment curse, float radius)
    {
        if (Time.time >= nextScan)
        {
            nextScan = Time.time + ScanInterval;
            Scan(player, curse.id, radius);
        }
        int changes = 0;
        while (changes < ChangesPerFrame && leaving.Count > 0)
        {
            if (!Free(leaving.Dequeue(), curse.id)) continue;
            changes++;
        }
        while (changes < ChangesPerFrame && entering.Count > 0)
        {
            var enemy = entering.Dequeue();
            if (!Alive(enemy) || enemy.ailmentReceiver.hasAilment(curse.id)) continue;
            bool log = loggedIn < 5;
            string before = log ? describe(enemy) : null;
            enemy.ailmentReceiver.ApplyStackOfAilmentForDuration(curse, Endless, 0f, player, false);
            cursed[enemy.Pointer] = enemy;
            changes++;
            if (!log) continue;
            loggedIn++;
            Main.logger_instance?.Msg(name + " cursed " + enemy.gameObject.name + ": has it=" + enemy.ailmentReceiver.hasAilment(curse.id)
                + "; " + before + " -> " + describe(enemy));
        }
    }

    private void Scan(Actor player, AilmentID curse, float radius)
    {
        Vector3 centre = player.position();
        Vector3 from = centre;
        float range = radius;
        entering.Clear();
        if (player.GetAlignment().TryGetEnemiesInRangeOfLocation(ref from, ref range, out var enemies, null))
            foreach (var enemy in enemies)
                if (Alive(enemy) && !enemy.ailmentReceiver.hasAilment(curse)) entering.Enqueue(enemy);
        if (entering.Count > 0) StutterWatch.Mark(name + ": " + entering.Count + " enemies entered");
        gone.Clear();
        foreach (var pair in cursed)
        {
            var enemy = pair.Value;
            if (!Alive(enemy)) { gone.Add(pair.Key); continue; }
            Vector3 at = enemy.position();
            if (!CurseZoneRules.HasLeft(at.x - centre.x, at.z - centre.z, radius)) continue;
            gone.Add(pair.Key);
            leaving.Enqueue(enemy);
        }
        foreach (var key in gone) cursed.Remove(key);
    }

    private static bool Alive(Actor enemy) => !enemy.IsNullOrDestroyed() && !enemy.ailmentReceiver.IsNullOrDestroyed()
        && !enemy.health.IsNullOrDestroyed() && enemy.health.currentHealth > 0;

    private bool Free(Actor enemy, AilmentID curse)
    {
        if (!Alive(enemy) || !enemy.ailmentReceiver.hasAilment(curse)) return false;
        enemy.ailmentReceiver.cleanseAilment(curse, false, 1f, false, false, null, 0f, false, null, true);
        if (loggedOut++ < 5)
            Main.logger_instance?.Msg(name + " freed " + enemy.gameObject.name + ": still has it=" + enemy.ailmentReceiver.hasAilment(curse));
        return true;
    }

    /// <summary>The curse is no longer worn: frees every enemy it holds.</summary>
    internal void Release(Ailment curse)
    {
        foreach (var enemy in leaving) Free(enemy, curse.id);
        foreach (var enemy in cursed.Values) Free(enemy, curse.id);
        Forget();
    }

    /// <summary>The enemies are gone (a new scene): drops them without touching them.</summary>
    internal void Forget()
    {
        cursed.Clear();
        entering.Clear();
        leaving.Clear();
        nextScan = 0f;
    }
}
