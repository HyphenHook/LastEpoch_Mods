using System;
using System.Collections.Generic;
using System.Linq;
using Il2Cpp;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using LastEpoch_Hud.Scripts.Core.CustomItems;
using LastEpoch_Hud.Scripts.Core.CustomItems.Affixes;
using LastEpoch_Hud.Scripts.Core.Uhkeiros;
using LastEpoch_Hud.Scripts.Core.Heorot;
using LastEpoch_Hud.Scripts.Mods.Character.Uhkeiros;
using LastEpoch_Hud.Scripts.Mods.Diagnostics;
using LastEpoch_Hud.Scripts.Mods.Items.CustomItems;
using UnityEngine;
using Random = System.Random;

namespace LastEpoch_Hud.Scripts.Mods.Items.Jewels;

/// <summary>
/// Fossilized Marrow of Uhkeiros: a Jewel unique that grants Uhkeiros’s Blight, Harvest and Undeath in any combination.
/// It follows Heorot’s Core: the combination is the item’s one unique roll, set when it drops
/// and never changed afterwards. The patches that name, describe and protect these items live in <c>HeorotCore</c>.
/// </summary>
internal static class UhkeirosMarrow
{
    private static readonly Random random = new();
    private static readonly CustomUniqueRegistrar registrar = CreateRegistrar();
    private static readonly HashSet<IntPtr> rolledDeaths = new();
    private static readonly string[] BuffNames = { "Uhkeiros’s Blight", "Uhkeiros’s Harvest", "Uhkeiros’s Undeath" };
    private const int StatusCount = 3;
    private static Actor buffOwner;
    private static int ownedBuffs; // one bit per UhkeirosBuffKind status
    private static bool announced;
    private static bool droppedThisEncounter;

    internal static bool IsRegistered => registrar.IsRegistered;
    internal static bool IsMarrow(ItemData item) => !item.IsNullOrDestroyed()
        && item.itemType == JewelBaseType.Id && item.subType == 0 && item.isUniqueSetOrLegendary()
        && UhkeirosMarrowRules.IsMarrowUnique(item.uniqueID);

    /// <summary>The buffs this Marrow gives (1 Blight, 2 Harvest, 4 Undeath), from its stored roll.</summary>
    internal static int MaskOf(ItemData item)
    {
        if (!IsMarrow(item) || item.uniqueRolls == null || item.uniqueRolls.Length == 0) return 0;
        return UhkeirosMarrowRules.MaskForRoll(item.uniqueRolls[0]);
    }

    private static CustomUniqueRegistrar CreateRegistrar()
    {
        ushort uniqueId = UhkeirosMarrowRules.UniqueId;
        CustomItemLocalization.Table.Register(CustomItemKeys.UniqueName(uniqueId), _ => UhkeirosMarrowRules.Name);
        CustomItemLocalization.Table.Register(CustomItemKeys.UniqueLore(uniqueId),
            _ => "The dragon is stone. What runs inside its bones never stopped.");
        return new CustomUniqueRegistrar(new CustomUniqueDefinition
        {
            Spec = new CustomUniqueSpec
            {
                Name = UhkeirosMarrowRules.Name, UniqueId = uniqueId, BaseType = JewelBaseType.Id,
                BaseId = 0, AddsBase = false, LevelRequirement = 80, OverrideLevelRequirement = true,
                EffectiveLevelForLegendaryPotential = 80,
            },
            Flags = () => new CustomUniqueFlags(false, false, true),
            Mods = Array.Empty<CustomUniqueMod>(),
            TooltipEntries = () => new byte[] { CustomUniqueAffixes.DescriptionEntry },
            Description = _ => "Grants " + string.Join(", ", BuffNames),
        });
    }

    internal static string Description(int mask, bool expanded)
    {
        var lines = new List<string>();
        for (int i = 0; i < BuffNames.Length; i++)
        {
            if ((mask & (1 << i)) == 0) continue;
            lines.Add("Grants " + BuffNames[i]);
            if (expanded) lines.Add("<color=#99B0FF>" + UhkeirosBuffs.DescriptionFor((UhkeirosBuffKind)i) + "</color>");
        }
        return string.Join("\n", lines);
    }

    /// <summary>One bit for each buff the equipped Marrows give. Unlike the buffs, it is not dropped between areas.</summary>
    internal static int EquippedMask { get; private set; }

    internal static void EnsureRegistered()
    {
        if (JewelBaseType.Registered && UhkeirosBuffs.Registered) registrar.Update();
        if (!announced && registrar.IsRegistered)
        {
            announced = true;
            Main.logger_instance?.Msg("Registered Fossilized Marrow of Uhkeiros: one unique whose buff combination is a protected roll on the item; drops from the boss of an Empowered level-100 Reign of Dragons monolith.");
        }
    }

