using Vista.Core.Session;
using Xunit;
using static Vista.Tests.Fixtures;

namespace Vista.Tests.Session;

public class SessionUndoStampTests
{
    private static void StampsAre(SessionState state, long? undo, long? redo)
    {
        Assert.Equal(undo, state.UndoStamp);
        Assert.Equal(redo, state.RedoStamp);
    }

    private static void CanUndoAndRedo(SessionState state, bool undo, bool redo)
    {
        Assert.Equal(undo, state.CanUndo);
        Assert.Equal(redo, state.CanRedo);
    }

    [Fact]
    public void AnEditAnUndoAndARedoTakeTheNextStamp()
    {
        var state = EmptyPlaylistSession();
        state.Edit();
        StampsAre(state, undo: null, redo: null);

        state.SetTrackSpeed(3f);
        StampsAre(state, undo: 1, redo: null);
        Assert.True(state.Undo());
        StampsAre(state, undo: null, redo: 2);
        Assert.True(state.Redo());
        StampsAre(state, undo: 3, redo: null);
        Assert.Equal(1, state.EditOrder.LastEdit);
    }

    [Fact]
    public void OutsideEditThereAreNoStamps()
    {
        var state = EmptyPlaylistSession();
        state.Edit();
        state.SetTrackSpeed(3f);
        state.SetTrackSpeed(4f);
        state.Undo();

        state.Release(CameraMode.View);

        StampsAre(state, undo: null, redo: null);
        state.Edit();
        // Recorded at 1 and 2, and the second undone at 3.
        StampsAre(state, undo: 1, redo: 3);
    }

    [Fact]
    public void ALiveEditInProgressIsLaterThanAnyStep()
    {
        var state = EditingTwoPoints();
        state.Undo();
        state.Redo();
        state.BeginLiveEdit();
        state.PreviewPoint(1, Point(20f));
        for (var i = 0; i < 5; i++)
            state.EditOrder.Next();

        StampsAre(state, undo: long.MaxValue, redo: null);

        // Recorded at 1, undone at 2, redone at 3, then five more, so the live edit's step is the ninth.
        state.EndLiveEdit();
        StampsAre(state, undo: 9, redo: null);
    }

    [Fact]
    public void ALiveEditLeavesNothingToRedoOnceItChangesSomething()
    {
        // The points recorded at 1, the speed at 2, and the speed undone at 3.
        var state = EditingTwoPoints();
        state.SetTrackSpeed(3f);
        state.Undo();
        Assert.Equal(3, state.RedoStamp);

        // Begun but changing nothing, as a point linked to a camera that hasn't moved: the redo stays.
        state.BeginLiveEdit();
        Assert.Equal(3, state.RedoStamp);

        state.PreviewPoint(1, Point(20f));
        Assert.Null(state.RedoStamp);
    }

    [Fact]
    public void ALiveEditThatHasChangedNothingLeavesTheLastStepFirst()
    {
        // Recorded at 1, as a point linked to a camera that hasn't moved yet.
        var state = EditingTwoPoints();
        state.BeginLiveEdit();
        StampsAre(state, undo: 1, redo: null);

        state.PreviewPoint(1, Point(20f));
        StampsAre(state, undo: long.MaxValue, redo: null);
    }

    [Fact]
    public void AnEditElsewhereLeavesTheScenesOwnRedoAsItWas()
    {
        var state = EditingTwoPoints();
        state.Undo();
        new History<string>(state.EditOrder).Record("elsewhere");

        Assert.Null(state.RedoStamp);
        Assert.True(state.CanRedo);
        Assert.True(state.Redo());
        Assert.Equal(2, state.StoredTrack.Points.Count);
    }

    [Fact]
    public void ALinkedPointThatMovesAsTheFirstEditCanBeUndoneAndNotRedone()
    {
        // The scene is loaded with its two points at x = 0 and 10, so nothing is recorded before the link.
        var state = EditingTwoPoints();
        state.LoadScene(state.Scene);
        state.LinkPoint(1);
        CanUndoAndRedo(state, undo: false, redo: false);

        state.FollowLinked(Point(12f));
        CanUndoAndRedo(state, undo: true, redo: false);

        Assert.True(state.Undo());
        Assert.Equal(10f, state.Track.Points[1].Position.X, 1e-4f);
    }

    [Fact]
    public void ALinkedPointThatMovesAfterAnUndoLeavesNothingToRedo()
    {
        // The points then the speed recorded, and the speed undone, so there's a step each way.
        var state = EditingTwoPoints();
        state.SetTrackSpeed(3f);
        state.Undo();
        state.LinkPoint(1);
        CanUndoAndRedo(state, undo: true, redo: true);

        state.FollowLinked(Point(12f));

        CanUndoAndRedo(state, undo: true, redo: false);
        Assert.False(state.Redo());
    }

    [Theory]
    // The points are the only step: recorded it can only be undone, and undone it can only be redone.
    [InlineData(false, true, false)]
    [InlineData(true, false, true)]
    public void ALiveEditThatHasChangedNothingLeavesUndoAndRedoAsTheHistorySays(bool undone, bool undo, bool redo)
    {
        var state = EditingTwoPoints();
        if (undone)
            state.Undo();

        state.BeginLiveEdit();

        Assert.True(state.LiveEditing);
        CanUndoAndRedo(state, undo, redo);
    }
}
