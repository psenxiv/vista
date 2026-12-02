using Vista.Core.Session;
using Vista.Core.Tracks;

namespace Vista.Core.Choreography;

/// <summary>Undoing and redoing edits of the scene's choreographies and their actors, with a drag as one step.</summary>
public sealed class ChoreographyHistory(Func<ChoreographyStep> read, Action<ChoreographyStep> restore, EditOrder order)
{
    private readonly History<ChoreographyStep> history = new(order);

    // The choreographies as a hold began, or null outside one.
    private ChoreographyStep? held;

    /// <summary>When the step Undo would take was recorded or redone, later than any while a hold has changed something, or null with none.</summary>
    public long? UndoStamp => HoldChanged ? long.MaxValue : history.UndoStamp;

    /// <summary>When the step Redo would take was undone, or null with none or once anything was edited since.</summary>
    public long? RedoStamp => HoldChanged ? null : history.RedoStamp;

    private bool HoldChanged => held is not null && !held.SameAs(read());

    /// <summary>Runs <paramref name="change"/> as one step, or as part of the hold's during one; none when the choreographies are the same after it.</summary>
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
    public void Hold() => held ??= read();

    /// <summary>Ends a hold, recording it as one step if the choreographies changed.</summary>
    public void Release()
    {
        if (HoldChanged)
            history.Record(held!);
        held = null;
    }

    /// <summary>Forgets every step; a hold under way begins again from now.</summary>
    public void Clear()
    {
        history.Clear();
        if (held is not null)
            held = read();
    }

    /// <summary>Re-expresses every step's choreographies for the anchor going from <paramref name="from"/> to <paramref name="to"/>, so each puts its actors back where they were in the world.</summary>
    public void Reanchor(Anchor from, Anchor to)
    {
        history.Map(step => Reanchored(step, from, to));
        if (held is not null)
            held = Reanchored(held, from, to);
    }

    /// <summary>Puts the choreographies and the selection back as they were before the last step. False if nothing was undone.</summary>
    public bool Undo()
    {
        Release();
        if (!history.TryUndo(read(), out var before))
            return false;
        restore(before);
        return true;
    }

    /// <summary>Takes the last step undone again, unless anything was edited since. False if nothing was redone.</summary>
    public bool Redo()
    {
        Release();
        if (RedoStamp is null || !history.TryRedo(read(), out var after))
            return false;
        restore(after);
        return true;
    }

    private static ChoreographyStep Reanchored(ChoreographyStep step, Anchor from, Anchor to) =>
        step with
        {
            Choreographies = ChoreographyPlaces.Reanchor(step.Choreographies, from, to),
        };
}
