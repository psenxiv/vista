namespace Vista.Core.Editing;

/// <summary>What dragging a block on the timeline does.</summary>
public enum BlockDragKind
{
    /// <summary>Moves the block in time, with what's joined to it.</summary>
    Shift,

    /// <summary>Moves the block in time with everything after it.</summary>
    ShiftWithRest,

    /// <summary>Carries the block to another place in the order.</summary>
    Carry,

    /// <summary>Sets an emote's length by its right edge.</summary>
    Resize,

    /// <summary>Cuts the start off an emote by its left edge.</summary>
    Skip,
}
