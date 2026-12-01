#if DEBUG
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility.Raii;
using Dalamud.Interface.Windowing;
using Vista.Core.Display;
using Vista.Core.Input;
using Vista.Plugin.Choreography;
using Vista.Plugin.Editor;
using Vista.Plugin.Session;
using Vista.Plugin.Ui.Widgets;

namespace Vista.Plugin.Ui.Windows;

/// <summary>The Timeline window: the toolbar, the timeline, the selected block's fields and the emotes. Closing it lets go of nobody.</summary>
internal sealed class TimelineWindow : Window
{
    private const string MorePopup = "##timeline-more";

    private readonly GameSession game;
    private readonly ChoreographySession choreography;
    private readonly PointGizmo gizmo;
    private readonly TimelineRows timeline;
    private readonly ActionInspector inspector;
    private readonly EmotePicker emotes;

    public TimelineWindow(GameSession game, ChoreographySession choreography, PointGizmo gizmo)
        : base("Timeline###vista-actors")
    {
        this.game = game;
        this.choreography = choreography;
        this.gizmo = gizmo;
        timeline = new TimelineRows(game, choreography);
        inspector = new ActionInspector(game, choreography);
        emotes = new EmotePicker(choreography);
        RespectCloseHotkey = false;
        // The wheel zooms and scrolls the timeline; it must never scroll the window as well.
        Flags = ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse;
        Size = new Vector2(980f, 460f);
        SizeCondition = ImGuiCond.FirstUseEver;
        SizeConstraints = Layout.AtLeast(new Vector2(820f, 320f));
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
        using var disabled = ImRaii.Disabled(game.SelfTestRunning);
        DrawToolbar();
        var below = ActionInspector.Height + EmotePicker.Height + (ImGui.GetStyle().ItemSpacing.Y * 3f) + 1f;
        timeline.Draw(MathF.Max(ImGui.GetContentRegionAvail().Y - below, TimelineRows.LeastHeight));
        ImGui.Separator();
        inspector.Draw();
        emotes.Draw();
    }

    /// <summary>Playing at the left, the time, and at the right undo, the gizmo, deleting and what's used rarely.</summary>
    private void DrawToolbar()
    {
        DrawTransport();
        ImGui.SameLine(0f, ImGui.GetStyle().ItemSpacing.X * 2f);
        DrawTime();
        ImGui.SameLine();
        Layout.RightAlign(
            IconButton.RowWidth(
                FontAwesomeIcon.Undo,
                FontAwesomeIcon.Redo,
                FontAwesomeIcon.ArrowsAlt,
                FontAwesomeIcon.SyncAlt,
                FontAwesomeIcon.Trash,
                FontAwesomeIcon.EllipsisH
            )
        );
        DrawHistory();
        ImGui.SameLine();
        DrawGizmoMode();
        ImGui.SameLine();
        using (ImRaii.Disabled(!choreography.CanEdit || choreography.Rows.SelectedAction is null))
            if (
                IconButton.Draw(
                    "timeline-delete",
                    FontAwesomeIcon.Trash,
                    Tip("Delete action", HotkeyTable.DeleteSelectedPoints),
                    danger: true
                )
            )
                choreography.DeleteSelected();
        ImGui.SameLine();
        DrawMore();
    }

    private void DrawTransport()
    {
        using (ImRaii.Disabled(!choreography.CanPlay))
        {
            var (icon, tooltip) = choreography.Playing
                ? (FontAwesomeIcon.Pause, "Pause")
                : (FontAwesomeIcon.Play, "Play");
            if (IconButton.Draw("timeline-play", icon, tooltip))
                choreography.TogglePlay();
            ImGui.SameLine();
            if (IconButton.Draw("timeline-go-to-start", FontAwesomeIcon.StepBackward, "Go to start"))
                choreography.GoToStart();
        }

        ImGui.SameLine();
        if (IconButton.Toggle("timeline-repeat", FontAwesomeIcon.Retweet, choreography.Repeats, "Repeat"))
            choreography.Repeats = !choreography.Repeats;
    }

    /// <summary>Where the playhead is, and dimmed, the timeline's length.</summary>
    private void DrawTime()
    {
        var end = choreography.End;
        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted(Units.Clock(choreography.Playhead));
        ImGui.SameLine(0f, ImGui.GetStyle().ItemInnerSpacing.X);
        using (ImRaii.PushColor(ImGuiCol.Text, UiColours.Dim()))
            ImGui.TextUnformatted(
                $"/ {Units.Clock(end.Seconds)}{(end.Endless ? $" {ShotStrip.EndlessMark}" : string.Empty)}"
            );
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

    /// <summary>What's used rarely: putting everyone back, the test turns, and what placing the actors costs.</summary>
    private void DrawMore()
    {
        if (IconButton.Draw("timeline-more", FontAwesomeIcon.EllipsisH, "More"))
            ImGui.OpenPopup(MorePopup);
        using var popup = ImRaii.Popup(MorePopup);
        if (!popup)
            return;
        if (Menu.Item("Put everyone back"))
            choreography.Release();
        if (Menu.Item("Replace with test turns", choreography.CanEdit && choreography.Rows.Selected is not null))
            choreography.AddTurnsRoutine();
        ImGui.Separator();
        ImGui.TextDisabled(FormattableString.Invariant($"Cost per frame: {choreography.CostMilliseconds:0.00} ms"));
    }
}
#endif
