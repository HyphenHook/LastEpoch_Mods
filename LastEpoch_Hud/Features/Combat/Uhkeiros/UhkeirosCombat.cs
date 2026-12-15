using System;
using System.Collections.Generic;
using HarmonyLib;
using Il2Cpp;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using LastEpoch_Hud.Scripts.Core.Uhkeiros;
using LastEpoch_Hud.Scripts.Mods.Diagnostics;
using LastEpoch_Hud.Scripts.Mods.Items.Crafting;
using UnityEngine;

namespace LastEpoch_Hud.Scripts.Mods.Character.Uhkeiros;

/// <summary>
/// The lines of Fossilized Marrow of Uhkeiros that no native stat can express: Soulpin (status 174) and its burst, and the
/// Health a kill restores. The burst is the wearer’s own necrotic hit: their added and increased damage, critical strikes,
/// penetration and conditional bonuses apply, but it does not leech and it inflicts no new Soulpin.
/// </summary>
internal static class UhkeirosCombat
{
    private const int SoulpinId = 174;
    private const string IconName = "uhkeiros_soulpin";
    /// <summary>How long the pin takes to fall; the burst lands with it.</summary>
    internal const float StrikeSeconds = .28f;
    private const float StatReadLifetime = 1f;
    private static readonly int NecroticIndex = (int)DamageType.NECROTIC;

    private struct Strike
    {
        internal Actor Enemy;
        internal float Damage, At;
    }

    private static readonly SoulpinCounter counter = new();
    private static readonly List<Strike> strikes = new();
    /// <summary>Where pins have just started to fall. The overlay drains it.</summary>
    internal static readonly List<Actor> Pins = new();

    /// <summary>Where hits have just landed with Harvest worn. The overlay drains it.</summary>
    internal static readonly List<Vector3> SoulSlashes = new();
    // A fast attacker hits the same enemy many times a second; one slash in this time is enough to see.
    private const float SlashGap = .2f;
    private const int MaxSlashesWaiting = 24;
    private static readonly Dictionary<IntPtr, float> slashedAt = new();
    private static Ailment soulpin;
    private static bool failed;
    private static float nextPrune;
    private static float readAt = -10f, added, multiplier = 1f, penetration, critChance = .05f, critMultiplier = 2f;
    private static int loggedHit, loggedBurst;

    /// <summary>True while a burst is dealing its damage.</summary>
    internal static bool Bursting { get; private set; }

    internal static void Tick()
    {
        if (soulpin.IsNullOrDestroyed()) Register();
        try
        {
            var player = Refs_Manager.player_actor;
            if (player.IsNullOrDestroyed() || !Scenes.IsGameScene()) { Reset(); return; }
            if (Time.time >= nextPrune)
            {
                nextPrune = Time.time + 1f;
                counter.Prune(Time.timeAsDouble);
                slashedAt.Clear();
            }
            for (int i = strikes.Count - 1; i >= 0; i--)
            {
                if (Time.time < strikes[i].At) continue;
                var strike = strikes[i];
                strikes.RemoveAt(i);
                Burst(player, strike.Enemy, strike.Damage);
            }
        }
        catch (Exception ex) { ErrorLog.Report(ex, "Uhkeiros combat"); }
    }

    private static bool Alive(Actor enemy) => !enemy.IsNullOrDestroyed() && !enemy.health.IsNullOrDestroyed()
        && enemy.health.currentHealth > 0;

