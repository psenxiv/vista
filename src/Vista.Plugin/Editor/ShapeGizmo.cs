using System.Numerics;
using Dalamud.Bindings.ImGuizmo;
using Vista.Core.Tracks;

namespace Vista.Plugin.Editor;

/// <summary>The gizmo on a shape preview's selected mark: move arrows, in world or the anchor's own space, or yaw ring on its anchor, or move arrows on its Look At spot; a drag moves only the preview.</summary>
internal sealed class ShapeGizmo
{
    private const int MoveId = 30;
    private const int YawId = 31;

    private readonly GizmoHandle handle = new(MoveId, YawId);
    private bool dragsSpot;
    private bool waitForRelease;

    /// <summary>True when the cursor was over the gizmo, or dragging it, at the last draw.</summary>
    public bool Hot { get; private set; }

    /// <summary>True while a drag is in progress.</summary>
    public bool Dragging => handle.Dragging;

    /// <summary>Ends a drag in progress, keeping what it moved, for when the gizmo isn't drawn.</summary>
    public void Cancel()
    {
        if (handle.Dragging)
        {
            handle.End();
            Gizmo.Drop(ref waitForRelease);
        }

        Hot = false;
    }

    /// <summary>Draws the gizmo on <paramref name="spot"/> when given, else on <paramref name="anchor"/>, both in the world, returning where a drag moved it this frame. While <paramref name="yielding"/> it's greyed and leaves the mouse to the mark under the cursor. Call inside the editor window.</summary>
    public ShapeDrag? Draw(EditorView view, Anchor anchor, Vector3? spot, GizmoMode mode, bool yielding)
    {
        if (dragsSpot != spot is not null)
            Cancel();
        dragsSpot = spot is not null;

        var claimed = ImGuizmo.IsUsing();
        Gizmo.Begin(view);
        ImGuizmo.Enable(!yielding);
        // The spot has no heading, so it has no ring and its own axes are the world's.
        handle.Draw(
            view,
            spot is { } at ? new Anchor(at, 0f) : anchor,
            rotateRing: spot is null && mode == GizmoMode.Rotate,
            ownSpace: spot is null && mode == GizmoMode.MoveLocal,
            claimed
        );
        ImGuizmo.Enable(true);
        var usingNow = ImGuizmo.IsUsing();
        Hot = !yielding && (usingNow || handle.Over);

        if (Gizmo.StillHeld(ref waitForRelease, usingNow) || !usingNow)
        {
            handle.End();
            return null;
        }

        if (!handle.Dragging)
            return null;
        return spot is null ? new ShapeDrag(handle.Moved, null) : new ShapeDrag(null, handle.Moved.Position);
    }
}
