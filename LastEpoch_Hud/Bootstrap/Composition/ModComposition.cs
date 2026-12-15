using System;
using LastEpoch_Hud.Scripts.Mods.Diagnostics;
using LastEpoch_Hud.Application.Runtime;
using LastEpoch_Hud.Core.Runtime;
using LastEpoch_Hud.Presentation.Overlays;
using LastEpoch_Hud.Scripts;
using LastEpoch_Hud.Scripts.Dev;
using LastEpoch_Hud.Scripts.Mods.Character.Heorot;
using LastEpoch_Hud.Scripts.Mods.Character.Lagon;
using LastEpoch_Hud.Scripts.Mods.Character.Abomination;
using LastEpoch_Hud.Scripts.Mods.Character.Uhkeiros;
using LastEpoch_Hud.Scripts.Mods.Character.Rahyeh;
using LastEpoch_Hud.Scripts.Mods.Character.Argentus;
using LastEpoch_Hud.Scripts.Mods.Character.Gaspar;
using LastEpoch_Hud.Scripts.Mods.Character.Volcanic;
using LastEpoch_Hud.Scripts.Mods.Economy;
using LastEpoch_Hud.Scripts.Mods.Items.Accessories;
using LastEpoch_Hud.Scripts.Mods.Items.BaseTypePoc;
using LastEpoch_Hud.Scripts.Mods.Items.Charms;
using LastEpoch_Hud.Scripts.Mods.Items.Crafting;
using LastEpoch_Hud.Scripts.Mods.Items.Drop;
using LastEpoch_Hud.Scripts.Mods.Items.Jewels;
using LastEpoch_Hud.Scripts.Mods.Login;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LastEpoch_Hud.Bootstrap.Composition;

public static class ModComposition
{
    public static ModRuntime Runtime { get; private set; }

