using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Il2Cpp;
using LastEpoch_Hud.Scripts.Core.CustomItems;
using LastEpoch_Hud.Scripts.Core.CustomItems.Affixes;
using LastEpoch_Hud.Scripts.Core.Frenzy;
using LastEpoch_Hud.Scripts.Mods.Character.Frenzy;
using LastEpoch_Hud.Scripts.Mods.Character.Heorot;
using LastEpoch_Hud.Scripts.Mods.Items.Accessories;
using LastEpoch_Hud.Scripts.Mods.Items.AutoLoot;
using LastEpoch_Hud.Scripts.Mods.Items.CustomItems;
using UnityEngine;

namespace LastEpoch_Hud.Scripts.Mods.Items.Charms;

/// <summary>
/// Shadow Mirage Emblem, a unique Charm:
/// 1. Black Blade of Chaos's Lethal Mirage mod (no invulnerability, a much quicker attack), copied from the game's unique.
/// 2. Lethal Mirage spends a Frenzy Charge instead of its cooldown while the wearer has one.
/// 3. Lethal Mirage's cooldown is 200% longer.
/// The Charm slot is the mod's own, so the item's mods are not applied by the game: the copied mod's stat is added here.
/// </summary>
internal static class ShadowMirageEmblem
{
    private static readonly CustomUniqueSpec Spec = CustomUniqueSpecs.ShadowMirageEmblem;
    internal static string Name => Spec.Name;
    private static ushort UniqueId => Spec.UniqueId;
    private const string SourceUnique = "Black Blade of Chaos";
    private const int LethalMirageAbilityId = 468; // AbilityID.lethalMirage

    private static readonly CustomUniqueRegistrar registrar = CreateRegistrar();
    private static List<UniqueItemMod> copiedMods = new();
    private static bool announced;

    // The copied mod's stats currently added to a character.
    private static BaseStats appliedTo;
    private static bool appliedWorn;
    private static readonly List<(
        SP Property,
        float Value,
        BaseStats.ModType Type,
        AT Tags,
        byte SpecialTag,
        int ExtraTag
    )> applied = new();

    private static bool loggedCharge,
        loggedCooldown,
        loggedNoCharge;

    internal static bool IsRegistered => registrar.IsRegistered;

    internal static bool IsEmblem(ItemData item) =>
        CharmEquipment.IsCharm(item) && item.uniqueID == UniqueId;

    internal static Sprite IconFor(ItemData item) =>
        IsEmblem(item) ? CustomItemIcons.Get(CustomUniqueLookup.IndexOf(UniqueId)) : null;

    private static bool Worn => IsEmblem(CharmEquipment.Equipped);

    private static CustomUniqueRegistrar CreateRegistrar()
    {
        CustomItemLocalization.Table.Register(CustomItemKeys.UniqueName(UniqueId), _ => Name);
        CustomItemLocalization.Table.Register(
            CustomItemKeys.UniqueLore(UniqueId),
            _ => "Fury is the only coin the shadows accept."
        );
        return new CustomUniqueRegistrar(
            new CustomUniqueDefinition
            {
                Spec = Spec,
                Flags = () => new CustomUniqueFlags(false, false, true),
                Mods = Array.Empty<CustomUniqueMod>(),
                NativeMods = CopyMirageMods,
                // The copied mods first, with the game's own wording, then the two lines of this Charm.
                TooltipEntries = () =>
                    Enumerable
                        .Range(0, copiedMods.Count)
                        .Select(i => (byte)i)
                        .Append(CustomUniqueAffixes.DescriptionEntry)
                        .ToArray(),
                Description = _ => DescriptionText(false),
            }
        );
    }

    /// <summary>The Charm's own lines; with the Alt tooltip, a blue context line under each, as the game does.</summary>
    private static string DescriptionText(bool expanded)
    {
        var lines = new List<string>
        {
            FrenzyLine,
        };
        if (expanded)
            lines.Add(
                Explain(
                    "While you have a Frenzy Charge, using Lethal Mirage spends one and gives back the cooldown it used. "
                        + "With none, it goes on cooldown as normal."
                )
            );
        lines.Add(
            "Lethal Mirage cooldown is "
                + FrenzyRules.LongerPercent(FrenzyValues.MirageCooldownMultiplier)
                + "% longer"
        );
        if (expanded)
            lines.Add(
                Explain(
                    "Its cooldown is multiplied by "
                        + HeorotBuffs.Number(FrenzyValues.MirageCooldownMultiplier)
                        + ", after your other cooldown modifiers."
                )
            );
        return string.Join("\n", lines);
    }

