using System;
using HarmonyLib;
using Il2Cpp;
using LastEpoch_Hud.Scripts.Core.Gaspar;
using LastEpoch_Hud.Scripts.Mods.Items.Jewels;
using UnityEngine;

namespace LastEpoch_Hud.Scripts.Mods.Character.Gaspar;

/// <summary>
/// The expiry sweep on Trinity’s buff icon. The status has the right duration, but the game does not draw its sweep on the
/// icon by itself, so it is set here after the game has updated its buff bar.
/// </summary>
internal static class GasparTrinityTimer
{
    [HarmonyPatch(typeof(BuffsUIManager), nameof(BuffsUIManager.OnUpdateTick))]
    private static class BuffBarUpdated
    {
        private static void Postfix(BuffsUIManager __instance)
        {
            try
            {
                float remaining = GasparCore.TrinityRemaining;
                if (remaining <= 0f || __instance.buffs == null) return;
                foreach (var entry in __instance.buffs)
                {
                    if (entry.IsNullOrDestroyed() || !entry.isAilment || !GasparBuffs.TryKind(entry.id, out var kind)
                        || kind > GasparBuffKind.TrinityLightning) continue;
                    // A reused icon may still be marked as never ending.
                    entry.noFixedDuration = false;
                    entry.ignoreRemainingDuration = false;
                    if (entry.timeOverlay != null) entry.timeOverlay.SetActive(true);
                    entry.overrideProportionDurationRemaining(Mathf.Clamp01(remaining / GasparValues.TrinityInterval));
                }
            }
            catch (Exception ex) { ErrorLog.Report(ex, "Gaspar Trinity sweep"); }
        }
    }
}
