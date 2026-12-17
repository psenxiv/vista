using System.Numerics;
using Dalamud.Bindings.ImGuizmo;
using Vista.Core.Editing;
using Vista.Core.Tracks;

namespace Vista.Plugin.Editor;

/// <summary>One handle of a gizmo on an anchor: its move arrows or yaw ring under its own ImGuizmo ids, and the start, matrix and mode it keeps while dragged.</summary>
internal sealed class GizmoHandle(int moveId, int yawId)
{
    private Matrix4x4 matrix;
    private Anchor start;
    private bool rotate;
    private bool local;

    /// <summary>A handle with move arrows only.</summary>
    public GizmoHandle(int moveId)
        : this(moveId, moveId) { }

    /// <summary>True while this handle is being dragged.</summary>
    public bool Dragging { get; private set; }

    /// <summary>True when the cursor was over the handle at its last draw.</summary>
    public bool Over { get; private set; }

    /// <summary>Where the drag has moved the anchor it started on.</summary>
    public Anchor Moved => GizmoEdit.MoveAnchor(start, matrix, rotate);

    /// <summary>Draws the handle on <paramref name="at"/>: its yaw ring when <paramref name="rotateRing"/>, else its arrows, in the anchor's own space when <paramref name="ownSpace"/>; a drag keeps the mode it started in. Returns true when this draw started a drag, which it can only do unless <paramref name="claimed"/>.</summary>
    /// <remarks>Dalamud's ImGuizmo reports IsUsing for any gizmo, so the caller says whether a drag was already under way or another handle took it this frame.</remarks>
    public bool Draw(EditorView view, Anchor at, bool rotateRing, bool ownSpace, bool claimed)
    {
        if (!Dragging)
        {
            matrix = PoseMatrix.From(at.Position, at.Yaw, 0f, 0f);
            start = at;
            rotate = rotateRing;
            local = ownSpace;
        }

        ImGuizmo.SetID(rotate ? yawId : moveId);
        Gizmo.Manipulate(
            view,
            rotate ? ImGuizmoOperation.RotateY : ImGuizmoOperation.Translate,
            rotate || local ? ImGuizmoMode.Local : ImGuizmoMode.World,
            ref matrix
        );
        Over = ImGuizmo.IsOver();
        if (Dragging || claimed || !ImGuizmo.IsUsing())
            return false;
        Dragging = true;
        return true;
    }

    /// <summary>Ends the handle's drag, keeping what it moved.</summary>
    public void End() => Dragging = false;
}
