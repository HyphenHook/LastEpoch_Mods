using System;
using System.Collections.Generic;
using HarmonyLib;
using Il2Cpp;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using LastEpoch_Hud.Scripts.Core.Rahyeh;
using LastEpoch_Hud.Scripts.Mods.Character.Heorot;
using UnityEngine;

namespace LastEpoch_Hud.Scripts.Mods.Character.Rahyeh;

/// <summary>Rahyeh’s Endless Sky’s Ignite on attackers, and where the wearer’s hits land under Rahyeh’s Glory.</summary>
internal static class RahyehCombat
{
    private static readonly int FireIndex = (int)DamageType.FIRE;
    private const int MaxBurstsWaiting = 24;
    private static readonly System.Random random = new();
    private static int logged;

    /// <summary>Places where a burst of solar fire is to be drawn. The overlay drains it.</summary>
    internal static readonly List<Vector3> Bursts = new();

    internal static void Burst(Vector3 position)
    {
        if (Bursts.Count < MaxBurstsWaiting) Bursts.Add(position);
    }

    /// <summary>Where hits have just landed under Rahyeh’s Glory. The overlay drains it.</summary>
    internal static readonly List<Vector3> Strikes = new();
    // A fast attacker hits the same enemy many times a second; one effect in this time is enough to see.
    private const float StrikeGap = .15f;
    private static readonly Dictionary<IntPtr, float> struckAt = new();

    [HarmonyPatch(typeof(AilmentReceiver), nameof(AilmentReceiver.whenHit))]
    private static class GoldenStrikes
    {
        private static void Postfix(AilmentReceiver __instance, Actor __1)
        {
            var player = Refs_Manager.player_actor;
            var enemy = __instance.actor;
            if (player.IsNullOrDestroyed() || __1.IsNullOrDestroyed() || __1 != player || enemy.IsNullOrDestroyed()
                || enemy == player || enemy.IsMinionOfPlayer() || !RahyehBuffs.IsActive(player, RahyehBuffKind.Glory)) return;
            if (struckAt.TryGetValue(enemy.Pointer, out float last) && Time.time - last < StrikeGap) return;
            if (struckAt.Count > 256) struckAt.Clear();
            struckAt[enemy.Pointer] = Time.time;
            if (Strikes.Count < MaxBurstsWaiting) Strikes.Add(enemy.position());
        }
    }

    // Whoever hits the wearer may be set alight. The game has no Ignite counterpart of its Chill retaliation.
    [HarmonyPatch(typeof(AilmentReceiver), nameof(AilmentReceiver.whenHit))]
    private static class IgniteAttackers
    {
        private static void Postfix(AilmentReceiver __instance, Actor __1)
        {
            var wearer = __instance.actor;
            if (wearer.IsNullOrDestroyed() || __1.IsNullOrDestroyed() || __1 == wearer || __1.ailmentReceiver.IsNullOrDestroyed()
                || !RahyehBuffs.IsActive(wearer, RahyehBuffKind.Sky)) return;
            float chance = RahyehValues.IgniteAttackersChance * (1f + RahyehBuffs.EffectOf(wearer, RahyehBuffKind.Sky));
            int stacks = RahyehValues.IgniteStacks(chance, random.NextDouble());
            if (stacks <= 0) return;
            Burst(__1.position());
            // The burn deals Fire damage in proportion to the wearer's UNCAPPED Fire Resistance (every point of it, above the
            // game's cap too), so it needs a damage record of its own.
            float resistance = HeorotCombat.UncappedFireResistance(wearer);
            float damage = RahyehValues.IgniteDamage(resistance);
            try
            {
                var definition = AilmentList.getAilment(AilmentID.Ignite);
                if (damage > 0 && !definition.IsNullOrDestroyed())
                {
                    var record = new DamageStats();
                    var amounts = new float[7];
                    amounts[FireIndex] = damage;
                    record.damage = new Il2CppStructArray<float>(amounts);
                    record.baseDamageTypeTags = AT.Fire;
                    __1.ailmentReceiver.ApplyAilmentWithDamageStats(definition, wearer, null, null, null, record,
                        wearer.GetAlignment(), UseType.AilmentProc, stacks, 0f, 0f, 0f, false, 0f);
                    if (logged++ < 5)
                        Main.logger_instance?.Msg("Rahyeh’s Endless Sky: ignited " + __1.gameObject.name + " with " + stacks
                            + " stack(s) of " + damage + " Fire damage (Fire Resistance " + resistance + ").");
                    return;
                }
            }
            catch (Exception ex)
            {
                if (logged++ < 5) Main.logger_instance?.Warning("Rahyeh’s Endless Sky: Ignite with damage failed (" + ex.Message + "); using a plain Ignite.");
            }
            __1.ailmentReceiver.ApplyStacksOfAilment(stacks, AilmentID.Ignite, wearer, 0f, 0f, false);
        }
    }
}
