using Vista.Core.Choreography;
using Xunit;
using static Vista.Tests.Choreography.ChoreographyFixtures;
using static Vista.Tests.Fixtures;

namespace Vista.Tests.Choreography;

/// <summary>Dragging emotes' right edges. A run of Wave is 1.5 s, and <c>Emote()</c> 3 s.</summary>
public class ActionResizeTests
{
    private static Actor Whole(ActorSchedule schedule, double end, int action = 0) =>
        ActionEditing.Resize(schedule, action, end, whole: true);

    private static Actor Free(ActorSchedule schedule, double end, int action = 0) =>
        ActionEditing.Resize(schedule, action, end, whole: false);

    private static void TimesAre(int times, Actor actor, int action = 0) =>
        Assert.Equal(new EmoteLength.Times(times), ((EmoteAction)actor.Actions[action]).Length);

    private static void SecondsAre(double seconds, Actor actor, int action = 0)
    {
        var length = Assert.IsType<EmoteLength.Seconds>(((EmoteAction)actor.Actions[action]).Length);
        Assert.Equal(seconds, length.Value, 1e-6);
    }

    [Theory]
    // From two runs, 0 to 3, to the nearest run's end: halfway between goes on.
    [InlineData(4.4, 3)]
    [InlineData(3.75, 3)]
    [InlineData(2.2, 1)]
    [InlineData(5.3, 4)]
    // Never none, and never over 99.
    [InlineData(0.1, 1)]
    [InlineData(-5.0, 1)]
    [InlineData(1e6, 99)]
    public void AnEdgeGoesToTheEndOfARun(double end, int times) =>
        TimesAre(times, Whole(Schedule([Waves(2, start: 0.0)]), end));

    [Fact]
    public void RunsAreCountedFromAfterTheTurnAndTheOpening()
    {
        var sit = new EmoteAction(1.0, Sit, new EmoteLength.Times(1), QuarterTurn) { TurnSpeed = Turn };
        var schedule = Schedule([sit]);

        // A turn to 1.25, an opening to 1.75 and runs of 2 s: 5.9 is nearest the second's end at 5.75.
        var resized = schedule.With(Whole(schedule, 5.9));

        TimesAre(2, resized.Actor);
        BlockIs(resized, 0, 1.0, 5.75);
    }

    [Fact]
    public void AnEdgeThatStaysAtTheSameRunChangesNothing()
    {
        var schedule = Schedule([Waves(2, start: 0.0)]);

        Assert.Same(schedule.Actor, Whole(schedule, 3.5));
    }

    [Theory]
    // Three runs end at 4.5, under 5; at 4.5 they touch, which joins it; four wouldn't fit under 5.9.
    [InlineData(5.0, 3, 5.0)]
    [InlineData(4.5, 3, null)]
    [InlineData(5.9, 3, 5.9)]
    [InlineData(6.0, 4, null)]
    public void AnEdgeStopsAtTheLastRunThatFits(double next, int times, double? start)
    {
        var resized = Whole(Schedule([Waves(1, start: 0.0), Emote(start: next)]), 20.0);

        TimesAre(times, resized);
        StartsAre(resized, 0.0, start);
    }

    [Theory]
    // 1.5 s, and 3 s joined after it: before 8 the first can end at 5, so three runs; before 7.5 at 4.5, and it touches.
    [InlineData(8.0, 8.0)]
    [InlineData(7.5, null)]
    public void BlocksJoinedAfterGoAlongAndTheLastOfThemStopsAtTheNext(double next, double? start)
    {
        var schedule = Schedule([Waves(1, start: 0.0), Emote(), Emote(start: next)]);

        var resized = schedule.With(Whole(schedule, 20.0));

        TimesAre(3, resized.Actor);
        StartsAre(resized.Actor, 0.0, null, start);
        BlockIs(resized, 1, 4.5, 7.5);
        BlockIs(resized, 2, next, next + 3.0);
    }

