namespace Vista.Core.Choreography;

/// <summary>Putting an actor on the ground.</summary>
public static class Footing
{
    /// <summary>The furthest, in yalms, the ground can be above or below the line between marks for an actor to stand on it.</summary>
    public const float Reach = 2f;

    /// <summary>How far above the ground, in yalms, a place still counts as on it.</summary>
    public const float Settled = 0.05f;

    /// <summary>True when a place at height <paramref name="y"/> is more than <see cref="Settled"/> above the <paramref name="ground"/> under it; with no ground found, it's on it.</summary>
    public static bool Floats(float y, float? ground) => ground is { } g && y - g > Settled;

    /// <summary>Whether a place moved from height <paramref name="from"/> to <paramref name="to"/> floats: by its new height when it was raised or lowered, otherwise as it <paramref name="floated"/>.</summary>
    public static bool FloatsAfter(bool floated, float from, float to, float? ground) =>
        MathF.Abs(to - from) > Settled ? Floats(to, ground) : floated;

    /// <summary>The height of the <paramref name="ground"/> when it's within <see cref="Reach"/> of the <paramref name="line"/>, or the line's.</summary>
    public static float Height(float line, float? ground) => ground is { } g && MathF.Abs(g - line) <= Reach ? g : line;
}
