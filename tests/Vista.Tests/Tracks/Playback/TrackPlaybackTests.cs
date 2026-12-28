using System.Numerics;
using Vista.Core.Camera;
using Vista.Core.Tracks;
using Vista.Core.Tracks.Aiming;
using Vista.Core.Tracks.Playback;
using Xunit;
using static Vista.Tests.Fixtures;
using static Vista.Tests.Tracks.Playback.PlaybackFixtures;

namespace Vista.Tests.Tracks.Playback;

public class TrackPlaybackTests
{
    [Theory]
    [InlineData(PlaybackDirection.Forward)]
    [InlineData(PlaybackDirection.Reverse)]
    [InlineData(PlaybackDirection.PingPong)]
    public void PositionAtFiveSecondsMatchesUnder60FpsAnd30FpsDeltaSequences(PlaybackDirection direction)
    {
        var sixty = new TrackPlayback(StraightTrack(false, direction));
        var thirty = new TrackPlayback(StraightTrack(false, direction));

        CameraState? last60 = null;
        for (var i = 0; i < 300; i++)
            last60 = sixty.Advance(1f / 60f);

        CameraState? last30 = null;
        for (var i = 0; i < 150; i++)
            last30 = thirty.Advance(1f / 30f);

        // A 10 s shot at clock 5 s is 5 s in whichever direction it plays: forward 5, reverse 10 - 5, ping-pong 5 on the outward pass.
        Assert.Equal(5.0, sixty.ShotTime, 3);
        Assert.Equal(5.0, thirty.ShotTime, 3);
        Assert.NotNull(last60);
        Assert.NotNull(last30);
        Assert.Equal(last60!.Value.Position.X, last30!.Value.Position.X, 3);
        Assert.Equal(last60.Value.Position.Y, last30.Value.Position.Y, 3);
        Assert.Equal(last60.Value.Position.Z, last30.Value.Position.Z, 3);
        Assert.Equal(last60.Value.Fov, last30.Value.Fov, 3);
    }

    [Fact]
    public void AFinishedForwardTrackHoldsItsLastFrame()
    {
        var playback = new TrackPlayback(StraightTrack(false));

        var atEnd = playback.Advance(15f);
        Assert.True(playback.IsFinished);
        Assert.Equal(10.0, playback.ShotTime);

        var afterEnd = playback.Advance(5f);
        Assert.True(playback.IsFinished);
        Assert.Equal(10.0, playback.ShotTime);
        Assert.Equal(atEnd, afterEnd);
    }

    [Fact]
    public void ALoopTrackCutsBackToItsFirstFrameAfterItsLastKey()
    {
        var playback = new TrackPlayback(StraightTrack(true));

        var wrapped = playback.Advance(10f); // exactly the duration: wraps to shot time 0
        Assert.False(playback.IsFinished);
        Assert.Equal(0.0, playback.ShotTime, 5);

        var evaluator = new TrackEvaluator(StraightTrack(true));
        var firstFrame = evaluator.Evaluate(0.0);
        Assert.Equal(firstFrame, wrapped);
    }

    [Fact]
    public void ALoopTrackNeverFinishesPastItsDuration()
    {
        var playback = new TrackPlayback(StraightTrack(true));

        playback.Advance(12f);
        Assert.False(playback.IsFinished);
        Assert.Equal(2.0, playback.ShotTime, 3);
    }

    [Fact]
    public void RestartResetsShotTimeAndClearsIsFinished()
    {
        var playback = new TrackPlayback(StraightTrack(false));
        playback.Advance(20f);
        Assert.True(playback.IsFinished);

        playback.Restart();
        Assert.Equal(0.0, playback.ShotTime);
        Assert.False(playback.IsFinished);
    }