    // The game tells an actor's status receiver about each hit on it, but not about damage over time.
    [HarmonyPatch(typeof(AilmentReceiver), nameof(AilmentReceiver.whenHit))]
    private static class PinOnHit
    {
        private static void Postfix(AilmentReceiver __instance, Actor __1)
        {
            try
            {
                var player = Refs_Manager.player_actor;
                if (player.IsNullOrDestroyed() || __1.IsNullOrDestroyed() || __1 != player) return;
                var enemy = __instance.actor;
                if (Bursting || enemy.IsNullOrDestroyed() || enemy == player || enemy.IsMinionOfPlayer()) return;
                if (UhkeirosBuffs.IsActive(player, UhkeirosBuffKind.Harvest)) Slash(enemy);
                if (UhkeirosBuffs.IsActive(player, UhkeirosBuffKind.Blight) && Alive(enemy)) Pin(player, enemy);
            }
            catch (Exception ex) { ErrorLog.Report(ex, "Soulpin"); }
        }
    }

    private static void Slash(Actor enemy)
    {
        if (SoulSlashes.Count >= MaxSlashesWaiting
            || (slashedAt.TryGetValue(enemy.Pointer, out float last) && Time.time - last < SlashGap)) return;
        slashedAt[enemy.Pointer] = Time.time;
        SoulSlashes.Add(enemy.position());
    }

    private static void Pin(Actor player, Actor enemy)
    {
        if (counter.Resting(enemy.Pointer, Time.timeAsDouble)) return;
        int consumed = counter.Add(enemy.Pointer, Time.timeAsDouble, UhkeirosValues.SoulpinStacks, UhkeirosValues.SoulpinSeconds);
        bool shown = !soulpin.IsNullOrDestroyed() && !enemy.ailmentReceiver.IsNullOrDestroyed();
        if (consumed == 0)
        {
            if (shown) enemy.ailmentReceiver.ApplyStackOfAilmentForDuration(soulpin, UhkeirosValues.SoulpinSeconds, 0f, player, false);
            if (loggedHit++ < 12)
                Main.logger_instance?.Msg("Soulpin: " + counter.StacksOn(enemy.Pointer, Time.timeAsDouble) + " on " + enemy.gameObject.name);
            return;
        }
        counter.Rest(enemy.Pointer, Time.timeAsDouble, UhkeirosValues.SoulpinCooldown);
        if (shown) enemy.ailmentReceiver.cleanseAilment(soulpin.id, false, 1f, false, false, null, 0f, false, null, true);
        strikes.Add(new Strike
        {
            Enemy = enemy,
            Damage = UhkeirosValues.BurstDamage(enemy.health.maxHealth, consumed),
            At = Time.time + StrikeSeconds,
        });
        Pins.Add(enemy);
    }

    private static void Burst(Actor player, Actor enemy, float damage)
    {
        if (!Alive(enemy) || enemy.protection.IsNullOrDestroyed()) return;
        if (Time.time - readAt > StatReadLifetime) Read(player);
        var values = new float[Character_SelfDamage.TypeCount];
        values[NecroticIndex] = (damage + added) * multiplier;
        var hit = new DamageStats
        {
            damage = new Il2CppStructArray<float>(values),
            baseDamageTypeTags = AT.Necrotic,
            isHit = true,
            critChance = critChance,
            critMultiplier = critMultiplier,
        };
        if (penetration != 0f) hit.addPenetration(DamageType.NECROTIC, penetration);
        hit.conditionalEffects = Conditionals(player);
        float before = enemy.health.currentHealth, ward = enemy.protection.CurrentWard;
        // The game's handling of a killing hit needs to be told what dealt it.
        var source = new SimpleDamageSource(null, null, player, IrregularDamageSourceID.None).TryCast<DamageSource>();
        Bursting = true;
        try { enemy.protection.ApplyDamage(hit, source, 0f, player, false); }
        finally { Bursting = false; }
        float dealt = before - enemy.health.currentHealth + ward - enemy.protection.CurrentWard;
        if (loggedBurst++ < 12)
            Main.logger_instance?.Msg("Soulpin burst on " + enemy.gameObject.name + ": " + damage + " from Health, added " + added
                + ", multiplier " + multiplier + ", dealt " + dealt);
    }

