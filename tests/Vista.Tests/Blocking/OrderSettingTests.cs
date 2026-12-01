using System.Numerics;
using Vista.Core.Blocking;
using Xunit;
using static Vista.Tests.Blocking.BlockingFixtures;
using static Vista.Tests.Fixtures;

namespace Vista.Tests.Blocking;

/// <summary>Deleting orders and setting what they hold. <c>Emote()</c> is 3 s.</summary>
public class OrderSettingTests
{
    private static MoveOrder Move(Actor actor, int order = 0) => (MoveOrder)actor.Orders[order];

    private static EmoteLength Length(Actor actor, int order = 0) => ((EmoteOrder)actor.Orders[order]).Length;

    [Fact]
    public void DeletingJoinsTheNextToTheOneBeforeIfItWasJoined()
    {
        var schedule = Schedule([Emote(start: 0.0), Emote(), Emote()]);

        var left = schedule.With(OrderEditing.Delete(schedule, 1));

        StartsAre(left.Actor, 0.0, null);
        BlockIs(left, 1, 3.0, 6.0);
    }

    [Fact]
    public void DeletingLeavesAnOwnStartAlone() =>
        StartsAre(OrderEditing.Delete(Schedule([Emote(start: 0.0), Emote(), Emote(start: 9.0)]), 1), 0.0, 9.0);

    [Theory]
    // The second is drawn at 5, joined or pushed from 3: joined, it starts where it was drawn; pushed, it goes back.
    [InlineData(null, 5.0)]
    [InlineData(3.0, 3.0)]
    public void DeletingTheFirstLeavesTheNextWithAStartOfItsOwn(double? start, double expected) =>
        StartsAre(OrderEditing.Delete(Schedule([Emote(start: 2.0), Emote(start: start)]), 0), expected);

    [Theory]
    // After an open emote and a 3 s one, 5 to 8, it's drawn at 8, joined or pushed from 6, or at 9.
    [InlineData(null, 8.0)]
    [InlineData(6.0, 8.0)]
    [InlineData(9.0, 9.0)]
    public void DeletingWhatWasAfterAnOpenEmoteGivesTheNextAStartWhereItWasDrawn(double? start, double expected) =>
        StartsAre(
            OrderEditing.Delete(Schedule([Open(start: 0.0), Emote(start: 5.0), Emote(start: start)]), 1),
            0.0,
            expected
        );

    [Fact]
    public void DeletingAnOpenEmoteLeavesTheNextItsStart() =>
        StartsAre(OrderEditing.Delete(Schedule([Emote(start: 0.0), Open(), Emote(start: 7.0)]), 1), 0.0, 7.0);

    [Fact]
    public void DeletingTheLastLeavesTheOnesBefore()
    {
        StartsAre(OrderEditing.Delete(Schedule([Open(start: 1.0), Emote(start: 5.0)]), 1), 1.0);
        Assert.Empty(OrderEditing.Delete(Schedule([Emote(start: 1.0)]), 0).Orders);
    }

    [Fact]
    public void MovingAMarkAwayTakesJoinedBlocksAlongAndPushesTheRestWhichGoBack()
    {
        var schedule = Schedule([Walk(0f, 0f, 4f, start: 0.0), Emote(), Emote(start: 6.0)]);

        // 8 yalms at 2 a second is 4 s, then 3 s, reaching past 6.
        var further = schedule.With(OrderEditing.SetMark(schedule, 0, new Vector3(0f, 1f, 8f)));
        Near(new Vector3(0f, 1f, 8f), Move(further.Actor).Mark, 0.0001f);
        StartsAre(further.Actor, 0.0, null, 6.0);
        BlockIs(further, 1, 4.0, 7.0);
        BlockIs(further, 2, 7.0, 10.0);

        // Back to 2 s and 3 s.
        var back = further.With(OrderEditing.SetMark(further, 0, new Vector3(0f, 0f, 4f)));
        BlockIs(back, 2, 6.0, 9.0);
    }

    [Fact]
    public void ChangingTheGaitClearsTheMovesOwnSpeed()
    {
        var schedule = Schedule([Walk(0f, 0f, 4f, start: 0.0) with { Speed = 3f }]);

        var ran = Move(OrderEditing.SetGait(schedule, 0, Gait.Run));

        Assert.Equal(Gait.Run, ran.Gait);
        Assert.Null(ran.Speed);
        Assert.Same(schedule.Actor, OrderEditing.SetGait(schedule, 0, Gait.Walk));
    }

