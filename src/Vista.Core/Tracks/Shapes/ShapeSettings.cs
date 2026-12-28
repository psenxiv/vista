namespace Vista.Core.Tracks.Shapes;

/// <summary>A shape's kind, aim and size; <paramref name="Points"/> is per the kind's own unit, and fields a kind doesn't use are ignored.</summary>
public sealed record ShapeSettings(
    ShapeKind Kind,
    ShapeAim Aim,
    int Points,
    float Height,
    float Radius,
    float EndRadius,
    float Rise,
    float Turns,
    float Width,
    float Depth,
    float RunLength
)
{
    /// <summary>A kind's starting settings.</summary>
    public static ShapeSettings Default(ShapeKind kind) =>
        new(
            kind,
            // Look At keeps upright, so it turns the picture round each time a loop passes under or over its middle.
            kind == ShapeKind.Loop
                ? ShapeAim.Travel
                : ShapeAim.LookAt,
            ShapeLimits.PointRange(kind).Default,
            ShapeLimits.DefaultHeight,
            ShapeLimits.DefaultRadius(kind),
            ShapeLimits.DefaultEndRadius,
            ShapeLimits.DefaultRise,
            ShapeLimits.DefaultTurns,
            ShapeLimits.DefaultSide,
            ShapeLimits.DefaultSide,
            ShapeLimits.DefaultRunLength
        );
}
