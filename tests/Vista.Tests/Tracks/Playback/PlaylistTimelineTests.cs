using CsCheck;
using Vista.Core.Scenes;
using Vista.Core.Session;
using Vista.Core.Tracks;
using Vista.Core.Tracks.Aiming;
using Vista.Core.Tracks.Playback;
using Xunit;
using static Vista.Tests.Fixtures;
using static Vista.Tests.Tracks.Playback.PlaybackFixtures;

namespace Vista.Tests.Tracks.Playback;

public class PlaylistTimelineTests
{
    private const double Tolerance = 1e-4;

    // Entries of 5 s once, 2 s three times, 4 s looping forever, then 3 s.
    private static PlaylistTimeline Example(bool loops = false) =>
        new PlaylistPlayback(
            [Item(OneLeg(5f)), Item(OneLeg(2f), 3), Item(OneLeg(4f, loop: true)), Item(OneLeg(3f))],
            loops
        ).Timeline;

    [Fact]
    public void EachEntryIsItsLengthTimesItsRepeatsAndAForeverLoopEndsTheTimeline()
    {
        var timeline = Example();

        // Starts 0, 0 + 5 = 5 and 5 + 2 * 3 = 11; the forever entry is one 4 s pass, so the total is 15 and the 3 s entry after it is left out.
        Assert.Equal([0, 1, 2], timeline.Segments.Select(s => s.Index));
        Assert.Equal([0.0, 5.0, 11.0], timeline.Segments.Select(s => s.Start), (a, b) => Math.Abs(a - b) <= Tolerance);
        Assert.Equal(
            [5.0, 2.0, 4.0],
            timeline.Segments.Select(s => s.PassLength),
            (a, b) => Math.Abs(a - b) <= Tolerance
        );
        Assert.Equal([1, 3, 1], timeline.Segments.Select(s => s.Passes));
        Assert.Equal([false, false, true], timeline.Segments.Select(s => s.LoopsForever));
        Assert.Equal(6.0, timeline.Segments[1].Length, Tolerance);
        Assert.Equal(11.0, timeline.Segments[1].End, Tolerance);
        Assert.Equal(15.0, timeline.Total, Tolerance);
    }

    [Fact]
    public void SegmentsCarryTheirEntryIds()
    {
        PlaylistItem[] items = [Item(OneLeg(5f)), Item(OneLeg(2f))];
        var timeline = new PlaylistPlayback(items).Timeline;

        Assert.Equal(items.Select(i => i.EntryId), timeline.Segments.Select(s => s.EntryId));
    }

    [Fact]
    public void ACountOnALoopingTrackPlaysThatManyPassesAndTheTimelineGoesOn()
    {
        var timeline = new PlaylistPlayback([Item(OneLeg(4f, loop: true), 2), Item(OneLeg(3f))]).Timeline;

        // 4 s twice is 8 s, then the 3 s entry: 11 s.
        Assert.False(timeline.Segments[0].LoopsForever);
        Assert.Equal(2, timeline.Segments.Count);
        Assert.Equal(11.0, timeline.Total, Tolerance);
    }

    [Fact]
    public void APingPongPassIsTheRoundTrip()
    {
        var timeline = new PlaylistPlayback([Item(StraightTrack(direction: PlaybackDirection.PingPong), 2)]).Timeline;

        // The 10 s track there and back is a 20 s pass; twice is 40 s.
        Assert.Equal(20.0, timeline.Segments[0].PassLength, Tolerance);
        Assert.Equal(40.0, timeline.Total, Tolerance);
    }

    [Theory]
    // 8 is 3 s into the 2 s entry starting at 5: its second pass (1), 1 s in.
    [InlineData(8.0, 1, 1, 1.0)]
    // An entry's end is the next one's start; a pass's end is the next pass's start.
    [InlineData(5.0, 1, 0, 0.0)]
    [InlineData(7.0, 1, 1, 0.0)]
    [InlineData(11.0, 2, 0, 0.0)]
    [InlineData(2.5, 0, 0, 2.5)]
    [InlineData(10.5, 1, 2, 1.5)]
    // Before the start is the start; the very end and past it are the forever entry's end.
    [InlineData(-1.0, 0, 0, 0.0)]
    [InlineData(15.0, 2, 0, 4.0)]
    [InlineData(99.0, 2, 0, 4.0)]
    [InlineData(double.NaN, 0, 0, 0.0)]
    public void APlaylistTimeIsAnEntryPassAndTime(double time, int index, int pass, double into)
    {
        var at = Example().At(time);

        Assert.Equal(index, at.Index);
        Assert.Equal(pass, at.Pass);
        Assert.Equal(into, at.Time, Tolerance);
    }

