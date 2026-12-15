using System.Collections.Generic;
using Il2Cpp;
using LastEpoch_Hud.Scripts.Core.Abomination;
using LastEpoch_Hud.Scripts.Mods.Character.Buffs;
using LastEpoch_Hud.Scripts.Mods.Character.Gaspar;
using LastEpoch_Hud.Scripts.Mods.Character.Heorot;
using UnityEngine;

namespace LastEpoch_Hud.Scripts.Mods.Character.Abomination;

internal enum AbominationBuffKind { Amalgamation, Assimilation, Convulsion }

/// <summary>
/// The statuses of Amalgamated Soulstone, registered as native positive statuses (167–169; 166 is Gaspar’s curse). Their stats come from
/// AbominationStats.csv; Thorns from maximum Health and the character’s size are in <see cref="AbominationEffects" />.
/// </summary>
internal static class AbominationBuffs
{
    private static readonly NativeBuffSet set = new(new NativeBuffSetDefinition
    {
        Key = "Abomination",
        FirstId = 167,
        Buffs = new[] { "Amalgamation", "Assimilation", "Convulsion" },
        DisplayNames = new[] { "Amalgamation of Flesh", "Assimilation of Strength", "Abomination’s Convulsion" },
        Icons = new[] { "abomination_amalgamation", "abomination_assimilation", "abomination_convulsion" },
        StatsFile = "AbominationStats.csv",
        ValuesFile = "AbominationValues.csv",
        // One set is added to the game’s status list at a time; this one follows Gaspar’s.
        Ready = () => GasparBuffs.Registered,
        SetValues = AbominationValues.Set,
        CustomLines = CustomLines,
    });

    internal static bool Registered => set.Registered;
    internal static void Tick() => set.Tick();
    internal static bool TryKind(int id, out AbominationBuffKind kind)
    {
        bool found = set.TryKind(id, out int index);
        kind = (AbominationBuffKind)index;
        return found;
    }

    internal static bool IsActive(Actor actor, AbominationBuffKind kind) => set.IsActive(actor, (int)kind);
    internal static string DescriptionFor(AbominationBuffKind kind) => set.DescriptionFor((int)kind);
    internal static bool TryDescription(Ailment ailment, out string text) => set.TryDescription(ailment, out text);
    internal static bool OwnsIcon(Sprite sprite) => set.OwnsIcon(sprite);
    internal static void ApplyIcon(BuffUIEntry entry) => set.ApplyIcon(entry);
    internal static void Apply(Actor actor, AbominationBuffKind kind, float duration) => set.Apply(actor, (int)kind, duration);
    internal static void Remove(Actor actor, AbominationBuffKind kind) => set.Remove(actor, (int)kind);
    internal static string Inspect() => set.Inspect(Refs_Manager.player_actor) + "\n" + AbominationEffects.Inspect();

    private static string Percent(float fraction) => HeorotBuffs.Number(fraction * 100f);

    // The lines no native stat can express. Their numbers come from AbominationValues.csv.
    private static IEnumerable<string> CustomLines(int index)
    {
        switch ((AbominationBuffKind)index)
        {
            case AbominationBuffKind.Amalgamation:
                yield return "Gain " + Percent(AbominationValues.ThornsHealthShare) + "% of your maximum Health as Thorns";
                break;
            case AbominationBuffKind.Assimilation:
                yield return Percent(AbominationValues.CharacterSize) + "% increased Character Size";
                break;
            case AbominationBuffKind.Convulsion:
                yield return Percent(AbominationValues.PhysicalLeech) + "% of Physical Damage is Leeched as Health";
                break;
        }
    }
}
