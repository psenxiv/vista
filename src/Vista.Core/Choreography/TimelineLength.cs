using Vista.Core.Tracks.Playback;

namespace Vista.Core.Choreography;

/// <summary>How long the timeline the actors and the playlist share is.</summary>
public static class TimelineLength
{
    /// <summary>The shortest timeline, in seconds.</summary>
    public const double MinSeconds = 10.0;

    /// <summary>Times on the timeline closer than this many seconds are the same.</summary>
    public const double SameSeconds = 0.001;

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
