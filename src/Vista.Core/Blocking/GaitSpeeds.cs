namespace Vista.Core.Blocking;

/// <summary>How fast each gait covers level ground, in yalms a second, above 0.</summary>
public readonly record struct GaitSpeeds(float Walk, float Run);
