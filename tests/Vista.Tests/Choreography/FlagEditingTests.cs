using System.Numerics;
using Vista.Core.Choreography;
using Xunit;
using static Vista.Tests.Choreography.ChoreographyFixtures;

namespace Vista.Tests.Choreography;

public class FlagEditingTests
{
    private static Actor Standing(params ChangePoint<ActorTarget>[] flags) =>
        new(Vector3.Zero, 0f, []) { Targets = new ChangePoints<ActorTarget>(flags) };

    // Flags at 1.0 (nobody), 2.0 (the camera) and 3.0 (row 5).
    private static Actor Three() =>
        Standing(
            new ChangePoint<ActorTarget>(1.0, ActorTarget.Nobody),
            new ChangePoint<ActorTarget>(2.0, ActorTarget.Camera),
            new ChangePoint<ActorTarget>(3.0, new TargetRow(5))
        );

    private static FlagAt Target(int index) => new(FlagLane.Target, index);

    // A camera flag and a Smile (69) flag, both at 1.0.
    private static Actor BothLanes() =>
        Standing(new ChangePoint<ActorTarget>(1.0, ActorTarget.Camera)) with
        {
            Expressions = new ChangePoints<ActorExpression>([new ChangePoint<ActorExpression>(1.0, Smile)]),
        };

    [Fact]
    public void AddPutsAFlagAtTheTime()
    {
        var (actor, flag) = FlagEditing.AddTarget(Standing(), 2.0, new TargetRow(7));

        Assert.Equal(0, flag);
        Assert.Equal([new ChangePoint<ActorTarget>(2.0, new TargetRow(7))], actor.Targets.Points);
    }

    [Fact]
    public void AddOfTheTargetAlreadyHoldingChangesNothing()
    {
        var before = Standing(new ChangePoint<ActorTarget>(2.0, new TargetRow(7)));

        var (actor, flag) = FlagEditing.AddTarget(before, 4.0, new TargetRow(7));

        Assert.Same(before, actor);
        Assert.Equal(-1, flag);
    }

    [Fact]
    public void AddOfNobodyWhereNoFlagHoldsChangesNothing()
    {
        var none = Standing();
        var three = Three();

        Assert.Equal((none, -1), FlagEditing.AddTarget(none, 2.0, ActorTarget.Nobody));
        Assert.Equal((three, -1), FlagEditing.AddTarget(three, 0.5, ActorTarget.Nobody));
    }

    [Fact]
    public void AddOfNobodyWhereAnotherHoldsPutsAFlagThere()
    {
        var (actor, flag) = FlagEditing.AddTarget(Three(), 2.5, ActorTarget.Nobody);

        // The camera holds from 2.0 to 3.0, so nobody goes in between, third.
        Assert.Equal(2, flag);
        Assert.Equal(
            [
                new ChangePoint<ActorTarget>(1.0, ActorTarget.Nobody),
                new ChangePoint<ActorTarget>(2.0, ActorTarget.Camera),
                new ChangePoint<ActorTarget>(2.5, ActorTarget.Nobody),
                new ChangePoint<ActorTarget>(3.0, new TargetRow(5)),
            ],
            actor.Targets.Points
        );
    }

    [Fact]
    public void MoveChangesOnlyTheTimeOfTheFlagAskedFor()
    {
        var (actor, flag) = FlagEditing.Move(Three(), Target(1), 2.5);

        // The camera's flag goes from 2.0 to 2.5, still between the other two.
        Assert.Equal(1, flag);
        Assert.Equal(
            [
                new ChangePoint<ActorTarget>(1.0, ActorTarget.Nobody),
                new ChangePoint<ActorTarget>(2.5, ActorTarget.Camera),
                new ChangePoint<ActorTarget>(3.0, new TargetRow(5)),
            ],
            actor.Targets.Points
        );
    }

    [Fact]
    public void MoveOfAFlagThatIsNotThereOrToItsOwnTimeChangesNothing()
    {
        var before = Three();

        Assert.Same(before, FlagEditing.Move(before, Target(3), 1.0).Actor);
        Assert.Same(before, FlagEditing.Move(before, Target(1), 2.0).Actor);
    }

    [Fact]
    public void SetChangesOnlyTheTargetOfTheFlagAskedFor()
    {
        var actor = FlagEditing.SetTarget(Three(), 0, new TargetRow(9));

        Assert.Equal(
            [
                new ChangePoint<ActorTarget>(1.0, new TargetRow(9)),
                new ChangePoint<ActorTarget>(2.0, ActorTarget.Camera),
                new ChangePoint<ActorTarget>(3.0, new TargetRow(5)),
            ],
            actor.Targets.Points
        );
    }

    [Fact]
    public void SetOfTheSameTargetOrAFlagThatIsNotThereChangesNothing()
    {
        var before = Three();

        Assert.Same(before, FlagEditing.SetTarget(before, 1, ActorTarget.Camera));
        Assert.Same(before, FlagEditing.SetTarget(before, 3, ActorTarget.Camera));
    }

