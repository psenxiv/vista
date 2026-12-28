using System.Numerics;
using Vista.Core.Choreography;
using Vista.Plugin.Game;

namespace Vista.Plugin.Choreography;

/// <summary>Adding and setting actors' sitting flags, and naming sittings.</summary>
internal sealed partial class ChoreographySession
{
    /// <summary>Seats the selected actor as <paramref name="sitting"/> from the playhead, selecting its flag.</summary>
    public void AddSitting(ActorSitting sitting) =>
        AddFlag(FlagLane.Sitting, (actor, time) => FlagEditing.AddSitting(actor, time, sitting));

    /// <summary>Gives a row's flag another sitting.</summary>
    public void SetSitting(int row, int flag, ActorSitting sitting) =>
        SetFlag(row, actor => FlagEditing.SetSitting(actor, flag, sitting));

    /// <summary>Changes how a row's actor is seated from <paramref name="time"/>, by a field typed with <paramref name="typed"/> selected.</summary>
    public void SeatFrom(int row, double time, Func<ActorSitting, ActorSitting> change, RowsSelection typed)
    {
        if (!CanEdit || cast.Of(row) is not { Present: true } actor)
            return;
        var outcome = SeatOutcome.Unchanged;
        if (!Change(() => outcome = Rows.SeatFrom(row, time, change, typed)) || outcome == SeatOutcome.Unchanged)
            return;
        if (outcome == SeatOutcome.Selected)
            ClearPoints();
        actor.Asked = true;
    }

    /// <summary>Changes the seat of a row's sitting flag at <paramref name="time"/>, by a field typed with <paramref name="typed"/> selected.</summary>
    public void SetSeat(int row, double time, Func<ActorSitting, ActorSitting> change, RowsSelection typed)
    {
        if (CanEdit)
            Change(() => Rows.SetSeat(row, time, change, typed));
    }

    /// <summary>The name a sitting is shown by: Standing, Chair or Ground, then its pose unless it's the Default.</summary>
    public static string SittingName(ActorSitting sitting) =>
        sitting.Kind is not { } kind ? StandingName
        : sitting.Pose > 0 ? $"{kind}, {PoseName(sitting.Pose)}"
        : kind.ToString();

    /// <summary>The name a pose is shown by: Default for the sit's own, or Pose and its number.</summary>
    public static string PoseName(int pose) => pose > 0 ? $"Pose {pose}" : DefaultPoseName;

    /// <summary>How many alternate poses a sit of <paramref name="kind"/> has.</summary>
    public int PoseCount(SeatKind kind) => Seats(kind)?.Poses.Count ?? 0;

    /// <summary>The selected flag of <paramref name="row"/> when it seats the actor on a chair, with where the actor's mark is as its seat first shows; null otherwise, the ground having no seat to show.</summary>
    public SelectedSeat? SeatOf(ActorRow row)
    {
        if (
            SeatFlagOf(row) is not { } index
            || row.Schedule.Actor.Sitting.Points[index].Value is not { Kind: SeatKind.Chair } seat
        )
            return null;
        var mark = row.Schedule.At(ActorDirection.SeatShows(row.Schedule, index, Emotes.Find, Seats));
        var at = mark.Grounded ? Ground.Footed(mark.Position) : mark.Position;
        return new SelectedSeat(index, seat, SeatKind.Chair, at, mark.Rotation);
    }

    /// <summary>The index of the selected flag of <paramref name="row"/> when it seats the actor on a chair; null otherwise.</summary>
    private int? SeatFlagOf(ActorRow row) =>
        Rows.SelectedFlag is { Lane: FlagLane.Sitting, Index: var index }
        && Rows.Selected == row
        && index < row.Schedule.Actor.Sitting.Count
        && row.Schedule.Actor.Sitting.Points[index].Value.Kind == SeatKind.Chair
            ? index
            : null;

    /// <summary>A selected sitting flag's seat: its index, value and kind, and the actor's place as it first shows.</summary>
    public readonly record struct SelectedSeat(
        int Index,
        ActorSitting Seat,
        SeatKind Kind,
        Vector3 Mark,
        float Rotation
    )
    {
        /// <summary>Where the seat is in the world.</summary>
        public Vector3 Point => SeatPlace.Point(Mark, Rotation, Seat);
    }

    private const string StandingName = "Standing";
    private const string DefaultPoseName = "Default";
}
