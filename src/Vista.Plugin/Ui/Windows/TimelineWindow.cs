#if DEBUG
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility.Raii;
using Dalamud.Interface.Windowing;
using Vista.Core.Choreography;
using Vista.Core.Display;
using Vista.Core.Input;
using Vista.Core.Session;
using Vista.Plugin.Choreography;
using Vista.Plugin.Editor;
using Vista.Plugin.Session;
using Vista.Plugin.Ui.Widgets;

namespace Vista.Plugin.Ui.Windows;

/// <summary>The choreography proof of concept: the toolbar, the timeline, the selected block's fields and the emotes. Closing it lets go of nobody.</summary>
internal sealed class TimelineWindow : Window
{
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
        Size = new Vector2(900f, 420f);
        SizeCondition = ImGuiCond.FirstUseEver;
        SizeConstraints = Layout.AtLeast(new Vector2(720f, 320f));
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
        var below = ActionInspector.Height + EmotePicker.Height + (ImGui.GetStyle().ItemSpacing.Y * 2f);
        timeline.Draw(MathF.Max(ImGui.GetContentRegionAvail().Y - below, TimelineRows.LeastHeight));
        inspector.Draw();
        emotes.Draw();
    }

    private void DrawToolbar()
    {
        DrawTransport();
        ImGui.SameLine();
        DrawTime();
        ImGui.SameLine();
        DrawGait();
        ImGui.SameLine();
        DrawGizmoMode();
        ImGui.SameLine();
        DrawActionButtons();
        ImGui.SameLine();
        DrawSelectedName();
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
            if (IconButton.Draw("timeline-restart", FontAwesomeIcon.StepBackward, "Restart"))
                choreography.Restart();
        }

        ImGui.SameLine();
        if (IconButton.Toggle("timeline-repeat", FontAwesomeIcon.Redo, choreography.Repeats, "Repeat"))
            choreography.Repeats = !choreography.Repeats;
        ImGui.SameLine();
        if (ImGui.Button("Release"))
            choreography.Release();
    }

    /// <summary>The playhead's time, with the room it takes at the end so that what follows stays put.</summary>
    private void DrawTime()
    {
        var left = ImGui.GetCursorPosX();
        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted(TimeText(choreography.Playhead));
        ImGui.SameLine(left + ImGui.CalcTextSize(TimeText(choreography.End.Seconds)).X);
        ImGui.Dummy(Vector2.Zero);
    }

    private string TimeText(double time)
    {
        var endless = choreography.End.Endless ? ", endless" : string.Empty;
        return $"{Units.SecondsValue(time)} of {Units.Seconds(choreography.End.Seconds)}{endless}";
    }

    /// <summary>Whether the next move is a walk or a run, which changes the selected move too.</summary>
    private void DrawGait()
    {
        var text = MathF.Max(ImGui.CalcTextSize(nameof(Gait.Walk)).X, ImGui.CalcTextSize(nameof(Gait.Run)).X);
        var size = new Vector2(text + (ImGui.GetStyle().FramePadding.X * 2f), 0f);
        using (ImRaii.Disabled(!choreography.CanEdit))
            if (ImGui.Button($"{choreography.NextGait}###gait", size))
                choreography.ToggleGait();
        Tooltip.OnHover("Walk or run, for the next move and the selected one");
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

    /// <summary>A gizmo button's tooltip, with the key on the one it would switch to, in Edit.</summary>
    private string GizmoTip(string action, bool next) =>
        next && game.State.Mode == CameraMode.Editing ? HotkeyTable.GizmoToggle.Hotkey.Tooltip(action) : action;

    private void DrawActionButtons()
    {
        using (ImRaii.Disabled(!choreography.CanEdit || choreography.Rows.SelectedAction is null))
            if (IconButton.Draw("timeline-delete", FontAwesomeIcon.Trash, "Delete action", danger: true))
                choreography.DeleteSelected();
        ImGui.SameLine();
        using (ImRaii.Disabled(!choreography.CanEdit || choreography.Rows.Selected is null))
            if (ImGui.Button("Turns routine"))
                choreography.AddTurnsRoutine();
    }

    /// <summary>The selected actor's name, as much as fits, and at the right what placing the actors costs.</summary>
    private void DrawSelectedName()
    {
        var cost = FormattableString.Invariant($"{choreography.CostMilliseconds:0.00} ms");
        var costWidth = ImGui.CalcTextSize(cost).X;
        var name = choreography.Rows.Selected is { } row ? choreography.NameOf(row.Id) : string.Empty;
        var room = ImGui.GetContentRegionAvail().X - costWidth - ImGui.GetStyle().ItemSpacing.X;
        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted(RowFit.Ellipsis(name, room, text => ImGui.CalcTextSize(text).X));
        ImGui.SameLine();
        Layout.RightAlign(costWidth);
        ImGui.TextDisabled(cost);
    }
}
#endif
