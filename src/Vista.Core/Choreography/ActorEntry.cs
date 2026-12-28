namespace Vista.Core.Choreography;

/// <summary>A listed row as it's kept: its id, who its actor is, and their start and actions.</summary>
public sealed record ActorEntry(int Id, ActorCharacter Who, Actor Actor)
{
    /// <summary>The row's <see cref="ActorRow.Casting"/>, which isn't kept in a file.</summary>
    public int Casting { get; init; }

    /// <summary>The row's <see cref="ActorRow.Placed"/>.</summary>
    public bool Placed { get; init; }

    /// <summary>True when both are the same row with the same label, start, actions, targets, expressions and sitting, placed or not alike, given to the same character.</summary>
    public bool SameActions(ActorEntry other) =>
        Id == other.Id
        && Casting == other.Casting
        && Actor.Label == other.Actor.Label
        && Actor.Position == other.Actor.Position
        && Actor.Rotation.Equals(other.Actor.Rotation)
        && Placed == other.Placed
        && Actor.Actions.SequenceEqual(other.Actor.Actions)
        && Actor.Targets.Equals(other.Actor.Targets)
        && Actor.Expressions.Equals(other.Actor.Expressions)
        && Actor.Sitting.Equals(other.Actor.Sitting);
}
