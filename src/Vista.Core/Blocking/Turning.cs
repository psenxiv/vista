using Vista.Core.Camera;

namespace Vista.Core.Blocking;

/// <summary>How an actor turns from one rotation to another.</summary>
internal static class Turning
{
    /// <summary>How long a turn takes.</summary>
    public const double Seconds = 0.25;

    /// <summary>Rotations closer than this, in radians, count as the same.</summary>
    private const float Tolerance = 0.5f * Angles.Degree;

    /// <summary>The angle wrapped to (−π, π].</summary>
    public static float Wrap(float angle)
    {
        var wrapped = Angles.Wrap(angle);
        return wrapped <= -MathF.PI ? MathF.PI : wrapped;
    }

    /// <summary>The signed angle to turn through, the short way, left for half a turn, or 0 when the rotations count as the same.</summary>
    public static float Sweep(float from, float to)
    {
        var delta = Angles.Delta(from, to);
        if (MathF.Abs(delta) < Tolerance)
            return 0f;
        return MathF.PI + delta < Tolerance ? delta + MathF.Tau : delta;
    }
}