    /// <summary>The wearer’s bonuses against some targets only, except leech.</summary>
    private static Il2CppSystem.Collections.Generic.List<DamageConditionalEffect> Conditionals(Actor player)
    {
        var copy = new Il2CppSystem.Collections.Generic.List<DamageConditionalEffect>();
        var all = player.stats.IsNullOrDestroyed() ? null : player.stats.globalDamageConditionalEffects;
        if (all == null) return copy;
        foreach (var conditional in all)
        {
            if (conditional == null || conditional.effect == null || conditional.effect.TryCast<DamageEffectLeech>() != null) continue;
            copy.Add(conditional);
        }
        return copy;
    }

    private static void Read(Actor player)
    {
        readAt = Time.time;
        added = 0f;
        multiplier = 1f;
        penetration = 0f;
        critChance = .05f; // the game's base for a hit: 5% to strike critically, for 200% damage
        critMultiplier = 2f;
        var stats = player.stats;
        if (stats.IsNullOrDestroyed()) return;
        // "More" comes back as a multiplier (nothing = 1) or as a share (nothing = 0). A special tag no stat carries shows which.
        bool isMultiplier = stats.GetTotalMore(SP.Damage, AT.None, 254, 0) > .5f;
        float flat = stats.GetTotalAdded(SP.Damage, AT.Necrotic, 0, 0, false);
        float increased = stats.GetTotalIncreased(SP.Damage, AT.Necrotic, 0, 0);
        float more = stats.GetTotalMore(SP.Damage, AT.Necrotic, 0, 0);
        float total = (1f + increased) * (isMultiplier ? more : 1f + more);
        float pen = stats.GetTotalAdded(SP.Penetration, AT.Necrotic, 0, 0, false);
        if (float.IsFinite(flat)) added = Math.Max(0f, flat);
        if (float.IsFinite(total) && total > 0f) multiplier = total; // never let a bad reading erase the hit
        if (float.IsFinite(pen)) penetration = pen;
        float chance = (critChance + stats.GetTotalAdded(SP.CriticalChance, AT.Necrotic, 0, 0, false))
            * (1f + stats.GetTotalIncreased(SP.CriticalChance, AT.Necrotic, 0, 0));
        float crit = critMultiplier + stats.GetTotalAdded(SP.CriticalMultiplier, AT.Necrotic, 0, 0, false);
        if (float.IsFinite(chance)) critChance = Math.Clamp(chance, 0f, 1f);
        if (float.IsFinite(crit)) critMultiplier = Math.Max(1f, crit);
    }

    // The game leeches from any hit credited to the player; the burst must not.
    [HarmonyPatch(typeof(PlayerLeechTracker), nameof(PlayerLeechTracker.AddLifeLeech))]
    private static class NoPlayerLeech
    {
        private static bool Prefix() => !Bursting;
    }

    [HarmonyPatch(typeof(LeechTracker), nameof(LeechTracker.AddLifeLeech))]
    private static class NoLeech
    {
        private static bool Prefix() => !Bursting;
    }

    // Offline, every enemy death is the player's doing, so a death is a kill.
    [HarmonyPatch(typeof(DeathItemDrop), nameof(DeathItemDrop.OnDeath))]
    private static class Kill
    {
        private static void Prefix(DeathItemDrop __instance)
        {
            try
            {
                if (!__instance.TryGetActor(out Actor enemy) || enemy.IsNullOrDestroyed()) return;
                counter.Remove(enemy.Pointer);
                var player = Refs_Manager.player_actor;
                if (enemy.isPlayerActor || enemy.IsMinionOfPlayer() || !Alive(player)
                    || !UhkeirosBuffs.IsActive(player, UhkeirosBuffKind.Undeath)) return;
                float health = player.health.maxHealth * UhkeirosValues.KillHealShare;
                if (health > 0 && float.IsFinite(health)) player.health.heal(health);
            }
            catch (Exception ex) { ErrorLog.Report(ex, "Uhkeiros kill"); }
        }
    }

