using System.Numerics;
using Vista.Core.Camera;
using Vista.Core.Choreography;
using Vista.Core.Session;
using Vista.Plugin.Game;

namespace Vista.Plugin.Choreography;

/// <summary>Selecting actors and their actions, and changing the actions.</summary>
internal sealed partial class ChoreographySession
{
    /// <summary>True when a row's start can be moved: it's listed, or where its actor stands has been read.</summary>
    public bool CanPlace(ActorRow row) => row.Listed || cast.Of(row.Id) is { Lengths: not null };

    /// <summary>True when the gizmo goes on the selected row: it can be placed, no seat is selected, and the selected action isn't an emote turning to face its target.</summary>
    public bool ShowsGizmo(ActorRow row) =>
        CanPlace(row)
        && SeatFlagOf(row) is null
        && !(Rows.SelectedAction is { } action && row.Schedule.AimOf(action) is not null);

    /// <summary>True when Delete does something: a flag or an action is selected, or a placed row with none.</summary>
    public bool CanDelete =>
        Rows.Selected is { } row
        && CanEdit
        && (
            Rows.SelectedFlag is not null
            || Rows.SelectedAction is not null
            || row is { Placed: true, Schedule.Actor.Actions.Count: 0 }
        );

    /// <summary>True when the selected row's actor can be given actions.</summary>
    public bool CanAdd => CanEdit && SelectedActor is not null;

    /// <summary>The selected row's actor, or null with none selected or while they aren't found.</summary>
    public GposeCharacter? SelectedActor =>
        Rows.Selected is { } row && cast.Of(row.Id) is { Present: true } actor ? actor.Target : null;

    /// <summary>The gait the next move is added with: the last one chosen, or that of the move selected last.</summary>
    public Gait NextGait { get; private set; }

    /// <summary>The row whose actor is <paramref name="actor"/>, if any.</summary>
    public int? RowOf(GposeCharacter actor) => cast.RowOf(actor);

    /// <summary>The characters in GPose with no row, or a row not listed yet.</summary>
    public IEnumerable<GposeCharacter> Unlisted =>
        Actors
            .Select(a => a.Actor)
            .Where(actor => RowOf(actor) is not { } row || Rows.Find(row) is not { Listed: true });

    /// <summary>Selects an actor, giving them a row when they have none, or nobody.</summary>
    public void SelectActor(GposeCharacter? actor)
    {
        if (actor is null)
        {
            Rows.Select(null);
            return;
        }

        if (!Plugin.ClientState.IsGPosing)
            return;
        // A row kept from an earlier GPose may be theirs.
        cast.Match();
        Rows.Select(cast.RowOf(actor) ?? AddRow(actor));
        // Where they stand is read now, so that they can be placed before they have actions.
        if (Rows.Selected is { Listed: false })
            ReadyForActions();
        ClearPoints();
    }

    /// <summary>Selects a row and no action of it, and clears Edit's own selection.</summary>
    public void SelectRow(int row)
    {
        Rows.Select(row);
        ClearPoints();
    }

    /// <summary>Selects a row and an action of it, and clears Edit's own selection.</summary>
    public void SelectAction(int row, int action)
    {
        Rows.SelectAction(row, action);
        ClearPoints();
    }

    /// <summary>Adds an action to the selection or takes it out, as Ctrl+click does, and clears Edit's own selection.</summary>
    public void PickAction(int row, int action)
    {
        Rows.Pick(row, action);
        ClearPoints();
    }

    /// <summary>Gives the selected actor a move to <paramref name="mark"/>, after their last action.</summary>
    public void AddMove(Vector3 mark) => Add(new MoveAction(null, mark, NextGait));

    /// <summary>Gives the selected actor an emote, after their last action.</summary>
    public void AddEmote(GameEmote emote) =>
        Add(new EmoteAction(null, emote.Id, ActionEditing.StartingLength(emote.Loops)));

    /// <summary>Gives a row the actor an edit made, selecting <paramref name="action"/> when given and taking hold of nobody.</summary>
    public void Edit(int row, Actor actor, int? action = null)
    {
        if (CanEdit)
            Change(() => Rows.Set(row, actor, action));
    }

    /// <summary>Gives a row the actor a field made that was typed with <paramref name="typed"/> selected.</summary>
    public void Revise(int row, Actor actor, RowsSelection typed)
    {
        if (CanEdit)
            Change(() => Rows.Revise(row, actor, typed));
    }

