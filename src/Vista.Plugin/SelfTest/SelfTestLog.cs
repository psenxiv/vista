#if DEBUG
using Vista.Core.SelfTest;

namespace Vista.Plugin.SelfTest;

/// <summary>The self-test's lines for the log that the window doesn't show, each with its tag.</summary>
internal static class SelfTestLog
{
    /// <summary>Logs <paramref name="template"/> with its <paramref name="values"/>.</summary>
    public static void Write(string template, params object[] values) =>
        Plugin.Log.Information(SelfTestReport.Line(template), values);

    /// <summary>Logs what threw, and <paramref name="what"/> it was doing.</summary>
    public static void Threw(Exception ex, string what) => Plugin.Log.Error(ex, SelfTestReport.Line(what));
}
#endif
