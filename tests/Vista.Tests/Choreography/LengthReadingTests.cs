using Vista.Core.Choreography;
using Xunit;

namespace Vista.Tests.Choreography;

public class LengthReadingTests
{
    private const double After = 0.5;

    [Fact]
    public void ALengthIsBelievedOnTheThirdEqualFrame()
    {
        var reading = Started(10.0);
        // Past the half second, the same length on three frames running: given on the third.
        Assert.Null(reading.Read(1.5f, After, 10.6));
        Assert.Null(reading.Read(1.5f, After, 10.7));
        Assert.Equal(1.5f, reading.Read(1.5f, After, 10.8));
    }

    [Fact]
    public void AChangedLengthCountsAgain()
    {
        var reading = Started(10.0);
        reading.Read(1.5f, After, 10.6);
        reading.Read(1.5f, After, 10.7);
        // Another length: it's the first of its run, and needs two more.
        Assert.Null(reading.Read(2.0f, After, 10.8));
        Assert.Null(reading.Read(2.0f, After, 10.9));
        Assert.Equal(2.0f, reading.Read(2.0f, After, 11.0));
    }

    [Fact]
    public void NoLengthCountsAgain()
    {
        var reading = Started(10.0);
        reading.Read(1.5f, After, 10.6);
        reading.Read(1.5f, After, 10.7);
        Assert.Null(reading.Read(null, After, 10.8));
        Assert.Null(reading.Read(1.5f, After, 10.9));
        Assert.Null(reading.Read(1.5f, After, 11.0));
        Assert.Equal(1.5f, reading.Read(1.5f, After, 11.1));
    }

    [Fact]
    public void NothingIsReadUntilAfterHasPassed()
    {
        var reading = Started(10.0);
        // 0.3 s and exactly 0.5 s after the start aren't past it, and reset the count.
        Assert.Null(reading.Read(1.5f, After, 10.3));
        Assert.Null(reading.Read(1.5f, After, 10.5));
        Assert.Null(reading.Read(1.5f, After, 10.6));
        Assert.Null(reading.Read(1.5f, After, 10.7));
        Assert.Equal(1.5f, reading.Read(1.5f, After, 10.8));
    }

    [Fact]
    public void ALengthIsStillReadAtTwoSeconds()
    {
        var reading = Started(10.0);
        // 1.8, 1.9 and exactly 2 s after the start: 2 s is still within the time a length can change in.
        Assert.Null(reading.Read(1.5f, After, 11.8));
        Assert.Null(reading.Read(1.5f, After, 11.9));
        Assert.Equal(1.5f, reading.Read(1.5f, After, 12.0));
    }

    [Fact]
    public void NothingIsReadPastTwoSeconds()
    {
        var reading = Started(10.0);
        // 2.1, 2.2 and 2.3 s after the start: past the 2 s a length can still change in.
        Assert.Null(reading.Read(1.5f, After, 12.1));
        Assert.Null(reading.Read(1.5f, After, 12.2));
        Assert.Null(reading.Read(1.5f, After, 12.3));
    }

    [Fact]
    public void TheSameLengthIsntGivenTwice()
    {
        var reading = Started(10.0);
        reading.Read(1.5f, After, 10.6);
        reading.Read(1.5f, After, 10.7);
        Assert.Equal(1.5f, reading.Read(1.5f, After, 10.8));
        Assert.Null(reading.Read(1.5f, After, 10.9));
        Assert.Null(reading.Read(1.5f, After, 11.0));
        Assert.Null(reading.Read(1.5f, After, 11.1));
    }

    [Fact]
    public void ARestartGivesTheSameLengthAgain()
    {
        var reading = Started(10.0);
        reading.Read(1.5f, After, 10.6);
        reading.Read(1.5f, After, 10.7);
        reading.Read(1.5f, After, 10.8);
        reading.Restart(20.0);
        reading.Read(1.5f, After, 20.6);
        reading.Read(1.5f, After, 20.7);
        Assert.Equal(1.5f, reading.Read(1.5f, After, 20.8));
    }

    [Fact]
    public void AnotherTimelineBeginsAgainWhenItsSeen()
    {
        var reading = Started(10.0);
        reading.See(7, 10.0);
        // Slot 0 went on to timeline 9 at 11.5 s: its half second runs from then.
        reading.See(9, 11.5);
        Assert.Null(reading.Read(1.5f, After, 11.9));
        Assert.Null(reading.Read(1.5f, After, 12.1));
        Assert.Null(reading.Read(1.5f, After, 12.2));
        Assert.Equal(1.5f, reading.Read(1.5f, After, 12.3));
    }

    [Fact]
    public void TheSameTimelineSeenAgainDoesntBeginAgain()
    {
        var reading = Started(10.0);
        reading.See(7, 10.0);
        // Seen again at 10.6 s: still 0.6 s since its start, so the count runs on.
        reading.See(7, 10.6);
        reading.Read(1.5f, After, 10.6);
        reading.Read(1.5f, After, 10.7);
        Assert.Equal(1.5f, reading.Read(1.5f, After, 10.8));
    }

    private static LengthReading Started(double at)
    {
        var reading = new LengthReading();
        reading.Restart(at);
        return reading;
    }
}
