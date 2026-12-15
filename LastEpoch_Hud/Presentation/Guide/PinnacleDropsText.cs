using System;
using System.Collections.Generic;
using System.Linq;
using Il2Cpp;
using LastEpoch_Hud.Scripts.Core.Abomination;
using LastEpoch_Hud.Scripts.Core.Gaspar;
using LastEpoch_Hud.Scripts.Core.Heorot;
using LastEpoch_Hud.Scripts.Core.Lagon;
using LastEpoch_Hud.Scripts.Core.Argentus;
using LastEpoch_Hud.Scripts.Core.Rahyeh;
using LastEpoch_Hud.Scripts.Core.Uhkeiros;
using LastEpoch_Hud.Scripts.Core.Volcanic;
using LastEpoch_Hud.Scripts.Mods.Character.Abomination;
using LastEpoch_Hud.Scripts.Mods.Character.Gaspar;
using LastEpoch_Hud.Scripts.Mods.Character.Heorot;
using LastEpoch_Hud.Scripts.Mods.Character.Lagon;
using LastEpoch_Hud.Scripts.Mods.Character.Argentus;
using LastEpoch_Hud.Scripts.Mods.Character.Rahyeh;
using LastEpoch_Hud.Scripts.Mods.Character.Uhkeiros;
using LastEpoch_Hud.Scripts.Mods.Character.Volcanic;

namespace LastEpoch_Hud.Presentation.Guide;

/// <summary>
/// What the in-game guide says about each boss drop. Stat lines are the items' own (from the CSV files) and every number in
/// the explanations is read from the same values the mechanics use, so editing a CSV file and rebuilding updates the guide.
/// </summary>
internal static class PinnacleDropsText
{
    internal sealed class Entry
    {
        internal Entry(string title, List<string> paragraphs)
        {
            Title = title;
            Paragraphs = paragraphs;
        }

        internal string Title { get; }
        internal List<string> Paragraphs { get; }
    }

    private static string N(float value) => HeorotBuffs.Number(value);
    private static string P(float fraction) => HeorotBuffs.Number(fraction * 100f);

    private static string Heading(string text) => "<color=#E0B45A><b>" + text + "</b></color>";

    private static string Buff(string name, string statLines, params string[] how)
    {
        string text = Heading(name) + "\n" + (statLines ?? "Loading");
        return how.Length == 0 ? text : text + "\n\n<color=#99B0FF>How it works</color>\n" + string.Join("\n", how.Select(line => "• " + line));
    }

    private static string Drop(string source, double chance, double[] weights, bool scaled)
    {
        double total = Math.Max(1e-9, weights.Sum());
        return Heading("How to get it") + "\nDrops from " + source + " while playing offline"
            + "\nBase drop chance " + N((float)(chance * 100)) + "%" + (scaled ? ", adjusted by the game's boss drop scaling" : "")
            + "\nOne buff " + N((float)(weights[0] / total * 100)) + "%, two buffs " + N((float)(weights[1] / total * 100))
            + "%, all three " + N((float)(weights[2] / total * 100)) + "%"
            + "\nIt is a Jewel. Its buffs last as long as you wear it, and two of the same buff do not stack";
    }

