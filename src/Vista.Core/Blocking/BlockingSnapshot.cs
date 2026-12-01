namespace Vista.Core.Blocking;

/// <summary>The listed rows in their order and which row and order is selected, as one undo step restores them.</summary>
public sealed record BlockingSnapshot(IReadOnlyList<BlockingPart> Parts, int? Row, int? Order)
{
    /// <summary>True when both have the same rows with the same starts and orders, whatever is selected.</summary>
    public bool SameParts(BlockingSnapshot other) =>
        Parts.Count == other.Parts.Count && Parts.Zip(other.Parts).All(p => p.First.SameOrders(p.Second));
}