    private const string FrenzyLine = "Lethal Mirage consumes a Frenzy Charge instead of going on cooldown";

    private static string Explain(string text) => "<color=#99B0FF>" + text + "</color>";

    // The Alt tooltip (range and explanation modes) shows the context lines.
    [HarmonyPatch(typeof(TooltipItemManager), nameof(TooltipItemManager.GetUniqueDescription))]
    private static class ExpandedDescription
    {
        [HarmonyPostfix]
        private static void Postfix(
            ItemDataUnpacked __0,
            TooltipMode __4,
            ref Il2CppSystem.Collections.Generic.List<string> __result
        )
        {
            if (!IsEmblem(__0))
                return;
            bool expanded =
                __4 == TooltipMode.DefaultModRanges
                || __4 == TooltipMode.CompareModRanges
                || __4 == TooltipMode.Explanation;
            if (!expanded)
                return;
            // Keep the game's own lines (the copied Lethal Mirage mods) and swap only this Charm's lines for the
            // ones with context. A new list: the game may cache the one it returned.
            var withContext = new Il2CppSystem.Collections.Generic.List<string>();
            bool swapped = false;
            if (__result != null)
                foreach (string line in __result)
                {
                    if (!swapped && line != null && line.Contains(FrenzyLine))
                    {
                        withContext.Add(DescriptionText(true));
                        swapped = true;
                    }
                    else
                        withContext.Add(line);
                }
            if (!swapped)
                withContext.Add(DescriptionText(true));
            __result = withContext;
        }
    }

    /// <summary>Black Blade of Chaos's Lethal Mirage mods, copied with their best value and no roll.</summary>
    private static IReadOnlyList<UniqueItemMod> CopyMirageMods()
    {
        copiedMods = new List<UniqueItemMod>();
        try
        {
            UniqueList.Entry source = null;
            foreach (var entry in Refs_Manager.unique_list.uniques)
                if (
                    !entry.IsNullOrDestroyed()
                    && (entry.name == SourceUnique || entry.displayName == SourceUnique)
                )
                {
                    source = entry;
                    break;
                }
            if (source == null || source.mods == null)
            {
                Main.logger_instance?.Warning(
                    Name
                        + ": "
                        + SourceUnique
                        + " was not found, so its Lethal Mirage line is missing."
                );
                return copiedMods;
            }
            var mods = source.mods.ToArray().Where(m => m != null).ToList();
            Main.logger_instance?.Msg(
                Name
                    + ": "
                    + SourceUnique
                    + " (unique "
                    + source.uniqueID
                    + ") mods: "
                    + string.Join(
                        " | ",
                        mods.Select(m =>
                            m.property
                            + " tags "
                            + m.tags
                            + " special "
                            + m.specialTag
                            + " extra "
                            + m.extraTag
                            + " "
                            + m.type
                            + " "
                            + m.value
                            + ".."
                            + m.maxValue
                            + (m.hideInTooltip ? " hidden" : "")
                        )
                    )
            );
            // Lethal Mirage's ability properties carry its ability ID; if none does, a single ability-property mod is used.
            var picks = mods.Where(m =>
                    m.property == SP.AbilityProperty && m.extraTag == LethalMirageAbilityId
                )
                .ToList();
            if (picks.Count == 0)
            {
                var abilityMods = mods.Where(m => m.property == SP.AbilityProperty).ToList();
                if (abilityMods.Count == 1)
                    picks = abilityMods;
            }
            if (picks.Count == 0)
            {
                Main.logger_instance?.Warning(
                    Name
                        + ": could not tell which "
                        + SourceUnique
                        + " mod is the Lethal Mirage one (see the list above)."
                );
                return copiedMods;
            }
            foreach (var mod in picks)
            {
                float best = mod.canRoll ? mod.maxValue : mod.value;
                copiedMods.Add(
                    new UniqueItemMod
                    {
                        property = mod.property,
                        tags = mod.tags,
                        specialTag = mod.specialTag,
                        extraTag = mod.extraTag,
                        type = mod.type,
                        value = best,
                        maxValue = best,
                        canRoll = false,
                        hideInTooltip = mod.hideInTooltip,
                    }
                );
            }
            Main.logger_instance?.Msg(
                Name
                    + ": copied "
                    + copiedMods.Count
                    + " Lethal Mirage mod(s) from "
                    + SourceUnique
                    + "."
            );
        }
        catch (Exception ex)
        {
            copiedMods = new List<UniqueItemMod>();
            ErrorLog.Report(ex, Name + " mod copy");
        }
        return copiedMods;
    }

