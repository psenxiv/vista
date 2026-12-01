using Vista.Core.Editing;
using Vista.Core.Scenes;
using Vista.Core.Tracks;
using Vista.Core.Tracks.Playback;
using static System.FormattableString;

namespace Vista.Core.Display;

/// <summary>The scrub bar over the whole shot of the track or playlist with id <paramref name="playing"/>, or the stretch of it <paramref name="view"/> zooms to: where times fall along it, its pass ticks, and its entries' labels.</summary>
public sealed class PlaylistScrub(PlaylistTimeline timeline, Scene scene, Guid playing, TimingView? view = null)
{
    /// <summary>How far short of the playlist's end, as a share of it, a view still reaches it: the view's floats can round that far off.</summary>
    internal const double EndSlack = 1e-6;

    private readonly TimingView shown = view ?? TimingView.Whole((float)timeline.Total);

    /// <summary>The time at the bar's far end, the playlist's own when the view reaches it.</summary>
    private double End => shown.To >= timeline.Total * (1.0 - EndSlack) ? timeline.Total : shown.To;

    /// <summary>How far along the bar <paramref name="time"/> falls, from 0 to 1, held at the ends outside the view; 0 when the view has no length.</summary>
    public float FractionOf(double time) =>
        shown.Span > 0f ? (float)Math.Clamp((time - shown.From) / shown.Span, 0.0, 1.0) : 0f;

    /// <summary>Whether any of <paramref name="segment"/> is within the view.</summary>
    public bool Visible(PlaylistSegment segment) => segment.End > shown.From && segment.Start < shown.To;

    /// <summary>Whether <paramref name="time"/> is within the view, so the head shows.</summary>
    public bool Shows(double time) => time >= shown.From && time <= End;

    /// <summary>The playlist time <paramref name="fraction"/> of the way along the bar.</summary>
    public double TimeAt(float fraction) =>
        fraction >= 1f ? End : shown.From + (Fraction.Clamp(fraction) * (double)shown.Span);

    /// <summary>The segment <paramref name="fraction"/> of the way along the bar.</summary>
    public PlaylistSegment SegmentAt(float fraction) => timeline.Segments[timeline.At(TimeAt(fraction)).Index];

    /// <summary>Where each of <paramref name="segment"/>'s passes after the first starts, as fractions of the bar, for those within the view.</summary>
    public IEnumerable<float> PassTicks(PlaylistSegment segment) =>
        Enumerable
            .Range(1, segment.Passes - 1)
            .Select(k => segment.Start + (k * segment.PassLength))
            .Where(Shows)
            .Select(FractionOf);

    /// <summary>A playlist's segment as its entry's number in the playlist and its track's name, as "3 · Hairpin"; a track's as its name; null when the scene no longer has them.</summary>
    public string? Label(PlaylistSegment segment)
    {
        if (SceneEditing.TryGet(scene, playing, out var played))
            return played.Name;
        if (!PlaylistEditing.TryGet(scene, playing, out var playlist))
            return null;
        var entries = playlist.Entries;
        var index = ListEdit.IndexOf(entries, e => e.Id == segment.EntryId);
        return index >= 0 && SceneEditing.TryGet(scene, entries[index].TrackId, out var track)
            ? Invariant($"{index + 1} · {track.Name}")
            : null;
    }
}
