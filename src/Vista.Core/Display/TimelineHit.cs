namespace Vista.Core.Display;

/// <summary>Which block a click landed on, and whether it was on the block's right edge or its left.</summary>
public readonly record struct TimelineHit(int Block, bool RightEdge, bool LeftEdge = false);
