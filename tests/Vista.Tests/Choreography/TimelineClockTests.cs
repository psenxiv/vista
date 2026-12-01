using Vista.Core.Choreography;
using Xunit;

namespace Vista.Tests.Choreography;

// Timelines are 30 s, and the playlist followed is 12 s, unless said.
public class TimelineClockTests
{
    private const double Tolerance = 1e-3;

    private static readonly TimelineEnd Ends = new(30.0, false);
    private static readonly TimelineEnd Endless = new(30.0, true);

    /// <summary>Cued on the first frame, or left there.</summary>
    private static readonly LiveTake Start = new(true, false, true, false, false, 0.0);

    /// <summary>Played from the first frame, not moved from it yet.</summary>
    private static readonly LiveTake Started = Start with { Paused = false };

    /// <summary>Held on the first frame by the slate.</summary>
    private static readonly LiveTake Holding = Start with { Holding = true };

    private static readonly LiveTake Moving = new(false, false, false, false, false, 4.0);
    private static readonly LiveTake Paused = Moving with { Paused = true };
    private static readonly LiveTake Scrubbing = Paused with { Scrubbing = true, Head = 7.0 };
    private static readonly LiveTake Finished = Moving with { Finished = true, Head = 12.0 };

    /// <summary>Finished by a seek, which pauses.</summary>
    private static readonly LiveTake FinishedPaused = Finished with { Paused = true };

    /// <summary>One frame of 0.5 s in which the take doesn't change.</summary>
    private static void Frame(TimelineClock clock, LiveTake take, TimelineEnd? end = null) =>
        clock.Follow(take, take, 0.5, end ?? Ends);

    /// <summary>Following a take 5 s in and moving.</summary>
    private static TimelineClock FiveIn()
    {
        var clock = new TimelineClock();
        clock.Follow(Started, Moving, 5.0, Ends);
        At(5.0, clock);
        return clock;
    }

    /// <summary>At 14 s past a finished 12 s playlist, which a seek there has paused.</summary>
    private static TimelineClock SeekedPastThePlaylist()
    {
        var clock = FiveIn();
        clock.Seek(14.0);
        Frame(clock, FinishedPaused);
        At(14.0, clock, playing: false);
        return clock;
    }

    private static void At(double time, TimelineClock clock, bool playing = true)
    {
        Assert.Equal(time, clock.Time, Tolerance);
        Assert.Equal(playing, clock.Playing);
    }

    [Fact]
    public void ANewClockIsStoppedAtZero()
    {
        var clock = new TimelineClock();

        At(0.0, clock, playing: false);
        clock.Advance(0.5, Ends);
        At(0.0, clock, playing: false);
    }

    [Fact]
    public void PlayingMovesOnByTheTimesGiven()
    {
        var clock = new TimelineClock();
        clock.Play(Ends);

        clock.Advance(0.5, Ends);
        clock.Advance(1.25, Ends);

        // 0.5 + 1.25.
        At(1.75, clock);
        Assert.Equal(1.75, clock.Playhead(Ends), Tolerance);
    }

    [Fact]
    public void PausingHoldsTheTimeAndPlayCarriesOnFromIt()
    {
        var clock = new TimelineClock();
        clock.Play(Ends);
        clock.Advance(2.0, Ends);

        clock.Pause();
        clock.Advance(1.0, Ends);
        At(2.0, clock, playing: false);

        clock.Play(Ends);
        clock.Advance(1.0, Ends);
        At(3.0, clock);
    }

    [Fact]
    public void PlayingStopsAtTheEndAndPlayFromThereStartsAtZero()
    {
        var clock = new TimelineClock();
        clock.Play(Ends);

        clock.Advance(31.0, Ends);
        At(30.0, clock, playing: false);

        clock.Play(Ends);
        At(0.0, clock);
    }

    [Theory]
    // Less than 0.001 s before the end is the end, so Play goes back to 0.
    [InlineData(29.9996, 0.0)]
    [InlineData(29.998, 29.998)]
    public void PlayStartsAtZeroWithinAThousandthOfTheEnd(double from, double expected)
    {
        var clock = new TimelineClock();
        clock.Seek(from);

        clock.Play(Ends);

        Assert.Equal(expected, clock.Time, 1e-6);
    }

