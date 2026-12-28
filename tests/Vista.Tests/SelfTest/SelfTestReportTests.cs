#if DEBUG
using Vista.Core.SelfTest;
using Xunit;

namespace Vista.Tests.SelfTest;

public class SelfTestReportTests
{
    [Fact]
    public void TheStartLineGivesTheBuildAndTimeAndAsksThePlayerToKeepStill() =>
        Assert.Equal(
            "[selftest] ===== START ===== build 0.9.0.1, 2026-09-25 14:03:07. Stand still and don't touch the keyboard or mouse until it ends.",
            SelfTestReport.StartLine("0.9.0.1", new DateTime(2026, 9, 25, 14, 3, 7))
        );

    // Three passes, one fail and one skip.
    private static readonly SelfTestResult[] Results =
    [
        SelfTestResult.Pass("touch points", "4 of 4 installed"),
        SelfTestResult.Fail("movement lock", "counter 2 then 2, expected 3"),
        SelfTestResult.Skip("game UI", "the game UI was already hidden"),
        SelfTestResult.Pass("input hooks", "5 of 5 enabled while held, 0 after release"),
        SelfTestResult.Pass("scene dry run", "12 frames well-formed and read back exactly"),
    ];

    [Fact]
    public void TheEndLineCountsEachOutcome() =>
        Assert.Equal(
            "[selftest] ===== END: 3 passed, 1 failed, 1 skipped =====",
            SelfTestReport.EndLine(Results, stopped: false)
        );

    [Fact]
    public void TheEndLineSaysWhenTheRunLeftVistaStopped() =>
        Assert.Equal(
            "[selftest] ===== END: 3 passed, 1 failed, 1 skipped ===== Vista has stopped until it's reloaded.",
            SelfTestReport.EndLine(Results, stopped: true)
        );

    [Fact]
    public void AnEmptyRunEndsWithNoCounts() =>
        Assert.Equal("[selftest] ===== END: 0 passed, 0 failed, 0 skipped =====", SelfTestReport.EndLine([], false));

    [Fact]
    public void ACheckLineGivesItsOutcomeNameAndNumbers()
    {
        // A typical passing line.
        Assert.Equal(
            "[selftest] FAIL movement lock: counter 2 then 2, expected 3",
            SelfTestResult.Fail("movement lock", "counter 2 then 2, expected 3").Line
        );
        Assert.Equal("[selftest] PASS input hooks: all", SelfTestResult.Pass("input hooks", "all").Line);
        Assert.Equal("[selftest] SKIP game UI: hidden", SelfTestResult.Skip("game UI", "hidden").Line);
    }

    // The log's lines for the seven checks run outside GPose, which are read back by their exact form.
    [Theory]
    [InlineData("touch points", "4 of 4 installed", "[selftest] PASS touch points: 4 of 4 installed")]
    [InlineData(
        "camera round trip",
        "3 frames read back exactly; handed back 0.00 cm and 0.000° from where it was",
        "[selftest] PASS camera round trip: 3 frames read back exactly; handed back 0.00 cm and 0.000° from where it was"
    )]
    [InlineData("movement lock", "counter 2 then 3 then 2", "[selftest] PASS movement lock: counter 2 then 3 then 2")]
    [InlineData("game UI", "shown, then hidden, then shown", "[selftest] PASS game UI: shown, then hidden, then shown")]
    [InlineData(
        "input hooks",
        "5 of 5 enabled while held, 0 after release",
        "[selftest] PASS input hooks: 5 of 5 enabled while held, 0 after release"
    )]
    [InlineData(
        "scene dry run",
        "2 frames well-formed and read back exactly",
        "[selftest] PASS scene dry run: 2 frames well-formed and read back exactly"
    )]
    [InlineData("error handling", "stopped for a fault", "[selftest] PASS error handling: stopped for a fault")]
    public void TheLogLineOfEachCheckOutsideGpose(string check, string detail, string line) =>
        Assert.Equal(line, SelfTestResult.Pass(check, detail).Line);

    [Fact]
    public void ARefusalIsTaggedInTheLog() =>
        Assert.Equal("[selftest] Self-test: log in first.", SelfTestReport.Line("Self-test: log in first."));

    [Theory]
    [InlineData(SelfTestOutcome.Pass, "0.00 y under the lead", "pass  ground: 0.00 y under the lead")]
    [InlineData(SelfTestOutcome.Fail, "no ground found under the lead", "fail  ground: no ground found under the lead")]
    [InlineData(SelfTestOutcome.Skip, "not in GPose", "skip  ground: not in GPose")]
    public void TheWindowLineIsUntaggedWithItsOutcomeInLowerCase(SelfTestOutcome outcome, string detail, string line) =>
        Assert.Equal(line, new SelfTestResult("ground", outcome, detail).WindowLine);

    [Fact]
    public void TheWindowStartLineGivesTheBuildAndTime() =>
        Assert.Equal(
            "Self-test, build 0.18.0.1, 00:41",
            SelfTestReport.WindowStartLine("0.18.0.1", new DateTime(2026, 12, 29, 0, 41, 30))
        );

    [Fact]
    public void TheSummaryCountsEachOutcome()
    {
        SelfTestResult[] results =
        [
            .. Enumerable.Repeat(SelfTestResult.Pass("a", ""), 14),
            .. Enumerable.Repeat(SelfTestResult.Skip("b", ""), 3),
        ];

        Assert.Equal("14 passed, 0 failed, 3 skipped", SelfTestReport.Summary(results));
    }

    [Fact]
    public void ARunCutShortSaysWhy() =>
        Assert.Equal("cut short: the lead left GPose", SelfTestReport.CutShort("the lead left GPose"));

    [Fact]
    public void OfPassesOnlyWhenTold()
    {
        Assert.Equal(SelfTestOutcome.Pass, SelfTestResult.Of("x", true, "d").Outcome);
        Assert.Equal(SelfTestOutcome.Fail, SelfTestResult.Of("x", false, "d").Outcome);
    }
}
#endif
