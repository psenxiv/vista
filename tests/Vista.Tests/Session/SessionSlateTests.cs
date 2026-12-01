using Vista.Core.Camera;
using Vista.Core.Session;
using Xunit;
using static Vista.Tests.Fixtures;
using static Vista.Tests.Session.SessionFixtures;

namespace Vista.Tests.Session;

// The playlist is one 2 s track, x = 0 to 10. A slate counts in 1 s and flashes for 0.1 s.
public class SessionSlateTests
{
    private static readonly SlateSettings StartOn = new(true, 1, false, 100, false);
    private static readonly SlateSettings EndOn = new(false, 1, true, 100, false);
    private static readonly SlateSettings BothOn = new(true, 1, true, 100, false);

    /// <summary>Live, with Play pressed on the first frame.</summary>
    private static SessionState Counting(SlateSettings settings)
    {
        var state = CuedWithSlate(() => settings);
        state.Play();
        AssertCountIn(state);
        return state;
    }

    /// <summary>Live with only the end slate on, playing from the first frame.</summary>
    private static SessionState PlayingToTheEndSlate()
    {
        var state = CuedWithSlate(() => EndOn);
        state.Play();
        return state;
    }

    /// <summary>Live with both slates on, finished with the end flash showing.</summary>
    private static SessionState InTheEndFlash()
    {
        var state = Counting(BothOn);
        PlayOutTheStartSlate(state);
        state.LiveFrame(2f);
        Assert.Equal(SlatePhase.EndFlash, state.Slate.Phase);
        return state;
    }

    /// <summary>The count-in just begun: 1 showing, the head at 0, counting as playing.</summary>
    private static void AssertCountIn(SessionState state)
    {
        Assert.Equal(SlatePhase.CountIn, state.Slate.Phase);
        Assert.Equal(1, state.Slate.Count);
        Assert.True(state.IsPlaying);
        Assert.Equal(0.0, Head(state), 1e-9);
    }

    /// <summary>One Live frame, asserted to be the first frame, x = 0, with the head still at 0.</summary>
    private static void HoldsFor(SessionState state, float dt)
    {
        Assert.Equal(0f, state.LiveFrame(dt)!.Value.Position.X, 1e-4f);
        Assert.Equal(0.0, Head(state), 1e-9);
    }

    /// <summary>From a slate just begun, shows it for a frame, then plays out its 1 s count-in and 0.1 s flash, all on the first frame.</summary>
    private static void PlayOutTheStartSlate(SessionState state)
    {
        HoldsFor(state, 0f);
        HoldsFor(state, 1f);
        Assert.Equal(SlatePhase.StartFlash, state.Slate.Phase);
        HoldsFor(state, 0.1f);
        Assert.Equal(SlatePhase.None, state.Slate.Phase);
    }

    /// <summary>The next frame, 0.5 s on, has the head at 0.5 s: 2.5 yalms along at 5 yalms a second.</summary>
    private static void PlaysFromTheStart(SessionState state)
    {
        Assert.Equal(SlatePhase.None, state.Slate.Phase);
        Assert.True(state.IsPlaying);
        Assert.Equal(2.5f, state.LiveFrame(0.5f)!.Value.Position.X, 1e-3f);
        Assert.Equal(0.5, Head(state), 1e-5);
    }

    /// <summary>Paused with no slate and the head at <paramref name="head"/>, and staying there a frame later.</summary>
    private static void RestsAt(SessionState state, double head)
    {
        for (var frame = 0; frame < 2; frame++)
        {
            Assert.Equal(SlatePhase.None, state.Slate.Phase);
            Assert.False(state.IsPlaying);
            Assert.Equal(head, Head(state), 1e-5);
            state.LiveFrame(0.5f);
        }
    }

    [Fact]
    public void PlayOnTheFirstFrameHoldsItForTheStartSlateThenPlays()
    {
        var state = CuedWithSlate(() => StartOn);

        Assert.Equal(PlayOutcome.Resumed, state.Play());
        AssertCountIn(state);

        HoldsFor(state, 0f);
        HoldsFor(state, 0.5f);
        Assert.Equal(SlatePhase.CountIn, state.Slate.Phase);
        Assert.True(state.IsPlaying);
        HoldsFor(state, 0.5f);
        Assert.Equal(SlatePhase.StartFlash, state.Slate.Phase);
        Assert.True(state.IsPlaying);
        HoldsFor(state, 0.1f);
        PlaysFromTheStart(state);
    }