    /// <summary>A new scene or character: the pins and the pinned enemies are gone.</summary>
    internal static void Reset()
    {
        counter.Clear();
        strikes.Clear();
        Pins.Clear();
        SoulSlashes.Clear();
        slashedAt.Clear();
        readAt = -10f;
    }

    internal static string Inspect() => "Soulpin registered: " + !soulpin.IsNullOrDestroyed() + ", enemies pinned: " + counter.Count;

    private static void Register()
    {
        if (failed || !UhkeirosBuffs.Registered) return;
        var list = AilmentList.get();
        if (list.IsNullOrDestroyed() || list.list == null) return;
        try
        {
            foreach (var existing in list.list)
                if (!existing.IsNullOrDestroyed() && (int)existing.id == SoulpinId)
                    throw new InvalidOperationException("The reserved Soulpin status ID " + SoulpinId + " is already registered.");
            var ailment = ScriptableObject.CreateInstance<Ailment>();
            ailment.hideFlags = HideFlags.HideAndDontSave;
            ailment.name = ailment.instanceName = "Uhkeiros_Soulpin";
            ailment.id = (AilmentID)SoulpinId;
            ailment.displayName = "Soulpin";
            ailment.description = "Bursts with necrotic soul fire at maximum stacks";
            ailment.duration = 1f;
            ailment.maxInstances = UhkeirosValues.SoulpinStacks;
            ailment.maxStacksThatApplyBuffs = 1;
            ailment.positive = false;
            ailment.showsInBuffUI = true;
            ailment.buffScalingType = Ailment.BuffScalingType.Individual;
            ailment.buffs = new Il2CppSystem.Collections.Generic.List<Stats.Stat>();
            var shred = AilmentList.getAilment(AilmentID.NecroticResShred);
            if (!shred.IsNullOrDestroyed()) ailment.iconSoftRef = shred.iconSoftRef;
            list.list.Add(ailment);
            list.forceRefreshDictionary();
            soulpin = ailment;
            Main.logger_instance?.Msg("Registered Soulpin (" + SoulpinId + ").");
        }
        catch (Exception ex)
        {
            failed = true;
            ErrorLog.Report(ex, "Soulpin status");
        }
    }

    // The enemy health bar draws a status from the game's own assets, so its picture is laid over it there.
    private static void ShowIcon(UIActorInfoVersion bar)
    {
        try
        {
            var art = OrbArt.Named(IconName);
            if (art == null || bar.IsNullOrDestroyed()) return;
            foreach (var icon in bar.GetComponentsInChildren<UIActorInfoAilmentIcon>(true))
            {
                if (icon.IsNullOrDestroyed() || icon.ailmentIcon.IsNullOrDestroyed()) continue;
                if (!icon.activeAilment.IsNullOrDestroyed() && (int)icon.activeAilment.id == SoulpinId)
                    icon.ailmentIcon.overrideSprite = art;
                // The bar reuses its icons for other statuses.
                else if (icon.ailmentIcon.overrideSprite == art) icon.ailmentIcon.overrideSprite = null;
            }
        }
        catch (Exception ex) { ErrorLog.Report(ex, "Soulpin icon"); }
    }

    [HarmonyPatch(typeof(UIActorInfoVersion), "setupNewAilmentIcon")]
    private static class NewIcon
    {
        private static void Postfix(UIActorInfoVersion __instance) => ShowIcon(__instance);
    }

    [HarmonyPatch(typeof(UIActorInfoVersion), "setUpInitialAilmentIcons")]
    private static class InitialIcons
    {
        private static void Postfix(UIActorInfoVersion __instance) => ShowIcon(__instance);
    }

    [HarmonyPatch(typeof(UIActorInfoVersion), "onAilmentVFXCountChanged")]
    private static class ChangedIcon
    {
        private static void Postfix(UIActorInfoVersion __instance) => ShowIcon(__instance);
    }
}
