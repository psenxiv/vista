using Vista.Core.Tracks.Shapes;
using Xunit;

namespace Vista.Tests.Tracks.Shapes;

public class ShapeLimitsTests
{
    [Theory]
    [InlineData(ShapeKind.Circle, 10f)]
    [InlineData(ShapeKind.Spiral, 8f)]
    [InlineData(ShapeKind.Loop, 6f)]
    public void HoldGivesTheKindsDefaultRadiusForNaN(ShapeKind kind, float expected) =>
        Assert.Equal(expected, ShapeLimits.Hold(ShapeSettings.Default(kind) with { Radius = float.NaN }).Radius);

    [Fact]
    public void HoldKeepsARadiusFromOneToAHundred()
    {
        var s = ShapeSettings.Default(ShapeKind.Circle);
        Assert.Equal(1f, ShapeLimits.Hold(s with { Radius = -5f }).Radius);
        Assert.Equal(100f, ShapeLimits.Hold(s with { Radius = 500f }).Radius);
    }

    [Theory]
    [InlineData(ShapeKind.Circle, 4, 64)]
    [InlineData(ShapeKind.Spiral, 4, 32)]
    [InlineData(ShapeKind.Square, 1, 16)]
    [InlineData(ShapeKind.Loop, 6, 48)]
    [InlineData(ShapeKind.FigureEight, 8, 64)]
    public void HoldKeepsPointsWithinTheKindsRange(ShapeKind kind, int min, int max)
    {
        var s = ShapeSettings.Default(kind);
        Assert.Equal(min, ShapeLimits.Hold(s with { Points = 0 }).Points);
        Assert.Equal(max, ShapeLimits.Hold(s with { Points = 1000 }).Points);
    }

    [Theory]
    [InlineData(ShapeKind.Circle, 8)]
    [InlineData(ShapeKind.Spiral, 8)]
    [InlineData(ShapeKind.Square, 3)]
    [InlineData(ShapeKind.Loop, 12)]
    [InlineData(ShapeKind.FigureEight, 12)]
    public void EachKindStartsAtItsOwnPointCount(ShapeKind kind, int expected)
    {
        Assert.Equal(expected, ShapeSettings.Default(kind).Points);
        Assert.Equal(expected, ShapeLimits.PointRange(kind).Default);
    }
}
