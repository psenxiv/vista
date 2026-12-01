namespace Vista.Core.Blocking;

/// <summary>A listed row as it's kept: its id, who its actor is, and their start and orders.</summary>
public sealed record BlockingPart(int Id, CastMember Who, Actor Actor)
{
    /// <summary>True when both are the same row with the same start and orders, whoever the actor is.</summary>
    public bool SameOrders(BlockingPart other) =>
        Id == other.Id
        && Actor.Position == other.Actor.Position
        && Actor.Rotation.Equals(other.Actor.Rotation)
        && Actor.Orders.SequenceEqual(other.Actor.Orders);
}
