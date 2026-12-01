namespace Vista.Core.Choreography;

/// <summary>How long an emote takes one character: its opening movement, played once, and then each run, in seconds.</summary>
public readonly record struct EmoteRun(double Opening, double Seconds)
{
    /// <summary>When run <paramref name="count"/> ends, from the emote's beginning.</summary>
    public double EndOf(double count) => Opening + (count * Seconds);
}