    internal static void Tick()
    {
        if (!CharmBaseType.Registered || !CharmEquipment.IsRegistered)
            return; // the test Charm keeps subtype 0
        registrar.Update();
        RefundCharge();
        if (!announced && registrar.IsRegistered)
        {
            announced = true;
            Main.logger_instance?.Msg(
                "Registered "
                    + Name
                    + " (unique "
                    + UniqueId
                    + ", Charm subtype "
                    + registrar.BaseId
                    + ")."
            );
        }
    }

    // ---------------------------------------------------------------- the copied mod's stats, while worn

    /// <summary>Adds the copied Black Blade of Chaos stats while the Charm is worn, or takes them back.</summary>
    internal static void Refresh(BaseStats target)
    {
        bool want = !target.IsNullOrDestroyed() && Worn;
        if (appliedTo == target && appliedWorn == want)
            return;
        if (!appliedTo.IsNullOrDestroyed())
        {
            foreach (var stat in applied)
                appliedTo.RemoveStatModifier(
                    stat.Property,
                    stat.Value,
                    stat.Type,
                    stat.Tags,
                    stat.SpecialTag,
                    stat.ExtraTag
                );
            appliedTo.UpdateStatsNextFrame();
        }
        applied.Clear();
        appliedTo = target;
        appliedWorn = want;
        if (target.IsNullOrDestroyed())
            return;
        if (want)
        {
            foreach (var mod in copiedMods)
            {
                var stat = (
                    mod.property,
                    mod.value,
                    mod.type,
                    mod.tags,
                    mod.specialTag,
                    mod.extraTag
                );
                target.AddStatModifier(
                    stat.property,
                    stat.value,
                    stat.type,
                    stat.tags,
                    stat.specialTag,
                    stat.extraTag
                );
                applied.Add(stat);
            }
        }
        target.UpdateStatsNextFrame();
        RefreshMirage(target.actor);
    }

    // The cooldown penalty changed: let the game recompute Lethal Mirage's charge information.
    private static void RefreshMirage(Actor actor)
    {
        if (actor.IsNullOrDestroyed())
            return;
        try
        {
            var charges = actor.GetComponentInChildren<ChargeManager>();
            if (!charges.IsNullOrDestroyed())
                charges.RefreshAllChargeInfo();
        }
        catch (Exception ex)
        {
            Main.logger_instance?.Warning(
                Name + ": could not refresh Lethal Mirage's cooldown: " + ex.Message
            );
        }
    }

    private static bool IsLethalMirage(Ability ability)
    {
        try
        {
            return !ability.IsNullOrDestroyed()
                && (int)Ability.getAbilityID(ability) == LethalMirageAbilityId;
        }
        catch
        {
            return false;
        }
    }

    // The player's own component: the game's charge manager or ability mutator, found from its owner.
    private static bool IsPlayers(Component component)
    {
        var player = Refs_Manager.player_actor;
        if (component.IsNullOrDestroyed() || player.IsNullOrDestroyed())
            return false;
        var owner = component.GetComponentInParent<Actor>();
        return !owner.IsNullOrDestroyed() && owner.Pointer == player.Pointer;
    }

    /// <summary>The wearer's Lethal Mirage, matched by ability ID (the mutator is not cached: it can appear later).</summary>
    private static bool IsWearersMirage(ChargeManager manager, Ability ability) =>
        Worn && IsLethalMirage(ability) && IsPlayers(manager);

    // ---------------------------------------------------------------- a Frenzy Charge instead of the cooldown

    // Lethal Mirage's cast (its mutator's Mutate) runs once per use; the game's charge spend may come before or after it,
    // so the refund is made on the next tick, when the charge has surely been taken.
    private static ChargeManager refundManager;
    private static Ability refundAbility;
    private static int refundFrame = -1;
    private static float lastSpend = -1f;

