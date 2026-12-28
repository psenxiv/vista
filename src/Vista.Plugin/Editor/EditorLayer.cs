using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Bindings.ImGuizmo;
using Dalamud.Game.ClientState.Keys;
using Dalamud.Interface.Utility;
using Vista.Core.Camera;
using Vista.Core.Display;
using Vista.Core.Editing;
using Vista.Core.Scenes;
using Vista.Core.Session;
using Vista.Core.Tracks;
using Vista.Plugin.Choreography;
using Vista.Plugin.Game;
using Vista.Plugin.Session;
using static Vista.Plugin.Ui.Widgets.Refusal;

namespace Vista.Plugin.Editor;

/// <summary>Everything drawn over the game in Edit and View: every shown track, and in Edit marker clicks and the gizmo.</summary>
internal sealed class EditorLayer
{
    /// <summary>How near a marker's centre, in pixels, the mouse must be to be over it.</summary>
    public const float HitRadius = Overlay.MarkerRadius + 4f;

    /// <summary>Tells a click on the shape preview's unselected mark apart from one on a track's or an actor's.</summary>
    private const int ShapeMarker = -2;

    private const ImGuiWindowFlags BaseFlags =
        ImGuiWindowFlags.NoBackground
        | ImGuiWindowFlags.NoDecoration
        | ImGuiWindowFlags.NoNav
        | ImGuiWindowFlags.NoMove
        | ImGuiWindowFlags.NoBringToFrontOnFocus
        | ImGuiWindowFlags.NoFocusOnAppearing
        | ImGuiWindowFlags.NoSavedSettings;

    private readonly GameSession game;
    private readonly SessionState session;
    private readonly Configuration config;
    private readonly PointGizmo gizmo;
    private readonly AnchorGizmo anchorGizmo;
    private readonly ShapeGizmo shapeGizmo = new();
    private readonly ShapeSelection shapeSelection = new();
    private readonly Overlay overlay = new();
    private readonly ClickSelection clicks = new();
    private PreviewedShape? shapePreview;
    private ShapeDrag? shapeDrag;

    /// <summary>What the timeline draws in the world and takes clicks with while it's open.</summary>
    public ChoreographyLayer? Actors { get; set; }

    /// <summary>A shape not yet added, drawn over the tracks with its gizmo; null for none, which forgets a drag not yet taken.</summary>
    public PreviewedShape? ShapePreview
    {
        get => shapePreview;
        set
        {
            shapePreview = value;
            shapeSelection.Keep(value?.Spot is not null);
            if (value is null)
                shapeDrag = null;
        }
    }

    /// <summary>True while a shape preview shows with its anchor selected, which its gizmo can turn.</summary>
    public bool TurnsShape => ShapePreview is not null && !shapeSelection.LookAt;

    /// <summary>Where the last drag of the shape preview's gizmo moved its anchor or spot, once; null when it hasn't moved since.</summary>
    public ShapeDrag? TakeShapeDrag()
    {
        var drag = shapeDrag;
        shapeDrag = null;
        return drag;
    }

    /// <summary>True while the edited track's path is drawn by how fast its camera turns.</summary>
    public bool Heat { get; set; }

    public EditorLayer(GameSession game, Configuration config, PointGizmo gizmo)
    {
        this.game = game;
        session = game.State;
        this.config = config;
        this.gizmo = gizmo;
        anchorGizmo = new AnchorGizmo(gizmo);
    }

    /// <summary>Draws the editor for this frame. Call from UiBuilder.Draw.</summary>
    public void Draw()
    {
        var editing = session.OverlayEditable;
        var clickable = editing;
        Actors?.Update(editing);
        clickable |= Actors is { Takes: true };
        if (!clickable)
        {
            clicks.Reset();
            Actors?.CancelGizmo();
        }
        if (!editing)
        {
            gizmo.Cancel();
            anchorGizmo.Cancel(session);
            shapeGizmo.Cancel();
        }
        if (!session.OverlayShown)
            return;
        overlay.GlyphDepth = config.CameraScale;
        if (EditorView.Read() is not { } view)
            return;

        var markers = new List<TrackMarker>();
        DrawTracks(view, markers, editing);
        Actors?.Draw(view);
        if (clickable)
            TakeClicks(view, markers, editing);
    }

