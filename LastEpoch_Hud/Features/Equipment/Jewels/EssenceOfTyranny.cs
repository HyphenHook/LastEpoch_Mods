using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Il2Cpp;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using LastEpoch_Hud.Scripts.Core.CustomItems;
using LastEpoch_Hud.Scripts.Core.CustomItems.Affixes;
using LastEpoch_Hud.Scripts.Core.Frenzy;
using LastEpoch_Hud.Scripts.Core.Heorot;
using LastEpoch_Hud.Scripts.Mods.Character.Frenzy;
using LastEpoch_Hud.Scripts.Mods.Character.Heorot;
using LastEpoch_Hud.Scripts.Mods.Items.AutoLoot;
using LastEpoch_Hud.Scripts.Mods.Items.CustomItems;
using UnityEngine;
using Random = System.Random;

namespace LastEpoch_Hud.Scripts.Mods.Items.Jewels;

/// <summary>
/// Essence of Tyranny: a unique Jewel from the Harbinger of an Empowered Heorot monolith, with three of the
/// <see cref="TyrannyLine" /> lines stored as protected unique rolls. Most lines need one of Heorot's buffs, which come
/// from Heorot's Core. Naming, tooltips and roll protection are shared with the Cores (<see cref="HeorotCore.IsAnyCore" />).
/// </summary>
internal static class EssenceOfTyranny
{
    private static readonly Random random = new();
    private static readonly CustomUniqueRegistrar registrar = CreateRegistrar();
    private static readonly HashSet<IntPtr> rolledDeaths = new();
    private static bool announced,
        dataLoaded;

    // A snapshot of the worn Essences, refreshed a few times a second.
    private static readonly Dictionary<TyrannyLine, float> worn = new();
    private static float nextSnapshot;

    // The stat modifiers this Jewel added to a character.
    private static BaseStats appliedTo;
    private static readonly Dictionary<(SP, BaseStats.ModType, AT, byte), float> applied = new();
    private static float appliedBuffEffect;
    private static float reapplyHeorotAt = -1f;
    private static bool loggedWard;

    internal static bool IsRegistered => registrar.IsRegistered;

    internal static bool IsEssence(ItemData item) =>
        !item.IsNullOrDestroyed()
        && item.itemType == JewelBaseType.Id
        && item.subType == 0
        && item.isUniqueSetOrLegendary()
        && EssenceOfTyrannyRules.IsEssenceUnique(item.uniqueID);

    /// <summary>The item's lines with their values, including an Attunement multiplier on its ranged lines.</summary>
    internal static IReadOnlyList<TyrannyRoll> LinesOf(ItemData item)
    {
        if (!IsEssence(item) || item.uniqueRolls == null)
            return Array.Empty<TyrannyRoll>();
        var lines = EssenceOfTyrannyRules.Decode(item.uniqueRolls.ToArray());
        if (lines.Count == 0 || !item.corrupted)
            return lines; // Attunement always corrupts, so an uncorrupted Essence has no multiplier
        float factor = (float)Crafting.Items_AttunementStats.EssenceFactor(item);
        return EssenceOfTyrannyRules.Attuned(lines, factor);
    }

    /// <summary>The item's lines; with the Alt tooltip, a blue context line under each, as the game does.</summary>
    internal static string Description(ItemData item, bool expanded = false)
    {
        var lines = new List<string>();
        foreach (var roll in LinesOf(item))
        {
            lines.Add(EssenceOfTyrannyRules.Text(roll));
            if (expanded)
                lines.Add(
                    "<color=#99B0FF>"
                        + EssenceOfTyrannyRules.Explanation(roll, FrenzyValues.MaxCharges)
                        + "</color>"
                );
        }
        return string.Join("\n", lines);
    }

    /// <summary>The stored bytes the Orb of Echoes may reroll on this Essence (the values of its ranged lines).</summary>
    internal static IReadOnlyList<int> RerollableBytes(ItemData item) =>
        !IsEssence(item) || item.uniqueRolls == null
            ? Array.Empty<int>()
            : EssenceOfTyrannyRules.RerollableBytes(item.uniqueRolls.ToArray());

