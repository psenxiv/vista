namespace Vista.Core.Choreography;

/// <summary>A character in GPose that a row's actor may be: who they are, whether their model is drawn, and whether another row has them.</summary>
public readonly record struct ActorCandidate(ActorCharacter Who, bool Drawn, bool Taken);
