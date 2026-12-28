using System.Numerics;
using Vista.Core.Choreography;
using Vista.Core.Display;
using Xunit;
using static Vista.Tests.Choreography.ChoreographyFixtures;

namespace Vista.Tests.Choreography;

public class FieldDragTests
{
    private readonly FollowedTimeline timeline = new();
    private readonly ActorRows rows;
    private readonly ChoreographyHistory history;

    public FieldDragTests()
    {
        rows = timeline.Rows;
        history = new ChoreographyHistory(
            () => ChoreographyStep.Of(timeline.State.Scene, rows.Snapshot()),
            step =>
            {
                Assert.Null(timeline.State.RestoreChoreographies(step.Choreographies, step.Selected));
                timeline.Reload(step.RowsIn(timeline.State.Scene));
            },
            timeline.State.EditOrder
        );
    }

    /// <summary>A row with one emote at 0 facing <paramref name="degrees"/>, selected, and a drag of its rotation's field from there.</summary>
    private (int Row, FieldDrag Drag) Rotating(float degrees)
    {
        var row = timeline.AddRow();
        rows.Set(row, new Actor(Vector3.Zero, 0f, [Emote(Radians(degrees), 0.0)]));
        rows.SelectAction(row, 0);
        return (
            row,
            FieldDrag.Of(
                rows,
                rows.Find(row)!,
                degrees,
                Units.DegreesField,
                (s, value) => ActionEditing.SetRotation(s, 0, Radians(value))
            )
        );
    }

    private static float Radians(float degrees) => degrees * MathF.PI / 180f;

    /// <summary>A row on a chair in pose 1 from 1 s and standing from 8 s, with no actions, selected.</summary>
    private int Seated()
    {
        var row = rows.Add(Someone, Schedule([]));
        rows.Set(
            row,
            Sitting(new Actor(Vector3.Zero, 0f, []), (1.0, new(SeatKind.Chair, 1)), (8.0, ActorSitting.Standing))
        );
        rows.Select(row);
        return row;
    }

    private FieldDrag RaisingFrom(int row, double time) =>
        FieldDrag.SeatFrom(
            rows,
            rows.Find(row)!,
            time,
            0f,
            Units.YalmsUnitField,
            (now, value) => now with { Height = value }
        );

    private void FlagsAre(int row, params (double Time, ActorSitting Sitting)[] flags) =>
        Assert.Equal(
            flags.Select(f => new ChangePoint<ActorSitting>(f.Time, f.Sitting)),
            rows.Find(row)!.Schedule.Actor.Sitting.Points
        );

    [Fact]
    public void EachValueIsMadeFromTheActorAsTheDragBegan()
    {
        var row = timeline.AddRow();
        var drag = FieldDrag.Of(
            rows,
            rows.Find(row)!,
            0f,
            Units.YalmsField,
            (s, value) => s.Actor with { Position = s.Actor.Position + new Vector3(value, 0f, 0f) }
        );

        drag.To(rows, 1f);
        drag.To(rows, 2f);

        // 2 from the start at 0, not 1 and then 2 more.
        Assert.Equal(new Vector3(2f, 0f, 0f), rows.Find(row)!.Schedule.Actor.Position);
        Assert.True(drag.Changed);
    }

    [Fact]
    public void AWholeDragIsOneStep()
    {
        var (row, drag) = Rotating(45f);

        history.Hold();
        drag.To(rows, 60f);
        drag.To(rows, 90f);
        history.Release();
        Assert.Equal(MathF.PI / 2f, rows.Find(row)!.Schedule.Actor.Actions[0].Rotation!.Value, 1e-5f);

        // The rotation goes back to the 45° before the drag, an eighth of a turn, in one step.
        Assert.True(history.Undo());
        Assert.Equal(MathF.PI / 4f, rows.Find(row)!.Schedule.Actor.Actions[0].Rotation!.Value, 1e-5f);
        Assert.Null(history.UndoStamp);
    }

