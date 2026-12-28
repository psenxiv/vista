namespace Vista.Core.Choreography;

/// <summary>What's selected on the timeline at a moment: the row, its action or flag, and every picked action.</summary>
public sealed record RowsSelection(int? Row, int? Action, FlagAt? Flag, IReadOnlyList<(int Row, int Action)> Picked)
{
    public bool Equals(RowsSelection? other) =>
        other is not null
        && Row == other.Row
        && Action == other.Action
        && Flag == other.Flag
        && Picked.SequenceEqual(other.Picked);

    public override int GetHashCode() => HashCode.Combine(Row, Action, Flag, Picked.Count);
}
