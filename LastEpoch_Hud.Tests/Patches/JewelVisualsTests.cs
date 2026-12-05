using LastEpoch_Hud.Tests.Support;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace LastEpoch_Hud.Tests.Patches;

public sealed class JewelVisualsTests
{
    [Fact]
    public void EssenceOfTyrannyHasAnEmbeddedJewelIcon()
    {
        GameEnvironment.SkipWithoutModBuild();
        using var module = ModuleDefinition.ReadModule(GameEnvironment.ModDll);
        var visuals = module.GetType("LastEpoch_Hud.Scripts.Mods.Items.Jewels.JewelVisuals");
        var iconFor = visuals.Methods.Single(method => method.Name == "IconFor");

        Assert.Contains(
            iconFor.Body.Instructions,
            instruction => instruction.OpCode == OpCodes.Ldstr
                && (string)instruction.Operand == "essence_of_tyranny"
        );
        Assert.Contains(module.Resources, resource => resource.Name == "Generated.essence_of_tyranny.png");
    }
}