    /// <summary>What an Echo option would give: the ranged lines of these stored rolls.</summary>
    internal static string EchoSummary(byte[] unique) =>
        string.Join(
            "\n\n",
            EssenceOfTyrannyRules
                .Decode(unique)
                .Where(roll => EssenceOfTyrannyRules.IsRanged(roll.Line))
                .Select(EssenceOfTyrannyRules.Text)
        );

    private static CustomUniqueRegistrar CreateRegistrar()
    {
        ushort uniqueId = EssenceOfTyrannyRules.UniqueId;
        CustomItemLocalization.Table.Register(
            CustomItemKeys.UniqueName(uniqueId),
            _ => EssenceOfTyrannyRules.Name
        );
        CustomItemLocalization.Table.Register(
            CustomItemKeys.UniqueLore(uniqueId),
            _ =>
                "The Harbinger wore Heorot's winter as a crown. Even shattered, it remembers how to rule."
        );
        return new CustomUniqueRegistrar(
            new CustomUniqueDefinition
            {
                Spec = new CustomUniqueSpec
                {
                    Name = EssenceOfTyrannyRules.Name,
                    UniqueId = uniqueId,
                    BaseType = JewelBaseType.Id,
                    BaseId = 0,
                    AddsBase = false,
                    LevelRequirement = 80,
                    OverrideLevelRequirement = true,
                    EffectiveLevelForLegendaryPotential = 80,
                },
                Flags = () => new CustomUniqueFlags(false, false, true),
                Mods = Array.Empty<CustomUniqueMod>(),
                TooltipEntries = () => new byte[] { CustomUniqueAffixes.DescriptionEntry },
                // Each item's own three lines replace this (HeorotCore's tooltip patch).
                Description = _ => "Three lines of Heorot's tyranny",
            }
        );
    }

    private static void LoadData()
    {
        if (dataLoaded)
            return;
        dataLoaded = true;
        var errors = new List<string>();
        EssenceOfTyrannyRules.Set(
            HeorotTable.ParseValues(EmbeddedData.Read("TyrannyValues.csv"), errors)
        );
        foreach (string error in errors)
            Main.logger_instance?.Warning("Essence of Tyranny data: " + error);
    }

    internal static void EnsureRegistered()
    {
        LoadData();
        if (JewelBaseType.Registered && HeorotBuffs.Registered)
            registrar.Update();
        if (!announced && registrar.IsRegistered)
        {
            announced = true;
            Main.logger_instance?.Msg(
                "Registered Essence of Tyranny: three protected lines on the item; drops from the Harbinger of an Empowered Heorot monolith."
            );
        }
    }

    // ---------------------------------------------------------------- what the worn Essences give

    private static Actor Player => Refs_Manager.player_actor;

    private static float Worn(TyrannyLine line) =>
        worn.TryGetValue(line, out float value) ? value : 0f;

    private static bool Has(Actor actor, HeorotBuffKind kind) => HeorotBuffs.IsActive(actor, kind);

    private static int ActiveHeorotEffects(Actor actor) =>
        (Has(actor, HeorotBuffKind.Power) ? 1 : 0)
        + (Has(actor, HeorotBuffKind.Energy) ? 1 : 0)
        + (Has(actor, HeorotBuffKind.Defence) ? 1 : 0);

    /// <summary>Extra maximum Frenzy Charges: one per active Heorot buff for each worn line.</summary>
    internal static int ExtraMaxFrenzy(Actor actor)
    {
        float per = Worn(TyrannyLine.MaxFrenzyPerHeorotEffect);
        if (per <= 0 || actor.IsNullOrDestroyed() || actor != Player)
            return 0;
        return (int)Math.Round(per) * ActiveHeorotEffects(actor);
    }

    /// <summary>Share of Physical Damage converted to Cold for this actor's hits (only the player, only with Heorot's Power).</summary>
    internal static float ConversionFor(Actor actor)
    {
        float share = Worn(TyrannyLine.PhysicalToCold);
        if (
            share <= 0f
            || actor.IsNullOrDestroyed()
            || actor != Player
            || !Has(actor, HeorotBuffKind.Power)
        )
            return 0f;
        return Math.Min(1f, share); // other sources could add to it; never above 100%
    }

