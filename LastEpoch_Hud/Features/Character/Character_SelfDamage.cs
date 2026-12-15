using System;
using Il2Cpp;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using LastEpoch_Hud.Core.Testing;

namespace LastEpoch_Hud.Scripts.Mods.Character;

/// <summary>
/// A developer tool: one real hit of a chosen damage type on the player's own character, through the game's damage path, so
/// resistances, Ward and every hit effect (Lagon's Grounding, for one) react as they would to an enemy. The hit has no attacker,
/// so effects that ignore self-inflicted damage still fire. God Mode still protects the character.
/// </summary>
internal static class Character_SelfDamage
{
    private static readonly AT[] Tags = { AT.Physical, AT.Fire, AT.Cold, AT.Lightning, AT.Necrotic, AT.Void, AT.Poison };
    private static int logged;

    /// <summary>The length of a hit’s damage array, one entry per damage type.</summary>
    internal static int TypeCount => SelfDamageRules.Types.Length;

    /// <summary>Hits the character once. Returns what happened, for the page to show.</summary>
    internal static string Hit(int type, bool percentOfMaxLife, float value)
    {
        if (!SelfDamageRules.IsType(type)) return "Unknown damage type.";
        var player = Refs_Manager.player_actor;
        if (!Scenes.IsGameScene() || player.IsNullOrDestroyed() || player.health.IsNullOrDestroyed()
            || player.protection.IsNullOrDestroyed())
            return "Enter the game world first.";
        float amount = SelfDamageRules.Amount(percentOfMaxLife, value, player.health.maxHealth);
        if (amount <= 0) return "Nothing to deal: set an amount above zero.";
        try
        {
            var values = new float[SelfDamageRules.Types.Length];
            values[type] = amount;
            var damage = new DamageStats
            {
                damage = new Il2CppStructArray<float>(values),
                baseDamageTypeTags = Tags[type],
                isHit = true,
            };
            float before = player.health.currentHealth;
            // No source and no attacker: the hit is not from an enemy, but it still passes through every resistance and hit effect.
            player.protection.ApplyDamage(damage, null, 0f, null, true);
            string result = SelfDamageRules.Types[type] + ": dealt " + Math.Round(amount) + " (life " + Math.Round(before)
                + " -> " + Math.Round(player.health.currentHealth) + ").";
            if (logged++ < 20) Main.logger_instance?.Msg("Self damage: " + result);
            return result;
        }
        catch (Exception ex)
        {
            ErrorLog.Report(ex, "Self damage");
            return "The game rejected the hit: " + ex.Message;
        }
    }
}
