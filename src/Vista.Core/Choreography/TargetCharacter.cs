namespace Vista.Core.Choreography;

/// <summary>A character who isn't an actor on the timeline.</summary>
public sealed record TargetCharacter(ActorCharacter Who) : ActorTarget;
