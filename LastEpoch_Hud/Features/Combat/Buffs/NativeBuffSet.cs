using System;
using System.Collections.Generic;
using System.Linq;
using Il2Cpp;
using LastEpoch_Hud.Scripts.Core.Heorot;
using LastEpoch_Hud.Scripts.Mods.Character.Heorot;
using LastEpoch_Hud.Scripts.Mods.Items.Crafting;
using UnityEngine;

namespace LastEpoch_Hud.Scripts.Mods.Character.Buffs;

/// <summary>What makes one Core's set of buffs different from another's.</summary>
internal sealed class NativeBuffSetDefinition
{
    /// <summary>Names the statuses ("Lagon" gives "Lagon_Tempest") and the log lines.</summary>
    public string Key;
    /// <summary>The ID of the first status. The set takes this many consecutive IDs, one per buff.</summary>
    public byte FirstId;
    /// <summary>The Buff column of the stats file for each buff, in order.</summary>
    public string[] Buffs;
    public string[] DisplayNames;
    public string[] Icons;
    public string StatsFile;
    public string ValuesFile;
    /// <summary>Registration waits until this is true, so the game's status list is only changed one set at a time.</summary>
    public Func<bool> Ready;
    public Action<IReadOnlyDictionary<string, float>> SetValues;
    /// <summary>The wording of the lines no native stat can express, for the buff at this index.</summary>
    public Func<int, IEnumerable<string>> CustomLines = _ => Array.Empty<string>();
    /// <summary>Lines left out of the buff icon’s hover; they still show on the item.</summary>
    public Func<string, bool> InHover = _ => true;
}

/// <summary>
/// A Core's buffs, registered as native positive statuses. Their stats come from the stats CSV; the lines no native stat can
/// express are the owner's. Heorot’s and Volcanic’s sets predate this class and keep their own code.
/// </summary>
internal sealed class NativeBuffSet
{
    private readonly NativeBuffSetDefinition definition;
    private readonly Ailment[] ailments;
    private readonly string[] descriptions;
    private readonly HashSet<Sprite> ownedIcons = new();
    private List<HeorotStatRow> statRows = new();
    private bool failed;

    internal NativeBuffSet(NativeBuffSetDefinition definition)
    {
        this.definition = definition;
        int count = definition.Buffs.Length;
        if (definition.DisplayNames.Length != count || definition.Icons.Length != count)
            throw new ArgumentException("A buff set needs one name and one icon per buff.", nameof(definition));
        ailments = new Ailment[count];
        descriptions = new string[count];
        Status = "Waiting for the ailment catalog.";
    }

    internal bool Registered { get; private set; }
    internal string Status { get; private set; }
    internal int Count => ailments.Length;

    internal AilmentID Id(int index) => (AilmentID)(definition.FirstId + index);

    internal bool TryKind(int id, out int index)
    {
        index = id - definition.FirstId;
        return index >= 0 && index < ailments.Length;
    }

    internal bool IsActive(Actor actor, int index) => Registered && !actor.IsNullOrDestroyed()
        && !actor.ailmentReceiver.IsNullOrDestroyed() && actor.ailmentReceiver.hasAilment(Id(index));

    internal Sprite Icon(int index)
    {
        var icon = OrbArt.Named(definition.Icons[index]);
        if (icon != null) ownedIcons.Add(icon);
        return icon;
    }

    internal bool OwnsIcon(Sprite sprite) => sprite != null && ownedIcons.Contains(sprite);

    internal string DescriptionFor(int index) => descriptions[index];

    internal bool TryDescription(Ailment ailment, out string text)
    {
        text = null;
        if (!TryKind((int)ailment.id, out int index) || descriptions[index] == null) return false;
        text = Hover(index);
        return true;
    }

    private string Hover(int index) => string.Join("\n", descriptions[index].Split('\n').Where(definition.InHover));

    private IEnumerable<HeorotStatRow> RowsFor(int index) => statRows.Where(r =>
        string.Equals(r.Buff, definition.Buffs[index], StringComparison.OrdinalIgnoreCase));

    private void LoadData()
    {
        var errors = new List<string>();
        statRows = HeorotTable.ParseStats(EmbeddedData.Read(definition.StatsFile), errors);
        definition.SetValues(HeorotTable.ParseValues(EmbeddedData.Read(definition.ValuesFile), errors));
        foreach (string error in errors) Main.logger_instance?.Warning(definition.Key + " data: " + error);
    }

    private void BuildDescriptions()
    {
        for (int i = 0; i < descriptions.Length; i++)
        {
            var lines = new List<string>();
            foreach (var row in RowsFor(i))
            {
                try { lines.Add(HeorotBuffs.StatLine(row)); }
                catch (Exception ex)
                {
                    Main.logger_instance?.Warning(definition.Key + " native stat wording: " + ex.Message);
                    lines.Add(HeorotBuffs.PlainLine(row));
                }
            }
            lines.AddRange(definition.CustomLines(i));
            descriptions[i] = string.Join("\n", lines);
        }
    }

