using System.Numerics;

namespace Vista.Core.Blocking;

/// <summary>A walk or a run to a mark, then a turn to the rotation, if any.</summary>
public sealed record MoveOrder(double? Start, Vector3 Mark, Gait Gait, float? Rotation = null) : Order(Start, Rotation);
