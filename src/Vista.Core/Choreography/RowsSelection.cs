namespace Vista.Core.Choreography;

/// <summary>What's selected on the timeline at a moment: the row, its action or flag, and every picked action, with a number that's another for each choreography or scene the rows are of.</summary>
public sealed record RowsSelection(
    int Choreography,
    int? Row,
    int? Action,
    FlagAt? Flag,
    IReadOnlyList<(int Row, int Action)> Picked
)
{
    public bool Equals(RowsSelection? other) =>
        other is not null
        && Choreography == other.Choreography
        && Row == other.Row
        && Action == other.Action
        && Flag == other.Flag
        && Picked.SequenceEqual(other.Picked);

    public override int GetHashCode() => HashCode.Combine(Choreography, Row, Action, Flag, Picked.Count);
}
