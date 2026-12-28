using System.Numerics;
using Vista.Core.Choreography;
using Vista.Core.Session;
using Vista.Core.Tracks;
using Xunit;
using static Vista.Tests.Choreography.ChoreographyFixtures;
using static Vista.Tests.Fixtures;

namespace Vista.Tests.Choreography;

public class ChoreographyHistoryTests
{
    private readonly FollowedTimeline timeline = new();
    private readonly SessionState state;
    private readonly ActorRows rows;
    private readonly ChoreographyHistory history;

    public ChoreographyHistoryTests()
    {
        state = timeline.State;
        rows = timeline.Rows;
        history = timeline.History;
    }

    /// <summary>Writes the rows to the scene's selected choreography, as the Timeline does after each change.</summary>
    private void WriteThrough() => Assert.Equal(FollowOutcome.InStep, timeline.Follow());

    /// <summary>Puts the scene's selected choreography into the rows, as the Timeline does when it changes.</summary>
    private void Reload() => timeline.Reload();

    /// <summary>Runs a choreography operation as one step, writing the rows through before it and reading them back after.</summary>
    private void Operate(Func<string?> operation)
    {
        WriteThrough();
        history.Change(() =>
        {
            Assert.Null(operation());
            Reload();
        });
    }

    private void StartsAt(int row, double start) => rows.Set(row, new Actor(Vector3.Zero, 0f, [Emote(start: start)]));

    private void StartIs(int row, double start) =>
        Assert.Equal(start, rows.Find(row)!.Schedule.Actor.Actions[0].Start!.Value, 1e-9);

    private void StandsAt(int row, float x) =>
        rows.Set(row, rows.Find(row)!.Schedule.Actor with { Position = new Vector3(x, 0f, 0f) });

    private void StandsIn(int row, Vector3 world) => Near(world, rows.Find(row)!.Schedule.Actor.Position, 1e-5f);

    private IEnumerable<string> Names => state.Scene.Choreographies.Select(c => c.Name);

    private string SelectedName => ChoreographyEditing.Selected(state.Scene).Name;

    private bool Undo() => history.Undo();

    private bool Redo() => history.Redo();

    private void StampsAre(long? undo, long? redo)
    {
        Assert.Equal(undo, history.UndoStamp);
        Assert.Equal(redo, history.RedoStamp);
    }

