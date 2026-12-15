namespace LastEpoch_Hud.Scripts.Core.Curses;

/// <summary>The circle around the character that curses enemies.</summary>
public static class CurseZoneRules
{
    /// <summary>
    /// How far past the edge a cursed enemy must be to have left, in metres, so one standing on the edge is not cursed and
    /// freed over and over.
    /// </summary>
    public const float LeaveMargin = 1f;

    /// <summary>Whether a cursed enemy this far from the character (along the ground) has left the zone.</summary>
    public static bool HasLeft(float dx, float dz, float radius)
    {
        float edge = radius + LeaveMargin;
        return dx * dx + dz * dz > edge * edge;
    }
}