    [Theory]
    // 1.5 s, and after it an open emote that turns for 0.25 s and then takes 1.5 s a run: before 6.5 the first can end at 4.75, and before 6.25 at 4.5.
    [InlineData(6.5)]
    [InlineData(6.25)]
    public void AnOpenEmoteAfterStopsWhereItsFirstRunMeetsTheNextWhichIsNeverJoined(double next)
    {
        var resized = Whole(Schedule([Waves(1, start: 0.0), Open(QuarterTurn), Emote(start: next)]), 20.0);

        TimesAre(3, resized);
        StartsAre(resized, 0.0, null, next);
    }

    [Fact]
    public void AnEndlessEmoteAfterStopsNothing() =>
        // Ten runs of 1.5 s.
        TimesAre(10, Whole(Schedule([Waves(1, start: 0.0), Open()]), 15.0));

    [Fact]
    public void WithNoRoomForOneRunNothingChanges()
    {
        // 1 s of it, with 1.2 s of room.
        var emote = new EmoteAction(0.0, Wave, new EmoteLength.Seconds(1.0));
        var schedule = Schedule([emote, Emote(start: 1.2)]);

        Assert.Same(schedule.Actor, Whole(schedule, 3.0));
    }

    [Theory]
    [InlineData(2.2, 2.2)]
    [InlineData(0.7, 0.7)]
    // Held from 0.1 to 600.
    [InlineData(0.01, 0.1)]
    [InlineData(-5.0, 0.1)]
    [InlineData(1000.0, 600.0)]
    public void AFreeEdgeGoesAnywhere(double end, double seconds) =>
        SecondsAre(seconds, Free(Schedule([Waves(1, start: 0.0)]), end));

    [Fact]
    public void AFreeEdgeCountsFromAfterTheTurn() =>
        // Turned at 1.25.
        SecondsAre(2.0, Free(Schedule([Waves(1, QuarterTurn, 1.0)]), 3.25));

    [Theory]
    [InlineData(4.9, 4.9, 5.0)]
    [InlineData(20.0, 5.0, null)]
    [InlineData(4.9995, 4.9995, null)]
    public void AFreeEdgeStopsAtTheNextAndJoinsIt(double end, double seconds, double? next)
    {
        var resized = Free(Schedule([Waves(1, start: 0.0), Emote(start: 5.0)]), end);

        SecondsAre(seconds, resized);
        StartsAre(resized, 0.0, next);
    }

    [Fact]
    public void AFreeEdgeAlreadyAgainstTheNextChangesNothing()
    {
        var schedule = Schedule([Emote(start: 0.0), Emote(start: 3.0)]);

        Assert.Same(schedule.Actor, Free(schedule, 9.0));
    }

    [Fact]
    public void AFreeEdgeWithLessThanATenthOfASecondChangesNothing()
    {
        // The turn ends at 0.25 and the next is at 0.3.
        var schedule = Schedule([Open(QuarterTurn, 0.0), Emote(start: 0.3)]);

        Assert.Same(schedule.Actor, Free(schedule, 3.0));
        Assert.Same(schedule.Actor, Free(schedule, 0.28));
    }

    [Fact]
    public void AnEndlessEmotesEdgeGivesItALength()
    {
        var schedule = Schedule([Open(start: 0.0)]);

        // 4.4 is nearest three runs.
        TimesAre(3, Whole(schedule, 4.4));
        SecondsAre(4.4, Free(schedule, 4.4));
    }

    [Theory]
    // Open to 5: three runs fit under it, and 3.2 is nearest two. Open to 3, two fit, and touch.
    [InlineData(5.0, 10.0, 3, 5.0)]
    [InlineData(5.0, 3.2, 2, 5.0)]
    [InlineData(3.0, 10.0, 2, null)]
    public void AnOpenEmotesEdgeGivesItALengthUnderTheNext(double next, double end, int times, double? start)
    {
        var resized = Whole(Schedule([Open(start: 0.0), Emote(start: next)]), end);

        TimesAre(times, resized);
        StartsAre(resized, 0.0, start);
    }

