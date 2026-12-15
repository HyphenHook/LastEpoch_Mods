using System.Collections.Generic;
using Il2Cpp;
using LastEpoch_Hud.Scripts.Core.Argentus;
using LastEpoch_Hud.Scripts.Mods.Character.Buffs;
using LastEpoch_Hud.Scripts.Mods.Character.Heorot;
using LastEpoch_Hud.Scripts.Mods.Character.Rahyeh;
using UnityEngine;

namespace LastEpoch_Hud.Scripts.Mods.Character.Argentus;

internal enum ArgentusBuffKind { Solarum, Heorot, Osprix }

/// <summary>
/// The statuses of Devoted Eclipse, registered as native positive statuses (178–180). Their stats come from
/// ArgentusStats.csv; the extra damage from Physical is in <see cref="ExtraDamage.ExtraDamageOnBuild" />.
/// </summary>
internal static class ArgentusBuffs
{
    private static readonly NativeBuffSet set = new(new NativeBuffSetDefinition
    {
        Key = "Argentus",
        FirstId = 178,
        Buffs = new[] { "Solarum", "Heorot", "Osprix" },
        DisplayNames = new[] { "Power of Solarum", "Fragment of Heorot", "Arrogance of Osprix" },
        Icons = new[] { "argentus_solarum", "argentus_heorot", "argentus_osprix" },
        StatsFile = "ArgentusStats.csv",
        ValuesFile = "ArgentusValues.csv",
        // One set is added to the game’s status list at a time; this one follows Rahyeh’s.
        Ready = () => RahyehBuffs.Registered,
        SetValues = ArgentusValues.Set,
        CustomLines = CustomLines,
    });

    internal static bool Registered => set.Registered;
    internal static void Tick() => set.Tick();
    internal static bool TryKind(int id, out ArgentusBuffKind kind)
    {
        bool found = set.TryKind(id, out int index);
        kind = (ArgentusBuffKind)index;
        return found;
    }

    internal static bool IsActive(Actor actor, ArgentusBuffKind kind) => set.IsActive(actor, (int)kind);
    internal static float EffectOf(Actor actor, ArgentusBuffKind kind) => set.EffectOf(actor, (int)kind);
    internal static string DescriptionFor(ArgentusBuffKind kind) => set.DescriptionFor((int)kind);
    internal static bool TryDescription(Ailment ailment, out string text) => set.TryDescription(ailment, out text);
    internal static bool OwnsIcon(Sprite sprite) => set.OwnsIcon(sprite);
    internal static void ApplyIcon(BuffUIEntry entry) => set.ApplyIcon(entry);
    internal static void Apply(Actor actor, ArgentusBuffKind kind, float duration) => set.Apply(actor, (int)kind, duration);
    internal static void Remove(Actor actor, ArgentusBuffKind kind) => set.Remove(actor, (int)kind);
    internal static string Inspect() => set.Inspect(Refs_Manager.player_actor);

    // The lines no native stat can express. Their numbers come from ArgentusValues.csv.
    private static IEnumerable<string> CustomLines(int index)
    {
        if ((ArgentusBuffKind)index == ArgentusBuffKind.Solarum)
            yield return "Gain " + HeorotBuffs.Number(ArgentusValues.PhysicalAsExtraFire * 100f) + "% of Physical Damage as extra Fire Damage";
        else if ((ArgentusBuffKind)index == ArgentusBuffKind.Heorot)
            yield return "Gain " + HeorotBuffs.Number(ArgentusValues.PhysicalAsExtraCold * 100f) + "% of Physical Damage as extra Cold Damage";
    }
}