    [Fact]
    public void ADragBackToWhereItBeganRecordsNothing()
    {
        // The field shows 44.32° as 44.3, which is what dragging back to it gives.
        var (row, drag) = Rotating(44.32f);
        var before = rows.Find(row)!.Schedule.Actor;

        history.Hold();
        drag.To(rows, 50f);
        drag.To(rows, 44.3f);
        history.Release();

        Assert.Same(before, rows.Find(row)!.Schedule.Actor);
        Assert.False(drag.Changed);
        Assert.Null(history.UndoStamp);
    }

    [Fact]
    public void ADragGoesOnOnlyWhileNothingElseChangesItsActorOrTheSelection()
    {
        var (row, drag) = Rotating(45f);
        var other = timeline.AddRow();
        rows.SelectAction(row, 0);
        Assert.True(drag.CanGoOn(rows));

        drag.To(rows, 60f);
        rows.Set(other, new Actor(Vector3.One, 0f, [Emote(start: 0.0)]));
        Assert.True(drag.CanGoOn(rows));

        rows.SelectAction(other, 0);
        Assert.False(drag.CanGoOn(rows));
        rows.SelectAction(row, 0);
        Assert.True(drag.CanGoOn(rows));

        var made = rows.Find(row)!.Schedule.Actor;
        rows.Set(row, made with { Rotation = 1f });
        Assert.False(drag.CanGoOn(rows));
    }

    [Fact]
    public void ADragNeverGoesOnInAnotherChoreography()
    {
        var (row, drag) = Rotating(45f);
        // A duplicate's rows have the same ids and actors.
        var copy = rows.Snapshot();

        rows.Clear();
        Assert.False(drag.CanGoOn(rows));
        rows.Restore(copy, RunsOf);

        Assert.Equal(row, rows.Selected?.Id);
        Assert.False(drag.CanGoOn(rows));
    }

    [Fact]
    public void ASeatDraggedWithOnlyTheActorSelectedAddsOneFlagAtItsTimeAndSelectsIt()
    {
        var row = Seated();
        var drag = RaisingFrom(row, 5.0);

        drag.To(rows, 0.1f);
        Assert.True(drag.CanGoOn(rows));
        drag.To(rows, 0.3f);

        Assert.Equal(5.0, drag.Time);
        // The chair in pose 1 holds at 5 s, so the flag there is that seat, raised by the last value.
        FlagsAre(row, (1.0, new(SeatKind.Chair, 1)), (5.0, new(SeatKind.Chair, 1, 0.3f)), (8.0, ActorSitting.Standing));
        Assert.Equal(new FlagAt(FlagLane.Sitting, 1), rows.SelectedFlag);
        Assert.True(drag.CanGoOn(rows));
    }

    [Fact]
    public void ASeatDraggedBackTakesItsFlagAwayAndRecordsNothing()
    {
        var row = Seated();
        Assert.False(rows.Find(row)!.Placed);
        var drag = RaisingFrom(row, 5.0);

        history.Hold();
        drag.To(rows, 0.3f);
        drag.To(rows, 0f);
        history.Release();

        FlagsAre(row, (1.0, new(SeatKind.Chair, 1)), (8.0, ActorSitting.Standing));
        Assert.Null(rows.SelectedFlag);
        Assert.Equal(row, rows.Selected?.Id);
        Assert.False(rows.Find(row)!.Placed);
        Assert.Null(history.UndoStamp);
        Assert.True(drag.CanGoOn(rows));
    }

    [Fact]
    public void ASeatDraggedWhereNobodySitsChangesNothing()
    {
        var row = Seated();
        var before = rows.Find(row)!.Schedule.Actor;

        // Standing again from 8 s.
        RaisingFrom(row, 9.0).To(rows, 0.3f);

        Assert.Same(before, rows.Find(row)!.Schedule.Actor);
        Assert.Null(rows.SelectedFlag);
    }
}
