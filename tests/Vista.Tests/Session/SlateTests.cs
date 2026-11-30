using Vista.Core.Session;
using Xunit;

namespace Vista.Tests.Session;

public class SlateTests
{
    private static readonly SlateSettings ThreeSeconds = new(true, 3, true, 100, true);

    private static Slate Counting(SlateSettings settings)
    {
        var slate = new Slate();
        slate.BeginStart(settings);
        return slate;
    }

    [Fact]
    public void ANewSlateShowsNothing()
    {
        var slate = new Slate();

        Assert.Equal(SlatePhase.None, slate.Phase);
        Assert.Equal(0, slate.Count);
        Assert.False(slate.Holding);
        Assert.Null(slate.TakeCue());
        Assert.False(slate.Advance(1f));
        Assert.Equal(SlatePhase.None, slate.Phase);
    }

    [Fact]
    public void TheCountInCountsDownWholeSecondsThenFlashes()
    {
        var slate = Counting(ThreeSeconds);

        // The seconds left, rounded up: 3, 2.5, 2, 1.5, 1, 0.5.
        foreach (var count in new[] { 3, 3, 2, 2, 1, 1 })
        {
            Assert.Equal(SlatePhase.CountIn, slate.Phase);
            Assert.Equal(count, slate.Count);
            Assert.True(slate.Holding);
            Assert.False(slate.Advance(0.5f));
        }

        Assert.Equal(SlatePhase.StartFlash, slate.Phase);
        Assert.Equal(0, slate.Count);
        Assert.True(slate.Holding);

        // 0.05 s of the 0.1 s flash, then all of it.
        Assert.False(slate.Advance(0.05f));
        Assert.Equal(SlatePhase.StartFlash, slate.Phase);
        Assert.True(slate.Advance(0.05f));
        Assert.Equal(SlatePhase.None, slate.Phase);
        Assert.False(slate.Holding);
        Assert.False(slate.Advance(0.05f));
    }

    [Fact]
    public void ACountInOfNothingBeginsAtTheFlash()
    {
        var slate = Counting(ThreeSeconds with { CountIn = 0 });

        Assert.Equal(SlatePhase.StartFlash, slate.Phase);
        Assert.Equal(0, slate.Count);
        Assert.True(slate.Holding);
        Assert.Equal(SlateCue.Flash, slate.TakeCue());
    }

    [Fact]
    public void ALongFrameNeverCrossesTwoPhases()
    {
        var slate = Counting(ThreeSeconds);

        Assert.False(slate.Advance(100f));
        Assert.Equal(SlatePhase.StartFlash, slate.Phase);
        Assert.True(slate.Advance(100f));
        Assert.Equal(SlatePhase.None, slate.Phase);
    }

    [Fact]
    public void TheEndFlashEndsAfterItsLengthAndHoldsNothing()
    {
        var slate = new Slate();
        slate.BeginEnd(ThreeSeconds);

        Assert.Equal(SlatePhase.EndFlash, slate.Phase);
        Assert.Equal(0, slate.Count);
        Assert.False(slate.Holding);
        Assert.False(slate.Advance(0.05f));
        Assert.Equal(SlatePhase.EndFlash, slate.Phase);
        // 0.1 s in all.
        Assert.False(slate.Advance(0.05f));
        Assert.Equal(SlatePhase.None, slate.Phase);
    }

    [Fact]
    public void EachNumberTicksAndEachFlashChimesOnce()
    {
        var slate = Counting(ThreeSeconds);
        // As it begins at 3 s, then at 2.5, 2, 1.5, 1 and 0.5 s left, then at the flash.
        SlateCue?[] cues = [SlateCue.Tick, null, SlateCue.Tick, null, SlateCue.Tick, null, SlateCue.Flash];

        foreach (var cue in cues)
        {
            Assert.Equal(cue, slate.TakeCue());
            Assert.Null(slate.TakeCue());
            slate.Advance(0.5f);
        }

        slate.BeginEnd(ThreeSeconds);
        Assert.Equal(SlateCue.Flash, slate.TakeCue());
        Assert.Null(slate.TakeCue());
        slate.Advance(0.05f);
        Assert.Null(slate.TakeCue());
    }

    [Fact]
    public void ACueNotTakenWaits()
    {
        var slate = Counting(ThreeSeconds);

        slate.Advance(0.5f);

        Assert.Equal(SlateCue.Tick, slate.TakeCue());
    }

    [Fact]
    public void NumbersPassedOverInOneFrameTickOnce()
    {
        var slate = Counting(ThreeSeconds);
        slate.TakeCue();

        // 3 s less 2.5 s is 0.5 s left, the number 1.
        slate.Advance(2.5f);

        Assert.Equal(1, slate.Count);
        Assert.Equal(SlateCue.Tick, slate.TakeCue());
        Assert.Null(slate.TakeCue());
    }

    [Fact]
    public void ThereAreNoCuesWithoutChimes()
    {
        var quiet = ThreeSeconds with { Chimes = false };
        var slate = Counting(quiet);

        for (var i = 0; i < 6; i++)
        {
            Assert.Null(slate.TakeCue());
            slate.Advance(0.5f);
        }

        Assert.Equal(SlatePhase.StartFlash, slate.Phase);
        Assert.Null(slate.TakeCue());
        slate.BeginEnd(quiet);
        Assert.Null(slate.TakeCue());
    }

