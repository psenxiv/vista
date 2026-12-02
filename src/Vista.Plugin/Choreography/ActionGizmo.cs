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

    private readonly DragHold hold = new(choreography);
    private Matrix4x4 matrix;
    private Drag? drag;
    private bool waitForRelease;

    /// <summary>True when the cursor was over the gizmo, or dragging it, at the last draw.</summary>
    public bool Hot { get; private set; }

    /// <summary>Ends a drag in progress, keeping what it changed, for when the gizmo isn't drawn. Call while drawing.</summary>
    public void Cancel()
    {
        hold.Drawn();
        if (drag is not null)
            Gizmo.Drop(ref waitForRelease);
        End();
        Hot = false;
    }

    /// <summary>Draws the gizmo into the current window while there's something to put it on. Call inside the editor window.</summary>
    public void Draw(EditorView view)
    {
        hold.Drawn();
        var shows = choreography is { PanelOpen: true, CanEdit: true };
        if (!shows || choreography.Rows.Selected is not { } row || !choreography.CanPlace(row) || Interrupted(row))
        {
            Cancel();
            return;
        }

        var action = choreography.Rows.SelectedAction;
        var handle = drag?.From ?? ActorHandle.Of(row.Schedule, action);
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
        hold.Begin();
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
            hold.Lost
            || drag.Row.Id != row.Id
            || drag.ActionIndex != choreography.Rows.SelectedAction
            || !ReferenceEquals(drag.Given, row.Schedule.Actor)
        );

    private void Manipulate(EditorView view, ActorHandle handle, bool rotate, bool local)
    {
        Gizmo.Begin(view);
        if (drag is null)
            matrix = PoseMatrix.From(handle.Position, Turning.YawOf(handle.Rotation), 0f, 0f);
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
        var floated = Floated(row.Schedule.Actor, dragged.ActionIndex);
        var floats = Footing.FloatsAfter(floated, from.Position.Y, to.Y, Ground.Near(to, Footing.Reach));
        if (dragged.ActionIndex is { } action)
            choreography.Edit(
                row.Id,
                moved
                    ? ActionEditing.SetMark(row.Schedule, action, floats ? to : OnGround(to), floats)
                    : row.Schedule.Actor
            );
        else
            choreography.MoveStart(row.Id, moved ? to : from.Position, from.Rotation, moved ? floats : floated);
    }

    /// <summary>Gives the action, or the start, the rotation the ring is turned to; <paramref name="now"/> has the one it was given last.</summary>
    private void Turn(Drag dragged, Actor now)
    {
        var (row, from) = (dragged.Row, dragged.From);
        var ring = Turning.RotationOf(CameraRotation.YawPitch(PoseMatrix.Forward(matrix)).Yaw);
        if (dragged.ActionIndex is { } action)
            choreography.Edit(
                row.Id,
                GizmoEdit.Same(ring, from.Rotation)
                    ? row.Schedule.Actor
                    : ActionEditing.SetRotation(
                        row.Schedule,
                        action,
                        GizmoEdit.Steady(now.Actions[action].Rotation, ring)
                    )
            );
        else
            choreography.MoveStart(
                row.Id,
                from.Position,
                GizmoEdit.Same(ring, from.Rotation) ? from.Rotation : GizmoEdit.Steady(now.Rotation, ring),
                row.Schedule.Actor.Floats
            );
    }

    private void End()
    {
        hold.End();
        drag = null;
    }

    /// <summary>Whether the start, or the move <paramref name="action"/>'s mark, is held at its height.</summary>
    private static bool Floated(Actor actor, int? action) =>
        action is { } index ? actor.Actions[index] is MoveAction { Floats: true } : actor.Floats;

    private static Vector3 OnGround(Vector3 mark) =>
        mark with
        {
            Y = Footing.Height(mark.Y, Ground.Within(mark, Footing.Reach)),
        };

    /// <summary>A drag: the row, the action and the gizmo as they were when it began, and the actor it last gave the row.</summary>
    private sealed record Drag(ActorRow Row, int? ActionIndex, ActorHandle From, bool Rotate, bool Local)
    {
        public required Actor Given { get; set; }
    }
}
#endif
