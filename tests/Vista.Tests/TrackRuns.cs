using System.Numerics;
using Vista.Core.Camera;
using Vista.Core.Tracks;
using Vista.Core.Tracks.Aiming;
using Vista.Core.Tracks.Playback;
using static Vista.Tests.Fixtures;

namespace Vista.Tests;

/// <summary>Playing tracks in tests and measuring how they move: runs, the clocks that step through them, and their measures.</summary>
internal static class TrackRuns
{
    /// <summary>A 60 fps frame, in seconds.</summary>
    internal const double FrameSeconds = 1.0 / 60.0;

    /// <summary>A millisecond, in seconds: the fine fixed step.</summary>
    internal const double Millisecond = 1e-3;

    /// <summary>The most the picture may turn about its own centre from one 60 fps frame to the next beyond what keeping level asks of it (<see cref="SnapFinder.SpinPerTurn"/>): 360° a second.</summary>
    internal const float PictureSpinLimit = 6f * Deg;

    /// <summary>The largest value a measure took and when, in seconds; not a number when it isn't.</summary>
    internal readonly record struct Peak(float Value, double Time);

    /// <summary>A frame a clock played, if the player gave one, and the time it was played at.</summary>
    internal readonly record struct Played(CameraState? Frame, double Time);

    /// <summary>A track, or hand-made motion, played over time: its frame at any moment, how long it lasts, and when it reaches and leaves each point.</summary>
    internal sealed class Run
    {
        private readonly Func<double, CameraState> frame;
        private readonly double[] arrive;
        private readonly double[] depart;
        private readonly SnapFinder finder;

        /// <summary>A track played as the evaluator plays it, aimed at the track's own aim point.</summary>
        internal Run(Track track)
        {
            var evaluator = new TrackEvaluator(track);
            var target = AimTracker.AimPoint(track, null);
            frame = t => evaluator.Evaluate(t, target)!.Value;
            Duration = evaluator.Duration;
            finder = new SnapFinder(frame, Duration);
            var points = Enumerable.Range(0, track.Points.Count).ToArray();
            arrive = [.. points.Select(p => (double)evaluator.PointSeconds(p))];
            depart =
            [
                .. points.Select(p =>
                    (double)
                        evaluator
                            .Keys[TrackEditing.PointKey(track, p) + (TrackEditing.HoldSeconds(track, p) > 0f ? 1 : 0)]
                            .Time
                ),
            ];
        }

        /// <summary>A playlist entry played from its start through all its passes at 60 fps, watching or following <paramref name="targets"/>, with no points.</summary>
        internal Run(PlaylistItem item, NearbyCharacters targets)
            : this(Playing(new PlaylistPlayback([item], targets: targets), out var duration), duration) { }

        /// <summary>The frame <paramref name="playback"/> shows at a time, played there from the start at 60 fps, and how long it lasts.</summary>
        private static Func<double, CameraState> Playing(PlaylistPlayback playback, out double duration)
        {
            duration = playback.Timeline.Total;
            return time =>
            {
                playback.Restart();
                var shown = playback.Advance(0f);
                for (var at = 0.0; at < time; at += FrameSeconds)
                    shown = playback.Advance((float)Math.Min(FrameSeconds, time - at));
                return shown!.Value;
            };
        }

        /// <summary>Hand-made motion of <paramref name="duration"/> seconds, with no points.</summary>
        internal Run(Func<double, CameraState> frame, double duration)
        {
            this.frame = frame;
            Duration = duration;
            finder = new SnapFinder(frame, duration);
            arrive = [];
            depart = [];
        }

        /// <summary>The run's length, in seconds.</summary>
        internal double Duration { get; }

        /// <summary>The frame at <paramref name="time"/>.</summary>
        internal CameraState At(double time) => frame(time);

        /// <summary>When the camera reaches point <paramref name="point"/>.</summary>
        internal double Arrive(int point) => arrive[point];

        /// <summary>When the camera leaves point <paramref name="point"/>: the end of its hold, or its arrival.</summary>
        internal double Depart(int point) => depart[point];

