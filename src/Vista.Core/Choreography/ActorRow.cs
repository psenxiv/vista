namespace Vista.Core.Choreography;

/// <summary>One actor's row on the timeline: its id, who the actor is, and their actions laid out.</summary>
public sealed record ActorRow(int Id, ActorCharacter Who, ActorSchedule Schedule)
{
    /// <summary>A number that's another each time the actor is reassigned, starting at 0.</summary>
    public int Casting { get; init; }

    /// <summary>True when the row stays listed with no actions: its actor was put somewhere before having any, or its last was deleted.</summary>
    public bool Placed { get; init; }

    /// <summary>The name shown for the actor: their label, or their character's name.</summary>
    public string ShownName => ActorLabels.Shown(Schedule.Actor.Label, Who.DefaultName);

    /// <summary>True when the actor has actions, targets, expressions or sitting flags, or was placed, so the row is shown.</summary>
    public bool Listed =>
        Placed
        || Schedule.Actor.Actions.Count > 0
        || Schedule.Actor.Targets.Count > 0
        || Schedule.Actor.Expressions.Count > 0
        || Schedule.Actor.Sitting.Count > 0;

    /// <summary>True when the actor has <paramref name="flag"/>.</summary>
    public bool Has(FlagAt flag) => flag.Index >= 0 && flag.Index < FlagEditing.Count(Schedule.Actor, flag.Lane);
}
