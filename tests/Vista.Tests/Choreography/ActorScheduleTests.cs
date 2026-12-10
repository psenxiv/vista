using System.Numerics;
using CsCheck;
using Vista.Core.Camera;
using Vista.Core.Choreography;
using Xunit;
using static Vista.Tests.Choreography.ChoreographyFixtures;
using static Vista.Tests.Fixtures;

namespace Vista.Tests.Choreography;

public class ActorScheduleTests
{
    private const double Seconds = 0.001;
    private const float Yalms = 0.001f;
    private const float Radians = 0.001f;

    private static void Shows(ActorSchedule schedule, double time, Activity activity, double began)
    {
        var moment = schedule.At(time);
        Assert.Equal(activity, moment.Activity);
        Assert.Equal(began, moment.Began, Seconds);
    }

    private static void IsAt(ActorSchedule schedule, double time, float x, float y, float z) =>
        Near(new Vector3(x, y, z), schedule.At(time).Position, Yalms);

    private static void Faces(ActorSchedule schedule, double time, float rotation) =>
        Assert.Equal(rotation, schedule.At(time).Rotation, Radians);

    [Fact]
    public void AWalkTakesItsDistanceOverTheWalkSpeed()
    {
        var schedule = Schedule([Walk(0f, 0f, 4f)]);

        // 4 yalms at 2 yalms a second is 2 s, and half of it is 2 yalms along.
        BlockIs(schedule, 0, 0.0, 2.0);
        Assert.Equal(2.0, schedule.End, Seconds);
        Assert.False(schedule.Endless);
        Shows(schedule, 1.0, Activity.Walking, 0.0);
        Assert.Equal(0, schedule.At(1.0).ActionIndex);
        IsAt(schedule, 1.0, 0f, 0f, 2f);
        Shows(schedule, 2.0, Activity.Standing, 2.0);
        Assert.Null(schedule.At(2.0).ActionIndex);
        IsAt(schedule, 2.0, 0f, 0f, 4f);
    }

    [Fact]
    public void ARunTakesItsDistanceOverTheRunSpeed()
    {
        var schedule = Schedule([Run(0f, 0f, 4f)]);

        // 4 yalms at 4 yalms a second is 1 s.
        BlockIs(schedule, 0, 0.0, 1.0);
        Shows(schedule, 0.5, Activity.Running, 0.0);
        IsAt(schedule, 0.5, 0f, 0f, 2f);
    }

    [Fact]
    public void HeightTakesNoTime()
    {
        var schedule = Schedule([Walk(0f, 3f, 4f)]);

        // Still 4 level yalms, so 2 s, and halfway up 3 is 1.5.
        BlockIs(schedule, 0, 0.0, 2.0);
        IsAt(schedule, 1.0, 0f, 1.5f, 2f);
    }

    [Fact]
    public void AnActorWalksFromWhereTheyStart()
    {
        var schedule = new ActorSchedule(new Actor(new Vector3(10f, 5f, 20f), 0f, [Walk(10f, 5f, 24f)]), Runs);

        // From z 20 to 24 is 4 yalms, 2 s; halfway is 22.
        BlockIs(schedule, 0, 0.0, 2.0);
        IsAt(schedule, 1.0, 10f, 5f, 22f);
    }

    [Fact]
    public void AMoveTurnsToItsDirectionWhileSettingOff()
    {
        var schedule = Schedule([Walk(4f, 0f, 0f)]);

        // +X is a quarter turn left of +Z: 90° at 270° a second is the first 1/3 s of the 2 s walk, half done at 1/6 s, 1/3 yalm along.
        BlockIs(schedule, 0, 0.0, 2.0);
        Shows(schedule, 1.0 / 6.0, Activity.Walking, 0.0);
        Faces(schedule, 1.0 / 6.0, MathF.PI / 4f);
        IsAt(schedule, 1.0 / 6.0, 1f / 3f, 0f, 0f);
        Faces(schedule, 1.0 / 3.0, MathF.PI / 2f);
        Faces(schedule, 1.0, MathF.PI / 2f);
        Faces(schedule, 3.0, MathF.PI / 2f);
    }

    [Fact]
    public void AMoveTurnsToSetOffAtItsOwnSpeed()
    {
        var schedule = Schedule([Walk(4f, 0f, 0f) with { SetOffSpeed = MathF.PI / 4f }]);

        // A quarter turn at 45° a second takes the whole 2 s walk: at 1 s it is half done and 2 yalms along, and at 2 s done.
        Faces(schedule, 1.0, MathF.PI / 4f);
        IsAt(schedule, 1.0, 2f, 0f, 0f);
        Faces(schedule, 2.0, MathF.PI / 2f);
    }

    [Fact]
    public void AMoveThatArrivesSoonerFinishesItsTurnAsItArrives()
    {
        var schedule = Schedule([Walk(0.2f, 0f, 0f)]);

        // 0.2 yalms at 2 yalms a second is 0.1 s, so half the quarter turn is done at 0.05 and all of it at 0.1.
        BlockIs(schedule, 0, 0.0, 0.1);
        Faces(schedule, 0.05, MathF.PI / 4f);
        Faces(schedule, 0.1, MathF.PI / 2f);
    }

    [Theory]
    // 0.4° from the direction of travel counts as facing it; 0.6° doesn't, so +Z's 0 is turned to.
    [InlineData(0.4f, 0.4f)]
    [InlineData(-0.4f, -0.4f)]
    [InlineData(0.6f, 0f)]
    [InlineData(-0.6f, 0f)]
    public void AMoveKeepsARotationThatCountsAsItsDirection(float degrees, float expected)
    {
        var schedule = Schedule([Walk(0f, 0f, 4f)], degrees * Deg);

        Faces(schedule, 1.0, expected * Deg);
    }