    [Fact]
    public void TheEndOfAPlaylistWithRepeatsIsItsLastPassesEnd()
    {
        var timeline = new PlaylistPlayback([Item(OneLeg(5f)), Item(OneLeg(2f), 3)]).Timeline;

        // Total 5 + 6 = 11: the last entry's third pass (2), all 2 s of it.
        var end = timeline.At(11.0);

        Assert.Equal(1, end.Index);
        Assert.Equal(2, end.Pass);
        Assert.Equal(2.0, end.Time, Tolerance);
    }

    [Fact]
    public void AnEntryPassAndTimeIsAPlaylistTime()
    {
        // Start 5, then two 2 s passes and 1.5 s: 10.5.
        Assert.Equal(10.5, Example().TimeOf(new PlaylistPosition(1, 2, 1.5)), Tolerance);
    }

    [Fact]
    public void AZeroLengthEntryIsOnlyLandedOnAtTheVeryEnd()
    {
        // A lone point with no hold runs for no time.
        var zero = TrackEditing.Append(TrackEditing.Empty(), Point(0f));

        var between = new PlaylistPlayback([Item(OneLeg(5f)), Item(zero), Item(OneLeg(2f))]).Timeline;
        var last = new PlaylistPlayback([Item(OneLeg(5f)), Item(zero)]).Timeline;

        // Its segment is empty at 5, so 5 is the 2 s entry's start; ending the playlist, it's the very end.
        Assert.Equal(new PlaylistPosition(2, 0, 0.0), between.At(between.Segments[1].Start));
        Assert.Equal(new PlaylistPosition(1, 0, 0.0), last.At(last.Total));
    }

    /// <summary>The timeline Live plays for <paramref name="scene"/>'s playlist.</summary>
    private static PlaylistTimeline LiveTimeline(Scene scene)
    {
        var state = new SessionState();
        state.LoadScene(scene);
        return new PlaylistPlayback(
            state.PlaylistItems(PlaylistEditing.Selected(scene)),
            PlaylistEditing.Selected(scene).Loops
        ).Timeline;
    }

    [Fact]
    [Trait("Category", "Property")]
    public void APlaylistTimeRoundTripsThroughItsEntryPassAndTime()
    {
        Gen.Select(AnyPlaylistScene, Gen.Double[0.0, 1.0])
            .Sample(
                (scene, share) =>
                {
                    var timeline = LiveTimeline(scene);
                    var time = share * timeline.Total;

                    var at = timeline.At(time);
                    var segment = timeline.Segments[at.Index];

                    Assert.InRange(at.Pass, 0, segment.Passes - 1);
                    Assert.InRange(at.Time, 0.0, segment.PassLength);
                    Assert.Equal(time, timeline.TimeOf(at), 1e-9);
                },
                print: Kept<(Scene Scene, double Share)>(x => $"{SceneJson.Write(x.Scene)}\nShare: {x.Share}")
            );
    }

    [Fact]
    [Trait("Category", "Property")]
    public void AnEntryPassAndTimeRoundTripsThroughItsPlaylistTime()
    {
        Gen.Select(AnyPlaylistScene, Gen.Int[0, 4], Gen.Int[0, 3], Gen.Double[0.001, 0.999])
            .Sample(
                (scene, entry, pass, share) =>
                {
                    var timeline = LiveTimeline(scene);
                    var segment = timeline.Segments[entry % timeline.Segments.Count];
                    var position = new PlaylistPosition(
                        segment.Index,
                        pass % segment.Passes,
                        share * segment.PassLength
                    );

                    var back = timeline.At(timeline.TimeOf(position));

                    Assert.Equal(position.Index, back.Index);
                    Assert.Equal(position.Pass, back.Pass);
                    Assert.Equal(position.Time, back.Time, 1e-9);
                },
                print: Kept<(Scene Scene, int Entry, int Pass, double Share)>(x =>
                    $"{SceneJson.Write(x.Scene)}\nEntry: {x.Entry}, pass: {x.Pass}, share: {x.Share}"
                )
            );
    }

