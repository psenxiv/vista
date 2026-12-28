#if DEBUG
using System.Globalization;

namespace Vista.Core.SelfTest;

/// <summary>The self-test's lines other than its checks': the log's are tagged so a run can be picked out, the window's aren't.</summary>
public static class SelfTestReport
{
    /// <summary>What every self-test line starts with.</summary>
    public const string Tag = "[selftest]";

    /// <summary><paramref name="text"/> as a self-test line.</summary>
    public static string Line(string text) => $"{Tag} {text}";

    /// <summary>The line opening a run: the marker, the build and the time, and a request to keep still.</summary>
    public static string StartLine(string version, DateTime time) =>
        Line(
            string.Create(
                CultureInfo.InvariantCulture,
                $"===== START ===== build {version}, {time:yyyy-MM-dd HH:mm:ss}. Stand still and don't touch the keyboard or mouse until it ends."
            )
        );

    /// <summary>The line closing a run: the marker with the counts, then notes when the run was cut short and when it left Vista stopped.</summary>
    public static string EndLine(IReadOnlyCollection<SelfTestResult> results, bool cutShort, bool stopped)
    {
        var end = $"===== END: {Summary(results)} =====";
        if (cutShort)
            end = $"{end} {CutShort}";
        return Line(stopped ? $"{end} Vista has stopped until it's reloaded." : end);
    }

    /// <summary>The window's first line: the build and the time.</summary>
    public static string WindowStartLine(string version, DateTime time) =>
        string.Create(CultureInfo.InvariantCulture, $"Self-test, build {version}, {time:HH:mm}");

    /// <summary>How many checks passed and failed, as the window shows it.</summary>
    public static string Summary(IReadOnlyCollection<SelfTestResult> results)
    {
        var passed = results.Count(r => r.Outcome == SelfTestOutcome.Pass);
        var failed = results.Count(r => r.Outcome == SelfTestOutcome.Fail);
        return $"{passed} passed, {failed} failed";
    }

    /// <summary><paramref name="count"/> of <paramref name="thing"/>, as "1 frame" or "2 frames".</summary>
    public static string Counted(int count, string thing) => count == 1 ? $"1 {thing}" : $"{count} {thing}s";

    /// <summary>What follows the counts of a run that ended early; a failed line gives why.</summary>
    public const string CutShort = "The run was cut short.";
}
#endif
