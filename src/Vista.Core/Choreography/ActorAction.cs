namespace Vista.Core.Choreography;

/// <summary>One thing an actor does: when it starts in seconds from 0, or null when joined to the action before it, and the rotation it turns to, if any.</summary>
public abstract record ActorAction(double? Start, float? Rotation)
{
    /// <summary>How fast it turns on the spot, in radians a second, or null for the usual speed.</summary>
    public float? TurnSpeed { get; init; }
}
