using LastEpoch_Hud.Application.Runtime;
using UnityEngine;

namespace LastEpoch_Hud.Scripts.Mods.Diagnostics;

/// <summary>
/// Writes a log line when a frame hitches: how long it took, how much of it the mod's own tick was, and what the mod last
/// did. A hitch with a small mod share and no recent event is not coming from the mod's tick.
/// </summary>
internal static class StutterWatch
{
    private const float Floor = .03f; // seconds: below this a frame is not felt as a hitch
    private const int MaxLines = 60;
    private static float typical = 1f / 60f;
    private static string lastEvent = "nothing";
    private static int eventFrame = -1000, lines;
    private static double previousTick, previousWorst;
    private static string previousName;

    internal static void Mark(string what)
    {
        lastEvent = what;
        eventFrame = Time.frameCount;
    }

    internal static void Tick(ModRuntime runtime)
    {
        float frame = Time.unscaledDeltaTime;
        // This frame's length is the time since the last one, so it is matched with the last tick's figures.
        double tick = previousTick, worst = previousWorst;
        string name = previousName;
        previousTick = runtime.LastTickMilliseconds;
        previousWorst = runtime.SlowestModuleMilliseconds;
        previousName = runtime.SlowestModule;
        if (!Scenes.IsGameScene() || frame > .5f) return; // loading screens are not stutters
        bool hitch = frame > Floor && frame > typical * 2f;
        if (!hitch) typical = Mathf.Lerp(typical, frame, .05f);
        if (!hitch || lines >= MaxLines) return;
        lines++;
        Main.logger_instance?.Msg("Stutter: frame " + (frame * 1000f).ToString("F0") + " ms (usual " + (typical * 1000f).ToString("F0")
            + "); mod tick " + tick.ToString("F1") + " ms, slowest " + name + " " + worst.ToString("F1")
            + " ms; last event: " + lastEvent + " " + (Time.frameCount - eventFrame) + " frames ago.");
    }
}