    [Fact]
    public void AMovesRotationIsTurnedToAfterArriving()
    {
        var schedule = Schedule([Walk(0f, 0f, 4f, QuarterTurn)]);

        // 2 s of walking and a 0.25 s turn; halfway through the turn is an eighth of a turn.
        BlockIs(schedule, 0, 0.0, 2.25);
        Faces(schedule, 1.0, 0f);
        Shows(schedule, 2.125, Activity.TurningLeft, 2.0);
        Assert.Equal(0, schedule.At(2.125).ActionIndex);
        IsAt(schedule, 2.125, 0f, 0f, 4f);
        Faces(schedule, 2.125, MathF.PI / 4f);
        Faces(schedule, 2.25, MathF.PI / 2f);
        Shows(schedule, 3.0, Activity.Standing, 2.25);
    }

    [Fact]
    public void TurnedIsTheActorAsAMoveEndsAndAsAnEmoteBegins()
    {
        // Walking 2 s to z 4 and a 0.25 s turn left to 2.25, then a 0.25 s turn back to 0 and an endless wave.
        var schedule = Schedule([Walk(0f, 0f, 4f, QuarterTurn), Open(0f)]);

        Assert.Equal(MathF.PI / 2f, schedule.Turned(0).Rotation, Radians);
        Near(new Vector3(0f, 0f, 4f), schedule.Turned(0).Position, Yalms);
        Assert.Equal(0f, schedule.Turned(1).Rotation, Radians);
        Assert.Equal(Activity.Emoting, schedule.Turned(1).Activity);
        // One with an end is over by then.
        Assert.Equal(Activity.Emoting, Schedule([Emote()]).Turned(0).Activity);
        Near(new Vector3(0f, 0f, 4f), schedule.Turned(1).Position, Yalms);
    }

    [Fact]
    public void ARotationTheActorAlreadyHasTakesNoTime()
    {
        var schedule = Schedule([Walk(0f, 0f, 4f, 0.4f * Deg)]);

        // 0.4° counts as the same as the 0 walked at, which is kept.
        BlockIs(schedule, 0, 0.0, 2.0);
        Faces(schedule, 3.0, 0f);
    }

    [Fact]
    public void AnEmotesRotationIsTurnedToBeforeIt()
    {
        var emote = Emote(QuarterTurn);
        var schedule = Schedule([emote]);

        // A 0.25 s turn and 3 s of emote.
        BlockIs(schedule, 0, 0.0, 3.25);
        Shows(schedule, 0.125, Activity.TurningLeft, 0.0);
        Assert.Equal(0, schedule.At(0.125).ActionIndex);
        Assert.Null(schedule.At(0.125).Emote);
        Faces(schedule, 0.125, MathF.PI / 4f);
        Shows(schedule, 0.25, Activity.Emoting, 0.25);
        Assert.Equal(emote, schedule.At(0.25).Emote);
        Assert.Equal(0, schedule.At(0.25).ActionIndex);
        foreach (var time in new[] { 0.25, 3.2 })
        {
            Faces(schedule, time, MathF.PI / 2f);
            IsAt(schedule, time, 0f, 0f, 0f);
        }

        Shows(schedule, 3.25, Activity.Standing, 3.25);
        Assert.Null(schedule.At(3.25).Emote);
    }

    [Theory]
    // Half of 180° to the left, whichever way round π is written.
    [InlineData(180f, 90f)]
    [InlineData(-180f, 90f)]
    // Within 0.5° of half a turn also goes left: half of 179.6°, and of the 180.4° from 0 left round to −179.6°.
    [InlineData(179.6f, 89.8f)]
    [InlineData(-179.6f, 90.2f)]
    // Further from it, half of the short way: 179.4° right is shorter than 180.6° left.
    [InlineData(-179.4f, -89.7f)]
    [InlineData(170f, 85f)]
    [InlineData(-170f, -85f)]
    public void ATurnGoesTheShortWayAndLeftForHalfATurn(float degrees, float halfway)
    {
        var schedule = Schedule([Emote(degrees * Deg)]);

        // At 360° a second the whole turn, twice the halfway one, takes this long.
        var takes = MathF.Abs(2f * halfway) / 360.0;
        Assert.Equal(takes + 3.0, schedule.Blocks[0].End, Seconds);
        Faces(schedule, takes / 2.0, halfway * Deg);
        Assert.Equal(halfway > 0f ? Activity.TurningLeft : Activity.TurningRight, schedule.At(takes / 2.0).Activity);

        // A quarter of the way tells a turn from one a whole circle different, which is the same halfway. It's 0.15625 done: 3/16 − 1/32.
        Faces(schedule, takes / 4.0, halfway * 2f * 0.15625f * Deg);
    }

    [Fact]
    public void AnActorTurns135DegreesASecondUnlessGiven()
    {
        // A quarter turn, 90° at 135° a second, is 2/3 s before 3 s of emote, half done at 1/3 s.
        var schedule = new ActorSchedule(
            new Actor(Vector3.Zero, 0f, [Emote(MathF.PI / 2f) with { TurnSpeed = null }]),
            Runs
        );

        BlockIs(schedule, 0, 0.0, 3.0 + (2.0 / 3.0));
        Faces(schedule, 1.0 / 3.0, MathF.PI / 4f);
    }

