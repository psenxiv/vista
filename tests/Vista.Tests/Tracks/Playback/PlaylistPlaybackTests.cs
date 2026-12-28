using System.Numerics;
using Vista.Core.Tracks;
using Vista.Core.Tracks.Aiming;
using Vista.Core.Tracks.Playback;
using Xunit;
using static Vista.Tests.Fixtures;
using static Vista.Tests.Tracks.Playback.PlaybackFixtures;

namespace Vista.Tests.Tracks.Playback;

public class PlaylistPlaybackTests
{
    [Fact]
    public void AnEmptyPlaylistIsRefused() => Assert.Throws<ArgumentException>(() => new PlaylistPlayback([]));

    [Fact]
    public void EntriesPlayInTurnCarryingTimeOver()
    {
        var items = new[] { Item(StraightTrack()), Item(StraightTrack()) };
        var playback = new PlaylistPlayback(items);

        playback.Advance(12f);

        Assert.Equal(1, playback.Index);
        Assert.Equal(items[1].EntryId, playback.EntryId);
        Assert.Equal(2.0, playback.ShotTime, 4);
        Assert.False(playback.IsFinished);
    }

    [Fact]
    public void ALongFramePassesThroughShortEntries()
    {
        var playback = new PlaylistPlayback([Item(StraightTrack()), Item(Snap(50f, 1f)), Item(StraightTrack())]);
        playback.Advance(12f);

        Assert.Equal(2, playback.Index);
        Assert.Equal(1.0, playback.ShotTime, 4);
    }

    [Fact]
    public void TheLastFrameHoldsAtTheEnd()
    {
        var playback = new PlaylistPlayback([Item(StraightTrack()), Item(StraightTrack())]);
        var atEnd = playback.Advance(25f);

        Assert.True(playback.IsFinished);
        Assert.Equal(1, playback.Index);
        Assert.Equal(10.0, playback.ShotTime, 4);
        Assert.Equal(atEnd, playback.Advance(5f));
    }

    [Fact]
    public void ALoopCountPlaysTheTrackThatManyTimes()
    {
        var playback = new PlaylistPlayback([Item(StraightTrack(), 3), Item(StraightTrack())]);
        playback.Advance(25f);
        Assert.Equal(0, playback.Index);
        Assert.Equal(5.0, playback.ShotTime, 4);

        playback.Advance(10f);
        Assert.Equal(1, playback.Index);
        Assert.Equal(5.0, playback.ShotTime, 4);
    }

    [Fact]
    public void APingPongLoopIsOneRoundTrip()
    {
        var playback = new PlaylistPlayback([
            Item(StraightTrack(direction: PlaybackDirection.PingPong), 1),
            Item(StraightTrack()),
        ]);
        playback.Advance(15f);
        Assert.Equal(0, playback.Index);
        Assert.Equal(5.0, playback.ShotTime, 4);

        playback.Advance(10f);
        Assert.Equal(1, playback.Index);
        Assert.Equal(5.0, playback.ShotTime, 4);
    }

    [Fact]
    public void ALoopingTrackWithNoCountHoldsThePlaylist()
    {
        var playback = new PlaylistPlayback([Item(StraightTrack(loop: true)), Item(StraightTrack())]);
        playback.Advance(1003f);

        Assert.Equal(0, playback.Index);
        Assert.Equal(3.0, playback.ShotTime, 3);
        Assert.False(playback.IsFinished);
    }

    [Fact]
    public void ACountOverridesTheTracksLoop()
    {
        var playback = new PlaylistPlayback([Item(StraightTrack(loop: true), 1), Item(StraightTrack())]);
        playback.Advance(12f);

        Assert.Equal(1, playback.Index);
        Assert.Equal(2.0, playback.ShotTime, 4);
    }

    [Fact]
    public void ALoopCountBelowOneActsAsOne()
    {
        var playback = new PlaylistPlayback([Item(StraightTrack(loop: true), 0), Item(StraightTrack())]);
        playback.Advance(12f);

        Assert.Equal(1, playback.Index);
        Assert.Equal(2.0, playback.ShotTime, 4);
    }

