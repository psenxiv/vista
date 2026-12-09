using Vista.Core.Choreography;
using Xunit;

namespace Vista.Tests.Choreography;

public class GameEndTests
{
    private const double Tolerance = 1e-9;

    // Laugh, played once: no opening and a 5.167 s run.
    private static readonly EmoteRun Laugh = new(0.0, 5.167);

    [Fact]
    public void NearItsEndItIsHeldAMarginBeforeWhereTheGameEndsIt() =>
        // 5.167 − 0.4 − 0.1 = 4.667 s at the latest.
        Assert.Equal(4.667, GameEnd.Hold(5.0, Laugh), Tolerance);

    [Fact]
    public void BeforeThenItIsHeldWhereItIs() =>
        // 3.0 s is before 4.667 s.
        Assert.Equal(3.0, GameEnd.Hold(3.0, Laugh), Tolerance);

    [Fact]
    public void ItIsNeverHeldBeforeItsBeginning() =>
        // −1 s is before the beginning, so 0.
        Assert.Equal(0.0, GameEnd.Hold(-1.0, Laugh), Tolerance);

    [Fact]
    public void OneShorterThanItsLeadAndMarginIsHeldAtItsBeginning() =>
        // 0.3 − 0.4 − 0.1 = −0.2 s, below the beginning, so 0.
        Assert.Equal(0.0, GameEnd.Hold(0.2, new EmoteRun(0.0, 0.3)), Tolerance);

    [Fact]
    public void ItsOpeningCountsTowardsItsEnd() =>
        // A 1.5 s opening and a 2.0 s run end at 3.5 s; 3.5 − 0.4 − 0.1 = 3.0 s.
        Assert.Equal(3.0, GameEnd.Hold(3.4, new EmoteRun(1.5, 2.0)), Tolerance);
}
