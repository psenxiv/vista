namespace Vista.Core.Blocking;

/// <summary>One thing an actor does: when it starts in seconds from 0, or null when joined to the order before it, and the rotation it turns to, if any.</summary>
public abstract record Order(double? Start, float? Rotation);