    [Fact]
    public void AZeroLengthEntryIsShownForOneFrame()
    {
        var playback = new PlaylistPlayback([Item(StraightTrack()), Item(Snap(50f, 0f)), Item(StraightTrack())]);

        var reached = playback.Advance(10f);
        Assert.Equal(1, playback.Index);
        Assert.Equal(50f, reached!.Value.Position.X, 4);

        playback.Advance(0.5f);
        Assert.Equal(2, playback.Index);
        Assert.Equal(0.5, playback.ShotTime, 4);
    }

    [Fact]
    public void AZeroLengthFirstEntryIsShownBeforeMovingOn()
    {
        var playback = new PlaylistPlayback([Item(Snap(50f, 0f)), Item(StraightTrack())]);

        var shown = playback.Advance(0.016f);
        Assert.Equal(0, playback.Index);
        Assert.Equal(50f, shown!.Value.Position.X, 4);

        playback.Advance(0.5f);
        Assert.Equal(1, playback.Index);
        Assert.Equal(0.5, playback.ShotTime, 4);

        playback.Restart();
        var shownAgain = playback.Advance(0.016f);
        Assert.Equal(0, playback.Index);
        Assert.Equal(50f, shownAgain!.Value.Position.X, 4);
    }

    [Fact]
    public void ASnapPointHoldsForItsHoldThenMovesOn()
    {
        var playback = new PlaylistPlayback([Item(Snap(50f, 3f)), Item(StraightTrack())]);

        var held = playback.Advance(2f);
        Assert.Equal(0, playback.Index);
        Assert.Equal(50f, held!.Value.Position.X, 4);

        playback.Advance(2f);
        Assert.Equal(1, playback.Index);
        Assert.Equal(1.0, playback.ShotTime, 4);
    }

    [Fact]
    public void ALoopingSnapPointHoldsThePlaylist()
    {
        var playback = new PlaylistPlayback([Item(Snap(50f, 0f, loop: true)), Item(StraightTrack())]);
        playback.Advance(100f);
        Assert.Equal(0, playback.Index);
        Assert.False(playback.IsFinished);
    }

    [Fact]
    public void SeekingAFinishedPlaylistBackUnfinishesIt()
    {
        var playback = new PlaylistPlayback([Item(StraightTrack()), Item(StraightTrack())]);
        playback.Advance(25f);

        // Two 10 s entries: 13 s through is 3 s into the second.
        playback.SeekPlaylist(13.0);

        Assert.False(playback.IsFinished);
        Assert.Equal(1, playback.Index);
        Assert.Equal(3.0, playback.ShotTime, 4);
    }

    [Fact]
    public void RestartGoesBackToTheFirstEntry()
    {
        var playback = new PlaylistPlayback([Item(StraightTrack()), Item(StraightTrack())]);
        playback.Advance(25f);

        playback.Restart();

        Assert.Equal(0, playback.Index);
        Assert.Equal(0.0, playback.ShotTime);
        Assert.False(playback.IsFinished);
        Assert.Equal(10.0, playback.ShotLength, 4);
    }

    [Fact]
    public void ALoopingPlaylistWrapsToTheFirstEntryCarryingTimeOver()
    {
        var items = new[] { Item(StraightTrack()), Item(StraightTrack()) };
        var playback = new PlaylistPlayback(items, loops: true);

        playback.Advance(23f);

        Assert.Equal(0, playback.Index);
        Assert.Equal(3.0, playback.ShotTime, 4);
        Assert.False(playback.IsFinished);
    }

    [Fact]
    public void ALoopingPlaylistWrapsAtMostOncePerAdvance()
    {
        var playback = new PlaylistPlayback([Item(StraightTrack()), Item(StraightTrack())], loops: true);

        playback.Advance(45f);

        Assert.Equal(0, playback.Index);
        Assert.Equal(0.0, playback.ShotTime, 4);
        Assert.False(playback.IsFinished);
    }

    [Fact]
    public void AnEntryThatHoldsThePlaylistStillHoldsWhenItLoops()
    {
        var playback = new PlaylistPlayback([Item(StraightTrack()), Item(StraightTrack(loop: true))], loops: true);

        playback.Advance(100f);

        Assert.Equal(1, playback.Index);
        Assert.False(playback.IsFinished);
    }

    [Fact]
    public void ALoopingPlaylistOfZeroLengthEntriesShowsOneEntryPerAdvance()
    {
        var playback = new PlaylistPlayback([Item(Snap(0f, 0f)), Item(Snap(5f, 0f))], loops: true);

        playback.Advance(0.1f);
        var first = playback.Index;
        playback.Advance(0.1f);
        var second = playback.Index;
        playback.Advance(0.1f);

        Assert.Equal(0, first);
        Assert.Equal(1, second);
        Assert.Equal(0, playback.Index);
        Assert.False(playback.IsFinished);
    }