    /// <summary>Draws every shown track and anchor, adding their markers.</summary>
    private void DrawTracks(EditorView view, List<TrackMarker> markers, bool editing)
    {
        var selectedAnchor = editing ? session.Selection.Anchor : null;

        var scene = session.Scene;
        var edited = session.EditedTrackId;

        // Other tracks first, so the edited track draws on top.
        foreach (var other in SceneEditing.OthersShown(scene, edited))
        {
            var otherWorld = session.World.Shown(other);
            AddMarkers(
                markers,
                other.Id,
                overlay.Draw(view, otherWorld, [], edited: false, session.World.AimPoint(otherWorld))
            );
            if (session.World.TargetPoint(otherWorld) is { } otherTarget)
                Overlay.DrawTargetMarker(view, otherTarget, FirstPosition(otherWorld), edited: false);
            DrawAnchors(view, scene, other, otherWorld, edited: false, selected: null, markers);
        }

        var track =
            editing && gizmo.Preview is { } preview && TrackEditing.IsPoint(session.Track, preview.Index)
                ? TrackEditing.Replace(session.Track, preview.Index, preview.Point)
                : session.Track;
        AddMarkers(
            markers,
            edited,
            overlay.Draw(
                view,
                track,
                editing ? session.Selection.Points : [],
                edited: true,
                session.World.AimPoint(track),
                Heat
            )
        );
        overlay.Prune(scene.Tracks.Select(t => t.Id).ToHashSet());
        if (session.Transport.GhostFrame is { } ghost)
            Overlay.DrawGhost(view, ghost, session.Transport.GhostLookAhead);

        var editedLocal = SceneEditing.Get(scene, edited);
        DrawAnchors(view, scene, editedLocal, track, edited: true, selectedAnchor, markers);
        if (session.World.TargetPoint(track) is { } target)
            Overlay.DrawTargetMarker(view, target, FirstPosition(track), edited: true);
        if (scene.AnchorPlaced)
            markers.Add(
                new TrackMarker(
                    Guid.Empty,
                    -1,
                    Overlay.DrawSceneAnchor(view, scene.Anchor, selectedAnchor == AnchorKind.Scene),
                    MarkerKind.SceneAnchor
                )
            );
        if (ShapePreview is { } shape)
            overlay.DrawPreview(view, shape.Track, shape.Spot, shapeSelection.LookAt);
    }

    /// <summary>True when the cursor was over a gizmo, or dragging it, at the last draw.</summary>
    private bool GizmoHot => Actors is { GizmoHot: true } || gizmo.Hot || anchorGizmo.Hot || shapeGizmo.Hot;

    /// <summary>Makes the markers under the mouse clickable, and runs the gizmos and marker clicks, the tracks' own only while <paramref name="editing"/>.</summary>
    private void TakeClicks(EditorView view, List<TrackMarker> markers, bool editing)
    {
        var io = ImGui.GetIO();
        var hovered = editing
            ? TrackMarkerHitTest.Nearest(markers, session.EditedTrackId, io.MousePos, HitRadius)
            : null;
        if (Actors is { Switched: true })
            clicks.Reset();
        hovered ??= Actors?.Hover(io.MousePos, clicks.HoldingMarker);
        var placing = editing ? ShapePreview : null;
        var overOther = placing is { } shown && !shapeGizmo.Dragging && OverOtherMark(view, shown, io.MousePos);
        if (overOther)
            hovered = ShapeMarker;

        // The window takes the mouse only over a marker, so those clicks never reach the game.
        var flags = BaseFlags;
        if (hovered is null && !clicks.HoldingMarker && !GizmoHot)
            flags |= ImGuiWindowFlags.NoInputs;

        ImGuiHelpers.ForceNextWindowMainViewport();
        ImGui.SetNextWindowPos(view.Origin);
        ImGui.SetNextWindowSize(view.Size);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Vector2.Zero);
        if (ImGui.Begin("##vista-editor", flags))
        {
            ImGuizmo.BeginFrame();
            // Two gizmos at once would fight over the mouse, so a shape being placed has the only one.
            if (placing is { } shape)
            {
                gizmo.Cancel();
                anchorGizmo.Cancel(session);
                var spot = shapeSelection.LookAt ? shape.Spot : null;
                if (shapeGizmo.Draw(view, shape.Anchor, spot, gizmo.Mode, yielding: overOther) is { } drag)
                    shapeDrag = drag;
            }
            else
            {
                shapeGizmo.Cancel();
                if (editing)
                {
                    gizmo.Draw(view, session);
                    anchorGizmo.Draw(view, session);
                }
            }
            if (
                placing is not null
                || (editing && (session.Selection.Point is not null || session.Selection.Anchor is not null))
            )
                Actors?.CancelGizmo();
            else
                Actors?.DrawGizmo(view);

            // Dalamud hides presses from ImGui unless it wants the mouse, so read the button itself.
            var overUi = io.WantCaptureMouse && !ImGui.IsWindowHovered();
            var look = game.CameraAngles ?? (0f, 0f);
            // In View the camera isn't Vista's, so read where it looks from what's shown.
            if (session.Mode == CameraMode.View)
                look = CameraRotation.ViewAngles(view.GizmoView);
            overUi |= Actors is { Switched: true };
            var outcome = clicks.Update(
                PhysicalKeys.IsDown(VirtualKey.LBUTTON),
                io.MousePos,
                look,
                overUi,
                GizmoHot,
                hovered
            );
            if (outcome is { Kind: ClickKind.Select, Index: ShapeMarker })
            {
                shapeSelection.Switch();
                outcome = default;
            }

            if (Actors?.Take(outcome, io.MousePos) == true || !editing)
                outcome = default;
            Apply(outcome, markers);
        }