    [Theory]
    [InlineData(3f, 3f)]
    [InlineData(0f, 0.1f)]
    [InlineData(-4f, 0.1f)]
    [InlineData(30f, 20f)]
    [InlineData(null, null)]
    public void AMovesSpeedIsHeldToItsLimits(float? speed, float? expected)
    {
        var schedule = Schedule([Walk(0f, 0f, 4f, start: 0.0) with { Speed = 5f }]);

        Assert.Equal(expected, Move(OrderEditing.SetSpeed(schedule, 0, speed)).Speed);
    }

    [Theory]
    [InlineData(90f, 90f)]
    [InlineData(0f, 10f)]
    [InlineData(-90f, 10f)]
    [InlineData(2000f, 1440f)]
    public void ATurnSpeedIsHeldToItsLimits(float degrees, float expected)
    {
        foreach (var order in new Order[] { Walk(0f, 0f, 4f, start: 0.0), Emote(start: 0.0) })
        {
            var turned = OrderEditing.SetTurnSpeed(Schedule([order]), 0, degrees * Deg).Orders[0];
            Assert.Equal(expected * Deg, turned.TurnSpeed!.Value, 0.0001f);
        }
    }

    [Fact]
    public void ATurnSpeedAndARotationCanBeCleared()
    {
        var schedule = Schedule([Emote(1f, 0.0) with { TurnSpeed = 1f }]);

        Assert.Null(OrderEditing.SetTurnSpeed(schedule, 0, null).Orders[0].TurnSpeed);
        Assert.Null(OrderEditing.SetRotation(schedule, 0, null).Orders[0].Rotation);
    }

    [Theory]
    [InlineData(90f, 90f)]
    [InlineData(270f, -90f)]
    [InlineData(-180f, 180f)]
    public void ARotationIsWrapped(float degrees, float expected)
    {
        foreach (var order in new Order[] { Walk(0f, 0f, 4f, start: 0.0), Emote(start: 0.0) })
        {
            var turned = OrderEditing.SetRotation(Schedule([order]), 0, degrees * Deg).Orders[0];
            Assert.Equal(expected * Deg, turned.Rotation!.Value, 0.0001f);
        }
    }

    public static TheoryData<EmoteLength, EmoteLength> Lengths() =>
        new()
        {
            { new EmoteLength.Times(7), new EmoteLength.Times(7) },
            { new EmoteLength.Times(0), new EmoteLength.Times(1) },
            { new EmoteLength.Times(100), new EmoteLength.Times(99) },
            { new EmoteLength.Seconds(7.5), new EmoteLength.Seconds(7.5) },
            { new EmoteLength.Seconds(0.05), new EmoteLength.Seconds(0.1) },
            { new EmoteLength.Seconds(700.0), new EmoteLength.Seconds(600.0) },
            { new EmoteLength.Open(), new EmoteLength.Open() },
        };

    [Theory]
    [MemberData(nameof(Lengths))]
    public void ALengthIsHeldToItsLimits(EmoteLength length, EmoteLength expected) =>
        Assert.Equal(expected, Length(OrderEditing.SetLength(Schedule([Emote(start: 0.0)]), 0, length)));

    [Theory]
    // After a 3 s emote: joined, pushed from 1, and on its own at 5.
    [InlineData(null, 3.0)]
    [InlineData(1.0, 3.0)]
    [InlineData(5.0, 5.0)]
    public void MakingAnEmoteOpenGivesTheNextItsOwnStartWhereItIsDrawn(double? start, double expected)
    {
        var schedule = Schedule([Emote(start: 0.0), Emote(start: start)]);

        var opened = schedule.With(OrderEditing.SetLength(schedule, 0, new EmoteLength.Open()));

        StartsAre(opened.Actor, 0.0, expected);
        BlockIs(opened, 0, 0.0, expected);
    }

    [Fact]
    public void MakingAPushedEmoteOpenGivesTheNextItsOwnStartWhereItIsDrawn()
    {
        // Wants 1, drawn 3 to 6.
        var schedule = Schedule([Emote(start: 0.0), Emote(start: 1.0), Emote()]);

        StartsAre(OrderEditing.SetLength(schedule, 1, new EmoteLength.Open()), 0.0, 1.0, 6.0);
    }

    [Theory]
    // From open to 5: two runs, 3 s, leave the next where it is, and four, 6 s, push it.
    [InlineData(2, 5.0)]
    [InlineData(4, 6.0)]
    public void GivingAnOpenEmoteALengthLeavesTheNextsOwnStart(int times, double drawn)
    {
        var schedule = Schedule([Open(start: 0.0), Emote(start: 5.0)]);

        var closed = schedule.With(OrderEditing.SetLength(schedule, 0, new EmoteLength.Times(times)));

        StartsAre(closed.Actor, 0.0, 5.0);
        BlockIs(closed, 1, drawn, drawn + 3.0);
    }

