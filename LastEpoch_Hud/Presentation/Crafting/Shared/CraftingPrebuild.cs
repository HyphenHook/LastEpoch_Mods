using System;
using System.Diagnostics;
using Il2Cpp;
using LastEpoch_Hud.Scripts;
using LastEpoch_Hud.Scripts.ModUI;
using LastEpoch_Hud.Scripts.Mods.Items.Crafting;
using UnityEngine;

namespace LastEpoch_Hud.Presentation.Crafting.Shared;

/// <summary>
/// Builds the hidden Recombinator, Memory Reflector and Advanced Forge windows once the player is in the world,
/// one per half second and after the art preload, so the first time the forge is opened does not pay for it.
/// The forge panel is reached through its parent, which finds it even while the forge is closed.
/// A window that cannot be built early is simply built when it is first opened, as before.
/// </summary>
internal static class CraftingPrebuild
{
    private const string StackPath = "GUI/Panel System/Panel Stacks/Left Panel Stack";
    private const string ForgeName = "ForgePanel (Clone)";
    private const float Interval = 0.5f;
    private const int MaxAttempts = 5;

    private static readonly int[] attempts = new int[3];
    private static float nextCheck;

    internal static void Tick()
    {
        if (Time.unscaledTime < nextCheck) return;
        nextCheck = Time.unscaledTime + Interval;
        if (!ModSettings.ArtPreload.Enabled.Value) return;
        if (!Scenes.IsGameScene() || Refs_Manager.player_actor.IsNullOrDestroyed())
        {
            Array.Clear(attempts, 0, attempts.Length);
            return;
        }
        if (!ArtPreloader.Complete) return;
        int next = NextUnbuilt();
        if (next < 0) return;
        GameObject forge = FindForge();
        if (forge == null) return;
        attempts[next]++;
        var clock = Stopwatch.StartNew();
        bool built = Build(next, forge);
        if (built)
            Main.logger_instance?.Msg("[Startup] Prebuilt the " + Name(next) + " window in " + clock.ElapsedMilliseconds + " ms.");
        else if (attempts[next] >= MaxAttempts)
            Main.logger_instance?.Warning("Prebuild of the " + Name(next) + " window failed; it will build when first opened.");
    }

    private static int NextUnbuilt()
    {
        for (int i = 0; i < attempts.Length; i++)
            if (attempts[i] < MaxAttempts && !IsBuilt(i)) return i;
        return -1;
    }

    private static bool IsBuilt(int window) => window switch
    {
        0 => Items_RecombinatorWindow.IsBuilt,
        1 => Items_MemoryReflectorWindow.IsBuilt,
        _ => Items_AdvancedForgeWindow.IsBuilt,
    };

    private static bool Build(int window, GameObject forge) => window switch
    {
        0 => Items_RecombinatorWindow.Prebuild(forge),
        1 => Items_MemoryReflectorWindow.Prebuild(forge),
        _ => Items_AdvancedForgeWindow.Prebuild(forge),
    };

    private static string Name(int window) => window switch
    {
        0 => "Recombinator",
        1 => "Memory Reflector",
        _ => "Advanced Forge",
    };

    /// <summary>The forge panel whether or not it is open: Transform.Find also searches inactive children.</summary>
    private static GameObject FindForge()
    {
        GameObject stack = GameObject.Find(StackPath);
        Transform forge = stack == null ? null : stack.transform.Find(ForgeName);
        return forge == null ? null : forge.gameObject;
    }

    internal static string Inspect() =>
        "Crafting prebuild: Recombinator=" + Items_RecombinatorWindow.IsBuilt
        + ", Memory Reflector=" + Items_MemoryReflectorWindow.IsBuilt
        + ", Advanced Forge=" + Items_AdvancedForgeWindow.IsBuilt
        + " (attempts " + string.Join("/", attempts) + ").";
}