    [HarmonyPatch(typeof(LethalMirageMutator), nameof(LethalMirageMutator.Mutate))]
    private static class SpendFrenzyInsteadOfCooldown
    {
        [HarmonyPostfix]
        private static void Postfix(LethalMirageMutator __instance)
        {
            try
            {
                if (!Worn || !IsPlayers(__instance) || Time.time - lastSpend < 0.25f)
                    return;
                var ability = __instance.ability;
                var manager = __instance.chargeManager;
                if (!IsLethalMirage(ability) || manager.IsNullOrDestroyed())
                    return;
                lastSpend = Time.time;
                if (!FrenzyCharges.TrySpend(Refs_Manager.player_actor))
                {
                    if (!loggedNoCharge)
                    {
                        loggedNoCharge = true;
                        Main.logger_instance?.Msg(
                            Name
                                + ": Lethal Mirage used with no Frenzy Charge, so it went on cooldown."
                        );
                    }
                    return;
                }
                refundManager = manager;
                refundAbility = ability;
                refundFrame = Time.frameCount + 1;
            }
            catch (Exception ex)
            {
                Main.logger_instance?.Warning(Name + " Frenzy use: " + ex.Message);
            }
        }
    }

    // Gives back the charge Lethal Mirage just used, so it does not go on cooldown.
    private static void RefundCharge()
    {
        if (refundFrame < 0 || Time.frameCount < refundFrame)
            return;
        var manager = refundManager;
        var ability = refundAbility;
        refundFrame = -1;
        refundManager = null;
        refundAbility = null;
        try
        {
            if (manager.IsNullOrDestroyed() || ability.IsNullOrDestroyed())
                return;
            float before = manager.getChargesFloat(ability);
            float missing = manager.getMaxCharges(ability) - before;
            if (missing > 0f)
                manager.addAbilityCharges(ability, Math.Min(1f, missing));
            if (!loggedCharge)
            {
                loggedCharge = true;
                Main.logger_instance?.Msg(
                    Name
                        + ": Lethal Mirage used a Frenzy Charge instead of its cooldown (charges "
                        + before
                        + " -> "
                        + manager.getChargesFloat(ability)
                        + ")."
                );
            }
        }
        catch (Exception ex)
        {
            Main.logger_instance?.Warning(Name + " charge refund: " + ex.Message);
        }
    }

    // ---------------------------------------------------------------- the longer cooldown

    [HarmonyPatch(
        typeof(AbilityMutator),
        nameof(AbilityMutator.GetCooldown),
        new[] { typeof(Stats), typeof(bool) }
    )]
    private static class LongerCooldown
    {
        [HarmonyPostfix]
        private static void Postfix(AbilityMutator __instance, bool __1, ref float __result)
        {
            if (
                __1
                || !Worn
                || !float.IsFinite(__result)
                || !IsLethalMirage(__instance.ability)
                || !IsPlayers(__instance)
            )
                return;
            __result *= FrenzyValues.MirageCooldownMultiplier;
            if (!loggedCooldown)
            {
                loggedCooldown = true;
                Main.logger_instance?.Msg(
                    Name + ": Lethal Mirage cooldown with the Charm: " + __result + "s."
                );
            }
        }
    }

    // ---------------------------------------------------------------- testing

    internal static void GiveTest()
    {
        var item = Make();
        if (item == null)
            return;
        if (!ItemContainersManager.Instance.inventory.TryAddItem(item, 1, Context.DEFAULT))
            AccessoryStore.Status = "Make room in your inventory for the " + Name + ".";
    }

    internal static void DropTest()
    {
        if (
            Refs_Manager.player_actor.IsNullOrDestroyed()
            || Refs_Manager.ground_item_manager.IsNullOrDestroyed()
        )
            return;
        var item = Make();
        if (item == null)
            return;
        try
        {
            ModItemDrop.Drop(
                Refs_Manager.ground_item_manager,
                Refs_Manager.player_actor,
                item,
                Refs_Manager.player_actor.position()
            );
        }
        catch (Exception ex)
        {
            ErrorLog.Report(ex, "Drop " + Name);
        }
    }

    private static ItemDataUnpacked Make()
    {
        if (!AccessoryStore.HasCharacter || !registrar.IsRegistered)
        {
            Main.logger_instance?.Warning(
                "Could not make the "
                    + Name
                    + ". "
                    + (registrar.IsRegistered ? AccessoryStore.Readiness : "It has not registered.")
            );
            return null;
        }
        var item = new ItemDataUnpacked
        {
            itemType = CharmBaseType.Id,
            subType = (ushort)registrar.BaseId,
            rarity = 7,
            uniqueID = UniqueId,
        };
        item.RollIndividualID();
        item.RefreshIDAndValues();
        if (!IsEmblem(new ItemDataUnpacked(item.GetID())))
        {
            Main.logger_instance?.Warning("The " + Name + " did not survive item serialization.");
            return null;
        }
        return item;
    }
}
