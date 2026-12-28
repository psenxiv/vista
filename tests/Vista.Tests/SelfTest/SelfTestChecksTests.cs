#if DEBUG
using Vista.Core.SelfTest;
using Xunit;

namespace Vista.Tests.SelfTest;

public class SelfTestChecksTests
{
    private static readonly string[] Names =
    [
        "ground",
        "placing",
        "model put back",
        "model seen",
        "letting go",
        "playback",
        "animations",
        "sitting",
        "target and expression",
        "scrubbing",
        "window closed",
        "live with the timeline",
        "watch target",
        "follow target",
    ];

    [Fact]
    public void TheGposeChecksAreNamedInTheOrderTheyRun() => Assert.Equal(Names, SelfTestChecks.InGpose);

    [Fact]
    public void OutsideGposeEveryGposeCheckIsSkippedInOrder() =>
        Assert.Equal(
            Names.Select(name => new SelfTestResult(name, SelfTestOutcome.Skip, "not in GPose")),
            SelfTestChecks.SkippedOutsideGpose
        );

    [Fact]
    public void TheSceneHasItsReservedName() => Assert.Equal("Vista - Self Test", SelfTestChecks.SceneName);

    // Running, logged in, stopped, between areas, in GPose, lead present, lead drawn, load refusal; then the refusal.
    public static TheoryData<bool, bool, bool, bool, bool, bool, bool, string?, string?> Refusals =>
        new()
        {
            { false, true, false, false, true, true, true, null, null },
            { true, true, false, false, true, true, true, null, "Self-test: running; wait for it to end." },
            { false, false, false, false, true, true, true, null, "Self-test: log in first." },
            { false, true, true, false, true, true, true, null, "Self-test: Vista has stopped; reload it first." },
            { false, true, false, true, true, true, true, null, "Self-test: wait until you've arrived." },
            { false, true, false, false, false, true, true, null, "Self-test: go into GPose first." },
            { false, true, false, false, true, false, false, null, "Self-test: the lead isn't in GPose." },
            { false, true, false, false, true, true, false, null, "Self-test: the lead isn't drawn." },
            { false, true, false, false, true, true, true, "It can't load.", "It can't load." },
        };

    [Theory]
    [MemberData(nameof(Refusals))]
    public void TheGposeChecksRunOnlyWhenEveryConditionHolds(
        bool running,
        bool loggedIn,
        bool stopped,
        bool betweenAreas,
        bool inGpose,
        bool leadPresent,
        bool leadDrawn,
        string? loadRefusal,
        string? refusal
    ) =>
        Assert.Equal(
            refusal,
            SelfTestChecks.Refusal(
                running,
                loggedIn,
                stopped,
                betweenAreas,
                inGpose,
                leadPresent,
                leadDrawn,
                loadRefusal
            )
        );
}
#endif
