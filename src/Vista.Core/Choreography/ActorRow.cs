namespace Vista.Core.Choreography;

/// <summary>One actor's row on the timeline: its id, who the actor is, and their actions laid out.</summary>
public sealed record ActorRow(int Id, ActorCharacter Who, ActorSchedule Schedule)
{
    /// <summary>Which of the characters the actor has been given to this is: 0 for the first, and another for each time it was reassigned.</summary>
    public int Casting { get; init; }

    /// <summary>True when the actor has actions, so the row is shown.</summary>
    public bool Listed => Schedule.Actor.Actions.Count > 0;
}
