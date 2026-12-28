namespace Vista.Core.Tracks.Playback;

/// <summary>A sudden change in a shot's motion: when it happens, how far it jumps, and how far the facing turns in the same moment, as the distance between unit directions.</summary>
public readonly record struct MotionStep(double Time, float Size, float Turn);
