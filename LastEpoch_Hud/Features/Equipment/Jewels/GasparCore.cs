using System;
using System.Collections.Generic;
using System.Linq;
using Il2Cpp;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using LastEpoch_Hud.Scripts.Core.CustomItems;
using LastEpoch_Hud.Scripts.Core.CustomItems.Affixes;
using LastEpoch_Hud.Scripts.Core.Gaspar;
using LastEpoch_Hud.Scripts.Core.Heorot;
using LastEpoch_Hud.Scripts.Mods.Character.Gaspar;
using LastEpoch_Hud.Scripts.Mods.Diagnostics;
using LastEpoch_Hud.Scripts.Mods.Items.CustomItems;
using UnityEngine;
using Random = System.Random;

namespace LastEpoch_Hud.Scripts.Mods.Items.Jewels;

/// <summary>
/// Gaspar’s Core: a Jewel unique that grants Gaspar’s Trinity, Gaspar’s Divergence and Gaspar’s Convergence in any
/// combination. It follows Heorot’s Core: the combination is the item’s one unique roll, set when it drops and never changed
/// afterwards. The patches that name, describe and protect Core items live in <c>HeorotCore</c> and cover every Core.
/// </summary>
internal static class GasparCore
{
    private static readonly Random random = new();
    private static readonly CustomUniqueRegistrar registrar = CreateRegistrar();
    private static readonly HashSet<IntPtr> rolledDeaths = new();
    private static readonly string[] BuffNames = { "Gaspar’s Trinity", "Gaspar’s Divergence", "Gaspar’s Convergence" };
    private const int StatusCount = 5;
    private static Actor buffOwner;
    private static int ownedBuffs; // one bit per GasparBuffKind status
    private static GasparBuffKind element;
    private static float nextElement;
    private static bool announced;
    private static bool droppedThisEncounter;

    internal static bool IsRegistered => registrar.IsRegistered;
    /// <summary>Seconds until Trinity picks its next element (0 while it is not worn).</summary>
    internal static float TrinityRemaining => Math.Max(0f, nextElement - Time.time);

    internal static bool IsCore(ItemData item) => !item.IsNullOrDestroyed()
        && item.itemType == JewelBaseType.Id && item.subType == 0 && item.isUniqueSetOrLegendary()
        && GasparCoreRules.IsCoreUnique(item.uniqueID);

    /// <summary>The buffs this Core gives (1 Trinity, 2 Divergence, 4 Convergence), from its stored roll.</summary>
    internal static int MaskOf(ItemData item)
    {
        if (!IsCore(item) || item.uniqueRolls == null || item.uniqueRolls.Length == 0) return 0;
        return GasparCoreRules.MaskForRoll(item.uniqueRolls[0]);
    }

