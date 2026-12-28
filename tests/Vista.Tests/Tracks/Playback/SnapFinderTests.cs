using System.Globalization;
using System.Numerics;
using Vista.Core.Camera;
using Vista.Core.Tracks.Playback;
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
        // catches only the last 2° and one degree is half of that, but it's a twentieth of the 20° and more turned about it.
        static CameraState Stepped(double t) => Facing(Math.Clamp(Math.Floor((t - 0.5) / 0.0005), 0.0, 42.0));

        Assert.Empty(new SnapFinder(Stepped, 1.0).Snaps());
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
