using System.Globalization;
using System.Numerics;
using Vista.Core.Camera;
using Vista.Core.Tracks;
using Vista.Core.Tracks.Playback;
using Vista.Tests.Regression;
using Xunit;
using static Vista.Tests.Fixtures;

namespace Vista.Tests.Tracks.Playback;

public class SnapFinderTests
{
    /// <summary>Frame times in seconds: 60 fps, 30 fps, an uneven mix, and a sixth of a second, as a run at ten times real time gives.</summary>
    public static TheoryData<double[]> FrameTimes =>
        [
            [1.0 / 60.0],
            [1.0 / 30.0],
            [1.0 / 144.0, 1.0 / 30.0, 1.0 / 60.0, 0.1, 1.0 / 45.0],
            [1.0 / 6.0],
        ];

    /// <summary>The frames shown of <paramref name="frame"/> over <paramref name="duration"/> seconds, taking <paramref name="steps"/> in turn.</summary>
    private static List<(double, CameraState)> Shown(
        Func<double, CameraState> frame,
        double duration,
        params double[] steps
    )
    {
        var shown = new List<(double, CameraState)>();
        var time = steps[0];
        for (var i = 1; time < duration; time += steps[i++ % steps.Length])
            shown.Add((time, frame(time)));
        return shown;
    }

    private static CameraState Still(double time) => WellFormedFrame;

    private static CameraState Facing(double degrees) =>
        CameraState.FromAngles(Vector3.Zero, (float)degrees * Deg, 0f, 0f, 1f);

    private static CameraState Moved(float yalms) =>
        WellFormedFrame with
        {
            Position = WellFormedFrame.Position + (Vector3.UnitX * yalms),
            LookAt = WellFormedFrame.LookAt + (Vector3.UnitX * yalms),
        };

    [Theory]
    [MemberData(nameof(FrameTimes))]
    public void AJumpBetweenFramesIsOneSnapAtAnyFrameTimes(double[] steps)
    {
        // A yalm to the side at 0.7 s, all at once.
        static CameraState Jump(double t) => Moved(t < 0.7 ? 0f : 1f);

        Assert.Equal(["position jumps 1 yalms at 0.7 s"], Rounded(new SnapFinder(Jump, 1.0, Shown(Jump, 1.0, steps))));
    }

    [Theory]
    [MemberData(nameof(FrameTimes))]
    public void AFastSmoothTurnIsNoSnapAtAnyFrameTimes(double[] steps)
    {
        // 90° in 0.05 s from 0.7 s: 30° in a 60 fps frame and 60° in a 30 fps one, but 18° in 10 ms and 0.07° in 1/256 of it.
        static CameraState Whip(double t) => Facing(Math.Clamp((t - 0.7) / 0.05, 0.0, 1.0) * 90.0);

        Assert.Empty(new SnapFinder(Whip, 1.0, Shown(Whip, 1.0, steps)).Snaps());
    }

    [Fact]
    public void TheSmallStepsOfAFastTurnAreNoSnapsWhereverAWindowCatchesThem()
    {
        // 42° from 0.5 s, a degree every half millisecond, done at 0.521 s. The 10 ms windows start at 0, so the one from 0.52 s
        // catches only the last 2° and one degree is half of that, but it's a tenth of the 10° turned in the 5 ms before it.
        static CameraState Stepped(double t) => Facing(Math.Clamp(Math.Floor((t - 0.5) / 0.0005), 0.0, 42.0));

        Assert.Empty(new SnapFinder(Stepped, 1.0).Snaps());
    }

    [Fact]
    public void AFastTurnStraightBackIsNoSnap()
    {
        // Out from 0.5 s in 32 steps of 0.05°, 0.1° and so on to 1.6°, 10/32 ms apart so each half of the window holds as many, and back
        // the same way from 0.51 s. Each later half turns more, so the halving ends at the largest step, at 0.5098 s. The 15 steps in the
        // 5 ms before it, 0.85° to 1.55°, turn 18°, and 1.6° is under a quarter of that. The way back undoes them: over the whole 10 ms
        // the facing changes by 1.65° at most, which 1.6° is well over a quarter of.
        static CameraState ThereAndBack(double t)
        {
            var steps = Math.Clamp(Math.Floor(((0.01 - Math.Abs(t - 0.51)) / 0.0003125) + 0.5), 0.0, 32.0);
            return Facing(0.025 * steps * (steps + 1.0));
        }

        Assert.Empty(new SnapFinder(ThereAndBack, 1.0).Snaps());
    }

    /// <summary>Offsets, in milliseconds, of the 10 ms windows from the shot's own start.</summary>
    public static TheoryData<double> WindowOffsets => [.. Enumerable.Range(0, 20).Select(i => i * 0.5)];