    [Theory]
    // A 10 s shot. At clock 0 the shot time is 0 forward, 10 reversed; at clock 2 it is 2 forward, 8 reversed.
    [InlineData(false, PlaybackDirection.Forward, 0.0, 2.0)]
    [InlineData(true, PlaybackDirection.Forward, 0.0, 2.0)]
    [InlineData(false, PlaybackDirection.Reverse, 10.0, 8.0)]
    [InlineData(true, PlaybackDirection.Reverse, 10.0, 8.0)]
    [InlineData(false, PlaybackDirection.PingPong, 0.0, 2.0)]
    [InlineData(true, PlaybackDirection.PingPong, 0.0, 2.0)]
    public void NegativeFrameTimeDoesNotRunTimeBackwards(
        bool loop,
        PlaybackDirection direction,
        double atZero,
        double atTwo
    )
    {
        var fresh = new TrackPlayback(StraightTrack(loop, direction));
        fresh.Advance(-1f);
        Assert.Equal(atZero, fresh.ShotTime, 5);

        var playing = new TrackPlayback(StraightTrack(loop, direction));
        playing.Advance(2f);
        playing.Advance(-1f);
        Assert.Equal(atTwo, playing.ShotTime, 5);
    }

    [Theory]
    [InlineData(false, PlaybackDirection.Forward)]
    [InlineData(true, PlaybackDirection.Forward)]
    [InlineData(false, PlaybackDirection.Reverse)]
    [InlineData(true, PlaybackDirection.Reverse)]
    [InlineData(false, PlaybackDirection.PingPong)]
    [InlineData(true, PlaybackDirection.PingPong)]
    public void ZeroDurationKeepsShotTimeAtZero(bool loop, PlaybackDirection direction)
    {
        var track = TrackEditing.Append(
            TrackEditing.SetDirection(TrackEditing.SetLoop(TrackEditing.Empty(AimMode.PathTangent), loop), direction),
            Point(0f, 0f, 0f)
        );
        var playback = new TrackPlayback(track);

        playback.Advance(5f);
        Assert.Equal(0.0, playback.ShotTime);
        Assert.Equal(!loop, playback.IsFinished);
    }

    [Fact]
    public void SeekForwardClampsAndFinishesAtTheEnd()
    {
        var playback = new TrackPlayback(StraightTrack(false));
        playback.Seek(4.0);
        Assert.Equal(4.0, playback.ShotTime);
        Assert.False(playback.IsFinished);

        playback.Seek(99.0);
        Assert.Equal(10.0, playback.ShotTime, 5);
        Assert.True(playback.IsFinished);

        playback.Seek(-3.0);
        Assert.Equal(0.0, playback.ShotTime);
    }

    [Fact]
    public void SeekingAFinishedShotBackUnfinishesIt()
    {
        var playback = new TrackPlayback(StraightTrack(false));
        playback.Advance(20f);
        Assert.True(playback.IsFinished);

        playback.Seek(3.0);
        Assert.False(playback.IsFinished);
        playback.Advance(1f);
        Assert.Equal(4.0, playback.ShotTime, 5);
    }

    [Fact]
    public void SeekingALoopToItsEndShowsTheLastFrameUntilPlaybackMovesOn()
    {
        var playback = new TrackPlayback(StraightTrack(true));

        // Forward, L = 10: a seek to 10 leaves the clock at 10, the last frame.
        playback.Seek(10.0);
        Assert.Equal(10.0, playback.ShotTime, 5);
        Assert.False(playback.IsFinished);

        // A paused frame (0) or a negative one doesn't move the clock, so it stays.
        playback.Advance(0f);
        Assert.Equal(10.0, playback.ShotTime, 5);
        playback.Advance(-1f);
        Assert.Equal(10.0, playback.ShotTime, 5);

        // Moving on 1 s: clock 11 wraps by the 10 s cycle to 1.
        playback.Advance(1f);
        Assert.Equal(1.0, playback.ShotTime, 5);

        // Past the end clamps to 10; before the start clamps to 0.
        playback.Seek(23.0);
        Assert.Equal(10.0, playback.ShotTime, 5);
        playback.Seek(-1.0);
        Assert.Equal(0.0, playback.ShotTime, 5);
    }

