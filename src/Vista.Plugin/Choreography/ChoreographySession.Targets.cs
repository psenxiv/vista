using Vista.Core.Choreography;

namespace Vista.Plugin.Choreography;

/// <summary>Selecting, adding, moving, setting and deleting actors' target flags, and selecting and moving any flag.</summary>
internal sealed partial class ChoreographySession
{
    private const string NobodyName = "None";
    private const string CameraName = "Camera";
    private const string MissingName = "Missing";

    // The row and flag a flag's drag began from, the actor then, and the actor it last made, so that each frame moves the flag from where it was and a flag passed over isn't lost.
    private (int Row, FlagAt Flag, Actor From, Actor Made)? flagDrag;

    /// <summary>Selects a row and a flag of it, and clears Edit's own selection.</summary>
    public void SelectFlag(int row, FlagAt flag)
    {
        flagDrag = null;
        Rows.SelectFlag(row, flag);
        ClearPoints();
    }

    /// <summary>Gives the selected actor <paramref name="target"/> from the playhead, selecting its flag.</summary>
    public void AddTarget(ActorTarget target)
    {
        if (ReadyForActions() is not var (row, actor))
            return;
        var (added, flag) = FlagEditing.AddTarget(row.Schedule.Actor, Playhead, target);
        if (flag < 0 || !Change(() => Rows.Set(row.Id, added, flag: new FlagAt(FlagLane.Target, flag))))
            return;
        ClearPoints();
        actor.Asked = true;
    }

    /// <summary>Gives a row's flag another target, keeping it selected.</summary>
    public void SetTarget(int row, int flag, ActorTarget target)
    {
        if (CanEdit && Rows.Find(row) is { } found)
            Change(() =>
                Rows.Set(
                    row,
                    FlagEditing.SetTarget(found.Schedule.Actor, flag, target),
                    flag: new FlagAt(FlagLane.Target, flag)
                )
            );
    }

    /// <summary>Moves a row's flag, by its index as its drag began, to <paramref name="time"/>, selecting it; call each frame while it's dragged.</summary>
    public void MoveFlag(int row, FlagAt flag, double time)
    {
        if (!CanEdit || !Dragging || Rows.Find(row) is not { } found)
            return;
        var now = found.Schedule.Actor;
        // A drag that just began, or an actor something else has changed since, goes on from the actor as it is.
        var from =
            flagDrag is { } drag && drag.Row == row && drag.Flag == flag && ReferenceEquals(now, drag.Made)
                ? drag.From
                : now;
        var (moved, index) = FlagEditing.Move(from, flag, time);
        flagDrag = (row, flag, from, moved);
        Change(() => Rows.Set(row, moved, flag: flag with { Index = index }));
    }

    /// <summary>The name a target is shown by.</summary>
    public string TargetName(ActorTarget target) =>
        target switch
        {
            TargetCamera => CameraName,
            TargetRow { Row: var row } => Rows.Find(row) is null ? MissingName : NameOf(row),
            TargetCharacter { Who: var who } => who.Name,
            _ => NobodyName,
        };
}