    [Fact]
    public void RestartAfterASeekToAPassEndGoesBackToTheStart()
    {
        var playback = new PlaylistPlayback([Item(StraightTrack(loop: true)), Item(StraightTrack())]);
        playback.Advance(3f);
        // An entry looping for good is one 10 s pass long; seeking past it lands on that pass's end.
        playback.SeekPlaylist(99.0);

        playback.Restart();

        Assert.Equal(0, playback.Index);
        Assert.Equal(0.0, playback.ShotTime);
    }

    [Fact]
    public void AZeroLengthLoopingEntryStaysAtZeroAfterASeek()
    {
        var playback = new PlaylistPlayback([Item(Snap(0f, 0f, loop: true)), Item(StraightTrack())]);

        // No length: every seek clamps to 0 and there's no pass end to sit on.
        playback.SeekPlaylist(5.0);
        playback.Advance(0.5f);
        playback.Advance(0.5f);

        Assert.Equal(0, playback.Index);
        Assert.Equal(0.0, playback.ShotTime);
        Assert.False(playback.IsFinished);
    }

    [Fact]
    public void ThePlaylistTimeRunsThroughEveryPassAndEntry()
    {
        var playback = new PlaylistPlayback([Item(StraightTrack(), 3), Item(StraightTrack())]);

        // Segments of 10 * 3 = 30 s at 0 and 10 s at 30. Clock 23 is 3 s into pass 2 of entry 0.
        playback.Advance(23f);
        AssertPosition(new PlaylistPosition(0, 2, 3.0), playback.Position, 1e-4);
        Assert.Equal(23.0, playback.PlaylistTime, 4);

        // 9 s on: 32 is entry 1 at 2 s.
        playback.Advance(9f);
        AssertPosition(new PlaylistPosition(1, 0, 2.0), playback.Position, 1e-4);
        Assert.Equal(32.0, playback.PlaylistTime, 4);

        // Finished, the head sits at the end: 40.
        playback.Advance(20f);
        Assert.True(playback.IsFinished);
        AssertPosition(new PlaylistPosition(1, 0, 10.0), playback.Position, 1e-4);
        Assert.Equal(40.0, playback.PlaylistTime, 4);
    }

    [Fact]
    public void ThePlaylistTimeRunsForwardWhicheverWayTheTrackRuns()
    {
        var playback = new PlaylistPlayback([Item(StraightTrack(direction: PlaybackDirection.Reverse))]);

        // 3 s in, a Reverse track is at shot time 10 - 3 = 7, but 3 s through the playlist.
        playback.Advance(3f);

        Assert.Equal(7.0, playback.ShotTime, 4);
        Assert.Equal(3.0, playback.PlaylistTime, 4);
    }

    [Fact]
    public void ALoopingPlaylistsTimeWrapsToTheStart()
    {
        var playback = new PlaylistPlayback([Item(StraightTrack()), Item(StraightTrack())], loops: true);

        // 23 s round a 20 s playlist is 3 s.
        playback.Advance(23f);

        Assert.Equal(3.0, playback.PlaylistTime, 4);
    }

    [Fact]
    public void ThePlaylistTimeGoesRoundAnEntryLoopingForever()
    {
        var playback = new PlaylistPlayback([
            Item(StraightTrack()),
            Item(StraightTrack(loop: true)),
            Item(StraightTrack()),
        ]);

        // The forever entry's segment is 10 to 20. Clock 45 is 35 s into it: 5 s into a pass, so 15.
        playback.Advance(45f);

        Assert.Equal(1, playback.Index);
        AssertPosition(new PlaylistPosition(1, 0, 5.0), playback.Position, 1e-4);
        Assert.Equal(15.0, playback.PlaylistTime, 4);
    }