    [Fact]
    public void RotationsAreGivenWithinHalfATurnWithPiForMinusPi()
    {
        // −π is the same way as π, and 270° is −90°.
        Faces(Schedule([], -MathF.PI), 0.0, MathF.PI);
        Faces(Schedule([], 1.5f * MathF.PI), 0.0, -MathF.PI / 2f);

        // From 170° a turn to −160° is 30° on through 180°: 200° is −160°. At 4/5 of the time it's 0.896 done (1.92 − 1.024), 26.88° on: 196.88°, −163.12°.
        var schedule = Schedule([Emote(-160f * Deg)], 170f * Deg);
        // 30° at 360° a second is 1/12 s, and 4/5 of it is 1/15 s.
        Faces(schedule, 1.0 / 15.0, -163.12f * Deg);
        Faces(schedule, 1.0, -160f * Deg);
    }

    [Fact]
    public void AMoveOfNoDistanceTakesNoTimeAndKeepsItsRotation()
    {
        var schedule = Schedule([Walk(0f, 0f, 0f)], 1f);

        BlockIs(schedule, 0, 0.0, 0.0);
        Shows(schedule, 0.0, Activity.Standing, 0.0);
        Faces(schedule, 0.0, 1f);
        Assert.Null(schedule.At(0.0).ActionIndex);
    }

    [Fact]
    public void AMoveOfNoDistanceStillTurnsToItsRotation()
    {
        var schedule = Schedule([Walk(0f, 0f, 0f, QuarterTurn)]);

        BlockIs(schedule, 0, 0.0, 0.25);
        Faces(schedule, 0.125, MathF.PI / 4f);
        Faces(schedule, 1.0, MathF.PI / 2f);
    }

    [Theory]
    // 0.0018 yalms at 2 yalms a second is 0.9 ms, less than 1 ms: no distance.
    [InlineData(0.0018f, 0f)]
    // 0.003 yalms is 1.5 ms: a walk, facing +X.
    [InlineData(0.003f, MathF.PI / 2f)]
    public void AMoveOfUnderAMillisecondGoesToItsMarkAndKeepsItsRotation(float x, float rotation)
    {
        var schedule = Schedule([Walk(x, 0f, 0f)]);

        Near(new Vector3(x, 0f, 0f), schedule.At(1.0).Position, 0.0001f);
        Faces(schedule, 1.0, rotation);
    }

    [Fact]
    public void AMoveStraightUpGoesToItsMarkAtOnce()
    {
        var schedule = Schedule([Walk(0f, 3f, 0f)], 1f);

        // No level distance, so no time and no direction.
        BlockIs(schedule, 0, 0.0, 0.0);
        IsAt(schedule, 0.0, 0f, 3f, 0f);
        Faces(schedule, 0.0, 1f);
    }

    // Each walks to z 4 and on to z 8: two 2 s walks, one straight after the other.
    public static TheoryData<ActorAction[]> WalksThatCarryOn() =>
        new(
            [Walk(0f, 0f, 4f), Walk(0f, 0f, 8f)],
            // At its own start, where the first ends, and under a millisecond after.
            [Walk(0f, 0f, 4f), Walk(0f, 0f, 8f, start: 2.0)],
            [Walk(0f, 0f, 4f), Walk(0f, 0f, 8f, start: 2.0005)],
            // With a rotation the actor already has, and with a move of no distance between.
            [Walk(0f, 0f, 4f, 0f), Walk(0f, 0f, 8f)],
            [Walk(0f, 0f, 4f), Walk(0f, 0f, 4f), Walk(0f, 0f, 8f)]
        );

    [Theory]
    [MemberData(nameof(WalksThatCarryOn))]
    public void AWalkStraightAfterAWalkCarriesOn(ActorAction[] actions)
    {
        var schedule = Schedule(actions);
        var second = actions.Length - 1;

        BlockIs(schedule, 0, 0.0, 2.0);
        BlockIs(schedule, second, 2.0, 4.0);
        Shows(schedule, 3.0, Activity.Walking, 0.0);
        Assert.Equal(second, schedule.At(3.0).ActionIndex);
        IsAt(schedule, 3.0, 0f, 0f, 6f);
    }

    [Fact]
    public void ARunStraightAfterARunCarriesOn()
    {
        var schedule = Schedule([Run(0f, 0f, 4f), Run(0f, 0f, 8f)]);

        // 1 s each.
        Shows(schedule, 1.5, Activity.Running, 0.0);
    }

    [Fact]
    public void AJoinedWalkTurnsToItsDirectionWithoutBreakingItsStride()
    {
        var schedule = Schedule([Walk(0f, 0f, 4f), Walk(4f, 0f, 4f)]);

        // From +Z to +X over the 1/3 s after the first mark, 90° at 270° a second.
        Shows(schedule, 2.0 + (1.0 / 6.0), Activity.Walking, 0.0);
        Faces(schedule, 2.0 + (1.0 / 6.0), MathF.PI / 4f);
        Faces(schedule, 2.0 + (1.0 / 3.0), MathF.PI / 2f);
    }

    [Fact]
    public void ARunStraightAfterAWalkStartsItsOwnAnimation() =>
        Shows(Schedule([Walk(0f, 0f, 4f), Run(0f, 0f, 8f)]), 2.5, Activity.Running, 2.0);

    [Fact]
    public void ATurnBetweenTwoWalksBreaksTheStride()
    {
        var schedule = Schedule([Walk(0f, 0f, 4f, QuarterTurn), Walk(0f, 0f, 8f)]);

        // Turning from 2 for 0.25 s, then walking again.
        Shows(schedule, 2.1, Activity.TurningLeft, 2.0);
        Shows(schedule, 3.0, Activity.Walking, 2.25);
    }

