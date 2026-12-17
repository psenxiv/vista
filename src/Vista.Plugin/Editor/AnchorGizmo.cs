using Dalamud.Bindings.ImGuizmo;
using Vista.Core.Session;
using Vista.Core.Tracks;
using Vista.Plugin.Game;
using static Vista.Plugin.Ui.Widgets.Refusal;

namespace Vista.Plugin.Editor;

/// <summary>The move gizmo, in world or the anchor's own space, and yaw ring on the selected anchor, or the move gizmo alone on the Look At point; a drag previews live and holding Alt moves an anchor alone.</summary>
internal sealed class AnchorGizmo
{
    private const int MoveId = 10;
    private const int YawId = 11;

    private readonly PointGizmo points;
    private readonly GizmoHandle handle = new(MoveId, YawId);
    private AnchorKind? dragKind;
    private Guid dragTrack;
    private bool waitForRelease;

    public AnchorGizmo(PointGizmo points) => this.points = points;

    /// <summary>True when the cursor was over the gizmo, or dragging it, at the last draw.</summary>
    public bool Hot { get; private set; }

    /// <summary>Ends a drag in progress, keeping what it moved, for leaving editing mode.</summary>
    public void Cancel(SessionState session)
    {
        if (handle.Dragging)
        {
            session.EndLiveEdit();
            Drop();
        }

        Hot = false;
    }

    /// <summary>Draws the gizmo on the selected anchor into the current window. Call inside the editor window.</summary>
    public void Draw(EditorView view, SessionState session)
    {
        // An undo mid-drag ends the live edit; the rest of that drag does nothing, as with the fields.
        if (
            handle.Dragging
            && (session.Selection.Anchor != dragKind || session.EditedTrackId != dragTrack || !session.LiveEditing)
        )
        {
            session.EndLiveEdit();
            Drop();
        }

        if (session.Selection.Anchor is not { } kind || Shown(session, kind) is not { } anchor)
        {
            Hot = false;
            handle.End();
            return;
        }

        var usingBefore = ImGuizmo.IsUsing();
        Gizmo.Begin(view);
        // The Look At point has no heading, so its local axes are the world's anyway.
        var started = handle.Draw(
            view,
            anchor,
            rotateRing: kind != AnchorKind.LookAt && points.Mode == GizmoMode.Rotate,
            ownSpace: points.Mode == GizmoMode.MoveLocal,
            claimed: usingBefore
        );
        var usingNow = ImGuizmo.IsUsing();
        Hot = usingNow || handle.Over;

        if (Gizmo.StillHeld(ref waitForRelease, usingNow))
        {
            handle.End();
            return;
        }

        if (usingNow && handle.Dragging)
        {
            if (started)
            {
                dragKind = kind;
                dragTrack = session.EditedTrackId;
                session.BeginLiveEdit();
            }

            var edited = handle.Moved;
            var refusal =
                kind == AnchorKind.LookAt
                    ? session.PreviewLookAt(edited.Position)
                    : session.PreviewAnchor(edited, carry: !PhysicalKeys.IsDown(HotkeyKeys.Alt));
            if (refusal is not null)
            {
                Report(refusal);
                Drop();
            }

            return;
        }

        if (handle.Dragging)
        {
            handle.End();
            session.EndLiveEdit();
        }
    }

    /// <summary>Ends the handle's drag and waits for the mouse to let go.</summary>
    private void Drop()
    {
        handle.End();
        Gizmo.Drop(ref waitForRelease);
    }

    /// <summary>The selected anchor in the world, or the Look At point as an anchor with no yaw.</summary>
    private static Anchor? Shown(SessionState session, AnchorKind kind)
    {
        if (kind != AnchorKind.LookAt)
            return session.Selection.AnchorInWorld;
        return session.Selection.LookAtInWorld is { } point ? new Anchor(point, 0f) : null;
    }
}