    [Theory]
    [MemberData(nameof(WindowOffsets))]
    public void AHoldAtASharpTurnHasNoSnapWhereverTheWindowsFall(double milliseconds)
    {
        // The path is continuous and the camera flies round the corner at a finite rate, so nothing jumps: 0. It turns about 70° in the
        // 30 ms after its hold, in steps of about 1° from rounding, and a window may hold only the first few.
        var track = RegressionScene.Cases.Single(c =>
            c.Name.StartsWith("Hold at a sharp turn", StringComparison.Ordinal)
        );
        var evaluator = new TrackEvaluator(track.Track);
        var offset = milliseconds / 1000.0;

        Assert.Empty(new SnapFinder(t => evaluator.Evaluate(t + offset)!.Value, evaluator.Duration - offset).Snaps());
    }

    // A jump is measured with 10/256 ms of the motion about it, against the 10 ms centred on it. Where the motion changes m in 10 ms, a
    // jump of J along it counts when J + m/256 > (m + J)/4, so J > (1/3 − 1/192)m = 0.328125m; one square to it when
    // J² + (m/256)² > (m² + J²)/16, so J > m/√15 = 0.2582m. The times put the jump near the start, middle and end of a 10 ms window.

    [Theory]
    [InlineData(0.501, 0.3, 1)]
    [InlineData(0.505, 0.3, 1)]
    [InlineData(0.509, 0.3, 1)]
    [InlineData(0.501, 0.29, 0)]
    [InlineData(0.505, 0.29, 0)]
    [InlineData(0.509, 0.29, 0)]
    public void AJumpInASteadyTurnCountsAboveAThirdOfTheTurnIn10Milliseconds(double at, double degrees, int snaps)
    {
        // 90° a second is 0.9° in 10 ms: 0.328125 · 0.9 = 0.2953°.
        CameraState Turning(double t) => Facing((90.0 * t) + (t < at ? 0.0 : degrees));

        Assert.Equal(snaps, new SnapFinder(Turning, 1.0).Snaps().Count);
    }

    [Theory]
    [InlineData(0.501, 0.24, 1)]
    [InlineData(0.505, 0.24, 1)]
    [InlineData(0.509, 0.24, 1)]
    [InlineData(0.501, 0.225, 0)]
    [InlineData(0.505, 0.225, 0)]
    [InlineData(0.509, 0.225, 0)]
    public void AJumpSquareToASteadyTurnCountsAboveAQuarterOfTheTurnIn10Milliseconds(
        double at,
        double degrees,
        int snaps
    )
    {
        // Round on the level at 90° a second, 0.9° in 10 ms, jumping up: 0.2582 · 0.9 = 0.2324°.
        CameraState Turning(double t) =>
            CameraState.FromAngles(Vector3.Zero, (float)(90.0 * t) * Deg, t < at ? 0f : (float)degrees * Deg, 0f, 1f);

        Assert.Equal(snaps, new SnapFinder(Turning, 1.0).Snaps().Count);
    }

    [Theory]
    [InlineData(0.501, 0.067, 1)]
    [InlineData(0.505, 0.067, 1)]
    [InlineData(0.509, 0.067, 1)]
    [InlineData(0.501, 0.064, 0)]
    [InlineData(0.505, 0.064, 0)]
    [InlineData(0.509, 0.064, 0)]
    public void AJumpInASteadyMoveCountsAboveAThirdOfTheMoveIn10Milliseconds(double at, double yalms, int snaps)
    {
        // 20 yalms a second is 0.2 yalms in 10 ms: 0.328125 · 0.2 = 0.0656 yalms.
        CameraState Moving(double t) => Moved((float)((20.0 * t) + (t < at ? 0.0 : yalms)));

        Assert.Equal(snaps, new SnapFinder(Moving, 1.0).Snaps().Count);
    }

    [Theory]
    [InlineData(0.31, 0.0, 1)]
    [InlineData(0.29, 0.0, 0)]
    [InlineData(0.0, 0.051, 1)]
    [InlineData(0.0, 0.049, 0)]
    public void AJumpInAStillShotCountsFromItsFloor(double degrees, double yalms, int snaps)
    {
        // Still about it, so the jump is all of the change and only the floors, 0.3° and 0.05 yalms, can leave it out.
        CameraState Jumping(double t) =>
            t < 0.505
                ? Facing(0.0)
                : CameraState.FromAngles(new Vector3((float)yalms, 0f, 0f), (float)degrees * Deg, 0f, 0f, 1f);

        Assert.Equal(snaps, new SnapFinder(Jumping, 1.0).Snaps().Count);
    }