    [Fact]
    public void AnEndlessTimelineCarriesOnPastItsEndWithThePlayheadHeldThere()
    {
        var clock = new TimelineClock();
        clock.Play(Endless);
        clock.Advance(75.0, Endless);

        At(75.0, clock);
        Assert.Equal(30.0, clock.Playhead(Endless), Tolerance);

        clock.Pause();
        At(75.0, clock, playing: false);
        clock.Play(Endless);
        clock.Advance(1.0, Endless);
        At(76.0, clock);
    }

    [Fact]
    public void SeekingWhilePlayingCarriesOnFromThere()
    {
        var clock = new TimelineClock();
        clock.Play(Ends);
        clock.Advance(1.0, Ends);

        clock.Seek(20.0);
        At(20.0, clock);
        clock.Advance(1.0, Ends);
        At(21.0, clock);
    }

    [Theory]
    // Paused at 25 of 30 as the end comes to 10, or of an endless one that ends at 10.
    [InlineData(false)]
    [InlineData(true)]
    public void AnEndThatComesBeforeTheTimeBringsItBackForGood(bool endless)
    {
        var clock = new TimelineClock();
        clock.Seek(25.0);
        clock.Advance(1.0, endless ? Endless : Ends);
        At(25.0, clock, playing: false);

        clock.Advance(1.0, new TimelineEnd(10.0, Endless: false));
        clock.Advance(1.0, Ends);

        At(10.0, clock, playing: false);
    }

    [Fact]
    public void SeekingWhilePausedStaysPaused()
    {
        var clock = new TimelineClock();

        clock.Seek(20.0);
        clock.Advance(1.0, Ends);

        At(20.0, clock, playing: false);
    }

    [Theory]
    [InlineData(-3.0, 0.0)]
    // A time that isn't finite changes nothing.
    [InlineData(double.NaN, 6.0)]
    [InlineData(double.PositiveInfinity, 6.0)]
    public void SeekingKeepsTheTimeReal(double to, double expected)
    {
        var clock = new TimelineClock();
        clock.Seek(6.0);

        clock.Seek(to);

        At(expected, clock, playing: false);
    }

    [Fact]
    public void RestartGoesToZeroAndPlays()
    {
        var clock = new TimelineClock();
        clock.Seek(20.0);

        clock.Restart();

        At(0.0, clock);
    }