    [Theory]
    [InlineData(CameraMode.Off)]
    [InlineData(CameraMode.View)]
    public void PlayFromTheGameRunsTheStartSlate(CameraMode from)
    {
        var state = EditingWithSlate(() => StartOn);
        state.Release(from);

        Assert.Equal(PlayOutcome.StartedFromGame, state.Play());

        AssertCountIn(state);
        PlayOutTheStartSlate(state);
        PlaysFromTheStart(state);
    }

    [Fact]
    public void ACueAloneRunsNoSlate()
    {
        RestsAt(CuedWithSlate(() => BothOn), 0.0);
    }

    [Fact]
    public void ASecondPlayInTheCountInChangesNothing()
    {
        var state = Counting(StartOn);
        HoldsFor(state, 0f);
        HoldsFor(state, 0.5f);

        Assert.Equal(PlayOutcome.ReHid, state.Play());

        // Half a second of the count-in is left, so this frame flashes; a count begun again would have 0.5 s left.
        HoldsFor(state, 0.5f);
        Assert.Equal(SlatePhase.StartFlash, state.Slate.Phase);
        Assert.Equal(PlayOutcome.ReHid, state.Play());
        Assert.Equal(SlatePhase.StartFlash, state.Slate.Phase);
    }

    [Theory]
    [InlineData(0f, SlatePhase.CountIn)]
    [InlineData(1f, SlatePhase.StartFlash)]
    public void StopInTheStartSlateGoesBackToTheFirstFrameAndPlayCountsFromTheTop(float into, SlatePhase phase)
    {
        var state = Counting(StartOn);
        HoldsFor(state, 0f);
        HoldsFor(state, into);
        Assert.Equal(phase, state.Slate.Phase);

        Assert.True(state.Stop());
        RestsAt(state, 0.0);

        Assert.Equal(PlayOutcome.Resumed, state.Play());
        AssertCountIn(state);
        PlayOutTheStartSlate(state);
        PlaysFromTheStart(state);
    }

    [Fact]
    public void StopStraightAfterPlayCancelsBeforeAFrameIsShown()
    {
        var state = Counting(StartOn);

        Assert.True(state.Stop());

        RestsAt(state, 0.0);
    }

    [Fact]
    public void ResumingRunsNoSlate()
    {
        var state = Counting(StartOn);
        PlayOutTheStartSlate(state);
        PlaysFromTheStart(state);
        state.Stop();

        Assert.Equal(PlayOutcome.Resumed, state.Play());

        Assert.Equal(SlatePhase.None, state.Slate.Phase);
        state.LiveFrame(0.5f);
        Assert.Equal(1.0, Head(state), 1e-5);
    }

    [Fact]
    public void ResumingALoopingPlaylistOfOnePointRunsNoSlate()
    {
        // Its head is always 0, so only having played tells a resume from a first play.
        var state = EditingOnePoint(() => StartOn);
        Assert.Null(state.SetPlaylistLoops(true));
        state.Cue();
        state.Play();
        PlayOutTheStartSlate(state);
        state.LiveFrame(0.5f);
        state.Stop();

        Assert.Equal(PlayOutcome.Resumed, state.Play());

        Assert.Equal(SlatePhase.None, state.Slate.Phase);
        Assert.True(state.IsPlaying);
    }

    [Fact]
    public void RestartBeginsTheCountInFromAnywhere()
    {
        var state = Counting(StartOn);
        PlayOutTheStartSlate(state);
        PlaysFromTheStart(state);

        Assert.Equal(PlayOutcome.Started, state.Restart());
        AssertCountIn(state);
        PlayOutTheStartSlate(state);
        PlaysFromTheStart(state);

        // Paused too.
        state.Stop();
        Assert.Equal(PlayOutcome.Started, state.Restart());
        AssertCountIn(state);
    }

    [Theory]
    [InlineData(0.5f, SlatePhase.CountIn)]
    [InlineData(1f, SlatePhase.StartFlash)]
    public void RestartInTheStartSlateBeginsTheCountInAgain(float into, SlatePhase phase)
    {
        var state = Counting(StartOn);
        HoldsFor(state, 0f);
        HoldsFor(state, into);
        Assert.Equal(phase, state.Slate.Phase);

        Assert.Equal(PlayOutcome.Started, state.Restart());

        AssertCountIn(state);
        PlayOutTheStartSlate(state);
        PlaysFromTheStart(state);
    }

