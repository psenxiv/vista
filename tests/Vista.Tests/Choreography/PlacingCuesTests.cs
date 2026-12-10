using Vista.Core.Choreography;
using Xunit;

namespace Vista.Tests.Choreography;

public class PlacingCuesTests
{
    [Fact]
    public void PlayingBeginningRestartsAndAsks()
    {
        var cues = new PlacingCues();
        // Paused, then playing: playing began, which restarts and asks.
        Paused(cues, 1.0);
        Assert.Equal((true, true, false), Playing(cues, 1.0));
    }

    [Fact]
    public void PlayingOnCuesNothing()
    {
        var cues = new PlacingCues();
        Playing(cues, 1.0);
        // Still playing and time went on: nothing began.
        Assert.Equal((false, false, false), Playing(cues, 1.1));
    }

    [Fact]
    public void TimeGoingBackWhilePlayingRestartsAndAsks()
    {
        var cues = new PlacingCues();
        Playing(cues, 9.9);
        // The timeline went round to its start.
        Assert.Equal((true, true, false), Playing(cues, 0.0));
    }

    [Fact]
    public void TimeGoingBackWhilePausedCuesNothing()
    {
        var cues = new PlacingCues();
        Paused(cues, 5.0);
        Assert.Equal((false, false, false), Paused(cues, 2.0));
    }

    [Fact]
    public void AScrubAsksAsItBeginsAndAsItMovesButDoesntRestart()
    {
        var cues = new PlacingCues();
        Paused(cues, 1.0);
        // The first frame of a scrub asks, even at the same time.
        Assert.Equal((false, true, true), Scrub(cues, 1.0));
        // Held where it is: nothing.
        Assert.Equal((false, false, true), Scrub(cues, 1.0));
        // Moved: asks again.
        Assert.Equal((false, true, true), Scrub(cues, 2.0));
    }

    [Fact]
    public void LiveScrubbingIsAScrub()
    {
        var cues = new PlacingCues();
        Paused(cues, 1.0);
        Assert.Equal(
            (false, true, true),
            cues.Next(settled: true, scrubbed: false, liveScrubbing: true, playing: false, time: 1.0, moved: false)
        );
    }

    [Fact]
    public void AScrubEndingCuesNothing()
    {
        var cues = new PlacingCues();
        Scrub(cues, 2.0);
        // Let go, paused at the same time: playing didn't begin and the playhead didn't jump, so nothing restarts or asks.
        Assert.Equal((false, false, false), Paused(cues, 2.0));
    }

    [Fact]
    public void AScrubEndingIntoPlayingCuesNothing()
    {
        var cues = new PlacingCues();
        // A scrub of a playing clock: playing isn't seen to go on while it's scrubbed.
        Assert.Equal(
            (false, true, true),
            cues.Next(settled: true, scrubbed: true, liveScrubbing: false, playing: true, time: 2.0, moved: false)
        );
        // Let go while playing: playing had been true the frame before, so it didn't begin, and nothing restarts or asks.
        Assert.Equal((false, false, false), Playing(cues, 2.0));
    }

    [Fact]
    public void AJumpRestartsAndAsks()
    {
        var cues = new PlacingCues();
        Paused(cues, 1.0);
        Assert.Equal(
            (true, true, false),
            cues.Next(settled: true, scrubbed: false, liveScrubbing: false, playing: false, time: 0.0, moved: true)
        );
    }

    [Fact]
    public void AJumpWhileScrubbingAsksButDoesntRestart()
    {
        var cues = new PlacingCues();
        Scrub(cues, 1.0);
        Assert.Equal(
            (false, true, true),
            cues.Next(settled: true, scrubbed: true, liveScrubbing: false, playing: false, time: 1.0, moved: true)
        );
    }

    [Fact]
    public void AnUnsettledFrameDoesntBeginPlaying()
    {
        var cues = new PlacingCues();
        Paused(cues, 1.0);
        // The mode just changed: playing isn't playing yet.
        Assert.Equal(
            (false, false, false),
            cues.Next(settled: false, scrubbed: false, liveScrubbing: false, playing: true, time: 1.0, moved: false)
        );
        // The unsettled frame was playing already, so the next one didn't begin.
        Assert.Equal((false, false, false), Playing(cues, 1.1));
    }

    [Fact]
    public void TheFirstFrameIsAfterNothingPlaying() =>
        // Nothing came before: as if paused at 0.
        Assert.Equal((true, true, false), Playing(new PlacingCues(), 0.5));

    private static (bool Restart, bool Asks, bool Scrubbing) Playing(PlacingCues cues, double time) =>
        cues.Next(settled: true, scrubbed: false, liveScrubbing: false, playing: true, time, moved: false);

    private static (bool Restart, bool Asks, bool Scrubbing) Paused(PlacingCues cues, double time) =>
        cues.Next(settled: true, scrubbed: false, liveScrubbing: false, playing: false, time, moved: false);

    private static (bool Restart, bool Asks, bool Scrubbing) Scrub(PlacingCues cues, double time) =>
        cues.Next(settled: true, scrubbed: true, liveScrubbing: false, playing: false, time, moved: false);
}