    [Theory]
    [InlineData(-1.0)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void AFrameTimeThatIsNotOneMovesNothing(double dt)
    {
        var edit = new TimelineClock();
        edit.Play(Ends);
        edit.Advance(2.0, Ends);
        edit.Advance(dt, Ends);
        At(2.0, edit);

        var live = FiveIn();
        live.Follow(Moving, Moving, dt, Ends);
        At(5.0, live);
    }

    public static TheoryData<string, LiveTake, LiveTake, double> Frames =>
        new()
        {
            // Each from 5 s in, with a frame of 0.5 s.
            { "cue", Start, Start, 0.0 },
            { "play, shown for a frame", Started, Started, 0.0 },
            { "play with no slate", Started, Moving, 0.5 },
            { "count-in begins", Start, Holding, 0.0 },
            { "count-in", Holding, Holding, 0.0 },
            { "start flash ends", Holding, Started, 0.0 },
            { "held off its first frame", Paused with { Holding = true }, Paused with { Holding = true }, 0.0 },
            { "playing", Moving, Moving, 5.5 },
            { "paused", Paused, Paused, 5.0 },
            { "scrubbing", Scrubbing, Scrubbing, 7.0 },
            { "scrubbing on the first frame", Start with { Scrubbing = true }, Start with { Scrubbing = true }, 0.0 },
            { "scrub over, paused", Paused with { Head = 7.0 }, Paused with { Head = 7.0 }, 5.0 },
            { "restarted after finishing, with no slate", Started, Moving with { Head = 0.5 }, 0.5 },
            { "restarted after finishing, with the slate", Holding, Holding, 0.0 },
            { "finishing", Moving, Finished, 5.5 },
            { "finished", Finished, Finished, 5.5 },
            { "finished by a seek", FinishedPaused, FinishedPaused, 5.0 },
            { "a playlist of no length plays its one frame", Started, Finished with { Head = 0.0 }, 0.5 },
        };

    [Theory]
    [MemberData(nameof(Frames))]
    public void OneFrameOfFollowingLive(string frame, LiveTake before, LiveTake after, double expected)
    {
        var clock = FiveIn();

        clock.Follow(before, after, 0.5, Ends);

        Assert.True(Math.Abs(expected - clock.Time) <= Tolerance, $"{frame}: {clock.Time}");
        var moves = expected is 0.5 or 5.5;
        Assert.True(moves == clock.Playing, $"{frame}: playing {clock.Playing}");
    }

    public static TheoryData<string, LiveTake, double, bool> Moments =>
        new()
        {
            // Each from 5 s in: 0 on the first frame, the head while scrubbing, otherwise as it was.
            { "cue", Start, 0.0, false },
            { "restarted", Started, 0.0, false },
            { "count-in", Holding, 0.0, false },
            { "scrubbing", Scrubbing, 7.0, false },
            { "playing", Moving, 5.0, true },
            { "paused", Paused, 5.0, false },
            { "finished", Finished, 5.0, true },
            { "finished by a seek", FinishedPaused, 5.0, false },
        };

    [Theory]
    [MemberData(nameof(Moments))]
    public void ATakeFollowedForNoTime(string moment, LiveTake take, double expected, bool playing)
    {
        var clock = FiveIn();

        clock.Follow(take, take, 0.0, Ends);

        Assert.True(Math.Abs(expected - clock.Time) <= Tolerance, $"{moment}: {clock.Time}");
        Assert.True(playing == clock.Playing, $"{moment}: playing {clock.Playing}");
    }

    [Fact]
    public void ScrubbingAFinishedPlaylistDropsAnEarlierPlay()
    {
        var clock = SeekedPastThePlaylist();
        clock.Play(Ends);
        Frame(clock, FinishedPaused);

        Frame(clock, FinishedPaused with { Scrubbing = true });
        At(12.0, clock, playing: false);
        Frame(clock, FinishedPaused);

        At(12.0, clock, playing: false);
    }

    [Fact]
    public void ACountInThenAPauseThenPlayingOn()
    {
        var clock = new TimelineClock();

        for (var frame = 0; frame < 100; frame++)
            Frame(clock, Start);
        At(0.0, clock, playing: false);
        Frame(clock, Holding);
        clock.Follow(Holding, Started, 0.5, Ends);
        At(0.0, clock, playing: false);
        clock.Follow(Started, Moving, 0.5, Ends);
        Frame(clock, Moving);
        // Two moving frames.
        At(1.0, clock);
        Frame(clock, Paused);
        At(1.0, clock, playing: false);
        Frame(clock, Moving);
        At(1.5, clock);
    }

    [Fact]
    public void OnceFinishedItGoesOnToTheEndAndStops()
    {
        var clock = FiveIn();

        clock.Follow(Finished, Finished, 24.5, Ends);
        At(29.5, clock);
        Frame(clock, Finished);
        At(30.0, clock, playing: false);
        Frame(clock, Finished);
        At(30.0, clock, playing: false);
        Assert.Equal(30.0, clock.Playhead(Ends), Tolerance);
    }

    [Fact]
    public void AFrameTimeThatIsNotOneAtTheEndStaysStopped()
    {
        var clock = FiveIn();
        clock.Follow(Finished, Finished, 40.0, Ends);

        clock.Follow(Finished, Finished, double.NaN, Ends);

        At(30.0, clock, playing: false);
    }

    [Fact]
    public void OnceFinishedItGoesOnPastTheEndWhenEndless()
    {
        var clock = FiveIn();

        clock.Follow(Finished, Finished, 40.0, Endless);

        At(45.0, clock);
        Assert.Equal(30.0, clock.Playhead(Endless), Tolerance);
    }

    [Fact]
    public void OnceFinishedPauseHoldsItAndPlayCarriesOn()
    {
        var clock = FiveIn();
        Frame(clock, Finished);
        At(5.5, clock);

        clock.Pause();
        Frame(clock, Finished);
        Frame(clock, Finished);
        At(5.5, clock, playing: false);

        clock.Play(Ends);
        Frame(clock, Finished);
        Frame(clock, Finished);
        // Two frames on from 5.5.
        At(6.5, clock);
    }

    [Fact]
    public void FinishedByASeekPlayCarriesOnThoughLiveIsPaused()
    {
        var clock = SeekedPastThePlaylist();

        clock.Play(Ends);
        Frame(clock, FinishedPaused);
        Frame(clock, FinishedPaused);

        At(15.0, clock);
    }

    [Fact]
    public void PlayStraightAfterASeekPastThePlaylistCarriesOn()
    {
        var clock = FiveIn();

        clock.Seek(14.0);
        clock.Play(Ends);
        Frame(clock, FinishedPaused);

        At(14.5, clock);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ARestartAfterPlayOrPauseIsBackToZeroAndFollows(bool pause)
    {
        var clock = SeekedPastThePlaylist();
        clock.Play(Ends);
        Frame(clock, FinishedPaused);
        if (pause)
            clock.Pause();

        clock.Restart();
        At(0.0, clock, playing: false);
        Frame(clock, Holding);
        At(0.0, clock, playing: false);
        clock.Follow(Started, Moving, 0.5, Ends);
        At(0.5, clock);
        Frame(clock, Paused);
        At(0.5, clock, playing: false);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LivesRestartAloneAlsoDropsPlayAndPause(bool pause)
    {
        var clock = SeekedPastThePlaylist();
        clock.Play(Ends);
        Frame(clock, FinishedPaused);
        if (pause)
            clock.Pause();

        // Live is restarted, then finished again before another frame moves it.
        clock.Follow(Start, Start, 0.0, Ends);
        Frame(clock, pause ? Finished : FinishedPaused);

        // Paused before, it goes on with Live unpaused; played before, it holds with Live paused.
        At(pause ? 0.5 : 0.0, clock, playing: pause);
    }

    [Fact]
    public void SeekingAfterPlayHoldsThere()
    {
        var clock = SeekedPastThePlaylist();
        clock.Play(Ends);
        Frame(clock, FinishedPaused);
        At(14.5, clock);

        clock.Seek(16.0);
        At(16.0, clock, playing: false);
        Frame(clock, FinishedPaused);

        At(16.0, clock, playing: false);
    }

    [Fact]
    public void SeekingInTheSameFrameAsPlayHoldsThere()
    {
        var clock = SeekedPastThePlaylist();

        clock.Play(Ends);
        clock.Seek(16.0);
        Frame(clock, FinishedPaused);

        At(16.0, clock, playing: false);
    }

    [Fact]
    public void ScrubbingBackBeforeTheEndDropsPlay()
    {
        var clock = SeekedPastThePlaylist();
        clock.Play(Ends);
        Frame(clock, FinishedPaused);

        Frame(clock, Scrubbing with { Head = 2.0 });
        At(2.0, clock, playing: false);
        Frame(clock, FinishedPaused);

        At(2.0, clock, playing: false);
    }

    [Fact]
    public void PlayAndPauseDoNothingBeforeThePlaylistFinishes()
    {
        var paused = FiveIn();
        paused.Play(Ends);
        Frame(paused, Paused);
        At(5.0, paused, playing: false);

        var moving = FiveIn();
        moving.Pause();
        Frame(moving, Moving);
        At(5.5, moving);

        // Pressed before the frame that finishes it, with Live still playing.
        var finishing = FiveIn();
        finishing.Pause();
        finishing.Follow(Moving, Finished, 0.5, Ends);
        Frame(finishing, Finished);
        At(6.0, finishing);
    }

    [Fact]
    public void PlayAtTheEndWhileFollowingDoesNothing()
    {
        var clock = FiveIn();
        clock.Seek(30.0);
        Frame(clock, FinishedPaused);

        clock.Play(Ends);
        Frame(clock, FinishedPaused);
        At(30.0, clock, playing: false);

        // Endless, there's no end to be at.
        clock.Play(Endless);
        Frame(clock, FinishedPaused, Endless);
        At(30.5, clock);
    }

    [Fact]
    public void PauseInEditThenLivePlayedFollows()
    {
        var clock = new TimelineClock();
        clock.Play(Ends);
        clock.Advance(2.0, Ends);
        clock.Pause();

        // The first frame followed is already finished, so nothing but Edit's Pause could hold it.
        Frame(clock, Finished);

        At(2.5, clock);
    }

    [Fact]
    public void LeavingLivePausedStaysPausedAndEditPlaysByItself()
    {
        var clock = FiveIn();

        clock.Pause();
        clock.Advance(1.0, Ends);
        At(5.0, clock, playing: false);

        clock.Play(Ends);
        clock.Advance(1.0, Ends);
        At(6.0, clock);

        // A seek in Edit carries on, unlike one while following.
        clock.Seek(8.0);
        At(8.0, clock);
    }

    [Fact]
    public void APauseLeavingLiveIsForgottenInEdit()
    {
        var clock = FiveIn();
        Frame(clock, Finished);
        clock.Pause();

        clock.Advance(1.0, Ends);
        Frame(clock, Finished);

        At(6.0, clock);
    }
}
