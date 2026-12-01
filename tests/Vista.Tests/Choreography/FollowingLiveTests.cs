using Vista.Core.Choreography;
using Vista.Core.Session;
using Xunit;
using static Vista.Tests.Session.SessionFixtures;

namespace Vista.Tests.Choreography;

// The clock following a real session's takes. The playlist is one 2 s track, unless said; the timeline is 30 s.
public class FollowingLiveTests
{
    private const double Tolerance = 1e-3;

    private static readonly TimelineEnd Ends = new(30.0, false);
    private static readonly SlateSettings NoSlate = new(false, 1, false, 100, false);

    // A count-in of 1 s and a flash of 0.1 s.
    private static readonly SlateSettings StartOn = new(true, 1, false, 100, false);

    /// <summary>One game frame: the clock shows this frame's presses, then follows Live through it.</summary>
    private static void Frame(SessionState state, TimelineClock clock, float dt)
    {
        var before = state.CurrentTake!.Value;
        clock.Follow(before, before, 0.0, Ends);
        state.LiveFrame(dt);
        clock.Follow(before, state.CurrentTake!.Value, dt, Ends);
    }

    /// <summary>A frame, then the time expected after it.</summary>
    private static void FrameTo(double expected, SessionState state, TimelineClock clock, float dt)
    {
        Frame(state, clock, dt);
        Assert.Equal(expected, clock.Time, Tolerance);
    }

    private static void Seek(double time, SessionState state, TimelineClock clock)
    {
        state.SeekLive(time);
        clock.Seek(time);
    }

    [Fact]
    public void AStillShotPlaysAgainOnceSeekedBackToItsStart()
    {
        var state = EditingOnePoint(() => NoSlate);
        state.Cue();
        var clock = new TimelineClock();
        Seek(5.0, state, clock);
        FrameTo(5.0, state, clock, 0.5f);
        Seek(0.0, state, clock);
        FrameTo(0.0, state, clock, 0.5f);

        // Its one frame was shown while it was paused, so the first frame played moves on.
        state.Play();
        FrameTo(0.5, state, clock, 0.5f);
    }

    [Fact]
    public void ATakeFromCueThroughPauseScrubFinishAndReplay()
    {
        var state = CuedWithSlate(() => NoSlate);
        var clock = new TimelineClock();

        FrameTo(0.0, state, clock, 0.5f);
        state.Play();
        FrameTo(0.5, state, clock, 0.5f);
        state.Stop();
        FrameTo(0.5, state, clock, 0.5f);
        state.Play();
        FrameTo(0.75, state, clock, 0.25f);

        state.LivePlaylist!.BeginScrub();
        state.LivePlaylist.ScrubTo(1.5);
        FrameTo(1.5, state, clock, 0.25f);
        state.LivePlaylist.EndScrub();

        // The playlist has 0.5 s left and the timeline takes the whole frame.
        FrameTo(2.5, state, clock, 1f);
        Assert.True(state.CurrentTake!.Value.Finished);
        FrameTo(3.5, state, clock, 1f);

        // Playing again starts from 0 and moves in the same frame.
        state.Play();
        FrameTo(0.25, state, clock, 0.25f);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheSlateHoldsItAtTheStartOfATakeAndOfAReplay(bool replay)
    {
        var state = CuedWithSlate(() => StartOn);
        var clock = new TimelineClock();
        if (replay)
        {
            Seek(5.0, state, clock);
            FrameTo(5.0, state, clock, 0.5f);
            state.Restart();
        }
        else
        {
            state.Play();
        }

        FrameTo(0.0, state, clock, 0.5f);
        // The count-in, then the flash, whose last frame also holds.
        FrameTo(0.0, state, clock, 1f);
        FrameTo(0.0, state, clock, 0.1f);
        Assert.False(state.CurrentTake!.Value.Holding);
        FrameTo(0.5, state, clock, 0.5f);
    }

    [Fact]
    public void APlaylistOfNoLengthSeekedPastPlaysOnByTheClock()
    {
        var state = EditingOnePoint(() => StartOn);
        state.Cue();
        var clock = new TimelineClock();
        Frame(state, clock, 0.5f);

        Seek(5.0, state, clock);
        FrameTo(5.0, state, clock, 0.5f);
        FrameTo(5.0, state, clock, 0.5f);

        // It's finished, so the panel's Play is the clock's own.
        clock.Play(Ends);
        FrameTo(5.5, state, clock, 0.5f);
        Assert.Equal(SlatePhase.None, state.Slate.Phase);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ALoopingPlaylistOfNoLengthSeekedPastPlaysOnWithNoSlate(bool shown)
    {
        var state = EditingOnePoint(() => StartOn);
        Assert.Null(state.SetPlaylistLoops(true));
        state.Cue();
        var clock = new TimelineClock();
        if (shown)
            Frame(state, clock, 0.5f);

        Seek(5.0, state, clock);
        Assert.Equal(PlayOutcome.Resumed, state.Play());

        Assert.Equal(SlatePhase.None, state.Slate.Phase);
        FrameTo(5.5, state, clock, 0.5f);
        FrameTo(6.0, state, clock, 0.5f);
    }
}
