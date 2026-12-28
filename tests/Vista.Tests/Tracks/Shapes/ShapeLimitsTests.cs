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

    /// <summary>A field of the settings by name, set and read for the hold tests.</summary>
    private static (Func<ShapeSettings, float, ShapeSettings> Set, Func<ShapeSettings, float> Get) Field(string name) =>
        name switch
        {
            "Height" => ((s, v) => s with { Height = v }, s => s.Height),
            "EndRadius" => ((s, v) => s with { EndRadius = v }, s => s.EndRadius),
            "Rise" => ((s, v) => s with { Rise = v }, s => s.Rise),
            "Turns" => ((s, v) => s with { Turns = v }, s => s.Turns),
            "Width" => ((s, v) => s with { Width = v }, s => s.Width),
            "Depth" => ((s, v) => s with { Depth = v }, s => s.Depth),
            "RunLength" => ((s, v) => s with { RunLength = v }, s => s.RunLength),
            _ => throw new ArgumentException($"No such field: {name}", nameof(name)),
        };

    [Theory]
    [InlineData("Height", 0f, 20f, 1.6f)]
    [InlineData("EndRadius", 0.5f, 100f, 8f)]
    [InlineData("Rise", 0f, 50f, 6f)]
    [InlineData("Turns", 0.25f, 10f, 2f)]
    [InlineData("Width", 1f, 100f, 10f)]
    [InlineData("Depth", 1f, 100f, 10f)]
    [InlineData("RunLength", 1f, 100f, 15f)]
    public void HoldKeepsEachFieldInItsRangeOrAtItsDefault(string name, float min, float max, float fallback)
    {
        var (set, get) = Field(name);
        var s = ShapeSettings.Default(ShapeKind.Circle);
        Assert.Equal(fallback, get(ShapeLimits.Hold(set(s, float.NaN))), 1e-6f);
        Assert.Equal(min, get(ShapeLimits.Hold(set(s, min - 1f))), 1e-6f);
        Assert.Equal(max, get(ShapeLimits.Hold(set(s, max + 1f))), 1e-6f);
    }

    [Theory]
    [InlineData(ShapeKind.Circle, 4, 64)]
    [InlineData(ShapeKind.Spiral, 4, 32)]
    [InlineData(ShapeKind.Square, 1, 16)]
    [InlineData(ShapeKind.Loop, 6, 48)]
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
    public void EachKindStartsAtItsOwnPointCount(ShapeKind kind, int expected)
    {
        Assert.Equal(expected, ShapeSettings.Default(kind).Points);
        Assert.Equal(expected, ShapeLimits.PointRange(kind).Default);
    }
}
