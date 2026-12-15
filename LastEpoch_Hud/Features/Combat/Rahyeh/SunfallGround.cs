using System;
using System.Collections.Generic;
using HarmonyLib;
using Il2Cpp;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using LastEpoch_Hud.Scripts.Core.Heorot;
using LastEpoch_Hud.Scripts.Core.Rahyeh;
using LastEpoch_Hud.Scripts.Mods.Diagnostics;
using LastEpoch_Hud.Scripts.Mods.Items.Crafting;
using UnityEngine;

namespace LastEpoch_Hud.Scripts.Mods.Character.Rahyeh;

/// <summary>
/// Rahyeh’s Sunfall’s Solar Ground. The character leaves a burning trail. Enemies on it have Solar Combustion (170): a
/// burn made from the game’s own Ignite but counted separately from it, which the game deals and scales with the
/// character’s bonuses, and which also lowers Fire Resistance. It is taken off as soon as the enemy leaves the ground.
/// While on it they are also Ignited every few seconds, as if the character had hit them.
/// </summary>
internal static class SunfallGround
{
    private const int DebuffId = 170;
    private const string IconName = "rahyeh_combustion";
    private const float ScanInterval = .25f;
    // Applying or removing a status makes the game recalculate that enemy's stats, so a crowd is spread over frames.
    private const int ChangesPerFrame = 2;
    private static readonly int FireIndex = (int)DamageType.FIRE;

    private sealed class Burn
    {
        internal Actor Enemy;
        internal double NextApply, SeenOnGround;
        internal bool HasStatus, Left;
    }

    internal static readonly SunfallField Field = new();
    private static readonly Dictionary<IntPtr, Burn> burning = new();
    private static readonly List<IntPtr> done = new();
    private static readonly Dictionary<IntPtr, double> ignitedAt = new();
    private static Ailment debuff;
    private static bool failed;
    private static float nextScan;
    private static int loggedIn, loggedIgnite;

    /// <summary>The enemies that are combusting, for the overlay.</summary>
    internal static void CollectBurning(List<Actor> into)
    {
        into.Clear();
        foreach (var burn in burning.Values)
        {
            if (burn.HasStatus && Alive(burn.Enemy)) into.Add(burn.Enemy);
        }
    }

    internal static void Tick()
    {
        if (debuff.IsNullOrDestroyed()) { Register(); return; }
        try
        {
            var player = Refs_Manager.player_actor;
            if (player.IsNullOrDestroyed() || !Scenes.IsGameScene()) { Reset(); return; }
            double now = Time.timeAsDouble;
            bool alive = !player.health.IsNullOrDestroyed() && player.health.currentHealth > 0;
            Vector3 at = player.position();
            Field.Update(now, at.x, at.y, at.z, alive && RahyehBuffs.IsActive(player, RahyehBuffKind.Sunfall),
                RahyehValues.GroundSpacing, RahyehValues.GroundSeconds, RahyehValues.GroundMax);
            if (Field.Patches.Count > 0 && Time.time >= nextScan)
            {
                nextScan = Time.time + ScanInterval;
                Scan(player, now);
            }
            if (burning.Count > 0) Update(player, now);
        }
        catch (Exception ex) { ErrorLog.Report(ex, "Solar Ground"); }
    }

    private static void Scan(Actor player, double now)
    {
        var alignment = player.GetAlignment();
        float radius = RahyehValues.GroundRadius;
        foreach (var patch in Field.Patches)
        {
            var position = new Vector3(patch.X, patch.Y, patch.Z);
            float range = radius;
            if (!alignment.TryGetEnemiesInRangeOfLocation(ref position, ref range, out var enemies, null)) continue;
            foreach (var enemy in enemies)
            {
                if (!Alive(enemy)) continue;
                if (!burning.TryGetValue(enemy.Pointer, out var burn))
                    burning[enemy.Pointer] = burn = new Burn { Enemy = enemy };
                burn.SeenOnGround = now;
            }
        }
    }

