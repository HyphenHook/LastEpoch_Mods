using System;
using System.Collections.Generic;
using Il2Cpp;
using LastEpoch_Hud.Scripts.Core.Frenzy;
using LastEpoch_Hud.Scripts.Core.Heorot;
using LastEpoch_Hud.Scripts.Mods.Character.Heorot;
using LastEpoch_Hud.Scripts.Mods.Character.Volcanic;
using UnityEngine;

namespace LastEpoch_Hud.Scripts.Mods.Character.Frenzy;

/// <summary>
/// Frenzy Charges: a native positive status (157) that stacks up to <see cref="FrenzyValues.MaxCharges" /> times. Each
/// stack applies the status's stats once, so the bonus is per charge. A gain refreshes every charge; the charges then
/// expire together.
/// </summary>
internal static class FrenzyCharges
{
    private const byte Id = 157;
    private static Ailment definition;
    private static bool registered;
    private static bool failed;
    private static double expiresAt;
    private static string status = "Waiting for the ailment catalog.";
    private static string description = "";

    internal static AilmentID AilmentId => (AilmentID)Id;
    internal static bool Registered => registered;
    internal static string Status => status;

    internal static bool TryDescription(Ailment ailment, out string text)
    {
        text = null;
        if (!registered || ailment.IsNullOrDestroyed() || (int)ailment.id != Id)
            return false;
        text = description;
        return true;
    }

    internal static int Count(Actor actor) =>
        registered && !actor.IsNullOrDestroyed() && !actor.ailmentReceiver.IsNullOrDestroyed()
            ? (int)Math.Round(actor.ailmentReceiver.getStacks(AilmentId))
            : 0;

    private static void LoadData()
    {
        var errors = new List<string>();
        FrenzyValues.Set(HeorotTable.ParseValues(EmbeddedData.Read("FrenzyValues.csv"), errors));
        foreach (string error in errors)
            Main.logger_instance?.Warning("Frenzy data: " + error);
    }

    internal static void Tick()
    {
        if (registered)
        {
            TrimToCap();
            SyncMoreDamage();
            return;
        }
        // One set of statuses is added to the list at a time: Heorot's, then Volcanic's, then this one.
        if (failed || !VolcanicBuffs.Registered || Locales.current == Locales.Selected.Unknow)
            return;
        var list = AilmentList.get();
        if (list.IsNullOrDestroyed() || list.list == null)
            return;
        try
        {
            foreach (var ailment in list.list)
                if (!ailment.IsNullOrDestroyed() && (int)ailment.id == Id)
                    throw new InvalidOperationException(
                        "The reserved Frenzy Charge status ID is already registered: " + Id
                    );
            LoadData();
            description = string.Join(
                "\n",
                new[]
                {
                    Percent(FrenzyValues.AttackSpeed) + "% increased Attack Speed per stack",
                    Percent(FrenzyValues.CastSpeed) + "% increased Cast Speed per stack",
                    Percent(FrenzyValues.ThrowingAttackSpeed)
                        + "% increased Throwing Attack Speed per stack",
                    Percent(FrenzyValues.MovementSpeed) + "% increased Movement Speed per stack",
                    Percent(FrenzyValues.MoreDamage) + "% more Damage per stack",
                }
            );
            var fallback = AilmentList.getAilment(AilmentID.Frenzy);
            var ailmentDefinition = ScriptableObject.CreateInstance<Ailment>();
            ailmentDefinition.hideFlags = HideFlags.HideAndDontSave;
            ailmentDefinition.name = "FrenzyCharge";
            ailmentDefinition.id = AilmentId;
            ailmentDefinition.displayName = "Frenzy Charge";
            ailmentDefinition.instanceName = "FrenzyCharge";
            ailmentDefinition.description = description;
            ailmentDefinition.duration = FrenzyValues.Duration; // reference only: every application gives its own duration
            // Room for the largest cap; each character's own cap is kept by Gain and TrimToCap.
            ailmentDefinition.maxInstances = FrenzyRules.AbsoluteMax;
            ailmentDefinition.maxStacksThatApplyBuffs = FrenzyRules.AbsoluteMax;
            ailmentDefinition.positive = true;
            ailmentDefinition.showsInBuffUI = true;
            ailmentDefinition.topOfScreenDisplayType = Ailment.TopOfScreenDisplayType.Shown;
            ailmentDefinition.buffScalingType = Ailment.BuffScalingType.Individual;
            if (!fallback.IsNullOrDestroyed())
                ailmentDefinition.iconSoftRef = fallback.iconSoftRef;
            ailmentDefinition.buffs = new Il2CppSystem.Collections.Generic.List<Stats.Stat>();
            ailmentDefinition.buffs.Add(
                Stats.IncreasedStat(SP.AttackSpeed, AT.None, FrenzyValues.AttackSpeed, 0, 0)
            );
            ailmentDefinition.buffs.Add(
                Stats.IncreasedStat(SP.CastSpeed, AT.None, FrenzyValues.CastSpeed, 0, 0)
            );
            ailmentDefinition.buffs.Add(
                Stats.IncreasedStat(
                    SP.AttackSpeed,
                    AT.Throwing,
                    FrenzyValues.ThrowingAttackSpeed,
                    0,
                    0
                )
            );
            ailmentDefinition.buffs.Add(
                Stats.IncreasedStat(SP.Movespeed, AT.None, FrenzyValues.MovementSpeed, 0, 0)
            );
            // More Damage is not a per-stack stat: stacked "more" stats would multiply. SyncMoreDamage adds one
            // modifier of MoreDamage × charges instead, so 3 charges give exactly 12% more.
            definition = ailmentDefinition;
            list.list.Add(definition);
            list.forceRefreshDictionary();
            if (AilmentList.getAilment(AilmentId)?.Pointer != definition.Pointer)
                throw new InvalidOperationException(
                    "The native Frenzy Charge status lookup failed."
                );
            registered = true;
            status =
                "Registered Frenzy Charge as a native positive status ("
                + Id
                + "), up to "
                + FrenzyValues.MaxCharges
                + " stacks.";
            Main.logger_instance?.Msg(status);
        }
        catch (Exception ex)
        {
            failed = true;
            try
            {
                if (!definition.IsNullOrDestroyed())
                    list.list.Remove(definition);
                list.forceRefreshDictionary();
            }
            catch (Exception rollback)
            {
                ErrorLog.Report(rollback, "Frenzy Charge registration rollback");
            }
            status = "Frenzy Charge registration failed: " + ex.Message;
            ErrorLog.Report(ex, "Frenzy Charges");
        }
    }

