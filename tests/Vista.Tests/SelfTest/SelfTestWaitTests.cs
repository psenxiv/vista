#if DEBUG
using Vista.Core.SelfTest;
using Xunit;

namespace Vista.Tests.SelfTest;

// Five seconds, 5000 ms, is what each is given to move on.
public class SelfTestWaitTests
{
    [Fact]
    public void WhatNeverMovesStandsStillAfterFiveSeconds()
    {
        var wait = new SelfTestWait("Live", 1000, 0.0);

        Assert.Null(wait.See(6000, 0.0));
        Assert.Equal("Live stood still at 0.00 s", wait.See(6001, 0.0));
    }

    [Fact]
    public void EachMoveGivesItFiveSecondsMore()
    {
        var wait = new SelfTestWait("the Timeline", 1000, 0.0);

        Assert.Null(wait.See(5000, 3.2));
        Assert.Equal(3.2, wait.Head);
        Assert.Null(wait.See(10000, 3.2));
        Assert.Equal("the Timeline stood still at 3.20 s", wait.See(10001, 3.2));
        // Moving back is moving.
        Assert.Null(wait.See(10002, 1.0));
    }

    [Fact]
    public void WhatHasMovedOnButNotFinishedInTimeHasTakenTooLong()
    {
        var wait = new SelfTestWait("Live", 1000, 0.0, limit: 60000);

        Assert.Null(wait.See(61000, 9.0));
        Assert.Equal("Live hadn't finished after 60 s, at 9.50 s", wait.See(61001, 9.5));
    }

    [Fact]
    public void WithNoLimitItMayTakeAnyTime() =>
        Assert.Null(new SelfTestWait("the Timeline", 0, 0.0).See(10_000_000, 9.0));

    [Fact]
    public void WhereItIsCanBeSaidAnotherWay()
    {
        var wait = new SelfTestWait("Live", 0, 0.0, limit: 7000);

        Assert.Equal("Live stood still in Hairpin", wait.See(5001, 0.0, "in Hairpin"));
        Assert.Equal("Live hadn't finished after 7 s, in Hairpin", wait.See(7001, 1.0, "in Hairpin"));
    }

    // The Timeline goes to its end from up to a millisecond before it.
    [Theory]
    [InlineData(18.0, null)]
    [InlineData(17.9995, null)]
    [InlineData(17.99, "the Timeline stopped playing at 17.99 s, before its end")]
    [InlineData(4.5, "the Timeline stopped playing at 4.50 s, before its end")]
    public void WhatStopsBeforeItsEndIsntFinished(double at, string? expected) =>
        Assert.Equal(expected, new SelfTestWait("the Timeline", 0, 0.0).Stopped(at, 18.0));

    [Fact]
    public void WhatStopsExactlyAMillisecondBeforeItsEndIsFinished() =>
        // A millisecond's Timeline stopped at 0, where the limit is met with nothing to round.
        Assert.Null(new SelfTestWait("the Timeline", 0, 0.0).Stopped(0.0, 0.001));
}
#endif
