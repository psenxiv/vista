using Vista.Core.Choreography;

namespace Vista.Plugin.Choreography;

/// <summary>Selecting, adding, setting and moving flags on either row.</summary>
internal sealed partial class ChoreographySession
{
    private const string NobodyName = "None";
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

    /// <summary>Gives the selected actor a flag on <paramref name="lane"/> at the playhead through <paramref name="add"/>, selecting it.</summary>
    private void AddFlag(FlagLane lane, Func<Actor, double, (Actor Actor, int Flag)> add)
    {
        if (ReadyForActions() is not var (row, actor))
            return;
        var (added, flag) = add(row.Schedule.Actor, Playhead);
        if (flag < 0 || !Change(() => Rows.Set(row.Id, added, flag: new FlagAt(lane, flag))))
            return;
        ClearPoints();
        actor.Asked = true;
    }

    /// <summary>Changes a row's flag through <paramref name="set"/>, keeping it selected.</summary>
    private void SetFlag(int row, FlagAt flag, Func<Actor, Actor> set)
    {
        if (CanEdit && Rows.Find(row) is { } found)
            Change(() => Rows.Set(row, set(found.Schedule.Actor), flag: flag));
    }
}
