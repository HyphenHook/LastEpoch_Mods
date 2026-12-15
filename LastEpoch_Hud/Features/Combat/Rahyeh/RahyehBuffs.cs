using System;
using System.Collections.Generic;
using Il2Cpp;
using LastEpoch_Hud.Scripts.Core.Rahyeh;
using LastEpoch_Hud.Scripts.Mods.Character.Buffs;
using LastEpoch_Hud.Scripts.Mods.Character.Heorot;
using LastEpoch_Hud.Scripts.Mods.Character.Uhkeiros;
using UnityEngine;

namespace LastEpoch_Hud.Scripts.Mods.Character.Rahyeh;

internal enum RahyehBuffKind { Sunfall, Glory, Sky }

/// <summary>
/// The statuses of Heart of Solarum, registered as native positive statuses (175–177). Their stats come from
/// RahyehStats.csv; the Solar Ground is in <see cref="SunfallGround" />, the leech and the Ignite on attackers in
/// <see cref="RahyehCombat" />.
/// </summary>
internal static class RahyehBuffs
{
    // What Solar Ground does is explained on the item's Alt tooltip only; the buff's hover just says it is dropped.
    private const string GroundDetail = "Solar Ground ";
    private static readonly NativeBuffSet set = new(new NativeBuffSetDefinition
    {
        Key = "Rahyeh",
        FirstId = 175,
        Buffs = new[] { "Sunfall", "Glory", "Sky" },
        DisplayNames = new[] { "Rahyeh’s Sunfall", "Rahyeh’s Glory", "Rahyeh’s Endless Sky" },
        Icons = new[] { "rahyeh_sunfall", "rahyeh_glory", "rahyeh_sky" },
        StatsFile = "RahyehStats.csv",
        ValuesFile = "RahyehValues.csv",
        // One set is added to the game’s status list at a time; this one follows Uhkeiros’s.
        Ready = () => UhkeirosBuffs.Registered,
        SetValues = RahyehValues.Set,
        CustomLines = CustomLines,
        InHover = line => !line.StartsWith(GroundDetail, StringComparison.Ordinal),
    });

    internal static bool Registered => set.Registered;
    internal static void Tick() => set.Tick();
    internal static bool TryKind(int id, out RahyehBuffKind kind)
    {
        bool found = set.TryKind(id, out int index);
        kind = (RahyehBuffKind)index;
        return found;
    }

    internal static bool IsActive(Actor actor, RahyehBuffKind kind) => set.IsActive(actor, (int)kind);
    internal static float EffectOf(Actor actor, RahyehBuffKind kind) => set.EffectOf(actor, (int)kind);
    internal static string DescriptionFor(RahyehBuffKind kind) => set.DescriptionFor((int)kind);
    internal static bool TryDescription(Ailment ailment, out string text) => set.TryDescription(ailment, out text);
    internal static bool OwnsIcon(Sprite sprite) => set.OwnsIcon(sprite);
    internal static void ApplyIcon(BuffUIEntry entry) => set.ApplyIcon(entry);
    internal static void Apply(Actor actor, RahyehBuffKind kind, float duration) => set.Apply(actor, (int)kind, duration);
    internal static void Remove(Actor actor, RahyehBuffKind kind) => set.Remove(actor, (int)kind);
    internal static string Inspect() => set.Inspect(Refs_Manager.player_actor);

    private static string Percent(float fraction) => HeorotBuffs.Number(fraction * 100f);

    // The lines no native stat can express. Their numbers come from RahyehValues.csv.
    private static IEnumerable<string> CustomLines(int index)
    {
        switch ((RahyehBuffKind)index)
        {
            case RahyehBuffKind.Sunfall:
                yield return "Drops Solar Ground as you move";
                yield return GroundDetail + "ignites enemies every " + HeorotBuffs.Number(RahyehValues.GroundIgniteInterval)
                    + " seconds, inflicts Solar Combustion and reduces Fire Resistance by " + Percent(RahyehValues.CombustionResistance) + "%";
                break;
            case RahyehBuffKind.Glory:
                yield return Percent(RahyehValues.FireLeech) + "% of Fire Damage is Leeched as Health";
                break;
            case RahyehBuffKind.Sky:
                yield return Percent(RahyehValues.IgniteAttackersChance) + "% chance to Ignite attackers for "
                    + HeorotBuffs.Number(RahyehValues.IgniteDamagePerResistance) + " Fire damage per 1% uncapped Fire Resistance.";
                break;
        }
    }
}
