using System.Numerics;
using Dalamud.Bindings.ImGuizmo;
using Vista.Core.Tracks;

namespace Vista.Plugin.Editor;

/// <summary>The handles on a shape preview: the move gizmo, in world or the anchor's own space, and yaw ring on its anchor, and the move gizmo on its Look At spot; a drag moves only the preview.</summary>
internal sealed class ShapeGizmo
{
    private const int MoveId = 30;
    private const int YawId = 31;
    private const int SpotId = 32;

    private readonly GizmoHandle anchorHandle = new(MoveId, YawId);
    private readonly GizmoHandle spotHandle = new(SpotId);
    private bool waitForRelease;

    /// <summary>True when the cursor was over either handle, or dragging one, at the last draw.</summary>
    public bool Hot { get; private set; }

    /// <summary>Ends a drag in progress, keeping what it moved, for when the gizmo isn't drawn.</summary>
    public void Cancel()
    {
        if (anchorHandle.Dragging || spotHandle.Dragging)
            Drop();
        Hot = false;
    }

    /// <summary>Draws the handles on <paramref name="anchor"/> and, when given, the Look At <paramref name="spot"/>, both in the world, returning where a drag moved either this frame. Call inside the editor window.</summary>
    public ShapeDrag? Draw(EditorView view, Anchor anchor, Vector3? spot, GizmoMode mode)
    {
        if (spot is null && spotHandle.Dragging)
            Drop();

        var usingBefore = ImGuizmo.IsUsing();
        Gizmo.Begin(view);
        var claimed = usingBefore || spotHandle.Dragging || anchorHandle.Dragging;
        var over = false;
        // The spot starts straight above the anchor, inside its up arrow, so it's drawn first to win a click on both.
        if (spot is { } at)
        {
            claimed |= spotHandle.Draw(view, new Anchor(at, 0f), rotateRing: false, ownSpace: false, claimed);
            over = spotHandle.Over;
        }

        anchorHandle.Draw(
            view,
            anchor,
            rotateRing: mode == GizmoMode.Rotate,
            ownSpace: mode == GizmoMode.MoveLocal,
            claimed
        );
        var usingNow = ImGuizmo.IsUsing();
        Hot = usingNow || over || anchorHandle.Over;

        if (Gizmo.StillHeld(ref waitForRelease, usingNow) || !usingNow)
        {
            anchorHandle.End();
            spotHandle.End();
            return null;
        }

        if (anchorHandle.Dragging)
            return new ShapeDrag(anchorHandle.Moved, null);
        return spotHandle.Dragging ? new ShapeDrag(null, spotHandle.Moved.Position) : null;
    }

    /// <summary>Ends both handles' drags and waits for the mouse to let go.</summary>
    private void Drop()
    {
        anchorHandle.End();
        spotHandle.End();
        Gizmo.Drop(ref waitForRelease);
    }
}