    [Theory]
    // A whole second, and 2 ms, which is more than the 1 ms that counts as no time.
    [InlineData(3.0)]
    [InlineData(2.002)]
    public void ATimeBetweenTwoWalksBreaksTheStride(double start)
    {
        var schedule = Schedule([Walk(0f, 0f, 4f), Walk(0f, 0f, 8f, start: start)]);

        Assert.Equal(Activity.Walking, schedule.At(3.5).Activity);
        Assert.Equal(start, schedule.At(3.5).Began, 0.0001);
    }

    [Fact]
    public void AnActorStandsBetweenOneTurnAndTheNext()
    {
        var schedule = Schedule([Walk(0f, 0f, 4f, QuarterTurn), Emote(0f, 3.0)]);

        // The walk's turn left is 2 to 2.25, then a gap to 3, then the emote's turn back right to 3.25.
        Shows(schedule, 2.1, Activity.TurningLeft, 2.0);
        Shows(schedule, 2.5, Activity.Standing, 2.25);
        Shows(schedule, 3.1, Activity.TurningRight, 3.0);
        Shows(schedule, 3.25, Activity.Emoting, 3.25);
    }

    [Fact]
    public void TheSameEmoteTwiceStartsAgain()
    {
        var schedule = Schedule([Emote(), Emote()]);

        // 3 s each.
        Shows(schedule, 1.0, Activity.Emoting, 0.0);
        Shows(schedule, 3.0, Activity.Emoting, 3.0);
        Shows(schedule, 5.9, Activity.Emoting, 3.0);
    }

    [Fact]
    public void AnActionWithItsOwnStartWaitsForTheOneBeforeAndGoesBackOnceThereIsRoom()
    {
        // The walk ends at 2, after the 1 the emote wants; a run ends at 1.
        BlockIs(Schedule([Walk(0f, 0f, 4f), Emote(start: 1.0)]), 1, 2.0, 5.0);
        BlockIs(Schedule([Run(0f, 0f, 4f), Emote(start: 1.0)]), 1, 1.0, 4.0);
    }

    [Fact]
    public void BetweenActionsTheActorStandsWhereTheyAre()
    {
        var schedule = Schedule([Walk(0f, 0f, 4f), Emote(start: 5.0)]);

        // The walk ends at 2 and the emote starts at 5.
        foreach (var time in new[] { 2.0, 4.9 })
        {
            Shows(schedule, time, Activity.Standing, 2.0);
            IsAt(schedule, time, 0f, 0f, 4f);
            Assert.Null(schedule.At(time).ActionIndex);
        }

        Shows(schedule, 5.0, Activity.Emoting, 5.0);
        Assert.Equal(1, schedule.At(5.0).ActionIndex);
    }

    [Fact]
    public void AnOpenEmoteLastOfAllIsEndless()
    {
        var schedule = Schedule([Walk(0f, 0f, 4f), Open()]);

        // It starts where the 2 s walk ends, and counts its first 1.5 s run: 2 + 1.5.
        Assert.True(schedule.Endless);
        Assert.Equal(2.0, schedule.Blocks[1].Start, Seconds);
        Assert.Equal(double.PositiveInfinity, schedule.Blocks[1].End);
        Assert.Equal(3.5, schedule.End, Seconds);
        Shows(schedule, 1000.0, Activity.Emoting, 2.0);
        Assert.Equal(1, schedule.At(1000.0).ActionIndex);
        IsAt(schedule, 1000.0, 0f, 0f, 4f);
    }

    [Fact]
    public void AnEndlessEmoteCountsItsTurnAndFirstRun() =>
        // The 2 s walk, the 0.25 s turn and the 1.5 s run.
        Assert.Equal(3.75, Schedule([Walk(0f, 0f, 4f), Open(QuarterTurn)]).End, Seconds);

    [Fact]
    public void AnOpenEmoteAfterAnotherCountsItsFirstRun() =>
        // The first runs 0 to 1.5, where the second starts; its first 1.5 s run ends at 3.
        Assert.Equal(3.0, Schedule([Open(start: 0.0), Open(start: 1.5)]).End, Seconds);

    [Fact]
    public void AnOpenEmoteLastsUntilTheNextAction()
    {
        var schedule = Schedule([Walk(0f, 0f, 4f), Open(), Walk(0f, 0f, 8f, start: 5.0)]);

        BlockIs(schedule, 1, 2.0, 5.0);
        BlockIs(schedule, 2, 5.0, 7.0);
        Shows(schedule, 4.9, Activity.Emoting, 2.0);
        Shows(schedule, 5.0, Activity.Walking, 5.0);
        Assert.False(schedule.Endless);
        Assert.Equal(7.0, schedule.End, Seconds);
    }

    [Fact]
    public void AnOpenEmoteNeverEndsBeforeItsTurn()
    {
        var schedule = Schedule([Walk(0f, 0f, 4f), Open(QuarterTurn), Walk(0f, 0f, 8f, start: 2.1)]);

        // The turn is 2 to 2.25, past the 2.1 wanted.
        BlockIs(schedule, 1, 2.0, 2.25);
        BlockIs(schedule, 2, 2.25, 4.25);
        Shows(schedule, 2.2, Activity.TurningLeft, 2.0);
        Shows(schedule, 2.25, Activity.Walking, 2.25);
    }

    [Fact]
    public void AnEmoteOfSecondsEndsAndTheActorStands()
    {
        var schedule = Schedule([new EmoteAction(null, Wave, new EmoteLength.Seconds(6.0))]);

        BlockIs(schedule, 0, 0.0, 6.0);
        Assert.False(schedule.Endless);
        Assert.Equal(6.0, schedule.End, Seconds);
        Shows(schedule, 6.0, Activity.Standing, 6.0);
    }

