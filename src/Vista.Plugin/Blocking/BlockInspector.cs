#if DEBUG
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility.Raii;
using Vista.Core.Blocking;
using Vista.Core.Camera;
using Vista.Core.Display;
using Vista.Core.Editing;
using Vista.Core.Session;
using Vista.Plugin.Session;
using Vista.Plugin.Ui.Widgets;

namespace Vista.Plugin.Blocking;

/// <summary>The selected block's fields, or what can be done with the selected actor.</summary>
internal sealed class BlockInspector(GameSession game, BlockingSession blocking)
{
    private const string TurnSpeedFormat = "%.0f°/s";
    private const string SpeedFormat = Units.YalmsPerSecondField + " y/s";
    private const string TimesFormat = "%.0f";

    private static readonly PendingField.Range SpeedRange = new(0.02f, OrderEditing.MinSpeed, OrderEditing.MaxSpeed);

    private static readonly PendingField.Range TurnSpeedRange = new(
        1f,
        Angles.Degrees(OrderEditing.MinTurnSpeed),
        Angles.Degrees(OrderEditing.MaxTurnSpeed)
    );

    /// <summary>No ends: an order's rotation is wrapped as it's set.</summary>
    private static readonly PendingField.Range RotationRange = new(PoseGrid.AngleSpeed, 0f, 0f);

    private static readonly PendingField.Range TimesRange = new(0.05f, 1f, OrderEditing.MaxTimes);

    private static readonly PendingField.Range SecondsRange = new(
        0.02f,
        (float)OrderEditing.MinSeconds,
        (float)OrderEditing.MaxSeconds
    );

    private readonly PendingEdit<float> pending = new(() => blocking.CanEdit);

    // What was selected at the last draw.
    private (int? Row, int? Order) last;

    /// <summary>The height it's always drawn at.</summary>
    public static float Height => ImGui.GetFrameHeight();

    /// <summary>Applies a field still held, since a closed window never reports it let go.</summary>
    public void Close() => pending.Commit();

    /// <summary>Draws the selected block's fields, the selected actor's, or what to do with nobody selected.</summary>
    public void Draw()
    {
        var row = blocking.Rows.Selected;
        var order = blocking.Rows.SelectedOrder;
        if (last != (row?.Id, order))
            pending.Commit();
        last = (row?.Id, order);

        const ImGuiWindowFlags Flags = ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse;
        using var child = ImRaii.Child("inspector", new Vector2(0f, Height), false, Flags);
        if (!child)
            return;
        ImGui.AlignTextToFramePadding();
        if (row is null)
            DrawChoice();
        else if (order is { } index)
            using (ImRaii.Disabled(!blocking.CanEdit))
                DrawOrder(new Shown(row.Id, index, row.Schedule));
        else
            DrawActor(row);
    }

    /// <summary>What to do with nobody selected, and the characters there are to choose from.</summary>
    private void DrawChoice()
    {
        ImGui.TextDisabled("Click a character to select them, or");
        ImGui.SameLine();
        ImGui.SetNextItemWidth(Layout.DialogWidth);
        using var combo = ImRaii.Combo("##actor", "Choose one");
        if (!combo)
            return;
        foreach (var (actor, _) in blocking.Actors)
            if (ImGui.Selectable($"{actor.Name} ({actor.Index})"))
                blocking.SelectActor(actor);
    }

    /// <summary>What can be done with an actor with no block selected, and why they can't be given orders if so.</summary>
    private void DrawActor(BlockingRow row)
    {
        var enabled = blocking.CanEdit && game.State.Mode == CameraMode.Editing && row.Listed;
        using (ImRaii.Disabled(!enabled))
            if (ImGui.Button("Bring to camera"))
                blocking.BringStartToCamera();
        Tooltip.OnHover("Move where their orders start from to the ground under the camera");
        if (blocking.ProblemOf(row.Id) is not { } problem)
            return;
        ImGui.SameLine();
        using (ImRaii.PushColor(ImGuiCol.Text, UiColours.Amber))
            ImGui.TextUnformatted(problem);
    }

    private void DrawOrder(Shown shown)
    {
        if (shown.Order is MoveOrder move)
            DrawSpeed(shown, move);
        else if (shown.Order is EmoteOrder emote)
            DrawLength(shown, emote);
        ImGui.SameLine();
        DrawTurnSpeed(shown);
        ImGui.SameLine();
        DrawRotation(shown);
    }

    private void DrawSpeed(Shown shown, MoveOrder move)
    {
        Label("Speed");
        var speed = move.Speed ?? GaitSpeeds.Default.Of(move.Gait);
        Field(
            shown,
            "speed",
            speed,
            SpeedFormat,
            SpeedRange,
            (s, value) => OrderEditing.SetSpeed(s, shown.Index, value)
        );
        ImGui.SameLine();
        if (
            Reset("reset-speed", $"Back to the usual {move.Gait.ToString().ToLowerInvariant()}", move.Speed is not null)
        )
            Change(shown, s => OrderEditing.SetSpeed(s, shown.Index, null));
    }

