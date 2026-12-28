using Vista.Core.Display;

namespace Vista.Core.Choreography;

/// <summary>A field dragged by the mouse, whose every value goes to the row, and the action or flag, it was for as the drag began.</summary>
public sealed class FieldDrag
{
    private const float FullTurn = 360f;

    private readonly ActorRow from;
    private readonly float shown;
    private readonly string format;
    private readonly Func<ActorSchedule, float, Actor> change;

    // The actor the drag last made, and what was selected then.
    private Actor made;
    private RowsSelection selection;

    private FieldDrag(
        ActorRows rows,
        ActorRow from,
        float shown,
        string format,
        Func<ActorSchedule, float, Actor> change
    )
    {
        (this.from, this.shown, this.format, this.change) = (from, shown, format, change);
        (made, selection) = (from.Schedule.Actor, rows.Selection);
    }

    /// <summary>The row whose actor the field changes.</summary>
    public int Row => from.Id;

    /// <summary>A drag of a field showing <paramref name="shown"/> in ImGui number <paramref name="format"/>, whose value <paramref name="change"/> gives <paramref name="row"/>'s actor.</summary>
    public static FieldDrag Of(
        ActorRows rows,
        ActorRow row,
        float shown,
        string format,
        Func<ActorSchedule, float, Actor> change
    ) => new(rows, row, shown, format, change);

    /// <summary>True while the row's actor and what's selected are as the drag last left them.</summary>
    public bool CanGoOn(ActorRows rows) =>
        rows.Selection == selection && ReferenceEquals(rows.Find(Row)?.Schedule.Actor, made);

    /// <summary>Changes the actor, as it was when the drag began, to have <paramref name="value"/>; a value that reads as the first did puts it back.</summary>
    public void To(ActorRows rows, float value)
    {
        var actor = ReadsAsShown(value) ? from.Schedule.Actor : change(from.Schedule, value);
        if (ReferenceEquals(actor, from.Schedule.Actor))
            rows.PutBack(from);
        else
            rows.Set(Row, actor);
        (made, selection) = (actor, rows.Selection);
    }

    // An actor's angles in degrees are all rotations, which wrap, so that -180° is where 180° was.
    private bool ReadsAsShown(float value) =>
        Units.ReadSame(value, shown, format)
        || (
            format == Units.DegreesField
            && (Units.ReadSame(value + FullTurn, shown, format) || Units.ReadSame(value - FullTurn, shown, format))
        );
}
