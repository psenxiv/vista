namespace Vista.Core.Choreography;

/// <summary>Where the game ended the emote shown by itself while it was dragged through, and when it's started again; the game ends some emotes short of their last frame when put there.</summary>
public sealed class GameEndWatch
{
    /// <summary>How far, in seconds, before where the game ended an emote it's put, so the seek doesn't end it again.</summary>
    public const double Margin = 0.1;

    // Where the emote was last put on a frame the game played it, since it was last started.
    private double? put;

    // The earliest place the game ended it while it was dragged through.
    private double? endsAt;

    // True from starting it again until the game is seen playing it, so a refused start isn't retried every frame.
    private bool revived;

    /// <summary>Notes that the animation shown was started afresh, so the game hasn't played it yet.</summary>
    public void Started() => put = null;

    /// <summary>Notes that the game plays the emote shown, put <paramref name="into"/> seconds into it.</summary>
    public void Put(double into) => (put, revived) = (into, false);

    /// <summary>Forgets where the game ended the emote, as it stops being dragged through.</summary>
    public void Reset() => (endsAt, revived) = (null, false);

    /// <summary>On a frame the emote dragged through isn't played, notes that the game ended it where it was last put, and gives true, once until it's played again, when <paramref name="into"/> is back before there.</summary>
    public bool Revives(double into)
    {
        if (revived || put is not { } last)
            return false;
        endsAt = Math.Min(endsAt ?? double.PositiveInfinity, last);
        revived = into < endsAt;
        return revived;
    }

    /// <summary><paramref name="into"/>, no later than <see cref="Margin"/> before where the game ended the emote, and not below 0.</summary>
    public double Clamp(double into) => endsAt is { } end ? Math.Max(Math.Min(into, end - Margin), 0.0) : into;
}
