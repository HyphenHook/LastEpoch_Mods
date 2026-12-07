using LastEpoch_Hud.Core.Testing;
using LastEpoch_Hud.Scripts.Core.ModUI;
using LastEpoch_Hud.Scripts.ModUI.Shell;
using LastEpoch_Hud.Scripts.Mods.Character;
using UnityEngine;

namespace LastEpoch_Hud.Scripts.ModUI.Pages;

/// <summary>Utilities &gt; Self Damage: hit the character with a chosen damage type, to test resistances, Ward and hit effects.</summary>
internal static class UtilitiesSelfDamagePage
{
    private static HudFormPage page;
    private static UnityEngine.UI.Text status;
    private static bool percent = true;
    private static float flat = 500f;
    private static float share = 25f;

    public static void Build(HudPageId pageId, GameObject parent, GameObject hud, Font font)
    {
        page = HudFormPage.Build(parent, hud, font, pageId);
        if (page == null)
            return;

        var amount = page.AddCard("SelfDamageAmount", "Amount");
        page.AddToggle(amount, "SelfDamagePercent", "Percent of Max Life", () => percent, v => percent = v);
        page.AddSlider(amount, "SelfDamageFlat", "Flat Damage", "", 1f, 50000f, true, () => flat, v => flat = v);
        page.AddSlider(amount, "SelfDamageShare", "Max Life Share", "%", 1f, 100f, true, () => share, v => share = v);

        var hits = page.AddCard("SelfDamageHits", "Hit Yourself");
        for (int i = 0; i < SelfDamageRules.Types.Length; i++)
        {
            int type = i;
            string name = SelfDamageRules.Types[i];
            page.AddButton(hits, "SelfDamage" + name, name, () => Hit(type));
        }
        status = page.AddText(
            hits,
            "SelfDamageStatus",
            "A real hit with no attacker: resistances, Ward and hit effects react. God Mode protects you.",
            72f
        );
    }

    private static void Hit(int type)
    {
        string result = Character_SelfDamage.Hit(type, percent, percent ? share : flat);
        if (!status.IsNullOrDestroyed())
            status.text = result;
    }

    public static void Show() => page?.Show();

    public static void Hide() => page?.Hide();
}