    [Fact]
    public void ASlateWithoutChimesDropsTheCueLeftByTheOneBefore()
    {
        var slate = Counting(ThreeSeconds);

        slate.BeginEnd(ThreeSeconds with { Chimes = false });

        Assert.Null(slate.TakeCue());
    }

    [Fact]
    public void CancelDropsEverything()
    {
        var slate = Counting(ThreeSeconds);

        slate.Cancel();

        Assert.Equal(SlatePhase.None, slate.Phase);
        Assert.Equal(0, slate.Count);
        Assert.False(slate.Holding);
        Assert.Null(slate.TakeCue());
        Assert.False(slate.Advance(100f));
        Assert.Equal(SlatePhase.None, slate.Phase);
    }

    [Theory]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    [InlineData(float.NegativeInfinity)]
    [InlineData(-1f)]
    [InlineData(0f)]
    public void AStepThatIsNotForwardMovesNothing(float dt)
    {
        var slate = Counting(ThreeSeconds);
        // 2 s left, so a step back would show 3 and a step on would show 1.
        slate.Advance(1f);
        slate.TakeCue();

        Assert.False(slate.Advance(dt));
        Assert.Equal(2, slate.Count);
        Assert.Null(slate.TakeCue());
        // Still exactly 2 s left: 1 s on, the number is 1.
        slate.Advance(1f);
        Assert.Equal(1, slate.Count);

        // In the flash too, which still has its whole 0.1 s.
        slate.Advance(1f);
        Assert.False(slate.Advance(dt));
        Assert.Equal(SlatePhase.StartFlash, slate.Phase);
        Assert.False(slate.Advance(0.05f));
        Assert.True(slate.Advance(0.05f));
    }

    [Fact]
    public void ACountInOutOfRangeBeginsAtItsLimit()
    {
        Assert.Equal(10, Counting(ThreeSeconds with { CountIn = 99 }).Count);
        Assert.Equal(SlatePhase.StartFlash, Counting(ThreeSeconds with { CountIn = -1 }).Phase);
    }

    [Fact]
    public void AFlashOutOfRangeLastsItsLimit()
    {
        var shortest = ThreeSeconds with { CountIn = 0, FlashMilliseconds = 1 };
        var start = Counting(shortest);
        var end = new Slate();
        end.BeginEnd(shortest);

        // 1 ms is clamped to 20 ms: 19 ms is inside it, 21 ms past it.
        Assert.False(start.Advance(0.019f));
        Assert.Equal(SlatePhase.StartFlash, start.Phase);
        Assert.True(start.Advance(0.002f));
        end.Advance(0.019f);
        Assert.Equal(SlatePhase.EndFlash, end.Phase);
        end.Advance(0.002f);
        Assert.Equal(SlatePhase.None, end.Phase);
    }

    [Fact]
    public void TheSettingsStartAllOff()
    {
        var settings = default(SlateSettings);

        Assert.False(settings.Start);
        Assert.False(settings.End);
        Assert.False(settings.Chimes);
    }

    [Fact]
    public void TheLimitsAndDefaultsAreAsSettled()
    {
        Assert.Equal((0, 10, 3), (SlateLimits.MinCountIn, SlateLimits.MaxCountIn, SlateLimits.DefaultCountIn));
        Assert.Equal((20, 1000, 100), (SlateLimits.MinFlash, SlateLimits.MaxFlash, SlateLimits.DefaultFlash));
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(0, 0)]
    [InlineData(3, 3)]
    [InlineData(10, 10)]
    [InlineData(11, 10)]
    public void ACountInIsClamped(int seconds, int clamped)
    {
        Assert.Equal(clamped, SlateLimits.ClampCountIn(seconds));
    }

    [Theory]
    [InlineData(19, 20)]
    [InlineData(20, 20)]
    [InlineData(100, 100)]
    [InlineData(1000, 1000)]
    [InlineData(1001, 1000)]
    public void AFlashLengthIsClamped(int milliseconds, int clamped)
    {
        Assert.Equal(clamped, SlateLimits.ClampFlash(milliseconds));
    }

    // Halves round up; below and above the range give its ends, and a value that isn't finite the default, 3.
    [Theory]
    [InlineData(-4f, 0)]
    [InlineData(3.4f, 3)]
    [InlineData(4.5f, 5)]
    [InlineData(1e20f, 10)]
    [InlineData(float.NaN, 3)]
    [InlineData(float.PositiveInfinity, 3)]
    public void ASliderGivesAWholeCountIn(float seconds, int whole)
    {
        Assert.Equal(whole, SlateLimits.CountInFrom(seconds));
    }

    // Halves round up; below and above the range give its ends, and a value that isn't finite the default, 100.
    [Theory]
    [InlineData(-4f, 20)]
    [InlineData(250.4f, 250)]
    [InlineData(250.5f, 251)]
    [InlineData(1e20f, 1000)]
    [InlineData(float.NaN, 100)]
    [InlineData(float.PositiveInfinity, 100)]
    public void ASliderGivesAWholeFlashLength(float milliseconds, int whole)
    {
        Assert.Equal(whole, SlateLimits.FlashFrom(milliseconds));
    }
}