        /// <summary>The run as a clock: each call plays the frame at the time reached and moves on by the step given, the last frame played at the end, then null.</summary>
        internal Func<float, Played?> Clock()
        {
            var time = 0.0;
            var ended = false;
            return dt =>
            {
                if (ended)
                    return null;
                var at = Math.Min(time, Duration);
                ended = at >= Duration;
                time += dt;
                return new Played(At(at), at);
            };
        }

        /// <inheritdoc cref="SnapFinder.FacingSteps"/>
        internal IReadOnlyList<MotionStep> FacingSteps() => finder.FacingSteps();

        /// <inheritdoc cref="SnapFinder.UpSteps"/>
        internal IReadOnlyList<MotionStep> UpSteps() => finder.UpSteps();

        /// <inheritdoc cref="SnapFinder.PictureSteps"/>
        internal IReadOnlyList<MotionStep> PictureSteps() => finder.PictureSteps();

        /// <inheritdoc cref="SnapFinder.Snaps"/>
        internal IReadOnlyList<string> Snaps() => finder.Snaps();

        /// <summary>The most the picture turns about its own centre between 60 fps frames beyond <see cref="SnapFinder.SpinPerTurn"/> times the facing's own turn, in radians: a whip, where the picture turns though the view barely does. Not a number once any frame isn't.</summary>
        internal float LargestTwist() => LargestTwistAt().Value;

        /// <summary><see cref="LargestTwist"/> and the later frame's time.</summary>
        internal Peak LargestTwistAt() =>
            LargestChangeAt(
                Every(FrameSeconds, 0.0, Duration),
                At,
                (a, b) =>
                    Twist(a.Forward, a.Up, b.Forward, b.Up)
                    - (SnapFinder.SpinPerTurn * Vectors.AngleBetween(a.Forward, b.Forward))
            );

        /// <summary>The furthest the picture leans off level in any 60 fps frame, in radians: how far its right side is above or below its middle.</summary>
        internal float LargestTilt() =>
            Largest(
                Every(FrameSeconds, 0.0, Duration),
                t =>
                {
                    var at = At(t);
                    return MathF.Asin(MathF.Min(MathF.Abs(Vector3.Cross(at.Forward, at.Up).Y), 1f));
                }
            );

        /// <summary>The largest turn of the facing between samples <paramref name="step"/> seconds apart from <paramref name="from"/> to <paramref name="to"/>, as the distance between unit directions, 2·sin(θ/2).</summary>
        internal float LargestTurn(double step, double from, double to) =>
            LargestChange(Every(step, from, to), t => At(t).Forward, Vector3.Distance);

        /// <summary>The largest turn of the facing between samples <paramref name="step"/> seconds apart over the whole run, as the distance between unit directions.</summary>
        internal float LargestTurn(double step) => LargestTurn(step, 0.0, Duration);

        /// <summary>The camera's rotation at <paramref name="time"/>, from its facing and up.</summary>
        internal Quaternion Rotation(double time)
        {
            var at = At(time);
            return CameraRotation.FromBasis(at.Forward, at.Up);
        }

        /// <summary>The camera's world turn rate at <paramref name="time"/> (<see cref="TrackRuns.WorldTurnRate"/>), over 2·<paramref name="h"/> seconds.</summary>
        internal Vector3 WorldTurnRate(double time, double h) => TrackRuns.WorldTurnRate(Rotation, time, h);

        /// <summary>The camera's speed at <paramref name="time"/>, in yalms a second: the straight distance from <paramref name="time"/> − <paramref name="h"/> to <paramref name="time"/> + <paramref name="h"/> over 2·<paramref name="h"/>.</summary>
        internal float Speed(double time, double h) =>
            Vector3.Distance(At(time - h).Position, At(time + h).Position) / (float)(2.0 * h);
    }

    /// <summary>Times <paramref name="step"/> apart from <paramref name="from"/> while short of <paramref name="to"/>, then <paramref name="to"/> itself.</summary>
    internal static IEnumerable<double> Every(double step, double from, double to)
    {
        for (var t = from; t < to; t += step)
            yield return t;
        yield return to;
    }

