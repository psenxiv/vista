using Vista.Core.Choreography;
using Vista.Core.Session;
using Vista.Plugin.Ui.Widgets;

namespace Vista.Plugin.Choreography;

/// <summary>Undoing and redoing edits of the actions, the scene's choreographies, and keeping the rows in step with the selected one.</summary>
internal sealed partial class ChoreographySession
{
    /// <summary>True when the last thing done that can be undone here is an edit of the actions, rather than of the scene.</summary>
    public bool UndoesFirst => EditOrder.GoesFirst(history.UndoStamp, game.State.UndoStamp);

    /// <summary>True when the last thing undone that can be redone here is an edit of the actions, rather than of the scene.</summary>
    public bool RedoesFirst =>
        !game.State.LiveEditChanged && EditOrder.GoesFirst(history.RedoStamp, game.State.RedoStamp);

    /// <summary>True when something was edited, here or in the scene, since anything that was undone.</summary>
    public bool NothingToRedo =>
        !game.State.LiveEditChanged && history.RedoStamp is null && game.State.RedoStamp is null;

    /// <summary>True when there's an edit of the actions to undo.</summary>
    public bool CanUndo => CanEdit && history.UndoStamp is not null;

    /// <summary>True when there's an undone edit of the actions to redo.</summary>
    public bool CanRedo => CanEdit && history.RedoStamp is not null;

    /// <summary>Undoes the last edit of the actions, ending a drag.</summary>
    public void Undo() => Step(history.Undo);

    /// <summary>Redoes the last edit of the actions that was undone, ending a drag.</summary>
    public void Redo() => Step(history.Redo);

    /// <summary>Raised before the choreographies are changed or another is selected, for a field's held value to be applied first.</summary>
    public event EventHandler? Changing;

    /// <summary>Selects choreography <paramref name="id"/> and puts its actors into the rows. Not a step to undo. Returns why it was refused, or null.</summary>
    public string? SelectChoreography(Guid id)
    {
        Changing?.Invoke(this, EventArgs.Empty);
        Dragging = false;
        Follow();
        var refusal = game.State.SelectChoreography(id);
        Follow();
        return refusal;
    }

    /// <summary>Adds an empty choreography named <paramref name="name"/> and selects it. Returns why it was refused, or null.</summary>
    public string? NewChoreography(string name) => Operate(() => game.State.NewChoreography(name));

    /// <summary>Renames choreography <paramref name="id"/>. Returns why it was refused, or null.</summary>
    public string? RenameChoreography(Guid id, string name) => Operate(() => game.State.RenameChoreography(id, name));

    /// <summary>Copies choreography <paramref name="id"/> under <paramref name="name"/>, selecting the copy when the original was selected. Returns why it was refused, or null.</summary>
    public string? DuplicateChoreography(Guid id, string name) =>
        Operate(() => game.State.DuplicateChoreography(id, name));

    /// <summary>Deletes choreography <paramref name="id"/>, refusing the last. Returns why it was refused, or null.</summary>
    public string? DeleteChoreography(Guid id) => Operate(() => game.State.DeleteChoreography(id));

    /// <summary>Runs a choreography operation as one step to undo, with the rows written into the scene before it and read from it after.</summary>
    private string? Operate(Func<string?> operation)
    {
        Changing?.Invoke(this, EventArgs.Empty);
        Dragging = false;
        Follow();
        string? refusal = null;
        history.Change(() =>
        {
            refusal = operation();
            Follow();
        });
        return refusal;
    }

    /// <summary>Takes a step back or forward, taking hold of the actors whose rows come back.</summary>
    private void Step(Func<bool> step)
    {
        Follow();
        Dragging = false;
        if (!CanEdit)
            return;
        // Ended first, so that the steps a live edit of the scene re-expresses are taken as they now stand.
        game.State.EndLiveEdit();
        Follow();
        var before = Rows.Rows.Where(row => row.Listed).Select(row => (row.Id, row.Casting)).ToHashSet();
        if (!step())
            return;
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

        Reload(step.RowsIn(game.State.Scene));
    }

    /// <summary>Runs an edit of the actions as one step to undo and writes the rows into the scene; refused when the scene moved under the rows it was made against. True when it ran.</summary>
    private bool Change(Action edit)
    {
        if (Follow())
            return false;
        history.Change(edit);
        Follow();
        return true;
    }

    /// <summary>Writes changed rows into the scene, or reads them from it when it was loaded or moved under them, forgetting the steps to undo of another scene. True when they were read.</summary>
    private bool Follow()
    {
        var outcome = follower.Follow(game.State, Rows, opened);
        if (outcome == FollowOutcome.InStep)
            return false;
        Reload(outcome == FollowOutcome.Reload ? InScene(Rows.Selected?.Id, Rows.SelectedAction) : InScene(null, null));
        if (outcome == FollowOutcome.Load)
            history.Clear();
        return true;
    }

    /// <summary>The scene's selected choreography's actors in the world, with <paramref name="row"/> and <paramref name="action"/> selected.</summary>
    private ChoreographySnapshot InScene(int? row, int? action) =>
        new(ChoreographyPlaces.Entries(game.State.Scene), row, action);

    /// <summary>Puts <paramref name="rows"/>, read from the scene, into the rows, ending a drag; another choreography or scene lets go of the actors not in it and puts everyone at their places.</summary>
    private void Reload(ChoreographySnapshot rows)
    {
        if (follower.Switched(game.State))
        {
            // Emptied first, so that no row of the last one is kept for one of the same id.
            Rows.Clear();
            cast.Recast(rows.Actors);
            moved = true;
        }

        Rows.Restore(rows, RunsOf, Emotes.Find);
        follower.Followed(game.State, Rows);
        // Not through the setter, which would follow the scene again.
        if (dragging)
        {
            dragging = false;
            EndDrag();
        }
    }

    /// <summary>Records the drag as one step and forgets which start it showed.</summary>
    private void EndDrag()
    {
        history.Release();
        startShown = null;
    }

    /// <summary>How long a row's emotes take, as its actor was seen to take them, or their race's from the game's files.</summary>
    private Func<EmoteVersion, EmoteRun> RunsOf(ActorEntry entry)
    {
        var actor = cast.Ensure(entry.Id, entry.Casting, entry.Who);
        actor.Lengths ??= new EmoteLengths(entry.Who.Race, Emotes);
        return actor.Lengths.Runs();
    }
}
