using System.Numerics;

namespace Vista.Core.Choreography;

/// <summary>A walk or a run to a mark, then a turn to the rotation, if any.</summary>
public sealed record MoveAction(double? Start, Vector3 Mark, Gait Gait, float? Rotation = null)
    : ActorAction(Start, Rotation)
{
    /// <summary>How fast it covers level ground, in yalms a second, or null for its gait's speed.</summary>
    public float? Speed { get; init; }

    /// <summary>How fast it turns to face the way it goes as it sets off, in radians a second, or null for the usual speed.</summary>
    public float? SetOffSpeed { get; init; }

    /// <summary>True when the mark is held at its height rather than stood on the ground under it.</summary>
    public bool Floats { get; init; }
}
