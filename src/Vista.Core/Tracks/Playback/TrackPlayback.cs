using Vista.Core.Camera;
using Vista.Core.Tracks.Aiming;
using Vista.Core.Tracks.Effects;

namespace Vista.Core.Tracks.Playback;

/// <summary>Advances a track's playback clock frame by frame, by its direction and loop setting.</summary>
public sealed class TrackPlayback
{
    /// <summary>How much further than a frame the clock may be put on by before it's a jump, in seconds: rounding.</summary>
    private const double JumpSlack = 1e-6;

    private readonly Track _track;
    private readonly TrackEvaluator _evaluator;
    private readonly AimTracker aim;
    private double _clock;

    /// <summary>Seconds the shot has played for its effects' sway, running on while a finished shot holds its end and never wrapped.</summary>
    private double effectClock;

    /// <summary>The frame time <see cref="At"/> was last given.</summary>
    private double lastStep;

    /// <summary>Where the camera is in the shot, from 0 to <see cref="TrackEvaluator.Duration"/>.</summary>
    public double ShotTime => PlaybackClock.ShotTime(_track.Direction, _evaluator.Duration, _clock);

    /// <summary>The track's length in seconds.</summary>
    public double ShotLength => _evaluator.Duration;

    /// <summary>The last frame played, before Handheld and Shake swayed it.</summary>
    public CameraState? SteadyFrame { get; private set; }

    /// <summary>True once a track that doesn't loop has reached the end of its cycle; never true for one that loops.</summary>
    public bool IsFinished { get; private set; }

    /// <summary>Starts <paramref name="track"/>, a track in the world, at the start of its cycle; <paramref name="targets"/> finds a watched or followed character.</summary>
    public TrackPlayback(Track track, NearbyCharacters? targets = null)
    {
        _track = track;
        _evaluator = new TrackEvaluator(track);
        aim = new AimTracker(targets);
    }

    /// <summary>Adds <paramref name="dt"/> to the clock, stops it at the end of the cycle or wraps it once it moves past, a Forward or Reverse wrap starting the up afresh, and evaluates the shot time.</summary>
    public CameraState? Advance(float dt)
    {
        var cycle = Cycle;
        var step = Math.Max(dt, 0f);
        var next = _clock + step;
        effectClock += step;

        if (_track.Loop)
        {
            if (step > 0f)
            {
                var from = _clock;
                _clock = PlaybackClock.Wrap(next, cycle);
                if (PlaybackClock.CutsBack(_track.Direction, cycle, from, step, _clock))
                    aim.ForgetUp();
            }
        }
        else if (next >= cycle)
        {
            _clock = cycle;
            IsFinished = true;
        }
        else
        {
            _clock = next;
        }

        return Frame(step);
    }

    /// <summary>Puts the clock at <paramref name="clock"/>, kept within the cycle, and the effects' clock at <paramref name="effects"/>, and evaluates the shot there, the smoothing moved on by <paramref name="dt"/>; a jump starts the up afresh.</summary>
    public CameraState? At(double clock, double effects, float dt)
    {
        var step = Math.Max(dt, 0f);
        var to = Math.Clamp(double.IsFinite(clock) ? clock : 0.0, 0.0, Cycle);
        if (Jumps(to, step))
            aim.ForgetUp();
        lastStep = step;
        _clock = to;
        effectClock = double.IsFinite(effects) ? Math.Max(effects, 0.0) : 0.0;
        IsFinished = false;
        return Frame(step);
    }

    /// <summary>True when putting the clock at <paramref name="to"/> goes back, or on by more than a frame; Ping-pong going round to its start goes on.</summary>
    private bool Jumps(double to, double step)
    {
        var moved = to - _clock;
        if (moved < 0.0 && _track.Direction == PlaybackDirection.PingPong)
            moved += Cycle;
        // A timeline moves on after the frame it's read for, so its time is a frame behind.
        return moved < 0.0 || moved > Math.Max(step, lastStep) + JumpSlack;
    }

    /// <summary>Puts the clock back to the start of the cycle, clears <see cref="IsFinished"/> and starts the smoothing afresh.</summary>
    public void Restart()
    {
        aim.Reset();
        _clock = 0.0;
        effectClock = 0.0;
        IsFinished = false;
    }

    /// <summary>Jumps to shot time <paramref name="time"/>, clamped to the shot, keeping a Ping-pong shot's pass; a seek to the end of a looping cycle stays there until the clock moves on. The smoothing starts afresh.</summary>
    public void Seek(double time)
    {
        aim.Reset();
        var length = _evaluator.Duration;
        var onReturn = PlaybackClock.OnReturnPass(_track.Direction, length, _clock);
        _clock = PlaybackClock.ClockFor(_track.Direction, length, time, onReturn);
        effectClock = ShotTime;
        IsFinished = !_track.Loop && _clock >= Cycle;
    }

    /// <summary>The shot's frame now, aimed, then swayed by its effects.</summary>
    private CameraState? Frame(float dt)
    {
        var time = ShotTime;
        SteadyFrame = aim.Frame(_evaluator, _track, time, dt);
        return SteadyFrame is { } frame
            ? EffectMotion.Apply(
                frame,
                _track,
                _evaluator,
                time,
                effectClock,
                _track.Loop ? double.PositiveInfinity : 1.0
            )
            : null;
    }

    private double Cycle => PlaybackClock.CycleLength(_track.Direction, _evaluator.Duration);
}
