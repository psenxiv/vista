namespace Vista.Core.Display;

/// <summary>Where a block is let go of among a row's others: before or after one of them.</summary>
public readonly record struct TimelineSlot(int Block, bool After)
{
    /// <summary>How many of the row's blocks, with the one let go of as it was, are before it.</summary>
    public int Place => After ? Block + 1 : Block;

    /// <summary>True when block <paramref name="held"/> let go of here changes the order.</summary>
    public bool Moves(int held) => Place < held || Place > held + 1;
}
