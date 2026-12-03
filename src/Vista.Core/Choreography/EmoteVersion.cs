namespace Vista.Core.Choreography;

/// <summary>An emote as it plays aimed at a target, or with none.</summary>
public readonly record struct EmoteVersion(uint Emote, bool Aimed);
