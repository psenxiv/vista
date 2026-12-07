using Vista.Core.Choreography;
using Xunit;

namespace Vista.Tests.Choreography;

public class EmoteRunTests
{
    // Wave's run, measured in game: 5.767 s and no opening.
    private static readonly EmoteRun Wave = new(0.0, 5.767);

    [Theory]
    // 0 and 5.0 are within the first run; 5.767 is the second's first moment; 12.0 / 5.767 = 2.08, the third.
    [InlineData(0.0, 0)]
    [InlineData(5.0, 0)]
    [InlineData(5.767, 1)]
    [InlineData(12.0, 2)]
    public void TheRunPlayingIsCountedFromTheFirst(double time, int run) => Assert.Equal(run, Wave.RunAt(time));

    [Fact]
    public void AMomentAHairBeforeARunsEndIsTakenAsItsEnd() =>
        // 5.7665 is within the 1 ms that counts as the same time as 5.767.
        Assert.Equal(1, Wave.RunAt(5.7665));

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