    [Fact]
    public void SeekingByPlaylistTimeCutsToTheEntryPassAndTimeThere()
    {
        var playback = new PlaylistPlayback([Item(StraightTrack()), Item(StraightTrack(), 2), Item(StraightTrack())]);

        // Segments at 0, 10 (two 10 s passes) and 30. 25 is 15 s into entry 1: pass 1 at 5 s.
        playback.SeekPlaylist(25.0);
        AssertPosition(new PlaylistPosition(1, 1, 5.0), playback.Position, 1e-4);
        Assert.Equal(5.0, playback.ShotTime, 4);

        // 1 s on plays on from there: 26.
        playback.Advance(1f);
        Assert.Equal(26.0, playback.PlaylistTime, 4);

        // 10 s more is 36: pass 1 ended at 30, so entry 2 at 6 s.
        playback.Advance(10f);
        Assert.Equal(2, playback.Index);
        Assert.Equal(6.0, playback.ShotTime, 4);

        // Back to entry 0.
        playback.SeekPlaylist(4.0);
        Assert.Equal(0, playback.Index);
        Assert.Equal(4.0, playback.ShotTime, 4);
    }

    [Fact]
    public void SeekingToAnEntrysEndLandsInTheNextSegment()
    {
        var playback = new PlaylistPlayback([Item(StraightTrack()), Item(StraightTrack())]);

        // 10 is entry 0's end and entry 1's start.
        playback.SeekPlaylist(10.0);
        playback.Advance(0f);

        Assert.Equal(1, playback.Index);
        Assert.Equal(0.0, playback.ShotTime, 4);
        Assert.False(playback.IsFinished);
    }

    [Fact]
    public void SeekingByPlaylistTimeIntoAPingPongPassFindsItsReturn()
    {
        var playback = new PlaylistPlayback([Item(StraightTrack(direction: PlaybackDirection.PingPong), 2)]);

        // Passes of 2 * 10 = 20 s. 35 is pass 1 at 15, on the return: shot time 20 - 15 = 5.
        playback.SeekPlaylist(35.0);

        AssertPosition(new PlaylistPosition(0, 1, 15.0), playback.Position, 1e-4);
        Assert.Equal(5.0, playback.ShotTime, 4);
    }

    [Fact]
    public void SeekingToTheVeryEndHoldsTheLastFrame()
    {
        var playback = new PlaylistPlayback([Item(StraightTrack()), Item(StraightTrack())]);
        playback.Advance(3f);

        // The playlist is 20 s: its end is entry 1's last frame, and playback has finished.
        playback.SeekPlaylist(20.0);
        Assert.True(playback.IsFinished);
        playback.Advance(1f);

        Assert.Equal(1, playback.Index);
        Assert.Equal(10.0, playback.ShotTime, 4);
        Assert.Equal(20.0, playback.PlaylistTime, 4);
    }

    [Fact]
    public void SeekingToTheEndOfALoopingPlaylistHoldsThereThenWraps()
    {
        var playback = new PlaylistPlayback([Item(StraightTrack()), Item(StraightTrack())], loops: true);

        playback.SeekPlaylist(20.0);
        playback.Advance(0f);
        Assert.Equal(1, playback.Index);
        Assert.Equal(10.0, playback.ShotTime, 4);
        Assert.False(playback.IsFinished);

        // 1 s on: wraps to entry 0 at 1 s.
        playback.Advance(1f);
        Assert.Equal(0, playback.Index);
        Assert.Equal(1.0, playback.PlaylistTime, 4);
    }

    [Fact]
    public void SeekingToTheEndOfAnEntryLoopingForeverHoldsItsLastFrameThenLoopsIt()
    {
        var playback = new PlaylistPlayback([
            Item(StraightTrack()),
            Item(StraightTrack(loop: true)),
            Item(StraightTrack()),
        ]);

        // The timeline ends at 20 with the forever entry; past the end is its end too.
        playback.SeekPlaylist(99.0);
        playback.Advance(0f);
        Assert.Equal(1, playback.Index);
        Assert.Equal(10.0, playback.ShotTime, 4);
        Assert.Equal(20.0, playback.PlaylistTime, 4);
        Assert.False(playback.IsFinished);

        // 2 s on: its next pass at 2 s, so 12 through the playlist.
        playback.Advance(2f);
        Assert.Equal(1, playback.Index);
        Assert.Equal(2.0, playback.ShotTime, 4);
        Assert.Equal(12.0, playback.PlaylistTime, 4);
    }

    // The same entry and pass, and the time within the tolerance.
    private static void AssertPosition(PlaylistPosition expected, PlaylistPosition actual, double tolerance)
    {
        Assert.Equal(expected.Index, actual.Index);
        Assert.Equal(expected.Pass, actual.Pass);
        Assert.Equal(expected.Time, actual.Time, tolerance);
    }

