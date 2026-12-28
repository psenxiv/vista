using System.Numerics;
using Vista.Core.Session;
using Vista.Core.Tracks;
using Vista.Core.Tracks.Effects;
using Vista.Core.Tracks.Playback;
using Xunit;
using static Vista.Tests.Fixtures;
using static Vista.Tests.Session.SessionFixtures;

namespace Vista.Tests.Session;

public class SessionPreviewTests
{
    [Fact]
    public void PlayInEditPreviewsFromTheScrubHeadAndStaysInEdit()
    {
        var state = EditingThreePoints();
        Assert.Null(state.SetUseSwitchboard(true));
        state.Transport.ScrubTo(4.0);

        Assert.Equal(PlayOutcome.Previewed, state.Play());

        Assert.Equal(CameraMode.Editing, state.Mode);
        Assert.True(state.Transport.Previewing);
        Assert.Equal(4.0, state.Transport.ScrubHead, 5);
        state.Transport.AdvancePreview(1f);
        Assert.Equal(5.0, state.Transport.ScrubHead, 5);
        Assert.False(state.Board!.HasProgram);
    }

    [Theory]
    [InlineData(PlaybackDirection.Forward, 10.0, 0.0)]
    [InlineData(PlaybackDirection.Reverse, 0.0, 10.0)]
    [InlineData(PlaybackDirection.PingPong, 0.0, 0.0)]
    public void PlayFromWhereTheShotFinishesStartsFromTheBeginning(
        PlaybackDirection direction,
        double finish,
        double start
    )
    {
        var state = EditingThreePoints();
        state.ChangeTrack(t => TrackEditing.SetDirection(t, direction));
        state.Transport.ScrubTo(finish);

        state.Play();

        Assert.Equal(start, state.Transport.ScrubHead, 5);
    }

    [Fact]
    public void ThePointUpToFollowsThePreviewAndStaysWhereItStops()
    {
        // Points reached at 0, 5 and 10 s.
        var state = EditingThreePoints();
        Assert.Null(state.Transport.PointUpTo);

        state.Play();
        Assert.Equal(0, state.Transport.PointUpTo);
        state.Transport.AdvancePreview(3f);
        Assert.Equal(1, state.Transport.PointUpTo);
        state.Transport.AdvancePreview(4f);
        Assert.Equal(2, state.Transport.PointUpTo);

        state.Stop();
        Assert.Equal(2, state.Transport.PointUpTo);
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(10.0)]
    public void AShotAtRestAtEitherEndIsUpToNoPoint(double end)
    {
        var state = EditingThreePoints();

        state.Transport.ScrubTo(end);

        Assert.Null(state.Transport.PointUpTo);
    }

    [Fact]
    public void DraggingTheScrubHeadToTheEndIsUpToTheLastPoint()
    {
        var state = EditingThreePoints();
        state.Transport.BeginScrub();

        state.Transport.ScrubTo(10.0);

        Assert.Equal(2, state.Transport.PointUpTo);
    }

    [Fact]
    public void NoPointIsUpToOutsideEdit()
    {
        var state = EditingThreePoints();
        state.Transport.ScrubTo(3.0);
        Assert.Equal(1, state.Transport.PointUpTo);

        state.Release(CameraMode.View);

        Assert.Null(state.Transport.PointUpTo);
    }

    [Fact]
    public void RestartInEditPreviewsFromTheBeginning()
    {
        var state = EditingThreePoints();
        state.Transport.ScrubTo(6.0);

        Assert.Equal(PlayOutcome.Previewed, state.Restart());

        Assert.Equal(0.0, state.Transport.ScrubHead, 5);
        Assert.True(state.Transport.Previewing);
    }

    [Fact]
    public void StopKeepsTheScrubHeadWhereThePreviewWas()
    {
        var state = EditingThreePoints();
        state.Play();
        state.Transport.AdvancePreview(3f);

        Assert.True(state.Stop());

        Assert.False(state.Transport.Previewing);
        Assert.Equal(3.0, state.Transport.ScrubHead, 5);
        Assert.Equal(CameraMode.Editing, state.Mode);
    }

    [Fact]
    public void ATrackThatDoesNotLoopStopsAtTheEndAndALoopingOneCarriesOn()
    {
        var state = EditingThreePoints();
        state.Play();
        Assert.NotNull(state.Transport.AdvancePreview(15f));
        Assert.False(state.Transport.Previewing);
        Assert.Equal(10.0, state.Transport.ScrubHead, 5);

        state.ChangeTrack(t => TrackEditing.SetLoop(t, true));
        state.Restart();
        state.Transport.AdvancePreview(15f);
        Assert.True(state.Transport.Previewing);
        Assert.Equal(5.0, state.Transport.ScrubHead, 3);
    }

