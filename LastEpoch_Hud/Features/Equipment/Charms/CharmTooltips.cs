using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Il2Cpp;
using Il2CppLE.UI.Tooltips;

namespace LastEpoch_Hud.Scripts.Mods.Items.Charms;

internal static class CharmTooltips
{
    private const string TypeName = "Charm";

    private static string NameFor(ItemData item) =>
        ShadowMirageEmblem.IsEmblem(item) ? ShadowMirageEmblem.Name : CharmEquipment.TestName;

    [HarmonyPatch(typeof(ItemTooltipContentBuilder), nameof(ItemTooltipContentBuilder.GetItemTooltipInfo))]
    private static class Modern
    {
        [HarmonyPostfix]
        private static void Postfix(ItemDataUnpacked __0, ItemTooltipInfo __result)
        {
            if (__result == null || !CharmEquipment.IsCharm(__0)) return;
            __result.Name = NameFor(__0);
            __result.PrimaryType = TypeName;
            __result.SecondaryType = "";
            __result.PotentialInfo = null;
        }
    }

    [HarmonyPatch(typeof(ItemTooltip), nameof(ItemTooltip.SetTooltipInfo))]
    private static class ModernIcon
    {
        [HarmonyPostfix]
        private static void Postfix(ItemTooltip __instance, ItemTooltipInfo __0)
        {
            var sprite = ShadowMirageEmblem.IconFor(__0?.Item);
            if (sprite != null && !__instance._icon.IsNullOrDestroyed())
            {
                __instance._icon.overrideSprite = null;
                __instance._icon.sprite = sprite;
            }
        }
    }

    [HarmonyPatch]
    private static class Legacy
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(TooltipItemManager), nameof(TooltipItemManager.CreateTooltipDefaultContent));
            yield return AccessTools.Method(typeof(TooltipItemManager), nameof(TooltipItemManager.CreateTooltipFullContent));
        }

        [HarmonyPostfix]
        private static void Postfix(ItemDataUnpacked __0, UITooltipItem.ItemTooltipInfo __result)
        {
            if (__result == null || !CharmEquipment.IsCharm(__0)) return;
            __result.nameText = NameFor(__0);
            __result.typeText = TypeName;
        }
    }

    // Ground labels use their own text: a Charm on the ground reads "Charm", as a Jewel reads "Jewel".
    [HarmonyPatch(typeof(GroundItemLabel), nameof(GroundItemLabel.SetLabelText))]
    private static class GroundLabel
    {
        [HarmonyPostfix]
        private static void Postfix(GroundItemLabel __instance)
        {
            if (!CharmEquipment.IsCharm(__instance.getItemData()) || __instance.itemText.IsNullOrDestroyed()) return;
            __instance.itemText.text = __instance.emphasized
                ? GroundItemLabel.EmphasisOpenTag + TypeName + GroundItemLabel.EmphasisCloseTag
                : TypeName;
        }
    }
}
