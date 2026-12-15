using System;
using Il2Cpp;
using LastEpoch_Hud.Scripts.Core.Heorot;
using LastEpoch_Hud.Scripts.Core.Volcanic;
using UnityEngine;

namespace LastEpoch_Hud.Scripts.Mods.Character.Volcanic;

/// <summary>
/// Herkir’s Vessel: enemies near you that are both Damned and Ignited are given Witchfire, with you as its creator, and
/// Witchfire can hold one more stack while the buff is worn. The stack limit belongs to the game’s one Witchfire definition,
/// so it is put back as soon as the buff is gone.
/// </summary>
internal static class Witchfire
{
    private const float ScanInterval = .5f;
    private static readonly WitchfireSchedule schedule = new();
    private static int? nativeMaximum;
    private static float nextScan;
    private static int applied, logged;

    internal static void Tick()
    {
        try
        {
            var player = Refs_Manager.player_actor;
            bool worn = !player.IsNullOrDestroyed() && Scenes.IsGameScene()
                && VolcanicBuffs.IsActive(player, VolcanicBuffKind.Vessel);
            SetMaximum(worn);
            if (!worn || Time.time < nextScan || player.health.IsNullOrDestroyed() || player.health.currentHealth <= 0) return;
            nextScan = Time.time + ScanInterval;
            Scan(player, Time.timeAsDouble);
        }
        catch (Exception ex) { ErrorLog.Report(ex, "Witchfire"); }
    }

    private static void SetMaximum(bool raised)
    {
        if (!raised && !nativeMaximum.HasValue) return;
        var definition = AilmentList.getAilment(AilmentID.Witchfire);
        if (definition.IsNullOrDestroyed()) return;
        if (!nativeMaximum.HasValue)
        {
            nativeMaximum = definition.maxInstances;
            Main.logger_instance?.Msg("Witchfire normally holds " + definition.maxInstances + " stack(s) and lasts "
                + definition.duration + " seconds.");
        }
        // 0 or less means the game sets no limit, and there is nothing to raise.
        if (nativeMaximum.Value <= 0) return;
        int wanted = nativeMaximum.Value + (raised ? VolcanicValues.WitchfireExtraStacks : 0);
        if (definition.maxInstances != wanted) definition.maxInstances = wanted;
    }

    private static void Scan(Actor player, double now)
    {
        schedule.Prune(now);
        var position = player.position();
        float range = VolcanicValues.WitchfireRadius;
        if (!player.GetAlignment().TryGetEnemiesInRangeOfLocation(ref position, ref range, out var enemies, null)) return;
        foreach (var enemy in enemies)
        {
            if (enemy.IsNullOrDestroyed() || enemy.health.IsNullOrDestroyed() || enemy.health.currentHealth <= 0) continue;
            var receiver = enemy.ailmentReceiver;
            if (receiver.IsNullOrDestroyed() || !receiver.hasAilment(AilmentID.Damned) || !receiver.hasAilment(AilmentID.Ignite)
                || !schedule.Take(enemy.Pointer, now, VolcanicValues.WitchfireInterval)) continue;
            receiver.ApplyStacksOfAilment(1, AilmentID.Witchfire, player, 0f, 0f, true);
            applied++;
            if (logged++ < 8)
                Main.logger_instance?.Msg("Herkir’s Vessel: Witchfire on " + enemy.gameObject.name + ", now "
                    + receiver.getStacks(AilmentID.Witchfire) + " stack(s).");
        }
    }

    internal static void Reset()
    {
        schedule.Clear();
        nextScan = 0f;
        SetMaximum(false);
    }

    internal static string Inspect()
    {
        var definition = AilmentList.getAilment(AilmentID.Witchfire);
        return "Witchfire applied " + applied + " time(s); normal limit " + (nativeMaximum?.ToString() ?? "not read yet")
            + ", limit now " + (definition.IsNullOrDestroyed() ? -1 : definition.maxInstances);
    }
}
