#if DEBUG
using Vista.Core.Choreography;
using Vista.Core.Session;
using Vista.Plugin.Ui.Widgets;

namespace Vista.Plugin.Choreography;

/// <summary>Undoing and redoing edits of the actions, and keeping them in their file.</summary>
internal sealed partial class ChoreographySession
{
    private bool loaded;

    /// <summary>True when the last thing done that can be undone here is an edit of the actions, rather than of the scene.</summary>
    public bool UndoesFirst => EditOrder.GoesFirst(history.UndoStamp, game.State.UndoStamp);

    /// <summary>True when the last thing undone that can be redone here is an edit of the actions, rather than of the scene.</summary>
    public bool RedoesFirst => !game.State.LiveEditing && EditOrder.GoesFirst(history.RedoStamp, game.State.RedoStamp);

    /// <summary>True when something was edited, here or in the scene, since anything that was undone.</summary>
    public bool NothingToRedo => !game.State.LiveEditing && history.RedoStamp is null && game.State.RedoStamp is null;

    /// <summary>True when there's an edit of the actions to undo.</summary>
    public bool CanUndo => CanEdit && history.UndoStamp is not null;

    /// <summary>True when there's an undone edit of the actions to redo.</summary>
    public bool CanRedo => CanEdit && history.RedoStamp is not null;

    /// <summary>Undoes the last edit of the actions, ending a drag.</summary>
    public void Undo() => Step(history.Undo);

    /// <summary>Redoes the last edit of the actions that was undone, ending a drag.</summary>
    public void Redo() => Step(history.Redo);

    /// <summary>Takes a step back or forward, taking hold of the actors whose rows come back.</summary>
    private void Step(Func<bool> step)
    {
        Dragging = false;
        if (!CanEdit)
            return;
        var before = Rows.Rows.Where(row => row.Listed).Select(row => (row.Id, row.Casting)).ToHashSet();
        if (!step())
            return;
        store.Changed();
        foreach (var row in Rows.Rows)
            if (row.Listed && !before.Contains((row.Id, row.Casting)))
                cast.Ensure(row.Id, row.Casting, row.Who).Asked = true;
    }

    /// <summary>Puts back the scene's choreographies as <paramref name="step"/> has them, and the selected one's actors into the rows, unless the session refuses.</summary>
    private void RestoreStep(ChoreographyStep step)
    {
        if (game.State.RestoreChoreographies(step.Choreographies, step.Selected) is { } refusal)
        {
            Refusal.Report(refusal);
            return;
        }

        Rows.Restore(step.RowsIn(game.State.Scene), RunsOf);
    }

    /// <summary>Runs an edit of the actions as one step to undo.</summary>
    private void Change(Action edit)
    {
        history.Change(edit);
        store.Changed();
    }

    /// <summary>Reads the file the actions are kept in, the first time only.</summary>
    private void LoadOnce()
    {
        if (loaded || Rows.Rows.Any(row => row.Listed))
            return;
        var entries = store.Load();
        if (entries.Count > 0)
            Rows.Restore(new ChoreographySnapshot(entries, null, null), RunsOf);
        // One that couldn't be opened is tried again the next time, unless there's something new by then.
        loaded = store.Readable;
    }

    /// <summary>How long a row's emotes take, as its actor was seen to take them, or their race's from the game's files.</summary>
    private Func<uint, EmoteRun> RunsOf(ActorEntry entry)
    {
        var actor = cast.Ensure(entry.Id, entry.Casting, entry.Who);
        actor.Lengths ??= new EmoteLengths(entry.Who.Race, Emotes);
        return actor.Lengths.Runs();
    }
}
#endif