    [Fact]
    public void ScrubbingCancelsTheCountInAndStaysPaused()
    {
        var state = Counting(StartOn);
        HoldsFor(state, 0f);
        var bar = state.LivePlaylist!;

        bar.BeginScrub();
        bar.ScrubTo(1.0);
        state.LiveFrame(0.25f);
        Assert.Equal(SlatePhase.None, state.Slate.Phase);
        bar.EndScrub();

        RestsAt(state, 1.0);
    }

    [Fact]
    public void HoldingTheBarOnTheFirstFrameCancelsTheCountIn()
    {
        var state = Counting(StartOn);
        var bar = state.LivePlaylist!;

        bar.BeginScrub();
        bar.ScrubTo(0.0);
        state.LiveFrame(0.25f);
        Assert.Equal(SlatePhase.None, state.Slate.Phase);
        bar.EndScrub();

        RestsAt(state, 0.0);
    }

    [Fact]
    public void ScrubbingCancelsTheStartFlash()
    {
        var state = Counting(StartOn);
        HoldsFor(state, 0f);
        HoldsFor(state, 1f);
        Assert.Equal(SlatePhase.StartFlash, state.Slate.Phase);
        var bar = state.LivePlaylist!;

        bar.BeginScrub();
        bar.ScrubTo(1.0);
        state.LiveFrame(0.25f);
        bar.EndScrub();

        RestsAt(state, 1.0);
    }

    [Fact]
    public void ASeekWithoutADragCancelsTheCountInOnTheNextFrame()
    {
        var state = Counting(StartOn);
        HoldsFor(state, 0f);

        state.LivePlaylist!.ScrubTo(1.0);
        state.LiveFrame(0.25f);

        RestsAt(state, 1.0);
    }

    [Fact]
    public void ScrubbedBackToTheStartAndPlayedItCountsIn()
    {
        var state = Counting(StartOn);
        PlayOutTheStartSlate(state);
        PlaysFromTheStart(state);
        state.Stop();
        var bar = state.LivePlaylist!;
        bar.BeginScrub();
        bar.ScrubTo(0.0);
        state.LiveFrame(0.25f);
        bar.EndScrub();

        Assert.Equal(PlayOutcome.Resumed, state.Play());

        AssertCountIn(state);
        PlayOutTheStartSlate(state);
        PlaysFromTheStart(state);
    }

    public static TheoryData<Action<SessionState>> WaysOutOfLive =>
        new() { s => s.Release(), s => s.Release(CameraMode.View), s => s.Edit(), s => s.ReportFault("draw") };

    [Theory]
    [MemberData(nameof(WaysOutOfLive))]
    public void LeavingLiveCancelsTheCountIn(Action<SessionState> leave)
    {
        var state = Counting(StartOn with { Chimes = true });

        leave(state);

        Assert.NotEqual(CameraMode.Live, state.Mode);
        Assert.Equal(SlatePhase.None, state.Slate.Phase);
        Assert.Null(state.Slate.TakeCue());
        Assert.False(state.IsPlaying);
    }

    [Theory]
    [MemberData(nameof(WaysOutOfLive))]
    public void LeavingLiveCancelsTheEndFlash(Action<SessionState> leave)
    {
        var state = InTheEndFlash();

        leave(state);

        Assert.Equal(SlatePhase.None, state.Slate.Phase);
    }

    [Fact]
    public void GoingLiveAgainAfterACancelledCountInCountsFromTheTop()
    {
        var state = Counting(StartOn);
        HoldsFor(state, 0f);
        HoldsFor(state, 0.5f);
        state.Edit();
        RestsAt(Cued(state), 0.0);

        state.Play();

        AssertCountIn(state);
        PlayOutTheStartSlate(state);
        PlaysFromTheStart(state);
    }

    private static SessionState Cued(SessionState state)
    {
        Assert.Equal(PlayOutcome.Cued, state.Cue());
        return state;
    }

    [Fact]
    public void WithTheStartSlateOffPlayAndRestartPlayAtOnce()
    {
        var state = PlayingToTheEndSlate();
        PlaysFromTheStart(state);

        Assert.Equal(PlayOutcome.Started, state.Restart());

        PlaysFromTheStart(state);
    }

