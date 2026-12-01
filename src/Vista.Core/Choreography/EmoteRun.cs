namespace Vista.Core.Choreography;

/// <summary>How long an emote takes one character: its opening movement, played once, and then each run, in seconds.</summary>
public readonly record struct EmoteRun(double Opening, double Seconds)
{
    /// <summary>When run <paramref name="count"/> ends, from the emote's beginning.</summary>
    public double EndOf(double count) => Opening + (count * Seconds);

    /// <summary>How many runs have gone by <paramref name="time"/> from the emote's beginning, a part of one included.</summary>
    public double CountAt(double time) => (time - Opening) / Seconds;
}
