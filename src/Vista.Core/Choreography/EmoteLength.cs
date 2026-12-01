namespace Vista.Core.Choreography;

/// <summary>How long an emote goes on for, after its turn.</summary>
public abstract record EmoteLength
{
    private EmoteLength() { }

    /// <summary>A number of whole runs.</summary>
    public sealed record Times(int Count) : EmoteLength;

    /// <summary>A number of seconds, cutting the last run wherever that is.</summary>
    public sealed record Seconds(double Value) : EmoteLength;

    /// <summary>Until the next action, or without end.</summary>
    public sealed record Open : EmoteLength;
}
