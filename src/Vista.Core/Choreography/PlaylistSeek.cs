using Vista.Core.Tracks.Playback;

namespace Vista.Core.Choreography;

/// <summary>Where the playlist is at a time on the timeline.</summary>
public static class PlaylistSeek
{
    /// <summary>The playlist time at <paramref name="time"/>: past one round, its end, or round the last entry or the playlist when either loops, with the exact end of a round its last frame; a time that isn't finite is the start.</summary>
    public static double At(PlaylistTimeline playlist, bool loops, double time)
    {
        if (!double.IsFinite(time))
            return 0.0;
        if (time <= playlist.Total)
            return Math.Max(time, 0.0);

        var last = playlist.Segments[^1];
        var start =
            last.LoopsForever ? last.Start
            : loops ? 0.0
            : playlist.Total;
        var round = playlist.Total - start;
        var into = PlaybackClock.Wrap(time - start, round);
        return into < TimelineLength.SameSeconds ? playlist.Total : start + into;
    }

    /// <summary>The playlist time <paramref name="time"/> into the first of <paramref name="entries"/> it plays, kept within that entry's first pass, or null when it plays none of them.</summary>
    public static double? OfShot(PlaylistTimeline playlist, IReadOnlySet<Guid> entries, double time)
    {
        foreach (var segment in playlist.Segments)
            if (entries.Contains(segment.EntryId))
                return segment.Start + Math.Clamp(double.IsFinite(time) ? time : 0.0, 0.0, segment.PassLength);
        return null;
    }
}
