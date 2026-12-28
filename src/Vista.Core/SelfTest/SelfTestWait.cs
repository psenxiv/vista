#if DEBUG
using Vista.Core.Choreography;
using Vista.Core.Display;

namespace Vista.Core.SelfTest;

/// <summary>Watches <paramref name="what"/> play from <paramref name="head"/> seconds at <paramref name="began"/>, a time in milliseconds, for it standing still or not having finished within <paramref name="limit"/> milliseconds, null for no limit.</summary>
public sealed class SelfTestWait(string what, long began, double head, long? limit = null)
{
    /// <summary>How long, in milliseconds, each step waited for is given, and what plays to move on: taking hold is tried every quarter of a second.</summary>
    public const long Step = 5000;

    // Null until it has moved.
    private long? movedAt;

    /// <summary>Where it was when last seen, in seconds.</summary>
    public double Head { get; private set; } = head;

    /// <summary>Why it can't be waited for any longer, seen at <paramref name="at"/> seconds at the time <paramref name="now"/>, or null while it can; <paramref name="where"/> says where it is, null for its time.</summary>
    public string? See(long now, double at, string? where = null)
    {
        if (at != Head)
            (Head, movedAt) = (at, now);
        where ??= $"at {Units.Seconds(Head)}";
        return now - (movedAt ?? began) > Step ? $"{what} stood still {where}"
            : now - began > limit ? $"{what} hadn't finished after {limit / 1000} s, {where}"
            : null;
    }

    /// <summary>Why it isn't finished once it has stopped, seen at <paramref name="at"/> seconds of <paramref name="end"/>, or null when it is.</summary>
    public string? Stopped(double at, double end) =>
        at < end - TimelineLength.SameSeconds ? $"{what} stopped playing at {Units.Seconds(at)}, before its end" : null;
}
#endif