    [Theory]
    // 1.5 s a run.
    [InlineData(Wave, 1, 1.5)]
    [InlineData(Wave, 3, 4.5)]
    // 0.5 s of opening, once, and 2 s a run.
    [InlineData(Sit, 1, 2.5)]
    [InlineData(Sit, 3, 6.5)]
    public void AnEmoteOfTimesLastsItsOpeningAndThatManyRuns(uint emote, int times, double seconds)
    {
        var action = new EmoteAction(null, emote, new EmoteLength.Times(times));
        var schedule = Schedule([action, Walk(0f, 0f, 4f)]);

        BlockIs(schedule, 0, 0.0, seconds);
        Shows(schedule, seconds - 0.01, Activity.Emoting, 0.0);
        Shows(schedule, seconds, Activity.Walking, seconds);
    }

    [Fact]
    public void AnEmotesRunsComeAfterItsTurn() =>
        // A 0.25 s turn and two runs of 1.5 s.
        BlockIs(Schedule([Waves(2, QuarterTurn)]), 0, 0.0, 3.25);

    [Fact]
    public void AnEmoteRepeatsUnlessItIsOneRun()
    {
        Assert.False(new EmoteAction(null, Wave, new EmoteLength.Times(1)).Repeats);
        Assert.True(new EmoteAction(null, Wave, new EmoteLength.Times(2)).Repeats);
        Assert.True(new EmoteAction(null, Wave, new EmoteLength.Seconds(1.0)).Repeats);
        Assert.True(new EmoteAction(null, Wave, new EmoteLength.Open()).Repeats);
    }

    [Fact]
    public void BeforeTheFirstActionTheActorStandsAtTheStart()
    {
        var schedule = Schedule([Walk(0f, 0f, 4f, start: 3.0)], 1f);

        BlockIs(schedule, 0, 3.0, 5.0);
        Shows(schedule, 1.0, Activity.Standing, 0.0);
        Assert.Null(schedule.At(1.0).ActionIndex);
        IsAt(schedule, 1.0, 0f, 0f, 0f);
        Faces(schedule, 1.0, 1f);
        Shows(schedule, 3.0, Activity.Walking, 3.0);
    }

    [Fact]
    public void TimesBelowZeroAnswerAsZero()
    {
        var schedule = Schedule([Walk(4f, 0f, 0f)]);

        Assert.Equal(schedule.At(0.0), schedule.At(-1.0));
        Shows(schedule, -1.0, Activity.Walking, 0.0);
        IsAt(schedule, -1.0, 0f, 0f, 0f);
        Faces(schedule, -1.0, 0f);
    }

    [Fact]
    public void WithNoActionsTheActorStandsAtTheStart()
    {
        var schedule = new ActorSchedule(new Actor(new Vector3(1f, 2f, 3f), 1f, []), Runs);

        Assert.Empty(schedule.Blocks);
        Assert.Equal(0.0, schedule.End, Seconds);
        Assert.False(schedule.Endless);
        Shows(schedule, 5.0, Activity.Standing, 0.0);
        Assert.Null(schedule.At(5.0).ActionIndex);
        IsAt(schedule, 5.0, 1f, 2f, 3f);
        Faces(schedule, 5.0, 1f);
    }

    [Fact]
    public void AnActionJoinedToAnOpenEmoteIsRefused() =>
        Assert.Throws<ArgumentException>(() => Schedule([Open(), Walk(0f, 0f, 4f)]));

    [Fact]
    public void AMovesOwnSpeedIsUsedInPlaceOfItsGaits()
    {
        // 4 yalms at 4 a second is 1 s, at twice a walk's 2, so half a second in the animation is 1 s on.
        var walk = Schedule([Walk(0f, 0f, 4f) with { Speed = 4f }]);
        BlockIs(walk, 0, 0.0, 1.0);
        IsAt(walk, 0.5, 0f, 0f, 2f);
        Assert.Equal(1.0, walk.At(0.5).Into, Seconds);
        Assert.Equal(2f, walk.At(0.5).Pace, 0.0001f);

        // 6.3 yalms at 3.15 a second is 2 s, at half a run's 6.3.
        var run = Schedule([Run(0f, 0f, 6.3f) with { Speed = 3.15f }]);
        BlockIs(run, 0, 0.0, 2.0);
        Assert.Equal(0.5, run.At(1.0).Into, Seconds);
        Assert.Equal(0.5f, run.At(1.0).Pace, 0.0001f);
    }

    [Fact]
    public void AWalkThatCarriesOnAtAnotherSpeedKeepsItsPlaceInTheStride()
    {
        var schedule = Schedule([Walk(0f, 0f, 4f), Walk(0f, 0f, 8f) with { Speed = 4f }]);

        // 2 s at 2 yalms a second, then 1 s at 4. At 2.5, 2 s at the walk's own pace and 0.5 s at twice it: 3.
        BlockIs(schedule, 0, 0.0, 2.0);
        BlockIs(schedule, 1, 2.0, 3.0);
        foreach (var (time, into) in new[] { (1.0, 1.0), (2.0, 2.0), (2.5, 3.0) })
        {
            Shows(schedule, time, Activity.Walking, 0.0);
            Assert.Equal(into, schedule.At(time).Into, Seconds);
        }
    }

    [Fact]
    public void HowFarIntoAnAnimationCountsFromWhereItBegan()
    {
        var schedule = Schedule([Emote(QuarterTurn, 1.0)]);

        // Standing to 1, turning to 1.25, emoting to 4.25, then standing.
        foreach (var (time, into) in new[] { (0.4, 0.4), (1.2, 0.2), (2.25, 1.0), (6.25, 2.0) })
        {
            Assert.Equal(into, schedule.At(time).Into, Seconds);
            Assert.Equal(1f, schedule.At(time).Pace, 0.0001f);
        }
    }

