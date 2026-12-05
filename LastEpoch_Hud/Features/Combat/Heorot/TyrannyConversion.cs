using System;
using HarmonyLib;
using Il2Cpp;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using LastEpoch_Hud.Scripts.Core.Heorot;
using LastEpoch_Hud.Scripts.Mods.Items.Jewels;
using StatList = Il2CppSystem.Collections.Generic.List<Il2Cpp.Stats.Stat>;

namespace LastEpoch_Hud.Scripts.Mods.Character.Heorot;

/// <summary>
/// Essence of Tyranny's conversion line: a share of a hit's Physical Damage becomes Cold while Heorot's Power is active.
/// It runs on the game's damage build, before Heorot's Power records the hit, so Power's per-Chill rebuild also includes it.
/// How much 1 base Physical and 1 base Cold scale is measured by asking the game's own builder, so every increase,
/// more multiplier and skill-specific stat is counted exactly as the game counts it.
/// </summary>
internal static class TyrannyConversion
{
    private const int PhysicalIndex = (int)DamageType.PHYSICAL;
    private const int ColdIndex = (int)DamageType.COLD;
    private const float ProbeAmount = 1000f;

    [ThreadStatic]
    private static bool probing;
    private static bool logged;

    /// <summary>True while this class is measuring scaling: those builds are not real hits.</summary>
    internal static bool Probing => probing;

    [HarmonyPatch(typeof(DamageStats), nameof(DamageStats.buildDamageStats))]
    private static class ConvertOnBuild
    {
        [HarmonyPostfix]
        [HarmonyPriority(Priority.First)]
        private static void Postfix(
            DamageStatsHolder.BaseDamageStats __0,
            AT __1,
            Stats __2,
            StatList __3,
            float __4,
            float __5,
            DamageType __6,
            DamageStats __result
        )
        {
            if (
                probing
                || __0 == null
                || __0.damage == null
                || __2.IsNullOrDestroyed()
                || __result?.damage == null
                || __result.damage.Length <= Math.Max(PhysicalIndex, ColdIndex)
                || __0.damage.Length <= Math.Max(PhysicalIndex, ColdIndex)
            )
                return;
            if ((__1 & AT.DoT) != 0)
                return; // hits only
            try
            {
                var owner = __2.TryCast<BaseStats>()?.actor;
                float share = EssenceOfTyranny.ConversionFor(owner);
                float physical = __result.damage[PhysicalIndex];
                if (share <= 0f || !(physical > 0f))
                    return;
                float cold = __result.damage[ColdIndex];
                float physicalScale,
                    coldScale;
                probing = true;
                try
                {
                    // Converted damage counts as Cold, so Cold's scaling is measured as if the skill were a Cold skill.
                    physicalScale = Scale(__0, PhysicalIndex, __1, __2, __3, __4, __5, __6);
                    coldScale = Scale(__0, ColdIndex, __1 | AT.Cold, __2, __3, __4, __5, __6);
                }
                finally
                {
                    probing = false;
                }
                var (newPhysical, newCold) = EssenceOfTyrannyRules.Convert(
                    physical,
                    cold,
                    share,
                    physicalScale,
                    coldScale
                );
                __result.damage[PhysicalIndex] = newPhysical;
                __result.damage[ColdIndex] = newCold;
                if (!logged)
                {
                    logged = true;
                    Main.logger_instance?.Msg(
                        "Essence of Tyranny conversion: "
                            + share * 100f
                            + "% of "
                            + physical
                            + " Physical; scaling Physical "
                            + physicalScale
                            + ", Cold "
                            + coldScale
                            + " -> "
                            + newPhysical
                            + " Physical, "
                            + newCold
                            + " Cold (was "
                            + cold
                            + ")."
                    );
                }
            }
            catch (Exception ex)
            {
                Main.logger_instance?.Warning("Essence of Tyranny conversion: " + ex.Message);
            }
        }
    }

    /// <summary>How much this hit scales 1 base damage of one type: the difference between two native builds.</summary>
    private static float Scale(
        DamageStatsHolder.BaseDamageStats source,
        int index,
        AT tags,
        Stats stats,
        StatList modifiers,
        float more,
        float penetration,
        DamageType penetrationType
    )
    {
        float without = Probe(
            source,
            index,
            0f,
            tags,
            stats,
            modifiers,
            more,
            penetration,
            penetrationType
        );
        float with = Probe(
            source,
            index,
            ProbeAmount,
            tags,
            stats,
            modifiers,
            more,
            penetration,
            penetrationType
        );
        float scale = (with - without) / ProbeAmount;
        return float.IsFinite(scale) ? Math.Max(0f, scale) : 0f;
    }

    private static float Probe(
        DamageStatsHolder.BaseDamageStats source,
        int index,
        float amount,
        AT tags,
        Stats stats,
        StatList modifiers,
        float more,
        float penetration,
        DamageType penetrationType
    )
    {
        var probe = new DamageStatsHolder.BaseDamageStats(source);
        var values = new float[source.damage.Length];
        values[index] = amount;
        probe.damage = new Il2CppStructArray<float>(values);
        var built = DamageStats.buildDamageStats(
            probe,
            tags,
            stats,
            modifiers,
            more,
            penetration,
            penetrationType
        );
        return built?.damage != null && built.damage.Length > index ? built.damage[index] : 0f;
    }
}