    /// <summary>Call once after Main sets its logger; subsequent calls return the same runtime.
    /// Initialize starts the inspector. Main retains ownership of its startup messages.</summary>
    public static ModRuntime Create(HarmonyLib.Harmony harmony)
    {
        if (harmony == null) throw new ArgumentNullException(nameof(harmony));
        return Runtime ??= new ModRuntime(new IRuntimeModule[]
        {
            ModuleActions.Initialize("Data.Tunables", TunablesLoader.Load),
            ModuleActions.Initialize("Inspector.Start", () => InspectorServer.Start(harmony)),
            ModuleActions.Initialize("TestActions", () => Scripts.ModUI.Pages.ItemsTestDropsPage.Configure(TestActionFactory.Create())),
            ModuleActions.Tick("Base", () =>
            {
                if (!Base.Initializing && !Base.Initialized) Base.Init();
            }),
            ModuleActions.Tick("Inspector.Tick", InspectorServer.Tick),
            // Append-only catalog allocation must precede accessory consumers. Each step
            // has its own fault boundary, and remains retryable while game data loads.
            ModuleActions.Tick("Catalog.Poc", EquipmentBaseTypePoc.EnsureCatalog),
            ModuleActions.Tick("Catalog.Charms", CharmBaseType.Ensure),
            ModuleActions.Tick("Catalog.Jewels", JewelBaseType.Ensure),
            ModuleActions.Tick("Catalog.JewelAffixes", () =>
            {
                if (JewelBaseType.Registered) JewelAffixes.EnsureRegistered();
            }),
            ModuleActions.Tick("Heorot.Buffs", HeorotBuffs.Tick),
            ModuleActions.Tick("Volcanic.Buffs", VolcanicBuffs.Tick),
            ModuleActions.Tick("Frenzy.Charges", Scripts.Mods.Character.Frenzy.FrenzyCharges.Tick),
            ModuleActions.Tick("Lagon.Buffs", LagonBuffs.Tick),
            ModuleActions.Tick("Gaspar.Buffs", GasparBuffs.Tick),
            ModuleActions.Tick("Abomination.Buffs", AbominationBuffs.Tick),
            ModuleActions.Tick("Uhkeiros.Buffs", UhkeirosBuffs.Tick),
            ModuleActions.Tick("Rahyeh.Buffs", RahyehBuffs.Tick),
            ModuleActions.Tick("Argentus.Buffs", ArgentusBuffs.Tick),
            ModuleActions.Tick("Frenzy.ChargeEffects", FrenzyChargeEffects.Tick),
            ModuleActions.Tick("Catalog.HeorotCore", HeorotCore.EnsureRegistered),
            ModuleActions.Tick("Catalog.VolcanicCore", VolcanicCore.EnsureRegistered),
            ModuleActions.Tick("Catalog.LagonCore", LagonCore.EnsureRegistered),
            ModuleActions.Tick("Catalog.GasparCore", GasparCore.EnsureRegistered),
            ModuleActions.Tick("Catalog.AmalgamatedSoulstone", AmalgamatedSoulstone.EnsureRegistered),
            ModuleActions.Tick("Catalog.UhkeirosMarrow", UhkeirosMarrow.EnsureRegistered),
            ModuleActions.Tick("Catalog.RahyehHeart", RahyehHeart.EnsureRegistered),
            ModuleActions.Tick("Catalog.DevotedEclipse", DevotedEclipse.EnsureRegistered),
            ModuleActions.Tick("Catalog.EssenceOfTyranny", EssenceOfTyranny.EnsureRegistered),
            ModuleActions.Tick("Heorot.Combat", HeorotCombat.Tick),
            ModuleActions.Tick("Heorot.Aura", HeorotAuraEffects.Tick),
            ModuleActions.Tick("Volcanic.Aura", VolcanicAuraEffects.Tick),
            ModuleActions.Tick("Rahyeh.Effects", RahyehEffects.Tick),
            ModuleActions.Tick("Argentus.Effects", ArgentusEffects.Tick),
            ModuleActions.Tick("Lagon.Aura", LagonAuraEffects.Tick),
            ModuleActions.Tick("Lagon.EchoBlast", LagonEchoBlast.Tick),
            ModuleActions.Tick("Gaspar.VisualAura", GasparAuraEffects.Tick),
            ModuleActions.Tick("Abomination.VisualAura", AbominationAuraEffects.Tick),
            ModuleActions.Tick("Gaspar.Burst", GasparBurstEffects.Tick),
            ModuleActions.Tick("Uhkeiros.SoulpinStrike", SoulpinStrikeEffects.Tick),
            ModuleActions.Tick("Uhkeiros.VisualAura", UhkeirosAuraEffects.Tick),
            ModuleActions.Tick("Gaspar.BarrierHud", GasparBarrierHud.Tick),
            ModuleActions.Tick("Diagnostics.StutterWatch", () => StutterWatch.Tick(Runtime)),
            ModuleActions.Tick("Art.Preload", Presentation.Crafting.Shared.ArtPreloader.Tick),
            ModuleActions.Tick("Crafting.Prebuild", Presentation.Crafting.Shared.CraftingPrebuild.Tick),
            ModuleActions.Tick("Bazaar.Market", OfflineBazaarMarket.Tick),
            ModuleActions.Tick("Bazaar.Refresh", BazaarRefresh.Tick),
            ModuleActions.Tick("Crafting.Recombinator", Items_RecombinatorWindow.Tick),
            ModuleActions.Tick("Crafting.MemoryReflector", Items_MemoryReflectorWindow.Tick),
            ModuleActions.Tick("Crafting.AdvancedForge", Items_AdvancedForgeWindow.Tick),
            ModuleActions.Tick("Crafting.IconSearch", Scripts.Mods.Items.Crafting.IconSearch.Tick),
            ModuleActions.Tick("Drops.OrbVisuals", OrbItemVisuals.Tick),
            ModuleActions.Tick("Equipment.Accessories", AccessoryStore.Tick),
            ModuleActions.Tick("Heorot.Core", HeorotCore.Tick),
            ModuleActions.Tick("Volcanic.Core", VolcanicCore.Tick),
            ModuleActions.Tick("Rahyeh.Ground", SunfallGround.Tick),
            ModuleActions.Tick("Volcanic.Witchfire", Witchfire.Tick),
            ModuleActions.Tick("Lagon.Core", LagonCore.Tick),
            ModuleActions.Tick("Lagon.Combat", LagonCombat.Tick),
            ModuleActions.Tick("Gaspar.Core", GasparCore.Tick),
            ModuleActions.Tick("Abomination.Soulstone", AmalgamatedSoulstone.Tick),
            ModuleActions.Tick("Uhkeiros.Marrow", UhkeirosMarrow.Tick),
            ModuleActions.Tick("Rahyeh.Heart", RahyehHeart.Tick),
            ModuleActions.Tick("Argentus.Eclipse", DevotedEclipse.Tick),
            ModuleActions.Tick("Uhkeiros.Combat", UhkeirosCombat.Tick),
            ModuleActions.Tick("Gaspar.Combat", GasparCombat.Tick),
            ModuleActions.Tick("Gaspar.Aura", GasparAura.Tick),
            ModuleActions.Tick("Heorot.EssenceOfTyranny", EssenceOfTyranny.Tick),
            ModuleActions.Tick("Equipment.BaseTypePoc", EquipmentBaseTypePoc.Tick),
            ModuleActions.Tick("Login.OfflineOnly", Login_OfflineOnly.Tick),
            ModuleActions.Tick("Login.CharacterSelect", Login_OfflineCharacterSelect.Tick),
            ModuleActions.Draw("Bazaar.WarmUp", OfflineBazaarMarket.DrawWarmUp),
            ModuleActions.SceneLoaded("Scenes.Loaded", (_, _) => UpdateScene()),
            ModuleActions.SceneLoaded("Cosmetics.SceneLoaded", (_, _) => Scripts.Mods.Cosmetics.OfflineCosmeticCatalog.OnSceneLoaded()),
            ModuleActions.SceneUnloaded("Scenes.Unloaded", (_, _) => UpdateScene()),
            ModuleActions.SceneUnloaded("Heorot.AuraCleanup", (_, _) => HeorotAuraEffects.Clear()),
            ModuleActions.SceneUnloaded("Volcanic.AuraCleanup", (_, _) => VolcanicAuraEffects.Clear()),
            ModuleActions.SceneUnloaded("Rahyeh.Cleanup", (_, _) => { RahyehHeart.Reset(); SunfallGround.Reset(); RahyehEffects.Clear(); }),
            ModuleActions.SceneUnloaded("Argentus.Cleanup", (_, _) => { DevotedEclipse.Reset(); ArgentusEffects.Clear(); }),
            ModuleActions.SceneUnloaded("Lagon.AuraCleanup", (_, _) => LagonAuraEffects.Clear()),
            ModuleActions.SceneUnloaded("Gaspar.AuraCleanup", (_, _) => GasparAuraEffects.Clear()),
            ModuleActions.SceneUnloaded("Abomination.AuraCleanup", (_, _) => AbominationAuraEffects.Clear()),
            ModuleActions.SceneUnloaded("Frenzy.ChargeEffectsCleanup", (_, _) => FrenzyChargeEffects.Clear()),
            ModuleActions.SceneUnloaded("Heorot.CoreCleanup", (_, _) => HeorotCore.Reset()),
            ModuleActions.SceneUnloaded("Volcanic.CoreCleanup", (_, _) => { VolcanicCore.Reset(); Witchfire.Reset(); }),
            ModuleActions.SceneUnloaded("Lagon.CoreCleanup", (_, _) => LagonCore.Reset()),
            ModuleActions.SceneUnloaded("Gaspar.CoreCleanup", (_, _) => GasparCore.Reset()),
            ModuleActions.SceneUnloaded("Abomination.SoulstoneCleanup", (_, _) => AmalgamatedSoulstone.Reset()),
            ModuleActions.SceneUnloaded("Uhkeiros.MarrowCleanup", (_, _) => { UhkeirosMarrow.Reset(); UhkeirosCombat.Reset(); SoulpinStrikeEffects.Clear(); UhkeirosAuraEffects.Clear(); }),
            ModuleActions.SceneUnloaded("Heorot.EssenceCleanup", (_, _) => EssenceOfTyranny.Reset()),
            // Preserve the legacy quit order, even if one of these actions fails.
            ModuleActions.Shutdown("Inspector.Stop", InspectorServer.Stop),
            ModuleActions.Shutdown("Heorot.AuraDispose", HeorotAuraEffects.Clear),
            ModuleActions.Shutdown("Volcanic.AuraDispose", VolcanicAuraEffects.Clear),
            ModuleActions.Shutdown("Rahyeh.EffectsDispose", RahyehEffects.Clear),
            ModuleActions.Shutdown("Argentus.EffectsDispose", ArgentusEffects.Clear),
            ModuleActions.Shutdown("Lagon.AuraDispose", LagonAuraEffects.Clear),
            ModuleActions.Shutdown("Gaspar.AuraDispose", GasparAuraEffects.Clear),
            ModuleActions.Shutdown("Abomination.AuraDispose", AbominationAuraEffects.Clear),
            ModuleActions.Shutdown("Frenzy.ChargeEffectsDispose", FrenzyChargeEffects.Clear),
            ModuleActions.Shutdown("Heorot.CoreDispose", HeorotCore.Reset),
            ModuleActions.Shutdown("Volcanic.CoreDispose", VolcanicCore.Reset),
            ModuleActions.Shutdown("Lagon.CoreDispose", LagonCore.Reset),
            ModuleActions.Shutdown("Gaspar.CoreDispose", GasparCore.Reset),
            ModuleActions.Shutdown("Abomination.SoulstoneDispose", AmalgamatedSoulstone.Reset),
            ModuleActions.Shutdown("Uhkeiros.StrikeDispose", SoulpinStrikeEffects.Clear),
            ModuleActions.Shutdown("Uhkeiros.AuraDispose", UhkeirosAuraEffects.Clear),
            ModuleActions.Shutdown("Uhkeiros.MarrowDispose", UhkeirosMarrow.Reset),
            ModuleActions.Shutdown("Rahyeh.HeartDispose", RahyehHeart.Reset),
            ModuleActions.Shutdown("Argentus.EclipseDispose", DevotedEclipse.Reset),
            ModuleActions.Shutdown("Bazaar.Save", OfflineBazaarMarket.SaveOnQuit),
            ModuleActions.Shutdown("Unity.Cache", () => { Caching.ClearCache(); }),
        }, new LoggerFaultSink());
    }

    private static void UpdateScene() => Scenes.SceneName = SceneManager.GetActiveScene().name;

    private sealed class LoggerFaultSink : IRuntimeFaultSink
    {
        public void Report(string module, LifecyclePhase phase, Exception exception, int repeats) =>
            Main.logger_instance?.Error($"Runtime {module}/{phase} ({repeats} suppressed): {exception}");
    }
}