    [Fact]
    public void EditsStopThePreview()
    {
        var state = EditingThreePoints();

        state.Play();
        state.AddToEnd(Point(30f));
        Assert.False(state.Transport.Previewing);

        state.Play();
        state.ChangeTrack(t => TrackEditing.SetHold(t, 1, 1f));
        Assert.False(state.Transport.Previewing);

        state.Play();
        state.Undo();
        Assert.False(state.Transport.Previewing);

        state.Play();
        state.Redo();
        Assert.False(state.Transport.Previewing);

        state.Play();
        state.BeginLiveEdit();
        Assert.False(state.Transport.Previewing);
        state.EndLiveEdit();

        state.Play();
        state.AddTrack();
        Assert.False(state.Transport.Previewing);
    }

    [Fact]
    public void SwitchingTracksAndScrubbingStopThePreview()
    {
        var state = EditingThreePoints();
        var first = state.EditedTrackId;
        state.AddTrack();
        state.SwitchTrack(first);

        state.Play();
        state.SwitchTrack(state.Scene.Tracks[1].Id);
        Assert.False(state.Transport.Previewing);

        state.SwitchTrack(first);
        state.Play();
        state.Transport.BeginScrub();
        Assert.False(state.Transport.Previewing);
        state.Transport.EndScrub();

        state.Play();
        state.Transport.ScrubTo(2.0);
        Assert.False(state.Transport.Previewing);
    }

    [Fact]
    public void ReselectingTheEditedTrackKeepsThePreviewButSwitchingAwayStopsIt()
    {
        var state = EditingThreePoints();
        var first = state.EditedTrackId;
        state.AddTrack();
        state.SwitchTrack(first);

        state.Play();
        Assert.Null(state.Selection.SelectTrackAnchor(first));
        Assert.True(state.Transport.Previewing);

        Assert.Null(state.SwitchTrack(first));
        Assert.True(state.Transport.Previewing);

        Assert.Null(state.SwitchTrack(state.Scene.Tracks[1].Id));
        Assert.False(state.Transport.Previewing);
    }

    [Fact]
    public void MovingTheAnchorStopsThePreview()
    {
        var state = EditingThreePoints();

        state.Play();
        Assert.Null(state.Selection.SelectSceneAnchor());
        Assert.True(state.Transport.Previewing);
        state.BeginLiveEdit();
        Assert.Null(state.PreviewAnchor(new Anchor(new Vector3(1f, 0f, 0f), 0f), carry: false));
        state.EndLiveEdit();
        Assert.False(state.Transport.Previewing);

        state.Play();
        Assert.True(state.Transport.Previewing);
        state.BeginLiveEdit();
        Assert.Null(state.PreviewAnchor(new Anchor(new Vector3(2f, 0f, 0f), 0f), carry: true));
        state.EndLiveEdit();
        Assert.False(state.Transport.Previewing);
    }

    [Fact]
    public void APreviewRecordsNoUndoStep()
    {
        var state = EditingThreePoints();
        state.Play();
        state.Transport.AdvancePreview(15f);

        Assert.True(state.Undo());
        Assert.Equal(2, state.Track.Points.Count);
    }

    [Fact]
    public void LeavingEditEndsThePreview()
    {
        var state = EditingThreePoints();
        state.AddToPlaylist([state.EditedTrackId]);
        state.Play();

        Assert.Equal(PlayOutcome.Cued, state.Cue());
        Assert.False(state.Transport.Previewing);
        Assert.Equal(CameraMode.Live, state.Mode);

        state.Edit();
        state.Play();
        state.Release();
        Assert.False(state.Transport.Previewing);
    }

    [Fact]
    public void GoToStartStartsAPlayingPreviewAgain()
    {
        var state = EditingThreePoints();
        state.Play();
        state.Transport.AdvancePreview(3f);

        Assert.Equal((PlayOutcome.Previewed, null), state.GoToStart());

        Assert.True(state.Transport.Previewing);
        Assert.Equal(0.0, state.Transport.ScrubHead, 5);
    }

