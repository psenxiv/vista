using Vista.Core.Camera;
using Vista.Core.Tracks.Aiming;
using Vista.Core.Tracks.Effects;

namespace Vista.Core.Tracks.Playback;

/// <summary>Plays playlist entries in turn with a cut between them, carrying time over; at the end holds the last frame, or wraps to the first entry when looping.</summary>
public sealed class PlaylistPlayback
{
    private readonly IReadOnlyList<PlaylistItem> items;
    private readonly TrackEvaluator[] evaluators;
    private readonly bool loops;
    private readonly AimTracker aim;
    private double clock;

    /// <summary>Seconds the playing entry has played for its effects' sway, running on while the last entry holds its end.</summary>
    private double effectClock;
    private bool shownFirstFrame;
    private bool atPassEnd;
    private bool moved;

    /// <summary>Plays <paramref name="items"/> from the first, wrapping at the end when <paramref name="loops"/>; <paramref name="targets"/> finds watched or followed characters. Refused when empty.</summary>
    public PlaylistPlayback(IReadOnlyList<PlaylistItem> items, bool loops = false, NearbyCharacters? targets = null)
    {
        if (items.Count == 0)
            throw new ArgumentException("A playlist needs an entry to play.");
        this.items = items;
        this.loops = loops;
        evaluators = items.Select(i => new TrackEvaluator(i.Track)).ToArray();
        Timeline = new PlaylistTimeline(
            items,
            evaluators.Select(e => e.Duration).ToArray(),
            evaluators.Select((e, i) => PointTimes(e, items[i].Track)).ToArray()
        );
        aim = new AimTracker(targets);
    }

    private static (double Arrive, double Depart)[] PointTimes(TrackEvaluator evaluator, Track track) =>
        Enumerable
            .Range(0, track.Points.Count)
            .Select(p => evaluator.PointSpan(p))
            .Select(span => ((double)span.Arrive, (double)span.Depart))
            .ToArray();

    /// <summary>The playlist laid end to end, as the playhead crosses it.</summary>
    public PlaylistTimeline Timeline { get; }

    /// <summary>The index of the entry playing, among the items.</summary>
    public int Index { get; private set; }

    /// <summary>The Id of the entry playing.</summary>
    public Guid EntryId => items[Index].EntryId;

    /// <summary>The last frame played, before Handheld and Shake swayed it.</summary>
    public CameraState? SteadyFrame { get; private set; }

    /// <summary>True once the last entry has finished; its last frame holds.</summary>
    public bool IsFinished { get; private set; }

    /// <summary>True on the first entry's first frame, until time moves on from it.</summary>
    public bool AtStart => Index == 0 && clock == 0.0 && !moved;

    /// <summary>The playing entry's track length in seconds.</summary>
    public double ShotLength => evaluators[Index].Duration;

    /// <summary>Where the camera is in the playing entry's track.</summary>
    public double ShotTime => PlaybackClock.ShotTime(Direction, ShotLength, PassClock);

    /// <summary>Where playback is: the playing entry, its loop pass, and the seconds into that pass; an entry looping forever stays on its first pass.</summary>
    public PlaylistPosition Position => new(Index, Pass, PassClock);

    /// <summary>Seconds through the playlist; over an entry looping forever it goes round that entry's segment.</summary>
    public double PlaylistTime => Timeline.TimeOf(Position);