    internal static List<Entry> Build() => new()
    {
        new(HeorotCoreRules.Name, new()
        {
            Drop("Heorot at the end of an Empowered level 100 The Age of Winter monolith",
                HeorotCoreRules.DropChance, HeorotCoreRules.VariantWeights, true),
            Buff("Heorot’s Power", HeorotBuffs.DescriptionFor(HeorotBuffKind.Power),
                "Each stack of Chill on the enemy you hit adds " + P(HeorotRules.IncreasedColdPerChill) + "% increased Cold Damage to that hit"),
            Buff("Heorot’s Energy", HeorotBuffs.DescriptionFor(HeorotBuffKind.Energy),
                "Chance over 100% always inflicts one stack, with the rest as the chance of another"),
            Buff("Heorot’s Defence", HeorotBuffs.DescriptionFor(HeorotBuffKind.Defence),
                "Enemies that hit you can be Chilled",
                "Your Chill can stack " + HeorotRules.AdditionalChillStacks + " times higher than normal, which also raises Heorot’s Power"),
        }),
        new(VolcanicCoreRules.Name, new()
        {
            Drop("the Immortal Shamans at the end of an Empowered level 100 Spirits of Fire monolith, once all three are dead",
                VolcanicCoreRules.DropChance, VolcanicCoreRules.VariantWeights, true),
            Buff("Bhuldar’s Anger", VolcanicBuffs.DescriptionFor(VolcanicBuffKind.Wrath),
                "Any of your hits can inflict either one"),
            Buff("Logi’s Hunger", VolcanicBuffs.DescriptionFor(VolcanicBuffKind.Hunger)),
            Buff("Herkir’s Vessel", VolcanicBuffs.DescriptionFor(VolcanicBuffKind.Vessel),
                "An enemy needs both Damned and Ignite, and is given one stack every " + N(VolcanicValues.WitchfireInterval) + " seconds",
                "Witchfire deals Fire and Necrotic damage over time. The extra stack applies only while you wear this"),
        }),
        new(LagonCoreRules.Name, new()
        {
            Drop("Lagon at the end of an Empowered level 100 Ending the Storm monolith",
                LagonCoreRules.DropChance, LagonCoreRules.VariantWeights, true),
            Buff("Lagon’s Tempest", LagonBuffs.DescriptionFor(LagonBuffKind.Tempest),
                "Hitting an enemy that already has the most Shock stacks it can hold lands the hit a second time shortly after",
                "The echo deals " + P(LagonValues.EchoShare) + "% of the damage and can critically strike. An echo never echoes again"),
            Buff("Lagon’s Conduit", LagonBuffs.DescriptionFor(LagonBuffKind.Conduit),
                "Every " + N(LagonValues.CriticalVulnerabilityInterval) + " seconds, each enemy within " + N(LagonValues.CriticalVulnerabilityRange)
                    + " metres gains one stack of Critical Vulnerability, up to the game’s limit",
                P(LagonValues.LeechedWardShare) + "% of Lightning Damage is Leeched as Ward"),
            Buff("Lagon’s Grounding", LagonBuffs.DescriptionFor(LagonBuffKind.Grounding),
                "Being hit by Lightning damage grants " + N(LagonValues.WardPerResistance)
                    + " Ward for every 1% of Lightning Resistance you have, including resistance above the cap",
                "This can happen once every " + N(LagonValues.WardCooldown) + " seconds"),
        }),
        new(GasparCoreRules.Name, new()
        {
            Drop("the boss at the end of an Empowered level 100 The Last Ruin monolith",
                GasparCoreRules.DropChance, GasparCoreRules.VariantWeights, true),
            Buff("Gaspar’s Trinity", TrinityLines(),
                "One element is active at a time. A new one is picked at random every " + N(GasparValues.TrinityInterval)
                    + " seconds, and it can pick the same one again"),
            Buff("Gaspar’s Divergence", GasparBuffs.DescriptionFor(GasparBuffKind.Divergence),
                "Kill an enemy that is Ignited, Chilled and Shocked and it explodes, hitting enemies within " + N(GasparValues.ExplosionRadius) + " metres",
                "The explosion deals " + P(GasparValues.ExplosionHealthShare) + "% of the dead enemy’s maximum Health as each of Fire, Cold and Lightning damage",
                "It counts as your hit: your added and increased damage, critical strikes, penetration and ailment chances apply, but it gives no leech",
                "Explosions that kill can set off more explosions"),
            Buff("Gaspar’s Convergence", GasparBuffs.DescriptionFor(GasparBuffKind.Convergence),
                "The Elemental Barrier holds " + N(GasparValues.BarrierPerLevel) + " for each character level and takes Fire, Cold and Lightning damage, after your resistances",
                "It starts empty. After " + N(GasparValues.BarrierDelay) + " seconds without an elemental hit it refills over "
                    + N(GasparValues.BarrierRefillSeconds) + " seconds",
                "Enemies within " + N(GasparValues.AuraRange) + " metres lose " + P(GasparValues.AuraResistance)
                    + "% Fire, Cold and Lightning Resistance until they leave. It does not stack"),
        }),
        new(AmalgamatedSoulstoneRules.Name, new()
        {
            Drop("the Abomination at the end of an Empowered level 100 Fall of the Outcasts monolith",
                AmalgamatedSoulstoneRules.DropChance, AmalgamatedSoulstoneRules.VariantWeights, true),
            Buff("Amalgamation of Flesh", AbominationBuffs.DescriptionFor(AbominationBuffKind.Amalgamation),
                "Thorns follows your maximum Health and updates when it changes"),
            Buff("Assimilation of Strength", AbominationBuffs.DescriptionFor(AbominationBuffKind.Assimilation),
                "Your character grows by " + P(AbominationValues.CharacterSize) + "% and area skills cover a little more ground"),
            Buff("Abomination’s Convulsion", AbominationBuffs.DescriptionFor(AbominationBuffKind.Convulsion),
                "The extra damage applies to Physical hits against enemies that are Bleeding"),
        }),
        new(UhkeirosMarrowRules.Name, new()
        {
            Drop("Uhkeiros, the Emperor of Corpses, at the end of an Empowered level 100 Reign of Dragons monolith",
                UhkeirosMarrowRules.DropChance, UhkeirosMarrowRules.VariantWeights, true),
            Buff("Uhkeiros’s Blight", UhkeirosBuffs.DescriptionFor(UhkeirosBuffKind.Blight),
                "Each of your hits adds a stack of Soulpin. Stacks run out " + N(UhkeirosValues.SoulpinSeconds) + " seconds after the latest one",
                "After the bone pin strikes, that enemy takes no new stacks for " + N(UhkeirosValues.SoulpinCooldown) + " seconds",
                "At " + UhkeirosValues.SoulpinStacks + " stacks a bone pin strikes that enemy alone and the stacks are used up",
                "The burst deals " + HeorotBuffs.Number(UhkeirosValues.HealthSharePerStack * 100f) + "% of the enemy’s maximum Health per stack, plus your added Necrotic Damage",
                "Your damage bonuses, critical strikes and penetration raise it. It gives no leech and adds no Soulpin"),
            Buff("Uhkeiros’s Harvest", UhkeirosBuffs.DescriptionFor(UhkeirosBuffKind.Harvest),
                "Companions use your companion limit. Skeletons, skeleton mages, wraiths, bone golems and locusts each get the extra minions",
                "Thorn, Storm, Upheaval and Spriggan Healing totems get the extra totems. Vines are not raised"),
            Buff("Uhkeiros’s Undeath", UhkeirosBuffs.DescriptionFor(UhkeirosBuffKind.Undeath),
                "Healing happens on every enemy death while you wear it"),
        }),
        new(RahyehHeartRules.Name, new()
        {
            Drop("Rahyeh at the end of an Empowered level 100 The Black Sun monolith",
                RahyehHeartRules.DropChance, RahyehHeartRules.VariantWeights, true),
            Buff("Rahyeh’s Sunfall", RahyehBuffs.DescriptionFor(RahyehBuffKind.Sunfall),
                "Moving leaves a patch of Solar Ground about every " + N(RahyehValues.GroundSpacing) + " metres; a dash fills its path",
                "A patch burns for " + N(RahyehValues.GroundSeconds) + " seconds. At most " + RahyehValues.GroundMax
                    + " exist, and the oldest disappears first",
                "An enemy stepping on it is Ignited at once, then again every " + N(RahyehValues.GroundIgniteInterval) + " seconds while it stays",
                "Solar Combustion is a burn of its own, apart from Ignite: " + N(RahyehValues.CombustionDamage) + " Fire damage over "
                    + N(RahyehValues.CombustionSeconds) + " seconds, raised by your bonuses, and " + P(RahyehValues.CombustionResistance) + "% less Fire Resistance",
                "It is renewed while the enemy stands on the ground, and runs its full time after the enemy leaves"),
            Buff("Rahyeh’s Glory", RahyehBuffs.DescriptionFor(RahyehBuffKind.Glory),
                "Only your hits leech, and only the damage the enemy takes; the Health arrives over time"),
            Buff("Rahyeh’s Endless Sky", RahyehBuffs.DescriptionFor(RahyehBuffKind.Sky),
                "An enemy that hits you is Ignited",
                "That Ignite deals " + N(RahyehValues.IgniteDamagePerResistance)
                    + " Fire damage for every 1% of Fire Resistance you have, including resistance above the cap"),
        }),
        new(DevotedEclipseRules.Name, new()
        {
            Drop("God Hunter Argentus at the end of an Empowered level 100 The Stolen Lance monolith",
                DevotedEclipseRules.DropChance, DevotedEclipseRules.VariantWeights, true),
            Buff("Power of Solarum", ArgentusBuffs.DescriptionFor(ArgentusBuffKind.Solarum),
                "The extra Fire Damage is added to your hits on top of their Physical Damage, which stays as it was",
                "It is a share of your Physical Damage with all its bonuses, then raised by your Fire Damage bonuses. Damage over time gains nothing"),
            Buff("Fragment of Heorot", ArgentusBuffs.DescriptionFor(ArgentusBuffKind.Heorot),
                "The extra Cold Damage is added to your hits on top of their Physical Damage, which stays as it was",
                "It is a share of your Physical Damage with all its bonuses, then raised by your Cold Damage bonuses. Damage over time gains nothing"),
            Buff("Arrogance of Osprix", ArgentusBuffs.DescriptionFor(ArgentusBuffKind.Osprix)),
        }),
        new(EssenceOfTyrannyRules.Name, Essence()),
    };

