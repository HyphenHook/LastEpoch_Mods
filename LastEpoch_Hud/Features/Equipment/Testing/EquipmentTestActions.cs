using System.Collections.Generic;
using LastEpoch_Hud.Core.Testing;
using LastEpoch_Hud.Scripts.Mods.Items.Charms;
using LastEpoch_Hud.Scripts.Mods.Items.Jewels;

namespace LastEpoch_Hud.Features.Equipment.Testing;

internal sealed class EquipmentTestActions : ITestActionProvider
{
    public IEnumerable<TestAction> GetActions()
    {
        yield return new TestAction("GiveRareJewels", "Give four Rare Jewel subtypes", () => JewelItems.GiveSet(false));
        yield return new TestAction("GiveExaltedJewels", "Give four Exalted Jewel subtypes (2 LP)", () => JewelItems.GiveSet(true));
        yield return new TestAction("GiveTestCharm", "Give Intelligence Test Charm", CharmEquipment.GiveTestCharm);
        yield return new TestAction("DropTestCharm", "Drop Intelligence Test Charm at my feet", CharmEquipment.DropTestCharm);
        yield return new TestAction("GiveShadowMirageEmblem", "Give Shadow Mirage Emblem", ShadowMirageEmblem.GiveTest);
        yield return new TestAction("DropShadowMirageEmblem", "Drop Shadow Mirage Emblem at my feet", ShadowMirageEmblem.DropTest);
        yield return new TestAction("GiveEssenceOfTyranny", "Give Essence of Tyranny (three random lines)", EssenceOfTyranny.GiveTest);
        yield return new TestAction("GiveFrenzyCharge", "Give a Frenzy Charge", Scripts.Mods.Character.Frenzy.FrenzyCharges.GiveTest);
    }
}
