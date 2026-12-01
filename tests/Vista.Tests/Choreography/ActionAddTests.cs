using Vista.Core.Choreography;
using Xunit;
using static Vista.Tests.Choreography.ChoreographyFixtures;
using static Vista.Tests.Fixtures;

namespace Vista.Tests.Choreography;

/// <summary>Adding actions. <c>Emote()</c> is 3 s, and a run of Wave 1.5 s.</summary>
public class ActionAddTests
{
    /// <summary>Adds <paramref name="action"/> at <paramref name="playhead"/>, asserts it became action <paramref name="index"/>, and lays the actor out.</summary>
    private static ActorSchedule Add(ActorSchedule schedule, ActorAction action, double playhead, int index)
    {
        var (actor, added) = ActionEditing.Add(schedule, action, playhead);
        Assert.Equal(index, added);
        Assert.Equal(action.GetType(), actor.Actions[index].GetType());
        Assert.Equal(schedule.Actor.Actions.Count + 1, actor.Actions.Count);
        return schedule.With(actor);
    }

    [Theory]
    [InlineData(2.5, 2.5)]
    // Time starts at 0.
    [InlineData(-1.0, 0.0)]
    public void TheFirstActionStartsAtThePlayheadWhateverItsOwnStart(double playhead, double start)
    {
        var schedule = Add(Schedule([]), Emote(start: 99.0), playhead, 0);

        StartsAre(schedule.Actor, start);
        BlockIs(schedule, 0, start, start + 3.0);
    }

    [Fact]
    public void ThreeAddedAtThePlayheadsZeroAreJoined()
    {
        var schedule = Add(Schedule([]), Walk(0f, 0f, 4f), 0.0, 0);
        schedule = Add(schedule, Walk(0f, 0f, 8f), 0.0, 1);
        schedule = Add(schedule, Walk(0f, 0f, 12f), 0.0, 2);

        // 4 yalms each at 2 a second.
        StartsAre(schedule.Actor, 0.0, null, null);
        BlockIs(schedule, 0, 0.0, 2.0);
        BlockIs(schedule, 1, 2.0, 4.0);
        BlockIs(schedule, 2, 4.0, 6.0);
    }

    [Fact]
    public void OneAddedAfterEverythingStartsAtThePlayhead()
    {
        var schedule = Add(Schedule([Emote(start: 0.0)]), Emote(), 5.0, 1);

        StartsAre(schedule.Actor, 0.0, 5.0);
    }

    [Fact]
    public void OneAddedBeforeEverythingStartsAtThePlayhead()
    {
        var schedule = Add(Schedule([Emote(start: 5.0)]), Waves(1), 1.0, 0);

        // 1 to 2.5, with the other where it was.
        StartsAre(schedule.Actor, 1.0, 5.0);
        BlockIs(schedule, 0, 1.0, 2.5);
        BlockIs(schedule, 1, 5.0, 8.0);
    }

    [Fact]
    public void OneAddedInAGapPushesTheNextWhichGoesBackWhenItIsDeleted()
    {
        var schedule = Add(Schedule([Emote(start: 0.0), Emote(start: 5.0)]), Emote(), 4.0, 1);

        // 4 to 7 reaches past the 5 the last one wants.
        StartsAre(schedule.Actor, 0.0, 4.0, 5.0);
        BlockIs(schedule, 1, 4.0, 7.0);
        BlockIs(schedule, 2, 7.0, 10.0);

        var without = schedule.With(ActionEditing.Delete(schedule, 1));
        StartsAre(without.Actor, 0.0, 5.0);
        BlockIs(without, 1, 5.0, 8.0);
    }

    [Theory]
    // Anywhere in the three joined blocks, 0 to 9, it goes after the last.
    [InlineData(0.0)]
    [InlineData(1.0)]
    [InlineData(4.0)]
    [InlineData(9.0)]
    [InlineData(9.0005)]
    public void OneAddedInABlockIsJoinedAfterItsChain(double playhead)
    {
        var schedule = Schedule([Emote(start: 0.0), Emote(), Emote(), Emote(start: 20.0)]);

        StartsAre(Add(schedule, Waves(1), playhead, 3).Actor, 0.0, null, null, null, 20.0);
    }