    internal static void Tick()
    {
        var actor = Player;
        var player = Refs_Manager.player_data;
        if (
            player.IsNullOrDestroyed()
            || !player.IsOffline
            || !Scenes.IsGameScene()
            || actor.IsNullOrDestroyed()
            || actor.stats.IsNullOrDestroyed()
            || actor.health.IsNullOrDestroyed()
            || actor.health.currentHealth <= 0
        )
        {
            Clear();
            return;
        }
        if (Time.unscaledTime < nextSnapshot)
            return;
        nextSnapshot = Time.unscaledTime + 0.1f;
        try
        {
            worn.Clear();
            for (int slot = 0; slot < JewelEquipment.SlotCount; slot++)
                foreach (var roll in LinesOf(JewelEquipment.EquippedAt(slot)))
                    worn[roll.Line] = Worn(roll.Line) + roll.Value; // two Essences add up
            Apply(actor.stats, Desired(actor));
            // Heorot's buffs take their effect when applied: re-apply them once the new effect is in the stats.
            if (reapplyHeorotAt >= 0 && Time.unscaledTime >= reapplyHeorotAt)
            {
                reapplyHeorotAt = -1f;
                for (int i = 0; i < 3; i++)
                    if (Has(actor, (HeorotBuffKind)i))
                        HeorotBuffs.Remove(actor, (HeorotBuffKind)i); // HeorotCore puts them back
            }
        }
        catch (Exception ex)
        {
            ErrorLog.Report(ex, "Essence of Tyranny");
        }
    }

    private static Dictionary<(SP, BaseStats.ModType, AT, byte), float> Desired(Actor actor)
    {
        var want = new Dictionary<(SP, BaseStats.ModType, AT, byte), float>();
        void Add(SP property, BaseStats.ModType type, AT tags, byte special, float value)
        {
            if (value == 0f || !float.IsFinite(value))
                return;
            var key = (property, type, tags, special);
            want[key] = (want.TryGetValue(key, out float old) ? old : 0f) + value;
        }
        bool power = Has(actor, HeorotBuffKind.Power),
            energy = Has(actor, HeorotBuffKind.Energy),
            defence = Has(actor, HeorotBuffKind.Defence);
        int frenzy = FrenzyCharges.Count(actor);

        float effect = Worn(TyrannyLine.HeorotBuffEffect);
        for (int i = 0; i < 3; i++)
            Add(
                SP.EffectOfAilmentOnYou,
                BaseStats.ModType.INCREASED,
                AT.None,
                (byte)HeorotBuffs.Id((HeorotBuffKind)i),
                effect
            );
        if (effect != appliedBuffEffect)
        {
            appliedBuffEffect = effect;
            reapplyHeorotAt = Time.unscaledTime + 0.2f;
        }
        if (power)
        {
            Add(
                SP.Damage,
                BaseStats.ModType.INCREASED,
                AT.Cold,
                0,
                Worn(TyrannyLine.ColdDamagePerFrenzy) * frenzy
            );
            Add(
                SP.Damage,
                BaseStats.ModType.ADDED,
                AT.Cold,
                0,
                Worn(TyrannyLine.AddedColdPerFrenzy) * frenzy
            );
        }
        if (energy)
            Add(
                SP.AilmentChance,
                BaseStats.ModType.ADDED,
                AT.None,
                (byte)AilmentID.Frostbite,
                Worn(TyrannyLine.FrostbiteChance)
            );
        if (defence)
        {
            if (Worn(TyrannyLine.ChillImmunity) > 0)
                Add(SP.AilmentImmunity, BaseStats.ModType.ADDED, AT.None, HeorotRules.ChillId, 1f);
            Add(
                SP.DamageTaken,
                BaseStats.ModType.INCREASED,
                AT.Cold,
                0,
                -Worn(TyrannyLine.ReducedColdDamageTaken)
            );
            float per = Worn(TyrannyLine.WardThresholdPerOvercappedColdRes);
            if (per > 0)
            {
                var (uncapped, cap) = ColdResistance(actor);
                float threshold = EssenceOfTyrannyRules.WardThreshold(per, uncapped, cap);
                Add(SP.WardDecayThreshold, BaseStats.ModType.ADDED, AT.None, 0, threshold);
                if (!loggedWard)
                {
                    loggedWard = true;
                    Main.logger_instance?.Msg(
                        "Essence of Tyranny: uncapped Cold Resistance "
                            + uncapped
                            + ", cap "
                            + cap
                            + " -> Ward Decay Threshold "
                            + threshold
                            + "."
                    );
                }
            }
        }
        return want;
    }