    [Fact]
    public void AnOpenEmotesLongerTurnPushesTheNextWithoutJoiningIt()
    {
        var schedule = Schedule([Open(QuarterTurn, 0.0), Emote(start: 1.0)]);

        // A quarter turn at 45° a second is 2 s.
        var slow = schedule.With(OrderEditing.SetTurnSpeed(schedule, 0, 45f * Deg));

        StartsAre(slow.Actor, 0.0, 1.0);
        BlockIs(slow, 1, 2.0, 5.0);
    }

    [Fact]
    public void TheStartIsMovedAndItsRotationWrapped()
    {
        var schedule = Schedule([Walk(0f, 0f, 4f, start: 0.0)]);

        var moved = OrderEditing.MoveStart(schedule, new Vector3(1f, 2f, 3f), 1.5f * MathF.PI);

        Near(new Vector3(1f, 2f, 3f), moved.Position, 0.0001f);
        Assert.Equal(-QuarterTurn, moved.Rotation, 0.0001f);
        Assert.Same(schedule.Actor.Orders, moved.Orders);
    }

    [Fact]
    public void AnEmoteTheGameLoopsStartsOpenAndAnyOtherAtOneRun()
    {
        Assert.Equal(new EmoteLength.Open(), OrderEditing.StartingLength(gameLoops: true));
        Assert.Equal(new EmoteLength.Times(1), OrderEditing.StartingLength(gameLoops: false));
    }

    private static readonly ActorSchedule Both = Schedule([
        Walk(0f, 0f, 4f, 1f, 0.0) with
        {
            Speed = 3f,
            TurnSpeed = 2f,
        },
        Emote(1f, 5.0),
        Open(start: 10.0),
    ]);

    public static TheoryData<string, Func<ActorSchedule, Actor>> NoChanges() =>
        new()
        {
            { "same mark", s => OrderEditing.SetMark(s, 0, new Vector3(0f, 0f, 4f)) },
            { "mark", s => OrderEditing.SetMark(s, 0, new Vector3(0f, float.NaN, 4f)) },
            { "an emote's mark", s => OrderEditing.SetMark(s, 1, Vector3.One) },
            { "an emote's gait", s => OrderEditing.SetGait(s, 1, Gait.Run) },
            { "same speed", s => OrderEditing.SetSpeed(s, 0, 3f) },
            { "speed", s => OrderEditing.SetSpeed(s, 0, float.NaN) },
            { "an emote's speed", s => OrderEditing.SetSpeed(s, 1, 3f) },
            { "same turn speed", s => OrderEditing.SetTurnSpeed(s, 0, 2f) },
            { "turn speed", s => OrderEditing.SetTurnSpeed(s, 0, float.PositiveInfinity) },
            { "same rotation", s => OrderEditing.SetRotation(s, 1, 1f) },
            { "rotation", s => OrderEditing.SetRotation(s, 1, float.NaN) },
            { "same length", s => OrderEditing.SetLength(s, 1, new EmoteLength.Seconds(3.0)) },
            { "length", s => OrderEditing.SetLength(s, 1, new EmoteLength.Seconds(double.NaN)) },
            { "endless length", s => OrderEditing.SetLength(s, 1, new EmoteLength.Seconds(double.PositiveInfinity)) },
            { "open already", s => OrderEditing.SetLength(s, 2, new EmoteLength.Open()) },
            { "a move's length", s => OrderEditing.SetLength(s, 0, new EmoteLength.Open()) },
            { "same start", s => OrderEditing.MoveStart(s, Vector3.Zero, 0f) },
            { "start position", s => OrderEditing.MoveStart(s, new Vector3(float.NaN, 0f, 0f), 0f) },
            { "start rotation", s => OrderEditing.MoveStart(s, Vector3.One, float.NaN) },
        };

    [Theory]
    [MemberData(nameof(NoChanges))]
    public void ANumberThatIsNotFiniteTheSameOrNotTheOrdersChangesNothing(string what, Func<ActorSchedule, Actor> set)
    {
        Assert.True(ReferenceEquals(Both.Actor, set(Both)), what);
    }

    [Fact]
    public void ALengthThatIsntOpenLeavesTheNextOrderJoined() =>
        StartsAre(
            OrderEditing.SetLength(Schedule([Waves(1, start: 0.0), Emote()]), 0, new EmoteLength.Times(2)),
            0.0,
            null
        );

    [Fact]
    public void MakingAnOpenEmoteOpenChangesNothing()
    {
        // The wave's turn ends at 0.25, past the 0.1 the next order wants, so it's drawn later than its own start.
        var schedule = Schedule([Open(QuarterTurn, 0.0), Emote(start: 0.1)]);

        Assert.Same(schedule.Actor, OrderEditing.SetLength(schedule, 0, new EmoteLength.Open()));
    }
}
