#if DEBUG
using Vista.Core.SelfTest;
using Vista.Plugin.Choreography;

namespace Vista.Plugin.SelfTest;

/// <summary>What the checks that play the Timeline share: waiting for a step, and whether the Timeline holds the actors chosen.</summary>
internal static class RunSteps
{
    /// <summary>How long, in milliseconds, each step waited for is given, and what plays to move on: taking hold is tried every quarter of a second.</summary>
    public const long Wait = 5000;

    /// <summary>Yields a frame at a time until <paramref name="met"/> or it has taken too long.</summary>
    public static IEnumerable<int> Until(Func<bool> met)
    {
        for (var until = Environment.TickCount64 + Wait; !met() && Environment.TickCount64 < until; )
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
            ? $"the Timeline let go of the {part} at {Seconds(choreography.Playhead)}"
            : null;

    /// <summary>What a run says while the Timeline still holds someone, or null once it doesn't.</summary>
    public static string? NotLetGo(ChoreographySession choreography) =>
        choreography.HoldsAnyone ? "the Timeline didn't let go of everyone" : null;

    /// <summary>A time as the lines give it.</summary>
    public static string Seconds(double time) => FormattableString.Invariant($"{time:0.00} s");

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