    private void DrawTurnSpeed(Shown shown)
    {
        Label("Turn");
        var speed = Angles.Degrees(shown.Order.TurnSpeed ?? ActorSchedule.TurnSpeed);
        Field(
            shown,
            "turn",
            speed,
            TurnSpeedFormat,
            TurnSpeedRange,
            (s, value) => OrderEditing.SetTurnSpeed(s, shown.Index, Angles.Radians(value))
        );
        ImGui.SameLine();
        if (Reset("reset-turn", "Back to the usual turn speed", shown.Order.TurnSpeed is not null))
            Change(shown, s => OrderEditing.SetTurnSpeed(s, shown.Index, null));
    }

    /// <summary>The order's rotation, or dimmed, the way the actor faces without one.</summary>
    private void DrawRotation(Shown shown)
    {
        Label("Rotation");
        var rotation = shown.Order.Rotation;
        using (ImRaii.PushColor(ImGuiCol.Text, UiColours.Dim(), rotation is null))
            Field(
                shown,
                "rotation",
                EditLimits.AngleDegrees(rotation ?? shown.Facing),
                Units.DegreesField,
                RotationRange,
                (s, value) => OrderEditing.SetRotation(s, shown.Index, Angles.Radians(value))
            );
        ImGui.SameLine();
        if (IconButton.RowAction("clear-rotation", FontAwesomeIcon.Times, "Clear the rotation", rotation is not null))
            Change(shown, s => OrderEditing.SetRotation(s, shown.Index, null));
    }

    /// <summary>An emote's length: which of the three kinds, and the number the first two have.</summary>
    private void DrawLength(Shown shown, EmoteOrder emote)
    {
        Kind<EmoteLength.Times>(shown, emote, "Times", LengthChoice.AsTimes);
        ImGui.SameLine();
        Kind<EmoteLength.Seconds>(shown, emote, "Seconds", LengthChoice.AsSeconds);
        ImGui.SameLine();
        Kind<EmoteLength.Open>(shown, emote, "∞", (_, _) => new EmoteLength.Open());
        ImGui.SameLine();
        if (emote.Length is EmoteLength.Times times)
            LengthField(
                shown,
                "times",
                times.Count,
                TimesFormat,
                TimesRange,
                v => new EmoteLength.Times((int)MathF.Round(v))
            );
        else if (emote.Length is EmoteLength.Seconds seconds)
            LengthField(
                shown,
                "seconds",
                (float)seconds.Value,
                Units.SecondsField,
                SecondsRange,
                v => new EmoteLength.Seconds(v)
            );
        else
            ImGui.Dummy(new Vector2(Layout.FieldWidth, ImGui.GetFrameHeight()));
    }

    /// <summary>The choice of one kind of length, which starts with the length <paramref name="start"/> gives.</summary>
    private void Kind<T>(Shown shown, EmoteOrder emote, string label, Func<ActorSchedule, int, EmoteLength> start)
        where T : EmoteLength
    {
        var chosen = emote.Length is T;
        if (ImGui.RadioButton(label, chosen) && !chosen)
            Change(shown, s => OrderEditing.SetLength(s, shown.Index, start(s, shown.Index)));
    }

    private void LengthField(
        Shown shown,
        string name,
        float current,
        string format,
        PendingField.Range range,
        Func<float, EmoteLength> length
    ) =>
        Field(shown, name, current, format, range, (s, value) => OrderEditing.SetLength(s, shown.Index, length(value)));

    private void Field(
        Shown shown,
        string name,
        float current,
        string format,
        PendingField.Range range,
        Func<ActorSchedule, float, Actor> change
    ) =>
        pending.Draw(
            $"{name}-{shown.Row}-{shown.Index}",
            current,
            format,
            Layout.FieldWidth,
            range,
            value => Change(shown, s => change(s, value))
        );

    /// <summary>Changes an order as it's drawn now, unless it's become another since it was shown.</summary>
    private void Change(Shown shown, Func<ActorSchedule, Actor> change)
    {
        if (blocking.Rows.Find(shown.Row) is not { } row || shown.Index >= row.Schedule.Blocks.Count)
            return;
        var now = row.Schedule.Actor.Orders[shown.Index];
        if (now with { Start = null } == shown.Order with { Start = null })
            blocking.Edit(shown.Row, change(row.Schedule));
    }

    private static void Label(string text)
    {
        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted(text);
        ImGui.SameLine();
    }

    /// <summary>A button back to a default, there only while it's not what's used.</summary>
    private static bool Reset(string id, string tooltip, bool changed) =>
        IconButton.RowAction(id, FontAwesomeIcon.History, tooltip, changed);

    /// <summary>An order as it's shown, and the row it was found in.</summary>
    private readonly record struct Shown(int Row, int Index, ActorSchedule Schedule)
    {
        public Order Order => Schedule.Actor.Orders[Index];

        /// <summary>The way the actor faces once the order has turned them.</summary>
        public float Facing => Schedule.At(Order is EmoteOrder ? Block.Acts : Block.End).Rotation;

        private OrderBlock Block => Schedule.Blocks[Index];
    }
}
#endif
