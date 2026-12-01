using Vista.Core.Choreography;
using Vista.Core.Display;
using Xunit;
using static Vista.Tests.Choreography.ChoreographyFixtures;

namespace Vista.Tests.Display;

public class LengthChoiceTests
{
    // Sit opens with 0.5 s and each run then takes 2 s, so n runs last 0.5 + 2n.
    private static EmoteAction Sitting(EmoteLength length, float? rotation = null) => new(1.0, Sit, length, rotation);

    [Theory]
    [InlineData(4.5, 2)] // (4.5 - 0.5) / 2 = 2.
    [InlineData(5.4, 2)] // 2.45 runs.
    [InlineData(5.5, 3)] // 2.5 runs: the more of the two.
    [InlineData(0.2, 1)] // Not even its opening.
    public void SecondsBecomeTheNearestRuns(double seconds, int runs)
    {
        var schedule = Schedule([Sitting(new EmoteLength.Seconds(seconds))]);

        Assert.Equal(runs, LengthChoice.AsTimes(schedule, 0).Count);
    }

    [Fact]
    public void TimesBecomeTheSecondsTheyLast()
    {
        var schedule = Schedule([Sitting(new EmoteLength.Times(3))]);

        // 0.5 + 3 * 2.
        Assert.Equal(6.5, LengthChoice.AsSeconds(schedule, 0).Value, 1e-6);
    }

    [Fact]
    public void TheTurnIsNotCounted()
    {
        // A quarter turn first, 0.25 s, which the block has and the length doesn't.
        var schedule = Schedule([Sitting(new EmoteLength.Times(1), MathF.PI / 2f)]);

        Assert.Equal(2.5, LengthChoice.AsSeconds(schedule, 0).Value, 1e-6);
    }

    [Fact]
    public void AnOpenOneLastsUntilTheNextAction()
    {
        // From 1 s to the wave's start at 8: 7 s, and (7 - 0.5) / 2 = 3.25 runs.
        var schedule = Schedule([Sitting(new EmoteLength.Open()), Waves(1, start: 8.0)]);

        Assert.Equal(7.0, LengthChoice.AsSeconds(schedule, 0).Value, 1e-6);
        Assert.Equal(3, LengthChoice.AsTimes(schedule, 0).Count);
    }

    [Fact]
    public void AnEndlessOneStartsWithOneRun()
    {
        var schedule = Schedule([Sitting(new EmoteLength.Open())]);

        Assert.Equal(2.5, LengthChoice.AsSeconds(schedule, 0).Value, 1e-6);
        Assert.Equal(1, LengthChoice.AsTimes(schedule, 0).Count);
    }
}