    [Theory]
    [InlineData(PlaybackDirection.Forward, 0.0, 0f)]
    [InlineData(PlaybackDirection.Reverse, 10.0, 20f)]
    [InlineData(PlaybackDirection.PingPong, 0.0, 0f)]
    public void GoToStartWithNoPreviewPutsTheFreeCamWhereTheTrackPlaysFrom(
        PlaybackDirection direction,
        double head,
        float x
    )
    {
        // Reverse plays from the last point, x = 20 at 10 s.
        var state = EditingThreePoints();
        state.ChangeTrack(t => TrackEditing.SetDirection(t, direction));
        state.Transport.ScrubTo(4.0);

        var (outcome, flyFrom) = state.GoToStart();

        Assert.Equal(PlayOutcome.WentToStart, outcome);
        Assert.Equal(x, flyFrom!.Value.Position.X, 1e-3f);
        Assert.Equal(head, state.Transport.ScrubHead, 5);
        Assert.False(state.Transport.Previewing);
        Assert.False(state.Transport.Scrubbing);
    }

    [Fact]
    public void GoToStartWithNoPreviewMovesTheGhostAndLeavesTheFreeCam()
    {
        var state = EditingThreePoints();
        state.Transport.SetGhost(true);
        state.Transport.ScrubTo(4.0);

        Assert.Equal((PlayOutcome.WentToStart, null), state.GoToStart());

        Assert.Equal(0f, state.Transport.GhostFrame!.Value.Position.X, 1e-3f);
    }

    [Fact]
    public void GoToStartDropsAWaitingHandOff()
    {
        var state = EditingThreePoints();
        state.Play();
        state.Transport.EditingFrame(1f, flying: false);
        state.Stop();

        state.GoToStart();

        Assert.Equal(default, state.Transport.EditingFrame(1f, flying: false));
    }

    [Fact]
    public void GoToStartStopsEditsCutAsAScrubDoes()
    {
        var state = EditingSwitchboard();
        CutTo(state.Board!, 0);
        state.Transport.EditingFrame(1f, flying: false);

        // Track 1's first point is at x = 0.
        Assert.Equal(0f, state.GoToStart().FlyFrom!.Value.Position.X, 1e-3f);

        Assert.False(state.Board!.HasProgram);
        Assert.Equal(default, state.Transport.EditingFrame(1f, flying: false));
    }

    [Fact]
    public void GoToStartIsRefusedOnATrackWithNoPoints()
    {
        var state = new SessionState();
        state.Edit();

        Assert.Equal((PlayOutcome.Refused, null), state.GoToStart());
    }

    [Fact]
    public void PlayingAlongFollowsTheTimelineFromZeroAndHoldsTheEnds()
    {
        // Track 1 isn't in the playlist, so it plays once from 0: its 10 s shot at the timeline's time, held at 10 past it.
        var state = EditingThreePoints();
        var time = 0.0;

        Assert.Equal(PlayOutcome.Previewed, state.PlayAlong(() => time));

        state.Transport.AdvancePreview(0.016f);
        Assert.Equal(0.0, state.Transport.ScrubHead, 9);
        time = 5.0;
        // At 5 s the shot is on its middle key, x = 10.
        Assert.Equal(10f, state.Transport.AdvancePreview(0.016f)!.Value.Position.X, 3);
        time = 15.0;
        state.Transport.AdvancePreview(0.016f);
        Assert.Equal(10.0, state.Transport.ScrubHead, 9);
        Assert.True(state.Transport.Previewing);
        Assert.True(state.Transport.Following);
    }

    [Fact]
    public void PlayingAlongStartsWhereTheTrackFirstPlaysInThePlaylist()
    {
        // The playlist plays Track 2's 2 s shot, then Track 1's 10 s from 2 s: Track 1 holds its start until 2 s, and at 7 s is 5 s in.
        var state = EditingTwoTracks();
        state.AddToPlaylist([TrackId(state, 1)]);
        state.AddToPlaylist([TrackId(state, 0)]);
        var time = 1.0;

        state.PlayAlong(() => time);
        state.Transport.AdvancePreview(0.016f);
        Assert.Equal(0.0, state.Transport.ScrubHead, 9);
        time = 7.0;
        state.Transport.AdvancePreview(0.016f);
        Assert.Equal(5.0, state.Transport.ScrubHead, 9);
    }