    [Theory]
    // 0 to 3 and, with a start of its own, 3 to 6. Their shared edge, and just before it, are the later one's.
    [InlineData(3.0, 2)]
    [InlineData(2.9995, 2)]
    [InlineData(2.998, 1)]
    public void AtTheEdgeOfTwoBlocksTheLaterIsTheOneAddedTo(double playhead, int index)
    {
        var schedule = Schedule([Emote(start: 0.0), Emote(start: 3.0)]);

        Assert.Null(Add(schedule, Waves(1), playhead, index).Actor.Actions[index].Start);
    }

    [Theory]
    // Just outside a block is a gap.
    [InlineData(3.002, 1)]
    [InlineData(4.998, 1)]
    public void JustOutsideABlockIsAGap(double playhead, int index)
    {
        var schedule = Schedule([Emote(start: 0.0), Emote(start: 5.0)]);

        Assert.Equal(playhead, Add(schedule, Waves(1), playhead, index).Actor.Actions[index].Start!.Value, 1e-6);
    }

    [Theory]
    // The walk is 0 to 2, and the emote's runs end at 3.5, 5 and on. From the walk, and in the first run, it's the first's end.
    [InlineData(1.0, 3.5)]
    [InlineData(3.0, 3.5)]
    [InlineData(4.0, 5.0)]
    [InlineData(5.0, 5.0)]
    [InlineData(5.1, 6.5)]
    public void AfterAnOpenEmoteItStartsWhereTheRunThePlayheadIsInEnds(double playhead, double start)
    {
        var schedule = Add(Schedule([Walk(0f, 0f, 4f, start: 0.0), Open()]), Emote(), playhead, 2);

        StartsAre(schedule.Actor, 0.0, null, start);
        BlockIs(schedule, 1, 2.0, start);
        BlockIs(schedule, 2, start, start + 3.0);
    }

    [Fact]
    public void AfterAnOpenEmoteItGoesStraightAfterAndPushesTheNext()
    {
        // The emote is 2 to 6; its third run, which 5.5 is in, ends at 6.5.
        var schedule = Schedule([Walk(0f, 0f, 4f, start: 0.0), Open(), Emote(start: 6.0)]);

        schedule = Add(schedule, Emote(), 5.5, 2);

        StartsAre(schedule.Actor, 0.0, null, 6.5, 6.0);
        BlockIs(schedule, 2, 6.5, 9.5);
        BlockIs(schedule, 3, 9.5, 12.5);
    }

    [Theory]
    // The action after an open emote that ends at 6 takes its edge, and 10 is past everything.
    [InlineData(6.0, null)]
    [InlineData(10.0, 10.0)]
    public void PastAnOpenEmotesEndItGoesWhereAnyOtherWould(double playhead, double? start)
    {
        var schedule = Schedule([Open(start: 0.0), Emote(start: 6.0)]);

        StartsAre(Add(schedule, Emote(), playhead, 2).Actor, 0.0, 6.0, start);
    }

    [Theory]
    // In the gap at 4, the first run ends at 5.5, before the 8 the next is drawn at.
    [InlineData(4.0, 8.0)]
    // At 7 it ends at 8.5.
    [InlineData(7.0, 8.5)]
    // Joined to the emote that ends at 3, it ends at 4.5.
    [InlineData(1.0, 8.0)]
    public void AnOpenEmoteAddedBeforeAnActionLastsToWhereThatWasOrOneRun(double playhead, double next)
    {
        var schedule = Schedule([Emote(start: 0.0), Emote(start: 8.0)]);

        schedule = Add(schedule, Open(), playhead, 1);

        Assert.Equal(next, schedule.Actor.Actions[2].Start!.Value, 1e-6);
        Assert.Equal(next, schedule.Blocks[2].Start, 1e-6);
    }