    [Fact]
    public void ASessionGivenNoSettingsRunsNoSlate()
    {
        var state = LiveTwoPoints();
        Assert.Equal(SlatePhase.None, state.Slate.Phase);

        state.LiveFrame(5f);

        Assert.Equal(2.0, Head(state), 1e-5);
        Assert.Equal(SlatePhase.None, state.Slate.Phase);
        Assert.False(state.SlateReady);
    }

    [Fact]
    public void LongFramesShowEachPhaseAndNeverMoveThePlaylist()
    {
        var state = Counting(StartOn);

        // Play's own frame shows the number, the next ends the count-in, the next ends the flash.
        HoldsFor(state, 5f);
        Assert.Equal(SlatePhase.CountIn, state.Slate.Phase);
        HoldsFor(state, 5f);
        Assert.Equal(SlatePhase.StartFlash, state.Slate.Phase);
        HoldsFor(state, 5f);
        PlaysFromTheStart(state);
    }

    [Fact]
    public void WithNoCountInTheFlashIsShownForAFrameHoweverLong()
    {
        var state = CuedWithSlate(() => StartOn with { CountIn = 0 });
        state.Play();
        Assert.Equal(SlatePhase.StartFlash, state.Slate.Phase);

        HoldsFor(state, 5f);
        Assert.Equal(SlatePhase.StartFlash, state.Slate.Phase);
        HoldsFor(state, 5f);
        PlaysFromTheStart(state);
    }

    [Fact]
    public void ACharacterWhoMovesDuringTheCountInIsAimedAtBeforeThePlaylistPlays()
    {
        // From the first frame's origin, A at (0, 0, -10) is straight along -z and B at (10, 0, -10) is 45 degrees right of it: (0.70711, 0, -0.70711).
        var (state, characters) = EditingWatchingGuard(() => StartOn);
        state.AddToPlaylist([state.EditedTrackId]);
        state.Cue();
        state.Play();
        AssertForward(0f, -1f, state.LiveFrame(0f));

        GuardAt(characters, WatchedAtB);
        AssertForward(0f, -1f, state.LiveFrame(1f));
        Assert.Equal(SlatePhase.StartFlash, state.Slate.Phase);

        // The frame the flash ends on is the first one seen; smoothing 1 would still be near A without starting afresh.
        AssertForward(0.70711f, -0.70711f, state.LiveFrame(0.1f));
        Assert.Equal(0.0, Head(state), 1e-9);
        Assert.True(state.IsPlaying);
    }

    private static void AssertForward(float x, float z, CameraState? frame)
    {
        Assert.Equal(x, frame!.Value.Forward.X, 1e-4f);
        Assert.Equal(0f, frame.Value.Forward.Y, 1e-4f);
        Assert.Equal(z, frame.Value.Forward.Z, 1e-4f);
    }

    [Fact]
    public void ASlateKeepsTheSettingsItBeganWith()
    {
        var settings = StartOn;
        var state = CuedWithSlate(() => settings);
        state.Play();

        settings = new SlateSettings(false, 5, false, 1000, false);

        AssertCountIn(state);
        PlayOutTheStartSlate(state);
        PlaysFromTheStart(state);
    }

    [Fact]
    public void ChimesTickAsTheCountInBeginsAndSoundAsItFlashes()
    {
        var state = Counting(StartOn with { Chimes = true });
        Assert.Equal(SlateCue.Tick, state.Slate.TakeCue());

        HoldsFor(state, 0f);
        Assert.Null(state.Slate.TakeCue());
        HoldsFor(state, 1f);
        Assert.Equal(SlateCue.Flash, state.Slate.TakeCue());
    }

    [Fact]
    public void PlayingThroughTheEndFlashesOnce()
    {
        var state = PlayingToTheEndSlate();

        // 1.5 s, then past 2 s: x = 10 as it finishes.
        state.LiveFrame(1.5f);
        Assert.Equal(SlatePhase.None, state.Slate.Phase);
        Assert.Equal(10f, state.LiveFrame(0.5f)!.Value.Position.X, 1e-3f);
        Assert.Equal(SlatePhase.EndFlash, state.Slate.Phase);
        Assert.False(state.IsPlaying);

        Assert.Equal(10f, state.LiveFrame(0.05f)!.Value.Position.X, 1e-3f);
        Assert.Equal(SlatePhase.EndFlash, state.Slate.Phase);
        state.LiveFrame(0.05f);
        RestsAt(state, 2.0);
    }