    // A single point at the origin, held 1 s, watching Guard with heavy smoothing.
    private static Track Watch() => WatchingGuard(smoothing: 1f, hold: 1f);

    [Fact]
    public void ACutOrASeekStartsTheSmoothingAfresh()
    {
        var characters = GuardAt(0f);
        var playback = new PlaylistPlayback([Item(Watch()), Item(Watch())], targets: characters);
        AimsAt(new Vector3(0f, 0f, -10f), playback.Advance(0.1f)!.Value, 3);

        GuardAt(characters, 10f);
        playback.Advance(0.5f);

        var cut = playback.Advance(0.5f)!.Value;
        Assert.Equal(1, playback.Index);
        AimsAt(new Vector3(10f, 0f, -10f), cut, 3);

        GuardAt(characters, 10f);
        playback.SeekPlaylist(0.2);
        AimsAt(new Vector3(10f, 0f, -10f), playback.Advance(0.01f)!.Value, 3);
    }

    [Fact]
    public void AWrapStartsTheSmoothingAfresh()
    {
        var characters = GuardAt(0f);
        var playback = new PlaylistPlayback([Item(Watch())], loops: true, targets: characters);
        AimsAt(new Vector3(0f, 0f, -10f), playback.Advance(0.1f)!.Value, 3);

        GuardAt(characters, 10f);
        var wrapped = playback.Advance(1f)!.Value;

        Assert.Equal(0, playback.Index);
        Assert.Equal(0.1, playback.ShotTime, 4);
        AimsAt(new Vector3(10f, 0f, -10f), wrapped, 3);
    }

    [Fact]
    public void AZeroLengthEntryStartsTheSmoothingAfresh()
    {
        var characters = GuardAt(0f);
        var zero = WatchingGuard(smoothing: 1f);
        var playback = new PlaylistPlayback([Item(Watch()), Item(zero), Item(Watch())], targets: characters);
        AimsAt(new Vector3(0f, 0f, -10f), playback.Advance(0.1f)!.Value, 3);

        GuardAt(characters, 10f);
        var cut = playback.Advance(1f)!.Value;

        Assert.Equal(1, playback.Index);
        AimsAt(new Vector3(10f, 0f, -10f), cut, 3);
    }

    [Fact]
    public void ThePositionCountsWholePassesAndTheTimeIntoThisOne()
    {
        // A 2 s entry played three times: 3.5 s in is the second pass (from 0, pass 1), 1.5 s into it.
        var playback = new PlaylistPlayback([Item(OneLeg(2f), 3)]);

        playback.Advance(3.5f);

        Assert.Equal(new PlaylistPosition(0, 1, 1.5), playback.Position);
    }

    [Fact]
    public void AnEntryHeldAtTheEndKeepsSwaying()
    {
        var held = Handheld(Snap(50f, 1f));
        var evaluator = new TrackEvaluator(held);
        var playback = new PlaylistPlayback([Item(StraightTrack()), Item(held)]);

        playback.Advance(10f);
        playback.Advance(1.5f);
        Assert.True(playback.IsFinished);
        var first = playback.Advance(0.5f);
        var second = playback.Advance(0.5f);

        // The cut at 10 s starts the held entry's sway at 0; it runs 1.5, then 2, then 2.5 while the shot sits at its 1 s end.
        Assert.Equal(1, playback.Index);
        Assert.Equal(1.0, playback.ShotTime, 1e-9);
        Assert.NotEqual(first, second);
        Assert.Equal(Swayed(held, evaluator, 1.0, 2.0), first);
        Assert.Equal(Swayed(held, evaluator, 1.0, 2.5), second);
    }

    [Fact]
    public void ACutCarriesTheLeftoverTimeIntoTheSway()
    {
        var track = Handheld(StraightTrack());
        var playback = new PlaylistPlayback([Item(StraightTrack()), Item(track)]);

        var frame = playback.Advance(10.5f);

        // The first entry is 10 s, so the cut carries 0.5 s into the second: shot time 0.5, and the sway at 0.5, as a seek there gives.
        Assert.Equal(1, playback.Index);
        Assert.Equal(0.5, playback.ShotTime, 1e-9);
        Assert.Equal(Swayed(track, new TrackEvaluator(track), 0.5, 0.5), frame);
    }

