using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Il2Cpp;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using LastEpoch_Hud.Scripts.Core.Gaspar;
using LastEpoch_Hud.Scripts.Mods.Diagnostics;
using UnityEngine;

namespace LastEpoch_Hud.Scripts.Mods.Character.Gaspar;

/// <summary>
/// The lines of Gaspar’s Core that no native stat can express: Divergence’s kill explosion and Convergence’s Elemental
/// Barrier. Flat, chance and penetration stats belong to <see cref="GasparBuffs" />, the resistance curse to
/// <see cref="GasparAura" />.
/// </summary>
internal static class GasparCombat
{
    private const int FireIndex = (int)DamageType.FIRE;
    private const int ColdIndex = (int)DamageType.COLD;
    private const int LightningIndex = (int)DamageType.LIGHTNING;
    private static readonly int[] Elements = { FireIndex, ColdIndex, LightningIndex };
    private static readonly SP[] Resistances = { SP.FireResistance, SP.ColdResistance, SP.LightningResistance };

    internal static readonly ElementalBarrier Barrier = new();
    /// <summary>The Barrier’s full size at the character’s level (0 while Convergence is not worn).</summary>
    internal static float BarrierMaximum { get; private set; }
    /// <summary>Where explosions have just gone off. The overlay drains it to draw them.</summary>
    internal static readonly List<Vector3> Blasts = new();

    private struct Explosion
    {
        internal Vector3 Position;
        internal float Damage;
    }

    private static readonly Queue<Explosion> pending = new();
    private static readonly Dictionary<IntPtr, (Actor Enemy, float Damage, int Explosions)> struck = new();
    private static readonly HashSet<IntPtr> exploded = new();
    /// <summary>True while an explosion is dealing its damage.</summary>
    internal static bool Exploding { get; private set; }
    private static int loggedFailed, loggedKill;
    private static int loggedDeath, loggedHit, loggedBarrier;

    internal static void Tick()
    {
        var player = Refs_Manager.player_actor;
        if (player.IsNullOrDestroyed()) return;
        if (GasparBuffs.IsActive(player, GasparBuffKind.Convergence)) UpdateBarrier();
        else
        {
            Barrier.Reset(); // It starts empty each time the Core is worn.
            BarrierMaximum = 0f;
        }
        Explode(player);
    }

    private static void UpdateBarrier()
    {
        var experience = Refs_Manager.exp_tracker;
        if (experience.IsNullOrDestroyed()) return;
        BarrierMaximum = experience.CurrentLevel * GasparValues.BarrierPerLevel;
        Barrier.Update(Time.timeAsDouble, BarrierMaximum,
            GasparValues.BarrierDelay, GasparValues.BarrierRefillSeconds);
    }

    // The barrier takes its share out of the hit before the game applies it, and puts it back afterwards, because the same
    // DamageStats can be used for other targets. It runs after the other patches, so they still see the whole hit.
    [HarmonyPatch(typeof(ProtectionClass), nameof(ProtectionClass.ApplyDamage))]
    private static class BarrierHit
    {
        [HarmonyPriority(Priority.Last)]
        private static void Prefix(ProtectionClass __instance, DamageStats __0, Actor __3, out float[] __state)
        {
            __state = null;
            if (__0?.damage == null || __0.damage.Length <= LightningIndex) return;
            try
            {
                var target = __instance.actor;
                if (target.IsNullOrDestroyed() || target != Refs_Manager.player_actor || __3 == target
                    || !GasparBuffs.IsActive(target, GasparBuffKind.Convergence)) return;
                UpdateBarrier();
                float[] original = null;
                for (int i = 0; i < Elements.Length; i++)
                {
                    float raw = __0.damage[Elements[i]];
                    if (raw <= 0) continue;
                    float resistance = target.stats.IsNullOrDestroyed() ? 0f
                        : Math.Min(.75f, target.stats.GetTotalAdded(Resistances[i], AT.None, 0, 0, false));
                    float kept = Barrier.Absorb(Time.timeAsDouble, raw, resistance);
                    if (kept >= 1f) continue;
                    original ??= __0.damage.ToArray();
                    __0.damage[Elements[i]] = raw * kept;
                    if (loggedBarrier++ < 8)
                        Main.logger_instance?.Msg("Gaspar’s Convergence: barrier absorbed " + raw * (1f - kept) + " of " + raw
                            + " elemental damage (before resistance); " + Barrier.Amount + " left.");
                }
                __state = original;
            }
            catch (Exception ex) { ErrorLog.Report(ex, "Gaspar barrier"); }
        }

        private static void Postfix(DamageStats __0, float[] __state)
        {
            if (__state == null || __0?.damage == null) return;
            for (int i = 0; i < __state.Length && i < __0.damage.Length; i++) __0.damage[i] = __state[i];
        }
    }

