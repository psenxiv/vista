using System.Numerics;
using Vista.Core.Choreography;
using Vista.Core.Session;
using Xunit;
using static Vista.Tests.Choreography.ChoreographyFixtures;

namespace Vista.Tests.Choreography;

public class ChoreographyHistoryTests
{
    private readonly ActorRows rows = new();
    private readonly EditOrder order = new();
    private readonly ChoreographyHistory history;

    public ChoreographyHistoryTests() => history = new ChoreographyHistory(rows, order);

    private static Func<uint, EmoteRun> TheirRuns(ActorEntry entry) => Runs;

    /// <summary>A row with one emote that starts at <paramref name="start"/>.</summary>
    private int Row(double start = 0.0) => rows.Add(Someone, Schedule([Emote(start: start)]));

    private void StartsAt(int row, double start) => rows.Set(row, new Actor(Vector3.Zero, 0f, [Emote(start: start)]));

    private void StartIs(int row, double start) =>
        Assert.Equal(start, rows.Find(row)!.Schedule.Actor.Actions[0].Start!.Value, 1e-9);

    private bool Undo() => history.Undo(TheirRuns);

    private bool Redo() => history.Redo(TheirRuns);

    private void StampsAre(long? undo, long? redo)
    {
        Assert.Equal(undo, history.UndoStamp);
        Assert.Equal(redo, history.RedoStamp);
    }

    [Fact]
    public void AChangeIsOneStep()
    {
        var row = Row();

        history.Change(() =>
        {
            StartsAt(row, 1.0);
            StartsAt(row, 2.0);
        });

        StampsAre(undo: 1, redo: null);
        Assert.True(Undo());
        StartIs(row, 0.0);
        StampsAre(undo: null, redo: 2);
        Assert.False(Undo());
        Assert.True(Redo());
        StartIs(row, 2.0);
        StampsAre(undo: 3, redo: null);
        Assert.False(Redo());
    }

    [Fact]
    public void SelectingAndSayingWhoTheyAreAreNotSteps()
    {
        var row = Row();

        history.Change(() =>
        {
            rows.SelectAction(row, 0);
            rows.SetWho(row, Someone with { Index = 240 });
        });

        StampsAre(undo: null, redo: null);
        Assert.Equal(0, order.LastEdit);
    }

    [Fact]
    public void RedoingDuringAHoldThatChangedNothingEndsIt()
    {
        var row = Row();
        history.Change(() => StartsAt(row, 1.0));
        Undo();
        history.Hold();

        Assert.True(Redo());
        history.Release();

        // The redo isn't a step of its own.
        Assert.True(Undo());
        Assert.False(Undo());
    }

    [Fact]
    public void ReassigningIsAStepEvenToOneJustTheSame()
    {
        var row = Row();

        history.Change(() => rows.Reassign(row, Someone, _ => default));

        StampsAre(undo: 1, redo: null);
        Assert.True(Undo());
        Assert.Equal(0, rows.Find(row)!.Casting);
    }

    [Fact]
    public void ARowWithNoActionsIsNotAStep()
    {
        history.Change(() => rows.Add(Someone, Schedule([])));

        StampsAre(undo: null, redo: null);
    }

    [Fact]
    public void AChangeBackToTheSameValuesIsNotAStep()
    {
        var row = Row(1.0);

        history.Change(() => StartsAt(row, 1.0));

        StampsAre(undo: null, redo: null);
    }

    /// <summary>Each way a row's actor can be changed.</summary>
    public static TheoryData<Vector3, float, ActorAction[]> Changes =>
        new()
        {
            { Vector3.UnitX, 0f, [Emote(start: 0.0)] },
            { Vector3.Zero, 1f, [Emote(start: 0.0)] },
            { Vector3.Zero, 0f, [Waves(2, start: 0.0)] },
            { Vector3.Zero, 0f, [Emote(start: 0.0), Emote()] },
        };

    [Theory]
    [MemberData(nameof(Changes))]
    public void AChangeOfAnythingAboutAnActorIsAStep(Vector3 position, float rotation, ActorAction[] actions)
    {
        var row = Row();
        var before = rows.Find(row)!.Schedule.Actor;

        history.Change(() => rows.Set(row, new Actor(position, rotation, actions)));

        Assert.True(Undo());
        Assert.Same(before, rows.Find(row)!.Schedule.Actor);
    }

    [Fact]
    public void AChangeOfTheRowsOrderOrTheirIdsIsAStep()
    {
        var (first, second) = (Row(), Row());
        var entries = rows.Snapshot().Actors;

        history.Change(() => rows.Restore(new ChoreographySnapshot([entries[1], entries[0]], null, null), TheirRuns));

        Assert.Equal([second, first], rows.Rows.Select(r => r.Id));
        Assert.True(Undo());
        Assert.Equal([first, second], rows.Rows.Select(r => r.Id));
    }

    [Fact]
    public void AHoldWithThreeChangesIsOneStep()
    {
        var row = Row();

        history.Hold();
        history.Change(() => StartsAt(row, 1.0));
        history.Change(() => StartsAt(row, 2.0));
        history.Change(() => StartsAt(row, 3.0));
        Assert.Equal(0, order.LastEdit);
        history.Release();

        StampsAre(undo: 1, redo: null);
        Assert.True(Undo());
        StartIs(row, 0.0);
        Assert.False(Undo());
    }

