using System;
using System.Collections.Generic;
using System.Linq;
using Il2Cpp;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using LastEpoch_Hud.Scripts.Core.CustomItems;
using LastEpoch_Hud.Scripts.Core.CustomItems.Affixes;
using LastEpoch_Hud.Scripts.Core.Heorot;
using LastEpoch_Hud.Scripts.Core.Lagon;
using LastEpoch_Hud.Scripts.Mods.Character.Lagon;
using LastEpoch_Hud.Scripts.Mods.Items.CustomItems;
using Random = System.Random;

namespace LastEpoch_Hud.Scripts.Mods.Items.Jewels;

/// <summary>
/// Lagon’s Core: a Jewel unique that grants Lagon’s Tempest, Lagon’s Conduit and Lagon’s Grounding in any combination.
/// It follows Heorot’s Core: the combination is the item’s one unique roll, set when it drops and never changed afterwards.
/// The patches that name, describe and protect Core items live in <c>HeorotCore</c> and cover every Core.
/// </summary>
internal static class LagonCore
{
    private static readonly Random random = new();
    private static readonly CustomUniqueRegistrar registrar = CreateRegistrar();
    private static readonly HashSet<IntPtr> rolledDeaths = new();
    private static Actor buffOwner;
    private static int ownedBuffs;
    private static bool announced;
    private static bool droppedThisEncounter;

    private static readonly string[] BuffNames = { "Lagon’s Tempest", "Lagon’s Conduit", "Lagon’s Grounding" };

    internal static bool IsRegistered => registrar.IsRegistered;

    internal static bool IsCore(ItemData item) => !item.IsNullOrDestroyed()
        && item.itemType == JewelBaseType.Id && item.subType == 0 && item.isUniqueSetOrLegendary()
        && LagonCoreRules.IsCoreUnique(item.uniqueID);

    /// <summary>The buffs this Core gives (1 Tempest, 2 Conduit, 4 Grounding), from its stored roll.</summary>
    internal static int MaskOf(ItemData item)
    {
        if (!IsCore(item) || item.uniqueRolls == null || item.uniqueRolls.Length == 0) return 0;
        return LagonCoreRules.MaskForRoll(item.uniqueRolls[0]);
    }

