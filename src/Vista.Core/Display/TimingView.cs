using Vista.Core.Tracks;

namespace Vista.Core.Display;

/// <summary>The stretch of the shot or playlist, in seconds, that the timing graph or a scrub bar shows.</summary>
public readonly record struct TimingView(float From, float To)
{
    /// <summary>How much one wheel notch zooms by.</summary>
    public const float ZoomPerNotch = 1.25f;

    /// <summary>The shortest stretch the graph zooms to.</summary>
    public const float MinSpan = 0.2f;

    /// <summary>Seconds or yalms past a view's edge that still count as in it, so a tick or key on the edge isn't lost to rounding.</summary>
    internal const float Slack = 1e-4f;

    /// <summary>Yalms the curve must cover across the view for it to count as moving.</summary>
    private const float FlatDistance = 1e-3f;

    /// <summary>How far short of an end, as a share of it, a view still reaches it: the view's floats can round that far off.</summary>
    private const double EndSlack = 1e-6;

    public float Span => To - From;

    /// <summary>The time <paramref name="along"/> of the way across, 0 at From and 1 at To.</summary>
    public float TimeAt(float along) => From + (along * Span);

    public static TimingView Whole(float duration) => new(0f, MathF.Max(duration, 0f));

    public bool IsWhole(float duration) => From <= 0f && To >= duration;

    /// <summary>Whether the view reaches <paramref name="end"/>, allowing for its floats' rounding.</summary>
    public bool Reaches(double end) => To >= end * (1.0 - EndSlack);

    /// <summary>This view, or null when it shows the whole shot.</summary>
    public TimingView? UnlessWhole(float duration) => IsWhole(duration) ? null : this;

    /// <summary>The times of ticks <paramref name="step"/> seconds apart across the view.</summary>
    public IReadOnlyList<float> TickTimes(float step)
    {
        var ticks = new List<float>();
        for (var k = (int)MathF.Ceiling((From / step) - Slack); k * step <= To + Slack; k++)
            ticks.Add(k * step);
        return ticks;
    }

    /// <summary>Slides the view by a drag of <paramref name="pixels"/> across a plot <paramref name="width"/> pixels wide, stopping at either end of the shot.</summary>
    public TimingView Drag(float pixels, float width, float duration) => Pan(pixels / width * Span, duration);

    /// <summary>Zooms by <paramref name="factor"/>, below 1 in and above 1 out, keeping <paramref name="anchor"/> where it is on screen and staying within the shot.</summary>
    public TimingView Zoom(float anchor, float factor, float duration)
    {
        if (!float.IsFinite(factor) || factor <= 0f || !float.IsFinite(anchor))
            return this;
        var span = Math.Clamp(Span * factor, MathF.Min(MinSpan, MathF.Max(duration, 0f)), MathF.Max(duration, 0f));
        var fraction = Fraction.Between(anchor, From, To, 0.5f);
        return Place(anchor - (fraction * span), span, duration);
    }

    /// <summary>Slides the view by <paramref name="seconds"/>, stopping at either end of the shot.</summary>
    public TimingView Pan(float seconds, float duration) =>
        float.IsFinite(seconds) ? Place(From + seconds, Span, duration) : this;

    /// <summary>The view slid just far enough to have <paramref name="time"/> in it, stopping at either end of the shot.</summary>
    public TimingView Showing(float time, float duration)
    {
        if (!float.IsFinite(time))
            return this;
        if (time < From)
            return Pan(time - From, duration);
        return time > To ? Pan(time - To, duration) : this;
    }

    /// <summary>The view kept within a shot whose length has changed.</summary>
    public TimingView Clamp(float duration) => Place(From, Span, duration);

    /// <summary>The distances the curve covers across the view; a flat stretch widens to a yalm around it.</summary>
    public (float From, float To) Distances(TrackEvaluator evaluator)
    {
        var from = evaluator.DistanceAt(From);
        var to = evaluator.DistanceAt(To);
        if (to - from >= FlatDistance)
            return (from, to);
        var middle = (from + to) / 2f;
        return (middle - 0.5f, middle + 0.5f);
    }

    private static TimingView Place(float from, float span, float duration)
    {
        var length = MathF.Max(duration, 0f);
        var width = Math.Clamp(span, 0f, length);
        var start = Math.Clamp(from, 0f, length - width);
        return new(start, start + width);
    }
}