    [Fact]
    public void ASeekSwaysFromTheEntrysClock()
    {
        var track = Handheld(StraightTrack(direction: PlaybackDirection.Reverse));
        var playback = new PlaylistPlayback([Item(track)]);

        playback.SeekPlaylist(4.0);
        var frame = playback.Advance(0.5f);

        // Reverse: 4.5 s into the entry is shot time 10 − 4.5 = 5.5, and the sway at 4.5.
        Assert.Equal(5.5, playback.ShotTime, 1e-6);
        Assert.Equal(Swayed(track, new TrackEvaluator(track), 5.5, 4.5), frame);
    }

    [Fact]
    public void AnEntryPlayedTwiceStepsThroughBothPasses()
    {
        var track = Walking(StraightTrack());
        var evaluator = new TrackEvaluator(track);
        var playback = new PlaylistPlayback([Item(track, loops: 2)]);

        var frame = playback.Advance(13.25f);

        // Two 10 s passes: 13.25 s in is 3.25 s into the second at 1 step a second, not the end held for 3.25 s
        // at 3 steps a second, which would be 6.5 steps further on.
        Assert.Equal(3.25, playback.ShotTime, 1e-9);
        Assert.Equal(Swayed(track, evaluator, 3.25, 13.25, 2.0), frame);
        Assert.NotEqual(Swayed(track, evaluator, 3.25, 13.25), frame);
    }

    [Fact]
    public void ARestartedPlaylistSwaysAsItsFirstTake()
    {
        var playback = new PlaylistPlayback([Item(Handheld(StraightTrack())), Item(Handheld(Snap(50f, 1f)))]);
        var steps = new[] { 0.3f, 4f, 6.1f, 0.016f, 2f };
        var take = steps.Select(playback.Advance).ToArray();

        playback.Restart();

        Assert.Equal(take, steps.Select(playback.Advance).ToArray());
    }

    [Fact]
    public void AnEntryHeldAtTheEndWalksOnAtItsEndsPace()
    {
        var track = Walking(StraightTrack());
        var evaluator = new TrackEvaluator(track);
        var playback = new PlaylistPlayback([Item(track)]);

        var frame = playback.Advance(12.25f);

        // Played once, the 10 s entry holds its end and steps on at its end's 3 a second (26.25 steps),
        // rather than starting the walk round again at 1 a second (21.75).
        Assert.True(playback.IsFinished);
        Assert.Equal(Swayed(track, evaluator, 10.0, 12.25), frame);
        Assert.NotEqual(Swayed(track, evaluator, 10.0, 12.25, double.PositiveInfinity), frame);
    }

    [Fact]
    public void AnEntryLoopingForeverKeepsStepping()
    {
        var track = Walking(StraightTrack(loop: true));
        var evaluator = new TrackEvaluator(track);
        var playback = new PlaylistPlayback([Item(track)]);

        var frame = playback.Advance(11.25f);

        // 11.25 s into a 10 s loop the stride has run the whole loop and 1.25 s of the next at 1 step a second,
        // not held the end at 3 steps a second, which would be 2.5 steps further on.
        Assert.Equal(1.25, playback.ShotTime, 1e-9);
        Assert.Equal(Swayed(track, evaluator, 1.25, 11.25, double.PositiveInfinity), frame);
        Assert.NotEqual(Swayed(track, evaluator, 1.25, 11.25), frame);
    }

    [Fact]
    public void TheAimEasesTowardAMovedCharacterByTheFrameTime()
    {
        var characters = GuardAt(0f);
        var playback = new PlaylistPlayback([Item(Watch())], targets: characters);
        playback.Advance(0.1f);

        GuardAt(characters, 10f);
        var frame = playback.Advance(0.5f)!.Value;

        // Smoothing 1 is a 0.5 s time constant, so 0.5 s moves the aim 1 − e⁻¹ = 0.63212 of the 10 yalms to Guard.
        AimsAt(new Vector3(6.3212f, 0f, -10f), frame, 3);
    }

