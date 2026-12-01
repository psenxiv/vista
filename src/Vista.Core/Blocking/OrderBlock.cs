namespace Vista.Core.Blocking;

/// <summary>When an order starts and ends, in seconds, and when it acts: an emote once its turn is done, a move from its start; an endless one ends at infinity.</summary>
public readonly record struct OrderBlock(int Order, double Start, double End, double Acts);