    [Fact]
    public void PlayingAlongATrackLeftOutOfAPlayingPlaylistPlaysItOnceFromZero()
    {
        // The playlist holds only Track 2, so Track 1 isn't in it: its 10 s shot plays once from 0, 3 s in at 3 s.
        var state = EditingTwoTracks();
        state.AddToPlaylist([TrackId(state, 1)]);
        var time = 3.0;

        Assert.Equal(PlayOutcome.Previewed, state.PlayAlong(() => time));
        state.Transport.AdvancePreview(0.016f);
        Assert.Equal(3.0, state.Transport.ScrubHead, 9);
    }

    [Fact]
    public void PlayingAlongAReversedTrackHoldsItsLastPointFirst()
    {
        // Reversed, the shot plays from 10 s back to 0: at timeline 0 it shows 10, at 4 it shows 6.
        var state = EditingThreePoints();
        state.ChangeTrack(t => TrackEditing.SetDirection(t, PlaybackDirection.Reverse));
        var time = 0.0;

        state.PlayAlong(() => time);
        state.Transport.AdvancePreview(0.016f);
        Assert.Equal(10.0, state.Transport.ScrubHead, 9);
        time = 4.0;
        state.Transport.AdvancePreview(0.016f);
        Assert.Equal(6.0, state.Transport.ScrubHead, 9);
    }

    [Fact]
    public void StoppingAPlayAlongLeavesTheScrubHeadWhereItWas()
    {
        var state = EditingThreePoints();
        var time = 3.0;
        state.PlayAlong(() => time);
        state.Transport.AdvancePreview(0.016f);

        Assert.True(state.Stop());

        Assert.False(state.Transport.Following);
        Assert.Equal(3.0, state.Transport.ScrubHead, 9);
    }

    [Fact]
    public void PlayingAlongIsRefusedOutsideEdit()
    {
        var state = EditingThreePoints();
        state.Release(CameraMode.View);

        Assert.Equal(PlayOutcome.Refused, state.PlayAlong(() => 0.0));
    }

    [Fact]
    public void PlayingAlongIsRefusedWithNothingToPlay()
    {
        var state = EditingThreePoints();
        state.AddTrack();

        Assert.Equal(PlayOutcome.Refused, state.PlayAlong(() => 0.0));
    }

    [Fact]
    public void PlayingAlongEndsAScrub()
    {
        var state = EditingThreePoints();
        state.Transport.BeginScrub();

        state.PlayAlong(() => 0.0);

        Assert.False(state.Transport.Scrubbing);
    }

    [Fact]
    public void AStoppedPreviewHandsTheFreeCamItsSteadyFrame()
    {
        var state = Shaking(EditingThreePoints());
        Assert.Equal(PlayOutcome.Previewed, state.Play());

        var shown = state.Transport.EditingFrame(1f, flying: false).Shown;
        // 1 s from the scrub head at 0: shot time 1, the camera swayed, new points taken steady.
        var steady = state.World.FrameAt(1.0);
        Assert.NotEqual(steady, shown);
        Assert.Equal(steady, state.Transport.FrameForNewPoints);

        var handOff = state.Transport.EditingFrame(0.016f, flying: true);

        Assert.False(state.Transport.Previewing);
        Assert.Equal(1.0, state.Transport.ScrubHead, 1e-9);
        Assert.Null(handOff.Shown);
        Assert.Equal(steady, handOff.FlyFrom);
    }

    [Fact]
    public void AnEndedScrubHandsTheFreeCamItsSteadyFrame()
    {
        var state = Shaking(EditingThreePoints());
        state.Transport.BeginScrub();
        state.Transport.ScrubTo(6.0);

        var shown = state.Transport.EditingFrame(0.016f, flying: false).Shown;

        Assert.Equal(state.World.SwayedFrameAt(6.0), shown);
        Assert.NotEqual(state.World.FrameAt(6.0), shown);
        Assert.Equal(state.World.FrameAt(6.0), state.Transport.EndScrub());
        Assert.Equal(state.World.FrameAt(state.World.Evaluator.PointSeconds(1)), state.JumpToPoint(1));
    }

    [Fact]
    public void AStoppedCutHandsTheFreeCamItsSteadyFrame()
    {
        var state = Shaking(EditingSwitchboard());
        CutTo(state.Board!, 0);

        var shown = state.Transport.EditingFrame(1f, flying: false).Shown;
        // 1 s of Track 1, the edited track: shot time 1.
        var steady = state.World.FrameAt(1.0);
        Assert.NotEqual(steady, shown);
        Assert.Equal(steady, state.Transport.FrameForNewPoints);

        var handOff = state.Transport.EditingFrame(1f, flying: true);

        Assert.Null(handOff.Shown);
        Assert.Equal(steady, handOff.FlyFrom);
    }