    [Theory]
    [InlineData(PlaybackDirection.Forward, 1f)]
    [InlineData(PlaybackDirection.Reverse, -1f)]
    public void ARepeatedWatchEntryStartsEachPassUpright(PlaybackDirection direction, float firstSide)
    {
        var characters = new NearbyCharacters();
        GuardAt(characters, Vector3.Zero);
        var playback = new PlaylistPlayback([Item(PastGuard(3f, direction: direction), 2)], targets: characters);
        Near(UprightPastGuard(firstSide), playback.Advance(0.02f)!.Value.Up, 1e-4f);

        // Two 2 s passes: 1.99 s is in the hold at the far end, and 0.02 s on is held at the second pass's first point.
        Near(UprightPastGuard(-firstSide), playback.Advance(1.97f)!.Value.Up, 1e-4f);
        var repeated = playback.Advance(0.02f)!.Value;

        AssertPosition(new PlaylistPosition(0, 1, 0.01), playback.Position, 1e-5);
        Assert.Equal(5f * firstSide, repeated.Position.X, 1e-4f);
        Near(UprightPastGuard(firstSide), repeated.Up, 1e-4f);
    }

    [Theory]
    [InlineData(PlaybackDirection.Forward)]
    [InlineData(PlaybackDirection.Reverse)]
    public void ARepeatedStandingWatchEntryTurnsWithACharacterPassingOverhead(PlaybackDirection direction)
    {
        var characters = new NearbyCharacters();
        GuardAt(characters, Overhead.Before);
        var track = TrackEditing.SetDirection(WatchingGuard(hold: 1f), direction);
        var playback = new PlaylistPlayback([Item(track, 2)], targets: characters);
        playback.Advance(0.99f);
        GuardAt(characters, Overhead.After);

        var frame = playback.Advance(0.02f)!.Value;

        AssertPosition(new PlaylistPosition(0, 1, 0.01), playback.Position, 1e-5);
        Near(CarriedOverhead, frame.Up, 1e-4f);
    }

    [Theory]
    [InlineData(PlaybackDirection.Forward)]
    [InlineData(PlaybackDirection.Reverse)]
    public void ARepeatedClosedWatchPathKeepsItsUp(PlaybackDirection direction)
    {
        var characters = new NearbyCharacters();
        GuardAt(characters, Vector3.Zero);
        var playback = new PlaylistPlayback(
            [Item(ThereAndBackPastGuard(direction: direction), 2)],
            targets: characters
        );
        // 3.49 s of 3.5 is held back at the first point, and 0.02 s on is held there in the next pass.
        playback.Advance(3.49f);
        GuardAt(characters, SwungRound);

        var frame = playback.Advance(0.02f)!.Value;

        AssertPosition(new PlaylistPosition(0, 1, 0.01), playback.Position, 1e-5);
        Assert.Equal(CarriedRoll, MathF.Abs(frame.Roll) / Deg, 0.05f);
    }

    [Fact]
    public void ARepeatAfterSeekingToAPassesEndStartsUpright()
    {
        var characters = new NearbyCharacters();
        GuardAt(characters, Vector3.Zero);
        var playback = new PlaylistPlayback([Item(PastGuard(3f, loop: true))], targets: characters);

        // The end of the one pass of an entry looping for ever, shown held there before time moves on.
        playback.SeekPlaylist(99.0);
        Near(UprightPastGuard(-1f), playback.Advance(0f)!.Value.Up, 1e-4f);

        Near(UprightPastGuard(1f), playback.Advance(0.02f)!.Value.Up, 1e-4f);
    }

    [Fact]
    public void ARepeatThatCutsKeepsTheWatchedCharactersSmoothing()
    {
        var characters = new NearbyCharacters();
        GuardAt(characters, Vector3.Zero);
        var playback = new PlaylistPlayback([Item(PastGuard(0f) with { Smoothing = 1f }, 2)], targets: characters);
        // 1.6 s is in the hold at the far end; 0.5 s on is 0.1 s into the second 2 s pass, cut back to the first point.
        Near(new Vector3(-5f, 0f, 6f), playback.Advance(1.6f)!.Value.Position, 1e-4f);
        GuardAt(characters, new Vector3(0f, 0f, -10f));

        var repeated = playback.Advance(0.5f)!.Value;

        AssertPosition(new PlaylistPosition(0, 1, 0.1), playback.Position, 1e-5);
        Near(new Vector3(5f, 0f, 6f), repeated.Position, 1e-4f);
        // Smoothing 1 is a 0.5 s time constant, so 0.5 s moves the aim 1 − e⁻¹ = 0.63212 of the 10 yalms to Guard.
        AimsAt(new Vector3(0f, 0f, -6.3212f), repeated, 3);
    }
}