    [Fact]
    public void AHoldWithNoChangeOrOneThatWentBackIsNoStep()
    {
        var row = Row();

        history.Hold();
        history.Release();
        history.Hold();
        history.Change(() => StartsAt(row, 1.0));
        history.Change(() => StartsAt(row, 0.0));
        history.Release();

        StampsAre(undo: null, redo: null);
    }

    [Fact]
    public void HoldingAgainDuringAHoldKeepsWhereItBegan()
    {
        var row = Row();

        history.Hold();
        history.Change(() => StartsAt(row, 1.0));
        history.Hold();
        history.Change(() => StartsAt(row, 2.0));
        history.Release();
        history.Release();

        Assert.Equal(1, order.LastEdit);
        Undo();
        StartIs(row, 0.0);
    }

    [Fact]
    public void AChangeWithinAChangeIsPartOfIt()
    {
        var row = Row();

        history.Change(() =>
        {
            StartsAt(row, 1.0);
            history.Change(() => StartsAt(row, 2.0));
        });

        Assert.Equal(1, order.LastEdit);
        Undo();
        StartIs(row, 0.0);
    }

    [Fact]
    public void AChangeThatFailsPartWayIsStillAStep()
    {
        var row = Row();

        Assert.Throws<InvalidOperationException>(() =>
            history.Change(() =>
            {
                StartsAt(row, 1.0);
                throw new InvalidOperationException();
            })
        );

        StampsAre(undo: 1, redo: null);
        Undo();
        StartIs(row, 0.0);
    }

    [Fact]
    public void AHoldThatChangedSomethingIsLaterThanAnyStepAndLeavesNothingToRedo()
    {
        var row = Row();
        history.Change(() => StartsAt(row, 1.0));
        history.Change(() => StartsAt(row, 2.0));
        Undo();
        // Recorded at 1 and 2, and the second undone at 3.
        StampsAre(undo: 1, redo: 3);

        history.Hold();
        StampsAre(undo: 1, redo: 3);
        history.Change(() => StartsAt(row, 5.0));

        StampsAre(undo: long.MaxValue, redo: null);
    }

    [Fact]
    public void UndoingDuringAHoldTakesBackTheHold()
    {
        var row = Row();
        history.Change(() => StartsAt(row, 1.0));
        history.Hold();
        history.Change(() => StartsAt(row, 2.0));

        Assert.True(Undo());

        StartIs(row, 1.0);
        history.Change(() => StartsAt(row, 4.0));
        history.Release();
        // The hold ended with the undo, so the change after it is a step of its own.
        Undo();
        StartIs(row, 1.0);
    }

    [Fact]
    public void RedoingDuringAHoldEndsItFirst()
    {
        var row = Row();
        history.Change(() => StartsAt(row, 1.0));
        Undo();
        history.Hold();
        history.Change(() => StartsAt(row, 2.0));

        Assert.False(Redo());

        StartIs(row, 2.0);
        Undo();
        StartIs(row, 0.0);
    }

    [Fact]
    public void DeletingARowsLastActionKeepsTheRowAndUndoingItBringsTheActionBack()
    {
        var (first, second) = (Row(), Row(2.0));
        rows.SelectAction(first, 0);
        history.Change(() => rows.Set(first, ActionEditing.Delete(rows.Find(first)!.Schedule, 0), action: -1));
        Assert.Equal([true, true], rows.Rows.Select(r => r.Listed));
        Assert.Equal(first, rows.Selected?.Id);
        Assert.Null(rows.SelectedAction);

        Assert.True(Undo());
        Assert.Single(rows.Find(first)!.Schedule.Actor.Actions);
        Assert.Equal((first, 0), (rows.Selected?.Id, rows.SelectedAction));

        Assert.True(Redo());
        Assert.Empty(rows.Find(first)!.Schedule.Actor.Actions);
        Assert.True(rows.Find(first)!.Listed);
    }

    [Fact]
    public void UndoingAnActorsFirstActionLeavesThemSelectedAndRedoingBringsItBack()
    {
        var row = rows.Add(Someone, Schedule([]));
        rows.Select(row);
        history.Change(() => rows.Set(row, new Actor(Vector3.Zero, 0f, [Emote(start: 0.0)]), 0));

        Undo();
        Assert.False(rows.Find(row)!.Listed);
        Assert.Equal((row, null), (rows.Selected?.Id, rows.SelectedAction));

        Redo();
        Assert.True(rows.Find(row)!.Listed);
        Assert.Equal((row, 0), (rows.Selected?.Id, rows.SelectedAction));
    }

    [Fact]
    public void UndoingAfterALengthWasMeasuredKeepsTheNewerLength()
    {
        var row = rows.Add(Someone, Schedule([Waves(2, start: 0.0)]));
        history.Change(() => rows.Set(row, new Actor(Vector3.Zero, 0f, [Waves(3, start: 0.0)])));
        rows.Relay(row, _ => new EmoteRun(1.0, 2.0));

        Undo();

        // An opening of 1 s and two runs of 2 s.
        BlockIs(rows.Find(row)!.Schedule, 0, 0.0, 5.0);
    }

    [Fact]
    public void AnEditElsewhereLeavesNothingToRedo()
    {
        var row = Row();
        history.Change(() => StartsAt(row, 1.0));
        Undo();

        new History<string>(order).Record("elsewhere");

        Assert.Null(history.RedoStamp);
        Assert.False(Redo());
        StartIs(row, 0.0);
    }
}
