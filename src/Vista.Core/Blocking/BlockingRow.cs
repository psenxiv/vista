namespace Vista.Core.Blocking;

/// <summary>One actor's row on the timeline: its id, who the actor is, and their orders laid out.</summary>
public sealed record BlockingRow(int Id, CastMember Who, ActorSchedule Schedule)
{
    /// <summary>True when the actor has orders, so the row is shown.</summary>
    public bool Listed => Schedule.Actor.Orders.Count > 0;
}
