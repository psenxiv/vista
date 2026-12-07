using System.Numerics;
using Vista.Core.Choreography;
using Xunit;
using static Vista.Tests.Choreography.ChoreographyFixtures;

namespace Vista.Tests.Choreography;

public class ActorMomentTests
{
    private const double Tolerance = 1e-9;

    private static ActorMoment Emoting(EmoteAction action, double began, double into) =>
        new(Vector3.Zero, 0f, Activity.Emoting, action, began, 0, into, 1f);

    [Fact]
    public void ARepeatedEmotesThirdRunIsASinglePlayFromItsOwnStart()
    {
        var run = Emoting(Waves(3), began: 2.0, into: 4.0).InItsRun(WaveRun);

        // 4.0 is in the third 1.5 s run, which starts 2 × 1.5 = 3.0 in: 1.0 into it, and 2.0 + 3.0 = 5.0 on the timeline.
        Assert.Equal(1.0, run.Into, Tolerance);
        Assert.Equal(5.0, run.Began, Tolerance);
        Assert.Equal(new EmoteLength.Times(1), run.Emote!.Length);
        Assert.Equal(Wave, run.Emote.Emote);
    }

    [Fact]
    public void TheLastMomentOfTheLastRunStaysInIt()
    {
        // Three runs end at 4.5; 4.4995 is still the third, 4.4995 − 3.0 = 1.4995 into it.
        var run = Emoting(Waves(3), began: 0.0, into: 4.4995).InItsRun(WaveRun);

        Assert.Equal(1.4995, run.Into, Tolerance);
        Assert.Equal(3.0, run.Began, Tolerance);
    }

    [Fact]
    public void TheFirstRunKeepsItsTimes()
    {
        var run = Emoting(Waves(3), began: 2.0, into: 1.0).InItsRun(WaveRun);

        Assert.Equal(1.0, run.Into, Tolerance);
        Assert.Equal(2.0, run.Began, Tolerance);
        Assert.Equal(new EmoteLength.Times(1), run.Emote!.Length);
    }

    [Fact]
    public void ALaterRunLeavesTheOpeningOutOfItsShift()
    {
        // 1.5 s opening, 2 s runs: 4.0 is in the second run (3.5 to 5.5); shifted back by one run, 2.0, it's 2.0 in, as far into the first run's span as 4.0 is into the second's.
        var run = Emoting(Open(), began: 0.0, into: 4.0).InItsRun(new EmoteRun(1.5, 2.0));

        Assert.Equal(2.0, run.Into, Tolerance);
        Assert.Equal(2.0, run.Began, Tolerance);
    }

    [Fact]
    public void AnEmotePlayedOnceIsLeftAsItIs()
    {
        var moment = Emoting(Waves(1), began: 2.0, into: 1.0);

        Assert.Equal(moment, moment.InItsRun(WaveRun));
    }

    [Fact]
    public void AMomentNotEmotingIsLeftAsItIs()
    {
        var moment = new ActorMoment(Vector3.Zero, 0f, Activity.Walking, null, 1.0, 0, 7.0, 1f);

        Assert.Equal(moment, moment.InItsRun(WaveRun));
    }

    [Fact]
    public void ASkippedStartStaysWithinTheFirstRunsCount()
    {
        // Three 1.5 s Waves skipping their first 0.5 s: the moment counts from the full start, so 2.0 on the timeline is 2.5 in, the second run, 2.5 − 1.5 = 1.0 into it.
        var schedule = Schedule([Waves(3) with { Skip = 0.5 }]);

        var run = schedule.At(2.0).InItsRun(schedule.FullRunOf(0));

        Assert.Equal(1.0, run.Into, Tolerance);
        Assert.Equal(new EmoteLength.Times(1), run.Emote!.Length);
    }
}
