using System;
using HarmonyLib;
using Il2Cpp;
using LastEpoch_Hud.Scripts.Core.Uhkeiros;
using LastEpoch_Hud.Scripts.Mods.Diagnostics;

namespace LastEpoch_Hud.Scripts.Mods.Character.Uhkeiros;

/// <summary>
/// Uhkeiros’s Harvest: more minions. Companions have a native stat, which the buff grants. Every other summon keeps its own
/// limit, so each limit the game works out through a method is raised here. Totem limits are plain numbers on the totem
/// skills; each is raised only while the skill sets up a cast and put back straight after. Vines are left alone.
/// Elementals and Blood Slimes are left alone too: their limit methods are too small to hook safely. The game’s
/// compiled code shares such a body with unrelated methods, and hooking the Elemental one stopped saved characters loading.
/// </summary>
internal static class UhkeirosMinions
{
    private static int logged;

    private static void Raise(ref int limit, string what)
    {
        try
        {
            // A limit of none stays none: the skill cannot summon at all.
            if (limit <= 0 || !UhkeirosBuffs.IsActive(Refs_Manager.player_actor, UhkeirosBuffKind.Harvest)) return;
            limit += UhkeirosValues.ExtraMinions;
            if (logged++ < 8) Main.logger_instance?.Msg("Uhkeiros’s Harvest: " + what + " limit is now " + limit);
        }
        catch (Exception ex) { ErrorLog.Report(ex, "Uhkeiros minion limit"); }
    }

    // Returns what was added, so the matching postfix takes exactly that back.
    private static int Lend(ref int limit, bool noneMeansUnlimited, string what)
    {
        try
        {
            if ((noneMeansUnlimited && limit <= 0) || !UhkeirosBuffs.IsActive(Refs_Manager.player_actor, UhkeirosBuffKind.Harvest)) return 0;
            int extra = UhkeirosValues.ExtraTotems;
            limit += extra;
            if (logged++ < 16) Main.logger_instance?.Msg("Uhkeiros’s Harvest: " + what + " limit is " + limit + " for this cast");
            return extra;
        }
        catch (Exception ex)
        {
            ErrorLog.Report(ex, "Uhkeiros totem limit");
            return 0;
        }
    }

    [HarmonyPatch(typeof(ThornTotemMutator), nameof(ThornTotemMutator.Mutate))]
    private static class ThornTotems
    {
        private static void Prefix(ThornTotemMutator __instance, out int __state)
        {
            int limit = __instance.totemLimit;
            __state = Lend(ref limit, true, "Thorn Totem");
            __instance.totemLimit = limit;
        }

        private static void Finalizer(ThornTotemMutator __instance, int __state) => __instance.totemLimit -= __state;
    }

    [HarmonyPatch(typeof(StormTotemMutator), nameof(StormTotemMutator.Mutate))]
    private static class StormTotems
    {
        private static void Prefix(StormTotemMutator __instance, out int __state)
        {
            int limit = __instance.totemLimit;
            __state = Lend(ref limit, true, "Storm Totem");
            __instance.totemLimit = limit;
        }

        private static void Finalizer(StormTotemMutator __instance, int __state) => __instance.totemLimit -= __state;
    }

    [HarmonyPatch(typeof(UpheavalMutator), nameof(UpheavalMutator.Mutate))]
    private static class UpheavalTotems
    {
        private static void Prefix(UpheavalMutator __instance, out int __state)
        {
            int limit = __instance.maxTotems;
            __state = Lend(ref limit, true, "Upheaval Totem");
            __instance.maxTotems = limit;
        }

        private static void Finalizer(UpheavalMutator __instance, int __state) => __instance.maxTotems -= __state;
    }

    // This one counts totems added by the skill tree, so none is a normal starting point.
    [HarmonyPatch(typeof(SprigganHealingTotemMutator), nameof(SprigganHealingTotemMutator.Mutate))]
    private static class SprigganTotems
    {
        private static void Prefix(SprigganHealingTotemMutator __instance, out int __state)
        {
            int limit = __instance.addedMaxActiveHealingTotems;
            __state = Lend(ref limit, false, "Spriggan Healing Totem");
            __instance.addedMaxActiveHealingTotems = limit;
        }

        private static void Finalizer(SprigganHealingTotemMutator __instance, int __state) => __instance.addedMaxActiveHealingTotems -= __state;
    }

    [HarmonyPatch(typeof(SummonSkeletonMutator), "getSkeletonLimit")]
    private static class Skeletons
    {
        private static void Postfix(ref int __result) => Raise(ref __result, "Skeleton");
    }

    [HarmonyPatch(typeof(SummonMageMutator), "getSkeletonMageLimit")]
    private static class Mages
    {
        private static void Postfix(ref int __result) => Raise(ref __result, "Skeleton Mage");
    }

    [HarmonyPatch(typeof(SummonWraithMutator), "getMaxWraiths")]
    private static class Wraiths
    {
        private static void Postfix(ref int __result) => Raise(ref __result, "Wraith");
    }

    [HarmonyPatch(typeof(SummonBoneGolemMutator), "getGolemLimit")]
    private static class Golems
    {
        private static void Postfix(ref int __result) => Raise(ref __result, "Bone Golem");
    }

    [HarmonyPatch(typeof(SummonLocustMutator), "getMaxLocusts")]
    private static class Locusts
    {
        private static void Postfix(ref int __result) => Raise(ref __result, "Locust");
    }
}
