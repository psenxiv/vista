using Vista.Core.Display;

namespace Vista.Core.Choreography;

/// <summary>A field dragged by the mouse, whose every value goes to the row, and the action, flag or time, it was for as the drag began.</summary>
public sealed class FieldDrag
{
    private const float FullTurn = 360f;

    private readonly ActorRow from;
    private readonly float shown;
    private readonly string format;
    private readonly Func<ActorSchedule, float, (Actor Actor, int Flag)> change;

    // The actor the drag last made, and what was selected then.
    private Actor made;
    private RowsSelection selection;

    private FieldDrag(
        ActorRows rows,
        ActorRow from,
        double? time,
        float shown,
        string format,
        Func<ActorSchedule, float, (Actor Actor, int Flag)> change
    )
    {
        (this.from, Time, this.shown, this.format, this.change) = (from, time, shown, format, change);
        (made, selection) = (from.Schedule.Actor, rows.Selection);
    }

    /// <summary>The row whose actor the field changes.</summary>
    public int Row => from.Id;

    /// <summary>The time a flag is added at, or null when the field changes what's there.</summary>
    public double? Time { get; }

    /// <summary>True while the actor isn't as it was when the drag began.</summary>
    public bool Changed => !ReferenceEquals(made, from.Schedule.Actor);

    /// <summary>A drag of a field showing <paramref name="shown"/> in ImGui number <paramref name="format"/>, whose value <paramref name="change"/> gives <paramref name="row"/>'s actor.</summary>
    public static FieldDrag Of(
        ActorRows rows,
        ActorRow row,
        float shown,
        string format,
        Func<ActorSchedule, float, Actor> change
    ) => new(rows, row, null, shown, format, (s, value) => (change(s, value), -1));

    /// <summary>A drag of a field of how <paramref name="row"/>'s actor is seated from <paramref name="time"/>, adding a flag there and selecting it.</summary>
    public static FieldDrag SeatFrom(
        ActorRows rows,
        ActorRow row,
        double time,
        float shown,
        string format,
        Func<ActorSitting, float, ActorSitting> change
    ) =>
        new(
            rows,
            row,
            time,
            shown,
            format,
            (s, value) =>
                s.SittingAt(time) is { Seated: true } now
                    ? FlagEditing.AddSitting(s.Actor, time, change(now, value))
                    : (s.Actor, -1)
        );

    /// <summary>True while the row's actor and what's selected are as the drag last left them.</summary>
    public bool CanGoOn(ActorRows rows) =>
        rows.Selection == selection && ReferenceEquals(rows.Find(Row)?.Schedule.Actor, made);

    /// <summary>Changes the actor, as it was when the drag began, to have <paramref name="value"/>; a value that reads as the first did puts it back.</summary>
    public void To(ActorRows rows, float value)
    {
        var (actor, flag) = ReadsAsShown(value) ? (from.Schedule.Actor, -1) : change(from.Schedule, value);
        if (ReferenceEquals(actor, from.Schedule.Actor))
            rows.PutBack(from, flagless: Time is not null);
        else
            rows.Set(Row, actor, flag: flag >= 0 ? new FlagAt(FlagLane.Sitting, flag) : null);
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