    /// <summary>Uncapped Cold Resistance and the resistance cap, both as fractions (0.75 = 75%).</summary>
    private static (float Uncapped, float Cap) ColdResistance(Actor actor)
    {
        var protection = actor.protection;
        if (protection.IsNullOrDestroyed())
            return (0f, 0.75f);
        float uncapped = protection.uncappedColdResistance;
        float cap = ProtectionClass.resistanceCap;
        if (cap > 1.5f)
            cap /= 100f; // tolerate a cap stored as a whole percentage
        return (uncapped, float.IsFinite(cap) && cap > 0 ? cap : 0.75f);
    }

    private static void Apply(
        BaseStats stats,
        Dictionary<(SP, BaseStats.ModType, AT, byte), float> want
    )
    {
        if (
            appliedTo == stats
            && want.Count == applied.Count
            && want.All(p => applied.TryGetValue(p.Key, out float v) && v == p.Value)
        )
            return;
        RemoveApplied();
        appliedTo = stats;
        foreach (var pair in want)
        {
            var (property, type, tags, special) = pair.Key;
            stats.AddStatModifier(property, pair.Value, type, tags, special, 0);
            applied[pair.Key] = pair.Value;
        }
        stats.UpdateStatsNextFrame();
    }

    private static void RemoveApplied()
    {
        if (!appliedTo.IsNullOrDestroyed() && applied.Count > 0)
        {
            foreach (var pair in applied)
            {
                var (property, type, tags, special) = pair.Key;
                appliedTo.RemoveStatModifier(property, pair.Value, type, tags, special, 0);
            }
            appliedTo.UpdateStatsNextFrame();
        }
        applied.Clear();
        appliedTo = null;
    }

    private static void Clear()
    {
        try
        {
            RemoveApplied();
        }
        catch (Exception ex)
        {
            ErrorLog.Report(ex, "Essence of Tyranny cleanup");
        }
        worn.Clear();
        appliedBuffEffect = 0f;
        reapplyHeorotAt = -1f;
    }

    internal static void Reset()
    {
        Clear();
        rolledDeaths.Clear();
    }

    // ---------------------------------------------------------------- a Frenzy Charge when you Chill an enemy

    // The same native path Heorot's Chill uses (on hit, retaliation, spreading): it runs for every Chill applied.
    [HarmonyPatch(typeof(AilmentReceiver), nameof(AilmentReceiver.ApplyAilmentWithDamageStats))]
    private static class FrenzyOnChill
    {
        private static bool loggedNoEnergy;

        // Checking the chance in play: every Chill you apply, and how many gave a charge.
        private static int rolls,
            gains,
            atMaxRolls,
            atMaxGains,
            atMaxRejected;

        // The target's Chill stacks before this application and its stack limit. Last, so the Chill seen is the one
        // HeorotCombat chose for the source (Heorot's Defence raises the limit).
        [HarmonyPrefix]
        [HarmonyPriority(Priority.Last)]
        private static void Prefix(
            AilmentReceiver __instance,
            Ailment __0,
            Actor __1,
            out (float Stacks, int Max) __state
        )
        {
            __state = (-1f, 0);
            try
            {
                if (
                    Worn(TyrannyLine.FrenzyOnChill) <= 0
                    || __0.IsNullOrDestroyed()
                    || (byte)__0.id != HeorotRules.ChillId
                    || !IsPlayer(__1)
                )
                    return;
                __state = (__instance.getStacks((AilmentID)HeorotRules.ChillId), __0.maxInstances);
            }
            catch
            {
                __state = (-1f, 0);
            }
        }

