using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;
using Dalamud.Interface.Windowing;
using Vista.Core.Choreography;
using Vista.Core.Display;
using Vista.Core.Input;
using Vista.Plugin.Choreography;
using Vista.Plugin.Editor;
using Vista.Plugin.Session;
using Vista.Plugin.Ui.Widgets;

namespace Vista.Plugin.Ui.Windows;

/// <summary>The Timeline window: the toolbar, the timeline, and the Inspector beside it with the add tools and the selection's fields. Closing it lets go of nobody.</summary>
internal sealed class TimelineWindow : Window
{
    /// <summary>The widest the timeline's name gets on the toolbar, unscaled; a longer name is cut.</summary>
    private const float NameWidth = 240f;

    /// <summary>The least width beside the Inspector, which the toolbar needs, unscaled.</summary>
    private const float MinWidth = 560f;
    private const float MinHeight = 320f;

    /// <summary>The size the window opens at the first time, unscaled, besides the Inspector.</summary>
    private static readonly Vector2 OpenSize = new(980f, 460f);

    private readonly GameSession game;
    private readonly Configuration config;
    private readonly ChoreographySession choreography;
    private readonly PointGizmo gizmo;
    private readonly FilePickerWindow picker;
    private readonly GuideWindow guide;
    private readonly TimelineRows timeline;
    private readonly ActionInspector inspector;
    private readonly EmotePicker emotes;
    private readonly Compartments compartments;
    private bool showInspector = true;

    public TimelineWindow(
        GameSession game,
        Configuration config,
        ChoreographySession choreography,
        PointGizmo gizmo,
        FilePickerWindow picker,
        GuideWindow guide
    )
        : base("Timeline (beta)###vista-actors")
    {
        this.game = game;
        this.config = config;
        config.InspectorWidth = PanelWidth.Inspector.Clamp(config.InspectorWidth);
        compartments = new Compartments(config);
        this.choreography = choreography;
        this.gizmo = gizmo;
        this.picker = picker;
        this.guide = guide;
        timeline = new TimelineRows(game, choreography);
        inspector = new ActionInspector(choreography);
        choreography.Changing += (_, _) => inspector.Close();
        emotes = new EmotePicker(choreography);
        RespectCloseHotkey = false;
        // The wheel zooms and scrolls the timeline; it must never scroll the window as well.
        Flags = ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse;
        SizeCondition = ImGuiCond.FirstUseEver;
        BgAlpha = 1f;
    }

    /// <summary>Widens the minimum size and the first size by the Inspector while it's shown.</summary>
    public override void PreDraw()
    {
        // Dalamud multiplies the size and constraints by the global scale, and the Inspector's width is on screen.
        var beside = Compartments.Room(showInspector, config.InspectorWidth) / ImGuiHelpers.GlobalScale;
        SizeConstraints = Layout.AtLeast(new Vector2(MinWidth + beside, MinHeight));
        Size = OpenSize with { X = OpenSize.X + beside };
#if DEBUG
        ShowCloseButton = !game.SelfTestRunning;
#endif
    }

    /// <summary>Shows or hides the Inspector, growing or shrinking the window by its width so the timeline keeps its size.</summary>
    public void ShowInspector(bool shown)
    {
        if (shown == showInspector)
            return;
        showInspector = shown;
        // A field it held is never let go once it's undrawn.
        if (!shown)
            inspector.Close();
        compartments.Shown(shown, config.InspectorWidth);
    }

    public override void OnOpen() => choreography.PanelOpen = true;

    public override void OnClose()
    {
        timeline.Close();
        inspector.Close();
        choreography.PanelOpen = false;
    }

    public override void Draw()
    {
        using var style = WindowStyle.Push();
#if DEBUG
        using var disabled = ImRaii.Disabled(game.SelfTestRunning);
#endif
        DrawToolbar();
        var room = ImGui.GetContentRegionAvail();
        var height = MathF.Max(room.Y, TimelineRows.LeastHeight);
        var width = MathF.Floor(room.X - Compartments.Room(showInspector, config.InspectorWidth));
        timeline.Draw(new Vector2(MathF.Max(1f, width), height));
        if (showInspector)
            DrawInspector(height);
        inspector.SettleUnshown();
        compartments.Resize();
    }

    /// <summary>The Inspector at the right, past the edge that drags its width: the add tools, then the selection's fields.</summary>
    private void DrawInspector(float height)
    {
        ImGui.SameLine(0f, 0f);
        if (compartments.DrawEdge("inspector-edge", config.InspectorWidth, -1f, PanelWidth.Inspector) is { } width)
            config.InspectorWidth = width;
        ImGui.SameLine(0f, 0f);
        using var child = ImRaii.Child("inspector", new Vector2(config.InspectorWidth, height), true);
        if (!child)
            return;
        emotes.Draw();
        ImGui.Separator();
        inspector.Draw();
    }