    [Fact]
    public void TheEndFlashIsShownForAFrameHoweverLong()
    {
        var state = PlayingToTheEndSlate();

        state.LiveFrame(100f);
        Assert.Equal(SlatePhase.EndFlash, state.Slate.Phase);

        state.LiveFrame(100f);
        RestsAt(state, 2.0);
    }

    [Fact]
    public void WithTheEndSlateOffThereIsNoEndFlash()
    {
        var state = Counting(StartOn);
        PlayOutTheStartSlate(state);

        state.LiveFrame(2f);

        RestsAt(state, 2.0);
    }

    [Fact]
    public void ALoopingPlaylistHasNoEndFlash()
    {
        var state = EditingWithSlate(() => EndOn);
        Assert.Null(state.SetPlaylistLoops(true));
        state.Cue();
        state.Play();

        // 8 frames of 0.5 s go round the 2 s playlist twice.
        for (var i = 0; i < 8; i++)
        {
            state.LiveFrame(0.5f);
            Assert.Equal(SlatePhase.None, state.Slate.Phase);
        }
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ASeekToTheEndHasNoEndFlash(bool playing, bool dragged)
    {
        var state = CuedWithSlate(() => EndOn);
        if (playing)
            state.Play();
        var bar = state.LivePlaylist!;

        if (dragged)
            bar.BeginScrub();
        bar.ScrubTo(2.0);
        state.LiveFrame(0.25f);
        Assert.Equal(SlatePhase.None, state.Slate.Phase);
        bar.EndScrub();

        RestsAt(state, 2.0);
    }

    [Fact]
    public void ScrubbedNearTheEndAndPlayedThroughItFlashes()
    {
        var state = PlayingToTheEndSlate();
        var bar = state.LivePlaylist!;
        bar.BeginScrub();
        bar.ScrubTo(1.5);
        state.LiveFrame(0.25f);
        bar.EndScrub();

        state.LiveFrame(0.25f);
        Assert.Equal(SlatePhase.None, state.Slate.Phase);
        state.LiveFrame(0.25f);

        Assert.Equal(SlatePhase.EndFlash, state.Slate.Phase);
    }

    [Fact]
    public void ScrubbingEndsTheEndFlash()
    {
        var state = InTheEndFlash();
        var bar = state.LivePlaylist!;

        bar.BeginScrub();
        bar.ScrubTo(1.0);
        state.LiveFrame(0.01f);

        Assert.Equal(SlatePhase.None, state.Slate.Phase);
        bar.EndScrub();
    }

    [Fact]
    public void PlayInTheEndFlashBeginsTheCountIn()
    {
        var state = InTheEndFlash();

        Assert.Equal(PlayOutcome.Started, state.Play());

        AssertCountIn(state);
        PlayOutTheStartSlate(state);
        PlaysFromTheStart(state);
    }

    [Fact]
    public void RestartInTheEndFlashBeginsTheCountIn()
    {
        var state = InTheEndFlash();

        Assert.Equal(PlayOutcome.Started, state.Restart());

        AssertCountIn(state);
    }

    [Fact]
    public void WithTheStartSlateOffPlayInTheEndFlashEndsItAndPlays()
    {
        var state = PlayingToTheEndSlate();
        state.LiveFrame(2f);
        Assert.Equal(SlatePhase.EndFlash, state.Slate.Phase);

        Assert.Equal(PlayOutcome.Started, state.Play());

        PlaysFromTheStart(state);
    }

    [Fact]
    public void WithTheStartSlateOffRestartInTheEndFlashEndsItAndPlays()
    {
        var state = PlayingToTheEndSlate();
        state.LiveFrame(2f);

        Assert.Equal(PlayOutcome.Started, state.Restart());

        PlaysFromTheStart(state);
    }

    [Fact]
    public void PlayOnceFinishedCountsInFromTheFirstFrame()
    {
        var state = InTheEndFlash();
        state.LiveFrame(0.1f);
        RestsAt(state, 2.0);

        Assert.Equal(PlayOutcome.Started, state.Play());

        AssertCountIn(state);
        PlayOutTheStartSlate(state);
        PlaysFromTheStart(state);
    }

    [Fact]
    public void AOnePointTrackRunsBothSlatesOnceAndStaysFinished()
    {
        var state = EditingOnePoint(() => BothOn);
        state.Cue();
        state.Play();
        AssertCountIn(state);

        PlayOutTheStartSlate(state);
        Assert.True(state.IsPlaying);
        HoldsFor(state, 0.5f);
        Assert.Equal(SlatePhase.EndFlash, state.Slate.Phase);
        Assert.False(state.IsPlaying);
        HoldsFor(state, 0.1f);

        RestsAt(state, 0.0);
    }

    [Fact]
    public void TheSwitchboardRunsNoSlate()
    {
        var state = EditingWithSlate(() => BothOn);
        CutLive(state);
        Assert.False(state.SlateReady);

        void Frames(float dt)
        {
            state.LiveFrame(dt);
            Assert.Equal(SlatePhase.None, state.Slate.Phase);
        }

        state.Restart();
        Frames(0.5f);
        Assert.Equal(0.5, state.Board!.Head, 1e-5);
        state.Stop();
        Frames(0.5f);
        state.Play();
        // 0.5 s and 2 s is past the 2 s shot's end.
        Frames(2f);
        Assert.False(state.IsPlaying);
        Frames(0.5f);
        state.Play();
        Frames(0.5f);
        Assert.Equal(0.5, state.Board.Head, 1e-5);
    }

    [Fact]
    public void AnEditPreviewRunsNoSlate()
    {
        var state = EditingWithSlate(() => BothOn);

        Assert.Equal(PlayOutcome.Previewed, state.Play());
        Assert.Equal(SlatePhase.None, state.Slate.Phase);
        Assert.Equal(PlayOutcome.Previewed, state.Restart());
        Assert.Equal(SlatePhase.None, state.Slate.Phase);
    }

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(true, false, true)]
    [InlineData(false, true, true)]
    [InlineData(true, true, true)]
    public void TheSlateIsReadyInLiveWithEitherOn(bool start, bool end, bool ready)
    {
        var state = EditingWithSlate(() => new SlateSettings(start, 1, end, 100, false));
        Assert.False(state.SlateReady);
        state.Release(CameraMode.View);
        Assert.False(state.SlateReady);
        state.Release();
        Assert.False(state.SlateReady);

        state.Cue();

        Assert.Equal(ready, state.SlateReady);
    }

