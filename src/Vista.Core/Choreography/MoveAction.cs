using System.Numerics;

namespace Vista.Core.Choreography;

/// <summary>A walk or a run to a mark, then a turn to the rotation, if any.</summary>
public sealed record MoveAction(double? Start, Vector3 Mark, Gait Gait, float? Rotation = null)
    : ActorAction(Start, Rotation)
{
    /// <summary>How fast it covers level ground, in yalms a second, or null for its gait's speed.</summary>
    public float? Speed { get; init; }
}
