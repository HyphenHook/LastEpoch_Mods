using System;
using HarmonyLib;
using Il2Cpp;
using LastEpoch_Hud.Scripts.Core.Gaspar;
using LastEpoch_Hud.Scripts.Mods.Character.Buffs;
using LastEpoch_Hud.Scripts.Mods.Items.Crafting;
using UnityEngine;

namespace LastEpoch_Hud.Scripts.Mods.Character.Gaspar;

/// <summary>
/// Gaspar’s Convergence’s curse on nearby enemies: a custom negative status (166) that lowers Fire, Cold and Lightning
/// resistance. It copies the stat each of the game’s own resistance shreds changes, at the aura’s strength, so it stacks
/// with those shreds and is not reduced against bosses.
/// </summary>
internal static class GasparAura
{
    private const int DebuffId = 166;
    private static readonly AilmentID[] Shreds = { AilmentID.FireResShred, AilmentID.ColdResShred, AilmentID.LightningResShred };
    private static readonly SP[] Resistances = { SP.FireResistance, SP.ColdResistance, SP.LightningResistance };
    private static Ailment debuff;
    private static bool failed;
    private static readonly CurseZone zone = new("Gaspar’s Convergence", Lowered);

    internal static void Tick()
    {
        if (debuff.IsNullOrDestroyed()) { Register(); return; }
        try
        {
            var player = Refs_Manager.player_actor;
            if (player.IsNullOrDestroyed()) zone.Forget();
            else if (!GasparBuffs.IsActive(player, GasparBuffKind.Convergence)) zone.Release(debuff);
            else zone.Tick(player, debuff, GasparValues.AuraRange);
        }
        catch (Exception ex) { ErrorLog.Report(ex, "Gaspar resistance aura"); }
    }

    /// <summary>A new scene: the cursed enemies are gone.</summary>
    internal static void Reset() => zone.Forget();

    // The game's shreds add to the "Negative ... Resistance" stats, so those are what show the curse working.
    private static string Lowered(Actor enemy) => enemy.stats.IsNullOrDestroyed() ? "no stats" :
        "Fire/Cold/Lightning resistance lowered by "
        + enemy.stats.GetTotalAdded(SP.NegativeFireResistance, AT.None, 0, 0, false) + "/"
        + enemy.stats.GetTotalAdded(SP.NegativeColdResistance, AT.None, 0, 0, false) + "/"
        + enemy.stats.GetTotalAdded(SP.NegativeLightningResistance, AT.None, 0, 0, false);

    private const string IconName = "gaspar_exposure";
    private static bool iconLogged;

    // The enemy health bar draws a status from the game's own assets, so the curse's picture is laid over it there.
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
                {
                    icon.ailmentIcon.overrideSprite = art;
                    if (iconLogged) continue;
                    iconLogged = true;
                    Main.logger_instance?.Msg("Gaspar’s Convergence: the curse icon is on an enemy health bar.");
                }
                // The bar reuses its icons for other statuses.
                else if (icon.ailmentIcon.overrideSprite == art) icon.ailmentIcon.overrideSprite = null;
            }
        }
        catch (Exception ex) { ErrorLog.Report(ex, "Gaspar curse icon"); }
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

    private static void Register()
    {
        if (failed || !GasparBuffs.Registered) return;
        var list = AilmentList.get();
        if (list.IsNullOrDestroyed() || list.list == null) return;
        try
        {
            foreach (var existing in list.list)
                if (!existing.IsNullOrDestroyed() && (int)existing.id == DebuffId)
                    throw new InvalidOperationException("The reserved Gaspar aura status ID " + DebuffId + " is already registered.");
            var ailment = ScriptableObject.CreateInstance<Ailment>();
            ailment.hideFlags = HideFlags.HideAndDontSave;
            ailment.name = ailment.instanceName = "Gaspar_ConvergenceAura";
            ailment.id = (AilmentID)DebuffId;
            ailment.displayName = "Gaspar’s Convergence";
            ailment.description = "Reduced Elemental Resistance";
            ailment.duration = 1f;
            ailment.maxInstances = 1;
            ailment.maxStacksThatApplyBuffs = 1;
            ailment.positive = false;
            ailment.showsInBuffUI = true;
            ailment.buffScalingType = Ailment.BuffScalingType.Individual;
            ailment.buffs = new Il2CppSystem.Collections.Generic.List<Stats.Stat>();
            for (int i = 0; i < Shreds.Length; i++) ailment.buffs.Add(ResistanceStat(ailment, i));
            list.list.Add(ailment);
            list.forceRefreshDictionary();
            debuff = ailment;
            Main.logger_instance?.Msg("Registered Gaspar’s Convergence aura status (" + DebuffId + ").");
        }
        catch (Exception ex)
        {
            failed = true;
            ErrorLog.Report(ex, "Gaspar aura status");
        }
    }

    // The game's shred for this element says which stat lowers that resistance, and with which sign.
    private static Stats.Stat ResistanceStat(Ailment ailment, int element)
    {
        float amount = GasparValues.AuraResistance;
        var shred = AilmentList.getAilment(Shreds[element]);
        if (!shred.IsNullOrDestroyed())
        {
            ailment.iconSoftRef = shred.iconSoftRef;
            if (shred.buffs != null && shred.buffs.Count > 0 && shred.buffs[0].addedValue != 0f)
            {
                var native = shred.buffs[0];
                Main.logger_instance?.Msg("Gaspar aura: " + Shreds[element] + " changes " + native.property + " tags " + native.tags
                    + " by " + native.addedValue + " per stack.");
                return new Stats.Stat(native.property, native.tags, Math.Sign(native.addedValue) * amount, 0f, 0f,
                    native.specialTag, native.extraTag);
            }
        }
        Main.logger_instance?.Warning("Gaspar aura: " + Shreds[element] + " has no added stat to copy; lowering " + Resistances[element] + " directly.");
        return Stats.AddedStat(Resistances[element], AT.None, -amount, 0, 0);
    }
}