    /// <summary>Fails at the first frame that isn't well-formed of those <paramref name="advance"/> plays, moving on by each of <paramref name="steps"/> in turn, until it returns null or <paramref name="budget"/> frames have played.</summary>
    internal static void AssertEveryFrameWellFormed(float[] steps, int budget, Func<float, Played?> advance)
    {
        for (var i = 0; i < budget; i++)
        {
            if (advance(steps[i % steps.Length]) is not { } played)
                return;
            if (played.Frame is { } frame)
                AssertWellFormed(frame, $"Frame {i} at {played.Time:0.######} s");
        }
    }

    /// <summary>The largest <paramref name="change"/> between <paramref name="sample"/>s at consecutive <paramref name="times"/>, taken in order; not a number once any change isn't.</summary>
    internal static float LargestChange<T>(
        IEnumerable<double> times,
        Func<double, T> sample,
        Func<T, T, float> change
    ) => LargestChangeAt(times, sample, change).Value;

    /// <summary>The largest <paramref name="change"/> between <paramref name="sample"/>s at consecutive <paramref name="times"/> and the later time of the two, or the first change that isn't a number.</summary>
    internal static Peak LargestChangeAt<T>(IEnumerable<double> times, Func<double, T> sample, Func<T, T, float> change)
    {
        var peak = new Peak(0f, double.NaN);
        var started = false;
        T last = default!;
        foreach (var time in times)
        {
            var next = sample(time);
            if (started && Raises(peak, change(last, next)) is { } value)
                peak = new Peak(value, time);
            if (float.IsNaN(peak.Value))
                return peak;
            (last, started) = (next, true);
        }

        return peak;
    }

    /// <summary>The largest <paramref name="value"/> at <paramref name="times"/>, taken in order; not a number once any value isn't.</summary>
    internal static float Largest(IEnumerable<double> times, Func<double, float> value) =>
        LargestAt(times, value).Value;

    /// <summary>The largest <paramref name="value"/> at <paramref name="times"/> and when it was taken, or the first value that isn't a number.</summary>
    internal static Peak LargestAt(IEnumerable<double> times, Func<double, float> value)
    {
        var peak = new Peak(float.NegativeInfinity, double.NaN);
        foreach (var time in times)
        {
            if (Raises(peak, value(time)) is { } next)
                peak = new Peak(next, time);
            if (float.IsNaN(peak.Value))
                return peak;
        }

        return peak;
    }

    /// <summary><paramref name="value"/> when it's larger than <paramref name="peak"/>'s or not a number, else null.</summary>
    private static float? Raises(Peak peak, float value) => !(value <= peak.Value) ? value : null;

    /// <summary>The unsigned angle, in radians, the picture turns about its own centre between two frames: <paramref name="upA"/> carried square to <paramref name="forwardB"/> by the minimal rotation from <paramref name="forwardA"/>, against <paramref name="upB"/>.</summary>
    internal static float Twist(Vector3 forwardA, Vector3 upA, Vector3 forwardB, Vector3 upB)
    {
        var carried = Vector3.Transform(upA, CameraRotation.MinimalRotation(forwardA, forwardB));
        return Vectors.AngleBetween(carried, upB);
    }

    /// <summary>The world angular velocity (a rotation vector: axis times radians per second) of <paramref name="rotation"/> at <paramref name="t"/>, by central difference over 2·<paramref name="h"/> seconds: q(t+h)·q(t−h)⁻¹, sign-fixed to W ≥ 0, as axis × angle / (2h).</summary>
    internal static Vector3 WorldTurnRate(Func<double, Quaternion> rotation, double t, double h)
    {
        var relative = Quaternion.Concatenate(Quaternion.Inverse(rotation(t - h)), rotation(t + h));
        if (relative.W < 0f)
            relative = Quaternion.Negate(relative);
        var axis = new Vector3(relative.X, relative.Y, relative.Z);
        var sine = axis.Length();
        var angle = 2f * MathF.Atan2(sine, relative.W);
        var vector = sine < 1e-9f ? axis * 2f : axis / sine * angle;
        return vector / (2f * (float)h);
    }
}
