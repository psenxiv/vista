namespace Vista.Core.Choreography;

/// <summary>When an emote played once that the game has ended is started again: held still, once a start.</summary>
public sealed class EndReplay
{
    // True once the game was seen playing it since it was started.
    private bool seen;

    // True when it was last started as a replay.
    private bool replayed;

    /// <summary>Notes a start, which is a <paramref name="replay"/> or a fresh one that allows another.</summary>
    public void Started(bool replay) => (seen, replayed) = (false, replay);

    /// <summary>Notes that the game plays it, on a frame other than its start's.</summary>
    public void Saw() => seen = true;

    /// <summary>True when it's <paramref name="held"/> still, the game played it and <paramref name="plays"/> it no longer, and it hasn't been replayed since it was started.</summary>
    public bool Replays(bool held, bool plays) => held && seen && !plays && !replayed;
}
