using System;
using System.Globalization;
using Il2Cpp;
using Il2CppTMPro;
using LastEpoch_Hud.Scripts;
using LastEpoch_Hud.Scripts.Mods.Character.Gaspar;
using LastEpoch_Hud.Scripts.Mods.Items.Crafting;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace LastEpoch_Hud.Presentation.Overlays;

/// <summary>
/// Gaspar's Convergence on the health globe: an elemental bubble over it that drains from the top as the Barrier takes hits
/// and fills back as it recharges, with the Barrier's amount written above. The game destroys it along with its own UI.
/// </summary>
internal static class GasparBarrierHud
{
    private const float BubbleScale = 1.18f, Gap = 4f;
    private static GameObject overlay, label;
    private static UIWardText wardText;
    private static float nextWardSearch;
    private static Image bubble;
    private static TextMeshProUGUI number;
    private static int shownAmount = -1, shownMaximum = -1;
    private static bool unavailable;

    internal static void Tick()
    {
        float maximum = Scenes.IsGameScene() ? GasparCombat.BarrierMaximum : 0f;
        if (maximum <= 0f)
        {
            Show(false);
            unavailable = false;
            return;
        }
        if (unavailable) return;
        try
        {
            if ((overlay == null || label == null) && !Create()) return;
            Show(true);
            PlaceAboveWard();
            float amount = GasparCombat.Barrier.Amount;
            bubble.fillAmount = Mathf.Clamp01(amount / maximum);
            int current = Mathf.CeilToInt(amount), full = Mathf.RoundToInt(maximum);
            if (current == shownAmount && full == shownMaximum) return;
            shownAmount = current;
            shownMaximum = full;
            number.text = current.ToString("N0", CultureInfo.InvariantCulture) + " / " + full.ToString("N0", CultureInfo.InvariantCulture);
        }
        catch (Exception ex)
        {
            unavailable = true;
            Main.logger_instance?.Warning("Gaspar barrier display: " + ex.Message);
        }
    }

    private static void Show(bool shown)
    {
        if (overlay != null && overlay.activeSelf != shown) overlay.SetActive(shown);
        if (label != null && label.activeSelf != shown) label.SetActive(shown);
    }

    // The game writes the Ward amount above the globe, so the Barrier's number goes one line above that.
    private static void PlaceAboveWard()
    {
        if (wardText.IsNullOrDestroyed() || wardText.uiText.IsNullOrDestroyed())
        {
            if (Time.unscaledTime < nextWardSearch) return;
            nextWardSearch = Time.unscaledTime + 2f;
            var globe = UIGlobeHealth.instance;
            if (globe.IsNullOrDestroyed()) return;
            float best = float.MaxValue;
            // Another globe (Mana) has its own ward text, so take the one nearest the health globe.
            foreach (var candidate in Object.FindObjectsOfType<UIWardText>(true))
            {
                if (candidate.IsNullOrDestroyed() || candidate.uiText.IsNullOrDestroyed()) continue;
                float distance = Mathf.Abs(candidate.uiText.transform.position.x - globe.transform.position.x);
                if (distance >= best) continue;
                best = distance;
                wardText = candidate;
            }
            if (wardText.IsNullOrDestroyed()) return;
        }
        var ward = wardText.uiText.rectTransform;
        var bounds = ward.rect;
        var top = ward.TransformPoint(new Vector3(bounds.center.x, bounds.yMax, 0f));
        var rect = label.GetComponent<RectTransform>();
        rect.position = top + rect.parent.TransformVector(new Vector3(0f, Gap, 0f));
    }

    // False while the game has not built its health globe yet.
    private static bool Create()
    {
        var globe = UIGlobeHealth.instance;
        if (globe.IsNullOrDestroyed() || globe.healthBar.IsNullOrDestroyed() || globe.normalHealthText.IsNullOrDestroyed()) return false;
        var target = globe.healthBar.GetComponent<RectTransform>();
        var art = OrbArt.Named("gaspar_bubble");
        if (target == null || art == null) throw new InvalidOperationException("The health globe or the bubble art is missing.");

        Clear();
        overlay = new GameObject("Gaspar_Barrier");
        var rect = overlay.AddComponent<RectTransform>();
        rect.SetParent(target.parent, false);
        rect.anchorMin = target.anchorMin;
        rect.anchorMax = target.anchorMax;
        rect.sizeDelta = target.sizeDelta;
        // Grown around the globe's centre, whatever its pivot is.
        rect.pivot = new Vector2(.5f, .5f);
        rect.anchoredPosition = target.anchoredPosition
            + Vector2.Scale(Vector2.Scale(rect.pivot - target.pivot, target.rect.size), target.localScale);
        rect.localScale = target.localScale * BubbleScale;
        rect.SetAsLastSibling();
        bubble = overlay.AddComponent<Image>();
        bubble.sprite = art;
        bubble.type = Image.Type.Filled;
        bubble.fillMethod = Image.FillMethod.Vertical;
        bubble.fillOrigin = (int)Image.OriginVertical.Bottom;
        bubble.color = Color.white;
        bubble.raycastTarget = false; // the globe keeps its own tooltip

        label = new GameObject("Gaspar_Barrier_Amount");
        var labelRect = label.AddComponent<RectTransform>();
        labelRect.SetParent(target.parent, false);
        labelRect.anchorMin = labelRect.anchorMax = new Vector2(.5f, .5f);
        labelRect.pivot = new Vector2(.5f, 0f);
        // Used until the Ward text is found: well clear of the globe's top.
        labelRect.position = rect.TransformPoint(new Vector3(0f, rect.rect.height * .5f + 30f, 0f));
        labelRect.SetAsLastSibling();
        labelRect.sizeDelta = new Vector2(260f, 30f);
        number = label.AddComponent<TextMeshProUGUI>();
        number.font = globe.normalHealthText.font;
        number.fontSize = globe.normalHealthText.fontSize;
        number.alignment = TextAlignmentOptions.Center;
        number.enableWordWrapping = false;
        number.overflowMode = TextOverflowModes.Overflow;
        number.color = new Color(.72f, .9f, 1f, 1f);
        number.outlineWidth = .2f;
        number.outlineColor = new Color32(0, 0, 0, 255);
        number.raycastTarget = false;
        shownAmount = shownMaximum = -1;
        return true;
    }

    internal static void Clear()
    {
        if (overlay != null) Object.Destroy(overlay);
        if (label != null) Object.Destroy(label);
        overlay = label = null;
        wardText = null;
        nextWardSearch = 0f;
        bubble = null;
        number = null;
        unavailable = false;
    }
}
