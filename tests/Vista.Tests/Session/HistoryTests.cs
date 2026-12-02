using Vista.Core.Scenes;
using Vista.Core.Session;
using Xunit;

namespace Vista.Tests.Session;

public class HistoryTests
{
    private static EditSnapshot Snap(int? selected) =>
        new(SceneEditing.New(), Guid.Empty, selected is { } s ? new SelectedItems([s], [], []) : SelectedItems.None);

    private static History<EditSnapshot> Empty() => new(new EditOrder());

    private static (History<string> A, History<string> B) Two()
    {
        var order = new EditOrder();
        return (new History<string>(order), new History<string>(order));
    }

    private static void StampsAre(History<string> history, long? undo, long? redo)
    {
        Assert.Equal(undo, history.UndoStamp);
        Assert.Equal(redo, history.RedoStamp);
    }

    [Fact]
    public void UndoReturnsTheRecordedStateAndRedoReturnsTheCurrentOne()
    {
        var history = Empty();
        history.Record(Snap(1));

        Assert.True(history.TryUndo(Snap(2), out var before));
        Assert.Equal([1], before.Selection.Points);
        Assert.True(history.TryRedo(Snap(1), out var after));
        Assert.Equal([2], after.Selection.Points);
    }

    [Fact]
    public void WhatIsKeptCanBeMadeFromTheStateRestored()
    {
        // "a" recorded, then undone from "b": redo keeps "b" tagged with "a"; redone, undo keeps "a" tagged with "b+a".
        var history = new History<string>(new EditOrder());
        history.Record("a");

        Assert.True(history.TryUndo(before => "b+" + before, out var undone));
        Assert.Equal("a", undone);
        Assert.True(history.TryRedo(after => "a+" + after, out var redone));
        Assert.Equal("b+a", redone);
        Assert.True(history.TryUndo("c", out var again));
        Assert.Equal("a+b+a", again);
    }

    [Fact]
    public void MappingChangesEveryKeptStateAndKeepsItsStamp()
    {
        // "a", "b" and "c" recorded at 1, 2 and 3; "c" undone from "d" at 4 and "b" from "c" at 5: undo keeps "a" and
        // redo "c" on top of "d".
        var (history, _) = Two();
        history.Record("a");
        history.Record("b");
        history.Record("c");
        history.TryUndo("d", out _);
        history.TryUndo("c", out _);

        history.Map(state => state + "!");

        StampsAre(history, undo: 1, redo: 5);
        Assert.True(history.TryRedo("x", out var first));
        Assert.Equal("c!", first);
        Assert.True(history.TryRedo("y", out var second));
        Assert.Equal("d!", second);
        Assert.False(history.TryRedo("z", out _));
        Assert.True(history.TryUndo("e", out var undone));
        Assert.Equal("y", undone);
        Assert.True(history.TryUndo("f", out _));
        Assert.True(history.TryUndo("g", out var oldest));
        Assert.Equal("a!", oldest);
    }

    [Fact]
    public void RecordingClearsRedo()
    {
        var history = Empty();
        history.Record(Snap(1));
        history.TryUndo(Snap(2), out _);
        history.Record(Snap(3));

        Assert.False(history.CanRedo);
        Assert.False(history.TryRedo(Snap(4), out _));
    }

    [Fact]
    public void OnlyTheLastHundredStepsAreKept()
    {
        var history = Empty();
        for (var i = 0; i < 105; i++)
            history.Record(Snap(i));

        var undone = 0;
        while (history.TryUndo(Snap(null), out _))
            undone++;

        Assert.Equal(100, undone);
    }

    [Fact]
    public void NothingToUndoOrRedoIsFalse()
    {
        var history = Empty();
        Assert.False(history.CanUndo);
        Assert.False(history.TryUndo(Snap(null), out _));
        Assert.False(history.TryRedo(Snap(null), out _));
    }

    [Fact]
    public void ClearingForgetsEveryStepAndItsStamp()
    {
        var (a, _) = Two();
        a.Record("0");
        a.Record("1");
        a.TryUndo("2", out _);

        a.Clear();

        Assert.False(a.CanUndo);
        Assert.False(a.CanRedo);
        StampsAre(a, undo: null, redo: null);
    }

    [Fact]
    public void EachStampIsOneMoreThanTheLastAndOnlyRecordingIsAnEdit()
    {
        var order = new EditOrder();
        Assert.Equal(0, order.LastEdit);
        var history = new History<string>(order);

        Assert.Equal(1, order.Next());
        history.Record("a");
        Assert.Equal(2, history.UndoStamp);
        Assert.Equal(2, order.LastEdit);
        history.TryUndo("b", out _);
        history.TryRedo("a", out _);

        // Undone at 3 and redone at 4, neither of them an edit.
        Assert.Equal(2, order.LastEdit);
        Assert.Equal(5, order.Next());
        Assert.Equal(2, order.LastEdit);
    }

    [Fact]
    public void TheStampsTellWhichOfTwoHistoriesIsUndoneAndRedoneNext()
    {
        var (a, b) = Two();
        StampsAre(a, undo: null, redo: null);
        a.Record("a0");
        b.Record("b0");
        StampsAre(a, undo: 1, redo: null);
        StampsAre(b, undo: 2, redo: null);

        // The latest is B's, then A's.
        b.TryUndo("b1", out _);
        StampsAre(b, undo: null, redo: 3);
        a.TryUndo("a1", out _);
        StampsAre(a, undo: null, redo: 4);

        // The one undone last is A's, and redoing it leaves B's to be redone.
        a.TryRedo("a0", out _);
        StampsAre(a, undo: 5, redo: null);
        StampsAre(b, undo: null, redo: 3);
        b.TryRedo("b0", out _);
        StampsAre(b, undo: 6, redo: null);
    }

    [Fact]
    public void RecordingInOneHistoryLeavesNothingToRedoInTheOther()
    {
        var (a, b) = Two();
        b.Record("b0");
        b.TryUndo("b1", out _);
        a.Record("a0");
        StampsAre(b, undo: null, redo: null);

        // Undoing what was recorded doesn't bring the other's redo back.
        a.TryUndo("a1", out _);
        StampsAre(a, undo: null, redo: 4);
        StampsAre(b, undo: null, redo: null);
    }

    [Fact]
    public void AStepUndoneAfterAnEditElsewhereCanBeRedoneAndOneUndoneBeforeItCannot()
    {
        var (a, b) = Two();
        b.Record("b0");
        b.Record("b1");
        b.TryUndo("b2", out _);
        a.Record("a0");
        b.TryUndo("b1", out _);

        // Undone at 3, before A's edit at 4, and at 5, after it.
        StampsAre(b, undo: null, redo: 5);
        b.TryRedo("b0", out _);
        StampsAre(b, undo: 6, redo: null);
    }
}
