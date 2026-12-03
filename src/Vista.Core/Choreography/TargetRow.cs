namespace Vista.Core.Choreography;

/// <summary>Another actor on the same timeline, by row id, so it follows the row when its character is reassigned.</summary>
public sealed record TargetRow(int Row) : ActorTarget;
