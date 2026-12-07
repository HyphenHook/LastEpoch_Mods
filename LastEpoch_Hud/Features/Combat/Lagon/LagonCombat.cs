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
    private static int logged, loggedEcho, loggedApplied;

    // ProtectionClass.ApplyDamage(damage, source, float, attacker, bool): __0 is the damage, __3 the attacker,
    // and the instance belongs to whoever is hit.
    [HarmonyPatch(typeof(ProtectionClass), nameof(ProtectionClass.ApplyDamage))]
    private static class Hit
    {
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
                if (LagonBuffs.IsActive(__3, LagonBuffKind.Tempest))
                {
                    bool maximum = AtMaximumShock(target);
                    if (maximum) __state = new State { Echo = Scaled(__0, LagonValues.EchoShare) };
                    LogEcho(target, maximum);
                }
            }
            catch (Exception ex) { ErrorLog.Report(ex, "Lagon hit"); }
        }

        // The echo is a second, smaller hit that lands EchoDelay seconds after the first. It is queued here and applied by Tick.
        private static void Postfix(ProtectionClass __instance, DamageSource __1, float __2, Actor __3, bool __4, State __state)
        {
            if (__state?.Echo == null || echoing) return;
            if (pendingEchoes.Count >= MaxPendingEchoes) return;
            pendingEchoes.Add(new PendingEcho
            {
                Target = __instance, Damage = __state.Echo, Source = __1, Extra = __2, Attacker = __3, Flag = __4,
                Due = Time.time + EchoDelay,
            });
        }
    }

    // The echo is the same hit again at EchoShare of its damage, so it goes through resistances, kill credit and the damage number
    // exactly like a hit the player made, including its own critical strike roll (it keeps the original hit's crit chance).
    private sealed class State
    {
        internal DamageStats Echo;
    }

    private struct PendingEcho
    {
        internal ProtectionClass Target;
        internal DamageStats Damage;
        internal DamageSource Source;
        internal float Extra, Due;
        internal Actor Attacker;
        internal bool Flag;
    }

    private const float EchoDelay = .3f;
    private const int MaxPendingEchoes = 64;
    private static readonly System.Collections.Generic.List<PendingEcho> pendingEchoes = new();

    // Applies the echoes that are due. A target or attacker that has gone away in the meantime just drops its echo.
    private static void ApplyDueEchoes()
    {
        if (pendingEchoes.Count == 0) return;
        float now = Time.time;
        for (int i = 0; i < pendingEchoes.Count; i++)
        {
            var echo = pendingEchoes[i];
            if (echo.Due > now) continue;
            pendingEchoes.RemoveAt(i--);
            echoing = true;
            try
            {
                var target = echo.Target.IsNullOrDestroyed() ? null : echo.Target.actor;
                if (target.IsNullOrDestroyed() || target.health.IsNullOrDestroyed() || target.health.currentHealth <= 0
                    || echo.Attacker.IsNullOrDestroyed()) continue;
                echo.Target.ApplyDamage(echo.Damage, echo.Source, echo.Extra, echo.Attacker, echo.Flag);
                if (loggedApplied++ < 5) Main.logger_instance?.Msg("Lagon’s Tempest echo applied.");
                if (EchoBlasts.Count < 32) EchoBlasts.Add(target.position());
            }
            catch (Exception ex) { ErrorLog.Report(ex, "Lagon echo"); }
            finally { echoing = false; }
        }
    }

    /// <summary>Where echoes have just landed. The overlay drains it to draw a small electric blast on each enemy.</summary>
    internal static readonly System.Collections.Generic.List<Vector3> EchoBlasts = new();

    // Diagnostic: the first hits with Tempest active, showing the Shock stacks against the limit and whether an echo was queued.
    private static void LogEcho(Actor target, bool echoed)
    {
        if (loggedEcho >= 12) return;
        loggedEcho++;
        try
        {
            var shock = AilmentList.getAilment(AilmentID.Shock);
            Main.logger_instance?.Msg("Lagon’s Tempest hit: Shock stacks "
                + (target.ailmentReceiver.IsNullOrDestroyed() ? -1 : target.ailmentReceiver.getStacks(AilmentID.Shock))
                + " / limit " + (shock.IsNullOrDestroyed() ? -1 : shock.maxInstances)
                + (echoed ? " -> echo queued." : " -> no echo."));
        }
        catch (Exception ex) { ErrorLog.Report(ex, "Lagon echo log"); }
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
        ApplyDueEchoes();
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
        pendingEchoes.Clear();
        EchoBlasts.Clear();
    }
}
