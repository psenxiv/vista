using Vista.Core.Choreography;
using Xunit;
using static Vista.Tests.Choreography.ChoreographyFixtures;
using static Vista.Tests.Fixtures;

namespace Vista.Tests.Choreography;

/// <summary>Dragging blocks. <c>Emote()</c> is 3 s, and a run of Wave 1.5 s.</summary>
public class ActionDragTests
{
    private static Actor Drag(ActorSchedule schedule, int action, double by, bool rest = false, double snap = 0.0) =>
        ActionEditing.Drag(schedule, action, by, rest, snap);

    /// <summary>0 to 3, an open emote from 3 to 4, and 4 on.</summary>
    private static readonly ActorSchedule CutShort = Schedule([Emote(start: 0.0), Open(), Emote(start: 4.0)]);

    [Theory]
    // From 5 left: anywhere, then joined at the 3 the first ends at, from under a millisecond away.
    [InlineData(-1.5, 3.5)]
    [InlineData(-1.998, 3.002)]
    [InlineData(-1.9995, null)]
    [InlineData(-2.0, null)]
    [InlineData(-10.0, null)]
    [InlineData(1.0, 6.0)]
    [InlineData(100.0, 105.0)]
    public void ABlockDraggedGetsItsOwnStartOrIsJoinedWhereItTouches(double by, double? start)
    {
        var schedule = Schedule([Emote(start: 0.0), Emote(start: 5.0)]);

        StartsAre(Drag(schedule, 1, by), 0.0, start);
    }

    [Theory]
    // From 0 right: 2 s of room before the next at 5, which is joined once it's touched.
    [InlineData(1.0, 1.0, 5.0)]
    [InlineData(1.998, 1.998, 5.0)]
    [InlineData(2.0, 2.0, null)]
    [InlineData(50.0, 2.0, null)]
    public void ABlockDraggedRightStopsAtTheNextAndJoinsIt(double by, double start, double? next)
    {
        var schedule = Schedule([Emote(start: 0.0), Emote(start: 5.0)]);

        StartsAre(Drag(schedule, 0, by), start, next);
    }

    [Fact]
    public void TheFirstBlockStopsAtZero() => StartsAre(Drag(Schedule([Emote(start: 2.0)]), 0, -5.0), 0.0);

    [Fact]
    public void ADragHeldByTheBlockBeforeChangesNothing()
    {
        var schedule = Schedule([Emote(start: 1.0), Emote(), Emote(start: 12.0)]);

        Assert.Same(schedule.Actor, Drag(schedule, 1, -1.0));
    }

    [Fact]
    public void ADragThatTouchesNothingNewLeavesAPushedBlockElsewhereItsOwnStart()
    {
        // The last wants 6, and is drawn at 8 after the one from 5 to 8. The first, 0 to 3, moves in the gap before them.
        var schedule = Schedule([Emote(start: 0.0), Emote(start: 5.0), Emote(start: 6.0)]);

        StartsAre(Drag(schedule, 0, 1.0), 1.0, 5.0, 6.0);
    }

    [Theory]
    [InlineData(0.0005)]
    [InlineData(-0.0005)]
    public void UnderAMillisecondIsNoDrag(double by)
    {
        // The pushed one is drawn at 4 and keeps the 2 it wants.
        var schedule = Schedule([Emote(start: 1.0), Emote(start: 2.0)]);

        Assert.Same(schedule.Actor, Drag(schedule, 0, by));
        Assert.Same(schedule.Actor, Drag(schedule, 0, by, rest: true));
    }

    [Theory]
    // 3 to 6 and the one joined after it, 6 to 9, before one at 12.
    [InlineData(1.0, 4.0, 12.0)]
    [InlineData(10.0, 6.0, null)]
    public void FromTheMiddleOfAChainTheOnesAfterGoAlong(double by, double start, double? next)
    {
        var schedule = Schedule([Emote(start: 0.0), Emote(), Emote(), Emote(start: 12.0)]);

        var dragged = schedule.With(Drag(schedule, 1, by));

        StartsAre(dragged.Actor, 0.0, start, null, next);
        BlockIs(dragged, 0, 0.0, 3.0);
        BlockIs(dragged, 2, start + 3.0, start + 6.0);
        BlockIs(dragged, 3, 12.0, 15.0);
    }

