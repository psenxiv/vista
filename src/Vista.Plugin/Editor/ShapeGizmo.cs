using System.Numerics;
using Dalamud.Bindings.ImGuizmo;
using Vista.Core.Editing;
using Vista.Core.Tracks;

namespace Vista.Plugin.Editor;

/// <summary>The move gizmo, in world or the anchor's own space, and yaw ring on a shape preview's anchor; a drag moves only the preview.</summary>
internal sealed class ShapeGizmo
{
    private const int MoveId = 30;
    private const int YawId = 31;

    private Matrix4x4 matrix;
    private Anchor? dragStart;
    private bool dragRotate;
    private bool dragLocal;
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

    /// <summary>Draws the gizmo on <paramref name="anchor"/> into the current window, returning where a drag has moved it this frame, or null. Call inside the editor window.</summary>
    public Anchor? Draw(EditorView view, Anchor anchor, GizmoMode mode)
    {
        Gizmo.Begin(view);

        if (dragStart is null)
            matrix = PoseMatrix.From(anchor.Position, anchor.Yaw, 0f, 0f);
        var rotate = dragStart is not null ? dragRotate : mode == GizmoMode.Rotate;
        var local = dragStart is not null ? dragLocal : mode == GizmoMode.MoveLocal;
        ImGuizmo.SetID(rotate ? YawId : MoveId);
        Gizmo.Manipulate(
            view,
            rotate ? ImGuizmoOperation.RotateY : ImGuizmoOperation.Translate,
            rotate || local ? ImGuizmoMode.Local : ImGuizmoMode.World,
            ref matrix
        );
        var usingNow = ImGuizmo.IsUsing();
        Hot = usingNow || ImGuizmo.IsOver();

        if (Gizmo.StillHeld(ref waitForRelease, usingNow))
            return null;

        if (!usingNow)
        {
            dragStart = null;
            return null;
        }

        if (dragStart is null)
        {
            dragStart = anchor;
            dragRotate = rotate;
            dragLocal = local;
        }

        return GizmoEdit.MoveAnchor(dragStart.Value, matrix, rotate);
    }
}
