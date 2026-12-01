using Vista.Core.Session;

namespace Vista.Core.Choreography;

/// <summary>Undoing and redoing edits of the rows, with a drag as one step.</summary>
public sealed class ChoreographyHistory(ActorRows rows, EditOrder order)
{
    private readonly History<ChoreographySnapshot> history = new(order);

    // The rows as a hold began, or null outside one.
    private ChoreographySnapshot? held;

    /// <summary>When the step Undo would take was recorded or redone, later than any while a hold has changed something, or null with none.</summary>
    public long? UndoStamp => HoldChanged ? long.MaxValue : history.UndoStamp;

    /// <summary>When the step Redo would take was undone, or null with none or once anything was edited since.</summary>
    public long? RedoStamp => HoldChanged ? null : history.RedoStamp;

    private bool HoldChanged => held is not null && !held.SameActors(rows.Snapshot());

    /// <summary>Runs <paramref name="change"/> as one step, or as part of the hold's during one; none when the listed rows are the same after it.</summary>
    public void Change(Action change)
    {
        if (held is not null)
        {
            change();
            return;
        }

        Hold();
        try
        {
            change();
        }
        finally
        {
            Release();
        }
    }

    /// <summary>Begins a hold: every change until it's released is one step.</summary>
    public void Hold() => held ??= rows.Snapshot();

    /// <summary>Ends a hold, recording it as one step if the listed rows changed.</summary>
    public void Release()
    {
        if (HoldChanged)
            history.Record(held!);
        held = null;
    }

    /// <summary>Puts the rows and the selection back as they were before the last step, with <paramref name="runs"/> for the rows that come back. False if nothing was undone.</summary>
    public bool Undo(Func<ActorEntry, Func<uint, EmoteRun>> runs)
    {
        Release();
        if (!history.TryUndo(rows.Snapshot(), out var before))
            return false;
        rows.Restore(before, runs);
        return true;
    }

    /// <summary>Takes the last step undone again, unless anything was edited since. False if nothing was redone.</summary>
    public bool Redo(Func<ActorEntry, Func<uint, EmoteRun>> runs)
    {
        Release();
        if (RedoStamp is null || !history.TryRedo(rows.Snapshot(), out var after))
            return false;
        rows.Restore(after, runs);
        return true;
    }

    /// <summary>Forgets every step, and a hold in progress.</summary>
    public void Clear()
    {
        held = null;
        history.Clear();
    }
}
