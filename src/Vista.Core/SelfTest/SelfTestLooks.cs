#if DEBUG
using System.Globalization;

namespace Vista.Core.SelfTest;

/// <summary>Whether each actor holds the target and wears the expression Vista gave them, once their flags have settled; every one of <paramref name="expected"/>, as <see cref="Target"/> and <see cref="Face"/> name them, must have been judged.</summary>
public sealed class SelfTestLooks(params IReadOnlyList<string> expected)
{
    private readonly SelfTestFrames frames = new(SelfTestChecks.TargetAndExpression, expected);
    private readonly Dictionary<string, double> heldAfter = [];

    /// <summary>What an actor's target is called.</summary>
    public static string Target(string actor) => $"{actor}'s target";

    /// <summary>What an actor's expression is called.</summary>
    public static string Face(string actor) => $"{actor}'s expression";

    /// <summary>How long after its flag each was first held, for the log.</summary>
    public string Facts =>
        $"{SelfTestChecks.TargetAndExpression}: first held "
        + string.Join(
            ", ",
            expected.Select(part =>
                heldAfter.TryGetValue(part, out var since)
                    ? string.Create(CultureInfo.InvariantCulture, $"{since:0.000} s after its flag ({part})")
                    : $"never ({part})"
            )
        )
        + $"; {frames.Failed} of {frames.Judged} failed";

    /// <summary>Judges the target <paramref name="actor"/> was read to hold at <paramref name="time"/>, <paramref name="since"/> seconds after its flag; null is not read.</summary>
    public void CheckTarget(string actor, double time, double since, ulong asked, ulong? held) =>
        Check(Target(actor), time, since, held == asked ? null : SelfTestTimelineRules.Target(held, asked));

    /// <summary>Judges whether <paramref name="actor"/>'s face <paramref name="shows"/> the expression at <paramref name="time"/>, <paramref name="since"/> seconds after its flag; null is not read.</summary>
    public void CheckFace(string actor, double time, double since, bool? shows) =>
        Check(
            Face(actor),
            time,
            since,
            shows switch
            {
                true => null,
                false => "not shown",
                null => "not read",
            }
        );

    /// <summary>The check's result.</summary>
    public SelfTestResult Result() => frames.Result("both targets and the expression held");

    private void Check(string part, double time, double since, string? wrong)
    {
        if (wrong is null)
            heldAfter.TryAdd(part, since);
        if (since >= SelfTestTimelineRules.Settle)
            frames.Judge(part, time, wrong);
    }
}
#endif