        ImGui.End();
        ImGui.PopStyleVar();
    }

    /// <summary>True when <paramref name="cursor"/> is over the mark of <paramref name="shape"/> that isn't selected.</summary>
    private bool OverOtherMark(EditorView view, PreviewedShape shape, Vector2 cursor) =>
        shapeSelection.Other(shape.Anchor.Position, shape.Spot) is { } other
        && MarkerHitTest.Nearest([view.ToScreen(other)], cursor, HitRadius) is not null;

    /// <summary>Draws a track's anchor, with its name while names are shown, and Look At point where placed, adding their markers.</summary>
    private void DrawAnchors(
        EditorView view,
        Scene scene,
        Track local,
        Track world,
        bool edited,
        AnchorKind? selected,
        List<TrackMarker> markers
    )
    {
        if (local.ShowsAnchor)
            markers.Add(
                new TrackMarker(
                    local.Id,
                    -1,
                    Overlay.DrawTrackAnchor(
                        view,
                        SceneGeometry.WorldAnchor(scene, local),
                        FirstPosition(world),
                        edited,
                        selected == AnchorKind.Track,
                        config.ShowTrackNames ? local.Name : null,
                        config.TrackNameScale
                    ),
                    MarkerKind.TrackAnchor
                )
            );
        if (local.UsesLookAt)
            markers.Add(
                new TrackMarker(
                    local.Id,
                    -1,
                    Overlay.DrawLookAt(view, world.LookAt, FirstPosition(world), edited, selected == AnchorKind.LookAt),
                    MarkerKind.LookAt
                )
            );
    }

    /// <summary>Selects a clicked point, anchor or Look At point, switching to its track first when it isn't the edited one; a click on empty space clears the selection. With Ctrl or Shift, only the edited track's points respond.</summary>
    private void Apply(ClickOutcome outcome, List<TrackMarker> markers)
    {
        var click = RowPicking.FromKeys(PhysicalKeys.IsDown(HotkeyKeys.Shift), PhysicalKeys.IsDown(HotkeyKeys.Ctrl));
        switch (outcome.Kind)
        {
            case ClickKind.Select when outcome.Index >= 0 && outcome.Index < markers.Count:
                Report(session.Selection.ClickMarker(markers[outcome.Index], click));
                break;
            case ClickKind.Deselect:
                Report(session.Selection.ClickMarker(null, click));
                break;
        }
    }

    private static Vector3? FirstPosition(Track world) => world.Points.Count > 0 ? world.Points[0].Position : null;

    private static void AddMarkers(List<TrackMarker> markers, Guid track, IReadOnlyList<Vector2?> screens)
    {
        for (var i = 0; i < screens.Count; i++)
            markers.Add(new TrackMarker(track, i, screens[i]));
    }
}
