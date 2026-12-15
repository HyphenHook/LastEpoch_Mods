using System;
using Il2Cpp;
using LastEpoch_Hud.Scripts.Core.Abomination;

namespace LastEpoch_Hud.Scripts.Mods.Character.Abomination;

/// <summary>
/// The parts of the Soulstone’s buffs a fixed stat cannot express: Thorns that follow maximum Health, and a bigger
/// character. Both are taken back as soon as their buff is no longer worn.
/// </summary>
internal static class AbominationEffects
{
    private const string ThornsBuff = "Abomination_Thorns";
    private const float ThornsSeconds = 3600f;
    private static Actor owner;
    private static float thorns;
    private static float grown;
    private static float nextRefresh;

    internal static void Update(Actor actor, bool amalgamation, bool assimilation)
    {
        if (owner != actor)
        {
            Clear();
            owner = actor;
        }
        UpdateThorns(actor, amalgamation);
        UpdateSize(actor, assimilation ? AbominationValues.CharacterSize : 0f);
    }

    private static void UpdateThorns(Actor actor, bool wanted)
    {
        if (actor.statBuffs.IsNullOrDestroyed() || actor.health.IsNullOrDestroyed()) return;
        float target = wanted ? AbominationValues.Thorns(actor.health.maxHealth) : 0f;
        // Re-added when maximum Health changes, and now and then so the long duration never runs out.
        if (target == thorns && (target == 0f || UnityEngine.Time.time < nextRefresh)) return;
        actor.statBuffs.removeBuffsWithName(ThornsBuff);
        if (target > 0f)
            actor.statBuffs.addBuff(ThornsSeconds, SP.Thorns, target, 0f, null, AT.None, 0, 0, ThornsBuff);
        thorns = target;
        nextRefresh = UnityEngine.Time.time + ThornsSeconds / 2f;
    }

    private static void UpdateSize(Actor actor, float target)
    {
        if (target == grown || actor.sizeManager.IsNullOrDestroyed()) return;
        actor.sizeManager.increaseSize(target - grown);
        grown = target;
    }

    internal static void Clear()
    {
        try
        {
            if (!owner.IsNullOrDestroyed())
            {
                if (thorns != 0f && !owner.statBuffs.IsNullOrDestroyed()) owner.statBuffs.removeBuffsWithName(ThornsBuff);
                if (grown != 0f && !owner.sizeManager.IsNullOrDestroyed()) owner.sizeManager.increaseSize(-grown);
            }
        }
        catch (Exception ex) { ErrorLog.Report(ex, "Amalgamated Soulstone cleanup"); }
        finally
        {
            owner = null;
            thorns = 0f;
            grown = 0f;
            nextRefresh = 0f;
        }
    }

    internal static string Inspect()
    {
        string result = "Thorns granted: " + thorns + "; size granted: " + grown;
        var actor = Refs_Manager.player_actor;
        if (actor.IsNullOrDestroyed() || actor.stats.IsNullOrDestroyed()) return result;
        result += "; total Thorns: " + actor.stats.GetTotalAdded(SP.Thorns, AT.None, 0, 0, false);
        if (!actor.sizeManager.IsNullOrDestroyed()) result += "; total increased size: " + actor.sizeManager.getTotalIncreasedSize();
        return result;
    }
}
