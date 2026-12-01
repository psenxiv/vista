namespace Vista.Core.Choreography;

/// <summary>The timeline's time: played by itself in View and Edit, and following Live's playlist in Live.</summary>
public sealed class TimelineClock
{
    private bool following;

    // Play or Pause pressed while following; null when Live decides.
    private bool? pressed;

    /// <summary>Seconds from the start, past the end too when the timeline is endless.</summary>
    public double Time { get; private set; }

    /// <summary>True while time moves on; while following, as of the last frame followed or the pause or seek since.</summary>
    public bool Playing { get; private set; }

    /// <summary>Where the playhead is drawn: the time, held at the end.</summary>
    public double Playhead(TimelineEnd end) => Math.Min(Time, end.Seconds);

    /// <summary>True at the end of a timeline that has one.</summary>
    public bool AtEnd(TimelineEnd end) => !end.Endless && Time > end.Seconds - TimelineLength.SameSeconds;

    /// <summary>Plays on from the time, or from 0 at the end; while following, carries on past a finished playlist and does nothing at the end.</summary>
    public void Play(TimelineEnd end)
    {
        if (following)
        {
            if (!AtEnd(end))
                pressed = true;
            return;
        }

        if (AtEnd(end))
            Time = 0.0;
        Playing = true;
    }

    /// <summary>Holds the time; while following, that lasts only once the playlist has finished.</summary>
    public void Pause()
    {
        Playing = false;
        if (following)
            pressed = false;
    }

    /// <summary>Goes to 0 and plays, or while following, goes to 0 and follows Live from there.</summary>
    public void Restart()
    {
        Time = 0.0;
        pressed = null;
        Playing = !following;
    }

    /// <summary>Goes to <paramref name="time"/>, at least 0, playing on if it was playing by itself; one that isn't finite changes nothing.</summary>
    public void Seek(double time)
    {
        if (!double.IsFinite(time))
            return;
        Time = Math.Max(time, 0.0);
        pressed = null;
        Playing &= !following;
    }

    /// <summary>Moves on by <paramref name="dt"/> when playing, outside Live and in Live with the switchboard, and back to the end when that has come before the time.</summary>
    public void Advance(double dt, TimelineEnd end)
    {
        following = false;
        pressed = null;
        // What ended the timeline later may be gone.
        if (!end.Endless)
            Time = Math.Min(Time, end.Seconds);
        MoveOn(dt, end);
    }

    /// <summary>Follows Live through a frame of <paramref name="dt"/> that took it from <paramref name="before"/> to <paramref name="after"/>.</summary>
    public void Follow(LiveTake before, LiveTake after, double dt, TimelineEnd end)
    {
        following = true;
        if (after.AtStart || after.Scrubbing || !before.Finished || !after.Finished)
            pressed = null;

        if (after.Scrubbing || after.AtStart || after.Holding)
        {
            Time = after.Scrubbing ? after.Head : 0.0;
            Playing = false;
            return;
        }

        // Live can start and move in one frame, so a take that was at its start moves on from 0.
        if (before.AtStart)
            Time = 0.0;
        Playing = pressed ?? !after.Paused;
        MoveOn(dt, end);
    }

    /// <summary>Moves on by <paramref name="dt"/> when playing, stopping at the end; one that's negative or not finite moves nothing.</summary>
    private void MoveOn(double dt, TimelineEnd end)
    {
        if (!Playing)
            return;
        if (double.IsFinite(dt) && dt > 0.0)
            Time += dt;
        if (!AtEnd(end))
            return;
        Time = end.Seconds;
        Playing = false;
    }
}
