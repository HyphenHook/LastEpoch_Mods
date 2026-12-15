using System;
using System.Collections.Generic;
using Il2Cpp;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

namespace LastEpoch_Hud.Scripts.Mods.Character.Gaspar;

/// <summary>
/// The hit of Divergence’s explosion, as the wearer’s own: each element gets the wearer’s flat added, increased and more
/// damage and penetration for it and their critical strike chance and multiplier, all read from their stats. Bonuses that depend on the target are the game’s own, evaluated against each enemy. It does not leech; ailments are rolled from their chances on hit. (The game’s own damage builder was tried first; it applied none of
/// the wearer’s bonuses.)
/// </summary>
internal static class GasparExplosionDamage
{
    private const float Lifetime = 1f; // seconds a reading of the player's stats is reused
    private static readonly DamageType[] Types = { DamageType.FIRE, DamageType.COLD, DamageType.LIGHTNING };
    private static readonly AT[] Tags = { AT.Fire | AT.Elemental, AT.Cold | AT.Elemental, AT.Lightning | AT.Elemental };
    private static readonly float[] added = new float[3];
    private static readonly float[] multipliers = new float[3];
    private static readonly float[] penetrations = new float[3];
    private static float readAt = -10f;
    private static float critChance, critMultiplier;
    private static bool logged, loggedConditionals;
    private static readonly List<(AilmentID Id, float Chance)> chances = new();
    private static readonly System.Random random = new();
    private static float chancesReadAt = -10f;
    private static int loggedAilments;

    /// <param name="damagePerElement">The explosions’ damage on this enemy, added up.</param>
    /// <param name="hits">How many explosions that is; each adds the flat damage once.</param>
    internal static DamageStats Build(Actor player, float damagePerElement, int hits)
    {
        if (Time.time - readAt > Lifetime) Read(player);
        var values = new float[Character_SelfDamage.TypeCount];
        for (int i = 0; i < Types.Length; i++)
            values[(int)Types[i]] = (damagePerElement + hits * added[i]) * multipliers[i];
        var hit = new DamageStats
        {
            damage = new Il2CppStructArray<float>(values),
            baseDamageTypeTags = AT.Fire | AT.Cold | AT.Lightning | AT.Elemental,
            isHit = true,
            critChance = critChance,
            critMultiplier = critMultiplier,
        };
        for (int i = 0; i < Types.Length; i++)
            if (penetrations[i] != 0f) hit.addPenetration(Types[i], penetrations[i]);
        hit.conditionalEffects = Conditionals(player);
        return hit;
    }

    /// <summary>The wearer’s bonuses against some targets only (ignited, chilled, bosses and so on), except leech.</summary>
    private static Il2CppSystem.Collections.Generic.List<DamageConditionalEffect> Conditionals(Actor player)
    {
        var copy = new Il2CppSystem.Collections.Generic.List<DamageConditionalEffect>();
        var all = player.stats.IsNullOrDestroyed() ? null : player.stats.globalDamageConditionalEffects;
        if (all == null) return copy;
        foreach (var conditional in all)
        {
            if (conditional == null || conditional.effect == null || conditional.effect.TryCast<DamageEffectLeech>() != null) continue;
            copy.Add(conditional);
        }
        if (!loggedConditionals)
        {
            loggedConditionals = true;
            Main.logger_instance?.Msg("Gaspar’s Divergence explosion: " + copy.Count + " of " + all.Count + " conditional bonuses apply");
        }
        return copy;
    }

