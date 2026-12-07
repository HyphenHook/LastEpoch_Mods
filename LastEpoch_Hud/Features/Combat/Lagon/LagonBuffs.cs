using System;
using System.Collections.Generic;
using Il2Cpp;
using LastEpoch_Hud.Scripts.Core.Lagon;
using LastEpoch_Hud.Scripts.Mods.Character.Buffs;
using LastEpoch_Hud.Scripts.Mods.Character.Frenzy;
using LastEpoch_Hud.Scripts.Mods.Character.Heorot;
using UnityEngine;

namespace LastEpoch_Hud.Scripts.Mods.Character.Lagon;

internal enum LagonBuffKind { Tempest, Conduit, Grounding }

/// <summary>
/// The three buffs of Lagon’s Core, registered as native positive statuses (158–160). Their flat, chance and resistance stats
/// come from LagonStats.csv; the lines no native stat can express are in <see cref="LagonCombat" />.
/// </summary>
internal static class LagonBuffs
{
    private static readonly NativeBuffSet set = new(new NativeBuffSetDefinition
    {
        Key = "Lagon",
        FirstId = 158,
        Buffs = new[] { "Tempest", "Conduit", "Grounding" },
        DisplayNames = new[] { "Lagon’s Tempest", "Lagon’s Conduit", "Lagon’s Grounding" },
        Icons = new[] { "lagon_tempest", "lagon_conduit", "lagon_grounding" },
        StatsFile = "LagonStats.csv",
        ValuesFile = "LagonValues.csv",
        // Frenzy’s status is registered last of the earlier sets (Heorot, Volcanic, Frenzy), so this one follows it.
        Ready = () => FrenzyCharges.Registered,
        SetValues = LagonValues.Set,
        CustomLines = CustomLines,
    });

    internal static bool Registered => set.Registered;
    internal static void Tick() => set.Tick();
    internal static AilmentID Id(LagonBuffKind kind) => set.Id((int)kind);
    internal static bool TryKind(int id, out LagonBuffKind kind)
    {
        bool found = set.TryKind(id, out int index);
        kind = (LagonBuffKind)index;
        return found;
    }

    internal static bool IsActive(Actor actor, LagonBuffKind kind) => set.IsActive(actor, (int)kind);
    internal static string DescriptionFor(LagonBuffKind kind) => set.DescriptionFor((int)kind);
    internal static bool TryDescription(Ailment ailment, out string text) => set.TryDescription(ailment, out text);
    internal static bool OwnsIcon(Sprite sprite) => set.OwnsIcon(sprite);
    internal static void ApplyIcon(BuffUIEntry entry) => set.ApplyIcon(entry);
    internal static float EffectOf(Actor actor, LagonBuffKind kind) => set.EffectOf(actor, (int)kind);
    internal static void Apply(Actor actor, LagonBuffKind kind, float duration) => set.Apply(actor, (int)kind, duration);
    internal static void Remove(Actor actor, LagonBuffKind kind) => set.Remove(actor, (int)kind);
    internal static string Inspect() => set.Inspect(Refs_Manager.player_actor);

    private static string Percent(float fraction) => HeorotBuffs.Number(fraction * 100f);

    // The lines no native stat can express. Their numbers come from LagonValues.csv.
    private static IEnumerable<string> CustomLines(int index)
    {
        switch ((LagonBuffKind)index)
        {
            case LagonBuffKind.Tempest:
                yield return "Hits against enemies at maximum Shock stacks echo " + Percent(LagonValues.EchoShare) + "% of their base damage.";
                break;
            case LagonBuffKind.Conduit:
                yield return "Every " + HeorotBuffs.Number(LagonValues.CriticalVulnerabilityInterval) + " seconds, apply Critical Vulnerability to enemies within "
                    + HeorotBuffs.Number(LagonValues.CriticalVulnerabilityRange) + " metres.";
                yield return Percent(LagonValues.LeechedWardShare) + "% of Lightning damage dealt is leeched as Ward.";
                break;
            case LagonBuffKind.Grounding:
                yield return "Gain " + HeorotBuffs.Number(LagonValues.WardPerResistance) + " Ward per 1% uncapped Lightning Resistance when you are hit by Lightning damage ("
                    + HeorotBuffs.Number(LagonValues.WardCooldown) + " second cooldown).";
                break;
        }
    }
}
