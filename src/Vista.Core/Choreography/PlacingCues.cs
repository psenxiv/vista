namespace Vista.Core.Choreography;

/// <summary>When placing the actors starts their animations afresh and asks for them to be taken hold of, from this frame and the last.</summary>
public sealed class PlacingCues
{
    private bool wasPlaying;
    private bool wasScrubbing;
    private double lastTime;

    /// <summary>This frame's cues: <paramref name="settled"/> is false on the first frame after the mode or GPose changed, <paramref name="scrubbed"/> is a drag of the playhead since the last frame, and <paramref name="moved"/> a jump of it.</summary>
    public (bool Restart, bool Asks, bool Scrubbing) Next(
        bool settled,
        bool scrubbed,
        bool liveScrubbing,
        bool playing,
        double time,
        bool moved
    )
    {
        var scrubbing = scrubbed || liveScrubbing;
        var plays = settled && !scrubbing && playing;
        var began = plays && !wasPlaying;
        var wentBack = plays && time < lastTime;
        var scrubs = scrubbing && (!wasScrubbing || time != lastTime);
        var restart = began || wentBack || (moved && !scrubbing) || (wasScrubbing && !scrubbing);
        var asks = began || wentBack || moved || scrubs;
        (wasPlaying, wasScrubbing, lastTime) = (playing, scrubbing, time);
        return (restart, asks, scrubbing);
    }
}
