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
    public void TheSceneHasItsReservedName() => Assert.Equal("Vista - Self Test", SelfTestChecks.SceneName);

    /// <summary>Why the GPose checks can't start with everything as it must be but what's given.</summary>
    private static string? Refusal(
        bool running = false,
        bool loggedIn = true,
        bool stopped = false,
        bool betweenAreas = false,
        bool inGpose = true,
        bool leadPresent = true,
        bool leadDrawn = true,
        bool partnerPresent = true,
        bool partnerDrawn = true,
        string? loadRefusal = null
    ) =>
        SelfTestChecks.Refusal(
            running,
            loggedIn,
            stopped,
            betweenAreas,
            inGpose,
            leadPresent,
            leadDrawn,
            partnerPresent,
            partnerDrawn,
            loadRefusal
        );

    [Fact]
    public void TheGposeChecksRunOnlyWhenEveryConditionHolds()
    {
        Assert.Null(Refusal());
        Assert.Equal("Self-test: running; wait for it to end.", Refusal(running: true));
        Assert.Equal("Self-test: log in first.", Refusal(loggedIn: false));
        Assert.Equal("Self-test: Vista has stopped; reload it first.", Refusal(stopped: true));
        Assert.Equal("Self-test: wait until you've arrived.", Refusal(betweenAreas: true));
        Assert.Equal("Self-test: go into GPose first.", Refusal(inGpose: false));
        Assert.Equal("Self-test: the lead isn't in GPose.", Refusal(leadPresent: false, leadDrawn: false));
        Assert.Equal("Self-test: the lead isn't drawn.", Refusal(leadDrawn: false));
        Assert.Equal(
            "Self-test: choose a partner who's in GPose.",
            Refusal(partnerPresent: false, partnerDrawn: false)
        );
        Assert.Equal("Self-test: the partner isn't drawn.", Refusal(partnerDrawn: false));
        Assert.Equal("It can't load.", Refusal(loadRefusal: "It can't load."));
    }
}
#endif