    private static void Update(Actor player, double now)
    {
        int changes = 0;
        done.Clear();
        foreach (var pair in burning)
        {
            var burn = pair.Value;
            var enemy = burn.Enemy;
            if (!Alive(enemy) || enemy.ailmentReceiver.IsNullOrDestroyed()) { done.Add(pair.Key); continue; }
            // Missed by two scans: it has left the ground.
            if (now - burn.SeenOnGround > ScanInterval * 1.6f)
            {
                // The burn is left to run out; it is put on once more as the enemy leaves, so its whole time runs from here.
                if (!burn.HasStatus || (burn.Left && !Carries(enemy, debuff.id))) done.Add(pair.Key);
                else if (!burn.Left && changes < ChangesPerFrame)
                {
                    Inflict(player, enemy, debuff);
                    changes++;
                    burn.Left = true;
                    burn.NextApply = now;
                }
                continue;
            }
            burn.Left = false;
            // Put on as it steps on, and renewed shortly before it would run out.
            if (now >= burn.NextApply && changes < ChangesPerFrame)
            {
                Inflict(player, enemy, debuff);
                changes++;
                burn.NextApply = now + Math.Max(.5f, RahyehValues.CombustionSeconds - 1f);
                if (!burn.HasStatus)
                {
                    burn.HasStatus = true;
                    RahyehCombat.Burst(enemy.position());
                    if (loggedIn++ < 5) Report("Solar Combustion", enemy, DebuffId);
                }
            }
            if (!ignitedAt.TryGetValue(pair.Key, out double last) || now - last >= RahyehValues.GroundIgniteInterval)
            {
                if (ignitedAt.Count > 512) ignitedAt.Clear();
                ignitedAt[pair.Key] = now;
                var ignite = AilmentList.getAilment(AilmentID.Ignite);
                if (!ignite.IsNullOrDestroyed()) Inflict(player, enemy, ignite);
                if (loggedIgnite++ < 8) Report("Solar Ground’s Ignite", enemy, (int)AilmentID.Ignite);
            }
        }
        foreach (var key in done) burning.Remove(key);
    }

    private static bool Carries(Actor enemy, AilmentID id)
    {
        var ailments = enemy.ailmentReceiver.ailments;
        for (int i = ailments.Count - 1; i >= 0; i--)
        {
            var active = ailments[i];
            if (active != null && !active.ailment.IsNullOrDestroyed() && active.ailment.id == id) return true;
        }
        return false;
    }

    // One stack with the character as its creator and the character’s stats as what raises it, as a hit inflicts it.
    private static void Inflict(Actor player, Actor enemy, Ailment ailment) =>
        enemy.ailmentReceiver.ApplyAilment(ailment, player, null, null, null, player.stats, player.GetAlignment(), 1f, 0f, 0f,
            UseType.AilmentProc, false, 0f, 0f);

    // What the newest stack really carries, to check that it counts the character’s bonuses.
    private static void Report(string what, Actor enemy, int id)
    {
        var ailments = enemy.ailmentReceiver.ailments;
        for (int i = ailments.Count - 1; i >= 0; i--)
        {
            var active = ailments[i];
            if (active == null || active.ailment.IsNullOrDestroyed() || (int)active.ailment.id != id) continue;
            var damage = active.damageStats?.damage;
            Main.logger_instance?.Msg(what + " on " + enemy.gameObject.name + ": Fire damage "
                + (damage != null && damage.Length > FireIndex ? damage[FireIndex] : -1f) + ", multiplier " + active.TotalDamageMultiplier
                + ", more " + active.moreDamage + ", duration " + active.totalDuration);
            return;
        }
        Main.logger_instance?.Msg(what + ": not found on " + enemy.gameObject.name + " after applying it.");
    }

    private static bool Alive(Actor enemy) => !enemy.IsNullOrDestroyed() && !enemy.health.IsNullOrDestroyed()
        && enemy.health.currentHealth > 0;