    [Theory]
    // 0 to 3, a turn to 3.25 and a run to 4.75: 0.25 s of room before 5. With no snapping it's cut to 0.1 s, so 1.65 s.
    [InlineData(0.5, 0.25)]
    [InlineData(0.0, 1.65)]
    public void AChainEndingInAnOpenEmoteStopsWhereThatIsLeastAndTheNextIsNeverJoined(double snap, double start)
    {
        var schedule = Schedule([Emote(start: 0.0), Open(QuarterTurn), Emote(start: 5.0)]);

        StartsAre(Drag(schedule, 0, 10.0, snap: snap), start, null, 5.0);
    }

    [Fact]
    public void AChainEndingInAnOpenEmoteCutShortDoesNotCutItShorter() =>
        // The open emote, 3 to 4, is already shorter than its run of 1.5 s.
        Assert.Same(CutShort.Actor, Drag(CutShort, 0, 10.0, snap: 0.1));

    [Fact]
    public void AnEndlessChainGoesAnywhere() =>
        StartsAre(Drag(Schedule([Emote(start: 0.0), Open()]), 0, 100.0), 100.0, null);

    [Theory]
    // A quarter turn is 0.25 s and a run 1.5 s. With no snapping it's cut to the 0.1 s an emote lasts at least.
    [InlineData(0.5, 1.75)]
    [InlineData(0.0, 0.35)]
    public void ABlockAfterAnOpenEmoteStopsAtItsFirstRunUnlessItIsCutAndIsNeverJoined(double snap, double start) =>
        StartsAre(Drag(Schedule([Open(QuarterTurn, 0.0), Emote(start: 5.0)]), 1, -10.0, snap: snap), 0.0, start);

    [Fact]
    public void ABlockAfterAnOpenEmoteCutShortStaysWhereItIs() =>
        Assert.Same(CutShort.Actor, Drag(CutShort, 2, -0.5, snap: 0.1));

    [Theory]
    // Wants 1, drawn at 3.
    [InlineData(1.0, 4.0)]
    [InlineData(-1.0, 1.0)]
    public void APushedBlockIsDraggedFromWhereItIsDrawn(double by, double start)
    {
        var schedule = Schedule([Emote(start: 0.0), Emote(start: 1.0)]);

        var dragged = Drag(schedule, 1, by);

        StartsAre(dragged, 0.0, start);
        // It can't go left, so nothing is rewritten.
        Assert.Equal(by < 0.0, ReferenceEquals(schedule.Actor, dragged));
    }

    [Theory]
    // From 4 to 7, pushing one that wants 5: back to its 5 once there's room, and joined while it isn't.
    [InlineData(-3.0, 1.0, 5.0)]
    [InlineData(-2.0, 2.0, null)]
    [InlineData(-1.0, 3.0, null)]
    public void APushedNextGoesBackOrIsJoinedWhereItStillTouches(double by, double start, double? next)
    {
        var schedule = Schedule([Emote(start: 4.0), Emote(start: 5.0)]);

        StartsAre(Drag(schedule, 0, by), start, next);
    }

    [Theory]
    // 5 to 8 and 10 to 13 after one that ends at 3.
    [InlineData(2.0, 7.0, 12.0)]
    [InlineData(100.0, 105.0, 110.0)]
    [InlineData(-1.0, 4.0, 9.0)]
    // Only the 2 s there are, and joined.
    [InlineData(-10.0, null, 8.0)]
    public void TheRestGoesAlongGapsAndAll(double by, double? start, double next)
    {
        var schedule = Schedule([Emote(start: 0.0), Emote(start: 5.0), Emote(start: 10.0)]);

        StartsAre(Drag(schedule, 1, by, rest: true), 0.0, start, next);
    }

    [Theory]
    // 1 to 4, one that wants 2 and is drawn 4 to 7, one that's joined to it, one at 15 and one that wants 16 and is drawn at 18.
    [InlineData(2.0, 3.0, 17.0)]
    [InlineData(-5.0, 0.0, 14.0)]
    public void TheRestGoesAlongFromWhereItIsDrawnAndThePushedAreJoined(double by, double start, double gap)
    {
        var schedule = Schedule([
            Emote(start: 1.0),
            Emote(start: 2.0),
            Emote(),
            Emote(start: 15.0),
            Emote(start: 16.0),
        ]);

        StartsAre(Drag(schedule, 0, by, rest: true), start, null, null, gap, null);
    }

    [Fact]
    public void TheRestAfterAnOpenEmoteKeepsItsOwnStart() =>
        // 0 to 3, open to 5, and 5 on, all a second later.
        StartsAre(Drag(Schedule([Emote(start: 0.0), Open(), Emote(start: 5.0)]), 0, 1.0, rest: true), 1.0, null, 6.0);

