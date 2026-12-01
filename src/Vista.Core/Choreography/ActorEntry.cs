namespace Vista.Core.Choreography;

/// <summary>A listed row as it's kept: its id, who its actor is, and their start and actions.</summary>
public sealed record ActorEntry(int Id, ActorCharacter Who, Actor Actor)
{
    /// <summary>True when both are the same row with the same start and actions, whoever the actor is.</summary>
    public bool SameActions(ActorEntry other) =>
        Id == other.Id
        && Actor.Position == other.Actor.Position
        && Actor.Rotation.Equals(other.Actor.Rotation)
        && Actor.Actions.SequenceEqual(other.Actor.Actions);
}
