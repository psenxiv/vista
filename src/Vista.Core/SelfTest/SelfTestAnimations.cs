#if DEBUG
using System.Globalization;

namespace Vista.Core.SelfTest;

/// <summary>Whether the game plays what Vista asked for during each action, past its first frames, and goes on from its opening; every one of <paramref name="expected"/> must have been judged.</summary>
public sealed class SelfTestAnimations(params IReadOnlyList<(string Actor, string Action)> expected)
{
    private readonly SelfTestFrames frames = new(
        SelfTestChecks.Animations,
        [.. expected.Select(e => Part(e.Actor, e.Action))]
    );
    private readonly Dictionary<(string Part, double Began), Play> plays = [];

    /// <summary>How many frames each play of an action took to show, and to go on from its opening, for the log.</summary>
    public string Facts =>
        $"{SelfTestChecks.Animations}: first shown on frame "
        + string.Join(
            ", ",
            plays.Select(play =>
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"{Frame(play.Value.ShownOn)} of {play.Value.Frames} ({play.Key.Part} from {play.Key.Began:0.00} s{(play.Value.Opening == 0 ? "" : $", past its opening on frame {Frame(play.Value.MainOn)}")})"
                )
            )
        )
        + $"; {frames.Failed} of {frames.Judged} failed";

    /// <summary>Judges what <paramref name="actor"/>'s body was <paramref name="playing"/> in a frame it was <paramref name="asked"/> to play at <paramref name="time"/> seconds; null is not read.</summary>
    public void Check(string actor, double time, AskedAnimation asked, ushort? playing)
    {
        var part = Part(actor, asked.Action);
        var main = playing is { } id && id == asked.Main;
        var shows = main || (asked.Opening != 0 && playing == asked.Opening);
        var (count, shownOn, mainOn, _) = plays.GetValueOrDefault((part, asked.Began));
        count++;
        plays[(part, asked.Began)] = new Play(
            count,
            shownOn ?? (shows ? count : null),
            mainOn ?? (main ? count : null),
            asked.Opening
        );
        if (count <= SelfTestTimelineRules.Changeover)
            return;
        frames.Judge(
            part,
            time,
            shows ? null
                : playing is null ? "not read"
                : asked.Main is null ? $"animation {playing}, and the one asked for isn't known"
                : $"animation {playing}, expected {(asked.Opening == 0 ? "" : $"{asked.Opening} or ")}{asked.Main}"
        );
    }

    /// <summary>The check's result.</summary>
    public SelfTestResult Result()
    {
        var result = frames.Result(
            $"each shown by its frame {plays.Values.Select(play => play.ShownOn ?? 0).DefaultIfEmpty().Max()}"
        );
        if (result.Outcome == SelfTestOutcome.Fail)
            return result;
        // The game goes on by itself, however long the opening is, so only never doing so is a fault.
        foreach (var ((part, began), play) in plays)
            if (play is { Opening: not 0, MainOn: null })
                return SelfTestResult.Fail(
                    SelfTestChecks.Animations,
                    string.Create(
                        CultureInfo.InvariantCulture,
                        $"{part} from {began:0.00} s never went on from its opening, animation {play.Opening}"
                    )
                );
        return result;
    }

    private static string Frame(int? on) => on is { } frame ? frame.ToString(CultureInfo.InvariantCulture) : "none";

    private static string Part(string actor, string action) => $"{actor}'s {action}";

    /// <summary>One play of an action: how many frames were read, the first that showed it, the first that showed its main timeline, and its opening, 0 for none.</summary>
    private readonly record struct Play(int Frames, int? ShownOn, int? MainOn, ushort Opening);
}
#endif
