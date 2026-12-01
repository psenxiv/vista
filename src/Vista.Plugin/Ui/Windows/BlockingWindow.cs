#if DEBUG
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility.Raii;
using Dalamud.Interface.Windowing;
using Vista.Core.Blocking;
using Vista.Core.Display;
using Vista.Core.Input;
using Vista.Core.Session;
using Vista.Plugin.Blocking;
using Vista.Plugin.Editor;
using Vista.Plugin.Session;
using Vista.Plugin.Ui.Widgets;

namespace Vista.Plugin.Ui.Windows;

/// <summary>The blocking proof of concept: the toolbar, the timeline, the selected block's fields and the emotes. Closing it lets go of nobody.</summary>
internal sealed class BlockingWindow : Window
{
    private readonly GameSession game;
    private readonly BlockingSession blocking;
    private readonly PointGizmo gizmo;
    private readonly BlockTimeline timeline;
    private readonly BlockInspector inspector;
    private readonly EmotePicker emotes;

    public BlockingWindow(GameSession game, BlockingSession blocking, PointGizmo gizmo)
        : base("Blocking###vista-blocks")
    {
        this.game = game;
        this.blocking = blocking;
        this.gizmo = gizmo;
        timeline = new BlockTimeline(game, blocking);
        inspector = new BlockInspector(game, blocking);
        emotes = new EmotePicker(blocking);
        RespectCloseHotkey = false;
        // The wheel zooms and scrolls the timeline; it must never scroll the window as well.
        Flags = ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse;
        Size = new Vector2(900f, 420f);
        SizeCondition = ImGuiCond.FirstUseEver;
        SizeConstraints = Layout.AtLeast(new Vector2(720f, 320f));
    }

    public override void OnOpen() => blocking.PanelOpen = true;

    public override void OnClose()
    {
        timeline.Close();
        inspector.Close();
        blocking.PanelOpen = false;
    }

    public override void Draw()
    {
        using var style = WindowStyle.Push();
        using var disabled = ImRaii.Disabled(game.SelfTestRunning);
        DrawToolbar();
        var below = BlockInspector.Height + EmotePicker.Height + (ImGui.GetStyle().ItemSpacing.Y * 2f);
        timeline.Draw(MathF.Max(ImGui.GetContentRegionAvail().Y - below, BlockTimeline.LeastHeight));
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
        DrawOrderButtons();
        ImGui.SameLine();
        DrawSelectedName();
    }

    private void DrawTransport()
    {
        using (ImRaii.Disabled(!blocking.CanPlay))
        {
            var (icon, tooltip) = blocking.Playing ? (FontAwesomeIcon.Pause, "Pause") : (FontAwesomeIcon.Play, "Play");
            if (IconButton.Draw("blocking-play", icon, tooltip))
                blocking.TogglePlay();
            ImGui.SameLine();
            if (IconButton.Draw("blocking-restart", FontAwesomeIcon.StepBackward, "Restart"))
                blocking.Restart();
        }

        ImGui.SameLine();
        if (IconButton.Toggle("blocking-repeat", FontAwesomeIcon.Redo, blocking.Repeats, "Repeat"))
            blocking.Repeats = !blocking.Repeats;
        ImGui.SameLine();
        if (ImGui.Button("Release"))
            blocking.Release();
    }

    /// <summary>The playhead's time, with the room it takes at the end so that what follows stays put.</summary>
    private void DrawTime()
    {
        var left = ImGui.GetCursorPosX();
        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted(TimeText(blocking.Playhead));
        ImGui.SameLine(left + ImGui.CalcTextSize(TimeText(blocking.End.Seconds)).X);
        ImGui.Dummy(Vector2.Zero);
    }

    private string TimeText(double time)
    {
        var endless = blocking.End.Endless ? ", endless" : string.Empty;
        return $"{Units.SecondsValue(time)} of {Units.Seconds(blocking.End.Seconds)}{endless}";
    }

    /// <summary>Whether the next move is a walk or a run, which changes the selected move too.</summary>
    private void DrawGait()
    {
        var text = MathF.Max(ImGui.CalcTextSize(nameof(Gait.Walk)).X, ImGui.CalcTextSize(nameof(Gait.Run)).X);
        var size = new Vector2(text + (ImGui.GetStyle().FramePadding.X * 2f), 0f);
        using (ImRaii.Disabled(!blocking.CanEdit))
            if (ImGui.Button($"{blocking.NextGait}###gait", size))
                blocking.ToggleGait();
        Tooltip.OnHover("Walk or run, for the next move and the selected one");
    }

    /// <summary>The gizmo's Move, in whichever space was used last, and Rotate.</summary>
    private void DrawGizmoMode()
    {
        var rotates = gizmo.Mode == GizmoMode.Rotate;
        if (IconButton.Toggle("blocking-move", FontAwesomeIcon.ArrowsAlt, !rotates, GizmoTip("Move", rotates)))
            SetRotates(false);
        ImGui.SameLine();
        if (IconButton.Toggle("blocking-rotate", FontAwesomeIcon.SyncAlt, rotates, GizmoTip("Rotate", !rotates)))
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

    private void DrawOrderButtons()
    {
        using (ImRaii.Disabled(!blocking.CanEdit || blocking.Rows.SelectedOrder is null))
            if (IconButton.Draw("blocking-delete", FontAwesomeIcon.Trash, "Delete block", danger: true))
                blocking.DeleteSelected();
        ImGui.SameLine();
        using (ImRaii.Disabled(!blocking.CanEdit || blocking.Rows.Selected is null))
            if (ImGui.Button("Turns routine"))
                blocking.AddTurnsRoutine();
    }

    /// <summary>The selected actor's name, as much as fits, and at the right what placing the actors costs.</summary>
    private void DrawSelectedName()
    {
        var cost = FormattableString.Invariant($"{blocking.CostMilliseconds:0.00} ms");
        var costWidth = ImGui.CalcTextSize(cost).X;
        var name = blocking.Rows.Selected is { } row ? blocking.NameOf(row.Id) : string.Empty;
        var room = ImGui.GetContentRegionAvail().X - costWidth - ImGui.GetStyle().ItemSpacing.X;
        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted(RowFit.Ellipsis(name, room, text => ImGui.CalcTextSize(text).X));
        ImGui.SameLine();
        Layout.RightAlign(costWidth);
        ImGui.TextDisabled(cost);
    }
}
#endif
