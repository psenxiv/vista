#if DEBUG
using System.Globalization;
using static System.FormattableString;

namespace Vista.Core.SelfTest;

/// <summary>What the Timeline checks share, and whether the lead's target outlasted the Timeline's window.</summary>
public static class SelfTestTimelineRules
{
    /// <summary>How many frames the game is given to change over once an animation starts or a seat is taken: a started animation shows in its slot by the game's next update, and this leaves room for one that loads first.</summary>
    public const int Changeover = 10;

    /// <summary>How long after its flag, in seconds, a target or expression may still differ.</summary>
    public const double Settle = 0.5;

    /// <summary>How far, in radians, a playing actor may face from the way the schedule has them.</summary>
    public const float FacingRadians = 0.02f;

    /// <summary>How long, in seconds, the Timeline's window is closed for before the target is judged.</summary>
    public const double ClosedSeconds = 1.0;

    /// <summary>Passes when the lead's target was <paramref name="asked"/> <paramref name="before"/> the window closed and still is <paramref name="closedFor"/> seconds later; null is one not read.</summary>
    public static SelfTestResult WindowClosed(double closedFor, ulong asked, ulong? before, ulong? held)
    {
        const string check = SelfTestChecks.WindowClosed;
        if (before != asked)
            return SelfTestResult.Fail(check, $"before it closed, {Target(before, asked)}");
        if (!(closedFor >= ClosedSeconds))
            return SelfTestResult.Fail(
                check,
                Invariant($"read {closedFor:0.00} s after it closed, expected at least {ClosedSeconds:0.##} s")
            );
        return held == asked
            ? SelfTestResult.Pass(check, Invariant($"the lead's target still held {closedFor:0.00} s after"))
            : SelfTestResult.Fail(check, Invariant($"{closedFor:0.00} s after, {Target(held, asked)}"));
    }

    /// <summary>A target read that isn't the one asked for, in the hexadecimal the log gives ids in.</summary>
    internal static string Target(ulong? held, ulong asked) =>
        held is { } id
            ? string.Create(CultureInfo.InvariantCulture, $"target {id:X}, expected {asked:X}")
            : "target not read";
}
#endif