    [Fact]
    public void AnActionsOwnTurnSpeedIsUsedInPlaceOfTheSchedules()
    {
        // A quarter turn at half a turn a second is 0.5 s, before an emote and after a move.
        var emote = Schedule([Emote(QuarterTurn) with { TurnSpeed = MathF.PI }]);
        BlockIs(emote, 0, 0.0, 3.5);
        Faces(emote, 0.25, MathF.PI / 4f);
        BlockIs(Schedule([Walk(0f, 0f, 4f, QuarterTurn) with { TurnSpeed = MathF.PI }]), 0, 0.0, 2.5);
    }

    [Fact]
    public void AnEmoteActsOnceItsTurnIsDoneAndAMoveFromItsStart()
    {
        // The walk is 1 to 3 and turns to 3.25; the emote turns back from 5 to 5.25.
        var schedule = Schedule([Walk(0f, 0f, 4f, QuarterTurn, 1.0), Emote(0f, 5.0)]);

        Assert.Equal(1.0, schedule.Blocks[0].Acts, Seconds);
        Assert.Equal(5.25, schedule.Blocks[1].Acts, Seconds);
    }

    [Theory]
    // Sit begun at 1 opens to 1.5, and its runs end at 3.5, 5.5 and on.
    [InlineData(0.0, 3.5)]
    [InlineData(3.4, 3.5)]
    [InlineData(3.5, 3.5)]
    // Under a millisecond over counts as the same.
    [InlineData(3.5005, 3.5)]
    [InlineData(3.502, 5.5)]
    [InlineData(3.6, 5.5)]
    public void ARunsEndIsTheOneTheTimeIsInOrTheFirst(double time, double end)
    {
        var schedule = Schedule([new EmoteAction(1.0, Sit, new EmoteLength.Open())]);

        Assert.Equal(end, schedule.RunEnd(0, time), 0.0001);
    }

    [Theory]
    // 0.5 s of opening and 0.1 s of run.
    [InlineData(0.5, 0.0, 0.6)]
    [InlineData(0.5, -1.0, 0.6)]
    [InlineData(0.5, 0.05, 0.6)]
    [InlineData(0.5, double.NaN, 0.6)]
    [InlineData(0.5, double.PositiveInfinity, 0.6)]
    // No opening and 1 s of run.
    [InlineData(-1.0, 1.0, 1.0)]
    [InlineData(double.NaN, 1.0, 1.0)]
    [InlineData(double.PositiveInfinity, 1.0, 1.0)]
    public void ARunIsAtLeastATenthOfASecondAndAnOpeningAtLeastNone(double opening, double seconds, double end)
    {
        var actor = new Actor(Vector3.Zero, 0f, [Waves(1)]);
        var schedule = new ActorSchedule(actor, _ => new EmoteRun(opening, seconds));

        BlockIs(schedule, 0, 0.0, end);
        Assert.Equal(end, schedule.RunOf(0).EndOf(1), 0.0001);
    }

    [Fact]
    public void WithKeepsTheRuns()
    {
        var actor = new Actor(Vector3.Zero, 0f, [Walk(0f, 0f, 4f, QuarterTurn), Waves(1), Run(0f, 0f, 8f)]);
        var schedule = Schedule([]).With(actor);

        // 2 s of walking and a 0.25 s turn, a 1.5 s run of Wave, and 4 yalms at 4 a second.
        Assert.Same(actor, schedule.Actor);
        BlockIs(schedule, 0, 0.0, 2.25);
        BlockIs(schedule, 1, 2.25, 3.75);
        BlockIs(schedule, 2, 3.75, 4.75);
    }

    [Fact]
    public void AWalkIsTwoYalmsASecondAndARunSixPointThreeUnlessGiven()
    {
        Assert.Equal(2f, GaitSpeeds.Default.Of(Gait.Walk), 0.0001f);
        Assert.Equal(6.3f, GaitSpeeds.Default.Of(Gait.Run), 0.0001f);

        // 4 yalms at 2 is 2 s, and 12.6 at 6.3 is 2 s.
        var schedule = new ActorSchedule(
            new Actor(Vector3.Zero, 0f, [Walk(0f, 0f, 4f), Run(0f, 0f, 16.6f) with { Speed = null }]),
            Runs
        );
        BlockIs(schedule, 0, 0.0, 2.0);
        BlockIs(schedule, 1, 2.0, 4.0);
    }

