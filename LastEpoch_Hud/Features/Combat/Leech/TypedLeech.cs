using System;
using HarmonyLib;
using Il2Cpp;
using UnityEngine;
using LastEpoch_Hud.Scripts.Core.Abomination;
using LastEpoch_Hud.Scripts.Core.Heorot;
using LastEpoch_Hud.Scripts.Core.Lagon;
using LastEpoch_Hud.Scripts.Core.Leech;
using LastEpoch_Hud.Scripts.Core.Rahyeh;
using LastEpoch_Hud.Scripts;
using LastEpoch_Hud.Scripts.Mods.Character.Abomination;
using LastEpoch_Hud.Scripts.Mods.Character.Gaspar;
using LastEpoch_Hud.Scripts.Mods.Character.Lagon;
using LastEpoch_Hud.Scripts.Mods.Character.Rahyeh;
using LastEpoch_Hud.Scripts.Mods.Character.Uhkeiros;
using LastEpoch_Hud.Scripts.Mods.Character.Volcanic;

namespace LastEpoch_Hud.Scripts.Mods.Character.Leech;

/// <summary>
/// Leech of one damage type only (Fire, Physical or Necrotic as Health, Lightning as Ward). The game’s own HealthLeech
/// stat cannot do this: its tags pick which skills leech, and those leech from all of their damage. Only hits count, not
/// damage over time, and only what the enemy actually lost. Nothing arrives at once: Health is paid out over time by the
/// game’s leech tracker, and Ward, which the game has no tracker for, evenly over the same time by the mod.
/// </summary>
internal static class TypedLeech
{
    private static readonly int Fire = (int)DamageType.FIRE;
    private static readonly int Lightning = (int)DamageType.LIGHTNING;
    private static readonly int Physical = (int)DamageType.PHYSICAL;
    private static readonly int Necrotic = (int)DamageType.NECROTIC;
    private static int logged;

    // As long as the game’s own health leech takes.
    private const float WardSeconds = 3f;
    private static readonly GradualRecovery ward = new();
    private static Actor wardOwner;

    // What the enemy had before the damage, so that what it lost can be told after: defences and overkill are then out.
    [HarmonyPatch(typeof(ProtectionClass), nameof(ProtectionClass.ApplyDamage))]
    private static class Damage
    {
        private static void Prefix(ProtectionClass __instance, DamageStats __0, Actor __3, out float __state)
        {
            __state = -1f;
            try
            {
                if (__0 != null && __0.isHit && Wears(__3) && __instance.actor != __3) __state = Pool(__instance.actor);
            }
            catch (Exception ex) { ErrorLog.Report(ex, "Typed leech"); }
        }

        private static void Postfix(ProtectionClass __instance, DamageStats __0, Actor __3, float __state)
        {
            if (__state <= 0f) return;
            try { OnDamage(__0, __3, __state - Pool(__instance.actor)); }
            catch (Exception ex) { ErrorLog.Report(ex, "Typed leech"); }
        }
    }

    /// <summary>Pays out the Ward that is due this frame.</summary>
    internal static void Tick()
    {
        if (wardOwner.IsNullOrDestroyed() || wardOwner.health.IsNullOrDestroyed() || wardOwner.health.currentHealth <= 0
            || wardOwner.protection.IsNullOrDestroyed())
        {
            Reset();
            return;
        }
        float due = ward.Take(Time.deltaTime);
        if (due > 0) wardOwner.protection.GainWard(due);
    }

    internal static void Reset()
    {
        ward.Clear();
        wardOwner = null;
    }

    private static bool Wears(Actor attacker) =>
        // Damage the mod deals by itself never leeches.
        !GasparCombat.Exploding && !UhkeirosCombat.Bursting && !attacker.IsNullOrDestroyed() && !attacker.health.IsNullOrDestroyed()
        && (RahyehBuffs.IsActive(attacker, RahyehBuffKind.Glory)
            || AbominationBuffs.IsActive(attacker, AbominationBuffKind.Convulsion)
            || VolcanicBuffs.IsActive(attacker, VolcanicBuffKind.Hunger)
            || LagonBuffs.IsActive(attacker, LagonBuffKind.Conduit));

    // Health and Ward together, never below nothing.
    private static float Pool(Actor enemy) =>
        enemy.IsNullOrDestroyed() || enemy.health.IsNullOrDestroyed() ? -1f
            : Math.Max(0f, enemy.health.currentHealth) + (enemy.protection.IsNullOrDestroyed() ? 0f : Math.Max(0f, enemy.protection.CurrentWard));

    // The damage lost is shared among the types in the proportions they were dealt in.
    private static void OnDamage(DamageStats damage, Actor attacker, float lost)
    {
        if (damage?.damage == null || !(lost > 0f) || !float.IsFinite(lost)) return;
        float total = 0f;
        for (int type = 0; type < damage.damage.Length; type++) total += Of(damage, type);
        if (total <= 0f) return;
        float health = 0f;
        if (RahyehBuffs.IsActive(attacker, RahyehBuffKind.Glory)) health += Of(damage, Fire) * RahyehValues.FireLeech;
        if (AbominationBuffs.IsActive(attacker, AbominationBuffKind.Convulsion))
            health += Of(damage, Physical) * AbominationValues.PhysicalLeech;
        if (VolcanicBuffs.IsActive(attacker, VolcanicBuffKind.Hunger)) health += Of(damage, Necrotic) * VolcanicValues.NecroticLeech;
        health *= lost / total;
        if (LagonBuffs.IsActive(attacker, LagonBuffKind.Conduit) && !attacker.protection.IsNullOrDestroyed())
        {
            if (wardOwner != attacker) ward.Clear();
            wardOwner = attacker;
            ward.Add(LagonValues.LeechedWard(Of(damage, Lightning) * lost / total), WardSeconds);
        }
        if (!(health > 0) || !float.IsFinite(health)) return;
        var tracker = attacker.gameObject.GetComponent<LeechTracker>();
        if (tracker.IsNullOrDestroyed()) return;
        tracker.AddLifeLeech(health);
        if (logged < 6)
        {
            logged++;
            Main.logger_instance?.Msg("Typed leech: " + total + " dealt, " + lost + " lost by the enemy, " + health + " Health to leech.");
        }
    }

    private static float Of(DamageStats damage, int type)
    {
        float amount = type < damage.damage.Length ? damage.damage[type] : 0f;
        return float.IsFinite(amount) && amount > 0 ? amount : 0f;
    }
}