    [Fact]
    public void SeekingALoopingReverseShotToItsStartShowsItsLastFrame()
    {
        var playback = new TrackPlayback(StraightTrack(true, PlaybackDirection.Reverse));

        // Reverse, L = 10: shot time 0 is clock 10 - 0 = 10, the cycle's end, so shot time stays 0.
        playback.Seek(0.0);
        Assert.Equal(0.0, playback.ShotTime, 5);
        Assert.False(playback.IsFinished);
        playback.Advance(0f);
        Assert.Equal(0.0, playback.ShotTime, 5);

        // Moving on 2 s: clock 12 wraps to 2, shot time 10 - 2 = 8.
        playback.Advance(2f);
        Assert.Equal(8.0, playback.ShotTime, 5);
    }

    [Fact]
    public void SeekingALoopingPingPongToItsStartOnTheReturnPassStaysOnThatPass()
    {
        var playback = new TrackPlayback(StraightTrack(true, PlaybackDirection.PingPong));

        // Clock 13 is on the return pass (past L = 10): shot time 2 * 10 - 13 = 7.
        playback.Advance(13f);
        Assert.Equal(7.0, playback.ShotTime, 5);

        // Return pass, shot time 0: clock 2 * 10 - 0 = 20, the end of the 20 s cycle.
        playback.Seek(0.0);
        Assert.Equal(0.0, playback.ShotTime, 5);
        playback.Advance(0f);
        Assert.Equal(0.0, playback.ShotTime, 5);

        // Still on the return pass: shot time 4 is clock 20 - 4 = 16; 1 s on, clock 17 is shot time 3.
        playback.Seek(4.0);
        playback.Advance(1f);
        Assert.Equal(3.0, playback.ShotTime, 5);
    }

    [Fact]
    public void ReverseStartsAtTheEndAndWalksBack()
    {
        var playback = new TrackPlayback(StraightTrack(false, PlaybackDirection.Reverse));
        Assert.Equal(10.0, playback.ShotTime, 5);

        playback.Advance(3f);
        Assert.Equal(7.0, playback.ShotTime, 5);
        Assert.False(playback.IsFinished);
    }

    [Theory]
    [InlineData(PlaybackDirection.Reverse, 15f)]
    [InlineData(PlaybackDirection.PingPong, 25f)]
    public void ReverseAndPingPongFinishHoldingTheFirstFrame(PlaybackDirection direction, float past)
    {
        var track = StraightTrack(false, direction);
        var playback = new TrackPlayback(track);

        var atEnd = playback.Advance(past);
        Assert.True(playback.IsFinished);
        Assert.Equal(0.0, playback.ShotTime, 5);
        Assert.Equal(new TrackEvaluator(track).Evaluate(0.0), atEnd);
        Assert.Equal(atEnd, playback.Advance(5f));
    }

    [Fact]
    public void ReverseLoopCutsBackToTheEnd()
    {
        var playback = new TrackPlayback(StraightTrack(true, PlaybackDirection.Reverse));
        playback.Advance(12f);
        Assert.Equal(8.0, playback.ShotTime, 3);
        Assert.False(playback.IsFinished);
    }

    [Fact]
    public void PingPongFinishesAfterTwiceTheShot()
    {
        var playback = new TrackPlayback(StraightTrack(false, PlaybackDirection.PingPong));
        playback.Advance(19.5f);
        Assert.False(playback.IsFinished);
        Assert.Equal(0.5, playback.ShotTime, 3);

        playback.Advance(1f);
        Assert.True(playback.IsFinished);
        Assert.Equal(0.0, playback.ShotTime, 5);
    }

    [Fact]
    public void PingPongLoopTurnsBackAtTheStartWithoutACut()
    {
        var playback = new TrackPlayback(StraightTrack(true, PlaybackDirection.PingPong));
        playback.Advance(19f);
        Assert.Equal(1.0, playback.ShotTime, 3);

        playback.Advance(2f);
        Assert.Equal(1.0, playback.ShotTime, 3);
        Assert.False(playback.IsFinished);
    }