    [Theory]
    // Starts at 0, 5 and 11, and ends at 15: the last is on from 11, at the end and however long after.
    [InlineData(0.0, 0)]
    [InlineData(4.999, 0)]
    [InlineData(5.0, 1)]
    [InlineData(11.0, 2)]
    [InlineData(15.0, 2)]
    [InlineData(100.0, 2)]
    public void TheCameraIsOnOneSegmentAndOnTheLastFromItsStartOn(double time, int on)
    {
        var timeline = Example();

        Assert.Equal([on], timeline.Segments.Where(s => timeline.IsOn(s, time)).Select(s => s.Index));
    }

    // Points at x = 0, 5, 10: legs of 2 s and 3 s, point 1 held for 1 s, so 6 s long.
    private static Track Held(PlaybackDirection direction = PlaybackDirection.Forward)
    {
        var track = TrackEditing.SetDirection(TrackEditing.Empty(AimMode.PathTangent), direction);
        foreach (var x in new[] { 0f, 5f, 10f })
            track = TrackEditing.Append(track, Point(x));
        track = TrackEditing.SetLegDuration(TrackEditing.SetLegDuration(track, 1, 2f), 2, 3f);
        return TrackEditing.SetHold(track, 1, 1f);
    }

    private static void AssertTicks(IEnumerable<PointTick> actual, params (double Time, int Point)[] expected)
    {
        var got = actual.ToArray();
        Assert.Equal(expected.Select(e => e.Point), got.Select(t => t.Point));
        Assert.Equal(expected.Select(e => e.Time), got.Select(t => t.Time), (a, b) => Math.Abs(a - b) <= 1e-4);
    }

    private static IEnumerable<PointTick> Ticks(PlaylistTimeline timeline, int segment, double until = 0.0) =>
        timeline.TicksOf(timeline.Segments[segment], until);

    [Fact]
    public void TicksMarkEachPointWhereTheCameraArrives()
    {
        // Point 1 arrives at 2, holds to 3, and the 3 s leg ends at 6.
        AssertTicks(Ticks(new PlaylistPlayback([Item(Held())]).Timeline, 0), (0, 0), (2, 1), (6, 2));
    }

    [Fact]
    public void ASecondEntrysTicksStartWhereItsShotDoes()
    {
        // The 2 s entry starts at 5, so its points are at 5 and 5 + 2.
        AssertTicks(Ticks(new PlaylistPlayback([Item(OneLeg(5f)), Item(OneLeg(2f))]).Timeline, 1), (5, 0), (7, 1));
    }

    [Fact]
    public void ReverseReachesAHeldPointWhenItsHoldEnds()
    {
        // Length 6: point 2 at 6 - 6 = 0, point 1 (departs at 3) at 6 - 3 = 3, point 0 at 6 - 0 = 6.
        AssertTicks(
            Ticks(new PlaylistPlayback([Item(Held(PlaybackDirection.Reverse))]).Timeline, 0),
            (0, 2),
            (3, 1),
            (6, 0)
        );
    }

    [Fact]
    public void PingPongTicksOutAndBackWithoutDoublingTheTurn()
    {
        // Cycle 12: out at 0, 2, 6; back point 1 at 12 - 3 = 9, point 0 at 12 - 0 = 12; the turn at 6 is not repeated.
        AssertTicks(
            Ticks(new PlaylistPlayback([Item(Held(PlaybackDirection.PingPong))]).Timeline, 0),
            (0, 0),
            (2, 1),
            (6, 2),
            (9, 1),
            (12, 0)
        );
    }

