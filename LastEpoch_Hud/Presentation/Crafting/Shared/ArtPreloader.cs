using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Il2Cpp;
using LastEpoch_Hud.Core.Runtime;
using LastEpoch_Hud.Scripts;
using LastEpoch_Hud.Scripts.ModUI;
using LastEpoch_Hud.Scripts.Mods.Items.Crafting;

namespace LastEpoch_Hud.Presentation.Crafting.Shared;

/// <summary>
/// Reads the mod's embedded art ahead of its first use, a little each frame, so opening a panel for the first time
/// does not stall on decoding images. It starts at the character select screen, where nothing else is going on, and
/// keeps going through the game's loading screen (more per frame while the player is not in the world yet).
/// The small art that panels and icons need comes first; the large effect sheets come last.
/// </summary>
internal static class ArtPreloader
{
    private const string Generated = "g:";
    private const string Recombinator = "r:";
    private static readonly TimeSpan MenuBudget = TimeSpan.FromMilliseconds(8);
    private static readonly TimeSpan LoadingBudget = TimeSpan.FromMilliseconds(20);
    private static readonly TimeSpan InWorldBudget = TimeSpan.FromMilliseconds(3);

    private static PreloadQueue queue;
    private static bool reported;

    internal static bool Complete => queue != null && queue.IsComplete;

    internal static void Tick()
    {
        if (queue != null && queue.IsComplete) return;
        if (!ModSettings.ArtPreload.Enabled.Value) return;
        if (!Scenes.IsCharacterSelection() && !Scenes.IsGameScene()) return;
        try
        {
            queue ??= Build();
            queue.Step(Load, Budget());
            if (queue.IsComplete) Report();
        }
        catch (Exception ex)
        {
            // Preloading is an optimisation only: stop rather than risk the game.
            queue = new PreloadQueue(Array.Empty<string>());
            Main.logger_instance?.Warning("Art preload stopped: " + ex.Message);
        }
    }

    private static TimeSpan Budget()
    {
        if (!Scenes.IsGameScene()) return MenuBudget;
        return Refs_Manager.player_actor.IsNullOrDestroyed() ? LoadingBudget : InWorldBudget;
    }

    private static PreloadQueue Build()
    {
        var keys = PreloadOrder.SmallestFirst(OrbArt.EmbeddedSizes()).Select(name => Generated + name).ToList();
        keys.AddRange(RecombKit.AllKeys().Select(key => Recombinator + key));
        return new PreloadQueue(keys);
    }

    private static bool Load(string key)
    {
        if (key.StartsWith(Generated, StringComparison.Ordinal)) return OrbArt.Preload(key.Substring(Generated.Length));
        return RecombArt.Get(key.Substring(Recombinator.Length)) != null;
    }

    private static void Report()
    {
        if (reported) return;
        reported = true;
        Main.logger_instance?.Msg("[Startup] Art preload: " + queue.Done + " images in " + (int)queue.Spent.TotalMilliseconds
            + " ms of frame time" + (queue.Failed > 0 ? ", " + queue.Failed + " could not be read" : "") + ".");
    }

    internal static string Inspect() => queue == null
        ? "Art preload has not started."
        : "Art preload: " + queue.Done + "/" + queue.Total + " done, " + queue.Failed + " failed, "
            + (int)queue.Spent.TotalMilliseconds + " ms spent.";
}
