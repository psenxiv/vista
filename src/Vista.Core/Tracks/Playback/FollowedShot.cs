namespace Vista.Core.Tracks.Playback;

/// <summary>Where a track plays on a timeline it follows: from <paramref name="Start"/>, <paramref name="Passes"/> passes of <paramref name="PassLength"/> seconds, or for ever.</summary>
public sealed record FollowedShot(double Start, double PassLength, int Passes, bool Forever)
{
    /// <summary>The track's playback clock at timeline time <paramref name="time"/>: its start before it plays, its end once it's played.</summary>
    public double ClockAt(double time)
    {
        var into = time - Start;
        if (!(into > 0.0) || PassLength <= 0.0)
            return 0.0;
        if (!Forever && into >= PassLength * Passes)
            return PassLength;
        return PlaybackClock.Wrap(into, PassLength);
    }

    /// <summary>The effects' clock at timeline time <paramref name="time"/>: how long the shot has played, running on through its passes and past its end, as Live's does.</summary>
    public double EffectClockAt(double time) => time - Start > 0.0 ? time - Start : 0.0;
}
