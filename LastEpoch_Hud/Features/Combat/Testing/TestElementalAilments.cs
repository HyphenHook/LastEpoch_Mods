using System;
using HarmonyLib;
using Il2Cpp;
using LastEpoch_Hud.Scripts.Mods.Character.Gaspar;

namespace LastEpoch_Hud.Scripts.Mods.Character.Testing;

/// <summary>
/// A test switch: hits on enemies have a chance to Ignite, Chill and Shock them, so that effects needing all three (such as
/// Gaspar's Divergence explosion) can be tried with any character. Off at every launch and never saved.
/// </summary>
internal static class TestElementalAilments
{
    private const float Seconds = 30f; // long enough to still be on the enemy when it dies
    private static readonly AilmentID[] Ailments = { AilmentID.Ignite, AilmentID.Chill, AilmentID.Shock };
    private static readonly Random random = new();
    private static int logged;

    internal static bool Enabled { get; set; }
    /// <summary>Chance (percent) of each ailment on a hit.</summary>
    internal static float Chance { get; set; } = 100f;

    // Before the damage, so that an enemy killed by this very hit already carries them.
    [HarmonyPatch(typeof(ProtectionClass), nameof(ProtectionClass.ApplyDamage))]
    private static class Hit
    {
        private static void Prefix(ProtectionClass __instance)
        {
            if (!Enabled || GasparCombat.Exploding) return; // explosions would otherwise set up their own chain
            try
            {
                var player = Refs_Manager.player_actor;
                var enemy = __instance.actor;
                if (player.IsNullOrDestroyed() || enemy.IsNullOrDestroyed() || enemy.isPlayerActor || enemy.IsMinionOfPlayer()
                    || enemy.ailmentReceiver.IsNullOrDestroyed()) return;
                foreach (var id in Ailments)
                {
                    if (enemy.ailmentReceiver.hasAilment(id) || random.NextDouble() * 100.0 >= Chance) continue;
                    var ailment = AilmentList.getAilment(id);
                    if (ailment.IsNullOrDestroyed()) continue;
                    enemy.ailmentReceiver.ApplyStackOfAilmentForDuration(ailment, Seconds, 0f, player, false);
                    if (logged++ < 6)
                        Main.logger_instance?.Msg("Test ailments: " + id + " on " + enemy.gameObject.name
                            + ", has it=" + enemy.ailmentReceiver.hasAilment(id));
                }
            }
            catch (Exception ex) { ErrorLog.Report(ex, "Test elemental ailments"); }
        }
    }
}