    /// <summary>A character's most Frenzy Charges: the base, raised by Essence of Tyranny.</summary>
    internal static int MaxFor(Actor actor) =>
        Math.Min(
            FrenzyRules.AbsoluteMax,
            FrenzyValues.MaxCharges
                + Scripts.Mods.Items.Jewels.EssenceOfTyranny.ExtraMaxFrenzy(actor)
        );

    // A lost Heorot buff can lower the cap: drop the extra charges, keeping the others' time.
    private static void TrimToCap()
    {
        var actor = Refs_Manager.player_actor;
        if (actor.IsNullOrDestroyed() || actor.ailmentReceiver.IsNullOrDestroyed())
            return;
        int count = Count(actor),
            max = MaxFor(actor);
        if (count > max)
            Set(actor, max, FrenzyRules.RemainingAfterSpend(expiresAt, Time.timeAsDouble));
    }

    // The one More Damage modifier currently on a character, and its value.
    private static BaseStats moreTarget;
    private static float moreApplied;

    /// <summary>Keeps the player's More Damage at MoreDamage × charges (additive across charges).</summary>
    private static void SyncMoreDamage()
    {
        var actor = Refs_Manager.player_actor;
        BaseStats stats = actor.IsNullOrDestroyed() ? null : actor.stats;
        float want = stats == null ? 0f : FrenzyRules.MoreDamage(Count(actor));
        if (stats == moreTarget && want == moreApplied)
            return;
        try
        {
            if (!moreTarget.IsNullOrDestroyed() && moreApplied != 0f)
            {
                moreTarget.RemoveStatModifier(
                    SP.Damage,
                    moreApplied,
                    BaseStats.ModType.MORE,
                    AT.None,
                    0,
                    0
                );
                moreTarget.UpdateStatsNextFrame();
            }
            moreTarget = stats;
            moreApplied = 0f;
            if (stats == null || want == 0f)
                return;
            stats.AddStatModifier(SP.Damage, want, BaseStats.ModType.MORE, AT.None, 0, 0);
            moreApplied = want;
            stats.UpdateStatsNextFrame();
        }
        catch (Exception ex)
        {
            moreTarget = null;
            moreApplied = 0f;
            Main.logger_instance?.Warning("Frenzy Charge more damage: " + ex.Message);
        }
    }

    private static string Percent(float fraction) => HeorotBuffs.Number(fraction * 100f);

    /// <summary>Gives one charge (up to the cap) and refreshes every charge.</summary>
    internal static void Gain(Actor actor)
    {
        if (!registered || actor.IsNullOrDestroyed() || actor.ailmentReceiver.IsNullOrDestroyed())
            return;
        int charges = FrenzyRules.AfterGain(Count(actor), MaxFor(actor));
        expiresAt = Time.timeAsDouble + FrenzyValues.Duration;
        Set(actor, charges, FrenzyValues.Duration);
    }

    /// <summary>Spends one charge, keeping the others' time; false when there was none.</summary>
    internal static bool TrySpend(Actor actor)
    {
        if (!FrenzyRules.TrySpend(Count(actor), out int remaining))
            return false;
        Set(actor, remaining, FrenzyRules.RemainingAfterSpend(expiresAt, Time.timeAsDouble));
        return true;
    }

    // Every charge is re-applied with the same duration, so they always expire together.
    private static void Set(Actor actor, int charges, float duration)
    {
        var receiver = actor.ailmentReceiver;
        receiver.cleanseAilment(AilmentId, false, 1f, false, false, null, 0f, false, null, true);
        for (int i = 0; i < charges; i++)
            receiver.ApplyStackOfAilmentForDuration(definition, duration, 0f, actor, false);
    }

    // Testing: gives one Frenzy Charge.
    internal static void GiveTest()
    {
        try
        {
            var character = PlayerFinder.getPlayerData();
            if (character.IsNullOrDestroyed() || !character.IsOffline)
                return;
            Tick();
            if (!registered)
            {
                Main.logger_instance?.Warning(status);
                return;
            }
            Gain(Refs_Manager.player_actor);
        }
        catch (Exception ex)
        {
            ErrorLog.Report(ex, "Frenzy Charge test");
        }
    }
}
