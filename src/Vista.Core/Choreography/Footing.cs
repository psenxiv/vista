namespace Vista.Core.Choreography;

/// <summary>Putting an actor on the ground.</summary>
public static class Footing
{
    /// <summary>The furthest, in yalms, the ground can be above or below the line between marks for an actor to stand on it.</summary>
    public const float Reach = 2f;

    /// <summary>The height of the <paramref name="ground"/> when it's within <see cref="Reach"/> of the <paramref name="line"/>, or the line's.</summary>
    public static float Height(float line, float? ground) => ground is { } g && MathF.Abs(g - line) <= Reach ? g : line;
}
