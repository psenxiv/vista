namespace Vista.Core.Choreography;

/// <summary>Which of the body's newly loaded animations is a seated emote's, which plays beside the seat's own loop: the one as long as the emote's run.</summary>
public static class AnimationMatch
{
    /// <summary>How close, in seconds, two animations' lengths must be to be the same one.</summary>
    public const float SameLength = 0.05f;

    /// <summary>Of new animations <paramref name="lengths"/> long, the index of the first as long as <paramref name="expected"/>, believed; once <paramref name="waited"/> with none, the first, not believed; else null, to wait.</summary>
    public static (int Index, bool Trusted)? Pick(IReadOnlyList<float> lengths, double expected, bool waited)
    {
        for (var i = 0; i < lengths.Count; i++)
            if (Math.Abs(lengths[i] - expected) <= SameLength)
                return (i, true);
        return waited && lengths.Count > 0 ? (0, false) : null;
    }
}
