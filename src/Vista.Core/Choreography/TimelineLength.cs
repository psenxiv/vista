using Vista.Core.Tracks.Playback;

namespace Vista.Core.Choreography;

/// <summary>How long the timeline the actors and the playlist share is.</summary>
public static class TimelineLength
{
    /// <summary>The shortest timeline, in seconds.</summary>
    public const double MinSeconds = 10.0;

    /// <summary>Times on the timeline closer than this many seconds are the same.</summary>
    public const double SameSeconds = 0.001;

    /// <summary>How long after its last flag a row of flags counts for, in seconds, so the flag's name isn't cut off at the timeline's end.</summary>
    public const double FlagRoomSeconds = 2.0;

    /// <summary>The time the timeline must reach for every flag of <paramref name="actor"/> and its name to show: the last flag of any row plus <see cref="FlagRoomSeconds"/>, or 0 for an actor with none.</summary>
    public static double FlagsEnd(Actor actor)
    {
        var last = -1.0;
        if (actor.Targets.Count > 0)
            last = Math.Max(last, actor.Targets.Points[^1].Time);
        if (actor.Expressions.Count > 0)
            last = Math.Max(last, actor.Expressions.Points[^1].Time);
        if (actor.Sitting.Count > 0)
            last = Math.Max(last, actor.Sitting.Points[^1].Time);
        return last < 0.0 ? 0.0 : last + FlagRoomSeconds;
    }

    /// <summary>The end from each actor's schedule's end and whether it's endless, and the playlist, null when there's no row; a playlist or last entry that loops counts one round.</summary>
    public static TimelineEnd Of(
        IReadOnlyList<(double End, bool Endless)> actions,
        PlaylistTimeline? playlist,
        bool playlistLoops
    )
    {
        var seconds = Math.Max(MinSeconds, playlist?.Total ?? 0.0);
        var endless = playlist is not null && (playlistLoops || playlist.Segments[^1].LoopsForever);
        for (var i = 0; i < actions.Count; i++)
        {
            seconds = Math.Max(seconds, actions[i].End);
            endless |= actions[i].Endless;
        }

        return new TimelineEnd(seconds, endless);
    }
}