    // The three elements of Trinity share their last line, which the explanation covers.
    private static string TrinityLines()
    {
        var parts = new List<string>();
        foreach (var (element, kind) in new[] { ("Fire", GasparBuffKind.TrinityFire), ("Cold", GasparBuffKind.TrinityCold), ("Lightning", GasparBuffKind.TrinityLightning) })
        {
            string description = GasparBuffs.DescriptionFor(kind);
            if (description == null) continue;
            var lines = description.Split('\n').Where(line => !line.StartsWith("Every ", StringComparison.Ordinal));
            parts.Add("<b>" + element + "</b>\n" + string.Join("\n", lines));
        }
        return parts.Count == 0 ? null : string.Join("\n", parts);
    }

    // Essence of Tyranny has no buffs: it rolls lines that build on Heorot's.
    private static List<string> Essence()
    {
        var paragraphs = new List<string>
        {
            Heading("How to get it") + "\nDrops from the Harbinger of an Empowered Heorot monolith while playing offline"
                + "\nDrop chance " + N((float)(EssenceOfTyrannyRules.DropChance * 100)) + "%"
                + "\nIt is a Jewel with " + EssenceOfTyrannyRules.LineCount + " different lines from the list below. Most need a buff from "
                + HeorotCoreRules.Name,
        };
        foreach (var line in EssenceOfTyrannyRules.Lines)
        {
            var (min, max) = EssenceOfTyrannyRules.Range(line);
            string text = EssenceOfTyrannyRules.Text(new TyrannyRoll(line, max));
            string explanation = EssenceOfTyrannyRules.Explanation(new TyrannyRoll(line, max), 3);
            string range = max > min
                ? "\nRolls from " + (max <= 1.5f ? P(min) + "% to " + P(max) + "%" : N(min) + " to " + N(max)) + " (shown at the highest)"
                : "";
            paragraphs.Add(Heading(text) + range + "\n<color=#99B0FF>" + explanation + "</color>");
        }
        return paragraphs;
    }
}
