namespace Vista.Core.Choreography;

/// <summary>When an action starts and ends, in seconds, and when it acts: an emote once its turn is done, a move from its start; an endless one ends at infinity.</summary>
public readonly record struct ActionSpan(int ActionIndex, double Start, double End, double Acts);
