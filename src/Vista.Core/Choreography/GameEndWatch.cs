namespace Vista.Core.Choreography;

/// <summary>Where the game ends each emote played once by itself, learned for the session, where one held still is put so it doesn't, and when one it ended is started again; the game ends them short of their last frame.</summary>
public sealed class GameEndWatch
{
    /// <summary>How far, in seconds, before where the game ended an emote it's put, so the seek doesn't end it again.</summary>
    public const double Margin = 0.1;

    // The earliest place the game was seen to end each version.
    private readonly Dictionary<EmoteVersion, double> ends = [];

    // The emote played once that was started last, or null when what was started last is anything else.
    private EmoteVersion? shown;

    // Where it was last put on a frame the game played it, since it was started.
    private double? put;

    // True when the game has ended it since it was started.
    private bool ended;

    /// <summary>Notes that an animation was started afresh: <paramref name="version"/> for an emote played once, and null for anything else.</summary>
    public void Started(EmoteVersion? version) => (shown, put, ended) = (version, null, false);

    /// <summary>Notes that the game plays the emote shown, put <paramref name="into"/> seconds into it.</summary>
    public void Put(double into)
    {
        if (shown is not null)
            (put, ended) = (into, false);
    }

    /// <summary>On a frame the game doesn't play the emote shown, notes that it ended it where it was last put; true, once a start, when it's <paramref name="held"/> still and where it's put for <paramref name="into"/> is before there.</summary>
    public bool Revives(double into, double length, bool held)
    {
        if (shown is not { } version)
            return false;
        if (put is { } last)
        {
            ends[version] = Math.Min(EndOf(version) ?? double.PositiveInfinity, last);
            (put, ended) = (null, true);
        }

        if (!ended || !held || Hold(version, into, length) >= ends[version])
            return false;
        ended = false;
        return true;
    }

    /// <summary>The earliest place the game was seen to end <paramref name="version"/>, or null.</summary>
    public double? EndOf(EmoteVersion version) => ends.TryGetValue(version, out var end) ? end : null;

    /// <summary>Where <paramref name="version"/> held still is put for <paramref name="into"/>: no later than <see cref="Margin"/> before where the game ended it, or until that's seen, before its <paramref name="length"/>; not below 0.</summary>
    public double Hold(EmoteVersion version, double into, double length) =>
        Math.Max(Math.Min(into, (EndOf(version) ?? length) - Margin), 0.0);
}
