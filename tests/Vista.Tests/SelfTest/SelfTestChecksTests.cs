#if DEBUG
using Vista.Core.SelfTest;
using Xunit;

namespace Vista.Tests.SelfTest;

public class SelfTestChecksTests
{
    [Fact]
    public void TheSceneHasItsReservedName() => Assert.Equal("Vista - Self Test", SelfTestChecks.SceneName);

    [Fact]
    public void TheRegressionFilesAreTheOnesGenerated() =>
        Assert.Equal(
            ("Vista - Camera Regression.json", "Vista - Camera Regression Cases.json"),
            ($"{SelfTestChecks.RegressionName}.json", $"{SelfTestChecks.RegressionCases}.json")
        );

    [Fact]
    public void TheLeadsFurthestFromTheShotsIsTheirSecondMark() =>
        // From (1, 0, 3): the start (0, 0, 0) is √(1 + 9) = 3.162 away, mark 1 (4, 0, 3) is 3 and mark 2 (-2.3, 0, 3) is 3.3.
        Assert.Equal(3.3f, SelfTestChecks.LeadReach, 1e-5f);
}
#endif