    [Fact]
    public void APingPongTurnaroundStaysForTwiceTheHold()
    {
        // The last point holds 2 s, so the shot is 12 s and the camera sits at x = 10 from clock 10 to 14.
        var track = TrackEditing.SetHold(StraightTrack(false, PlaybackDirection.PingPong), 2, 2f);

        float XAt(float clock)
        {
            var playback = new TrackPlayback(track);
            return playback.Advance(clock)!.Value.Position.X;
        }

        Assert.Equal(10f, XAt(10.5f), 3);
        Assert.Equal(10f, XAt(12f), 3);
        Assert.Equal(10f, XAt(13.5f), 3);
        Assert.True(XAt(9.5f) < 9.99f);
        Assert.True(XAt(14.5f) < 9.99f);
    }

    [Fact]
    public void SeekInReverseSetsTheShotTimeAndFinishesAtTheStart()
    {
        var playback = new TrackPlayback(StraightTrack(false, PlaybackDirection.Reverse));
        playback.Seek(4.0);
        Assert.Equal(4.0, playback.ShotTime, 5);
        Assert.False(playback.IsFinished);

        playback.Advance(1f);
        Assert.Equal(3.0, playback.ShotTime, 5);

        playback.Seek(0.0);
        Assert.True(playback.IsFinished);
    }

    [Fact]
    public void SeekInPingPongKeepsTheOutwardPass()
    {
        var playback = new TrackPlayback(StraightTrack(false, PlaybackDirection.PingPong));
        playback.Advance(2f);
        playback.Seek(6.0);
        playback.Advance(1f);
        Assert.Equal(7.0, playback.ShotTime, 5);
    }

    [Fact]
    public void SeekInPingPongKeepsTheReturnPass()
    {
        var playback = new TrackPlayback(StraightTrack(false, PlaybackDirection.PingPong));
        playback.Advance(13f);
        playback.Seek(4.0);
        Assert.Equal(4.0, playback.ShotTime, 5);

        playback.Advance(1f);
        Assert.Equal(3.0, playback.ShotTime, 5);
    }

    [Fact]
    public void SeekingAFinishedPingPongBackCarriesOnHome()
    {
        var playback = new TrackPlayback(StraightTrack(false, PlaybackDirection.PingPong));
        playback.Advance(25f);
        Assert.True(playback.IsFinished);

        playback.Seek(3.0);
        Assert.False(playback.IsFinished);
        playback.Advance(1f);
        Assert.Equal(2.0, playback.ShotTime, 5);
    }

    [Fact]
    public void RestartPutsAReverseShotBackAtItsEnd()
    {
        var playback = new TrackPlayback(StraightTrack(false, PlaybackDirection.Reverse));
        playback.Advance(20f);
        playback.Restart();
        Assert.Equal(10.0, playback.ShotTime, 5);
        Assert.False(playback.IsFinished);
    }

    [Fact]
    public void AWatchedCharacterIsAimedAtAndASeekOrRestartSnapsBackOntoThem()
    {
        var characters = GuardAt(0f);
        var playback = new TrackPlayback(WatchingGuard(smoothing: 1f), characters);

        AimsAt(new Vector3(0f, 0f, -10f), playback.Advance(1f / 60f)!.Value, 3);

        GuardAt(characters, 10f);
        playback.Advance(0.5f);

        playback.Seek(0.0);
        AimsAt(new Vector3(10f, 0f, -10f), playback.Advance(1f / 60f)!.Value, 3);

        GuardAt(characters, -10f);
        playback.Restart();
        AimsAt(new Vector3(-10f, 0f, -10f), playback.Advance(1f / 60f)!.Value, 3);
    }

    [Fact]
    public void AClockThatIsNotANumberIsTheStart()
    {
        var playback = new TrackPlayback(StraightTrack());

        playback.At(double.NaN, double.NaN, 0.1f);

        Assert.Equal(0.0, playback.ShotTime, 1e-9);
    }

