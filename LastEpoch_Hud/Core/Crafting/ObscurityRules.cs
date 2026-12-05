using System;
using LastEpoch_Hud.Scripts.Core.Items;

namespace LastEpoch_Hud.Scripts.Core.Crafting;

/// <summary>
/// Orb of Obscurity: adds an Obscured Memory to an empty affix slot (no affix is removed). Unveiling it offers up to four
/// affixes of one side and one tier; the kept affix is Reminded, as with the Orb of Reminiscence.
/// </summary>
public static class ObscurityRules
{
    /// <summary>Normal crafting limit: most ordinary affixes an item may reach through Obscurity.</summary>
    public const int MaxAffixes = 4;

    /// <summary>Normal crafting limit: most prefixes, and most suffixes (Jewels have no sides).</summary>
    public const int MaxPerSide = 2;

    /// <summary>Which sides still have room for one more affix, given the item's ordinary prefixes and suffixes.</summary>
    public static (bool Prefix, bool Suffix) Room(int prefixes, int suffixes, bool jewel)
    {
        int limit = jewel ? EquipmentTypeRules.JewelCraftedAffixes : MaxAffixes;
        if (prefixes + suffixes >= limit)
            return (false, false);
        if (jewel)
            return (true, true);
        return (prefixes < MaxPerSide, suffixes < MaxPerSide);
    }

    /// <summary>
    /// The memory's stored tier (0-based): a random displayed tier from T1 up to the item's highest ordinary affix tier
    /// (T1 when it has none), every tier equally likely.
    /// </summary>
    public static byte RollTier(int highestDisplayedTier, Random random)
    {
        if (random == null)
            throw new ArgumentNullException(nameof(random));
        int highest = Math.Clamp(highestDisplayedTier, 1, 7);
        return (byte)random.Next(highest); // stored tier 0..highest-1 = displayed T1..T(highest)
    }
}
