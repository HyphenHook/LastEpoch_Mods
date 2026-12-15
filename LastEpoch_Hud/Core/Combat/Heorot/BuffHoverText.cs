using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace LastEpoch_Hud.Scripts.Core.Heorot;

/// <summary>
/// The hover text of a buff icon, worded like the game's own buffs: what the buff does, without its numbers
/// ("+20% increased Cold Damage" reads "Increased Cold Damage"). The numbers stay on the item's Alt tooltip.
/// </summary>
public static class BuffHoverText
{
    private static readonly Regex Number = new(@"[+\-]?\d+(?:[.,]\d+)?%?", RegexOptions.Compiled);
    // Phrases that would not read without their number.
    private static readonly (Regex Pattern, string Text)[] Phrases =
    {
        // Lagon’s lines do not read at all without their numbers, so the hover words them afresh.
        (new(@"^Hits against enemies at maximum Shock stacks echo .*$", RegexOptions.Compiled), "Hits on fully Shocked enemies echo"),
        (new(@"^Every .*apply Critical Vulnerability .*$", RegexOptions.Compiled), "Applies Critical Vulnerability to nearby enemies"),
        (new(@"^Gain \S+ Ward per .*Lightning Resistance .*$", RegexOptions.Compiled), "Gain Ward from your Lightning Resistance when hit by Lightning"),
        // Flat damage: "+40 Cold Damage" reads "Added Cold Damage", not just "Cold Damage".
        (new(@"^\+\d+(?:\.\d+)? (?=(?:\w+ )?Damage$)", RegexOptions.Compiled), "Added "),
        (new(@"^\+\d+ (?=maximum )", RegexOptions.Compiled | RegexOptions.IgnoreCase), "Added "),
        (new(@"\bKills restore \d+(?:\.\d+)?% of\b", RegexOptions.Compiled), "Kills restore a percentage of"),
        (new(@"^\d+(?:\.\d+)?% chance to Ignite attackers for .*$", RegexOptions.Compiled), "Ignites attackers, harder with more Fire Resistance"),
        (new(@"^Every \d+(?:\.\d+)? seconds, ", RegexOptions.Compiled), ""),
        (new(@"\bafter \d+(?:\.\d+)? seconds\b", RegexOptions.Compiled), "after a delay"),
        (new(@"\bhave -\d+(?:\.\d+)?%", RegexOptions.Compiled), "have reduced"),
        (new(@"\bGain \d+(?:\.\d+)?% of\b", RegexOptions.Compiled), "Gain a percentage of"),
    };
    private static readonly Regex Spaces = new(@"\s{2,}", RegexOptions.Compiled);

    /// <summary>One line without its numbers.</summary>
    public static string Line(string line)
    {
        if (string.IsNullOrWhiteSpace(line))
            return "";
        foreach (var (pattern, replacement) in Phrases)
            line = pattern.Replace(line, replacement);
        string text = Number.Replace(line, "");
        text = Spaces.Replace(text, " ").Trim();
        // "20% of Fire damage dealt is leeched" leaves "of Fire damage ..."
        if (text.StartsWith("of ", StringComparison.OrdinalIgnoreCase))
            text = text.Substring(3);
        // "1 additional stack of Chill" leaves "additional stack of Chill"
        text = Regex.Replace(
            text,
            @"\badditional stack\b",
            "additional stacks",
            RegexOptions.IgnoreCase
        );
        text = text.Replace(" .", ".").Trim();
        return text.Length == 0 ? "" : char.ToUpperInvariant(text[0]) + text.Substring(1);
    }

    /// <summary>Every line of a description without its numbers, keeping the line breaks.</summary>
    public static string Description(string description) =>
        string.IsNullOrEmpty(description)
            ? ""
            : string.Join(
                "\n",
                description.Split('\n').Select(Line).Where(line => line.Length > 0)
            );
}
