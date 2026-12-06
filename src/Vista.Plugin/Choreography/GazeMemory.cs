namespace Vista.Plugin.Choreography;

/// <summary>An actor's hard and soft target as they were.</summary>
internal sealed record GazeMemory(ulong Target, ulong SoftTarget);
