using System.Diagnostics.CodeAnalysis;

namespace Vista.Core.Session;

/// <summary>Undo and redo stacks of snapshots, keeping the most recent <see cref="Capacity"/> undo steps, each stamped by <paramref name="order"/>.</summary>
public sealed class History<T>(EditOrder order)
    where T : notnull
{
    public const int Capacity = 100;

    private readonly LinkedList<(T State, long Stamp)> undo = new();
    private readonly Stack<(T State, long Stamp)> redo = new();

    public bool CanUndo => undo.Count > 0;

    public bool CanRedo => redo.Count > 0;

    /// <summary>When the step Undo would take was recorded or redone, or null with none.</summary>
    public long? UndoStamp => undo.Last?.Value.Stamp;

    /// <summary>When the step Redo would take was undone, or null with none or once anything in the same order was recorded since.</summary>
    public long? RedoStamp => redo.TryPeek(out var next) && next.Stamp > order.LastEdit ? next.Stamp : null;

    /// <summary>Forgets every step.</summary>
    public void Clear()
    {
        undo.Clear();
        redo.Clear();
    }

    /// <summary>Records the state before a change and clears redo.</summary>
    public void Record(T before)
    {
        Push(before, order.NextEdit());
        redo.Clear();
    }

    /// <summary>The state to return to, keeping <paramref name="current"/> for redo; false when there is nothing to undo.</summary>
    public bool TryUndo(T current, [MaybeNullWhen(false)] out T before)
    {
        before = default;
        if (undo.Last is not { } last)
            return false;
        undo.RemoveLast();
        redo.Push((current, order.Next()));
        before = last.Value.State;
        return true;
    }

    /// <summary>The state to go forward to, keeping <paramref name="current"/> for undo; false when there is nothing to redo.</summary>
    public bool TryRedo(T current, [MaybeNullWhen(false)] out T after)
    {
        after = default;
        if (!redo.TryPop(out var next))
            return false;
        Push(current, order.Next());
        after = next.State;
        return true;
    }

    private void Push(T state, long stamp)
    {
        undo.AddLast((state, stamp));
        if (undo.Count > Capacity)
            undo.RemoveFirst();
    }
}
