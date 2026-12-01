namespace Vista.Core.Blocking;

/// <summary>When an order starts and ends, in seconds; an endless one ends at infinity.</summary>
public readonly record struct OrderBlock(int Order, double Start, double End);