    [Fact]
    public void ATrackWithNoEffectsPlaysAsBefore()
    {
        var track = StraightTrack();
        var playback = new TrackPlayback(track);
        var evaluator = new TrackEvaluator(track);
        var aim = new AimTracker(null);

        // The clock runs 0.25, 1.25, 4.55, then stops at the 10 s end and holds there.
        var steps = new[] { 0.25f, 1f, 3.3f, 7f, 0.5f };
        var shotTimes = new[] { 0.25, 1.25, 4.55, 10.0, 10.0 };
        for (var i = 0; i < steps.Length; i++)
        {
            var frame = playback.Advance(steps[i]);
            Assert.Equal(shotTimes[i], playback.ShotTime, 1e-6);
            Assert.Equal(aim.Frame(evaluator, track, playback.ShotTime, steps[i]), frame);
        }
    }

    [Fact]
    public void AHeldEndKeepsSwaying()
    {
        var track = Handheld(Snap(3f, 1f));
        var evaluator = new TrackEvaluator(track);
        var playback = new TrackPlayback(track);

        playback.Advance(1.5f);
        Assert.True(playback.IsFinished);
        var first = playback.Advance(0.5f);
        var second = playback.Advance(0.5f);

        // The 1 s hold has ended, so the shot sits at 1 s while the sway's clock runs on: 1.5 + 0.5 = 2, then 2.5.
        Assert.True(playback.IsFinished);
        Assert.Equal(1.0, playback.ShotTime, 1e-9);
        Assert.NotEqual(first, second);
        Assert.Equal(Swayed(track, evaluator, 1.0, 2.0), first);
        Assert.Equal(Swayed(track, evaluator, 1.0, 2.5), second);
    }

    [Fact]
    public void TheSameTakeTwiceIsTheSame()
    {
        var track = Handheld(StraightTrack());
        var first = new TrackPlayback(track);
        var second = new TrackPlayback(track);
        var evaluator = new TrackEvaluator(track);

        foreach (var step in new[] { 0.016f, 0.4f, 2.2f, 1f / 30f, 9f, 0.7f })
        {
            var a = first.Advance(step);
            Assert.Equal(a, second.Advance(step));
            Assert.NotEqual(evaluator.Evaluate(first.ShotTime), a);
        }
    }

    [Fact]
    public void ALoopSwaysOnWithoutFolding()
    {
        var track = Handheld(StraightTrack(loop: true));
        var playback = new TrackPlayback(track);

        var frame = playback.Advance(12f);

        // 12 s into a 10 s loop is 2 s into the shot, but 12 s into the sway.
        Assert.Equal(2.0, playback.ShotTime, 1e-9);
        Assert.Equal(Swayed(track, new TrackEvaluator(track), 2.0, 12.0), frame);
    }

    [Fact]
    public void ALoopKeepsStepping()
    {
        var track = Walking(StraightTrack(loop: true));
        var evaluator = new TrackEvaluator(track);
        var playback = new TrackPlayback(track);

        var frame = playback.Advance(11.25f);

        // 11.25 s into a 10 s loop the stride has run the whole loop and 1.25 s of the next at 1 step a second,
        // not held the end at 3 steps a second, which would be 2.5 steps further on.
        Assert.Equal(Swayed(track, evaluator, 1.25, 11.25, double.PositiveInfinity), frame);
        Assert.NotEqual(Swayed(track, evaluator, 1.25, 11.25), frame);
    }

    [Fact]
    public void ASeekSwaysFromTheShotTimeItLandsOn()
    {
        var track = Handheld(StraightTrack(direction: PlaybackDirection.Reverse));
        var playback = new TrackPlayback(track);
        playback.Advance(3f);

        playback.Seek(4.0);
        var frame = playback.Advance(0.5f);

        // Reverse: shot time 4 is clock 10 − 4 = 6; 0.5 s on is clock 6.5, shot time 3.5, and the sway at 4 + 0.5.
        Assert.Equal(3.5, playback.ShotTime, 1e-6);
        Assert.Equal(Swayed(track, new TrackEvaluator(track), 3.5, 4.5), frame);
    }

