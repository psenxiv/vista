namespace Vista.Core.Choreography;

/// <summary>One actor's row on the timeline: its id, who the actor is, and their actions laid out.</summary>
public sealed record ActorRow(int Id, ActorCharacter Who, ActorSchedule Schedule)
{
    /// <summary>A number that's another each time the actor is reassigned, starting at 0.</summary>
    public int Casting { get; init; }

    /// <summary>True when the actor has actions, so the row is shown.</summary>
    public bool Listed => Schedule.Actor.Actions.Count > 0;
}