    [Fact]
    public void AnOpenEmoteAddedBeforeAPushedActionIsNeverEmpty()
    {
        // The pushed one is drawn at 3 and wants 1. The new one turns to 3.25 and its first run ends at 4.75.
        var schedule = Schedule([Emote(start: 0.0), Emote(start: 1.0)]);

        schedule = Add(schedule, Open(QuarterTurn), 1.0, 1);

        StartsAre(schedule.Actor, 0.0, null, 4.75);
        BlockIs(schedule, 1, 3.0, 4.75);
    }

    [Fact]
    public void AnOpenEmoteAddedAfterAnOpenEmoteGivesTheNextRoomToo()
    {
        // At 2 the first emote's second run ends at 3, and the new one's first at 4.5, after the 4 the next is drawn at.
        var schedule = Add(Schedule([Open(start: 0.0), Emote(start: 4.0)]), Open(), 2.0, 1);

        StartsAre(schedule.Actor, 0.0, 3.0, 4.5);
    }

    public static TheoryData<ActorAction, double> NotFinite() =>
        new()
        {
            { Emote(), double.NaN },
            { Emote(), double.PositiveInfinity },
            { Emote(float.NaN), 1.0 },
            { Emote() with { TurnSpeed = float.PositiveInfinity }, 1.0 },
            { Emote() with { Length = new EmoteLength.Seconds(double.NaN) }, 1.0 },
            { Walk(0f, float.NaN, 0f), 1.0 },
            { Walk(0f, 0f, 4f) with { Speed = float.NaN }, 1.0 },
        };

    [Theory]
    [MemberData(nameof(NotFinite))]
    public void AddingWithANumberThatIsNotFiniteChangesNothing(ActorAction action, double playhead)
    {
        var schedule = Schedule([Emote(start: 0.0)]);

        var (actor, index) = ActionEditing.Add(schedule, action, playhead);

        Assert.Same(schedule.Actor, actor);
        Assert.Equal(-1, index);
    }

    [Fact]
    public void AnAddedActionIsHeldToTheLimits()
    {
        var emote = (EmoteAction)
            ActionEditing.Add(Schedule([]), Waves(0, 1.5f * MathF.PI) with { TurnSpeed = 0f }, 0.0).Actor.Actions[0];
        var move = (MoveAction)
            ActionEditing.Add(Schedule([]), Walk(0f, 0f, 4f) with { Speed = 0f }, 0.0).Actor.Actions[0];

        Assert.Equal(new EmoteLength.Times(1), emote.Length);
        // 270° is −90°, and the slowest turn 10° a second.
        Assert.Equal(-QuarterTurn, emote.Rotation!.Value, 0.0001f);
        Assert.Equal(10f * Deg, emote.TurnSpeed!.Value, 0.0001f);
        Assert.Equal(0.1f, move.Speed!.Value, 0.0001f);
    }

    [Fact]
    public void AnOpenEmoteAddedLastIsJoinedAndEndless()
    {
        // After a walk of 0 to 2, at a playhead in it.
        var schedule = Schedule([Walk(0f, 0f, 4f, start: 0.0)]);
        var (actor, action) = ActionEditing.Add(schedule, Open(), 1.0);

        Assert.Equal(1, action);
        StartsAre(actor, 0.0, null);
        Assert.True(schedule.With(actor).Endless);
    }

    [Fact]
    public void AtTheTimelinesEndAnActionGoesAfterTheActorsLast()
    {
        // A walk of 0 to 2, on a timeline that ends at 10.
        var schedule = Schedule([Walk(0f, 0f, 4f, start: 0.0)]);

        Assert.Equal(2.0, ActionEditing.AddAt(schedule, 10.0, atEnd: true), 1e-6);
        Assert.Equal(7.0, ActionEditing.AddAt(schedule, 7.0, atEnd: false), 1e-6);
    }

    [Fact]
    public void AnActorWithNoActionsGetsTheirFirstAtThePlayheadEvenAtTheEnd() =>
        Assert.Equal(10.0, ActionEditing.AddAt(Schedule([]), 10.0, atEnd: true), 1e-6);
}