    /// <summary>Gives the player the buffs of the Marrows they wear, and takes back those of Marrows they no longer wear.</summary>
    internal static void Tick()
    {
        var player = Refs_Manager.player_data;
        var actor = Refs_Manager.player_actor;
        if (player.IsNullOrDestroyed() || !player.IsOffline || !Scenes.IsGameScene()
            || actor.IsNullOrDestroyed() || actor.health.IsNullOrDestroyed() || actor.health.currentHealth <= 0)
        {
            RemoveOwnedBuffs();
            return;
        }
        if (buffOwner != actor)
        {
            RemoveOwnedBuffs();
            buffOwner = actor;
        }
        int desired = 0;
        for (int slot = 0; slot < JewelEquipment.SlotCount; slot++) desired |= MaskOf(JewelEquipment.EquippedAt(slot));
        EquippedMask = desired;
        for (int i = 0; i < StatusCount; i++) Keep(actor, (UhkeirosBuffKind)i, (desired & (1 << i)) != 0);
    }

    private static void Keep(Actor actor, UhkeirosBuffKind kind, bool wanted)
    {
        int bit = 1 << (int)kind;
        if (wanted)
        {
            if (UhkeirosBuffs.IsActive(actor, kind)) return;
            UhkeirosBuffs.Apply(actor, kind, float.MaxValue);
            ownedBuffs |= bit;
        }
        else if ((ownedBuffs & bit) != 0)
        {
            UhkeirosBuffs.Remove(actor, kind);
            ownedBuffs &= ~bit;
        }
    }

    private static void RemoveOwnedBuffs()
    {
        try
        {
            if (!buffOwner.IsNullOrDestroyed())
                for (int i = 0; i < StatusCount; i++)
                    if ((ownedBuffs & (1 << i)) != 0) UhkeirosBuffs.Remove(buffOwner, (UhkeirosBuffKind)i);
        }
        finally
        {
            ownedBuffs = 0;
            buffOwner = null;
        }
    }

    internal static void Reset()
    {
        try { RemoveOwnedBuffs(); }
        finally
        {
            rolledDeaths.Clear();
            droppedThisEncounter = false;
        }
    }

    internal static ItemDataUnpacked Create(int mask, int legendaryPotential)
    {
        if (mask < 1 || mask > HeorotCoreRules.CombinationCount || !registrar.IsRegistered)
            throw new InvalidOperationException("Fossilized Marrow of Uhkeiros is not registered.");
        if (legendaryPotential < 1 || legendaryPotential > 4) throw new ArgumentOutOfRangeException(nameof(legendaryPotential));
        var item = new ItemDataUnpacked
        {
            itemType = JewelBaseType.Id, subType = 0, uniqueID = UhkeirosMarrowRules.UniqueId,
            rarity = 7, legendaryPotential = (byte)legendaryPotential, LvlReq = 80,
            classReq = ItemList.ClassRequirement.Any,
            affixes = new Il2CppSystem.Collections.Generic.List<ItemAffix>(),
        };
        item.RollIndividualID();
        item.randomiseImplicitRolls();
        item.randomiseUniqueRolls();
        // The Marrow has no mods of its own, so its one unique roll is free to say which buffs it gives.
        byte roll = UhkeirosMarrowRules.RollForMask(mask, random.Next(HeorotCoreRules.RollsPerCombination));
        if (item.uniqueRolls != null && item.uniqueRolls.Length > 0) item.uniqueRolls[0] = roll;
        else item.uniqueRolls = new Il2CppStructArray<byte>(new[] { roll });
        item.RefreshIDAndValues();
        var restored = new ItemDataUnpacked(item.GetID());
        if (!IsMarrow(restored) || restored.uniqueID != item.uniqueID || restored.legendaryPotential != legendaryPotential
            || MaskOf(restored) != mask)
            throw new InvalidOperationException("Fossilized Marrow of Uhkeiros did not survive native item serialization.");
        return item;
    }

    /// <summary>Test tool: puts a Marrow with these buffs in the inventory.</summary>
    internal static void GiveTest(int mask)
    {
        try
        {
            var player = PlayerFinder.getPlayerData();
            var manager = ItemContainersManager.Instance;
            if (player.IsNullOrDestroyed() || !player.IsOffline || manager.IsNullOrDestroyed() || manager.inventory.IsNullOrDestroyed())
                throw new InvalidOperationException("Load an offline character first.");
            EnsureRegistered();
            if (!manager.inventory.TryAddItem(Create(mask, 2), 1, Context.DEFAULT))
                throw new InvalidOperationException("Make an inventory cell available.");
            Main.logger_instance?.Msg("Gave Fossilized Marrow of Uhkeiros (buffs " + mask + ").");
        }
        catch (Exception ex) { ErrorLog.Report(ex, "Give Fossilized Marrow of Uhkeiros"); }
    }