    /// <summary>Rolls the wearer’s ailment chances once for each explosion that reaches the enemy.</summary>
    internal static void Inflict(Actor player, Actor enemy, int hits)
    {
        if (enemy.ailmentReceiver.IsNullOrDestroyed() || player.stats.IsNullOrDestroyed()) return;
        if (Time.time - chancesReadAt > Lifetime) ReadChances(player);
        foreach (var (id, chance) in chances)
        {
            // Over 100% is a sure stack and a chance of another, as the game counts it.
            int stacks = (int)(chance * hits + random.NextDouble());
            if (stacks <= 0) continue;
            enemy.ailmentReceiver.ApplyStacksOfAilment(stacks, id, player, 0f, 0f, true);
            if (loggedAilments++ < 12)
                Main.logger_instance?.Msg("Gaspar’s Divergence explosion inflicted " + stacks + " x " + id + " on "
                    + enemy.gameObject.name + " (chance " + chance + ")");
        }
    }

    private static void ReadChances(Actor player)
    {
        chances.Clear();
        chancesReadAt = Time.time;
        var list = AilmentList.get();
        if (list.IsNullOrDestroyed() || list.list == null) return;
        foreach (var ailment in list.list)
        {
            if (ailment.IsNullOrDestroyed() || ailment.positive || (int)ailment.id > byte.MaxValue) continue;
            float chance = player.stats.GetTotalAdded(SP.AilmentChance, AT.Fire | AT.Cold | AT.Lightning, (byte)ailment.id, 0, false);
            if (chance > 0f && float.IsFinite(chance)) chances.Add((ailment.id, chance));
        }
    }

    internal static void Reset()
    {
        readAt = -10f;
        chancesReadAt = -10f;
    }

    private static void Read(Actor player)
    {
        readAt = Time.time;
        var stats = player.stats;
        bool usable = !stats.IsNullOrDestroyed();
        // "More" comes back as a multiplier (nothing = 1) or as a share (nothing = 0). A special tag no stat carries shows which.
        bool multiplier = usable && stats.GetTotalMore(SP.Damage, AT.None, 254, 0) > .5f;
        for (int i = 0; i < Types.Length; i++)
        {
            added[i] = 0f;
            multipliers[i] = 1f;
            penetrations[i] = 0f;
            if (!usable) continue;
            float flat = stats.GetTotalAdded(SP.Damage, Tags[i], 0, 0, false);
            float increased = stats.GetTotalIncreased(SP.Damage, Tags[i], 0, 0);
            float more = stats.GetTotalMore(SP.Damage, Tags[i], 0, 0);
            float total = (1f + increased) * (multiplier ? more : 1f + more);
            float penetration = stats.GetTotalAdded(SP.Penetration, Tags[i], 0, 0, false);
            if (float.IsFinite(flat)) added[i] = Math.Max(0f, flat);
            if (float.IsFinite(total) && total > 0f) multipliers[i] = total; // never let a bad reading erase the hit
            if (float.IsFinite(penetration)) penetrations[i] = penetration;
            if (!logged)
                Main.logger_instance?.Msg("Gaspar’s Divergence explosion bonuses, " + Types[i] + ": flat " + flat + ", increased "
                    + increased + ", more " + more + (multiplier ? " (multiplier)" : " (share)") + ", penetration " + penetration);
        }
        ReadCrit(stats, usable);
        logged = true;
    }

    private static void ReadCrit(BaseStats stats, bool usable)
    {
        // The game's base for a hit, before the wearer's stats: 5% to strike critically, for 200% damage.
        critChance = .05f;
        critMultiplier = 2f;
        if (!usable) return;
        const AT tags = AT.Fire | AT.Cold | AT.Lightning | AT.Elemental;
        float chance = (critChance + stats.GetTotalAdded(SP.CriticalChance, tags, 0, 0, false))
            * (1f + stats.GetTotalIncreased(SP.CriticalChance, tags, 0, 0));
        float multiplier = critMultiplier + stats.GetTotalAdded(SP.CriticalMultiplier, tags, 0, 0, false);
        if (float.IsFinite(chance)) critChance = Math.Clamp(chance, 0f, 1f);
        if (float.IsFinite(multiplier)) critMultiplier = Math.Max(1f, multiplier);
        if (!logged)
            Main.logger_instance?.Msg("Gaspar’s Divergence explosion: critical chance " + critChance + ", multiplier " + critMultiplier);
    }
}