    [Fact]
    public void AnOpenEmotesFreeEdgeStopsAtTheNextAndJoinsIt()
    {
        var resized = Free(Schedule([Open(start: 0.0), Emote(start: 5.0)]), 10.0);

        SecondsAre(5.0, resized);
        StartsAre(resized, 0.0, null);
    }

    [Fact]
    public void AnOpenEmotesEdgeCountsOnlyTheActionStraightAfterIt()
    {
        // The 5 it lasts to has one joined after, which doesn't move.
        var schedule = Schedule([Open(start: 0.0), Emote(start: 5.0), Emote(), Emote(start: 20.0)]);

        var resized = Whole(schedule, 10.0);

        TimesAre(3, resized);
        StartsAre(resized, 0.0, 5.0, null, 20.0);
    }

    [Theory]
    [InlineData(5.0)]
    [InlineData(5.0005)]
    [InlineData(4.9995)]
    public void AnEdgeWhereItIsDrawnChangesNothingWhateverItsLength(double end)
    {
        var open = Schedule([Open(start: 0.0), Emote(start: 5.0)]);
        var seconds = Schedule([new EmoteAction(0.0, Wave, new EmoteLength.Seconds(5.0))]);

        Assert.Same(open.Actor, Whole(open, end));
        Assert.Same(open.Actor, Free(open, end));
        Assert.Same(seconds.Actor, Whole(seconds, end));
    }

    [Fact]
    public void APushedBlocksEdgeIsDraggedFromWhereItIsDrawn()
    {
        // Wants 1, drawn 3 to 4.5; from 3 to 7.4 is nearest three runs.
        var schedule = Schedule([Emote(start: 0.0), Waves(1, start: 1.0), Emote(start: 9.0)]);

        var resized = schedule.With(Whole(schedule, 7.4, action: 1));

        TimesAre(3, resized.Actor, 1);
        StartsAre(resized.Actor, 0.0, 1.0, 9.0);
        BlockIs(resized, 1, 3.0, 7.5);
    }

    [Theory]
    // Four runs, 0 to 6, pushing one that wants 4: at two runs, 3 s, it goes back, and at three, 4.5 s, it's still touched.
    [InlineData(3.1, 2, 4.0)]
    [InlineData(4.4, 3, null)]
    public void APushedNextGoesBackOrIsJoinedWhereItStillTouches(double end, int times, double? next)
    {
        var resized = Whole(Schedule([Waves(4, start: 0.0), Emote(start: 4.0)]), end);

        TimesAre(times, resized);
        StartsAre(resized, 0.0, next);
    }

    [Fact]
    public void AMoveHasNoEdgeToDrag()
    {
        var schedule = Schedule([Walk(0f, 0f, 4f, start: 0.0)]);

        Assert.Same(schedule.Actor, Whole(schedule, 5.0));
        Assert.Same(schedule.Actor, Free(schedule, 5.0));
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void AnEdgeThatIsNotFiniteChangesNothing(double end)
    {
        var schedule = Schedule([Waves(1, start: 0.0)]);

        Assert.Same(schedule.Actor, Whole(schedule, end));
        Assert.Same(schedule.Actor, Free(schedule, end));
    }

    [Fact]
    public void AnOpeningTakesUpRoom()
    {
        // Sit opens for 0.5 s and then takes 2 s a run, so before a walk at 5.9 two runs fit (4.5) and a third (6.5) doesn't.
        var sit = new EmoteAction(0.0, Sit, new EmoteLength.Times(1));
        var schedule = Schedule([sit, Walk(0f, 0f, 4f, start: 5.9)]);

        var resized = (EmoteAction)ActionEditing.Resize(schedule, 0, 8.0, whole: true).Actions[0];

        Assert.Equal(new EmoteLength.Times(2), resized.Length);
    }
}