    internal static string Inspect()
    {
        if (!registrar.IsRegistered) return "Fossilized Marrow of Uhkeiros registration is pending or failed. Check the mod log.";
        var lines = new List<string>();
        for (int mask = 1; mask <= HeorotCoreRules.CombinationCount; mask++)
        {
            var item = Create(mask, 1);
            if (item.FullName != UhkeirosMarrowRules.Name || item.Implicits.Count != 0)
                throw new InvalidOperationException("Marrow name or implicit verification failed.");
            var tooltip = TooltipItemManager.GetUniqueDescription(item, -1, -1, item.uniqueID,
                TooltipMode.DefaultInfo, TooltipItemManager.SlotType.CRAFTING);
            lines.Add("mask=" + mask + " read back=" + MaskOf(new ItemDataUnpacked(item.GetID())) + " roll=" + item.uniqueRolls[0]
                + " unique=" + item.uniqueID + " name=" + item.FullName + "; tooltip=" + string.Join(" | ", tooltip.ToArray()));
        }
        return string.Join("\n", lines);
    }

    /// <summary>The weights (single, pair, triple) of this Marrow’s drops, as the chance of each per kill.</summary>
    private static double[] VariantChances()
    {
        var weights = UhkeirosMarrowRules.VariantWeights;
        double total = weights.Sum();
        return weights.Select(weight => total > 0 ? weight / total * UhkeirosMarrowRules.DropChance * 100 : 0).ToArray();
    }

    /// <summary>
    /// Called for every enemy death. When the boss of an Empowered level-100 Reign of Dragons monolith falls, rolls the Marrow and returns
    /// what to drop (or null). The boss's name is logged, so the first real kill confirms which actor this is.
    /// </summary>
    internal static DropPlan EvaluateDeath(Actor enemy, bool offline, bool timelineBossEncounter, bool dragonTimeline, int level,
        Action<string> log)
    {
        if (droppedThisEncounter || !registrar.IsRegistered || !dragonTimeline) return null;
        if (!enemy.isBoss() || enemy.IsMinionOfPlayer() || !timelineBossEncounter) return null;
        if (!rolledDeaths.Add(enemy.Pointer)) return null;
        log("Fossilized Marrow of Uhkeiros: " + enemy.gameObject.name + " died; offline=" + offline + ", level=" + level);
        if (!UhkeirosMarrowRules.CanDrop(offline, true, false, true, true, level)) return null;
        var weights = VariantChances();
        double baseChance = HeorotCoreRules.CombinedChance(weights);
        if (baseChance <= 0)
        {
            log("Fossilized Marrow of Uhkeiros: no drop, the combined chance is 0 (rates " + string.Join("/", weights) + ").");
            return null;
        }
        double chance = HeorotCore.ScaledChance(baseChance);
        bool dropped = random.NextDouble() < chance;
        log("Fossilized Marrow of Uhkeiros: drop chance " + chance + " (scaled from " + baseChance + ", rates " + string.Join("/", weights)
            + ") -> " + (dropped ? "drops" : "no drop"));
        return dropped ? new DropPlan { Position = enemy.position(), Corruption = HeorotCore.CurrentCorruption(), Level = level, VariantWeights = weights } : null;
    }

    internal sealed class DropPlan
    {
        internal Vector3 Position;
        internal int Corruption;
        internal int Level;
        internal double[] VariantWeights;
    }

    /// <summary>Creates the Marrow planned by <see cref="EvaluateDeath" />. Call <see cref="Claim" /> just before dropping it.</summary>
    internal static ItemDataUnpacked Build(DropPlan plan, Action<string> log)
    {
        int count = HeorotCoreRules.WeightedTier(random.NextDouble(), plan.VariantWeights);
        int mask = HeorotCoreRules.MaskForVariant(count, random.Next(3));
        log("Fossilized Marrow of Uhkeiros: creating a " + count + "-buff Marrow (buffs " + mask + ").");
        var item = Create(mask, 1);
        int lp = item.RollLegendaryPotential(UniqueList.getUnique(UhkeirosMarrowRules.UniqueId),
            1, plan.Level, plan.Corruption, 1, out _, 1);
        item.legendaryPotential = (byte)Math.Clamp(lp, 1, 4);
        item.RefreshIDAndValues();
        return item;
    }

    internal static bool AlreadyDropped => droppedThisEncounter;

    /// <summary>Claims the encounter before entering the native drop path, including re-entrant callbacks.</summary>
    internal static void Claim() => droppedThisEncounter = true;
}
