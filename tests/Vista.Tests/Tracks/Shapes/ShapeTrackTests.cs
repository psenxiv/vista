using System.Numerics;
using CsCheck;
using Vista.Core.Scenes;
using Vista.Core.Session;
using Vista.Core.Tracks;
using Vista.Core.Tracks.Aiming;
using Vista.Core.Tracks.Shapes;
using Xunit;

namespace Vista.Tests.Tracks.Shapes;

public class ShapeTrackTests
{
    private const float Tol = 1e-5f;

    /// <summary>Any settings the Shape window can hold: every kind and aim, and every setting anywhere in its range.</summary>
    private static readonly Gen<ShapeSettings> AnySettings =
        from kind in Gen.Enum<ShapeKind>()
        from aim in Gen.Enum<ShapeAim>()
        from points in Gen.Int[ShapeLimits.PointRange(kind).Min, ShapeLimits.PointRange(kind).Max]
        from height in InRange(ShapeLimits.MinHeight, ShapeLimits.MaxHeight)
        from radius in InRange(ShapeLimits.MinRadius, ShapeLimits.MaxRadius)
        from endRadius in InRange(ShapeLimits.MinEndRadius, ShapeLimits.MaxEndRadius)
        from rise in InRange(ShapeLimits.MinRise, ShapeLimits.MaxRise)
        from turns in InRange(ShapeLimits.MinTurns, ShapeLimits.MaxTurns)
        from width in InRange(ShapeLimits.MinSide, ShapeLimits.MaxSide)
        from depth in InRange(ShapeLimits.MinSide, ShapeLimits.MaxSide)
        from runLength in InRange(ShapeLimits.MinRunLength, ShapeLimits.MaxRunLength)
        select ShapeLimits.Hold(
            new ShapeSettings(kind, aim, points, height, radius, endRadius, rise, turns, width, depth, runLength)
        );

    /// <summary>Anything from <paramref name="min"/> to <paramref name="max"/>, each end itself one time in six.</summary>
    private static Gen<float> InRange(float min, float max) =>
        Gen.Frequency((1, Gen.Const(min)), (1, Gen.Const(max)), (4, Gen.Float[min, max]));

    [Fact]
    public void PointsFaceTheCentre()
    {
        var s = ShapeSettings.Default(ShapeKind.Circle) with { Points = 4, Radius = 10f, Height = 1.6f };

        var track = ShapeTrack.Build(s, 0.78f);

        // Point 0 (0, 1.6, 10) looks at (0, 1.6, 0): direction (0, 0, −10), yaw 0, pitch 0.
        Assert.Equal(0f, track.Points[0].Yaw, Tol);
        Assert.Equal(0f, track.Points[0].Pitch, Tol);
        // Point 1 (10, 1.6, 0): direction (−10, 0, 0), Direction(π/2, 0) = (−1, 0, 0).
        Assert.Equal(MathF.PI / 2f, track.Points[1].Yaw, Tol);
        Assert.Equal(0f, track.Points[1].Pitch, Tol);
        Assert.All(
            track.Points,
            p =>
            {
                Assert.Equal(0.78f, p.Fov, Tol);
                Assert.Equal(0f, p.Roll, Tol);
            }
        );
    }

    [Fact]
    public void PointsFaceAMovedSpot()
    {
        var s = ShapeSettings.Default(ShapeKind.Circle) with { Points = 4, Radius = 10f, Height = 1.6f };
        var spot = new Vector3(0f, 1.6f, -20f);

        var track = ShapeTrack.Build(s, 0.78f, spot);

        // Point 0 (0, 1.6, 10) to the spot: direction (0, 0, −30), yaw 0, pitch 0.
        Assert.Equal(0f, track.Points[0].Yaw, 1e-4f);
        Assert.Equal(0f, track.Points[0].Pitch, 1e-4f);
        // Point 1 (10, 1.6, 0): direction (−10, 0, −20); Direction(yaw, 0) = (−sin yaw, 0, −cos yaw), so yaw = atan2(10, 20) = 0.4636.
        Assert.Equal(0.4636f, track.Points[1].Yaw, 1e-4f);
        Assert.Equal(0f, track.Points[1].Pitch, 1e-4f);
        Fixtures.Near(spot, track.LookAt, 1e-4f);
        Assert.True(track.LookAtPlaced);
    }

    [Theory]
    [InlineData(ShapeAim.LookAt, true)]
    [InlineData(ShapeAim.Travel, false)]
    [InlineData(ShapeAim.Recorded, true)]
    public void TheSpotShowsForTheAimsThatAimAtIt(ShapeAim aim, bool shows) =>
        Assert.Equal(shows, ShapeTrack.ShowsSpot(aim));

    [Theory]
    [InlineData(ShapeKind.Circle, ShapeAim.LookAt)]
    [InlineData(ShapeKind.Spiral, ShapeAim.LookAt)]
    [InlineData(ShapeKind.Square, ShapeAim.LookAt)]
    [InlineData(ShapeKind.Loop, ShapeAim.Travel)]
    public void EachKindStartsWithItsOwnAim(ShapeKind kind, ShapeAim aim) =>
        Assert.Equal(aim, ShapeSettings.Default(kind).Aim);