    [Fact]
    public void AtSwaysFromTheEffectClockItIsGiven()
    {
        var track = Handheld(StraightTrack(direction: PlaybackDirection.Reverse));
        var playback = new TrackPlayback(track);
        playback.Advance(7f);

        var frame = playback.At(4.0, 9.0, 0.1f);

        // Reverse: clock 4 is shot time 10 − 4 = 6, swayed at the effects' clock of 9 rather than at clock 4.
        Assert.Equal(6.0, playback.ShotTime, 1e-9);
        Assert.Equal(Swayed(track, new TrackEvaluator(track), 6.0, 9.0), frame);
    }

    [Fact]
    public void AnEffectClockThatIsNotANumberSwaysFromZero()
    {
        var track = Handheld(Snap(3f, 0f));
        var playback = new TrackPlayback(track);

        // Not a number would sway the frame into not-a-number; it's taken as the effects' start, 0.
        var frame = playback.At(0.0, double.NaN, 0.5f);

        Assert.Equal(Swayed(track, new TrackEvaluator(track), 0.0, 0.0), frame);
    }

    [Fact]
    public void AOnePointShotPutAtItsStartStillSways()
    {
        var track = Handheld(Snap(3f, 0f));
        var evaluator = new TrackEvaluator(track);
        var playback = new TrackPlayback(track);

        // A single point with no hold has no length, so its clock stays at 0 while the effects' clock runs: 1.5, then 2.
        var first = playback.At(0.0, 1.5, 0.5f);
        var second = playback.At(0.0, 2.0, 0.5f);

        Assert.Equal(Swayed(track, evaluator, 0.0, 1.5), first);
        Assert.Equal(Swayed(track, evaluator, 0.0, 2.0), second);
        Assert.NotEqual(first, second);
    }

    [Fact]
    public void ARestartSwaysFromTheStartAgain()
    {
        var track = Handheld(StraightTrack());
        var playback = new TrackPlayback(track);
        playback.Advance(3f);

        playback.Restart();
        var frame = playback.Advance(0.5f);

        Assert.Equal(0.5, playback.ShotTime, 1e-6);
        Assert.Equal(Swayed(track, new TrackEvaluator(track), 0.5, 0.5), frame);
    }

    [Fact]
    public void AHeldEndWalksOnAtItsEndsPace()
    {
        var track = Walking(StraightTrack());
        var evaluator = new TrackEvaluator(track);
        var playback = new TrackPlayback(track);

        var frame = playback.Advance(12.25f);

        // The 10 s shot holds its end and steps on at its end's 3 a second (26.25 steps), rather than starting
        // the walk round again at 1 a second (21.75).
        Assert.True(playback.IsFinished);
        Assert.Equal(Swayed(track, evaluator, 10.0, 12.25), frame);
        Assert.NotEqual(Swayed(track, evaluator, 10.0, 12.25, double.PositiveInfinity), frame);
    }

    [Fact]
    public void AtEasesTheAimByTheFrameTime()
    {
        var characters = GuardAt(0f);
        var playback = new TrackPlayback(WatchingGuard(smoothing: 1f, hold: 1f), characters);
        playback.At(0.0, 0.0, 0.1f);

        GuardAt(characters, 10f);
        var frame = playback.At(0.5, 0.5, 0.5f)!.Value;

        // Smoothing 1 is a 0.5 s time constant, so 0.5 s moves the aim 1 − e⁻¹ = 0.63212 of the 10 yalms to Guard.
        AimsAt(new Vector3(6.3212f, 0f, -10f), frame, 3);
    }

    // Guard with their aim point at the origin.
    private static NearbyCharacters GuardAtTheOrigin()
    {
        var characters = new NearbyCharacters();
        GuardAt(characters, Vector3.Zero);
        return characters;
    }

    [Theory]
    [InlineData(PlaybackDirection.Forward, 1f)]
    [InlineData(PlaybackDirection.Reverse, -1f)]
    public void ALoopingWatchShotStartsEachPassUpright(PlaybackDirection direction, float firstSide)
    {
        var playback = new TrackPlayback(PastGuard(3f, loop: true, direction), GuardAtTheOrigin());
        Near(UprightPastGuard(firstSide), playback.Advance(0.02f)!.Value.Up, 1e-4f);

        // 1.99 s is in the hold at the far end; 0.02 s on is 0.01 s into the second pass, held at the first point again.
        Near(UprightPastGuard(-firstSide), playback.Advance(1.97f)!.Value.Up, 1e-4f);
        var wrapped = playback.Advance(0.02f)!.Value;

        Assert.Equal(5f * firstSide, wrapped.Position.X, 1e-4f);
        Near(UprightPastGuard(firstSide), wrapped.Up, 1e-4f);
    }

