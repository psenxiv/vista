namespace Vista.Core.Tracks.Playback;

/// <summary>When the camera reaches a point of a shot, in playlist seconds, and which point (0-based) it is.</summary>
public readonly record struct PointTick(double Time, int Point);
