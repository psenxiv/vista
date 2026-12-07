namespace Vista.Core.Choreography;

/// <summary>A flag by its row and its index on that row.</summary>
public readonly record struct FlagAt(FlagLane Lane, int Index);
