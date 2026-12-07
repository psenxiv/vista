using System.Numerics;
using Vista.Core.Choreography;
using Xunit;

namespace Vista.Tests.Choreography;

public class ActorMomentTests
{
    private const double Tolerance = 1e-9;

    // Wave's run, measured in game: 5.767 s and no opening.
    private static readonly EmoteRun Wave = new(0.0, 5.767);

    private static ActorMoment Emoting(EmoteLength length, double began, double into) =>
        new(Vector3.Zero, 0f, Activity.Emoting, new EmoteAction(null, 20, length), began, 0, into, 1f);

    [Fact]
    public void ARepeatedEmotesThirdRunIsASinglePlayFromItsOwnStart()
    {
        var moment = Emoting(new EmoteLength.Times(3), began: 2.0, into: 12.0);

        var run = moment.InItsRun(Wave);

        // 12.0 is in the third run, which starts 2 × 5.767 = 11.534 in: 12.0 − 11.534 = 0.466 into it, and 2.0 + 11.534 = 13.534 on the timeline.
        Assert.Equal(0.466, run.Into, Tolerance);
        Assert.Equal(13.534, run.Began, Tolerance);
        Assert.Equal(new EmoteLength.Times(1), run.Emote!.Length);
        Assert.Equal(20u, run.Emote.Emote);
    }

    [Fact]
    public void TheFirstRunKeepsItsTimes()
    {
        var run = Emoting(new EmoteLength.Times(3), began: 2.0, into: 3.0).InItsRun(Wave);

        Assert.Equal(3.0, run.Into, Tolerance);
        Assert.Equal(2.0, run.Began, Tolerance);
        Assert.Equal(new EmoteLength.Times(1), run.Emote!.Length);
    }

    [Fact]
    public void ALaterRunLeavesTheOpeningOutOfItsShift()
    {
        // 1.5 s opening, 2 s runs: 4.0 is in the second run (3.5 to 5.5); shifted back by one run, 2.0, it's 2.0 in, as far into the first run's span as 4.0 is into the second's.
        var run = Emoting(new EmoteLength.Seconds(10.0), began: 0.0, into: 4.0).InItsRun(new EmoteRun(1.5, 2.0));

        Assert.Equal(2.0, run.Into, Tolerance);
        Assert.Equal(2.0, run.Began, Tolerance);
    }

    [Fact]
    public void AnEmotePlayedOnceIsLeftAsItIs()
    {
        var moment = Emoting(new EmoteLength.Times(1), began: 2.0, into: 12.0);

        Assert.Equal(moment, moment.InItsRun(Wave));
    }

    [Fact]
    public void AMomentNotEmotingIsLeftAsItIs()
    {
        var moment = new ActorMoment(Vector3.Zero, 0f, Activity.Walking, null, 1.0, 0, 7.0, 1f);

        Assert.Equal(moment, moment.InItsRun(Wave));
    }
}