    [Theory]
    // From 5 after runs ending at 1.5, 3, 4.5 and 6, with a quarter of a second's reach: at it, inside it and outside.
    [InlineData(-0.5, 0.25, 4.5)]
    [InlineData(-0.375, 0.25, 4.5)]
    [InlineData(-0.25, 0.25, 4.5)]
    [InlineData(-0.2, 0.25, 4.8)]
    [InlineData(-0.75, 0.25, 4.5)]
    [InlineData(-0.8, 0.25, 4.2)]
    [InlineData(0.9, 0.25, 6.0)]
    // No reach.
    [InlineData(-0.4, 0.0, 4.6)]
    // It stops at the end of the first run.
    [InlineData(-4.5, 1.0, 1.5)]
    [InlineData(-5.0, 1.0, 1.5)]
    public void ABlockSnapsToTheRunEndsOfAnOpenEmoteBeforeIt(double by, double snap, double start)
    {
        var schedule = Schedule([Open(start: 0.0), Emote(start: 5.0)]);

        StartsAre(Drag(schedule, 1, by, snap: snap), 0.0, start);
        StartsAre(Drag(schedule, 1, by, rest: true, snap: snap), 0.0, start);
    }

    [Fact]
    public void ABlockSnapsToRunEndsAfterTheOpeningAndTheTurn()
    {
        // A 0.25 s turn, 0.5 s of opening and 2 s a run: 2.75, 4.75, 6.75.
        var sit = new EmoteAction(0.0, Sit, new EmoteLength.Open(), QuarterTurn) { TurnSpeed = Turn };

        StartsAre(Drag(Schedule([sit, Emote(start: 8.0)]), 1, -1.1, snap: 0.25), 0.0, 6.75);
    }

    [Fact]
    public void SnappingBackToWhereItWasIsNoDrag()
    {
        var schedule = Schedule([Open(start: 0.0), Emote(start: 4.5)]);

        Assert.Same(schedule.Actor, Drag(schedule, 1, 0.1, snap: 0.25));
    }

    [Fact]
    public void SnappingGoesNoFurtherThanTheNextBlock()
    {
        // 5.8 is near the 6 a run ends at, but there's 0.9 s of room before the next.
        var schedule = Schedule([Open(start: 0.0), Emote(start: 5.0), Emote(start: 8.9)]);

        StartsAre(Drag(schedule, 1, 0.8, snap: 0.25), 0.0, 5.9, null);
    }

    [Fact]
    public void ABlockDoesNotSnapToAnEmoteThatIsNotOpen() =>
        // 4.4, near where a third run would have ended.
        StartsAre(Drag(Schedule([Emote(start: 0.0), Emote(start: 5.0)]), 1, -0.6, snap: 0.25), 0.0, 4.4);

    [Theory]
    [InlineData(double.NaN, 0.0)]
    [InlineData(double.PositiveInfinity, 0.0)]
    [InlineData(double.NegativeInfinity, 0.0)]
    [InlineData(1.0, double.NaN)]
    [InlineData(1.0, double.PositiveInfinity)]
    public void ADragByANumberThatIsNotFiniteChangesNothing(double by, double snap)
    {
        var schedule = Schedule([Open(start: 0.0), Emote(start: 5.0)]);

        Assert.Same(schedule.Actor, Drag(schedule, 1, by, snap: snap));
    }

    [Fact]
    public void TheFirstBlockHasNothingToSnapTo() =>
        StartsAre(ActionEditing.Drag(Schedule([Emote(start: 1.0)]), 0, 1.0, rest: false, snap: 0.5), 2.0);

    [Fact]
    public void SnappingCountsTheOpenEmotesOwnStartAndTurn()
    {
        // The open wave is at 1 and its quarter turn takes 0.25 s, so its runs of 1.5 s end at 2.75, 4.25, 5.75 and 7.25.
        var schedule = Schedule([Open(QuarterTurn, 1.0), Walk(0f, 0f, 4f, start: 5.0)]);

        StartsAre(ActionEditing.Drag(schedule, 1, 0.6, rest: false, snap: 0.2), 1.0, 5.75);
        StartsAre(ActionEditing.Drag(schedule, 1, 0.4, rest: false, snap: 0.2), 1.0, 5.4);
    }

    [Fact]
    public void NothingIsDraggedPastADay()
    {
        // 86,400 s.
        StartsAre(Drag(Schedule([Emote(start: 1.0)]), 0, 1e300), 86400.0);
        StartsAre(Drag(Schedule([Emote(start: 1.0), Emote(start: 5.0)]), 0, 1e300, rest: true), 86400.0, 86404.0);
    }
}