    [Fact]
    [Trait("Category", "Property")]
    public void ASchedulesBlocksFollowOnAndItsActorNeverJumps()
    {
        Gen.Select(AnyActor, Gen.Double[0.0, 1.0].Array[40])
            .Sample(
                (actor, shares) =>
                {
                    var schedule = new ActorSchedule(actor, Runs);

                    Assert.Equal(Enumerable.Range(0, actor.Actions.Count), schedule.Blocks.Select(b => b.ActionIndex));
                    var end = 0.0;
                    foreach (var block in schedule.Blocks)
                    {
                        Assert.True(block.Start >= end && block.End >= block.Start, $"{block} after {end}");
                        end = block.End;
                    }

                    var fastest = actor
                        .Actions.OfType<MoveAction>()
                        .Select(m => m.Speed ?? 0f)
                        .Append(MathF.Max(GaitSpeeds.Default.Walk, GaitSpeeds.Default.Run))
                        .Max();

                    // Times throughout and a little past the end, and either side of where each block and each turn starts and ends.
                    var edges = schedule
                        .Blocks.SelectMany(b => new[] { b.Start, b.Start + 0.25, b.End - 0.25, b.End })
                        .Where(double.IsFinite);
                    var times = shares.Select(s => s * (schedule.End + 2.0)).Concat(edges);
                    var emoting = new Dictionary<int, (Vector3 Position, float Rotation)>();
                    foreach (var time in times)
                    {
                        var before = schedule.At(time - 0.0005);
                        var after = schedule.At(time + 0.0005);

                        // In 1 ms no more than the fastest move covers, and 0.01 yalms over.
                        var moved = CameraRotation.Sideways(after.Position - before.Position);
                        Assert.InRange(moved, 0f, (fastest * 0.001f) + 0.01f);

                        // The action under way is the block the time is in.
                        foreach (var (at, moment) in new[] { (time - 0.0005, before), (time + 0.0005, after) })
                        {
                            var t = Math.Max(at, 0.0);
                            var held = schedule
                                .Blocks.Where(b => b.Start <= t && t < b.End)
                                .Select(b => (int?)b.ActionIndex);
                            Assert.Equal(held.LastOrDefault(), moment.ActionIndex);
                        }

                        foreach (var moment in new[] { before, after }.Where(m => m.Activity == Activity.Emoting))
                        {
                            var place = (moment.Position, moment.Rotation);
                            Assert.Equal(emoting.GetValueOrDefault(moment.ActionIndex!.Value, place), place);
                            emoting[moment.ActionIndex.Value] = place;
                        }
                    }
                },
                iter: 1000,
                print: Kept<(Actor Actor, double[] Shares)>(x =>
                    $"{x.Actor}\n{string.Join("\n", x.Actor.Actions)}\nShares: {string.Join(", ", x.Shares)}"
                )
            );
    }

    [Fact]
    public void AWalkKeepsToTheGroundOnlyBetweenPlacesOnIt()
    {
        // From a start on the ground to a floating mark, then on to one on the ground: 2 s each at 2 yalms a second.
        var schedule = Schedule([Walk(4f, 1f, 0f, start: 0.0) with { Floats = true }, Walk(8f, 0f, 0f)]);

        Assert.False(schedule.At(1.0).Grounded);
        Assert.False(schedule.At(3.0).Grounded);
        Assert.True(schedule.At(5.0).Grounded);
    }

    [Fact]
    public void AMarkRaisedStraightAboveTheStartFloats()
    {
        // A mark 1 yalm straight above the start is no distance away on the ground, so the actor is left floating.
        var schedule = Schedule([Walk(0f, 1f, 0f, start: 0.0) with { Floats = true }]);
        Assert.False(schedule.At(1.0).Grounded);
    }

    [Fact]
    public void AFloatingStartFloatsUntilTheActorReachesTheGround()
    {
        var schedule = new ActorSchedule(
            new Actor(Vector3.UnitY, 0f, [Walk(4f, 0f, 0f, start: 1.0)]) { Floats = true },
            Runs
        );

        // Standing at the start, then walking 2 s from it, then standing at the mark.
        Assert.False(schedule.At(0.5).Grounded);
        Assert.False(schedule.At(2.0).Grounded);
        Assert.True(schedule.At(4.0).Grounded);
    }

    [Fact]
    public void AnExpressionFlagHoldsUntilTheNext()
    {
        var smiling = FlagEditing.AddExpression(Schedule([]).Actor, 1.0, Smile).Actor;
        var actor = FlagEditing.AddExpression(smiling, 3.0, Sad).Actor;
        var schedule = new ActorSchedule(actor, Runs);

        // Smile (69) holds from 1.0 until Sad (74) at 3.0; before the first flag the face is the game's own.
        Assert.Equal(ActorExpression.None, schedule.ExpressionAt(0.5));
        Assert.Equal(Smile, schedule.ExpressionAt(1.0));
        Assert.Equal(Smile, schedule.ExpressionAt(2.9));
        Assert.Equal(Sad, schedule.ExpressionAt(3.0));
    }

    [Fact]
    public void NoExpressionFlagsGiveNoExpression() => Assert.Null(Schedule([]).ExpressionAt(5.0));

    [Fact]
    public void ASittingFlagHoldsUntilTheNext()
    {
        var seated = FlagEditing.AddSitting(Schedule([]).Actor, 1.0, OnChair).Actor;
        var actor = FlagEditing.AddSitting(seated, 3.0, ActorSitting.Standing).Actor;
        var schedule = new ActorSchedule(actor, Runs);

        // Standing before the first flag, the chair from 1.0 until the Standing flag at 3.0.
        Assert.Equal(ActorSitting.Standing, schedule.SittingAt(0.5));
        Assert.Equal(OnChair, schedule.SittingAt(1.0));
        Assert.Equal(OnChair, schedule.SittingAt(2.9));
        Assert.Equal(ActorSitting.Standing, schedule.SittingAt(3.0));
    }

    [Fact]
    public void NoSittingFlagsGiveNoSitting() => Assert.Null(Schedule([]).SittingAt(5.0));

    [Fact]
    public void SeatedIsWhetherThereIsAKind()
    {
        Assert.True(OnChair.Seated);
        Assert.True(OnGround.Seated);
        Assert.False(ActorSitting.Standing.Seated);
    }

    [Fact]
    public void AnEmoteStartedInAChairPlaysItsChairVersion()
    {
        var schedule = Seated(Sitting(new Actor(Vector3.Zero, 0f, [Waves(2)]), (0.0, OnChair)));

        // Wave has a chair version, whose runs are 2.5 s with no opening: two of them end at 5.0.
        Assert.Equal(new EmoteVersion(Wave, false, SeatKind.Chair), schedule.VersionOf(0));
        Assert.Equal(new EmoteRun(0.0, 2.5), schedule.FullRunOf(0));
        BlockIs(schedule, 0, 0.0, 5.0);
    }

