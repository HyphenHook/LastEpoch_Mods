using LastEpoch_Hud.Application.Testing;
using LastEpoch_Hud.Scripts.Core.ModUI;
using LastEpoch_Hud.Scripts.Mods.Character.Testing;
using LastEpoch_Hud.Scripts.ModUI.Shell;
using UnityEngine;

namespace LastEpoch_Hud.Scripts.ModUI.Pages;

internal static class ItemsTestDropsPage
{
    private static HudFormPage page;
    private static TestActionCatalog catalog;

    internal static void Configure(TestActionCatalog actions) =>
        catalog = actions ?? throw new System.ArgumentNullException(nameof(actions));

    public static void Build(HudPageId pageId, GameObject parent, GameObject hud, Font font)
    {
        page = HudFormPage.Build(parent, hud, font, pageId);
        if (page == null) return;
        var testing = page.AddCard("TestAilments", "Test Ailments");
        page.AddToggle(testing, "TestAilmentsOn", "My Hits Ignite, Chill and Shock", () => TestElementalAilments.Enabled,
            v => TestElementalAilments.Enabled = v);
        page.AddSlider(testing, "TestAilmentsChance", "Chance per Hit", "%", 1f, 100f, true, () => TestElementalAilments.Chance,
            v => TestElementalAilments.Chance = v);
        var card = page.AddCard("TestDrops", "Test Drops");
        if (catalog == null) throw new System.InvalidOperationException("Test actions must be configured by Bootstrap before building the HUD.");
        foreach (var action in catalog.Actions)
            page.AddButton(card, action.Id, action.Label, action.Execute);
    }

    public static void Show() => page?.Show();
    public static void Hide() => page?.Hide();
}