    /// <summary>Playing at the left, the time, and at the right undo, the gizmo, deleting, the Inspector's toggle and the Timeline's guide page.</summary>
    private void DrawToolbar()
    {
        DrawTransport();
        ImGui.SameLine(0f, ImGui.GetStyle().ItemSpacing.X * 2f);
        DrawTime();
        ImGui.SameLine();
        var buttons = IconButton.RowWidth(
            FontAwesomeIcon.Undo,
            FontAwesomeIcon.Redo,
            FontAwesomeIcon.ArrowsAlt,
            FontAwesomeIcon.SyncAlt,
            FontAwesomeIcon.Trash,
            FontAwesomeIcon.SlidersH,
            FontAwesomeIcon.Question
        );
        DrawChoreographyName(buttons);
        ImGui.SameLine();
        Layout.RightAlign(buttons);
        DrawHistory();
        ImGui.SameLine();
        DrawGizmoMode();
        ImGui.SameLine();
        using (ImRaii.Disabled(!choreography.CanDelete))
            if (
                IconButton.Draw(
                    "timeline-delete",
                    FontAwesomeIcon.Trash,
                    Tip(
                        choreography.Rows.SelectedFlag is { } flag
                                ? $"Delete {FlagLaneNames.Of(flag.Lane).ToLowerInvariant()}"
                            : choreography.Rows.Picked.Count > 1 ? ActionInspector.DeleteActions
                            : "Delete action",
                        HotkeyTable.DeleteSelectedPoints
                    ),
                    danger: true
                )
            )
                choreography.DeleteSelected();
        ImGui.SameLine();
        if (Compartments.Toggle("timeline-inspector", FontAwesomeIcon.SlidersH, "inspector", showInspector))
            ShowInspector(!showInspector);
        ImGui.SameLine();
        if (IconButton.Draw("timeline-guide", FontAwesomeIcon.Question, "Open Timeline help"))
            guide.Show(GuideWindow.TimelinePage);
    }

    /// <summary>The selected choreography's name in a strip between the time and the buttons; clicking it opens the list.</summary>
    private void DrawChoreographyName(float buttonsWidth)
    {
        var spacing = ImGui.GetStyle().ItemSpacing.X;
        var room = ImGui.GetContentRegionAvail().X - buttonsWidth - (spacing * 2f);
        var width = Math.Clamp(room, 1f, Layout.Scaled(NameWidth));
        var name = ChoreographyEditing.Selected(game.State.Scene).Name;
        if (
            NameStrip.Draw(
                "timeline-choreography-name",
                name,
                ChoreographyPickerSource.OpenChoreography,
                choreography.CanEdit,
                width
            )
        )
            picker.Show(FilePickerKind.Choreography);
    }

    private void DrawTransport()
    {
        using (ImRaii.Disabled(!choreography.CanPlay))
        {
            var (icon, tooltip) = choreography.Playing
                ? (FontAwesomeIcon.Pause, "Pause")
                : (FontAwesomeIcon.Play, "Play");
            if (IconButton.Draw("timeline-play", icon, Tip(tooltip, HotkeyTable.Play)))
                choreography.TogglePlay();
            ImGui.SameLine();
            if (
                IconButton.Draw(
                    "timeline-go-to-start",
                    FontAwesomeIcon.StepBackward,
                    Tip("Go to start", HotkeyTable.GoToStart)
                )
            )
                choreography.GoToStart();
        }

        ImGui.SameLine();
        using (ImRaii.Disabled(!choreography.CanPlayTogether))
        {
            if (
                IconButton.Toggle(
                    "timeline-with-camera",
                    FontAwesomeIcon.Video,
                    choreography.WithCamera,
                    "Play with camera"
                )
            )
                choreography.SetWithCamera(!choreography.WithCamera);
        }
    }

    /// <summary>Where the playhead is, and dimmed, the timeline's length.</summary>
    private void DrawTime()
    {
        var end = choreography.End;
        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted(Units.Clock(choreography.Playhead));
        ImGui.SameLine(0f, ImGui.GetStyle().ItemInnerSpacing.X);
        using (ImRaii.PushColor(ImGuiCol.Text, UiColours.Dim()))
            ImGui.TextUnformatted($"/ {Units.Clock(end.Seconds)}{(end.Endless ? $" {Units.Endless}" : string.Empty)}");
    }

    private void DrawHistory()
    {
        using (ImRaii.Disabled(!choreography.CanUndo))
            if (IconButton.Draw("timeline-undo", FontAwesomeIcon.Undo, Tip("Undo", HotkeyTable.Undo)))
                choreography.Undo();
        ImGui.SameLine();
        using (ImRaii.Disabled(!choreography.CanRedo))
            if (IconButton.Draw("timeline-redo", FontAwesomeIcon.Redo, Tip("Redo", HotkeyTable.Redo)))
                choreography.Redo();
    }

    /// <summary>The gizmo's Move, in whichever space was used last, and Rotate.</summary>
    private void DrawGizmoMode()
    {
        var rotates = gizmo.Mode == GizmoMode.Rotate;
        if (IconButton.Toggle("timeline-move", FontAwesomeIcon.ArrowsAlt, !rotates, GizmoTip("Move", rotates)))
            SetRotates(false);
        ImGui.SameLine();
        if (IconButton.Toggle("timeline-rotate", FontAwesomeIcon.SyncAlt, rotates, GizmoTip("Rotate", !rotates)))
            SetRotates(true);
    }

    private void SetRotates(bool rotates)
    {
        if (rotates != (gizmo.Mode == GizmoMode.Rotate))
            gizmo.SetMode(gizmo.ToggleTarget);
    }

    /// <summary>A gizmo button's tooltip, with the key on the one it would switch to.</summary>
    private string GizmoTip(string action, bool next) => next ? Tip(action, HotkeyTable.GizmoToggle) : action;

    /// <summary>A button's tooltip, with its key while that works.</summary>
    private string Tip(string action, HotkeyEntry key) => choreography.CanEdit ? key.Hotkey.Tooltip(action) : action;
}