    [Fact]
    public void AFlagAtAnEmotesVeryStartSeatsIt()
    {
        var schedule = Seated(Sitting(new Actor(Vector3.Zero, 0f, [Waves(1, start: 1.0)]), (1.0, OnChair)));

        // The chair holds from 1.0, when Wave starts, so it plays its chair version: one 2.5 s run, ending at 3.5.
        Assert.Equal(SeatKind.Chair, schedule.VersionOf(0).Seat);
        BlockIs(schedule, 0, 1.0, 3.5);
    }

    [Fact]
    public void AnEmoteWithNoVersionForTheKindPlaysStanding()
    {
        var schedule = Seated(Sitting(new Actor(Vector3.Zero, 0f, [Waves(1), Once(start: 2.0)]), (0.0, OnGround)));

        // Wave has no ground version, so it's the standing one: 1.5 s.
        Assert.Equal(new EmoteVersion(Wave, false), schedule.VersionOf(0));
        BlockIs(schedule, 0, 0.0, 1.5);
    }

    [Fact]
    public void AnEmoteNotOfferedPlaysAsItAlwaysHas()
    {
        var sit = new EmoteAction(null, Sit, new EmoteLength.Times(1));
        var schedule = Seated(Sitting(new Actor(Vector3.Zero, 0f, [sit]), (0.0, OnChair)));

        // Sit isn't offered, so a block of it is its own version: 0.5 s of opening and a 2 s run.
        Assert.Equal(new EmoteVersion(Sit, false), schedule.VersionOf(0));
        BlockIs(schedule, 0, 0.0, 2.5);
    }

    [Fact]
    public void AnEmoteStandsWithNoEmotesToKnowItBy()
    {
        var actor = Sitting(new Actor(Vector3.Zero, 0f, [Waves(1)]), (0.0, OnChair));
        var schedule = new ActorSchedule(actor, SeatedRuns);

        // Without the game's emotes nothing plays seated: Wave's standing run of 1.5 s.
        Assert.Null(schedule.VersionOf(0).Seat);
        BlockIs(schedule, 0, 0.0, 1.5);
    }

    [Fact]
    public void ASeatedEmoteIsntTurnedToItsTarget()
    {
        var actor = Targeting(Sitting(new Actor(Vector3.Zero, 0f, [Waves(1)]), (0.0, OnChair)), (0.0, RowTwo));
        var schedule = Seated(actor, RowTwoAt(new Vector3(3f, 0f, 3f)));

        // Row 2 is π/4 to the left, but seated there's no turn: the aimed chair version acts at 0 facing 0 and runs 2.5 s.
        Assert.Equal(new EmoteVersion(Wave, true, SeatKind.Chair), schedule.VersionOf(0));
        Assert.Equal(RowTwo, schedule.AimOf(0));
        Assert.Equal(0.0, schedule.Blocks[0].Acts, Seconds);
        Faces(schedule, 1.0, 0f);
        BlockIs(schedule, 0, 0.0, 2.5);
    }

    [Fact]
    public void ASeatedEmoteStillTurnsToItsOwnRotation()
    {
        var schedule = Seated(Sitting(new Actor(Vector3.Zero, 0f, [Waves(1, QuarterTurn)]), (0.0, OnChair)));

        // A quarter turn at a whole turn a second takes 0.25 s; then one 2.5 s chair run, ending at 2.75.
        Assert.Equal(0.25, schedule.Blocks[0].Acts, Seconds);
        Shows(schedule, 0.1, Activity.TurningLeft, 0.0);
        Faces(schedule, 1.0, QuarterTurn);
        BlockIs(schedule, 0, 0.0, 2.75);
    }

    [Fact]
    public void AFlagInsideASeatedEmoteLeavesItsVersionAndLength()
    {
        var schedule = Seated(Sitting(new Actor(Vector3.Zero, 0f, [Waves(2)]), (0.0, OnChair), (1.0, OnGround)));

        // Decided at its start in the chair: two 2.5 s chair runs, to 5.0, though the ground holds from 1.0.
        Assert.Equal(SeatKind.Chair, schedule.VersionOf(0).Seat);
        BlockIs(schedule, 0, 0.0, 5.0);
    }

    [Fact]
    public void AVersionsRunIsHeldAsAnActionsIs()
    {
        var schedule = new ActorSchedule(Schedule([]).Actor, _ => new EmoteRun(-1.0, 0.0));

        // An opening below 0 is none, and a run under a tenth of a second is a tenth.
        Assert.Equal(new EmoteRun(0.0, 0.1), schedule.RunOf(new EmoteVersion(Sit, false)));
        // Sit opens 0.5 s and runs 2 s.
        Assert.Equal(new EmoteRun(0.5, 2.0), Seated(Schedule([]).Actor).RunOf(new EmoteVersion(Sit, false)));
    }

    [Fact]
    public void WithAndPlainKeepTheEmotes()
    {
        var seated = Seated(Targeting(Sitting(Schedule([]).Actor, (0.0, OnChair)), (0.0, ActorTarget.Nobody)));
        var actor = seated.Actor with { Actions = [Waves(1)] };

        // Both still play Wave's 2.5 s chair version.
        BlockIs(seated.With(actor), 0, 0.0, 2.5);
        BlockIs(seated.With(actor).Plain, 0, 0.0, 2.5);
    }
}
