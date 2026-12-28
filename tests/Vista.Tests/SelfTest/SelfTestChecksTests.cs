#if DEBUG
using Vista.Core.SelfTest;
using Vista.Tests.Regression;
using Xunit;

namespace Vista.Tests.SelfTest;

public class SelfTestChecksTests
{
    [Fact]
    public void TheSceneHasItsReservedName() => Assert.Equal("Vista - Self Test", SelfTestChecks.SceneName);

    [Fact]
    public void TheCasesFileIsTheOneGenerated() =>
        Assert.Equal(RegressionScene.CasesFileName, $"{SelfTestChecks.RegressionCases}.json");

    [Fact]
    public void TheLeadsFurthestFromTheShotsIsTheirSecondMarkOnASlope() =>
        // From (1, 0, 3): the start (0, 0, 0) is √(1 + 9) = 3.162 away, mark 1 (4, 0, 3) is 3 and mark 2 (-2.3, 0, 3) is 3.3.
        // The ground may be 1 above or below: √(3.3² + 1²) = √11.89 = 3.44819.
        Assert.Equal(3.44819f, SelfTestChecks.LeadReach, 1e-5f);
}
#endif
