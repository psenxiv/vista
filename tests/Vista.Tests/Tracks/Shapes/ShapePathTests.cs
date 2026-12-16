using System.Numerics;
using Vista.Core.Tracks.Shapes;
using Xunit;

namespace Vista.Tests.Tracks.Shapes;

public class ShapePathTests
{
    private const float Tol = 1e-4f;

    private static void SameRoute(Vector3[] expected, Vector3[] actual)
    {
        Assert.Equal(expected.Length, actual.Length);
        for (var i = 0; i < expected.Length; i++)
            Fixtures.Near(expected[i], actual[i], Tol);
    }

    [Fact]
    public void ACircleGoesRoundFromTheSideNearestTheCamera()
    {
        var s = ShapeSettings.Default(ShapeKind.Circle) with { Points = 4, Radius = 10f, Height = 1.6f };
        // (r sinθ, h, r cosθ) at θ = 0, π/2, π, 3π/2, 2π: (0, 10), (10, 0), (0, −10), (−10, 0), (0, 10).
        SameRoute(
            [new(0, 1.6f, 10), new(10, 1.6f, 0), new(0, 1.6f, -10), new(-10, 1.6f, 0), new(0, 1.6f, 10)],
            ShapePath.Positions(s)
        );
        Fixtures.Near(new Vector3(0, 1.6f, 0), ShapePath.Centre(s), Tol);
        Assert.Equal(10f, ShapePath.Reach(s), Tol);
    }

    [Fact]
    public void ASpiralWidensAndRisesEvenly()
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
        // ρ = 4 + 4t and y = 1 + 6t at t = 0, 1/4, 1/2, 3/4, 1 give ρ = 4, 5, 6, 7, 8 and y = 1, 2.5, 4, 5.5, 7, with θ = 0, π/2, π, 3π/2, 2π.
        SameRoute(
            [new(0, 1, 4), new(5, 2.5f, 0), new(0, 4, -6), new(-7, 5.5f, 0), new(0, 7, 8)],
            ShapePath.Positions(s)
        );
        Fixtures.Near(new Vector3(0, 4, 0), ShapePath.Centre(s), Tol);
        Assert.Equal(8f, ShapePath.Reach(s), Tol);
    }

    [Theory]
    // M = max(2, round(P·T)), and there are M + 1 positions: round(6) + 1 = 7.
    [InlineData(4, 1.5f, 7)]
    // round(1) = 1 is raised to 2, so 2 + 1 = 3.
    [InlineData(4, 0.25f, 3)]
    public void ASpiralsPointCountFollowsItsTurns(int perTurn, float turns, int expected) =>
        Assert.Equal(
            expected,
            ShapePath.Positions(ShapeSettings.Default(ShapeKind.Spiral) with { Points = perTurn, Turns = turns }).Length
        );

    [Fact]
    public void ASquareKeepsItsCornersAmongItsPoints()
    {
        var s = ShapeSettings.Default(ShapeKind.Square) with { Width = 4f, Depth = 2f, Points = 2, Height = 0f };
        // Corners (±2, ±1); k = 2 puts a midpoint on each side, and the first corner closes it: 4·2 + 1 = 9 positions.
        SameRoute(
            [
                new(-2, 0, 1),
                new(0, 0, 1),
                new(2, 0, 1),
                new(2, 0, 0),
                new(2, 0, -1),
                new(0, 0, -1),
                new(-2, 0, -1),
                new(-2, 0, 0),
                new(-2, 0, 1),
            ],
            ShapePath.Positions(s)
        );
        Assert.Equal(2f, ShapePath.Reach(s), Tol);
    }

    [Fact]
    public void ALoopGoesUpAndOverBetweenItsRuns()
    {
        var s = ShapeSettings.Default(ShapeKind.Loop) with { Radius = 5f, RunLength = 10f, Points = 6, Height = 0f };
        // 5 sin60° = 4.3301, 5(1 − cos60°) = 2.5, 5(1 − cos120°) = 7.5, and z = −1 + 2i/6 with drift 2.
        SameRoute(
            [
                new(-10, 0, -1),
                new(0, 0, -1),
                new(4.3301f, 2.5f, -0.6667f),
                new(4.3301f, 7.5f, -0.3333f),
                new(0, 10, 0),
                new(-4.3301f, 7.5f, 0.3333f),
                new(-4.3301f, 2.5f, 0.6667f),
                new(0, 0, 1),
                new(10, 0, 1),
            ],
            ShapePath.Positions(s)
        );
        Fixtures.Near(new Vector3(0, 5, 0), ShapePath.Centre(s), Tol);
        Assert.Equal(10f, ShapePath.Reach(s), Tol);
    }

    [Fact]
    public void AFigureEightCrossesAtTheCentre()
    {
        var s = ShapeSettings.Default(ShapeKind.FigureEight) with { Width = 8f, Depth = 4f, Points = 8, Height = 0f };
        // x = 4 sinθ and z = 2 sin2θ at θ = kπ/4: 4 sin(π/4) = 2.8284 and 2 sin(π/2) = 2.
        SameRoute(
            [
                new(0, 0, 0),
                new(2.8284f, 0, 2),
                new(4, 0, 0),
                new(2.8284f, 0, -2),
                new(0, 0, 0),
                new(-2.8284f, 0, 2),
                new(-4, 0, 0),
                new(-2.8284f, 0, -2),
                new(0, 0, 0),
            ],
            ShapePath.Positions(s)
        );
    }

    [Theory]
    [InlineData(ShapeKind.Circle)]
    [InlineData(ShapeKind.Square)]
    [InlineData(ShapeKind.FigureEight)]
    public void ClosedShapesEndOnTheirFirstPoint(ShapeKind kind)
    {
        var p = ShapePath.Positions(ShapeSettings.Default(kind));
        Fixtures.Near(p[0], p[^1], Tol);
        for (var i = 1; i < p.Length; i++)
            Assert.True(Vector3.Distance(p[i - 1], p[i]) >= 0.1f);
    }
}
