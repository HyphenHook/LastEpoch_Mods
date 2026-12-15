using System;
using System.Collections.Generic;
using HarmonyLib;
using Il2Cpp;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppTMPro;
using LastEpoch_Hud.Scripts;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LastEpoch_Hud.Presentation.Guide;

/// <summary>
/// Adds a "Pinnacle Boss Drops" category to the game's own Game Guide, with one entry per boss drop. It is made by copying
/// one of the game's categories, so it looks and behaves like the rest, then filled with <see cref="PinnacleDropsText" />.
/// </summary>
internal static class PinnacleDropsGuide
{
    private const string CategoryName = "Pinnacle Boss Drops";
    private const string ObjectName = "Mod_PinnacleBossDrops";
    private static int failures;

    [HarmonyPatch(typeof(GuideManager), nameof(GuideManager.OnEnable))]
    private static class Opened
    {
        private static void Postfix(GuideManager __instance) => Add(__instance);
    }

    private static void Add(GuideManager manager)
    {
        if (failures >= 3) return;
        GameObject workshop = null;
        try
        {
            var categories = manager.gameGuideCategories;
            if (categories == null || categories.Count == 0) return;
            GuideCategory source = null;
            foreach (var category in categories)
            {
                if (category.IsNullOrDestroyed()) continue;
                if (category.gameObject.name == ObjectName) return; // already there
                if (category.entries == null || category.entries.Length == 0 || category.entries[0].IsNullOrDestroyed()) continue;
                // A category that names its entries holder is the best one to copy.
                if (source == null || (source.categoryHolder.IsNullOrDestroyed() && !category.categoryHolder.IsNullOrDestroyed()))
                    source = category;
            }
            if (source == null) throw new InvalidOperationException("No guide category to copy.");

            // Copied under a switched-off parent, so nothing on the copy runs before it has been filled in.
            workshop = new GameObject("Mod_GuideWorkshop");
            workshop.SetActive(false);
            var copy = Object.Instantiate(source.gameObject, workshop.transform, false).GetComponent<GuideCategory>();
            copy.gameObject.name = ObjectName;
            // A header that is not part of the copy still belongs to the game, and renaming it would rename theirs.
            if (copy.headerButton.IsNullOrDestroyed() || !copy.headerButton.transform.IsChildOf(copy.transform))
                throw new InvalidOperationException("The category header is not part of the category.");
            var holder = copy.categoryHolder;
            bool holderInside = !holder.IsNullOrDestroyed() && holder.transform.IsChildOf(copy.transform);
            var sourceHolder = source.categoryHolder.IsNullOrDestroyed()
                ? source.entries[0].transform.parent.gameObject : source.categoryHolder;
            var holderParent = sourceHolder.transform.parent;
            Main.logger_instance?.Msg("Guide: copying category " + source.gameObject.name + " (entries holder inside it: " + holderInside
                + ", " + source.entries.Length + " entries, holder " + sourceHolder.name + ").");
            if (!holderInside && sourceHolder.transform.IsChildOf(source.transform))
            {
                // The entries sit inside the category itself, so the copy already has them.
                var copied = copy.GetComponentsInChildren<GuideEntry>(true);
                if (copied == null || copied.Length == 0) throw new InvalidOperationException("The copied category has no entries.");
                holder = copied[0].transform.parent.gameObject;
                copy.categoryHolder = holder;
                holderInside = true;
            }
            if (!holderInside)
            {
                holder = Object.Instantiate(sourceHolder, workshop.transform, false);
                holder.name = ObjectName + "_Entries";
                copy.categoryHolder = holder;
            }
            // One of the copied entries is the pattern for ours; the rest of the game's entries are removed from the copy.
            var old = holder.GetComponentsInChildren<GuideEntry>(true);
            if (old == null || old.Length == 0) throw new InvalidOperationException("The copied category has no entries.");
            var pattern = old[0];
            for (int i = old.Length - 1; i > 0; i--) Object.DestroyImmediate(old[i].gameObject);
            var list = new List<GuideEntry>();
            foreach (var text in PinnacleDropsText.Build())
            {
                var entry = Object.Instantiate(pattern.gameObject, pattern.transform.parent, false).GetComponent<GuideEntry>();
                Fill(manager, entry, text);
                list.Add(entry);
            }
            Object.DestroyImmediate(pattern.gameObject);
            var entries = new Il2CppReferenceArray<GuideEntry>(list.Count);
            for (int i = 0; i < list.Count; i++) entries[i] = list[i];
            copy.entries = entries;
            Rename(copy);

            copy.transform.SetParent(source.transform.parent, false);
            copy.transform.SetAsLastSibling();
            if (!holderInside && holderParent != null)
            {
                holder.transform.SetParent(holderParent, false);
                holder.transform.SetAsLastSibling();
            }
            copy.expanded = false;
            holder.SetActive(false);
            categories.Add(copy);
            Main.logger_instance?.Msg("Guide: added " + CategoryName + " with " + entries.Length + " entries.");
        }
        catch (Exception ex)
        {
            failures++;
            ErrorLog.Report(ex, "Pinnacle Boss Drops guide");
        }
        finally
        {
            if (workshop != null) Object.Destroy(workshop);
        }
    }

    private static void Fill(GuideManager manager, GuideEntry entry, PinnacleDropsText.Entry text)
    {
        entry.gameObject.name = "Mod_Guide_" + text.Title;
        RemoveLocalization(entry.gameObject);
        entry.title = text.Title;
        entry.CompactTitle = text.Title;
        var paragraphs = new Il2CppSystem.Collections.Generic.List<string>();
        foreach (string paragraph in text.Paragraphs) paragraphs.Add(paragraph);
        entry.paragraphs = paragraphs;
        entry.imageSprites = new Il2CppSystem.Collections.Generic.List<Sprite>();
        entry.localizedImages = new Il2CppSystem.Collections.Generic.List<LocalizedImage>();
        entry.imageLocalization = false;
        entry.hasAbnormalImageTypes = false;
        entry.imageTypes?.Clear();
        entry.searchTerms = new Il2CppSystem.Collections.Generic.List<string>();
        entry.searchTerms.Add(text.Title);
        entry.linkStrings = new Il2CppSystem.Collections.Generic.List<string>();
        entry._guideManager = manager;
        SetLabel(entry.gameObject, text.Title);
    }

    private static void Rename(GuideCategory category)
    {
        var header = category.headerButton;
        if (header.IsNullOrDestroyed()) return;
        RemoveLocalization(header.gameObject);
        SetLabel(header.gameObject, CategoryName);
    }

    private static void SetLabel(GameObject target, string text)
    {
        var label = target.GetComponentInChildren<TMP_Text>(true);
        if (!label.IsNullOrDestroyed()) label.text = text;
    }

    // Anything that would put the copied entry's own wording back.
    private static void RemoveLocalization(GameObject target)
    {
        var components = target.GetComponentsInChildren<MonoBehaviour>(true);
        foreach (var component in components)
        {
            if (component.IsNullOrDestroyed()) continue;
            string type = component.GetIl2CppType().Name;
            if (type.IndexOf("Localiz", StringComparison.OrdinalIgnoreCase) >= 0) Object.DestroyImmediate(component);
        }
    }
}