    [Fact]
    public void RepeatsTickEachPassAndAPassBoundaryTicksOnce()
    {
        // 2 s passes: point 0 of each later pass shares a time with the pass before's point 1, which is kept.
        AssertTicks(Ticks(new PlaylistPlayback([Item(OneLeg(2f), 3)]).Timeline, 0), (0, 0), (2, 1), (4, 1), (6, 1));
    }

    [Fact]
    public void AForeverLoopTicksUpToUntil()
    {
        // 4 s passes: point 1 at 4 and 8; the next at 12 is past 10.
        AssertTicks(
            Ticks(new PlaylistPlayback([Item(OneLeg(4f, loop: true))]).Timeline, 0, 10.0),
            (0, 0),
            (4, 1),
            (8, 1)
        );
    }

    [Fact]
    public void AOnePointForeverLoopTicksOnce()
    {
        AssertTicks(Ticks(new PlaylistPlayback([Item(Snap(0f, 0f, loop: true))]).Timeline, 0, 100.0), (0, 0));
    }

    [Fact]
    public void ReverseCountsHoldsOnTheFirstAndLastPoints()
    {
        // Forward: point 0 held 1 s, leg 2 s to point 1 at 3 (held 1 s to 4), leg 3 s to point 2 at 7, held 2 s: length 9 (the last hold counts).
        var track = TrackEditing.SetDirection(Held(), PlaybackDirection.Reverse);
        track = TrackEditing.SetHold(TrackEditing.SetHold(track, 0, 1f), 2, 2f);

        // Reversed: point 2 at 9 - 9 = 0; point 1 (leaves at 4) at 9 - 4 = 5; point 0 (leaves at 1) at 9 - 1 = 8.
        AssertTicks(Ticks(new PlaylistPlayback([Item(track)]).Timeline, 0), (0, 2), (5, 1), (8, 0));
    }

    [Fact]
    public void APingPongCycleEndIsTickedOnceBetweenPasses()
    {
        var track = TrackEditing.SetDirection(OneLeg(2f), PlaybackDirection.PingPong);

        // Cycle 4: out 0, 2, back to point 0 at 4; the second pass's point 0 is the same instant, then 6 and 8.
        AssertTicks(Ticks(new PlaylistPlayback([Item(track, 2)]).Timeline, 0), (0, 0), (2, 1), (4, 0), (6, 1), (8, 0));
    }

    [Fact]
    public void APingPongPassAfterTheFirstDoesNotTickItsHeldFirstPointAgain()
    {
        var track = TrackEditing.SetDirection(OneLeg(2f), PlaybackDirection.PingPong);
        track = TrackEditing.SetHold(track, 0, 1f);

        // Point 0 holds 1 s, the 2 s leg reaches point 1 at 3, so a pass is 3 s out and 3 s back: 6 s. Back, point 0 is reached at 6 - 1 = 5.
        // Pass 2 starts at 6: point 1 at 6 + 3 = 9 and point 0 at 6 + 5 = 11; its opening point 0 at 6 is the way back's 5 held on, so it is not ticked.
        AssertTicks(Ticks(new PlaylistPlayback([Item(track, 2)]).Timeline, 0), (0, 0), (3, 1), (5, 0), (9, 1), (11, 0));
    }

    [Fact]
    public void APingPongTurnOnAHeldLastPointTicksOnce()
    {
        var track = TrackEditing.SetDirection(OneLeg(2f), PlaybackDirection.PingPong);
        track = TrackEditing.SetHold(track, 1, 1f);

        // Point 1 arrives at 2 and holds to 3, the turn; the way back holds it to 4, so it's reached once, at 2.
        // A pass is 3 s out and 3 s back: point 0 at 6 − 0 = 6.
        AssertTicks(Ticks(new PlaylistPlayback([Item(track)]).Timeline, 0), (0, 0), (2, 1), (6, 0));
    }

    [Fact]
    public void AHeldOnePointPingPongTicksEachPass()
    {
        var track = TrackEditing.SetDirection(Snap(0f, 1f), PlaybackDirection.PingPong);

        // One point held 1 s: a pass is 1 s out and 1 s back, 2 s, with no way back to tick; each pass opens on it.
        AssertTicks(Ticks(new PlaylistPlayback([Item(track, 2)]).Timeline, 0), (0, 0), (2, 0));
    }
}