    [Fact]
    public void ASpiralPointLooksUpToTheMiddle()
    {
        var s = ShapeSettings.Default(ShapeKind.Spiral) with
        {
            Radius = 4f,
            EndRadius = 8f,
            Rise = 6f,
            Turns = 1f,
            Points = 4,
            Height = 1f,
        };

        var p = ShapeTrack.Build(s, 0.78f).Points[0];

        // From (0, 1, 4) to the centre (0, 1 + 6/2, 0) = (0, 4, 0): yaw 0, pitch atan2(3, 4) = 0.6435.
        Assert.Equal(0f, p.Yaw, Tol);
        Assert.Equal(0.6435f, p.Pitch, 1e-4f);
    }

    [Fact]
    public void APointOnTheSpotFacesAwayFromTheCamera()
    {
        var s = ShapeSettings.Default(ShapeKind.Circle) with { Points = 4, Radius = 10f, Height = 1.6f };

        // Point 1 is at (10, 1.6, 0), the spot itself. No direction, so yaw 0 and pitch 0.
        var p = ShapeTrack.Build(s, 0.78f, new Vector3(10f, 1.6f, 0f)).Points[1];

        Assert.Equal(0f, p.Yaw, Tol);
        Assert.Equal(0f, p.Pitch, Tol);
    }

    [Theory]
    [InlineData(ShapeAim.LookAt, AimMode.LookAt)]
    [InlineData(ShapeAim.Travel, AimMode.PathTangent)]
    [InlineData(ShapeAim.Recorded, AimMode.AimKeys)]
    public void TheAimChoiceSetsTheTracksAim(ShapeAim aim, AimMode expected)
    {
        var s = ShapeSettings.Default(ShapeKind.Loop) with { Aim = aim };

        var track = ShapeTrack.Build(s, 0.78f);

        Assert.Equal(expected, track.Aim);
        Assert.True(track.LookAtPlaced);
        // Loop: centre (0, h + R, 0) = (0, 1.6 + 6, 0).
        Fixtures.Near(new Vector3(0f, 7.6f, 0f), track.LookAt, 1e-5f);
        Assert.Equal(track.Points.Count, track.Timing.Count);
        Assert.Equal("Loop-de-loop", track.Name);
        Assert.Equal(Anchor.Origin, track.Anchor);
    }

    [Theory]
    [InlineData(ShapeKind.Circle, "Circle")]
    [InlineData(ShapeKind.Spiral, "Spiral")]
    [InlineData(ShapeKind.Square, "Square")]
    [InlineData(ShapeKind.Loop, "Loop-de-loop")]
    public void EachKindHasItsName(ShapeKind kind, string name) => Assert.Equal(name, ShapeTrack.Name(kind));

    [Fact]
    public void NoShapeSnapsAtItsDefaults()
    {
        var problems = new List<string>();
        foreach (var kind in Enum.GetValues<ShapeKind>())
        foreach (var aim in Enum.GetValues<ShapeAim>())
        {
            var snaps = new TrackRuns.Run(
                ShapeTrack.Build(ShapeSettings.Default(kind) with { Aim = aim }, 0.78f)
            ).Snaps();
            problems.AddRange(snaps.Select(snap => $"{kind}, {aim}: {snap}"));
        }

        Assert.True(problems.Count == 0, string.Join("\n", problems));
    }

    [Fact]
    [Trait("Category", "Property")]
    public void NoShapeSnapsOrWhipsAtAnySettings()
    {
        AnySettings.Sample(
            settings =>
            {
                var run = new TrackRuns.Run(ShapeTrack.Build(settings, 0.78f));
                var snaps = run.Snaps();
                if (snaps.Count > 0)
                    Assert.Fail($"{string.Join("\n", snaps)}\nof {run.Duration:0.###} s");
                // A recorded aim's roll is whatever its points hold, as in ThePictureNeverWhips.
                if (settings.Aim == ShapeAim.Recorded)
                    return;
                var twist = run.LargestTwistAt();
                if (!(twist.Value <= TrackRuns.PictureSpinLimit))
                    Assert.Fail(
                        $"The picture turns {twist.Value / Fixtures.Deg:0.###}° in the frame to {twist.Time:0.####} s of {run.Duration:0.###} s"
                    );
            },
            iter: 300,
            print: Fixtures.Kept<ShapeSettings>(settings => settings.ToString())
        );
    }

