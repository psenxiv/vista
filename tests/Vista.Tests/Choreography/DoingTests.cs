using Vista.Core.Choreography;
using Xunit;
using static Vista.Tests.Choreography.ChoreographyFixtures;
using static Vista.Tests.Fixtures;

namespace Vista.Tests.Choreography;

public class DoingTests
{
    private static string At(ActorSchedule schedule, double time) => Doing.Words(schedule.At(time), schedule, "Wave");

    [Fact]
    public void MovingTurningAndStandingAreNamed()
    {
        // A walk of 0 to 2, a turn to 2.25, and a run of 1 s from 3.
        var schedule = Schedule([Walk(0f, 0f, 4f, QuarterTurn, start: 0.0), Run(0f, 0f, 8f, start: 3.0)]);

        Assert.Equal("Walking", At(schedule, 1.0));
        Assert.Equal("Turning", At(schedule, 2.1));
        Assert.Equal("Standing", At(schedule, 2.5));
        Assert.Equal("Running", At(schedule, 3.5));
    }

    [Theory]
    // Each run is 1.5 s.
    [InlineData(0.0, "Wave 1 of 3")]
    [InlineData(1.4, "Wave 1 of 3")]
    [InlineData(1.6, "Wave 2 of 3")]
    [InlineData(4.4, "Wave 3 of 3")]
    public void ANumberOfRunsIsCounted(double time, string words) =>
        Assert.Equal(words, At(Schedule([Waves(3, start: 0.0)]), time));

    [Fact]
    public void AnOpeningIsPartOfTheFirstRun()
    {
        // Sit opens for 0.5 s and then each run is 2 s, so the second begins at 2.5.
        var schedule = Schedule([new EmoteAction(0.0, Sit, new EmoteLength.Times(2))]);

        Assert.Equal("Wave 1 of 2", At(schedule, 0.2));
        Assert.Equal("Wave 1 of 2", At(schedule, 2.4));
        Assert.Equal("Wave 2 of 2", At(schedule, 2.6));
    }

    [Fact]
    public void OneRunSecondsAndOpenHaveNoCount()
    {
        Assert.Equal("Wave", At(Schedule([Waves(1, start: 0.0)]), 1.0));
        Assert.Equal("Wave", At(Schedule([Emote(start: 0.0)]), 2.0));
        Assert.Equal("Wave", At(Schedule([Open(start: 0.0)]), 20.0));
    }
}