    private static CustomUniqueRegistrar CreateRegistrar()
    {
        ushort uniqueId = GasparCoreRules.UniqueId;
        CustomItemLocalization.Table.Register(CustomItemKeys.UniqueName(uniqueId), _ => GasparCoreRules.Name);
        CustomItemLocalization.Table.Register(CustomItemKeys.UniqueLore(uniqueId),
            _ => "Three storms turn in one staff, and the last ruin keeps their keeper.");
        return new CustomUniqueRegistrar(new CustomUniqueDefinition
        {
            Spec = new CustomUniqueSpec
            {
                Name = GasparCoreRules.Name, UniqueId = uniqueId, BaseType = JewelBaseType.Id,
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
            if (expanded) lines.Add("<color=#99B0FF>" + Details(i) + "</color>");
        }
        return string.Join("\n", lines);
    }

    // Trinity's three elements are described together; the line they share is listed once.
    private static string Details(int buff)
    {
        if (buff == 1) return GasparBuffs.DescriptionFor(GasparBuffKind.Divergence);
        if (buff == 2) return GasparBuffs.DescriptionFor(GasparBuffKind.Convergence);
        var trinity = new List<string>();
        foreach (var kind in new[] { GasparBuffKind.TrinityFire, GasparBuffKind.TrinityCold, GasparBuffKind.TrinityLightning })
        {
            string description = GasparBuffs.DescriptionFor(kind);
            if (description == null) continue;
            foreach (string line in description.Split('\n'))
                if (!trinity.Contains(line)) trinity.Add(line);
        }
        return string.Join("\n", trinity);
    }

    internal static void EnsureRegistered()
    {
        if (JewelBaseType.Registered && GasparBuffs.Registered) registrar.Update();
        if (!announced && registrar.IsRegistered)
        {
            announced = true;
            Main.logger_instance?.Msg("Registered Voidspired Trinity: one unique whose buff combination is a protected roll on the item; drops from the boss of an Empowered level-100 Gaspar monolith.");
        }
    }

    /// <summary>Gives the player the buffs of the Cores they wear, and takes back those of Cores they no longer wear.</summary>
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
        KeepTrinity(actor, (desired & 1) != 0);
        Keep(actor, GasparBuffKind.Divergence, (desired & 2) != 0);
        Keep(actor, GasparBuffKind.Convergence, (desired & 4) != 0);
    }

    // One element at a time, picked anew every few seconds (the same one can come up again). Its status lasts exactly until
    // the next pick, so the buff icon counts down to the switch.
    private static void KeepTrinity(Actor actor, bool wanted)
    {
        if (!wanted)
        {
            for (int i = 0; i < 3; i++) Keep(actor, (GasparBuffKind)i, false);
            nextElement = 0f;
            return;
        }
        bool pick = Time.time >= nextElement;
        if (pick)
        {
            element = (GasparBuffKind)random.Next(3);
            nextElement = Time.time + GasparValues.TrinityInterval;
            StutterWatch.Mark("Trinity picked " + element);
        }
        for (int i = 0; i < 3; i++)
            if ((GasparBuffKind)i != element) Keep(actor, (GasparBuffKind)i, false);
        float remaining = nextElement - Time.time;
        if (remaining <= 0f || (!pick && GasparBuffs.IsActive(actor, element))) return;
        GasparBuffs.Apply(actor, element, remaining);
        ownedBuffs |= 1 << (int)element;
    }

    private static void Keep(Actor actor, GasparBuffKind kind, bool wanted)
    {
        int bit = 1 << (int)kind;
        if (wanted)
        {
            if (GasparBuffs.IsActive(actor, kind)) return;
            GasparBuffs.Apply(actor, kind, float.MaxValue);
            ownedBuffs |= bit;
        }
        else if ((ownedBuffs & bit) != 0)
        {
            GasparBuffs.Remove(actor, kind);
            ownedBuffs &= ~bit;
        }
    }

    private static void RemoveOwnedBuffs()
    {
        try
        {
            if (!buffOwner.IsNullOrDestroyed())
                for (int i = 0; i < StatusCount; i++)
                    if ((ownedBuffs & (1 << i)) != 0) GasparBuffs.Remove(buffOwner, (GasparBuffKind)i);
        }
        finally
        {
            ownedBuffs = 0;
            buffOwner = null;
            nextElement = 0f;
        }
    }

    internal static void Reset()
    {
        try { RemoveOwnedBuffs(); }
        finally
        {
            rolledDeaths.Clear();
            droppedThisEncounter = false;
            GasparCombat.Reset();
            GasparAura.Reset();
        }
    }

    internal static ItemDataUnpacked Create(int mask, int legendaryPotential)
    {
        if (mask < 1 || mask > HeorotCoreRules.CombinationCount || !registrar.IsRegistered)
            throw new InvalidOperationException("Voidspired Trinity is not registered.");
        if (legendaryPotential < 1 || legendaryPotential > 4) throw new ArgumentOutOfRangeException(nameof(legendaryPotential));
        var item = new ItemDataUnpacked
        {
            itemType = JewelBaseType.Id, subType = 0, uniqueID = GasparCoreRules.UniqueId,
            rarity = 7, legendaryPotential = (byte)legendaryPotential, LvlReq = 80,
            classReq = ItemList.ClassRequirement.Any,
            affixes = new Il2CppSystem.Collections.Generic.List<ItemAffix>(),
        };
        item.RollIndividualID();
        item.randomiseImplicitRolls();
        item.randomiseUniqueRolls();
        // The Core has no mods of its own, so its one unique roll is free to say which buffs it gives.
        byte roll = GasparCoreRules.RollForMask(mask, random.Next(HeorotCoreRules.RollsPerCombination));
        if (item.uniqueRolls != null && item.uniqueRolls.Length > 0) item.uniqueRolls[0] = roll;
        else item.uniqueRolls = new Il2CppStructArray<byte>(new[] { roll });
        item.RefreshIDAndValues();
        var restored = new ItemDataUnpacked(item.GetID());
        if (!IsCore(restored) || restored.uniqueID != item.uniqueID || restored.legendaryPotential != legendaryPotential
            || MaskOf(restored) != mask)
            throw new InvalidOperationException("Voidspired Trinity did not survive native item serialization.");
        return item;
    }

    /// <summary>Test tool: puts a Core with these buffs in the inventory.</summary>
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
            Main.logger_instance?.Msg("Gave Voidspired Trinity (buffs " + mask + ").");
        }
        catch (Exception ex) { ErrorLog.Report(ex, "Give Voidspired Trinity"); }
    }

    internal static string Inspect()
    {
        if (!registrar.IsRegistered) return "Voidspired Trinity registration is pending or failed. Check the mod log.";
        var lines = new List<string>();
        for (int mask = 1; mask <= HeorotCoreRules.CombinationCount; mask++)
        {
            var item = Create(mask, 1);
            if (item.FullName != GasparCoreRules.Name || item.Implicits.Count != 0)
                throw new InvalidOperationException("Core name or implicit verification failed.");
            var tooltip = TooltipItemManager.GetUniqueDescription(item, -1, -1, item.uniqueID,
                TooltipMode.DefaultInfo, TooltipItemManager.SlotType.CRAFTING);
            lines.Add("mask=" + mask + " read back=" + MaskOf(new ItemDataUnpacked(item.GetID())) + " roll=" + item.uniqueRolls[0]
                + " unique=" + item.uniqueID + " name=" + item.FullName + "; tooltip=" + string.Join(" | ", tooltip.ToArray()));
        }
        return string.Join("\n", lines);
    }

    /// <summary>The weights (single, pair, triple) of this Core’s drops, as the chance of each per kill.</summary>
    private static double[] VariantChances()
    {
        var weights = GasparCoreRules.VariantWeights;
        double total = weights.Sum();
        return weights.Select(weight => total > 0 ? weight / total * GasparCoreRules.DropChance * 100 : 0).ToArray();
    }

    /// <summary>
    /// Called for every enemy death. When the boss of an Empowered level-100 Gaspar monolith falls, rolls the Core and returns
    /// what to drop (or null). The boss's name is logged, so the first real kill confirms which actor this is.
    /// </summary>
    internal static DropPlan EvaluateDeath(Actor enemy, bool offline, bool timelineBossEncounter, bool gasparTimeline, int level,
        Action<string> log)
    {
        if (droppedThisEncounter || !registrar.IsRegistered || !gasparTimeline) return null;
        if (!enemy.isBoss() || enemy.IsMinionOfPlayer() || !timelineBossEncounter) return null;
        if (!rolledDeaths.Add(enemy.Pointer)) return null;
        log("Voidspired Trinity: " + enemy.gameObject.name + " died; offline=" + offline + ", level=" + level);
        if (!GasparCoreRules.CanDrop(offline, true, false, true, true, level)) return null;
        var weights = VariantChances();
        double baseChance = HeorotCoreRules.CombinedChance(weights);
        if (baseChance <= 0)
        {
            log("Voidspired Trinity: no drop, the combined chance is 0 (rates " + string.Join("/", weights) + ").");
            return null;
        }
        double chance = HeorotCore.ScaledChance(baseChance);
        bool dropped = random.NextDouble() < chance;
        log("Voidspired Trinity: drop chance " + chance + " (scaled from " + baseChance + ", rates " + string.Join("/", weights)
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

    /// <summary>Creates the Core planned by <see cref="EvaluateDeath" />. Call <see cref="Claim" /> just before dropping it.</summary>
    internal static ItemDataUnpacked Build(DropPlan plan, Action<string> log)
    {
        int count = HeorotCoreRules.WeightedTier(random.NextDouble(), plan.VariantWeights);
        int mask = HeorotCoreRules.MaskForVariant(count, random.Next(3));
        log("Voidspired Trinity: creating a " + count + "-buff Core (buffs " + mask + ").");
        var item = Create(mask, 1);
        int lp = item.RollLegendaryPotential(UniqueList.getUnique(GasparCoreRules.UniqueId),
            1, plan.Level, plan.Corruption, 1, out _, 1);
        item.legendaryPotential = (byte)Math.Clamp(lp, 1, 4);
        item.RefreshIDAndValues();
        return item;
    }

    internal static bool AlreadyDropped => droppedThisEncounter;

    /// <summary>Claims the encounter before entering the native drop path, including re-entrant callbacks.</summary>
    internal static void Claim() => droppedThisEncounter = true;
}
