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
    private static readonly Regex Spaces = new(@"\s{2,}", RegexOptions.Compiled);

    /// <summary>One line without its numbers.</summary>
    public static string Line(string line)
    {
        if (string.IsNullOrWhiteSpace(line))
            return "";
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
