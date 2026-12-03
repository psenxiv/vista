using Vista.Core.Tracks.Effects;

namespace Vista.Core.Tracks.Timing;

/// <summary>A point's timing: the pinned speed of the leg arriving at it, its hold, its arrival and departure easing, and the effects it applies onward.</summary>
public sealed record PointTiming(
    float? LegSpeed = null,
    float Hold = 0f,
    TangentMode InMode = TangentMode.Auto,
    TangentMode OutMode = TangentMode.Auto,
    float InTangent = 0f,
    float OutTangent = 0f,
    bool Broken = false
)
{
    /// <summary>The effects this point applies from here until the next point.</summary>
    public CameraEffects Effects { get; init; } = CameraEffects.None;
}