    /// <summary>Moves on by <paramref name="dt"/>, cutting to later entries as earlier ones finish, and returns the frame; a cut starts the smoothing afresh, and a repeat that moves the camera only the up.</summary>
    public CameraState? Advance(float dt)
    {
        // A zero-length first entry gets its own frame before time starts moving.
        if (Index == 0 && !shownFirstFrame)
        {
            shownFirstFrame = true;
            if (Total == 0)
                return Frame(dt);
        }

        var step = Math.Max(dt, 0f);
        var from = PassClock;
        effectClock += step;
        if (!IsFinished)
            clock += step;
        if (step > 0f)
        {
            atPassEnd = false;
            moved = true;
        }

        var wrapped = false;
        var cut = false;
        // A frame that doesn't move the clock never cuts, so a seek to an entry's end holds there.
        while (step > 0f && !IsFinished && clock >= Total)
        {
            if (Index == items.Count - 1)
            {
                if (!loops)
                {
                    clock = Total;
                    IsFinished = true;
                    break;
                }

                // One wrap per Advance, so a very long frame or a playlist with no length never spins.
                if (wrapped)
                {
                    Index = 0;
                    clock = 0;
                    cut = true;
                    break;
                }

                wrapped = true;
                clock -= Total;
                Index = 0;
                cut = true;
            }
            else
            {
                clock -= Total;
                Index++;
                cut = true;
            }

            // A zero-length entry is shown for the frame it's reached on.
            if (Total == 0)
            {
                clock = 0;
                break;
            }
        }

        if (cut)
        {
            aim.Reset();
            effectClock = clock;
        }
        else if (!IsFinished && evaluators[Index].CutsAtWrap && PlaybackClock.Wrapped(Cycle, from, step, PassClock))
        {
            aim.ForgetUp();
        }

        return Frame(dt);
    }

    /// <summary>The playing entry's frame now, aimed at its target, then swayed by its effects.</summary>
    private CameraState? Frame(float dt)
    {
        var evaluator = evaluators[Index];
        var track = items[Index].Track;
        var time = ShotTime;
        SteadyFrame = aim.Frame(evaluator, track, time, Math.Max(dt, 0f));
        var segment = Timeline.Segments[Index];
        var passes = segment.LoopsForever ? double.PositiveInfinity : segment.Passes;
        return SteadyFrame is { } frame ? EffectMotion.Apply(frame, track, evaluator, time, effectClock, passes) : null;
    }

    /// <summary>Cuts to the entry and time at <paramref name="time"/> through the playlist; the very end holds the last frame until the clock moves on; with <paramref name="moved"/>, it isn't at the start even when it lands there. The smoothing starts afresh.</summary>
    public void SeekPlaylist(double time, bool moved = false)
    {
        var position = Timeline.At(time);
        Index = position.Index;
        clock = (position.Pass * Cycle) + position.Time;
        effectClock = clock;
        atPassEnd = position.Time >= Cycle;
        IsFinished = !loops && Index == items.Count - 1 && clock >= Total;
        this.moved = moved;
        aim.Reset();
    }

    /// <summary>Goes back to the first entry's start; the smoothing starts afresh.</summary>
    public void Restart()
    {
        Index = 0;
        clock = 0;
        effectClock = 0.0;
        IsFinished = false;
        shownFirstFrame = false;
        atPassEnd = false;
        moved = false;
        aim.Reset();
    }

    private PlaybackDirection Direction => items[Index].Track.Direction;

    private double Cycle => PlaybackClock.CycleLength(Direction, ShotLength);

    /// <summary>How long the playing entry plays: its segment's length, or for good when it loops forever.</summary>
    private double Total =>
        Timeline.Segments[Index] is { LoopsForever: false } segment ? segment.Length : double.PositiveInfinity;

    /// <summary>The loop pass the playing entry is on, from 0; a pass's end counts as that pass.</summary>
    private int Pass
    {
        get
        {
            var cycle = Cycle;
            if (cycle <= 0.0)
                return 0;
            var passes = Timeline.Segments[Index].Passes;
            return (int)Math.Clamp(Math.Round((clock - PassClock) / cycle), 0, passes - 1);
        }
    }

    /// <summary>The clock within the loop pass the playing entry is on; a finished entry, or one seeked to a pass's end, sits at that pass's end.</summary>
    private double PassClock
    {
        get
        {
            var cycle = Cycle;
            if (atPassEnd || (!double.IsInfinity(Total) && clock >= Total))
                return cycle;
            return PlaybackClock.Wrap(clock, cycle);
        }
    }
}