    [Fact]
    public void AnEyeLevelWatchShotStaysUprightEitherSideOfTheWrap()
    {
        var playback = new TrackPlayback(PastGuard(0f, loop: true), GuardAtTheOrigin());
        playback.Advance(0.02f);

        // Level with the aim point the up is world up at both ends, 1.99 s in and 0.01 s into the second pass.
        var before = playback.Advance(1.97f)!.Value;
        var after = playback.Advance(0.02f)!.Value;

        Near(new Vector3(-5f, 0f, 6f), before.Position, 1e-4f);
        Near(Vector3.UnitY, before.Up, 1e-6f);
        AimsAt(Vector3.Zero, before, 5);
        Near(new Vector3(5f, 0f, 6f), after.Position, 1e-4f);
        Near(Vector3.UnitY, after.Up, 1e-6f);
        AimsAt(Vector3.Zero, after, 5);
    }

    [Fact]
    public void AWrapThatCutsKeepsTheWatchedCharactersSmoothing()
    {
        var characters = GuardAtTheOrigin();
        var playback = new TrackPlayback(PastGuard(0f, loop: true) with { Smoothing = 1f }, characters);
        // 1.6 s is in the hold at the far end; 0.5 s on is 0.1 s into the next 2 s pass, cut back to the first point.
        Near(new Vector3(-5f, 0f, 6f), playback.Advance(1.6f)!.Value.Position, 1e-4f);
        GuardAt(characters, new Vector3(0f, 0f, -10f));

        var wrapped = playback.Advance(0.5f)!.Value;

        Near(new Vector3(5f, 0f, 6f), wrapped.Position, 1e-4f);
        // Smoothing 1 is a 0.5 s time constant, so 0.5 s moves the aim 1 − e⁻¹ = 0.63212 of the 10 yalms to Guard.
        AimsAt(new Vector3(0f, 0f, -6.3212f), wrapped, 3);
    }

    [Fact]
    public void AJumpKeepsTheWatchedCharactersSmoothing()
    {
        var characters = GuardAtTheOrigin();
        var playback = new TrackPlayback(PastGuard(0f) with { Smoothing = 1f }, characters);
        // Back from the hold at the far end to the hold at the first point.
        Near(new Vector3(-5f, 0f, 6f), playback.At(1.6, 1.6, 0.5f)!.Value.Position, 1e-4f);
        GuardAt(characters, new Vector3(0f, 0f, -10f));

        var jumped = playback.At(0.1, 0.1, 0.5f)!.Value;

        Near(new Vector3(5f, 0f, 6f), jumped.Position, 1e-4f);
        // As above: 0.5 s moves the aim 0.63212 of the 10 yalms to Guard.
        AimsAt(new Vector3(0f, 0f, -6.3212f), jumped, 3);
    }

    [Theory]
    [InlineData(PlaybackDirection.Forward, true)]
    [InlineData(PlaybackDirection.Reverse, true)]
    [InlineData(PlaybackDirection.Forward, false)]
    public void AStandingWatchShotTurnsWithACharacterPassingOverheadLoopingOrNot(PlaybackDirection direction, bool loop)
    {
        var characters = new NearbyCharacters();
        GuardAt(characters, Overhead.Before);
        var track = TrackEditing.SetLoop(WatchingGuard(hold: 1f), loop);
        var playback = new TrackPlayback(TrackEditing.SetDirection(track, direction), characters);
        playback.Advance(0.99f);
        GuardAt(characters, Overhead.After);

        // 1.01 s is 0.01 s into the 1 s hold's second pass, or 0.01 s past the end without Loop.
        var frame = playback.Advance(0.02f)!.Value;

        Assert.Equal(!loop, playback.IsFinished);
        Near(CarriedOverhead, frame.Up, 1e-4f);
    }

