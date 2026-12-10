namespace Vista.Core.Choreography;

/// <summary>An emote as it plays aimed at a target or with none, and seated on a kind of seat or, for null, as it plays standing.</summary>
public readonly record struct EmoteVersion(uint Emote, bool Aimed, SeatKind? Seat = null);
