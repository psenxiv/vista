namespace Vista.Core.Blocking;

/// <summary>One actor's row on the timeline: its id, and the actor's orders laid out.</summary>
public sealed record BlockingRow(int Id, ActorSchedule Schedule)
{
    /// <summary>True when the actor has orders, so the row is shown.</summary>
    public bool Listed => Schedule.Actor.Orders.Count > 0;
}
