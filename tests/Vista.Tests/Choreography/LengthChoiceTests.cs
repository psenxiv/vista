using Vista.Core.Choreography;
using Xunit;
using static Vista.Tests.Choreography.ChoreographyFixtures;

namespace Vista.Tests.Choreography;

public class LengthChoiceTests
{
    // Sit opens with 0.5 s and each run then takes 2 s, so n runs last 0.5 + 2n.
    private static EmoteAction Sitting(EmoteLength length, float? rotation = null) =>
        new(1.0, Sit, length, rotation) { TurnSpeed = Turn };

    private static int TimesOf(ActorSchedule schedule) =>
        Assert.IsType<EmoteLength.Times>(LengthChoice.As(schedule, 0, EmoteLengthKind.Times)).Count;

    private static double SecondsOf(ActorSchedule schedule) =>
        Assert.IsType<EmoteLength.Seconds>(LengthChoice.As(schedule, 0, EmoteLengthKind.Seconds)).Value;

    [Fact]
    public void EachLengthIsOfItsKind()
    {
        Assert.Equal(EmoteLengthKind.Times, LengthChoice.KindOf(new EmoteLength.Times(2)));
        Assert.Equal(EmoteLengthKind.Seconds, LengthChoice.KindOf(new EmoteLength.Seconds(3.0)));
        Assert.Equal(EmoteLengthKind.Open, LengthChoice.KindOf(new EmoteLength.Open()));
    }

    [Theory]
    [InlineData(4.5, 2)] // (4.5 - 0.5) / 2 = 2.
    [InlineData(5.4, 2)] // 2.45 runs.
    [InlineData(5.5, 3)] // 2.5 runs: the more of the two.
    [InlineData(0.2, 1)] // Not even its opening.
    public void SecondsBecomeTheNearestRuns(double seconds, int runs) =>
        Assert.Equal(runs, TimesOf(Schedule([Sitting(new EmoteLength.Seconds(seconds))])));

    [Fact]
    public void TimesBecomeTheSecondsTheyLast() =>
        // 0.5 + 3 * 2.
        Assert.Equal(6.5, SecondsOf(Schedule([Sitting(new EmoteLength.Times(3))])), 1e-6);

    [Fact]
    public void TheTurnIsNotCounted() =>
        // A quarter turn first, 0.25 s, which the block has and the length doesn't.
        Assert.Equal(2.5, SecondsOf(Schedule([Sitting(new EmoteLength.Times(1), MathF.PI / 2f)])), 1e-6);

    [Fact]
    public void AnOpenOneLastsUntilTheNextAction()
    {
        // From 1 s to the wave's start at 8: 7 s, and (7 - 0.5) / 2 = 3.25 runs.
        var schedule = Schedule([Sitting(new EmoteLength.Open()), Waves(1, start: 8.0)]);

        Assert.Equal(7.0, SecondsOf(schedule), 1e-6);
        Assert.Equal(3, TimesOf(schedule));
    }

    [Fact]
    public void AnEndlessOneStartsWithOneRun()
    {
        var schedule = Schedule([Sitting(new EmoteLength.Open())]);

        // 0.5 + 1 * 2.
        Assert.Equal(2.5, SecondsOf(schedule), 1e-6);
        Assert.Equal(1, TimesOf(schedule));
    }

    [Fact]
    public void ChoosingOpenMakesItOpenWhateverItWas() =>
        Assert.Equal(
            new EmoteLength.Open(),
            LengthChoice.As(Schedule([Sitting(new EmoteLength.Times(3))]), 0, EmoteLengthKind.Open)
        );
}
