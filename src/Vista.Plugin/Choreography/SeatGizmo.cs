using System.Numerics;
using Dalamud.Bindings.ImGuizmo;
using Vista.Core.Choreography;
using Vista.Core.Editing;
using Vista.Plugin.Editor;

namespace Vista.Plugin.Choreography;

/// <summary>The move gizmo on the selected sitting flag's seat, up and down and along the actor's facing; a drag is one step to undo.</summary>
internal sealed class SeatGizmo(ChoreographySession choreography)
{
    private const int SeatId = 22;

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

    /// <summary>Draws the gizmo into the current window while a seat is selected. Call inside the editor window.</summary>
    public void Draw(EditorView view)
    {
        hold.Drawn();
        if (
            choreography is not { PanelOpen: true, CanEdit: true }
            || choreography.Rows.Selected is not { } row
            || choreography.SeatOf(row) is not { } seat
            || Interrupted(row, seat)
        )
        {
            Cancel();
            return;
        }

        var held = drag?.From ?? seat;
        if (drag is null)
            matrix = PoseMatrix.From(held.Point, Turning.YawOf(held.Rotation), 0f, 0f);
        Gizmo.Begin(view);
        ImGuizmo.SetID(SeatId);
        Gizmo.Manipulate(
            view,
            ImGuizmoOperation.TranslateY | ImGuizmoOperation.TranslateZ,
            ImGuizmoMode.Local,
            ref matrix
        );
        var usingNow = ImGuizmo.IsUsing();
        Hot = usingNow || ImGuizmo.IsOver();
        if (Gizmo.StillHeld(ref waitForRelease, usingNow))
            return;
        if (!usingNow)
        {
            End();
            return;
        }

        drag ??= new Drag(row.Id, held) { Given = row.Schedule.Actor };
        hold.Begin();
        var (height, depth) = SeatPlace.FromPoint(held.Mark, held.Rotation, held.Kind, matrix.Translation);
        choreography.SetSitting(
            row.Id,
            held.Index,
            held.Seat with
            {
                Height = Math.Clamp(height, SeatPlace.MinHeight, SeatPlace.MaxHeight),
                Depth = Math.Clamp(depth, SeatPlace.MinDepth, SeatPlace.MaxDepth),
            }
        );
        drag.Given = choreography.Rows.Find(row.Id)?.Schedule.Actor ?? drag.Given;
    }

    /// <summary>True when a drag can't go on: the session ended it, another flag is selected, or something else changed the actor.</summary>
    private bool Interrupted(ActorRow row, ChoreographySession.SelectedSeat seat) =>
        drag is not null
        && (
            hold.Lost
            || drag.Row != row.Id
            || drag.From.Index != seat.Index
            || !ReferenceEquals(drag.Given, row.Schedule.Actor)
        );

    private void End()
    {
        hold.End();
        drag = null;
    }

    /// <summary>A drag: the row and the seat as it was when it began, and the actor it last gave the row.</summary>
    private sealed record Drag(int Row, ChoreographySession.SelectedSeat From)
    {
        public required Actor Given { get; set; }
    }
}