    [Fact]
    public void GoToStartWhilePlayingBeginsTheCountInAgain()
    {
        var state = Counting(StartOn);
        PlayOutTheStartSlate(state);
        PlaysFromTheStart(state);

        Assert.Equal((PlayOutcome.Started, null), state.GoToStart());

        AssertCountIn(state);
        PlayOutTheStartSlate(state);
        PlaysFromTheStart(state);
    }

    [Theory]
    [InlineData(0.5f, SlatePhase.CountIn)]
    [InlineData(1f, SlatePhase.StartFlash)]
    public void GoToStartInTheStartSlateBeginsTheCountInAgain(float into, SlatePhase phase)
    {
        var state = Counting(StartOn);
        HoldsFor(state, 0f);
        HoldsFor(state, into);
        Assert.Equal(phase, state.Slate.Phase);

        Assert.Equal((PlayOutcome.Started, null), state.GoToStart());

        AssertCountIn(state);
        PlayOutTheStartSlate(state);
        PlaysFromTheStart(state);
    }

    [Fact]
    public void GoToStartWhilePausedRunsNoSlateUntilPlay()
    {
        var state = Counting(StartOn);
        PlayOutTheStartSlate(state);
        PlaysFromTheStart(state);
        state.Stop();

        Assert.Equal((PlayOutcome.WentToStart, null), state.GoToStart());

        RestsAt(state, 0.0);
        Assert.Equal(PlayOutcome.Resumed, state.Play());
        AssertCountIn(state);
    }

    [Fact]
    public void GoToStartInTheEndFlashEndsItAndRestsOnTheFirstFrame()
    {
        var state = InTheEndFlash();

        Assert.Equal((PlayOutcome.WentToStart, null), state.GoToStart());

        RestsAt(state, 0.0);
        Assert.Equal(PlayOutcome.Resumed, state.Play());
        AssertCountIn(state);
    }

    [Fact]
    public void GoToStartOnAFinishedOnePointTrackLeavesItToPlayAgain()
    {
        var state = EditingOnePoint(() => BothOn);
        state.Cue();
        state.Play();
        PlayOutTheStartSlate(state);
        HoldsFor(state, 0.5f);
        Assert.Equal(SlatePhase.EndFlash, state.Slate.Phase);

        Assert.Equal((PlayOutcome.WentToStart, null), state.GoToStart());

        RestsAt(state, 0.0);
        Assert.Equal(PlayOutcome.Resumed, state.Play());
        AssertCountIn(state);
    }
}