        private static bool IsPlayer(Actor actor) =>
            !actor.IsNullOrDestroyed()
            && !Player.IsNullOrDestroyed()
            && actor.Pointer == Player.Pointer;

        [HarmonyPostfix]
        private static void Postfix(
            AilmentReceiver __instance,
            Actor __1,
            AilmentReceiver.ActiveAilment __result,
            (float Stacks, int Max) __state
        )
        {
            try
            {
                if (__state.Stacks < 0f || !IsPlayer(__1))
                    return; // not your Chill, or no Essence with the line
                var player = Player;
                if (
                    __instance.actor.IsNullOrDestroyed()
                    || __instance.actor.Pointer == player.Pointer
                )
                    return;
                bool atMax = __state.Max > 0 && __state.Stacks >= __state.Max;
                if (__result == null)
                {
                    // The game refused the Chill (immune target, or no room): no roll.
                    if (atMax)
                        atMaxRejected++;
                    return;
                }
                if (!Has(player, HeorotBuffKind.Energy))
                {
                    if (!loggedNoEnergy)
                    {
                        loggedNoEnergy = true;
                        Main.logger_instance?.Msg(
                            "Essence of Tyranny: you Chilled an enemy without Heorot's Energy, so no Frenzy Charge."
                        );
                    }
                    return;
                }
                float chance = Worn(TyrannyLine.FrenzyOnChill);
                bool gain = EssenceOfTyrannyRules.ChillGivesFrenzy(chance, random.NextDouble());
                rolls++;
                if (atMax)
                    atMaxRolls++;
                if (gain)
                {
                    gains++;
                    if (atMax)
                        atMaxGains++;
                    FrenzyCharges.Gain(player);
                }
                if (rolls == 1 || rolls % 25 == 0)
                    Main.logger_instance?.Msg(
                        "Essence of Tyranny Frenzy on Chill ("
                            + Math.Round(chance * 100f)
                            + "% chance): "
                            + gains
                            + " charge(s) from "
                            + rolls
                            + " Chills ("
                            + Math.Round(100.0 * gains / rolls, 1)
                            + "%); on enemies already at max Chill ("
                            + __state.Max
                            + "): "
                            + atMaxGains
                            + " from "
                            + atMaxRolls
                            + ", "
                            + atMaxRejected
                            + " refused by the game. Charges now "
                            + FrenzyCharges.Count(player)
                            + "/"
                            + FrenzyCharges.MaxFor(player)
                            + "."
                    );
            }
            catch (Exception ex)
            {
                Main.logger_instance?.Warning("Essence of Tyranny Chill: " + ex.Message);
            }
        }
    }

    // ---------------------------------------------------------------- the item

    /// <summary>A new Essence with the given stored rolls (three lines, then their value rolls).</summary>
    internal static ItemDataUnpacked Create(byte[] rolls)
    {
        if (!registrar.IsRegistered)
            throw new InvalidOperationException("Essence of Tyranny is not registered.");
        if (
            rolls == null
            || EssenceOfTyrannyRules.Decode(rolls).Count != EssenceOfTyrannyRules.LineCount
        )
            throw new ArgumentException("Not an Essence of Tyranny roll.", nameof(rolls));
        var item = new ItemDataUnpacked
        {
            itemType = JewelBaseType.Id,
            subType = 0,
            uniqueID = EssenceOfTyrannyRules.UniqueId,
            rarity = 7,
            LvlReq = 80,
            classReq = ItemList.ClassRequirement.Any,
            affixes = new Il2CppSystem.Collections.Generic.List<ItemAffix>(),
        };
        item.RollIndividualID();
        item.randomiseImplicitRolls();
        item.randomiseUniqueRolls();
        // The Essence has no mods of its own, so its unique rolls are free to hold its lines.
        var stored =
            item.uniqueRolls != null && item.uniqueRolls.Length >= rolls.Length
                ? item.uniqueRolls.ToArray()
                : new byte[rolls.Length];
        Array.Copy(rolls, stored, rolls.Length);
        item.uniqueRolls = new Il2CppStructArray<byte>(stored);
        item.RefreshIDAndValues();
        var restored = new ItemDataUnpacked(item.GetID());
        var expected = EssenceOfTyrannyRules.Decode(rolls);
        if (!IsEssence(restored) || !LinesOf(restored).SequenceEqual(expected))
            throw new InvalidOperationException(
                "Essence of Tyranny did not survive native item serialization (unique rolls kept: "
                    + (restored.uniqueRolls?.Length ?? 0)
                    + ", needed "
                    + rolls.Length
                    + ")."
            );
        return item;
    }

