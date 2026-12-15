using System;
using System.Linq;
using HarmonyLib;
using Il2Cpp;
using LastEpoch_Hud.Scripts.Core.Argentus;
using LastEpoch_Hud.Scripts.Core.ExtraDamage;
using LastEpoch_Hud.Scripts.Mods.Character.Argentus;
using LastEpoch_Hud.Scripts.Mods.Character.Heorot;
using LastEpoch_Hud.Scripts.Mods.Items.Jewels;
using StatList = Il2CppSystem.Collections.Generic.List<Il2Cpp.Stats.Stat>;

namespace LastEpoch_Hud.Scripts.Mods.Character.ExtraDamage;

/// <summary>
/// Every "gain as extra" of the mod: the Damage As Extra jewel affixes (from all of a hit's damage) and Power of Solarum
/// and Fragment of Heorot (from its Physical Damage). As in Path of Exile 1, hits only, each gained from the same
/// damage before any extra was added. The share is of the source damage with all its bonuses, then raised by the new
/// element's own (see GainAsExtra). The extras are worked out before Essence of Tyranny converts Physical Damage and
/// added after it, so they are never converted again.
/// </summary>
internal static class ExtraDamageOnBuild
{
    private const int Types = 7;
    private static readonly AT[] TypeTags = Enumerable.Range(0, Types)
        .Select(i => (AT)Enum.Parse(typeof(AT), ((DamageType)i).ToString(), true)).ToArray();
    private static readonly int Physical = (int)DamageType.PHYSICAL;
    private static readonly int Fire = (int)DamageType.FIRE;
    private static readonly int Cold = (int)DamageType.COLD;

    [ThreadStatic] private static float[] pending;
    private static int logged;

    [HarmonyPatch(typeof(DamageStats), nameof(DamageStats.buildDamageStats))]
    private static class WorkOutBeforeConversion
    {
        [HarmonyPostfix]
        [HarmonyPriority(Priority.First + 1)]
        private static void Postfix(AT __1, Stats __2, StatList __3, DamageStats __result)
        {
            // Builds made only to measure scaling are not hits.
            if (TyrannyConversion.Probing) return;
            pending = null;
            // Damage over time gains nothing.
            if (__2.IsNullOrDestroyed() || __result?.damage == null || __result.damage.Length < Types || (__1 & AT.DoT) != 0)
                return;
            try
            {
                var owner = __2.TryCast<BaseStats>()?.actor;
                if (owner.IsNullOrDestroyed()) return;
                var shares = JewelStatEffects.ExtraSharesFor(owner);
                float fire = ArgentusBuffs.IsActive(owner, ArgentusBuffKind.Solarum)
                    ? ArgentusValues.PhysicalAsExtraFire * (1f + ArgentusBuffs.EffectOf(owner, ArgentusBuffKind.Solarum)) : 0f;
                float cold = ArgentusBuffs.IsActive(owner, ArgentusBuffKind.Heorot)
                    ? ArgentusValues.PhysicalAsExtraCold * (1f + ArgentusBuffs.EffectOf(owner, ArgentusBuffKind.Heorot)) : 0f;
                if (shares == null && fire <= 0f && cold <= 0f) return;

                var built = new float[Types];
                for (int i = 0; i < Types; i++) built[i] = __result.damage[i];
                var share = new float[Types, Types]; // [from, to]
                for (int from = 0; from < Types; from++)
                {
                    if (!(built[from] > 0f)) continue;
                    if (shares != null)
                        for (int to = 0; to < Types; to++) share[from, to] = shares[to];
                }
                if (built[Physical] > 0f)
                {
                    share[Physical, Fire] += fire;
                    share[Physical, Cold] += cold;
                }

                // A skill's own type tags are dropped, so what is left counts as generic.
                AT tags = __1;
                foreach (var tag in TypeTags) tags &= ~tag;
                var multipliers = new float?[Types];
                float MultiplierOf(int type) => multipliers[type] ??= OwnMultiplier(__2, __3, tags, tags | TypeTags[type]);

                var extra = new float[Types];
                bool any = false;
                for (int from = 0; from < Types; from++)
                    for (int to = 0; to < Types; to++)
                    {
                        if (!(share[from, to] > 0f)) continue;
                        // Damage gained as its own type has that type's bonuses already.
                        extra[to] += GainAsExtra.Gain(built[from], share[from, to], from == to ? 1f : MultiplierOf(to));
                        any = true;
                    }
                if (!any) return;
                pending = extra;
                if (logged++ < 5)
                {
                    Main.logger_instance?.Msg("Gain as extra: a hit of " + built.Sum() + " (" + string.Join("/", built)
                        + ") gains " + string.Join("/", extra) + "; element multipliers " + string.Join("/", multipliers.Select(x => x?.ToString("0.##") ?? "-"))
                        + ", no-bonus more value " + __2.GetTotalMore(NoStat, AT.None, 0, 0)
                        + "; increased generic/fire/cold " + __2.GetTotalIncreased(SP.Damage, tags, 0, 0) + "/"
                        + __2.GetTotalIncreased(SP.Damage, tags | AT.Fire, 0, 0) + "/" + __2.GetTotalIncreased(SP.Damage, tags | AT.Cold, 0, 0) + ".");
                    Main.logger_instance?.Msg("Gain as extra, what raises Fire or Cold: " + Sources(__2, __3, tags));
                }
            }
            catch (Exception ex)
            {
                if (logged++ < 10) Main.logger_instance?.Warning("Gain as extra: " + ex.Message);
            }
        }
    }

