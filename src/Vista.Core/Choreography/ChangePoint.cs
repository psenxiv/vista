namespace Vista.Core.Choreography;

/// <summary>A value that holds from <see cref="Time"/> seconds until the next change point.</summary>
public readonly record struct ChangePoint<T>(double Time, T Value);
