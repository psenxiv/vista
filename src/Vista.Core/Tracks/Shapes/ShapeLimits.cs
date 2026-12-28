using Vista.Core.Display;

namespace Vista.Core.Tracks.Shapes;

/// <summary>The range and default of each shape setting.</summary>
public static class ShapeLimits
{
    /// <summary>The lowest height above the ground, in yalms.</summary>
    public const float MinHeight = 0f;

    /// <summary>The highest height above the ground, in yalms.</summary>
    public const float MaxHeight = 20f;

    /// <summary>A new shape's height, in yalms.</summary>
    public const float DefaultHeight = 1.6f;

    /// <summary>The smallest radius, in yalms.</summary>
    public const float MinRadius = 1f;

    /// <summary>The largest radius, in yalms.</summary>
    public const float MaxRadius = 100f;

    /// <summary>A new circle's radius, in yalms.</summary>
    public const float DefaultCircleRadius = 10f;

    /// <summary>A new spiral's radius, in yalms.</summary>
    public const float DefaultSpiralRadius = 8f;

    /// <summary>A new loop's radius, in yalms.</summary>
    public const float DefaultLoopRadius = 6f;

    /// <summary>The smallest spiral end radius, in yalms: nearer the middle, a flat spiral's camera whips round as it reaches its Look At spot.</summary>
    public const float MinEndRadius = 0.5f;

    /// <summary>The largest spiral end radius, in yalms.</summary>
    public const float MaxEndRadius = 100f;

    /// <summary>A new spiral's end radius, in yalms.</summary>
    public const float DefaultEndRadius = 8f;

    /// <summary>The smallest spiral rise, in yalms.</summary>
    public const float MinRise = 0f;

    /// <summary>The largest spiral rise, in yalms.</summary>
    public const float MaxRise = 50f;

    /// <summary>A new spiral's rise, in yalms.</summary>
    public const float DefaultRise = 6f;

    /// <summary>The fewest spiral turns.</summary>
    public const float MinTurns = 0.25f;

    /// <summary>The most spiral turns.</summary>
    public const float MaxTurns = 10f;

    /// <summary>A new spiral's turns.</summary>
    public const float DefaultTurns = 2f;

    /// <summary>The smallest width or depth, in yalms.</summary>
    public const float MinSide = 1f;

    /// <summary>The largest width or depth, in yalms.</summary>
    public const float MaxSide = 100f;

    /// <summary>A new square's width and depth, in yalms.</summary>
    public const float DefaultSide = 10f;

    /// <summary>The shortest loop run-in and run-out, in yalms.</summary>
    public const float MinRunLength = 1f;

    /// <summary>The longest loop run-in and run-out, in yalms.</summary>
    public const float MaxRunLength = 100f;

    /// <summary>A new loop's run-in and run-out, in yalms.</summary>
    public const float DefaultRunLength = 15f;

    /// <summary>Room left around a shape when placing it, in yalms.</summary>
    public const float Margin = 5f;

    /// <summary>How far a loop's end sits to the side of its start, in yalms, so the track doesn't cross itself.</summary>
    public const float LoopDrift = 2f;

    /// <summary>A kind's fewest, most and starting points.</summary>
    public static (int Min, int Max, int Default) PointRange(ShapeKind kind) =>
        kind switch
        {
            ShapeKind.Circle => (4, 64, 8),
            ShapeKind.Spiral => (4, 32, 8),
            ShapeKind.Loop => (6, 48, 12),
            _ => (1, 16, 3),
        };

    /// <summary>A kind's starting radius, in yalms.</summary>
    public static float DefaultRadius(ShapeKind kind) =>
        kind switch
        {
            ShapeKind.Spiral => DefaultSpiralRadius,
            ShapeKind.Loop => DefaultLoopRadius,
            _ => DefaultCircleRadius,
        };

    /// <summary><paramref name="s"/> with every field held in its range, or at its default when it isn't finite.</summary>
    public static ShapeSettings Hold(ShapeSettings s)
    {
        var (min, max, _) = PointRange(s.Kind);
        return s with
        {
            Points = Math.Clamp(s.Points, min, max),
            Height = SettingRange.Hold(s.Height, MinHeight, MaxHeight, DefaultHeight),
            Radius = SettingRange.Hold(s.Radius, MinRadius, MaxRadius, DefaultRadius(s.Kind)),
            EndRadius = SettingRange.Hold(s.EndRadius, MinEndRadius, MaxEndRadius, DefaultEndRadius),
            Rise = SettingRange.Hold(s.Rise, MinRise, MaxRise, DefaultRise),
            Turns = SettingRange.Hold(s.Turns, MinTurns, MaxTurns, DefaultTurns),
            Width = SettingRange.Hold(s.Width, MinSide, MaxSide, DefaultSide),
            Depth = SettingRange.Hold(s.Depth, MinSide, MaxSide, DefaultSide),
            RunLength = SettingRange.Hold(s.RunLength, MinRunLength, MaxRunLength, DefaultRunLength),
        };
    }
}
