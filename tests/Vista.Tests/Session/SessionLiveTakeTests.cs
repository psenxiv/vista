using Vista.Core.Choreography;
using Vista.Core.Scenes;
using Vista.Core.Session;
using Vista.Core.Tracks;
using Vista.Core.Tracks.Playback;
using Xunit;
using static Vista.Tests.Fixtures;
using static Vista.Tests.Session.SessionFixtures;

namespace Vista.Tests.Session;

// The playlist is one 2 s track, unless said. A slate counts in 1 s and flashes for 0.1 s.
public class SessionLiveTakeTests
{
    private const double Tolerance = 1e-3;

    private static readonly SlateSettings NoSlate = new(false, 1, false, 100, false);
    private static readonly SlateSettings BothOn = new(true, 1, true, 100, false);

    private static LiveTake Take(SessionState state) => state.CurrentTake!.Value;

    /// <summary>Asserts everything a take says, its head within <see cref="Tolerance"/>.</summary>
    private static void AssertTake(LiveTake expected, SessionState state)
    {
        Assert.Equal(expected.Head, Take(state).Head, Tolerance);
        Assert.Equal(expected, Take(state) with { Head = expected.Head });
    }

    [Fact]
    public void ThereIsNoTakeOutsideLive()
    {
        var state = EditingWithSlate(() => NoSlate);

        Assert.Null(state.CurrentTake);
        state.Release(CameraMode.View);
        Assert.Null(state.CurrentTake);
        state.Release();
        Assert.Null(state.CurrentTake);
    }

    [Fact]
    public void ThereIsNoTakeWithTheSwitchboardOn()
    {
        var state = EditingWithSlate(() => NoSlate);

        CutLive(state);

        Assert.Equal(CameraMode.Live, state.Mode);
        Assert.Null(state.CurrentTake);
    }

    [Fact]
    public void ATakeFromCueToItsEnd()
    {
        var state = CuedWithSlate(() => BothOn);
        AssertTake(new LiveTake(true, false, true, false, false, 0.0), state);

        // Held by the slate, for its 1 s count-in and 0.1 s flash.
        state.Play();
        AssertTake(new LiveTake(true, true, true, false, false, 0.0), state);
        state.LiveFrame(0f);
        state.LiveFrame(1f);
        AssertTake(new LiveTake(true, true, true, false, false, 0.0), state);
        state.LiveFrame(0.1f);
        AssertTake(new LiveTake(true, false, false, false, false, 0.0), state);

        state.LiveFrame(0.5f);
        AssertTake(new LiveTake(false, false, false, false, false, 0.5), state);
        state.Stop();
        AssertTake(new LiveTake(false, false, true, false, false, 0.5), state);

        state.LivePlaylist!.BeginScrub();
        state.LivePlaylist.ScrubTo(1.5);
        AssertTake(new LiveTake(false, false, true, false, true, 1.5), state);
        state.LivePlaylist.EndScrub();

        // The end flash showing isn't the slate holding the playlist.
        state.Play();
        state.LiveFrame(1f);
        Assert.Equal(SlatePhase.EndFlash, state.Slate.Phase);
        AssertTake(new LiveTake(false, false, false, true, false, 2.0), state);
    }

    [Fact]
    public void SeekLiveWhilePlayingPausesThere()
    {
        var state = CuedWithSlate(() => NoSlate);
        state.Play();
        state.LiveFrame(0.5f);

        state.SeekLive(1.5);

        AssertTake(new LiveTake(false, false, true, false, false, 1.5), state);
        // x = 5t: 7.5 at 1.5 s, and it stays there.
        Assert.Equal(7.5f, state.LiveFrame(0.5f)!.Value.Position.X, 1e-3f);
        Assert.Equal(1.5, Head(state), Tolerance);
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(1f)]
    public void SeekLiveEndsTheStartSlate(float into)
    {
        var state = CuedWithSlate(() => BothOn);
        state.Play();
        state.LiveFrame(0f);
        state.LiveFrame(into);
        Assert.True(Take(state).Holding);

        state.SeekLive(1.0);

        Assert.Equal(SlatePhase.None, state.Slate.Phase);
        AssertTake(new LiveTake(false, false, true, false, false, 1.0), state);
    }

    [Fact]
    public void SeekLiveEndsTheEndFlash()
    {
        var state = CuedWithSlate(() => BothOn with { Start = false });
        state.Play();
        state.LiveFrame(2f);
        Assert.Equal(SlatePhase.EndFlash, state.Slate.Phase);

        state.SeekLive(1.0);

        Assert.Equal(SlatePhase.None, state.Slate.Phase);
        AssertTake(new LiveTake(false, false, true, false, false, 1.0), state);
    }

