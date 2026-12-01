#if DEBUG
using System.Numerics;
using Dalamud.Bindings.ImGuizmo;
using Vista.Core.Choreography;
using Vista.Core.Camera;
using Vista.Core.Editing;
using Vista.Plugin.Editor;
using Vista.Plugin.Game;

namespace Vista.Plugin.Choreography;

/// <summary>The move gizmo and ring on the selected action, or on where the selected row starts from with no action selected; the actions follow as it's dragged.</summary>
internal sealed class ActionGizmo(ChoreographySession choreography, PointGizmo points)
{
    private const int MoveId = 20;
    private const int TurnId = 21;

    private Matrix4x4 matrix;
    private Drag? drag;
    private bool abandoned;
    private bool waitForRelease;

    /// <summary>True when the cursor was over the gizmo, or dragging it, at the last draw.</summary>
    public bool Hot { get; private set; }

    /// <summary>The camera's yaw that faces the way an actor's <paramref name="rotation"/> does, half a turn from it.</summary>
    public static float YawOf(float rotation) => Angles.Wrap(rotation + MathF.PI);

    /// <summary>Ends a drag in progress, keeping what it changed, for when the gizmo isn't drawn. Call while drawing.</summary>
    public void Cancel()
    {
        if (drag is not null || abandoned)
            Gizmo.Drop(ref waitForRelease);
        abandoned = false;
        End();
        Hot = false;
    }

    /// <summary>Ends a drag in progress outside drawing, leaving ImGuizmo's own until the next draw.</summary>
    public void Abandon()
    {
        abandoned |= drag is not null;
        End();
        Hot = false;
    }

    /// <summary>Draws the gizmo into the current window while there's something to put it on. Call inside the editor window.</summary>
    public void Draw(EditorView view)
    {
        var shows = choreography is { PanelOpen: true, CanEdit: true };
        if (
            !shows
            || choreography.Rows.Selected is not { Listed: true } row
            || !choreography.IsHere(row.Id)
            || abandoned
            || Interrupted(row)
        )
        {
            Cancel();
            return;
        }

        var action = choreography.Rows.SelectedAction;
        var handle = drag?.From ?? HandleOf(row.Schedule, action);
        var rotate = drag?.Rotate ?? (!handle.Moves || points.Mode == GizmoMode.Rotate);
        var local = drag?.Local ?? (rotate || points.Mode == GizmoMode.MoveLocal);
        Manipulate(view, handle, rotate, local);
        var usingNow = ImGuizmo.IsUsing();
        Hot = usingNow || ImGuizmo.IsOver();
        if (Gizmo.StillHeld(ref waitForRelease, usingNow))
            return;

        if (!usingNow)
        {
            End();
            return;
        }

        drag ??= new Drag(row, action, handle, rotate, local) { Given = row.Schedule.Actor };
        choreography.Dragging = true;
        if (rotate)
            Turn(drag, row.Schedule.Actor);
        else
            Move(drag);
        drag.Given = choreography.Rows.Find(row.Id)?.Schedule.Actor ?? drag.Given;
    }

    /// <summary>True when a drag can't go on: the session ended it, another action is selected, or something else changed the actions.</summary>
    private bool Interrupted(ActorRow row) =>
        drag is not null
        && (
            !choreography.Dragging
            || drag.Row.Id != row.Id
            || drag.ActionIndex != choreography.Rows.SelectedAction
            || !ReferenceEquals(drag.Given, row.Schedule.Actor)
        );

    private void Manipulate(EditorView view, Handle handle, bool rotate, bool local)
    {
        Gizmo.Begin(view);
        if (drag is null)
            matrix = PoseMatrix.From(handle.Position, YawOf(handle.Rotation), 0f, 0f);
        ImGuizmo.SetID(rotate ? TurnId : MoveId);
        Gizmo.Manipulate(
            view,
            rotate ? ImGuizmoOperation.RotateY : ImGuizmoOperation.Translate,
            local ? ImGuizmoMode.Local : ImGuizmoMode.World,
            ref matrix
        );
    }

    /// <summary>Puts the mark on the ground under where it's dragged, or the start where it's dragged.</summary>
    private void Move(Drag dragged)
    {
        var (row, from) = (dragged.Row, dragged.From);
        var to = matrix.Translation;
        var moved = Vector3.Distance(to, from.Position) > GizmoEdit.Tolerance;
        if (dragged.ActionIndex is { } action)
            choreography.Edit(
                row.Id,
                moved ? ActionEditing.SetMark(row.Schedule, action, OnGround(to)) : row.Schedule.Actor
            );
        else
            choreography.MoveStart(row.Id, moved ? to : from.Position, from.Rotation);
    }

    /// <summary>Gives the action, or the start, the rotation the ring is turned to; <paramref name="now"/> has the one it was given last.</summary>
    private void Turn(Drag dragged, Actor now)
    {
        var (row, from) = (dragged.Row, dragged.From);
        var ring = RotationOf(CameraRotation.YawPitch(PoseMatrix.Forward(matrix)).Yaw);
        if (dragged.ActionIndex is { } action)
            choreography.Edit(
                row.Id,
                Same(ring, from.Rotation)
                    ? row.Schedule.Actor
                    : ActionEditing.SetRotation(row.Schedule, action, Steady(now.Actions[action].Rotation, ring))
            );
        else
            choreography.MoveStart(
                row.Id,
                from.Position,
                Same(ring, from.Rotation) ? from.Rotation : Steady(now.Rotation, ring)
            );
    }

    private void End()
    {
        if (drag is not null)
            choreography.Dragging = false;
        drag = null;
    }

    /// <summary>What the gizmo is put on: the action, or the start with none.</summary>
    private static Handle HandleOf(ActorSchedule schedule, int? selected)
    {
        if (selected is not { } action)
            return new Handle(schedule.Actor.Position, schedule.Actor.Rotation, Moves: true);
        var turned = schedule.Turned(action);
        var rotation = schedule.Actor.Actions[action].Rotation ?? turned.Rotation;
        return schedule.Actor.Actions[action] is MoveAction move
            ? new Handle(move.Mark, rotation, Moves: true)
            : new Handle(turned.Position, rotation, Moves: false);
    }

    private static Vector3 OnGround(Vector3 mark) =>
        mark with
        {
            Y = Footing.Height(mark.Y, Ground.Within(mark, Footing.Reach)),
        };

    /// <summary>The rotation an actor has facing the way a camera's <paramref name="yaw"/> does.</summary>
    public static float RotationOf(float yaw) => Angles.Wrap(yaw - MathF.PI);

    private static bool Same(float a, float b) => MathF.Abs(Angles.Delta(a, b)) <= GizmoEdit.Tolerance;

    /// <summary><paramref name="wanted"/>, or the rotation there already when they're the same, so that it doesn't flip between equal angles.</summary>
    private static float Steady(float? there, float wanted) =>
        there is { } rotation && Same(rotation, wanted) ? rotation : wanted;

    /// <summary>Where the gizmo is, the rotation its ring shows, and whether it has arrows.</summary>
    private readonly record struct Handle(Vector3 Position, float Rotation, bool Moves);

    /// <summary>A drag: the row, the action and the gizmo as they were when it began, and the actor it last gave the row.</summary>
    private sealed record Drag(ActorRow Row, int? ActionIndex, Handle From, bool Rotate, bool Local)
    {
        public required Actor Given { get; set; }
    }
}
#endif