    internal void Tick()
    {
        if (Registered || failed || !definition.Ready() || Locales.current == Locales.Selected.Unknow) return;
        var list = AilmentList.get();
        if (list.IsNullOrDestroyed() || list.list == null) return;
        try
        {
            foreach (var ailment in list.list)
                if (!ailment.IsNullOrDestroyed() && TryKind((int)ailment.id, out _))
                    throw new InvalidOperationException("A reserved " + definition.Key + " status ID is already registered: " + ailment.id);
            var fallback = AilmentList.getAilment(AilmentID.Frenzy);
            LoadData();
            for (int i = 0; i < ailments.Length; i++)
                if (!RowsFor(i).Any() && !definition.CustomLines(i).Any()) throw new InvalidOperationException(definition.StatsFile + " has no stats for " + definition.Buffs[i] + ".");
            BuildDescriptions();
            for (int i = 0; i < ailments.Length; i++)
            {
                var ailment = ScriptableObject.CreateInstance<Ailment>();
                ailment.hideFlags = HideFlags.HideAndDontSave;
                string name = definition.Key + "_" + definition.Buffs[i];
                ailment.name = name;
                ailment.id = Id(i);
                ailment.displayName = definition.DisplayNames[i];
                ailment.instanceName = name;
                ailment.description = Core.Heorot.BuffHoverText.Description(Hover(i)); // hover: no numbers
                // Reference unit only. Applications supply their own duration (a worn Core applies it without end).
                ailment.duration = 1f;
                ailment.maxInstances = 1;
                ailment.maxStacksThatApplyBuffs = 1;
                ailment.positive = true;
                ailment.showsInBuffUI = true;
                ailment.topOfScreenDisplayType = Ailment.TopOfScreenDisplayType.Shown;
                ailment.buffScalingType = Ailment.BuffScalingType.Individual;
                if (!fallback.IsNullOrDestroyed()) ailment.iconSoftRef = fallback.iconSoftRef;
                ailment.buffs = new Il2CppSystem.Collections.Generic.List<Stats.Stat>();
                foreach (var row in RowsFor(i)) ailment.buffs.Add(HeorotBuffs.BuildStat(row));
                ailments[i] = ailment;
            }
            foreach (var ailment in ailments) list.list.Add(ailment);
            list.forceRefreshDictionary();
            for (int i = 0; i < ailments.Length; i++)
                if (AilmentList.getAilment(Id(i))?.Pointer != ailments[i].Pointer)
                    throw new InvalidOperationException("The native " + definition.Key + " status lookup failed.");
            Registered = true;
            Status = "Registered " + string.Join(", ", definition.DisplayNames) + " as native positive statuses ("
                + definition.FirstId + "–" + (definition.FirstId + ailments.Length - 1) + ").";
            Main.logger_instance?.Msg(Status);
        }
        catch (Exception ex)
        {
            failed = true;
            try
            {
                foreach (var ailment in ailments)
                    if (!ailment.IsNullOrDestroyed()) list.list.Remove(ailment);
                list.forceRefreshDictionary();
            }
            catch (Exception rollback) { ErrorLog.Report(rollback, definition.Key + " registration rollback"); }
            Status = definition.Key + " registration failed: " + ex.Message;
            ErrorLog.Report(ex, definition.Key + " buffs");
        }
    }

    /// <summary>The wearer’s increased effect of this buff (0.2 = 20%), as the game scales the buff’s stats when it is applied.</summary>
    internal float EffectOf(Actor actor, int index)
    {
        if (actor.IsNullOrDestroyed() || actor.stats.IsNullOrDestroyed()) return 0f;
        var stats = actor.stats;
        float effect = stats.GetTotalIncreased(SP.IncreasedAilmentEffect, AT.None, 0, 0)
            + stats.GetTotalIncreased(SP.EffectOfAilmentOnYou, AT.None, (byte)Id(index), 0);
        return float.IsFinite(effect) ? Math.Max(0f, effect) : 0f;
    }

    internal void Apply(Actor actor, int index, float duration)
    {
        Tick();
        if (!Registered) throw new InvalidOperationException(Status);
        if (actor.IsNullOrDestroyed() || actor.ailmentReceiver.IsNullOrDestroyed()) return;
        if (!float.IsFinite(duration) || duration <= 0) throw new ArgumentOutOfRangeException(nameof(duration));
        actor.ailmentReceiver.ApplyStackOfAilmentForDuration(ailments[index], duration, EffectOf(actor, index), actor, false);
    }

    internal void Remove(Actor actor, int index)
    {
        if (!Registered || actor.IsNullOrDestroyed() || actor.ailmentReceiver.IsNullOrDestroyed()) return;
        actor.ailmentReceiver.cleanseAilment(Id(index), false, 1f, false, false, null, 0f, false, null, true);
    }

    /// <summary>Called from HeorotBuffs’ patch of the buff icon, so the game’s method is patched only once.</summary>
    internal void ApplyIcon(BuffUIEntry entry)
    {
        if (!entry.isAilment || !TryKind(entry.id, out int index)) return;
        entry.content.overrideSprite = Icon(index);
        if (entry.maxRemainingDuration > 1e20f)
        {
            entry.noFixedDuration = true;
            entry.ignoreRemainingDuration = true;
        }
    }

    internal string Inspect(Actor actor)
    {
        string result = Status;
        for (int i = 0; i < ailments.Length; i++)
            result += "\n" + definition.DisplayNames[i] + ": " + IsActive(actor, i);
        return result;
    }
}