    [Fact]
    public void TwoJumpsWithinOneFrameAreTwoSnaps()
    {
        // At 0.35 and 0.45 s, both between the frames shown at 0.3 and 0.5 s.
        static CameraState Twice(double t) =>
            Moved(
                t < 0.35 ? 0f
                : t < 0.45 ? 1f
                : 3f
            );

        Assert.Equal(
            ["position jumps 1 yalms at 0.35 s", "position jumps 2 yalms at 0.45 s"],
            Rounded(new SnapFinder(Twice, 1.0, [(0.3, Moved(0f)), (0.5, Moved(3f))]))
        );
    }

    [Theory]
    [InlineData(1f, 3f)]
    [InlineData(2f, 3f)]
    public void JumpsWithin10MillisecondsAreOneSnapOfTheLarger(float middle, float end)
    {
        // At 0.702 and 0.711 s, 9 ms apart in neighbouring windows: 1 then 2 yalms, and 2 then 1.
        CameraState Twice(double t) =>
            Moved(
                t < 0.702 ? 0f
                : t < 0.711 ? middle
                : end
            );

        Assert.Equal(["position jumps 2 yalms at 0.7 s"], Rounded(new SnapFinder(Twice, 1.0)));
    }

    [Fact]
    public void JumpsExactly10MillisecondsApartAreOneSnap()
    {
        // Each 0.02 ms into the first two windows, so in their first 10/256 ms, and timed from the windows' starts: 0 and 0.01 s.
        static CameraState Twice(double t) =>
            Moved(
                t < 0.00002 ? 0f
                : t < 0.01002 ? 1f
                : 3f
            );

        Assert.Equal(["position jumps 2 yalms at 0 s"], new SnapFinder(Twice, 1.0).Snaps());
    }

    [Fact]
    public void EachPartOfAFrameHasItsOwnSnap()
    {
        // At 0.5 s: 40° round on the level, half a yalm along, and from 1 rad to 1 rad and 20° of field of view. The up stays (0, 1, 0).
        static CameraState All(double t) =>
            t < 0.5
                ? CameraState.FromAngles(Vector3.Zero, 0f, 0f, 0f, 1f)
                : CameraState.FromAngles(new Vector3(0.5f, 0f, 0f), 40f * Deg, 0f, 0f, 1f + (20f * Deg));

        Assert.Equal(
            ["facing turns 40° at 0.5 s", "position jumps 0.5 yalms at 0.5 s", "field of view pops 20° at 0.5 s"],
            Rounded(new SnapFinder(All, 1.0))
        );
    }

    [Fact]
    public void ARollInPlaceIsAPictureSnap()
    {
        static CameraState Rolled(double t) =>
            CameraState.FromAngles(Vector3.Zero, 0f, 0f, t < 0.5 ? 0f : 10f * Deg, 1f);

        Assert.Equal(["picture turns 10° at 0.5 s"], Rounded(new SnapFinder(Rolled, 1.0)));
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(0.5)]
    [InlineData(1.0)]
    public void AShownFrameOffTheShotIsASnap(double time)
    {
        // A shot standing still, shown a yalm to the side for one frame: out and, unless it's the last, back within 10 ms, counted once.
        var shown = new[] { (time, Moved(1f)) };

        Assert.Equal([$"position jumps 1 yalms at {time} s"], Rounded(new SnapFinder(Still, 1.0, shown)));
    }

    [Fact]
    public void AShownFrameOnTheShotAddsNothing() =>
        Assert.Empty(
            new SnapFinder(Still, 1.0, [(0.0, Moved(0f)), (0.5, Moved(0f)), (0.5, Moved(0f)), (1.0, Moved(0f))]).Snaps()
        );

    [Fact]
    public void AJumpAfterTheLastShownFrameCounts()
    {
        static CameraState Late(double t) => Moved(t < 0.95 ? 0f : 1f);

        Assert.Equal(["position jumps 1 yalms at 0.95 s"], Rounded(new SnapFinder(Late, 1.0, [(0.9, Moved(0f))])));
    }

    /// <summary>The snaps with their times to the hundredth: a snap is timed from just before it, by up to 10 ms / 256.</summary>
    private static IEnumerable<string> Rounded(SnapFinder finder) =>
        finder
            .Snaps()
            .Select(snap =>
            {
                var at = snap.LastIndexOf("at ", StringComparison.Ordinal) + 3;
                var time = double.Parse(snap[at..^2], CultureInfo.InvariantCulture);
                return string.Create(CultureInfo.InvariantCulture, $"{snap[..at]}{Math.Round(time, 2)} s");
            });
}
