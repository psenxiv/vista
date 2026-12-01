namespace Vista.Core.Blocking;

/// <summary>A turn to the rotation, if any, then a game emote for a length in seconds; null is open, lasting until the next order, and needs Loop on.</summary>
public sealed record EmoteOrder(double? Start, uint Emote, bool Loop, double? Seconds, float? Rotation = null)
    : Order(Start, Rotation);
