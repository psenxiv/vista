namespace Vista.Core.Tracks.Playback;

/// <summary>The playlist laid end to end as Live plays it, and playlist time to and from an entry, pass and time.</summary>
public sealed class PlaylistTimeline
{
    private const double SameTick = 1e-6;

    private readonly PlaybackDirection[] directions;
    private readonly double[] lengths;
    private readonly IReadOnlyList<(double Arrive, double Depart)[]> points;

    /// <summary>Lays out <paramref name="items"/> whose tracks run for <paramref name="durations"/> seconds, stopping after an entry that loops forever; <paramref name="points"/> holds when each track's camera arrives at and leaves each point, in shot seconds.</summary>
    internal PlaylistTimeline(
        IReadOnlyList<PlaylistItem> items,
        IReadOnlyList<double> durations,
        IReadOnlyList<(double Arrive, double Depart)[]> points
    )
    {
        directions = items.Select(i => i.Track.Direction).ToArray();
        lengths = durations.ToArray();
        this.points = points;
        var segments = new List<PlaylistSegment>();
        var start = 0.0;
        for (var i = 0; i < items.Count; i++)
        {
            var item = items[i];
            var forever = item.Loops is null && item.Track.Loop;
            var passes = item.Loops is { } n ? Math.Max(n, 1) : 1;
            var segment = new PlaylistSegment(
                i,
                item.EntryId,
                start,
                PlaybackClock.CycleLength(item.Track.Direction, durations[i]),
                passes,
                forever
            );
            segments.Add(segment);
            start = segment.End;
            if (forever)
                break;
        }

        Segments = segments;
        Total = start;
    }

    /// <summary>One segment per entry in playing order, up to and including an entry that loops forever.</summary>
    public IReadOnlyList<PlaylistSegment> Segments { get; }

    /// <summary>The whole timeline's length in seconds.</summary>
    public double Total { get; }

    /// <summary>True when the camera is on <paramref name="segment"/> at <paramref name="time"/>: the last from its start on, since its last frame is held or it loops.</summary>
    public bool IsOn(PlaylistSegment segment, double time) =>
        time >= segment.Start && (time < segment.End || segment == Segments[^1]);

    /// <summary>The entry, pass and time at <paramref name="time"/>, clamped to the timeline; a segment's end is the next one's start, except at the very end.</summary>
    public PlaylistPosition At(double time)
    {
        var t = double.IsNaN(time) ? 0.0 : Math.Max(time, 0.0);
        if (t >= Total)
        {
            var last = Segments[^1];
            return new PlaylistPosition(last.Index, last.Passes - 1, last.PassLength);
        }

        var index = Segments.Count - 1;
        while (index > 0 && Segments[index].Start > t)
            index--;
        var segment = Segments[index];

        var into = t - segment.Start;
        var pass =
            segment.PassLength > 0.0
                ? (int)Math.Clamp(Math.Floor(into / segment.PassLength), 0, segment.Passes - 1)
                : 0;
        return new PlaylistPosition(
            index,
            pass,
            Math.Clamp(into - (pass * segment.PassLength), 0.0, segment.PassLength)
        );
    }

    /// <summary>When the camera reaches each point of <paramref name="segment"/> across its passes, in playing order, up to its end or, looping forever, <paramref name="until"/>.</summary>
    public IEnumerable<PointTick> TicksOf(PlaylistSegment segment, double until)
    {
        var (direction, length, marks) = (directions[segment.Index], lengths[segment.Index], points[segment.Index]);
        var limit = segment.LoopsForever ? until : segment.End;
        var passes =
            segment.PassLength <= 0.0 ? 1
            : segment.LoopsForever ? int.MaxValue
            : segment.Passes;
        var last = double.NegativeInfinity;
        for (var pass = 0; pass < passes; pass++)
        {
            var offset = segment.Start + (pass * segment.PassLength);
            foreach (var (time, point) in PassTicks(direction, length, marks, pass > 0))
            {
                var at = offset + time;
                if (at > limit)
                    yield break;
                if (at - last < SameTick)
                    continue;
                last = at;
                yield return new PointTick(at, point);
            }
        }
    }

    private static IEnumerable<(double Time, int Point)> PassTicks(
        PlaybackDirection direction,
        double length,
        (double Arrive, double Depart)[] marks,
        bool later
    )
    {
        // A later ping-pong pass opens on the point the way back just reached, so its first tick would repeat it.
        var from = later && direction == PlaybackDirection.PingPong && marks.Length > 1 ? 1 : 0;
        if (direction != PlaybackDirection.Reverse)
            for (var i = from; i < marks.Length; i++)
                yield return (marks[i].Arrive, i);
        if (direction == PlaybackDirection.Forward)
            yield break;
        var back = direction == PlaybackDirection.Reverse ? marks.Length - 1 : marks.Length - 2;
        var turn = direction == PlaybackDirection.Reverse ? length : 2.0 * length;
        for (var i = back; i >= 0; i--)
            yield return (turn - marks[i].Depart, i);
    }

    /// <summary>The playlist time at <paramref name="position"/>.</summary>
    public double TimeOf(PlaylistPosition position)
    {
        var segment = Segments[position.Index];
        return segment.Start + (position.Pass * segment.PassLength) + position.Time;
    }
}