    [Fact]
    public void DeleteTakesOnlyTheFlagAskedFor()
    {
        var actor = FlagEditing.Delete(Three(), Target(1));

        Assert.Equal(
            [
                new ChangePoint<ActorTarget>(1.0, ActorTarget.Nobody),
                new ChangePoint<ActorTarget>(3.0, new TargetRow(5)),
            ],
            actor.Targets.Points
        );
    }

    [Fact]
    public void DeleteOfTheLastFlagLeavesNone()
    {
        var actor = FlagEditing.Delete(Standing(new ChangePoint<ActorTarget>(1.0, ActorTarget.Camera)), Target(0));

        Assert.Equal(0, actor.Targets.Count);
    }

    [Fact]
    public void DeleteOfAFlagThatIsNotThereChangesNothing()
    {
        var before = Three();

        Assert.Same(before, FlagEditing.Delete(before, Target(-1)));
        Assert.Same(before, FlagEditing.Delete(before, Target(3)));
    }

    [Fact]
    public void AddingNoExpressionWhereNoneHoldsChangesNothing()
    {
        var before = Standing();

        var (actor, flag) = FlagEditing.AddExpression(before, 2.0, ActorExpression.None);

        Assert.Same(before, actor);
        Assert.Equal(-1, flag);
    }

    [Fact]
    public void AddingAnExpressionPutsAFlagOnItsOwnLane()
    {
        var (actor, flag) = FlagEditing.AddExpression(Three(), 2.0, Smile);

        // The expression lane had no flags, so Smile is its first; the targets keep their three.
        Assert.Equal(0, flag);
        Assert.Equal([new ChangePoint<ActorExpression>(2.0, Smile)], actor.Expressions.Points);
        Assert.Equal(Three().Targets, actor.Targets);
    }

    [Fact]
    public void SettingAnExpressionChangesOnlyThatFlag()
    {
        var actor = FlagEditing.SetExpression(BothLanes(), 0, Sad);

        Assert.Equal([new ChangePoint<ActorExpression>(1.0, Sad)], actor.Expressions.Points);
        Assert.Equal(BothLanes().Targets, actor.Targets);
    }

    [Fact]
    public void MovingAnExpressionFlagLeavesTargetsAlone()
    {
        var before = BothLanes();

        var (actor, flag) = FlagEditing.Move(before, new FlagAt(FlagLane.Expression, 0), 4.0);

        Assert.Equal(0, flag);
        Assert.Equal(before.Targets, actor.Targets);
        Assert.Equal([new ChangePoint<ActorExpression>(4.0, Smile)], actor.Expressions.Points);
    }

    [Fact]
    public void DeletingByLaneTakesOnlyThatLanesFlag()
    {
        var actor = FlagEditing.Delete(BothLanes(), Target(0));

        Assert.Equal(0, actor.Targets.Count);
        Assert.Equal([new ChangePoint<ActorExpression>(1.0, Smile)], actor.Expressions.Points);
    }

    [Fact]
    public void CountIsOfTheLaneAskedFor()
    {
        var actor = BothLanes() with { Targets = Three().Targets };

        Assert.Equal(3, FlagEditing.Count(actor, FlagLane.Target));
        Assert.Equal(1, FlagEditing.Count(actor, FlagLane.Expression));
    }

    [Fact]
    public void ALaneThatIsNotThereIsRefused()
    {
        // FlagLane has three values, 0 to 2, so 3 is none of them.
        var lane = (FlagLane)3;

        Assert.Throws<ArgumentOutOfRangeException>(() => FlagEditing.Count(BothLanes(), lane));
        Assert.Throws<ArgumentOutOfRangeException>(() => FlagEditing.Delete(BothLanes(), new FlagAt(lane, 0)));
        Assert.Throws<ArgumentOutOfRangeException>(() => FlagEditing.Move(BothLanes(), new FlagAt(lane, 0), 2.0));
    }

    private static Actor Sat(params ChangePoint<ActorSitting>[] flags) =>
        Standing() with
        {
            Sitting = new ChangePoints<ActorSitting>(flags),
        };

    [Fact]
    public void AddingStandingWhereNoSittingHoldsChangesNothing()
    {
        var before = Standing();

        var (actor, flag) = FlagEditing.AddSitting(before, 2.0, ActorSitting.Standing);

        Assert.Same(before, actor);
        Assert.Equal(-1, flag);
    }

    [Fact]
    public void AddingASittingPutsAFlagOnItsOwnLane()
    {
        var (actor, flag) = FlagEditing.AddSitting(Three(), 2.0, OnChair);

        Assert.Equal(0, flag);
        Assert.Equal([new ChangePoint<ActorSitting>(2.0, OnChair)], actor.Sitting.Points);
        Assert.Equal(Three().Targets, actor.Targets);
    }

    [Fact]
    public void AGroundSittingIsWrittenWithNoHeightOrDepth()
    {
        var (added, _) = FlagEditing.AddSitting(Three(), 2.0, new ActorSitting(SeatKind.Ground, 1, 0.2f, 0.3f));
        var set = FlagEditing.SetSitting(
            Sat(new ChangePoint<ActorSitting>(1.0, OnChair)),
            0,
            new ActorSitting(SeatKind.Ground, 1, 0.2f, 0.3f)
        );

        Assert.Equal(new ActorSitting(SeatKind.Ground, 1), added.Sitting.Points[0].Value);
        Assert.Equal(new ActorSitting(SeatKind.Ground, 1), set.Sitting.Points[0].Value);
    }