    [Fact]
    public void AChangeIsOneStep()
    {
        var row = timeline.AddRow();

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
    public void ALabelIsOneStep()
    {
        var row = timeline.AddRow();
        void Shows(string name) => Assert.Equal(name, rows.Find(row)!.ShownName);

        history.Change(() => rows.SetLabel(row, "Lead"));
        history.Change(() => rows.SetLabel(row, ""));

        Assert.True(Undo());
        Shows("Lead");
        Assert.True(Undo());
        // With no label, their character's name.
        Shows("Wol");
        Assert.False(Undo());
        Assert.True(Redo());
        Shows("Lead");
        Assert.True(Redo());
        Shows("Wol");
    }

    [Fact]
    public void UndoingANewActorsFirstFlagTakesItAway()
    {
        var row = rows.Add(Someone, Schedule([]));
        rows.Select(row);
        var (added, flag) = FlagEditing.AddTarget(rows.Find(row)!.Schedule.Actor, 2.0, ActorTarget.Camera);

        history.Change(() => rows.Set(row, added, flag: new FlagAt(FlagLane.Target, flag)));
        Assert.True(rows.Find(row)!.Listed);
        Assert.True(Undo());

        var after = rows.Find(row)!;
        Assert.Equal(0, after.Schedule.Actor.Targets.Count);
        Assert.False(after.Listed);
    }

    [Fact]
    public void UndoingANewActorsFirstExpressionFlagTakesItAway()
    {
        var row = rows.Add(Someone, Schedule([]));
        rows.Select(row);
        var (added, flag) = FlagEditing.AddExpression(rows.Find(row)!.Schedule.Actor, 2.0, Smile);

        history.Change(() => rows.Set(row, added, flag: new FlagAt(FlagLane.Expression, flag)));
        Assert.True(rows.Find(row)!.Listed);
        Assert.True(Undo());

        var after = rows.Find(row)!;
        Assert.Equal(0, after.Schedule.Actor.Expressions.Count);
        Assert.False(after.Listed);
    }

    [Fact]
    public void UndoingAFlagTakesItAway()
    {
        var row = timeline.AddRow();
        history.Change(() => StartsAt(row, 1.0));

        history.Change(() =>
            rows.Set(row, FlagEditing.AddTarget(rows.Find(row)!.Schedule.Actor, 2.0, ActorTarget.Camera).Actor)
        );

        Assert.Equal(1, rows.Find(row)!.Schedule.Actor.Targets.Count);
        Assert.True(Undo());
        Assert.Equal(0, rows.Find(row)!.Schedule.Actor.Targets.Count);
        Assert.True(Redo());
        Assert.Equal(
            [new ChangePoint<ActorTarget>(2.0, ActorTarget.Camera)],
            rows.Find(row)!.Schedule.Actor.Targets.Points
        );
    }

    [Fact]
    public void SelectingAndSayingWhoTheyAreAreNotSteps()
    {
        var row = timeline.AddRow();

        history.Change(() =>
        {
            rows.SelectAction(row, 0);
            rows.SetWho(row, Someone with { Index = 240 });
        });

        StampsAre(undo: null, redo: null);
        Assert.Equal(0, state.EditOrder.LastEdit);
    }

    [Fact]
    public void RedoingDuringAHoldThatChangedNothingEndsIt()
    {
        var row = timeline.AddRow();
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
        var row = timeline.AddRow();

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
        var row = timeline.AddRow(1.0);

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
        timeline.AddRow();
        var before = Assert.Single(rows.Snapshot().Actors);

        history.Change(() => rows.Set(before.Id, new Actor(position, rotation, actions)));

        Assert.True(Undo());
        Assert.True(before.SameActions(Assert.Single(rows.Snapshot().Actors)));
    }

    [Fact]
    public void AChangeOfTheRowsOrderOrTheirIdsIsAStep()
    {
        var (first, second) = (timeline.AddRow(), timeline.AddRow());
        var entries = rows.Snapshot().Actors;

        history.Change(() => rows.Restore(new ChoreographySnapshot([entries[1], entries[0]], null, null), RunsOf));

        Assert.Equal([second, first], rows.Rows.Select(r => r.Id));
        Assert.True(Undo());
        Assert.Equal([first, second], rows.Rows.Select(r => r.Id));
    }

    [Fact]
    public void AHoldWithThreeChangesIsOneStep()
    {
        var row = timeline.AddRow();

        history.Hold();
        history.Change(() => StartsAt(row, 1.0));
        history.Change(() => StartsAt(row, 2.0));
        history.Change(() => StartsAt(row, 3.0));
        Assert.Equal(0, state.EditOrder.LastEdit);
        history.Release();

        StampsAre(undo: 1, redo: null);
        Assert.True(Undo());
        StartIs(row, 0.0);
        Assert.False(Undo());
    }

    [Fact]
    public void AHoldWithNoChangeOrOneThatWentBackIsNoStep()
    {
        var row = timeline.AddRow();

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
        var row = timeline.AddRow();

        history.Hold();
        history.Change(() => StartsAt(row, 1.0));
        history.Hold();
        history.Change(() => StartsAt(row, 2.0));
        history.Release();
        history.Release();

        Assert.Equal(1, state.EditOrder.LastEdit);
        Undo();
        StartIs(row, 0.0);
    }

    [Fact]
    public void AChangeWithinAChangeIsPartOfIt()
    {
        var row = timeline.AddRow();

        history.Change(() =>
        {
            StartsAt(row, 1.0);
            history.Change(() => StartsAt(row, 2.0));
        });

        Assert.Equal(1, state.EditOrder.LastEdit);
        Undo();
        StartIs(row, 0.0);
    }

    [Fact]
    public void AChangeThatFailsPartWayIsStillAStep()
    {
        var row = timeline.AddRow();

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
        var row = timeline.AddRow();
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
        var row = timeline.AddRow();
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
        var row = timeline.AddRow();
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
        var (first, second) = (timeline.AddRow(), timeline.AddRow(2.0));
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
    public void AnEditElsewhereLeavesNothingToRedo()
    {
        var row = timeline.AddRow();
        history.Change(() => StartsAt(row, 1.0));
        Undo();

        new History<string>(state.EditOrder).Record("elsewhere");

        Assert.Null(history.RedoStamp);
        Assert.False(Redo());
        StartIs(row, 0.0);
    }

    [Fact]
    public void NewRenameDuplicateAndDeleteAreSteps()
    {
        var row = timeline.AddRow();
        var first = state.Scene.SelectedChoreographyId;

        // New selects an empty one, so Wol's row goes; undoing it brings him back with the first selected.
        Operate(() => state.NewChoreography("Timeline 2"));
        Assert.Equal(["Timeline 1", "Timeline 2"], Names);
        Assert.Empty(rows.Snapshot().Actors);
        Assert.True(Undo());
        Assert.Equal(["Timeline 1"], Names);
        Assert.Equal(first, state.Scene.SelectedChoreographyId);
        Assert.Equal(row, Assert.Single(rows.Snapshot().Actors).Id);
        Assert.True(Redo());
        Assert.Equal("Timeline 2", SelectedName);
        Assert.Empty(rows.Snapshot().Actors);

        var second = state.Scene.SelectedChoreographyId;
        Operate(() => state.RenameChoreography(second, "Duel"));
        Assert.True(Undo());
        Assert.Equal("Timeline 2", SelectedName);
        Assert.True(Redo());
        Assert.Equal("Duel", SelectedName);

        // Selecting isn't a step, so it's made outside one.
        WriteThrough();
        Assert.Null(state.SelectChoreography(first));
        Reload();
        Operate(() => state.DuplicateChoreography(first, "Timeline 3"));
        Assert.Equal("Timeline 3", SelectedName);
        Assert.Single(rows.Snapshot().Actors);
        Assert.True(Undo());
        Assert.Equal(["Timeline 1", "Duel"], Names);
        Assert.Equal(first, state.Scene.SelectedChoreographyId);
        Assert.True(Redo());
        Assert.Equal(["Timeline 1", "Duel", "Timeline 3"], Names);
        Assert.Equal("Timeline 3", SelectedName);
        Assert.Equal(row, Assert.Single(rows.Snapshot().Actors).Id);

        Operate(() => state.DeleteChoreography(second));
        Assert.Equal(["Timeline 1", "Timeline 3"], Names);
        Assert.True(Undo());
        Assert.Equal(["Timeline 1", "Duel", "Timeline 3"], Names);
        Assert.Equal("Timeline 3", SelectedName);
        Assert.True(Redo());
        Assert.Equal(["Timeline 1", "Timeline 3"], Names);
        Assert.Equal("Timeline 3", SelectedName);
    }

    [Fact]
    public void UndoingTheSelectedChoreographysDeleteBringsBackItAndItsActors()
    {
        // Wol's row is the first choreography's; a second, new one is given a row whose emote starts at 2 s.
        var wol = timeline.AddRow();
        var first = state.Scene.SelectedChoreographyId;
        Operate(() => state.NewChoreography("Timeline 2"));
        var second = state.Scene.SelectedChoreographyId;
        var dancer = 0;
        history.Change(() => dancer = timeline.AddRow(2.0));

        // Deleting it selects the one left, the first, and its row comes back.
        Operate(() => state.DeleteChoreography(second));
        Assert.Equal(["Timeline 1"], Names);
        Assert.Equal(wol, Assert.Single(rows.Snapshot().Actors).Id);

        Assert.True(Undo());
        Assert.Equal(["Timeline 1", "Timeline 2"], Names);
        Assert.Equal(second, state.Scene.SelectedChoreographyId);
        Assert.Equal(dancer, Assert.Single(rows.Snapshot().Actors).Id);
        StartIs(dancer, 2.0);

        Assert.True(Redo());
        Assert.Equal(["Timeline 1"], Names);
        Assert.Equal(first, state.Scene.SelectedChoreographyId);
        Assert.Equal(wol, Assert.Single(rows.Snapshot().Actors).Id);
        StartIs(wol, 0.0);
    }

    [Fact]
    public void UndoingAnActorEditKeepsTheNewerPlaylistReference()
    {
        state.Edit();
        var first = state.Scene.SelectedPlaylistId;
        Assert.Null(state.NewPlaylist("Playlist 2"));
        var second = state.Scene.SelectedPlaylistId;
        Assert.Null(state.SelectPlaylist(first));
        var row = timeline.AddRow();
        history.Change(() => StartsAt(row, 1.0));
        WriteThrough();

        Assert.Null(state.SelectPlaylist(second));
        Assert.True(Undo());

        StartIs(row, 0.0);
        Assert.Equal(second, ChoreographyEditing.Selected(state.Scene).PlaylistId);
        Assert.Equal(second, state.Scene.SelectedPlaylistId);
    }

    [Fact]
    public void ClearForgetsEveryStep()
    {
        var row = timeline.AddRow();
        history.Change(() => StartsAt(row, 1.0));
        history.Change(() => StartsAt(row, 2.0));
        Undo();

        history.Clear();

        StampsAre(undo: null, redo: null);
        Assert.False(Undo());
        Assert.False(Redo());
        StartIs(row, 1.0);
    }

    [Fact]
    public void ClearingDuringAHoldBeginsItAgain()
    {
        var row = timeline.AddRow();
        history.Hold();
        history.Change(() => StartsAt(row, 1.0));

        history.Clear();
        StampsAre(undo: null, redo: null);
        history.Change(() => StartsAt(row, 2.0));
        history.Release();

        Assert.True(Undo());
        StartIs(row, 1.0);
        Assert.False(Undo());
    }

    [Fact]
    public void UndoingAnActorEditAfterTheAnchorWasPlacedLeavesTheActorWhereItWas()
    {
        // In View, Wol goes from world (0, 0, 0) to (1, 0, 0), relative to the unplaced anchor at the origin. The first
        // point in Edit places the anchor at (10, 0, 0), yaw 0, re-expressing the step's (0, 0, 0) as (-10, 0, 0). Undone
        // in View, he's at (10 - 10, 0, 0) = (0, 0, 0) in the world, and redone at (1, 0, 0).
        var row = timeline.AddRow();
        history.Change(() => StandsAt(row, 1f));
        WriteThrough();
        state.Edit();
        Assert.Null(state.AddToEnd(Point(10f)));
        Assert.Equal(new Vector3(10f, 0f, 0f), state.Scene.Anchor.Position);
        state.Release(CameraMode.View);

        Assert.True(Undo());
        StandsIn(row, Vector3.Zero);
        Assert.True(Redo());
        StandsIn(row, new Vector3(1f, 0f, 0f));
    }

    [Fact]
    public void AHoldAcrossTheAnchorsPlacingIsReanchoredToo()
    {
        // As above, with the anchor placed during the hold: undone, Wol is at (10 - 10, 0, 0) = (0, 0, 0) in the world.
        var row = timeline.AddRow();
        history.Hold();
        history.Change(() => StandsAt(row, 1f));
        WriteThrough();
        state.Edit();
        Assert.Null(state.AddToEnd(Point(10f)));
        state.Release(CameraMode.View);
        history.Release();

        Assert.True(Undo());
        StandsIn(row, Vector3.Zero);
    }

    [Fact]
    public void UndoingAnActorEditAfterACarryMoveKeepsTheCarry()
    {
        // The first point places the anchor at (10, 0, 0), yaw 0, before Wol, at the world origin, is local (-10, 0, 0).
        // He's moved to world (1, 0, 0), local (-9, 0, 0), and the anchor carried to (20, 0, 0), taking him to (11, 0, 0).
        // Undone, he's at his local (-10, 0, 0) from the carried anchor: (10, 0, 0) in the world.
        state.Edit();
        Assert.Null(state.AddToEnd(Point(10f)));
        // The anchor moved, so the Timeline reads the rows again.
        Reload();
        var row = timeline.AddRow();
        history.Change(() => StandsAt(row, 1f));
        WriteThrough();
        state.Selection.SelectSceneAnchor();
        Assert.Null(state.MoveAnchorTo(new Vector3(20f, 0f, 0f), carry: true));
        Reload();
        StandsIn(row, new Vector3(11f, 0f, 0f));

        Assert.True(Undo());

        StandsIn(row, new Vector3(10f, 0f, 0f));
    }

    [Fact]
    public void UndoingDuringAnAnchorMoveWithoutCarryPutsTheActorBackWhereHeWasInTheWorld()
    {
        // The first point places the anchor at (10, 0, 0), yaw 0. Wol goes from world (0, 0, 0), local (-10, 0, 0), to
        // world (1, 0, 0). The anchor is then dragged to (20, 0, 0) without carry, re-expressing him as (-19, 0, 0) so he
        // stays at (1, 0, 0). Ending the drag re-expresses the step's (-10, 0, 0) as (0 - 20, 0, 0) = (-20, 0, 0), so the
        // undo puts him at (20 - 20, 0, 0) = (0, 0, 0) in the world, and the redo back at (1, 0, 0).
        state.Edit();
        Assert.Null(state.AddToEnd(Point(10f)));
        // The anchor moved, so the Timeline reads the rows again.
        Reload();
        var row = timeline.AddRow();
        history.Change(() => StandsAt(row, 1f));
        WriteThrough();
        state.Selection.SelectSceneAnchor();
        state.BeginLiveEdit();
        Assert.Null(state.PreviewAnchor(new Anchor(new Vector3(20f, 0f, 0f), 0f), carry: false));
        Reload();
        StandsIn(row, new Vector3(1f, 0f, 0f));

        // As the Timeline's undo does, the live edit ends before the step is taken.
        state.EndLiveEdit();
        Assert.True(Undo());

        StandsIn(row, Vector3.Zero);
        Assert.True(Redo());
        StandsIn(row, new Vector3(1f, 0f, 0f));
    }
}