    // Testing: an Essence with three random lines.
    internal static void GiveTest()
    {
        try
        {
            var manager = ItemContainersManager.Instance;
            if (manager.IsNullOrDestroyed() || manager.inventory.IsNullOrDestroyed())
                return;
            var item = Create(EssenceOfTyrannyRules.Roll(random));
            Main.logger_instance?.Msg(
                "Essence of Tyranny (test): " + Description(item).Replace("\n", " | ")
            );
            if (!manager.inventory.TryAddItem(item, 1, Context.DEFAULT))
                Main.logger_instance?.Warning(
                    "Make room in your inventory for the Essence of Tyranny."
                );
        }
        catch (Exception ex)
        {
            ErrorLog.Report(ex, "Give Essence of Tyranny");
        }
    }

    // ---------------------------------------------------------------- the Harbinger's drop

    [HarmonyPatch(typeof(DeathItemDrop), nameof(DeathItemDrop.OnDeath))]
    private static class HarbingerDrop
    {
        private static void Prefix(DeathItemDrop __instance, out Vector3? __state)
        {
            __state = null;
            try
            {
                if (
                    !registrar.IsRegistered
                    || !__instance.TryGetActor(out Actor enemy)
                    || enemy.IsNullOrDestroyed()
                    || enemy.isPlayerActor
                )
                    return;
                var zone = Refs_Manager.monolith_zone_manager;
                if (zone.IsNullOrDestroyed() || !zone.isHarbingerFight)
                    return;
                var harbinger = zone.harbinger;
                bool isHarbinger =
                    !harbinger.IsNullOrDestroyed() && !enemy.data.IsNullOrDestroyed()
                        ? enemy.data.Pointer == harbinger.Pointer
                        : enemy.isBoss();
                if (!isHarbinger || enemy.IsMinionOfPlayer())
                    return;
                var player = Refs_Manager.player_data;
                var run =
                    Player.IsNullOrDestroyed() || Player.monolithRunsManager.IsNullOrDestroyed()
                        ? null
                        : Player.monolithRunsManager.currentRun;
                bool offline = !player.IsNullOrDestroyed() && player.IsOffline;
                bool heorot = run != null && run.timelineID == TimelineID.Heorot && run.IsEmpowered;
                Main.logger_instance?.Msg(
                    "Essence of Tyranny: Harbinger "
                        + enemy.gameObject.name
                        + " died. offline="
                        + offline
                        + ", empoweredHeorot="
                        + heorot
                        + ", timeline="
                        + (run == null ? "none" : run.timelineID.ToString())
                );
                if (!offline || !heorot || !rolledDeaths.Add(enemy.Pointer))
                    return;
                double chance = EssenceOfTyrannyRules.DropChance;
                bool dropped = random.NextDouble() < chance;
                Main.logger_instance?.Msg(
                    "Essence of Tyranny: drop chance "
                        + chance
                        + " -> "
                        + (dropped ? "drops" : "no drop")
                );
                if (dropped)
                    __state = enemy.position();
            }
            catch (Exception ex)
            {
                ErrorLog.Report(ex, "Essence of Tyranny drop check");
            }
        }

        private static void Postfix(Vector3? __state)
        {
            if (__state == null)
                return;
            try
            {
                var ground = Refs_Manager.ground_item_manager;
                if (ground.IsNullOrDestroyed() || Player.IsNullOrDestroyed())
                    return;
                ModItemDrop.Drop(
                    ground,
                    Player,
                    Create(EssenceOfTyrannyRules.Roll(random)),
                    __state.Value
                );
            }
            catch (Exception ex)
            {
                ErrorLog.Report(ex, "Essence of Tyranny drop");
            }
        }
    }
}
