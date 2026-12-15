using System.Collections.Generic;
using Il2Cpp;
using LastEpoch_Hud.Scripts.Core.Gaspar;
using LastEpoch_Hud.Scripts.Mods.Character.Buffs;
using LastEpoch_Hud.Scripts.Mods.Character.Heorot;
using LastEpoch_Hud.Scripts.Mods.Character.Lagon;
using UnityEngine;

namespace LastEpoch_Hud.Scripts.Mods.Character.Gaspar;

internal enum GasparBuffKind { TrinityFire, TrinityCold, TrinityLightning, Divergence, Convergence }

/// <summary>
/// The statuses of Gaspar’s Core, registered as native positive statuses (161–165). Gaspar’s Trinity is three of them, one
/// per element, of which one is worn at a time. Their stats come from GasparStats.csv; the lines no native stat can express
/// are in <see cref="GasparCombat" /> and <see cref="GasparAura" />.
/// </summary>
internal static class GasparBuffs
{
    private static readonly NativeBuffSet set = new(new NativeBuffSetDefinition
    {
        Key = "Gaspar",
        FirstId = 161,
        Buffs = new[] { "TrinityFire", "TrinityCold", "TrinityLightning", "Divergence", "Convergence" },
        DisplayNames = new[] { "Gaspar’s Trinity - Fire", "Gaspar’s Trinity - Cold", "Gaspar’s Trinity - Lightning", "Gaspar’s Divergence", "Gaspar’s Convergence" },
        Icons = new[] { "gaspar_trinity_fire", "gaspar_trinity_cold", "gaspar_trinity_lightning", "gaspar_divergence", "gaspar_convergence" },
        StatsFile = "GasparStats.csv",
        ValuesFile = "GasparValues.csv",
        // One set is added to the game’s status list at a time; this one follows Lagon’s.
        Ready = () => LagonBuffs.Registered,
        SetValues = GasparValues.Set,
        CustomLines = CustomLines,
    });

    internal static bool Registered => set.Registered;
    internal static void Tick() => set.Tick();
    internal static bool TryKind(int id, out GasparBuffKind kind)
    {
        bool found = set.TryKind(id, out int index);
        kind = (GasparBuffKind)index;
        return found;
    }

    internal static bool IsActive(Actor actor, GasparBuffKind kind) => set.IsActive(actor, (int)kind);
    internal static string DescriptionFor(GasparBuffKind kind) => set.DescriptionFor((int)kind);
    internal static bool TryDescription(Ailment ailment, out string text) => set.TryDescription(ailment, out text);
    internal static bool OwnsIcon(Sprite sprite) => set.OwnsIcon(sprite);
    internal static void ApplyIcon(BuffUIEntry entry) => set.ApplyIcon(entry);
    internal static void Apply(Actor actor, GasparBuffKind kind, float duration) => set.Apply(actor, (int)kind, duration);
    internal static void Remove(Actor actor, GasparBuffKind kind) => set.Remove(actor, (int)kind);
    internal static string Inspect() => set.Inspect(Refs_Manager.player_actor);

    private static string Percent(float fraction) => HeorotBuffs.Number(fraction * 100f);

    // The lines no native stat can express. Their numbers come from GasparValues.csv.
    private static IEnumerable<string> CustomLines(int index)
    {
        switch ((GasparBuffKind)index)
        {
            case GasparBuffKind.TrinityFire:
            case GasparBuffKind.TrinityCold:
            case GasparBuffKind.TrinityLightning:
                yield return "Every " + HeorotBuffs.Number(GasparValues.TrinityInterval) + " seconds, gain the power of one of three elements";
                break;
            case GasparBuffKind.Divergence:
                yield return "Ignited, Chilled and Shocked enemies you kill explode for a percentage of their Health";
                break;
            case GasparBuffKind.Convergence:
                yield return "Gain " + HeorotBuffs.Number(GasparValues.BarrierPerLevel) + " Elemental Barrier per level that absorbs elemental damage";
                yield return "Recharges after " + HeorotBuffs.Number(GasparValues.BarrierDelay) + " seconds without an elemental hit";
                yield return "Nearby enemies have -" + Percent(GasparValues.AuraResistance) + "% Elemental Resistance";
                break;
        }
    }
}
