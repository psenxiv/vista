#if DEBUG
using Vista.Core.SelfTest;
using Vista.Tests.Regression;
using Xunit;

namespace Vista.Tests.SelfTest;

public class SelfTestChecksTests
{
    [Fact]
    public void TheScenesHaveTheirReservedNames() =>
        Assert.Equal(
            ("Vista - Self Test", "Vista - Self Test Cameras"),
            (SelfTestChecks.SceneName, SelfTestChecks.RegressionName)
        );

    [Fact]
    public void ThePlayersOwnCopyOfTheRegressionSceneIsntReplaced() =>
        Assert.NotEqual(RegressionScene.FileName, $"{SelfTestChecks.RegressionName}.json");

    [Fact]
    public void TheRegressionFilesAreTheOnesGenerated() =>
        Assert.Equal(
            (RegressionScene.FileName, RegressionScene.CasesFileName),
            ($"{SelfTestChecks.RegressionFile}.json", $"{SelfTestChecks.RegressionCases}.json")
        );

    [Fact]
    public void TheLeadsFurthestFromTheShotsIsTheirSecondMarkOnASlope() =>
        // From (1, 0, 3): the start (0, 0, 0) is √(1 + 9) = 3.162 away, mark 1 (4, 0, 3) is 3 and mark 2 (-2.3, 0, 3) is 3.3.
        // The ground may be 1 above or below: √(3.3² + 1²) = √11.89 = 3.44819.
        Assert.Equal(3.44819f, SelfTestChecks.LeadReach, 1e-5f);
}
#endif