    // Offline, every enemy death is the player's doing, so a death is a kill. This also covers kills by damage over time.
    [HarmonyPatch(typeof(DeathItemDrop), nameof(DeathItemDrop.OnDeath))]
    private static class Kill
    {
        private static void Prefix(DeathItemDrop __instance)
        {
            try
            {
                var player = Refs_Manager.player_actor;
                if (player.IsNullOrDestroyed() || !GasparBuffs.IsActive(player, GasparBuffKind.Divergence)) return;
                if (!__instance.TryGetActor(out Actor enemy) || enemy.IsNullOrDestroyed() || enemy.isPlayerActor
                    || enemy.IsMinionOfPlayer() || enemy.health.IsNullOrDestroyed() || enemy.ailmentReceiver.IsNullOrDestroyed()) return;
                var ailments = enemy.ailmentReceiver;
                bool ignited = ailments.hasAilment(AilmentID.Ignite), chilled = ailments.hasAilment(AilmentID.Chill),
                    shocked = ailments.hasAilment(AilmentID.Shock);
                if (loggedDeath++ < 8)
                    Main.logger_instance?.Msg("Gaspar’s Divergence kill: ignited=" + ignited + " chilled=" + chilled + " shocked=" + shocked);
                if (!ignited || !chilled || !shocked || !exploded.Add(enemy.Pointer)) return;
                pending.Enqueue(new Explosion
                {
                    Position = enemy.position(),
                    Damage = enemy.health.maxHealth * GasparValues.ExplosionHealthShare,
                });
            }
            catch (Exception ex) { ErrorLog.Report(ex, "Gaspar explosion check"); }
        }
    }

    // Explosions run a frame after the kill, so one that kills queues the next instead of recursing. Every waiting explosion
    // goes off at once, with no limit; their damage is added up per enemy, so a long chain costs one hit on each enemy.
    private static void Explode(Actor player)
    {
        if (pending.Count == 0) return;
        try
        {
            var alignment = player.GetAlignment();
            struck.Clear();
            int explosions = 0;
            while (pending.Count > 0)
            {
                var explosion = pending.Dequeue();
                if (explosion.Damage <= 0) continue;
                explosions++;
                Blasts.Add(explosion.Position);
                Vector3 position = explosion.Position;
                float range = GasparValues.ExplosionRadius;
                if (!alignment.TryGetEnemiesInRangeOfLocation(ref position, ref range, out var enemies, null)) continue;
                foreach (var enemy in enemies)
                {
                    if (enemy.IsNullOrDestroyed() || enemy.protection.IsNullOrDestroyed() || enemy.health.IsNullOrDestroyed()
                        || enemy.health.currentHealth <= 0) continue;
                    struck.TryGetValue(enemy.Pointer, out var sum);
                    struck[enemy.Pointer] = (enemy, sum.Damage + explosion.Damage, sum.Explosions + 1);
                }
            }
            exploded.Clear(); // the game reuses enemies, so one that died may die, and explode, again
            if (struck.Count == 0) return;
            StutterWatch.Mark(explosions + " explosions on " + struck.Count + " enemies");
            Exploding = true;
            try
            {
                // The game's handling of a killing hit needs to be told what dealt it.
                var source = new SimpleDamageSource(null, null, player, IrregularDamageSourceID.None).TryCast<DamageSource>();
                foreach (var (enemy, damage, hits) in struck.Values)
                {
                    try { Hit(player, enemy, source, damage, hits); }
                    catch (Exception ex)
                    {
                        // One enemy the game cannot take the hit on must not spare the rest.
                        if (loggedFailed++ < 5)
                            Main.logger_instance?.Warning("Gaspar’s Divergence hit failed on " + enemy.gameObject.name + " (health "
                                + enemy.health.currentHealth + " of " + enemy.health.maxHealth + ")");
                        ErrorLog.Report(ex, "Gaspar explosion hit");
                    }
                }
            }
            finally
            {
                Exploding = false;
                struck.Clear();
            }
        }
        catch (Exception ex) { ErrorLog.Report(ex, "Gaspar explosion"); }
    }

    private static void Hit(Actor player, Actor enemy, DamageSource source, float damage, int hits)
    {
        float before = enemy.health.currentHealth;
        // Before the damage, so that an enemy this kills carries them and can explode in turn.
        GasparExplosionDamage.Inflict(player, enemy, hits);
        enemy.protection.ApplyDamage(GasparExplosionDamage.Build(player, damage, hits), source, 0f, player, false);
        bool killed = enemy.health.currentHealth <= 0;
        if (loggedHit++ < 20 || (killed && loggedKill++ < 8))
            Main.logger_instance?.Msg("Gaspar’s Divergence " + (killed ? "killed " : "hit ") + enemy.gameObject.name + ": " + damage
                + " of each element from " + hits + " explosions, before bonuses; health " + before + " -> " + enemy.health.currentHealth
                + " of " + enemy.health.maxHealth);
    }

    // The game leeches from any hit credited to the player; the explosion's must not.
    [HarmonyPatch(typeof(PlayerLeechTracker), nameof(PlayerLeechTracker.AddLifeLeech))]
    private static class NoPlayerLeech
    {
        private static bool Prefix() => !Exploding;
    }

    [HarmonyPatch(typeof(LeechTracker), nameof(LeechTracker.AddLifeLeech))]
    private static class NoLeech
    {
        private static bool Prefix() => !Exploding;
    }

    internal static void Reset()
    {
        Barrier.Reset();
        BarrierMaximum = 0f;
        Blasts.Clear();
        pending.Clear();
        exploded.Clear();
        struck.Clear();
        GasparExplosionDamage.Reset();
    }
}
