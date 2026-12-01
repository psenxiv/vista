#if DEBUG
using System.Numerics;
using Dalamud.Bindings.ImGuizmo;
using Vista.Core.Camera;
using Vista.Core.Editing;
using Vista.Core.Tracks;
using Vista.Plugin.Editor;

namespace Vista.Plugin.Blocking;

/// <summary>The move gizmo and yaw ring on the chosen actor's starting position, which follows as it's dragged.</summary>
internal sealed class StartGizmo(BlockingSession blocking, PointGizmo points)
{
    private const int MoveId = 20;
    private const int YawId = 21;

    private Matrix4x4 matrix;
    private Anchor? dragStart;
    private bool dragRotate;
    private bool waitForRelease;

    /// <summary>True when the cursor was over the gizmo, or dragging it, at the last draw.</summary>
    public bool Hot { get; private set; }

    /// <summary>Ends a drag in progress, keeping what it moved, for when the gizmo isn't drawn.</summary>
    public void Cancel()
    {
        if (dragStart is not null)
            Gizmo.Drop(ref waitForRelease);
        dragStart = null;
        Hot = false;
    }

    /// <summary>Draws the gizmo into the current window while it's asked for. Call inside the editor window.</summary>
    public void Draw(EditorView view)
    {
        if (!blocking.MovesStart || blocking.Start is not { } start)
        {
            Cancel();
            return;
        }

        // The game's rotation is half a turn from a camera's yaw.
        var anchor = new Anchor(start.Position, Angles.Wrap(start.Rotation + MathF.PI));
        Gizmo.Begin(view);
        if (dragStart is null)
            matrix = PoseMatrix.From(anchor.Position, anchor.Yaw, 0f, 0f);
        var rotate = dragStart is not null ? dragRotate : points.Mode == GizmoMode.Rotate;
        ImGuizmo.SetID(rotate ? YawId : MoveId);
        Gizmo.Manipulate(
            view,
            rotate ? ImGuizmoOperation.RotateY : ImGuizmoOperation.Translate,
            rotate || points.Mode == GizmoMode.MoveLocal ? ImGuizmoMode.Local : ImGuizmoMode.World,
            ref matrix
        );
        var usingNow = ImGuizmo.IsUsing();
        Hot = usingNow || ImGuizmo.IsOver();
        if (Gizmo.StillHeld(ref waitForRelease, usingNow))
            return;

        if (!usingNow)
        {
            dragStart = null;
            return;
        }

        if (dragStart is null)
        {
            dragStart = anchor;
            dragRotate = rotate;
        }

        var edited = GizmoEdit.MoveAnchor(dragStart.Value, matrix, rotate);
        blocking.MoveStart(edited.Position, Angles.Wrap(edited.Yaw - MathF.PI));
    }
}
#endif