    [Fact]
    public void ARecordedLoopTurnsThePictureHalfWayRoundOverTheTopWithoutSnapping()
    {
        // Found by NoShapeSnapsOrWhipsAtAnySettings as a 10.98° excess in a frame, when it held a recorded aim to the spin limit too.
        var settings = new ShapeSettings(
            ShapeKind.Loop,
            ShapeAim.Recorded,
            Points: 41,
            Height: 20f,
            Radius: 1f,
            EndRadius: 15.285714f,
            Rise: 0f,
            Turns: 0.25f,
            Width: 91.67578f,
            Depth: 52.52362f,
            RunLength: 49.5f
        );
        var run = new TrackRuns.Run(ShapeTrack.Build(settings, 0.78f));

        Assert.Empty(run.Snaps());
        // Points 21 and 22 are 20/41 and 21/41 of the way round, either side of the top, both looking steeply down at the
        // centre with no roll. Level, each has its up leaning the way it faces across the ground: −x at 21, +x at 22.
        // Both views lie in the x-y plane, so the least turn between them keeps the up on its −x side: 180° from 22's.
        var (before, after) = (run.At(run.Arrive(21)), run.At(run.Arrive(22)));
        Assert.Equal(MathF.PI, TrackRuns.Twist(before.Forward, before.Up, after.Forward, after.Up), 1e-2f);
    }

    [Theory]
    [InlineData(0.25f)]
    [InlineData(2f)]
    [InlineData(10f)]
    public void AFlatSpiralWoundInAsFarAsItGoesDoesNotSnap(float turns)
    {
        // An end radius of 0 is held at the smallest, which keeps the path off the Look At spot in the middle.
        var s = ShapeSettings.Default(ShapeKind.Spiral) with
        {
            EndRadius = 0f,
            Rise = 0f,
            Turns = turns,
        };

        Assert.Empty(new TrackRuns.Run(ShapeTrack.Build(s, 0.78f)).Snaps());
    }

    [Theory]
    [InlineData(1f)]
    [InlineData(3f)]
    [InlineData(6f)]
    [InlineData(30f)]
    public void ALoopRidesOverWithoutRolling(float radius)
    {
        var settings = ShapeSettings.Default(ShapeKind.Loop) with { Aim = ShapeAim.Travel, Radius = radius };
        var run = new TrackRuns.Run(ShapeTrack.Build(settings, 0.78f));

        // The loop stands in the x-y plane, so its picture's side is square to it, along z, all the way over. Only the
        // runs turn it, by their heading: 1 yalm across 15 is 3.8°, and the curve into the loop swings a little past that.
        var worst = 0f;
        for (var time = 0.0; time <= run.Duration; time += 1.0 / 60.0)
        {
            var (forward, up) = (run.At(time).Forward, run.At(time).Up);
            var side = Vector3.Normalize(Vector3.Cross(forward, up));
            worst = MathF.Max(worst, MathF.Acos(Math.Clamp(side.Z, -1f, 1f)) * 180f / MathF.PI);
        }

        Assert.True(worst < 8f, $"the picture's side turns {worst:0.0}° from the loop's");
    }

    [Fact]
    public void AShapeIsPlacedOnTheGroundAheadOfTheCamera()
    {
        var circle = ShapeSettings.Default(ShapeKind.Circle) with { Radius = 10f };

        // Reach 10 + margin 5 = 15 along Direction(0, 0) = (0, 0, −1); ground 2.
        var ahead = ShapeTrack.Place(circle, new Vector3(0f, 10f, 0f), 0f, _ => 2f);
        Fixtures.Near(new Vector3(0f, 2f, -15f), ahead.Position, 1e-4f);
        Assert.Equal(0f, ahead.Yaw, Tol);

        // Direction(π/2, 0) = (−1, 0, 0); no ground keeps the camera's height.
        var side = ShapeTrack.Place(circle, new Vector3(0f, 10f, 0f), MathF.PI / 2f, _ => null);
        Fixtures.Near(new Vector3(-15f, 10f, 0f), side.Position, 1e-4f);
        Assert.Equal(MathF.PI / 2f, side.Yaw, Tol);

        // A loop's reach is max(15, 6) = 15, so 20 along −z.
        var loop = ShapeTrack.Place(ShapeSettings.Default(ShapeKind.Loop), new Vector3(0f, 10f, 0f), 0f, _ => null);
        Fixtures.Near(new Vector3(0f, 10f, -20f), loop.Position, 1e-4f);
    }

    [Fact]
    public void ThePreviewIsWhatAddingGives()
    {
        var s = ShapeSettings.Default(ShapeKind.Square);
        var shape = ShapeTrack.Build(s, 0.78f);
        var anchor = new Anchor(new Vector3(3f, 2f, -7f), 0.5f);
        var state = new SessionState();
        state.Edit();

        var preview = ShapeTrack.Preview(SceneEditing.New(), shape, anchor);
        Assert.Null(state.AddShape(shape, anchor));
        var added = SceneGeometry.InWorld(state.Scene, state.StoredTrack);

        Assert.Equal(added.Points.Count, preview.Points.Count);
        for (var i = 0; i < added.Points.Count; i++)
            Fixtures.Near(added.Points[i].Position, preview.Points[i].Position, 1e-4f);
        Fixtures.Near(added.LookAt, preview.LookAt, 1e-4f);
    }
}
