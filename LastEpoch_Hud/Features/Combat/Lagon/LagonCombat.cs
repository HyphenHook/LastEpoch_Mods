using System;
using System.Linq;
using HarmonyLib;
using Il2Cpp;
using LastEpoch_Hud.Scripts.Core.Lagon;
using UnityEngine;

namespace LastEpoch_Hud.Scripts.Mods.Character.Lagon;

/// <summary>
/// The lines of Lagon’s Core that no native stat can express: Tempest’s echo, Conduit’s Ward leech and Critical Vulnerability
/// pulse, and Grounding’s Ward when hit. Flat, chance and resistance stats belong to <see cref="LagonBuffs" />.
/// </summary>
internal static class LagonCombat
{
    private const int LightningIndex = (int)DamageType.LIGHTNING;
    [ThreadStatic] private static bool echoing;
    private static readonly Cooldown wardCooldown = new();
    private static float nextPulse;
    private static int logged;

    // ProtectionClass.ApplyDamage(damage, source, float, attacker, bool): __0 is the damage, __3 the attacker,
    // and the instance belongs to whoever is hit.
    [HarmonyPatch(typeof(ProtectionClass), nameof(ProtectionClass.ApplyDamage))]
    private static class Hit
    {
        private sealed class State
        {
            internal DamageStats Echo;
        }

        private static void Prefix(ProtectionClass __instance, DamageStats __0, Actor __3, out State __state)
        {
            __state = null;
            if (echoing || __0?.damage == null || __0.damage.Length <= LightningIndex) return;
            try
            {
                var target = __instance.actor;
                if (target.IsNullOrDestroyed()) return;
                float lightning = __0.damage[LightningIndex];
                GroundingWard(target, __3, lightning);
                if (__3.IsNullOrDestroyed() || __3 == target) return;
                if (LagonBuffs.IsActive(__3, LagonBuffKind.Conduit) && !__3.protection.IsNullOrDestroyed())
                {
                    float ward = LagonValues.LeechedWard(lightning);
                    if (ward > 0) __3.protection.GainWard(ward);
                }
                if (LagonBuffs.IsActive(__3, LagonBuffKind.Tempest) && AtMaximumShock(target))
                    __state = new State { Echo = Scaled(__0, LagonValues.EchoShare) };
            }
            catch (Exception ex) { ErrorLog.Report(ex, "Lagon hit"); }
        }

        // The echo is a second, smaller hit after the first. It is marked, so an echo never echoes.
        private static void Postfix(ProtectionClass __instance, DamageSource __1, float __2, Actor __3, bool __4, State __state)
        {
            if (__state?.Echo == null || echoing) return;
            echoing = true;
            try { __instance.ApplyDamage(__state.Echo, __1, __2, __3, __4); }
            catch (Exception ex) { ErrorLog.Report(ex, "Lagon echo"); }
            finally { echoing = false; }
        }
    }

    private static bool AtMaximumShock(Actor target)
    {
        if (target.ailmentReceiver.IsNullOrDestroyed()) return false;
        var shock = AilmentList.getAilment(AilmentID.Shock);
        return !shock.IsNullOrDestroyed()
            && LagonValues.AtMaximumShock(target.ailmentReceiver.getStacks(AilmentID.Shock), shock.maxInstances);
    }

    private static DamageStats Scaled(DamageStats damage, float share)
    {
        var copy = damage.Copy();
        var values = damage.damage.ToArray();
        for (int i = 0; i < values.Length; i++) values[i] *= share;
        copy.damage = new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<float>(values);
        return copy;
    }

    // Lagon’s Grounding: being hit by Lightning damage gives Ward in proportion to the wearer’s uncapped Lightning Resistance.
    private static void GroundingWard(Actor wearer, Actor attacker, float lightning)
    {
        if (lightning <= 0 || attacker == wearer || wearer.protection.IsNullOrDestroyed()
            || !LagonBuffs.IsActive(wearer, LagonBuffKind.Grounding)) return;
        float ward = LagonValues.WardWhenHit(UncappedLightningResistance(wearer))
            * (1f + LagonBuffs.EffectOf(wearer, LagonBuffKind.Grounding));
        if (ward <= 0 || !wardCooldown.TryUse(Time.timeAsDouble, LagonValues.WardCooldown)) return;
        wearer.protection.GainWard(ward);
        if (logged++ < 5) Main.logger_instance?.Msg("Lagon’s Grounding: gained " + ward + " Ward from a Lightning hit.");
    }

    /// <summary>The game’s own uncapped total (5.32 = 532%), which includes every source.</summary>
    internal static float UncappedLightningResistance(Actor actor)
    {
        try
        {
            if (!actor.IsNullOrDestroyed() && !actor.protection.IsNullOrDestroyed())
            {
                float value = actor.protection.uncappedLightningResistance;
                if (float.IsFinite(value)) return value;
            }
        }
        catch (Exception ex) { ErrorLog.Report(ex, "Uncapped Lightning Resistance"); }
        return actor.IsNullOrDestroyed() || actor.stats.IsNullOrDestroyed() ? 0f : actor.stats.GetTotalAdded(SP.LightningResistance, AT.None, 0, 0, false);
    }

    /// <summary>Lagon’s Conduit: while it is active, makes the enemies near the player Critically Vulnerable on a timer.</summary>
    internal static void Tick()
    {
        var player = Refs_Manager.player_actor;
        if (!LagonBuffs.Registered || player.IsNullOrDestroyed() || Time.time < nextPulse) return;
        if (!LagonBuffs.IsActive(player, LagonBuffKind.Conduit)) return;
        nextPulse = Time.time + LagonValues.CriticalVulnerabilityInterval;
        try
        {
            Vector3 position = player.position();
            float range = LagonValues.CriticalVulnerabilityRange;
            if (!player.GetAlignment().TryGetEnemiesInRangeOfLocation(ref position, ref range, out var enemies, null)) return;
            foreach (var enemy in enemies)
                if (!enemy.IsNullOrDestroyed() && !enemy.ailmentReceiver.IsNullOrDestroyed())
                    enemy.ailmentReceiver.ApplyStacksOfAilment(1, AilmentID.CriticalVulnerability, player, 0f, 0f, false);
        }
        catch (Exception ex) { ErrorLog.Report(ex, "Lagon Critical Vulnerability pulse"); }
    }

    internal static void Reset()
    {
        wardCooldown.Reset();
        nextPulse = 0f;
    }
}
