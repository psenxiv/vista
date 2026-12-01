#if DEBUG
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility.Raii;
using Dalamud.Interface.Windowing;
using Vista.Core.Display;
using Vista.Core.Editing;
using Vista.Core.Tracks.Aiming;
using Vista.Plugin.Blocking;
using Vista.Plugin.Editor;
using Vista.Plugin.Session;
using Vista.Plugin.Ui.Widgets;

namespace Vista.Plugin.Ui.Windows;

/// <summary>The blocking proof of concept: the actor, the speeds, the timeline's controls, and what the actor is doing. Closing it doesn't let go of the actor.</summary>
internal sealed class BlockingWindow : Window
{
    private readonly GameSession game;
    private readonly BlockingSession blocking;
    private readonly PendingEdit<float> fields = new(() => true);

    private readonly PointGizmo gizmo;

    public BlockingWindow(GameSession game, BlockingSession blocking, PointGizmo gizmo)
        : base("Blocking###vista-blocking", ImGuiWindowFlags.AlwaysAutoResize | ImGuiWindowFlags.NoCollapse)
    {
        this.game = game;
        this.blocking = blocking;
        this.gizmo = gizmo;
        RespectCloseHotkey = false;
    }

    /// <summary>Drops an unfinished field edit, since a closed window never reports it letting go, and the gizmo it turned on.</summary>
    public override void OnClose()
    {
        fields.Clear();
        blocking.MovesStart = false;
    }

    public override void Draw()
    {
        using var style = WindowStyle.Push();
        using var disabled = ImRaii.Disabled(game.SelfTestRunning);
        DrawActors();
        DrawStart();
        DrawSpeeds();
        DrawToggles();
        DrawTransport();
        DrawState();
    }

    private void DrawActors()
    {
        ImGui.SetNextItemWidth(Layout.DialogWidth);
        using var combo = ImRaii.Combo("Actor", blocking.Chosen is { } chosen ? Label(chosen) : "Choose an actor");
        if (!combo)
            return;
        var actors = GposeActors.List();
        if (actors.Count == 0)
            ImGui.TextUnformatted("No actors in GPose");
        foreach (var actor in actors)
        {
            if (ImGui.Selectable(Label(actor), actor == blocking.Chosen))
                blocking.Choose(actor);
        }
    }

    private static string Label(GposeActor actor) =>
        $"{NearbyCharacters.Label(actor.Name, actor.World)} ({actor.Index})";

    /// <summary>Moving the starting position: the gizmo, what it does, and bringing the start to the camera.</summary>
    private void DrawStart()
    {
        using var off = ImRaii.Disabled(!blocking.CanMoveStart);
        var moves = blocking.MovesStart;
        if (ImGui.Checkbox("Move the starting position", ref moves))
            blocking.MovesStart = moves;
        ImGui.SameLine();
        using (ImRaii.Disabled(!moves))
        {
            var rotating = gizmo.Mode == GizmoMode.Rotate;
            if (ImGui.Button(rotating ? "Move###start-mode" : "Rotate###start-mode"))
                gizmo.Toggle();
        }

        ImGui.SameLine();
        if (ImGui.Button("Bring to camera"))
            blocking.BringStartToCamera();
    }

    private void DrawSpeeds()
    {
        var move = new PendingField.Range(0.01f, BlockingSession.MinMove, BlockingSession.MaxMove);
        var animation = new PendingField.Range(0.01f, BlockingSession.MinAnimation, BlockingSession.MaxAnimation);
        Field(
            "Walk speed",
            "walk",
            blocking.Moves.Walk,
            move,
            v => blocking.Moves = blocking.Moves with { Walk = v },
            Units.YalmsPerSecondField
        );
        ImGui.SameLine();
        Field(
            "animation",
            "walk-animation",
            blocking.Animation.Walk,
            animation,
            v => blocking.Animation = blocking.Animation with { Walk = v },
            "%.2fx"
        );
        Field(
            "Run speed",
            "run",
            blocking.Moves.Run,
            move,
            v => blocking.Moves = blocking.Moves with { Run = v },
            Units.YalmsPerSecondField
        );
        ImGui.SameLine();
        Field(
            "animation",
            "run-animation",
            blocking.Animation.Run,
            animation,
            v => blocking.Animation = blocking.Animation with { Run = v },
            "%.2fx"
        );
        Field(
            "Turn speed",
            "turn",
            blocking.Turn,
            new PendingField.Range(1f, BlockingSession.MinTurn, BlockingSession.MaxTurn),
            v => blocking.Turn = v,
            "%.0f°/s"
        );
    }

    /// <summary>A label and the number field after it.</summary>
    private void Field(string label, string id, float value, PendingField.Range range, Action<float> set, string format)
    {
        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted(label);
        ImGui.SameLine();
        fields.Draw(id, value, format, Layout.FieldWidth, range, set);
    }

    private void DrawToggles()
    {
        var turns = blocking.TurnsOnly;
        if (ImGui.Checkbox("Only turns", ref turns))
            blocking.TurnsOnly = turns;
        ImGui.SameLine();
        var repeats = blocking.Repeats;
        if (ImGui.Checkbox("Repeat", ref repeats))
            blocking.Repeats = repeats;
        using var off = ImRaii.Disabled(turns);
        var loop = blocking.LoopWave;
        if (ImGui.Checkbox("Loop the wave for 6 s", ref loop))
            blocking.LoopWave = loop;
        var cut = blocking.CutWave;
        if (ImGui.Checkbox("Cut the wave short after 1 s", ref cut))
            blocking.CutWave = cut;
    }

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

    private void DrawState()
    {
        if (blocking.Chosen is not { } actor)
            return;
        ImGui.TextUnformatted($"Index {actor.Index}, {(blocking.Holds ? "held" : "not held")}");
        if (blocking.Moment is { } moment)
            ImGui.TextUnformatted(
                moment.Order is { } order ? $"{moment.Activity}, order {order + 1}" : $"{moment.Activity}"
            );
        Warn(blocking.Refusal);
        Warn(blocking.Note);
        Warn(blocking.MissingEmotes is { } missing ? $"Emotes not found: {missing}" : null);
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