    [Fact]
    public void AStandingWatchShotFollowingATimelineKeepsItsUpAsItRepeats()
    {
        var characters = new NearbyCharacters();
        GuardAt(characters, Overhead.Before);
        var playback = new TrackPlayback(WatchingGuard(hold: 1f), characters);
        playback.At(0.99, 0.99, 0.02f);
        GuardAt(characters, Overhead.After);

        // A timeline 0.02 s on is 0.01 s into the next 1 s pass.
        var frame = playback.At(0.01, 1.01, 0.02f)!.Value;

        Near(CarriedOverhead, frame.Up, 1e-4f);
    }

    [Theory]
    [InlineData(PlaybackDirection.Forward)]
    [InlineData(PlaybackDirection.Reverse)]
    public void AClosedWatchPathKeepsItsUpAsItLoops(PlaybackDirection direction)
    {
        var characters = GuardAtTheOrigin();
        var playback = new TrackPlayback(ThereAndBackPastGuard(loop: true, direction), characters);
        // 3.49 s of 3.5 is held back at the first point, and 0.02 s on is held there in the next pass.
        playback.Advance(3.49f);
        GuardAt(characters, SwungRound);

        var frame = playback.Advance(0.02f)!.Value;

        Near(new Vector3(5f, 3f, 6f), frame.Position, 1e-4f);
        Assert.Equal(CarriedRoll, MathF.Abs(frame.Roll) / Deg, 0.05f);
    }

    [Fact]
    public void APingPongShotTurnsRoundAtItsStartWithoutLosingItsUp()
    {
        var characters = GuardAtTheOrigin();
        var playback = new TrackPlayback(PastGuard(3f, loop: true, PlaybackDirection.PingPong), characters);
        // Out and back is 4 s: 3.99 s is in the hold back at the first point, and 0.02 s on is in the next cycle's.
        playback.Advance(3.99f);
        GuardAt(characters, SwungRound);

        var frame = playback.Advance(0.02f)!.Value;

        Assert.Equal(0.01, playback.ShotTime, 1e-5);
        Assert.Equal(CarriedRoll, MathF.Abs(frame.Roll) / Deg, 0.05f);
    }

    [Theory]
    // On to the far end, from there back to the first point, and round to the start from the end as a repeat does.
    [InlineData(0.1, 1.9, -1f)]
    [InlineData(1.9, 0.1, 1f)]
    [InlineData(1.99, 0.01, 1f)]
    public void AJumpInAWatchShotLandsUpright(double from, double to, float side)
    {
        var playback = new TrackPlayback(PastGuard(3f), GuardAtTheOrigin());
        playback.At(from, from, 0.02f);

        var frame = playback.At(to, to, 0.02f)!.Value;

        Near(UprightPastGuard(side), frame.Up, 1e-4f);
    }

    [Theory]
    // A frame on, held, and on by the 0.1 s frame before, as a timeline a frame behind moves.
    [InlineData(PlaybackDirection.Forward, 0.2, 0.22)]
    [InlineData(PlaybackDirection.Forward, 0.2, 0.2)]
    [InlineData(PlaybackDirection.Forward, 0.2, 0.3)]
    // Ping-pong goes round to its start without a cut: held in the first point's hold, and on from the end of its 4 s.
    [InlineData(PlaybackDirection.PingPong, 0.2, 0.2)]
    [InlineData(PlaybackDirection.PingPong, 3.99, 0.01)]
    public void AShotPutWhereItWasGoingKeepsItsUp(PlaybackDirection direction, double from, double to)
    {
        var characters = GuardAtTheOrigin();
        var playback = new TrackPlayback(PastGuard(3f, direction: direction), characters);
        playback.At(from, from, 0.1f);
        GuardAt(characters, SwungRound);

        var frame = playback.At(to, to, 0.02f)!.Value;

        Assert.Equal(CarriedRoll, MathF.Abs(frame.Roll) / Deg, 0.05f);
    }
}