    private static CustomUniqueRegistrar CreateRegistrar()
    {
        ushort uniqueId = LagonCoreRules.UniqueId;
        CustomItemLocalization.Table.Register(CustomItemKeys.UniqueName(uniqueId), _ => LagonCoreRules.Name);
        CustomItemLocalization.Table.Register(CustomItemKeys.UniqueLore(uniqueId),
            _ => "The storm sleeps in the temple, and dreams of lightning.");
        return new CustomUniqueRegistrar(new CustomUniqueDefinition
        {
            Spec = new CustomUniqueSpec
            {
                Name = LagonCoreRules.Name, UniqueId = uniqueId, BaseType = JewelBaseType.Id,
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
            if (expanded) lines.Add("<color=#99B0FF>" + LagonBuffs.DescriptionFor((LagonBuffKind)i) + "</color>");
        }
        return string.Join("\n", lines);
    }

    internal static void EnsureRegistered()
    {
        if (JewelBaseType.Registered && LagonBuffs.Registered) registrar.Update();
        if (!announced && registrar.IsRegistered)
        {
            announced = true;
            Main.logger_instance?.Msg("Registered Coralized Stormpearl: one unique whose buff combination is a protected roll on the item; drops when Lagon falls in an Empowered level-100 monolith.");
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
        for (int i = 0; i < BuffNames.Length; i++)
        {
            int bit = 1 << i;
            var kind = (LagonBuffKind)i;
            if ((desired & bit) != 0)
            {
                if (LagonBuffs.IsActive(actor, kind)) continue;
                LagonBuffs.Apply(actor, kind, float.MaxValue);
                ownedBuffs |= bit;
            }
            else if ((ownedBuffs & bit) != 0)
            {
                LagonBuffs.Remove(actor, kind);
                ownedBuffs &= ~bit;
            }
        }
    }

    private static void RemoveOwnedBuffs()
    {
        try
        {
            if (!buffOwner.IsNullOrDestroyed())
                for (int i = 0; i < BuffNames.Length; i++)
                    if ((ownedBuffs & (1 << i)) != 0) LagonBuffs.Remove(buffOwner, (LagonBuffKind)i);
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
            LagonCombat.Reset();
        }
    }

    internal static ItemDataUnpacked Create(int mask, int legendaryPotential)
    {
        if (mask < 1 || mask > HeorotCoreRules.CombinationCount || !registrar.IsRegistered)
            throw new InvalidOperationException("Coralized Stormpearl is not registered.");
        if (legendaryPotential < 1 || legendaryPotential > 4) throw new ArgumentOutOfRangeException(nameof(legendaryPotential));
        var item = new ItemDataUnpacked
        {
            itemType = JewelBaseType.Id, subType = 0, uniqueID = LagonCoreRules.UniqueId,
            rarity = 7, legendaryPotential = (byte)legendaryPotential, LvlReq = 80,
            classReq = ItemList.ClassRequirement.Any,
            affixes = new Il2CppSystem.Collections.Generic.List<ItemAffix>(),
        };
        item.RollIndividualID();
        item.randomiseImplicitRolls();
        item.randomiseUniqueRolls();
        // The Core has no mods of its own, so its one unique roll is free to say which buffs it gives.
        byte roll = LagonCoreRules.RollForMask(mask, random.Next(HeorotCoreRules.RollsPerCombination));
        if (item.uniqueRolls != null && item.uniqueRolls.Length > 0) item.uniqueRolls[0] = roll;
        else item.uniqueRolls = new Il2CppStructArray<byte>(new[] { roll });
        item.RefreshIDAndValues();
        var restored = new ItemDataUnpacked(item.GetID());
        if (!IsCore(restored) || restored.uniqueID != item.uniqueID || restored.legendaryPotential != legendaryPotential
            || MaskOf(restored) != mask)
            throw new InvalidOperationException("Coralized Stormpearl did not survive native item serialization.");
        return item;
    }

    internal static string Inspect()
    {
        if (!registrar.IsRegistered) return "Coralized Stormpearl registration is pending or failed. Check the mod log.";
        var lines = new List<string>();
        for (int mask = 1; mask <= HeorotCoreRules.CombinationCount; mask++)
        {
            var item = Create(mask, 1);
            if (item.FullName != LagonCoreRules.Name || item.Implicits.Count != 0)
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
        var weights = LagonCoreRules.VariantWeights;
        double total = weights.Sum();
        return weights.Select(weight => total > 0 ? weight / total * LagonCoreRules.DropChance * 100 : 0).ToArray();
    }

    /// <summary>
    /// Called for every enemy death. When Lagon falls in an Empowered level-100 monolith fight, rolls the Core and returns
    /// what to drop (or null).
    /// </summary>
    internal static DropPlan EvaluateDeath(Actor enemy, bool offline, bool timelineBossEncounter, bool lagonTimeline, int level,
        Action<string> log)
    {
        if (droppedThisEncounter || !registrar.IsRegistered || !lagonTimeline) return null;
        if (!enemy.isBoss() || enemy.IsMinionOfPlayer() || !timelineBossEncounter) return null;
        if (!rolledDeaths.Add(enemy.Pointer)) return null;
        string name = enemy.gameObject.name;
        log("Coralized Stormpearl: " + name + " died; offline=" + offline + ", level=" + level);
        if (!LagonCoreRules.CanDrop(offline, true, false, true, true, level, name)) return null;
        var weights = VariantChances();
        double baseChance = HeorotCoreRules.CombinedChance(weights);
        if (baseChance <= 0)
        {
            log("Coralized Stormpearl: no drop, the combined chance is 0 (rates " + string.Join("/", weights) + ").");
            return null;
        }
        double chance = HeorotCore.ScaledChance(baseChance);
        bool dropped = random.NextDouble() < chance;
        log("Coralized Stormpearl: drop chance " + chance + " (scaled from " + baseChance + ", rates " + string.Join("/", weights)
            + ") -> " + (dropped ? "drops" : "no drop"));
        return dropped ? new DropPlan { Position = enemy.position(), Corruption = HeorotCore.CurrentCorruption(), Level = level, VariantWeights = weights } : null;
    }

    internal sealed class DropPlan
    {
        internal UnityEngine.Vector3 Position;
        internal int Corruption;
        internal int Level;
        internal double[] VariantWeights;
    }

    /// <summary>Creates the Core planned by <see cref="EvaluateDeath" />. Call <see cref="Claim" /> just before dropping it.</summary>
    internal static ItemDataUnpacked Build(DropPlan plan, Action<string> log)
    {
        int count = HeorotCoreRules.WeightedTier(random.NextDouble(), plan.VariantWeights);
        int mask = HeorotCoreRules.MaskForVariant(count, random.Next(3));
        log("Coralized Stormpearl: creating a " + count + "-buff Core (buffs " + mask + ").");
        var item = Create(mask, 1);
        int lp = item.RollLegendaryPotential(UniqueList.getUnique(LagonCoreRules.UniqueId),
            1, plan.Level, plan.Corruption, 1, out _, 1);
        item.legendaryPotential = (byte)Math.Clamp(lp, 1, 4);
        item.RefreshIDAndValues();
        return item;
    }

    internal static bool AlreadyDropped => droppedThisEncounter;

    /// <summary>Claims the encounter before entering the native drop path, including re-entrant callbacks.</summary>
    internal static void Claim() => droppedThisEncounter = true;
}
