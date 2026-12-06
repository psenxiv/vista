using Vista.Core.Tracks.Playback;
using Xunit;

namespace Vista.Tests.Tracks.Playback;

public class FollowedShotTests
{
    [Theory]
    // A 10 s shot played once from 2 s: its start until 2 s, then time − 2, then its end from 12 s.
    [InlineData(0.0, 0.0)]
    [InlineData(2.0, 0.0)]
    [InlineData(7.0, 5.0)]
    [InlineData(12.0, 10.0)]
    [InlineData(30.0, 10.0)]
    public void APlayedOnceShotHoldsItsStartThenItsEnd(double time, double clock) =>
        Assert.Equal(clock, new FollowedShot(2.0, 10.0, 1, Forever: false).ClockAt(time), 9);

    [Theory]
    // Three 4 s passes from 1 s: 6 s is 5 s in, 1 s into the second pass; 12.5 s is 11.5 s in, 3.5 s into the third; from 13 s, 12 s in, it holds 4.
    [InlineData(6.0, 1.0)]
    [InlineData(12.5, 3.5)]
    [InlineData(13.0, 4.0)]
    public void PassesRepeatThenHoldTheEnd(double time, double clock) =>
        Assert.Equal(clock, new FollowedShot(1.0, 4.0, 3, Forever: false).ClockAt(time), 9);

    [Fact]
    public void AShotLoopingForeverWrapsPastItsPasses() =>
        // 4 s passes from 0: 9 s is 1 s into the third pass.
        Assert.Equal(1.0, new FollowedShot(0.0, 4.0, 1, Forever: true).ClockAt(9.0), 9);

    [Theory]
    // Three 4 s passes from 1 s: nothing before 1 s, then time − 1 through the passes and on past their 12 s end.
    [InlineData(0.0, 0.0)]
    [InlineData(6.0, 5.0)]
    [InlineData(20.0, 19.0)]
    [InlineData(double.NaN, 0.0)]
    public void TheEffectClockRunsFromTheShotsStartWithoutFolding(double time, double clock) =>
        Assert.Equal(clock, new FollowedShot(1.0, 4.0, 3, Forever: false).EffectClockAt(time), 9);

    [Fact]
    public void AShotWithNoLengthStillRunsTheEffectClock() =>
        // A one-point shot has passes of 0 s; 3 s after its start, the effects have run 3 s.
        Assert.Equal(3.0, new FollowedShot(2.0, 0.0, 1, Forever: false).EffectClockAt(5.0), 9);

    [Fact]
    public void ATimeThatIsNotANumberIsTheStart() =>
        Assert.Equal(0.0, new FollowedShot(0.0, 4.0, 1, Forever: false).ClockAt(double.NaN));
}
