#if DEBUG
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility.Raii;
using Dalamud.Interface.Windowing;
using Vista.Core.Blocking;
using Vista.Core.Display;
using Vista.Core.Session;
using Vista.Plugin.Blocking;
using Vista.Plugin.Editor;
using Vista.Plugin.Game;
using Vista.Plugin.Session;
using Vista.Plugin.Ui.Widgets;

namespace Vista.Plugin.Ui.Windows;

/// <summary>The blocking proof of concept: who's selected, their orders, and the timeline's controls. Closing it doesn't let go of anyone.</summary>
internal sealed class BlockingWindow : Window
{
    private readonly GameSession game;
    private readonly BlockingSession blocking;
    private readonly PointGizmo gizmo;

    public BlockingWindow(GameSession game, BlockingSession blocking, PointGizmo gizmo)
        : base("Blocking###vista-blocking", ImGuiWindowFlags.AlwaysAutoResize | ImGuiWindowFlags.NoCollapse)
    {
        this.game = game;
        this.blocking = blocking;
        this.gizmo = gizmo;
        RespectCloseHotkey = false;
    }

    public override void OnOpen() => blocking.PanelOpen = true;

    public override void OnClose() => blocking.PanelOpen = false;

    public override void Draw()
    {
        using var style = WindowStyle.Push();
        using var disabled = ImRaii.Disabled(game.SelfTestRunning);
        DrawActors();
        using (ImRaii.Disabled(!blocking.CanEdit))
            DrawOrders();
        DrawRows();
        DrawTransport();
        if (ImGui.Button(gizmo.ToggleTarget == GizmoMode.Rotate ? "Rotate###mode" : "Move###mode"))
            gizmo.Toggle();
    }

    private void DrawActors()
    {
        var selected = blocking.SelectedActor;
        ImGui.SetNextItemWidth(Layout.DialogWidth);
        using var combo = ImRaii.Combo("Actor", selected is null ? "Choose an actor" : Label(selected));
        if (!combo)
            return;
        foreach (var (actor, _) in blocking.Actors)
        {
            if (ImGui.Selectable(Label(actor), actor == selected))
                blocking.SelectActor(actor);
        }
    }

    private static string Label(GposeActor actor) => $"{actor.Name} ({actor.Index})";

    /// <summary>Giving the selected actor orders, and changing the selected one.</summary>
    private void DrawOrders()
    {
        if (ImGui.Button(blocking.NextGait == Gait.Walk ? "Walk###gait" : "Run###gait"))
            blocking.ToggleGait();
        ImGui.SameLine();
        using (ImRaii.Disabled(game.State.Mode != CameraMode.Editing))
        {
            if (ImGui.Button("Move under the camera") && Ground.Below(game.CameraPosition) is { } ground)
                blocking.AddMove(game.CameraPosition with { Y = ground });
            ImGui.SameLine();
            if (ImGui.Button("Bring the start to the camera"))
                blocking.BringStartToCamera();
        }

        ImGui.SameLine();
        if (ImGui.Button("Delete"))
            blocking.DeleteSelected();
        ImGui.SameLine();
        if (ImGui.Button("Turns routine"))
            blocking.AddTurnsRoutine();

        foreach (var emote in blocking.Emotes.Recent)
        {
            if (ImGui.Button($"{emote.Name}##{emote.Id}"))
                blocking.AddEmote(emote);
            ImGui.SameLine();
        }

        ImGui.NewLine();
    }

    private void DrawRows()
    {
        foreach (var row in blocking.Rows.Rows.ToArray())
        {
            if (!row.Listed)
                continue;
            using var id = ImRaii.PushId(row.Id);
            var chosen = row.Id == blocking.Rows.Selected?.Id;
            if (ImGui.Selectable(blocking.NameOf(row.Id), chosen && blocking.Rows.SelectedOrder is null))
                blocking.SelectRow(row.Id);
            Warn(blocking.ProblemOf(row.Id));
            foreach (var block in row.Schedule.Blocks)
            {
                var text =
                    $"    {Describe(row.Schedule.Actor.Orders[block.Order])}, {block.Start:0.00} to {block.End:0.00}";
                if (ImGui.Selectable($"{text}##{block.Order}", chosen && blocking.Rows.SelectedOrder == block.Order))
                    blocking.SelectOrder(row.Id, block.Order);
            }
        }
    }

    private string Describe(Order order) =>
        order switch
        {
            MoveOrder move => move.Gait.ToString(),
            EmoteOrder emote => blocking.Emotes.Find(emote.Emote)?.Name ?? "Emote",
            _ => string.Empty,
        };

    private void DrawTransport()
    {
        using (ImRaii.Disabled(!blocking.CanPlay))
        {
            var playing = blocking.Playing;
            if (
                IconButton.Draw(
                    "blocking-play",
                    playing ? FontAwesomeIcon.Pause : FontAwesomeIcon.Play,
                    playing ? "Pause" : "Play"
                )
            )
                blocking.TogglePlay();
            ImGui.SameLine();
            if (IconButton.Draw("blocking-restart", FontAwesomeIcon.StepBackward, "Restart"))
                blocking.Restart();
        }

        ImGui.SameLine();
        var repeats = blocking.Repeats;
        if (ImGui.Checkbox("Repeat", ref repeats))
            blocking.Repeats = repeats;
        ImGui.SameLine();
        if (ImGui.Button("Release"))
            blocking.Release();
        ImGui.SameLine();
        using (ImRaii.Disabled(!blocking.CanPlay))
            DrawPlayhead();
        ImGui.SameLine();
        var end = blocking.End;
        ImGui.TextUnformatted(
            $"{Units.Seconds(blocking.Playhead)} of {Units.Seconds(end.Seconds)}{(end.Endless ? ", endless" : string.Empty)}"
        );
        ImGui.SameLine();
        ImGui.TextDisabled($"{blocking.CostMilliseconds:0.00} ms");
    }

    /// <summary>The playhead's slider; at its right end it gives the end exactly, not the nearest float.</summary>
    private void DrawPlayhead()
    {
        var end = (float)blocking.End.Seconds;
        var time = (float)blocking.Playhead;
        ImGui.SetNextItemWidth(Layout.DialogWidth);
        ImGui.SliderFloat(
            "##playhead",
            ref time,
            0f,
            end,
            " ",
            ImGuiSliderFlags.NoInput | ImGuiSliderFlags.AlwaysClamp
        );
        if (ImGui.IsItemActive())
            blocking.Drag(time >= end ? blocking.End.Seconds : time);
    }

    private static void Warn(string? text)
    {
        if (text is null)
            return;
        using (ImRaii.PushColor(ImGuiCol.Text, UiColours.Amber))
            ImGui.TextUnformatted(text);
    }
}
#endif
