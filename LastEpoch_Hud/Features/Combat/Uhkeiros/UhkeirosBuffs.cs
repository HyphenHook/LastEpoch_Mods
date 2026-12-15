using System.Collections.Generic;
using Il2Cpp;
using LastEpoch_Hud.Scripts.Core.Uhkeiros;
using LastEpoch_Hud.Scripts.Mods.Character.Abomination;
using LastEpoch_Hud.Scripts.Mods.Character.Buffs;
using LastEpoch_Hud.Scripts.Mods.Character.Heorot;
using UnityEngine;

namespace LastEpoch_Hud.Scripts.Mods.Character.Uhkeiros;

internal enum UhkeirosBuffKind { Blight, Harvest, Undeath }

/// <summary>
/// The statuses of Fossilized Marrow of Uhkeiros, registered as native positive statuses (171–173; 174 is Soulpin). Their
/// stats come from UhkeirosStats.csv; Soulpin, the extra minions and the healing are in <see cref="UhkeirosCombat" /> and
/// <see cref="UhkeirosMinions" />.
/// </summary>
internal static class UhkeirosBuffs
{
    private static readonly NativeBuffSet set = new(new NativeBuffSetDefinition
    {
        Key = "Uhkeiros",
        FirstId = 171,
        Buffs = new[] { "Blight", "Harvest", "Undeath" },
        DisplayNames = new[] { "Uhkeiros’s Blight", "Uhkeiros’s Harvest", "Uhkeiros’s Undeath" },
        Icons = new[] { "uhkeiros_blight", "uhkeiros_harvest", "uhkeiros_undeath" },
        StatsFile = "UhkeirosStats.csv",
        ValuesFile = "UhkeirosValues.csv",
        // One set is added to the game’s status list at a time; this one follows the Abomination’s.
        Ready = () => AbominationBuffs.Registered,
        SetValues = UhkeirosValues.Set,
        CustomLines = CustomLines,
    });

    internal static bool Registered => set.Registered;
    internal static void Tick() => set.Tick();
    internal static bool TryKind(int id, out UhkeirosBuffKind kind)
    {
        bool found = set.TryKind(id, out int index);
        kind = (UhkeirosBuffKind)index;
        return found;
    }

    internal static bool IsActive(Actor actor, UhkeirosBuffKind kind) => set.IsActive(actor, (int)kind);
    internal static string DescriptionFor(UhkeirosBuffKind kind) => set.DescriptionFor((int)kind);
    internal static bool TryDescription(Ailment ailment, out string text) => set.TryDescription(ailment, out text);
    internal static bool OwnsIcon(Sprite sprite) => set.OwnsIcon(sprite);
    internal static void ApplyIcon(BuffUIEntry entry) => set.ApplyIcon(entry);
    internal static void Apply(Actor actor, UhkeirosBuffKind kind, float duration) => set.Apply(actor, (int)kind, duration);
    internal static void Remove(Actor actor, UhkeirosBuffKind kind) => set.Remove(actor, (int)kind);
    internal static string Inspect() => set.Inspect(Refs_Manager.player_actor) + "\n" + UhkeirosCombat.Inspect();

    private static string Percent(float fraction) => HeorotBuffs.Number(fraction * 100f);

    // The lines no native stat can express. Their numbers come from UhkeirosValues.csv.
    private static IEnumerable<string> CustomLines(int index)
    {
        switch ((UhkeirosBuffKind)index)
        {
            case UhkeirosBuffKind.Blight:
                yield return "Hits inflict Soulpin";
                break;
            case UhkeirosBuffKind.Harvest:
                yield return "+" + UhkeirosValues.ExtraMinions + " maximum Minions";
                yield return "+" + UhkeirosValues.ExtraTotems + " maximum Totems";
                break;
            case UhkeirosBuffKind.Undeath:
                yield return "Kills restore " + Percent(UhkeirosValues.KillHealShare) + "% of your maximum Health";
                break;
        }
    }
}
