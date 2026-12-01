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

    [Theory]
    // Before everything, in the first block, in the gap, in the last and at its edge, it goes after the last, 10 to 13.
    [InlineData(1.0)]
    [InlineData(4.0)]
    [InlineData(7.0)]
    [InlineData(11.0)]
    [InlineData(13.0)]
    [InlineData(13.0005)]
    public void OneAddedAnywhereBeforeTheEndIsJoinedAfterTheLast(double playhead)
    {
        var schedule = Schedule([Emote(start: 2.0), Emote(start: 10.0)]);

        StartsAre(Add(schedule, Waves(1), playhead, 2).Actor, 2.0, 10.0, null);
    }

    [Fact]
    public void OneAddedJustPastTheEndStartsAtThePlayhead() =>
        StartsAre(Add(Schedule([Emote(start: 0.0)]), Emote(), 3.002, 1).Actor, 0.0, 3.002);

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
    public void InAnOpenEmoteThatEndsItStillGoesAfterTheLast() =>
        // The emote is 0 to 6 and the last 6 to 9.
        StartsAre(Add(Schedule([Open(start: 0.0), Emote(start: 6.0)]), Emote(), 1.0, 2).Actor, 0.0, 6.0, null);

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

    [Fact]
    public void NothingIsAddedPastADay() =>
        Assert.Equal(-1, ActionEditing.Add(Schedule([]), Emote(), 86401.0).ActionIndex);
}
