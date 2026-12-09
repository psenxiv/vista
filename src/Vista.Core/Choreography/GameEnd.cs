namespace Vista.Core.Choreography;

/// <summary>Where the game ends an emote played once, and where one held still is put so it doesn't.</summary>
public static class GameEnd
{
    /// <summary>How long, in seconds, before its animation's end the game ends an emote played once, fading back to standing.</summary>
    public const double Lead = 0.4;

    /// <summary>How far, in seconds, before where the game ends it an emote held still is put.</summary>
    public const double Margin = 0.1;

    /// <summary>Where an emote played once in <paramref name="run"/> and held still is put for <paramref name="into"/>: no later than <see cref="Margin"/> before where the game ends it, and not below 0.</summary>
    public static double Hold(double into, EmoteRun run) => Math.Max(Math.Min(into, run.EndOf(1) - Lead - Margin), 0.0);
}
