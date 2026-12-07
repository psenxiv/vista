using Vista.Core.Choreography;
using Xunit;
using static Vista.Tests.Choreography.ChoreographyFixtures;

namespace Vista.Tests.Choreography;

public class EmoteRunTests
{
    [Theory]
    // Wave's runs are 1.5 s with no opening: 0 and 1.4 are in the first; 1.5 starts the second; 4.0 / 1.5 = 2.67, the third.
    [InlineData(0.0, 0)]
    [InlineData(1.4, 0)]
    [InlineData(1.5, 1)]
    [InlineData(4.0, 2)]
    public void TheRunPlayingIsCountedFromTheFirst(double time, int run) => Assert.Equal(run, WaveRun.RunAt(time));

    [Fact]
    public void AMomentJustBeforeARunsEndIsStillInIt() =>
        // 1.4995 / 1.5 = 0.9997, still the first run.
        Assert.Equal(0, WaveRun.RunAt(1.4995));

    [Theory]
    // With a 1.5 s opening and 2 s runs: 1.0 is in the opening; 3.4 is in the first run (ending at 3.5); 3.5 starts the second.
    [InlineData(1.0, 0)]
    [InlineData(3.4, 0)]
    [InlineData(3.5, 1)]
    public void TheOpeningIsPartOfTheFirstRun(double time, int run) =>
        Assert.Equal(run, new EmoteRun(1.5, 2.0).RunAt(time));

    [Fact]
    public void ARunWithNoLengthIsAlwaysTheFirst() => Assert.Equal(0, new EmoteRun(0.0, 0.0).RunAt(10.0));
}
