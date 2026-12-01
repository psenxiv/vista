using System.Numerics;

namespace Vista.Core.Editing;

/// <summary>Tells a second click soon after another, and near it, from a first.</summary>
public sealed class DoubleClick
{
    /// <summary>Seconds and pixels apart two clicks can be, as ImGui has them by default.</summary>
    public const double MaxSeconds = 0.3;
    public const float MaxDistance = 6f;

    private (Vector2 At, double Time)? first;

    /// <summary>True when a click now makes a double one; the next is then a first again.</summary>
    public bool Click(Vector2 at, double time)
    {
        if (first is { } before && time - before.Time <= MaxSeconds && Vector2.Distance(at, before.At) <= MaxDistance)
        {
            first = null;
            return true;
        }

        first = (at, time);
        return false;
    }

    /// <summary>Forgets a first click.</summary>
    public void Reset() => first = null;
}