    /// <summary>A new scene or character: the ground and the burning enemies are gone.</summary>
    internal static void Reset()
    {
        Field.Clear();
        burning.Clear();
        ignitedAt.Clear();
        nextScan = 0f;
    }

    private static void Register()
    {
        if (failed || !RahyehBuffs.Registered) return;
        var list = AilmentList.get();
        if (list.IsNullOrDestroyed() || list.list == null) return;
        try
        {
            foreach (var existing in list.list)
                if (!existing.IsNullOrDestroyed() && (int)existing.id == DebuffId)
                    throw new InvalidOperationException("The reserved Solar Combustion status ID " + DebuffId + " is already registered.");
            var ignite = AilmentList.getAilment(AilmentID.Ignite);
            if (ignite.IsNullOrDestroyed() || ignite.baseDamage == null) return;
            // It burns as Ignite does (the same damage record and tags), but is its own status with its own looks.
            var ailment = ScriptableObject.CreateInstance<Ailment>();
            var record = new DamageStatsHolder.BaseDamageStats(ignite.baseDamage);
            var amounts = new float[ignite.baseDamage.damage.Length];
            amounts[FireIndex] = RahyehValues.CombustionDamage;
            record.damage = new Il2CppStructArray<float>(amounts);
            ailment.baseDamage = record;
            ailment.dealsDamage = true;
            ailment.tags = ignite.tags;
            ailment.hideFlags = HideFlags.HideAndDontSave;
            ailment.name = ailment.instanceName = "Rahyeh_SolarCombustion";
            ailment.id = (AilmentID)DebuffId;
            ailment.displayName = "Solar Combustion";
            ailment.description = "Burning, with reduced Fire Resistance";
            ailment.duration = RahyehValues.CombustionSeconds;
            ailment.spreads = false;
            ailment.uncleansable = false;
            ailment.isCurse = false;
            ailment.maxInstances = 1;
            ailment.maxStacksThatApplyBuffs = 1;
            ailment.positive = false;
            ailment.showsInBuffUI = true;
            ailment.buffScalingType = Ailment.BuffScalingType.Individual;
            ailment.buffs = new Il2CppSystem.Collections.Generic.List<Stats.Stat>();
            ailment.buffs.Add(ResistanceStat(ailment));
            list.list.Add(ailment);
            list.forceRefreshDictionary();
            debuff = ailment;
            Main.logger_instance?.Msg("Registered Solar Combustion (" + DebuffId + "): " + amounts[FireIndex] + " Fire damage over " + ailment.duration
                + " s; Ignite keeps " + ignite.baseDamage.damage[FireIndex] + " over " + ignite.duration + " s.");
        }
        catch (Exception ex)
        {
            failed = true;
            ErrorLog.Report(ex, "Solar Combustion status");
        }
    }

    // The game's own Fire shred says which stat lowers Fire Resistance, and with which sign.
    private static Stats.Stat ResistanceStat(Ailment ailment)
    {
        float amount = RahyehValues.CombustionResistance;
        var shred = AilmentList.getAilment(AilmentID.FireResShred);
        if (!shred.IsNullOrDestroyed())
        {
            ailment.iconSoftRef = shred.iconSoftRef;
            if (shred.buffs != null && shred.buffs.Count > 0 && shred.buffs[0].addedValue != 0f)
            {
                var native = shred.buffs[0];
                return new Stats.Stat(native.property, native.tags, Math.Sign(native.addedValue) * amount, 0f, 0f,
                    native.specialTag, native.extraTag);
            }
        }
        return Stats.AddedStat(SP.FireResistance, AT.None, -amount, 0, 0);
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
                if (!icon.activeAilment.IsNullOrDestroyed() && (int)icon.activeAilment.id == DebuffId)
                    icon.ailmentIcon.overrideSprite = art;
                // The bar reuses its icons for other statuses.
                else if (icon.ailmentIcon.overrideSprite == art) icon.ailmentIcon.overrideSprite = null;
            }
        }
        catch (Exception ex) { ErrorLog.Report(ex, "Solar Combustion icon"); }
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
