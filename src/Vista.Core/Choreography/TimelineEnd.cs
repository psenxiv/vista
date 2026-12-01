namespace Vista.Core.Choreography;

/// <summary>How many seconds the timeline runs, and whether time carries on past them.</summary>
public readonly record struct TimelineEnd(double Seconds, bool Endless);
