#if DEBUG
using Vista.Core.Display;
using Vista.Core.SelfTest;
using Vista.Core.Session;
using Vista.Plugin.Choreography;
using Vista.Plugin.Session;

namespace Vista.Plugin.SelfTest;

/// <summary>What the checks share: waiting for a step, and why Live, the Timeline or its window isn't as they need it.</summary>
internal static class RunSteps
{
    /// <summary>Yields a frame at a time until <paramref name="met"/> or it has taken too long.</summary>
    public static IEnumerable<int> Until(Func<bool> met)
    {
        for (var until = Environment.TickCount64 + SelfTestWait.Step; !met() && Environment.TickCount64 < until; )
            yield return 0;
    }

    /// <summary>Why the Timeline hasn't taken hold of both actors, or null when it has.</summary>
    public static string? NotTaken(ChoreographySession choreography, GposeCharacter lead, GposeCharacter partner) =>
        NotHeld(choreography, lead, partner) is var (part, row)
            ? $"the Timeline didn't take hold of the {part}: {choreography.ProblemOf(row) ?? "it gives no reason"}"
            : null;

    /// <summary>Which actor the Timeline has let go of and when, or null while it holds both.</summary>
    public static string? LostHold(ChoreographySession choreography, GposeCharacter lead, GposeCharacter partner) =>
        NotHeld(choreography, lead, partner) is var (part, _)
            ? $"the Timeline let go of the {part} at {Units.Seconds(choreography.Playhead)}"
            : null;

    /// <summary>What a run says while the Timeline still holds someone, or null once it doesn't.</summary>
    public static string? NotLetGo(ChoreographySession choreography) =>
        choreography.HoldsAnyone ? "the Timeline didn't let go of everyone" : null;

    /// <summary>What a run says when the Timeline's window hasn't opened, or null when it's open.</summary>
    public static string? NotOpen(ChoreographySession choreography) =>
        choreography.PanelOpen ? null : "the Timeline window didn't open";

    /// <summary>What a run says when Vista isn't in Live once asked, or null when it is.</summary>
    public static string? NotLive(GameSession game) =>
        game.State.Mode == CameraMode.Live
            ? null
            : $"Live didn't start: {game.State.LiveRefusal ?? "it gives no reason"}";

    /// <summary>What a run says when Live isn't playing once asked, or null when it is.</summary>
    public static string? NotPlaying(GameSession game) => game.State.IsPlaying ? null : "Live didn't play";

    /// <summary>The first part whose own actor the Timeline doesn't hold, and its row; null when it holds both.</summary>
    private static (string Part, int Row)? NotHeld(
        ChoreographySession choreography,
        GposeCharacter lead,
        GposeCharacter partner
    )
    {
        bool Holds(int row, GposeCharacter who) => choreography.Holds(row) && choreography.RowOf(who) == row;
        return !Holds(SelfTestChecks.LeadRow, lead) ? ("lead", SelfTestChecks.LeadRow)
            : !Holds(SelfTestChecks.PartnerRow, partner) ? ("partner", SelfTestChecks.PartnerRow)
            : null;
    }
}
#endif