    [HarmonyPatch(typeof(DamageStats), nameof(DamageStats.buildDamageStats))]
    private static class AddAfterConversion
    {
        [HarmonyPostfix]
        [HarmonyPriority(Priority.High)]
        private static void Postfix(DamageStats __result)
        {
            if (TyrannyConversion.Probing || pending == null || __result?.damage == null) return;
            for (int i = 0; i < Types && i < __result.damage.Length; i++)
                __result.damage[i] = __result.damage[i] + pending[i];
            pending = null;
        }
    }

    // Each damage bonus that needs the Fire, Cold or Elemental tag, so that a total can be checked against the gear.
    private static string Sources(Stats stats, StatList modifiers, AT generic)
    {
        var lines = new System.Collections.Generic.List<string>();
        void Add(string where, StatList list)
        {
            if (list == null) return;
            foreach (var stat in list)
            {
                if (stat == null || stat.property != SP.Damage || (stat.tags & (AT.Fire | AT.Cold | AT.Elemental) & ~generic) == 0)
                    continue;
                float more = 1f;
                if (stat.moreValues != null)
                    foreach (float value in stat.moreValues) more *= 1f + value;
                if (stat.increasedValue != 0f || more != 1f)
                    lines.Add(where + " " + stat.tags + " increased " + stat.increasedValue + (more != 1f ? " more x" + more : ""));
            }
        }
        Add("character", stats.stats);
        Add("skill", modifiers);
        return lines.Count == 0 ? "nothing listed" : string.Join("; ", lines);
    }

    // A property nothing modifies: asking for its more multiplier gives the game's value for "none".
    private static readonly SP NoStat = (SP)250;

    /// <summary>What the bonuses that need the element's tag multiply by: the character's and the skill's own.</summary>
    private static float OwnMultiplier(Stats stats, StatList modifiers, AT generic, AT element)
    {
        float none = stats.GetTotalMore(NoStat, AT.None, 0, 0);
        float increased = stats.GetTotalIncreased(SP.Damage, element, 0, 0) - stats.GetTotalIncreased(SP.Damage, generic, 0, 0);
        float genericMore = stats.GetTotalMore(SP.Damage, generic, 0, 0) - none + 1f;
        float more = genericMore > 0f ? (stats.GetTotalMore(SP.Damage, element, 0, 0) - none + 1f) / genericMore : 1f;
        if (modifiers != null)
            foreach (var modifier in modifiers)
            {
                if (modifier == null || modifier.property != SP.Damage || (modifier.tags & ~element) != 0
                    || (modifier.tags & ~generic) == 0) continue;
                increased += modifier.increasedValue;
                if (modifier.moreValues != null)
                    foreach (float value in modifier.moreValues) more *= 1f + value;
            }
        return GainAsExtra.ElementMultiplier(increased, more);
    }
}
