namespace Vista.Core.Choreography;

/// <summary>A turn to the rotation, if any, then a game emote run again and again for its length.</summary>
public sealed record EmoteAction(double? Start, uint Emote, EmoteLength Length, float? Rotation = null)
    : ActorAction(Start, Rotation)
{
    /// <summary>How far into the emote, in seconds, it begins: that much of its first run is cut off.</summary>
    public double Skip { get; init; }

    /// <summary>True unless it's one run and no more.</summary>
    public bool Repeats => Length is not EmoteLength.Times { Count: 1 };
}