    /// <summary>Gives what a field's drag is for its next <paramref name="value"/>; call each time it changes, while <see cref="Dragging"/>.</summary>
    public void MoveField(FieldDrag drag, float value)
    {
        if (CanEdit && Dragging && Change(() => drag.To(Rows, value)) && drag.Time is not null)
            ClearPoints();
    }

    /// <summary>Has the actor a field's drag seated taken hold of, as one given a flag is. Call as it ends.</summary>
    public void EndField(FieldDrag drag)
    {
        if (
            drag is { Time: not null, Changed: true }
            && drag.CanGoOn(Rows)
            && cast.Of(drag.Row) is { Present: true } actor
        )
            actor.Asked = true;
    }

    /// <summary>Moves actor row <paramref name="row"/> beside <paramref name="onto"/>, as one step to undo.</summary>
    public void MoveRow(int row, int onto)
    {
        if (CanEdit)
            Change(() => Rows.Move(row, onto));
    }

    /// <summary>True when a row's actions can be given to <paramref name="target"/>: someone there who has none.</summary>
    public bool CanReassign(int row, GposeCharacter target) => CanEdit && Rows.CanReassign(row, cast.RowOf(target));

    /// <summary>Gives a row's actions to another character, letting go of the one who had them.</summary>
    public void Reassign(int row, GposeCharacter target)
    {
        Dragging = false;
        if (!CanReassign(row, target))
            return;
        var lengths = EmoteLengths.For(target, Emotes);
        if (!Change(() => Rows.Reassign(row, target.Who() with { Race = lengths.Race }, lengths.Runs(), Emotes.Find)))
            return;
        var actor = cast.Add(row, Rows.Find(row)!.Casting, target);
        (actor.Lengths, actor.Asked) = (lengths, true);
    }

    /// <summary>Deletes the selected flag, or else the selected actions, leaving none selected.</summary>
    public void DeleteSelected()
    {
        Dragging = false;
        if (!CanEdit || Rows.Selected is not { } row)
            return;
        if (Rows.SelectedFlag is { } flag)
            Change(() =>
                Rows.Set(row.Id, FlagEditing.Delete(row.Schedule.Actor, flag), flag: flag with { Index = -1 })
            );
        else if (Rows.Picked.Count > 1)
            Change(() => Rows.DeletePicked());
        else if (Rows.SelectedAction is { } action)
            Change(() => Rows.Set(row.Id, ActionEditing.Delete(row.Schedule, action), action: -1));
        else if (row is { Placed: true, Schedule.Actor.Actions.Count: 0 })
            Change(() => Rows.Remove(row.Id));
    }

    /// <summary>Takes the selected move's gait for the next one.</summary>
    private void FollowGait()
    {
        if (
            Rows is { Selected: { } row, SelectedAction: { } action }
            && row.Schedule.Actor.Actions[action] is MoveAction move
        )
            NextGait = move.Gait;
    }

    /// <summary>Makes the next move added, and the selected one, a walk or a run.</summary>
    public void SetGait(Gait gait)
    {
        NextGait = gait;
        if (Rows is { Selected: { } row, SelectedAction: { } action } && CanEdit)
            Change(() => Rows.Set(row.Id, ActionEditing.SetGait(row.Schedule, action, gait)));
    }

    /// <summary>Moves where a row's actions start from, held at its height when it <paramref name="floats"/>, placing a row that has none; call each frame while it's dragged.</summary>
    public void MoveStart(int row, Vector3 position, float rotation, bool floats)
    {
        if (!CanEdit || Rows.Find(row) is not { } found || !CanPlace(found))
            return;
        var started = ActionEditing.MoveStart(found.Schedule, position, rotation, floats);
        startShown = Dragging ? row : null;
        if (found.Listed)
            Change(() => Rows.Set(row, started));
        else if (!ReferenceEquals(started, found.Schedule.Actor) && Change(() => Rows.Place(row, started)))
            cast.TakeNow(row);
    }

    /// <summary>True when the selected start, or the selected move's mark, is held above the ground and can be put on it.</summary>
    public bool CanPlaceOnGround => CanEdit && Rows.SelectedFloats is true;

    /// <summary>True when the selected actor's start can be brought to the camera: in Edit, with them listed.</summary>
    public bool CanBringStartToCamera => CouldBringStartToCamera && game.State.Mode == CameraMode.Editing;

    /// <summary>True when only the mode keeps the selected actor's start from being brought to the camera: it would be in Edit.</summary>
    public bool BringsStartOnlyInEdit => CouldBringStartToCamera && game.State.Mode != CameraMode.Editing;