    [Fact]
    public void SeekLivePastAPlaylistThatEndsLeavesItFinishedOnItsLastFrame()
    {
        var state = CuedWithSlate(() => BothOn);

        state.SeekLive(5.0);

        AssertTake(new LiveTake(false, false, true, true, false, 2.0), state);
        // Finished already, so the next frame doesn't begin the end flash.
        Assert.Equal(10f, state.LiveFrame(0.5f)!.Value.Position.X, 1e-3f);
        Assert.Equal(SlatePhase.None, state.Slate.Phase);
    }

    [Fact]
    public void SeekLiveGoesRoundAPlaylistThatLoops()
    {
        var state = EditingWithSlate(() => NoSlate);
        Assert.Null(state.SetPlaylistLoops(true));
        state.Cue();

        // Two rounds of 2 s and 1 s more.
        state.SeekLive(5.0);

        AssertTake(new LiveTake(false, false, true, false, false, 1.0), state);
    }

    [Fact]
    public void SeekLiveToZeroIsTheStart()
    {
        var state = CuedWithSlate(() => NoSlate);
        state.Play();
        state.LiveFrame(0.5f);

        state.SeekLive(0.0);

        AssertTake(new LiveTake(true, false, true, false, false, 0.0), state);
    }

    [Fact]
    public void SeekLiveDuringAScrubEndsItAndStaysPaused()
    {
        var state = CuedWithSlate(() => NoSlate);
        state.Play();
        state.LiveFrame(0.5f);
        state.LivePlaylist!.BeginScrub();

        state.SeekLive(1.0);
        state.LivePlaylist.EndScrub();

        AssertTake(new LiveTake(false, false, true, false, false, 1.0), state);
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void SeekLiveToATimeThatIsNotOneChangesNothing(double time)
    {
        var state = CuedWithSlate(() => NoSlate);
        state.Play();
        state.LiveFrame(0.5f);

        state.SeekLive(time);

        AssertTake(new LiveTake(false, false, false, false, false, 0.5), state);
    }

    [Fact]
    public void SeekLiveOutsideLiveDoesNothing()
    {
        var state = EditingWithSlate(() => NoSlate);

        state.SeekLive(1.0);

        Assert.Equal(CameraMode.Editing, state.Mode);
        state.Cue();
        AssertTake(new LiveTake(true, false, true, false, false, 0.0), state);
    }

    [Fact]
    public void SeekLiveWithTheSwitchboardOnLeavesItPlaying()
    {
        var state = EditingWithSlate(() => NoSlate);
        CutLive(state);
        state.LiveFrame(0.5f);

        state.SeekLive(1.5);

        Assert.True(state.BoardPlaying);
        Assert.Equal(0.5, state.Board!.Head, Tolerance);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void APlaylistOfNoLengthIsOffItsStartOnceSeekedPastIt(bool loops)
    {
        var state = EditingOnePoint(() => BothOn);
        Assert.Null(state.SetPlaylistLoops(loops));
        state.Cue();

        state.SeekLive(5.0);
        AssertTake(new LiveTake(false, false, true, !loops, false, 0.0), state);

        state.SeekLive(0.0);
        AssertTake(new LiveTake(true, false, true, false, false, 0.0), state);
    }

    [Fact]
    public void SeekLiveToZeroIsTheFirstEntryEvenWhenItHasNoLength()
    {
        // A one-point track with no hold, twice: both entries are at 0.
        var state = EditingOnePoint(() => NoSlate);
        Assert.Null(state.AddToPlaylist([state.EditedTrackId]));
        state.Cue();
        state.SeekLive(5.0);

        state.SeekLive(0.0);

        AssertTake(new LiveTake(true, false, true, false, false, 0.0), state);
        Assert.Equal(0, state.LivePlaylist!.EntryIndex);
    }

    [Fact]
    public void SeekLiveInEditAfterLeavingLiveDoesNothing()
    {
        var state = CuedWithSlate(() => NoSlate);
        state.Edit();

        state.SeekLive(1.0);

        state.Cue();
        AssertTake(new LiveTake(true, false, true, false, false, 0.0), state);
    }

    [Fact]
    public void SeekLiveGoesRoundALastTrackThatLoops()
    {
        // The 2 s track looping: 7 s in is 1 s into its fourth round.
        var state = EditingWithSlate(() => NoSlate);
        Assert.Null(state.ChangeTrack(t => TrackEditing.SetLoop(t, true)));
        state.Cue();

        state.SeekLive(7.0);

        AssertTake(new LiveTake(false, false, true, false, false, 1.0), state);
    }

    [Fact]
    public void ThePlaylistRowIsLaidOutAsLiveLaysItOut()
    {
        // The 2 s track going there and back, 4 s a round: three rounds, a track with no points, then for ever.
        var state = EditingWithSlate(() => NoSlate);
        var track = state.EditedTrackId;
        Assert.Null(state.ChangeTrack(t => TrackEditing.SetDirection(t, PlaybackDirection.PingPong)));
        Assert.Null(state.SetEntryLoops(EntryId(state, 0), 3));
        Assert.Null(state.ChangeTrack(t => TrackEditing.SetLoop(t, true)));
        Assert.Null(state.AddTrack());
        Assert.Null(state.AddToPlaylist([state.EditedTrackId]));
        Assert.Null(state.AddToPlaylist([track]));
        var row = state.SelectedPlaylistRow!.Value.Timeline;

        Assert.Equal([0.0, 12.0], row.Segments.Select(s => Math.Round(s.Start, 3)));
        Assert.Equal([3, 1], row.Segments.Select(s => s.Passes));
        Assert.Equal([false, true], row.Segments.Select(s => s.LoopsForever));
        Assert.Equal(16.0, row.Total, Tolerance);

        state.Cue();
        Assert.Equal(row.Segments, state.LivePlaylist!.Timeline!.Segments);
    }

    [Fact]
    public void AScrubToTheEndOfAPlaylistOfNoLengthIsStillItsStart()
    {
        var state = EditingOnePoint(() => NoSlate);
        state.Cue();

        state.LivePlaylist!.ScrubTo(5.0);

        Assert.True(Take(state).AtStart);
    }

    [Fact]
    public void ThePlaylistRowIsTheSelectedPlaylistInEveryMode()
    {
        var state = EditingWithSlate(() => NoSlate);
        Assert.Null(state.AddToPlaylist([state.EditedTrackId]));
        var row = state.SelectedPlaylistRow!.Value;

        // The 2 s track twice: starts 0 and 2, 4 s in all.
        Assert.Equal([EntryId(state, 0), EntryId(state, 1)], row.Timeline.Segments.Select(s => s.EntryId));
        Assert.Equal(2.0, row.Timeline.Segments[1].Start, Tolerance);
        Assert.Equal(4.0, row.Timeline.Total, Tolerance);
        Assert.False(row.Loops);

        state.Release(CameraMode.View);
        Assert.Same(row.Timeline, state.SelectedPlaylistRow!.Value.Timeline);
        state.Release();
        Assert.Same(row.Timeline, state.SelectedPlaylistRow!.Value.Timeline);
        state.Cue();
        Assert.Equal(CameraMode.Live, state.Mode);
        Assert.Same(row.Timeline, state.SelectedPlaylistRow!.Value.Timeline);
    }

    [Fact]
    public void ThePlaylistRowFollowsTheScene()
    {
        var state = EditingWithSlate(() => NoSlate);
        var before = state.SelectedPlaylistRow!.Value.Timeline;
        Assert.Same(before, state.SelectedPlaylistRow!.Value.Timeline);

        Assert.Null(state.SetTrackDuration(4f));
        Assert.NotSame(before, state.SelectedPlaylistRow!.Value.Timeline);
        Assert.Equal(4.0, state.SelectedPlaylistRow!.Value.Timeline.Total, 1e-2);

        Assert.Null(state.SetPlaylistLoops(true));
        Assert.True(state.SelectedPlaylistRow!.Value.Loops);
    }

    [Fact]
    public void ThePlaylistRowIsTheOneSelected()
    {
        var state = EditingWithSlate(() => NoSlate);
        var first = state.Scene.SelectedPlaylistId;
        Assert.Null(state.NewPlaylist("Second"));

        // The new one is empty.
        Assert.Null(state.SelectedPlaylistRow);
        Assert.Null(state.SelectPlaylist(first));
        Assert.Equal(2.0, state.SelectedPlaylistRow!.Value.Timeline.Total, Tolerance);
    }

    [Fact]
    public void ThereIsNoPlaylistRowWithTheSwitchboardOn()
    {
        var state = EditingWithSlate(() => NoSlate);

        Assert.Null(state.SetUseSwitchboard(true));
        Assert.Null(state.SelectedPlaylistRow);
        Assert.Null(state.SetUseSwitchboard(false));
        Assert.NotNull(state.SelectedPlaylistRow);
    }

    [Fact]
    public void ThereIsNoPlaylistRowWithNothingToPlay()
    {
        var empty = EmptyPlaylistSession();
        Assert.Null(empty.SelectedPlaylistRow);

        // An entry whose track has no points can't play.
        var scene = OnePlaylist(empty.Scene.Tracks, [new PlaylistEntry(Guid.NewGuid(), empty.EditedTrackId)]);
        Assert.Null(empty.LoadScene(scene));
        Assert.Null(empty.SelectedPlaylistRow);
    }
}
