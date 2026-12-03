using System.Numerics;
using Vista.Core.Choreography;
using Xunit;

namespace Vista.Tests.Choreography;

public class TargetEditingTests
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

    [Fact]
    public void AddPutsAFlagAtTheTime()
    {
        var (actor, flag) = TargetEditing.Add(Standing(), 2.0, new TargetRow(7));

        Assert.Equal(0, flag);
        Assert.Equal([new ChangePoint<ActorTarget>(2.0, new TargetRow(7))], actor.Targets.Points);
    }

    [Fact]
    public void AddOfTheTargetAlreadyHoldingChangesNothing()
    {
        var before = Standing(new ChangePoint<ActorTarget>(2.0, new TargetRow(7)));

        var (actor, flag) = TargetEditing.Add(before, 4.0, new TargetRow(7));

        Assert.Same(before, actor);
        Assert.Equal(-1, flag);
    }

    [Fact]
    public void AddOfNobodyWhereNoFlagHoldsChangesNothing()
    {
        var none = Standing();
        var three = Three();

        Assert.Equal((none, -1), TargetEditing.Add(none, 2.0, ActorTarget.Nobody));
        Assert.Equal((three, -1), TargetEditing.Add(three, 0.5, ActorTarget.Nobody));
    }

    [Fact]
    public void AddOfNobodyWhereAnotherHoldsPutsAFlagThere()
    {
        var (actor, flag) = TargetEditing.Add(Three(), 2.5, ActorTarget.Nobody);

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
        var (actor, flag) = TargetEditing.Move(Three(), 1, 2.5);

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

        Assert.Same(before, TargetEditing.Move(before, 3, 1.0).Actor);
        Assert.Same(before, TargetEditing.Move(before, 1, 2.0).Actor);
    }

    [Fact]
    public void SetChangesOnlyTheTargetOfTheFlagAskedFor()
    {
        var actor = TargetEditing.Set(Three(), 0, new TargetRow(9));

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

        Assert.Same(before, TargetEditing.Set(before, 1, ActorTarget.Camera));
        Assert.Same(before, TargetEditing.Set(before, 3, ActorTarget.Camera));
    }

    [Fact]
    public void DeleteTakesOnlyTheFlagAskedFor()
    {
        var actor = TargetEditing.Delete(Three(), 1);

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
        var actor = TargetEditing.Delete(Standing(new ChangePoint<ActorTarget>(1.0, ActorTarget.Camera)), 0);

        Assert.Equal(0, actor.Targets.Count);
    }

    [Fact]
    public void DeleteOfAFlagThatIsNotThereChangesNothing()
    {
        var before = Three();

        Assert.Same(before, TargetEditing.Delete(before, -1));
        Assert.Same(before, TargetEditing.Delete(before, 3));
    }
}