    /// <summary>True when the selected actor's start can be brought to the camera whenever the mode is Edit.</summary>
    private bool CouldBringStartToCamera =>
        TimelineLock.Of(CameraMode.Editing, Plugin.ClientState.IsGPosing) is null
        && !Blocked
        && Rows.Selected is { Listed: true };

    /// <summary>Puts the selected start, or the selected move's mark, on the ground under it.</summary>
    public void PlaceOnGround()
    {
        if (!CanPlaceOnGround || Rows.Selected is not { } row)
            return;
        if (Rows.SelectedAction is { } action && row.Schedule.Actor.Actions[action] is MoveAction move)
        {
            var mark = move.Mark with { Y = Ground.Below(move.Mark) ?? move.Mark.Y };
            Change(() => Rows.Set(row.Id, ActionEditing.SetMark(row.Schedule, action, mark)));
        }
        else
        {
            var start = row.Schedule.Actor.Position;
            var on = start with { Y = Ground.Below(start) ?? start.Y };
            Change(() => Rows.Set(row.Id, ActionEditing.MoveStart(row.Schedule, on, row.Schedule.Actor.Rotation)));
        }
    }

    /// <summary>Moves where the selected row's actions start from to the ground under the free camera, facing the way it looks.</summary>
    public void BringStartToCamera()
    {
        if (!CanBringStartToCamera)
            return;
        var camera = game.CameraPosition;
        if (Rows.Selected is { } row && Ground.Below(camera) is { } ground && game.CameraAngles is { } look)
            MoveStart(row.Id, camera with { Y = ground }, Turning.RotationOf(look.Yaw), floats: false);
    }

    /// <summary>Adds an action for the selected actor after their last, or at 0 for their first, and selects it.</summary>
    private void Add(ActorAction action)
    {
        if (ReadyForActions() is not var (row, actor))
            return;
        var (added, index) = ActionEditing.Add(row.Schedule, action);
        if (index < 0)
            return;
        if (!Change(() => Rows.Set(row.Id, added, index)))
            return;
        ClearPoints();
        actor.Asked = true;
    }

    /// <summary>The selected row and its actor when they can be given actions, read first from where they stand when they have none; otherwise null.</summary>
    private (ActorRow Row, RowActor Actor)? ReadyForActions()
    {
        if (
            !CanEdit
            || Rows.Selected is not { } row
            || cast.Of(row.Id) is not { Present: true, Target: { } target } actor
        )
            return null;
        if (row.Listed)
            return (row, actor);
        if (ReadStart(actor, target) is { } why)
        {
            actor.Refuse(why);
            return null;
        }

        return Rows.Find(row.Id) is { } read ? (read, actor) : null;
    }

    /// <summary>Lays a row with no actions out from where its actor stands, with how long their emotes take; why it can't, or null.</summary>
    private ActorRefusal? ReadStart(RowActor actor, GposeCharacter target)
    {
        if (actor.Puppet.Busy || cast.HeldByAnother(actor, target))
            return ActorCast.StillHeld;
        if (GposeCharacters.Where(target, out var refusal) is not var (position, rotation))
            return refusal;
        if (!Vectors.IsFinite(position) || !float.IsFinite(rotation))
            return new ActorRefusal(ActorProblem.NoPosition, "where they stand isn't a number");
        var lengths = actor.Lengths ??= EmoteLengths.For(target, Emotes);
        Rows.Relay(actor.Row, lengths.Runs(), Emotes.Find);
        if (Rows.Find(actor.Row) is not { } row)
            return null;
        Rows.SetWho(row.Id, row.Who with { Race = lengths.Race });
        var floats = Footing.Floats(position.Y, Ground.Near(position, Footing.Reach));
        Rows.Set(row.Id, ActionEditing.MoveStart(row.Schedule, position, rotation, floats));
        return null;
    }

    /// <summary>Adds a row with no actions for <paramref name="actor"/>.</summary>
    private int AddRow(GposeCharacter actor)
    {
        var id = Rows.Add(
            actor.Who(),
            new ActorSchedule(new Actor(Vector3.Zero, 0f, []), _ => default, emotes: Emotes.Find)
        );
        cast.Add(id, 0, actor);
        return id;
    }

    /// <summary>Clears Edit's selected points and anchor, so that the actor's own gizmo can be drawn.</summary>
    private void ClearPoints()
    {
        var selection = game.State.Selection;
        if (selection.Points.Count > 0 || selection.Anchor is not null)
            selection.Select(null);
    }
}
