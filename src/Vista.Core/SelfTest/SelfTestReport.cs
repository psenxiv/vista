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

    /// <summary>The line closing a run: the marker with the counts, then a note when the run left Vista stopped.</summary>
    public static string EndLine(IReadOnlyCollection<SelfTestResult> results, bool stopped)
    {
        var end = $"===== END: {Summary(results)} =====";
        return Line(stopped ? $"{end} Vista has stopped until it's reloaded." : end);
    }

    /// <summary>The window's first line: the build and the time.</summary>
    public static string WindowStartLine(string version, DateTime time) =>
        string.Create(CultureInfo.InvariantCulture, $"Self-test, build {version}, {time:HH:mm}");

    /// <summary>The window's last line: how many checks passed, failed and were skipped.</summary>
    public static string Summary(IReadOnlyCollection<SelfTestResult> results)
    {
        var passed = results.Count(r => r.Outcome == SelfTestOutcome.Pass);
        var failed = results.Count(r => r.Outcome == SelfTestOutcome.Fail);
        var skipped = results.Count(r => r.Outcome == SelfTestOutcome.Skip);
        return $"{passed} passed, {failed} failed, {skipped} skipped";
    }

    /// <summary>The line saying a run ended early and why, untagged.</summary>
    public static string CutShort(string reason) => $"cut short: {reason}";
}
#endif
