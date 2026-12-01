namespace Vista.Core.Display;

/// <summary>Keeps a playing playhead at the middle of a zoomed view: the view waits for it to get there, then slides with it up to the end, unless it was slid by hand since playing began.</summary>
public sealed class PlayheadFollow
{
    /// <summary>The time constant, in seconds, of the glide that brings a playhead past the middle back to it.</summary>
    public const float GlideSeconds = 0.12f;

    private float last;
    private bool wasPlaying;
    private bool held;

    /// <summary>Leaves the view where it is until playing begins again or the playhead goes back.</summary>
    public void Hold() => held = true;

    /// <summary>This frame's view, from <paramref name="view"/> and a playhead at <paramref name="time"/>, <paramref name="dt"/> seconds after the last.</summary>
    public TimingView Next(TimingView view, float time, bool playing, float dt, float length)
    {
        if (!playing || !wasPlaying || time < last)
            held = false;
        // What the playhead moved on by itself this frame, rather than by being put somewhere.
        var moved = wasPlaying ? Math.Clamp(time - last, 0f, MathF.Max(dt, 0f)) : 0f;
        (last, wasPlaying) = (time, playing);
        if (!playing || held)
            return view;

        var past = time - view.TimeAt(0.5f);
        if (time < view.From || time > view.To)
            return view.Pan(past, length);
        if (past <= 0f)
            return view;
        var left = MathF.Max(past - moved, 0f) * MathF.Exp(-dt / GlideSeconds);
        return view.Pan(past - left, length);
    }
}
