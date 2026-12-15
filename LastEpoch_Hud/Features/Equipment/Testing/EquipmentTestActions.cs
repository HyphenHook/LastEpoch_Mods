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
        yield return new TestAction("GiveGasparTrinity", "Give Voidspired Trinity (Trinity)", () => GasparCore.GiveTest(1));
        yield return new TestAction("GiveGasparDivergence", "Give Voidspired Trinity (Divergence)", () => GasparCore.GiveTest(2));
        yield return new TestAction("GiveGasparConvergence", "Give Voidspired Trinity (Convergence)", () => GasparCore.GiveTest(4));
        yield return new TestAction("GiveGasparCore", "Give Voidspired Trinity (all three buffs)", () => GasparCore.GiveTest(7));
        yield return new TestAction("GiveSoulstoneAmalgamation", "Give Amalgamated Soulstone (Amalgamation)", () => AmalgamatedSoulstone.GiveTest(1));
        yield return new TestAction("GiveSoulstoneAssimilation", "Give Amalgamated Soulstone (Assimilation)", () => AmalgamatedSoulstone.GiveTest(2));
        yield return new TestAction("GiveSoulstoneConvulsion", "Give Amalgamated Soulstone (Convulsion)", () => AmalgamatedSoulstone.GiveTest(4));
        yield return new TestAction("GiveSoulstone", "Give Amalgamated Soulstone (all three buffs)", () => AmalgamatedSoulstone.GiveTest(7));
        yield return new TestAction("GiveMarrowBlight", "Give Fossilized Marrow of Uhkeiros (Blight)", () => UhkeirosMarrow.GiveTest(1));
        yield return new TestAction("GiveMarrowHarvest", "Give Fossilized Marrow of Uhkeiros (Harvest)", () => UhkeirosMarrow.GiveTest(2));
        yield return new TestAction("GiveMarrowUndeath", "Give Fossilized Marrow of Uhkeiros (Undeath)", () => UhkeirosMarrow.GiveTest(4));
        yield return new TestAction("GiveMarrow", "Give Fossilized Marrow of Uhkeiros (all three buffs)", () => UhkeirosMarrow.GiveTest(7));
        yield return new TestAction("GiveHeartSunfall", "Give Heart of Solarum (Sunfall)", () => RahyehHeart.GiveTest(1));
        yield return new TestAction("GiveHeartGlory", "Give Heart of Solarum (Glory)", () => RahyehHeart.GiveTest(2));
        yield return new TestAction("GiveHeartSky", "Give Heart of Solarum (Endless Sky)", () => RahyehHeart.GiveTest(4));
        yield return new TestAction("GiveHeart", "Give Heart of Solarum (all three buffs)", () => RahyehHeart.GiveTest(7));
        yield return new TestAction("GiveEclipseSolarum", "Give Devoted Eclipse (Solarum)", () => DevotedEclipse.GiveTest(1));
        yield return new TestAction("GiveEclipseHeorot", "Give Devoted Eclipse (Heorot)", () => DevotedEclipse.GiveTest(2));
        yield return new TestAction("GiveEclipseOsprix", "Give Devoted Eclipse (Osprix)", () => DevotedEclipse.GiveTest(4));
        yield return new TestAction("GiveEclipse", "Give Devoted Eclipse (all three buffs)", () => DevotedEclipse.GiveTest(7));
        yield return new TestAction("GiveFrenzyCharge", "Give a Frenzy Charge", Scripts.Mods.Character.Frenzy.FrenzyCharges.GiveTest);
    }
}