    [Fact]
    public void LiveHandsTheFreeCamItsSteadyFrame()
    {
        var state = Shaking(EditingThreePoints());
        state.AddToPlaylist([state.EditedTrackId]);
        GoLive(state);

        var shown = state.LiveFrame(1f);

        Assert.Equal(1.0, Head(state), 1e-9);
        Assert.NotEqual(state.World.FrameAt(1.0), shown);
        Assert.Equal(state.World.FrameAt(1.0), state.LiveSteadyFrame);
    }

    [Fact]
    public void LiveHandsTheFreeCamTheSwitchboardsSteadyFrame()
    {
        var state = Shaking(EditingThreePoints());
        state.AddToPlaylist([state.EditedTrackId]);
        CutLive(state);

        var shown = state.LiveFrame(1f);

        // 1 s into the Program shot, whose one entry is the edited track: shot time 1.
        Assert.Equal(1.0, state.Board!.Head, 1e-9);
        Assert.NotEqual(state.World.FrameAt(1.0), shown);
        Assert.Equal(state.World.FrameAt(1.0), state.LiveSteadyFrame);

        Assert.Equal(EditOutcome.FromLive, state.Edit());
        Assert.Null(state.LiveSteadyFrame);
    }

    [Fact]
    public void LiveCuedFromAPreviewHandsTheFreeCamThePreviewsSteadyFrame()
    {
        var state = Shaking(EditingSwitchboard());
        Assert.Equal(PlayOutcome.Previewed, state.Play());
        var shown = state.Transport.EditingFrame(1f, flying: false).Shown;
        // 1 s from the scrub head at 0: shot time 1.
        var steady = state.World.FrameAt(1.0);
        Assert.NotEqual(steady, shown);

        // Live's Program is empty, so Live holds the Edit camera's last frame, the swayed one.
        Assert.Equal(PlayOutcome.Cued, state.Cue(shown));

        Assert.Equal(shown, state.LiveFrame(0.016f));
        Assert.Equal(steady, state.LiveSteadyFrame);
    }

    [Fact]
    public void LiveCuedFromAScrubHandsTheFreeCamTheScrubHeadsSteadyFrame()
    {
        var state = Shaking(EditingSwitchboard());
        state.Transport.BeginScrub();
        state.Transport.ScrubTo(6.0);
        var shown = state.Transport.EditingFrame(0.016f, flying: false).Shown;

        Assert.Equal(PlayOutcome.Cued, state.Cue(shown));

        Assert.Equal(state.World.FrameAt(6.0), state.LiveSteadyFrame);
    }

    [Fact]
    public void LiveCuedFromAnEditCutHandsTheFreeCamTheCutsSteadyFrame()
    {
        var state = Shaking(EditingSwitchboard());
        CutTo(state.Board!, 0);
        var shown = state.Transport.EditingFrame(1f, flying: false).Shown;
        // 1 s of Track 1, the edited track: shot time 1.
        var steady = state.World.FrameAt(1.0);

        Assert.Equal(PlayOutcome.Cued, state.Cue(shown));

        Assert.Equal(steady, state.LiveSteadyFrame);
    }

    [Fact]
    public void LiveCuedFromTheFreeCamHoldsTheFrameItWasGiven()
    {
        var state = EditingSwitchboard();
        var start = state.World.FrameAt(4.0);

        Assert.Equal(PlayOutcome.Cued, state.Cue(start));

        Assert.Equal(start, state.LiveSteadyFrame);
    }

    [Fact]
    public void LiveCuedFromTheGameAfterAPreviewHoldsTheFrameItWasGiven()
    {
        var state = Shaking(EditingSwitchboard());
        Assert.Equal(PlayOutcome.Previewed, state.Play());
        state.Transport.EditingFrame(1f, flying: false);
        state.Release();
        var start = state.World.FrameAt(4.0);

        Assert.Equal(PlayOutcome.CuedFromGame, state.Cue(start));

        Assert.Equal(start, state.LiveSteadyFrame);
    }

    /// <summary><paramref name="state"/> with full Shake on every point of the edited track.</summary>
    private static SessionState Shaking(SessionState state)
    {
        Assert.Null(state.ChangeTrack(t => WithEffects(t, new CameraEffects(0f, 1f))));
        return state;
    }
}
