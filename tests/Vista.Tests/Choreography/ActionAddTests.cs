using Vista.Core.Choreography;
using Xunit;
using static Vista.Tests.Choreography.ChoreographyFixtures;
using static Vista.Tests.Fixtures;

namespace Vista.Tests.Choreography;

/// <summary>Adding actions. <c>Emote()</c> is 3 s, and a run of Wave 1.5 s.</summary>
public class ActionAddTests
{
    /// <summary>Adds <paramref name="action"/>, asserts it became action <paramref name="index"/>, and lays the actor out.</summary>
    private static ActorSchedule Add(ActorSchedule schedule, ActorAction action, int index)
    {
        var (actor, added) = ActionEditing.Add(schedule, action);
        Assert.Equal(index, added);
        Assert.Equal(action.GetType(), actor.Actions[index].GetType());
        Assert.Equal(schedule.Actor.Actions.Count + 1, actor.Actions.Count);
        return schedule.With(actor);
    }

    [Fact]
    public void TheFirstActionStartsAtZeroWhateverItsOwnStart()
    {
        var schedule = Add(Schedule([]), Emote(start: 99.0), 0);

        StartsAre(schedule.Actor, 0.0);
        BlockIs(schedule, 0, 0.0, 3.0);
    }

    [Fact]
    public void ThreeAddedAreJoined()
    {
        var schedule = Add(Schedule([]), Walk(0f, 0f, 4f), 0);
        schedule = Add(schedule, Walk(0f, 0f, 8f), 1);
        schedule = Add(schedule, Walk(0f, 0f, 12f), 2);

        // 4 yalms each at 2 a second.
        StartsAre(schedule.Actor, 0.0, null, null);
        BlockIs(schedule, 0, 0.0, 2.0);
        BlockIs(schedule, 1, 2.0, 4.0);
        BlockIs(schedule, 2, 4.0, 6.0);
    }

    [Fact]
    public void OneAddedAfterAGapIsJoinedToTheLast()
    {
        // Emotes at 2 to 5 and 10 to 13: the waves join the second, from 13.
        var schedule = Add(Schedule([Emote(start: 2.0), Emote(start: 10.0)]), Waves(1), 2);

        StartsAre(schedule.Actor, 2.0, 10.0, null);
        BlockIs(schedule, 2, 13.0, 14.5);
    }

    [Fact]
    public void AfterAnOpenEmoteItStartsWhenItsFirstRunEnds()
    {
        // The walk is 0 to 2, and the emote's first run ends at 3.5.
        var schedule = Add(Schedule([Walk(0f, 0f, 4f, start: 0.0), Open()]), Emote(), 2);

        StartsAre(schedule.Actor, 0.0, null, 3.5);
        BlockIs(schedule, 1, 2.0, 3.5);
        BlockIs(schedule, 2, 3.5, 6.5);
    }

    [Fact]
    public void AfterAnOpenEmoteThatEndsItStillGoesAfterTheLast() =>
        // The emote is 0 to 6 and the last 6 to 9.
        StartsAre(Add(Schedule([Open(start: 0.0), Emote(start: 6.0)]), Emote(), 2).Actor, 0.0, 6.0, null);

    public static TheoryData<ActorAction> NotFinite() =>
        new()
        {
            Emote(float.NaN),
            Emote() with
            {
                TurnSpeed = float.PositiveInfinity,
            },
            Emote() with
            {
                Length = new EmoteLength.Seconds(double.NaN),
            },
            Walk(0f, float.NaN, 0f),
            Walk(0f, 0f, 4f) with
            {
                Speed = float.NaN,
            },
        };

    [Theory]
    [MemberData(nameof(NotFinite))]
    public void AddingWithANumberThatIsNotFiniteChangesNothing(ActorAction action)
    {
        var schedule = Schedule([Emote(start: 0.0)]);

        var (actor, index) = ActionEditing.Add(schedule, action);

        Assert.Same(schedule.Actor, actor);
        Assert.Equal(-1, index);
    }

    [Fact]
    public void AnAddedActionIsHeldToTheLimits()
    {
        var emote = (EmoteAction)
            ActionEditing.Add(Schedule([]), Waves(0, 1.5f * MathF.PI) with { TurnSpeed = 0f }).Actor.Actions[0];
        var move = (MoveAction)ActionEditing.Add(Schedule([]), Walk(0f, 0f, 4f) with { Speed = 0f }).Actor.Actions[0];

        Assert.Equal(new EmoteLength.Times(1), emote.Length);
        // 270° is −90°, and the slowest turn 10° a second.
        Assert.Equal(-QuarterTurn, emote.Rotation!.Value, 0.0001f);
        Assert.Equal(10f * Deg, emote.TurnSpeed!.Value, 0.0001f);
        Assert.Equal(0.1f, move.Speed!.Value, 0.0001f);
    }

    [Fact]
    public void AnOpenEmoteAddedLastIsJoinedAndEndless()
    {
        // After a walk of 0 to 2.
        var schedule = Schedule([Walk(0f, 0f, 4f, start: 0.0)]);
        var (actor, action) = ActionEditing.Add(schedule, Open());

        Assert.Equal(1, action);
        StartsAre(actor, 0.0, null);
        Assert.True(schedule.With(actor).Endless);
    }
}
