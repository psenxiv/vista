namespace Vista.Core.Blocking;

/// <summary>A turn to the rotation, if any, then a game emote run again and again for its length.</summary>
public sealed record EmoteOrder(double? Start, uint Emote, EmoteLength Length, float? Rotation = null)
    : Order(Start, Rotation)
{
    /// <summary>True unless it's one run and no more.</summary>
    public bool Repeats => Length is not EmoteLength.Times { Count: 1 };
}
