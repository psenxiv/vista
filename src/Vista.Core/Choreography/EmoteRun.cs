namespace Vista.Core.Choreography;

/// <summary>How long an emote takes one character: its opening movement, played once, and then each run, in seconds.</summary>
public readonly record struct EmoteRun(double Opening, double Seconds)
{
    /// <summary>When run <paramref name="count"/> ends, from the emote's beginning.</summary>
    public double EndOf(double count) => Opening + (count * Seconds);

    /// <summary>How many runs have gone by <paramref name="time"/> from the emote's beginning, a part of one included.</summary>
    public double CountAt(double time) => (time - Opening) / Seconds;

    /// <summary>Which run plays at <paramref name="time"/> from the emote's beginning, counting from 0, with the opening in the first; a moment within <see cref="TimelineLength.SameSeconds"/> of a run's end is in the next.</summary>
    public int RunAt(double time) =>
        Seconds > 0.0 ? Math.Max(0, (int)Math.Floor(CountAt(time + TimelineLength.SameSeconds))) : 0;
}
