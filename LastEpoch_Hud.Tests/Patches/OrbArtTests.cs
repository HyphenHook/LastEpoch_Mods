using LastEpoch_Hud.Tests.Support;
using Mono.Cecil;

namespace LastEpoch_Hud.Tests.Patches;

public sealed class OrbArtTests
{
    [Fact]
    public void ObscurityIconAndShatterUseTheEmbeddedOrbArt()
    {
        GameEnvironment.SkipWithoutModBuild();
        using var module = ModuleDefinition.ReadModule(GameEnvironment.ModDll);
        var art = module.GetType("LastEpoch_Hud.Scripts.Mods.Items.Crafting.OrbArt");
        var forge = module.GetType("LastEpoch_Hud.Scripts.Mods.Items.Crafting.Items_AdvancedForgeWindow");
        var assetName = art.Methods.Single(method => method.Name == "OrbAssetName");

        Assert.Contains(module.Resources, resource => resource.Name == "Generated.orb_obscurity.png");
        Assert.Contains(assetName.Body.Instructions, instruction => instruction.Operand is "orb_obscurity");
        AssertUsesOrbAssetName(art.Methods.Single(method => method.Name == "Get"));
        AssertUsesOrbAssetName(forge.Methods.Single(method => method.Name == "SpawnOrbFragments"));

        void AssertUsesOrbAssetName(MethodDefinition caller) =>
            Assert.Contains(
                caller.Body.Instructions,
                instruction => instruction.Operand is MethodReference target
                    && target.FullName == assetName.FullName
            );
    }
}