    [Fact]
    public void AChairSittingKeepsItsHeightAndDepth()
    {
        var (actor, _) = FlagEditing.AddSitting(Three(), 2.0, new ActorSitting(SeatKind.Chair, 1, 0.2f, 0.3f));

        Assert.Equal(new ActorSitting(SeatKind.Chair, 1, 0.2f, 0.3f), actor.Sitting.Points[0].Value);
    }

    [Fact]
    public void ChangingOnlyThePoseWhereAChairHoldsAddsAFlagWithTheRestAsItHolds()
    {
        var held = new ActorSitting(SeatKind.Chair, 4, 0.2f, 0.3f);
        var before = Sat(new ChangePoint<ActorSitting>(1.0, held));

        var (actor, flag) = FlagEditing.AddSitting(before, 3.0, held with { Pose = 0 });

        Assert.Equal(1, flag);
        Assert.Equal(
            [new ChangePoint<ActorSitting>(1.0, held), new ChangePoint<ActorSitting>(3.0, held with { Pose = 0 })],
            actor.Sitting.Points
        );
    }

    [Fact]
    public void ChangingThePoseAtAFlagsOwnTimeChangesThatFlag()
    {
        var held = new ActorSitting(SeatKind.Chair, 4, 0.2f, 0.3f);
        var before = Sat(new ChangePoint<ActorSitting>(1.0, held));

        var (actor, flag) = FlagEditing.AddSitting(before, 1.0, held with { Pose = 3 });

        Assert.Equal(0, flag);
        Assert.Equal([new ChangePoint<ActorSitting>(1.0, held with { Pose = 3 })], actor.Sitting.Points);
    }

    [Fact]
    public void AddingStandingWhereASittingHoldsPutsAFlag()
    {
        var (actor, flag) = FlagEditing.AddSitting(
            Sat(new ChangePoint<ActorSitting>(1.0, OnChair)),
            3.0,
            ActorSitting.Standing
        );

        Assert.Equal(1, flag);
        Assert.Equal(ActorSitting.Standing, actor.Sitting.Points[1].Value);
    }

    [Fact]
    public void AddingTheSittingAlreadyHoldingChangesNothing()
    {
        var before = Sat(new ChangePoint<ActorSitting>(1.0, OnChair));

        var (actor, flag) = FlagEditing.AddSitting(before, 3.0, OnChair);

        Assert.Same(before, actor);
        Assert.Equal(-1, flag);
    }

    [Fact]
    public void SettingASittingChangesOnlyThatFlag()
    {
        var before = Sat(
            new ChangePoint<ActorSitting>(1.0, OnChair),
            new ChangePoint<ActorSitting>(3.0, ActorSitting.Standing)
        );

        var actor = FlagEditing.SetSitting(before, 0, OnGround);

        Assert.Equal(
            [new ChangePoint<ActorSitting>(1.0, OnGround), new ChangePoint<ActorSitting>(3.0, ActorSitting.Standing)],
            actor.Sitting.Points
        );
        Assert.Same(before, FlagEditing.SetSitting(before, 0, OnChair));
        Assert.Same(before, FlagEditing.SetSitting(before, 2, OnGround));
    }

    [Fact]
    public void MovingASittingFlagLeavesTheOtherLanesAlone()
    {
        var before = Sat(new ChangePoint<ActorSitting>(1.0, OnChair)) with { Targets = Three().Targets };

        var (actor, flag) = FlagEditing.Move(before, new FlagAt(FlagLane.Sitting, 0), 4.0);

        Assert.Equal(0, flag);
        Assert.Equal(before.Targets, actor.Targets);
        Assert.Equal([new ChangePoint<ActorSitting>(4.0, OnChair)], actor.Sitting.Points);
    }

    [Fact]
    public void DeletingASittingFlagLeavesTheOtherLanesAlone()
    {
        var before = Sat(new ChangePoint<ActorSitting>(1.0, OnChair)) with { Targets = Three().Targets };

        var actor = FlagEditing.Delete(before, new FlagAt(FlagLane.Sitting, 0));

        Assert.Equal(0, actor.Sitting.Count);
        Assert.Equal(3, actor.Targets.Count);
        Assert.Same(before, FlagEditing.Delete(before, new FlagAt(FlagLane.Sitting, 1)));
    }

    [Fact]
    public void CountOfTheSittingLaneCountsItsFlags()
    {
        var actor = Sat(
            new ChangePoint<ActorSitting>(1.0, OnChair),
            new ChangePoint<ActorSitting>(2.0, ActorSitting.Standing)
        );

        Assert.Equal(2, FlagEditing.Count(actor, FlagLane.Sitting));
        Assert.Equal(0, FlagEditing.Count(actor, FlagLane.Target));
    }
}
