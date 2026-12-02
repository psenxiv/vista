#if DEBUG
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;
using Vista.Core.Choreography;
using Vista.Core.Camera;
using Vista.Core.Display;
using Vista.Core.Editing;
using Vista.Core.Session;
using Vista.Plugin.Session;
using Vista.Plugin.Ui.Widgets;

namespace Vista.Plugin.Choreography;

/// <summary>The selected block's fields, or the selected actor's character and what can be done with them.</summary>
internal sealed class ActionInspector(GameSession game, ChoreographySession choreography)
{
    // Wide enough for a negative angle with a decimal.
    private const float FieldWidth = 82f;

    private const string TurnSpeedFormat = "%.0f°/s";
    private const string SpeedFormat = Units.YalmsPerSecondField + " y/s";
    private const string RotationField = "rotation";
    private const string TimesFormat = "%.0f x";
    private const float MostTitle = 120f;
    private const float TitleLeft = 9f;
    private const float CharacterWidth = 190f;

    private static readonly string[] LengthKinds = ["Times", "Seconds", ShotStrip.EndlessMark];

    private static readonly PendingField.Range SpeedRange = new(0.02f, ActionEditing.MinSpeed, ActionEditing.MaxSpeed);

    private static readonly PendingField.Range TurnSpeedRange = new(
        1f,
        Angles.Degrees(ActionEditing.MinTurnSpeed),
        Angles.Degrees(ActionEditing.MaxTurnSpeed)
    );

    /// <summary>No ends: an action's rotation is wrapped as it's set.</summary>
    private static readonly PendingField.Range RotationRange = new(PoseGrid.AngleSpeed, 0f, 0f);

    private static readonly PendingField.Range TimesRange = new(0.05f, 1f, ActionEditing.MaxTimes);

    private static readonly PendingField.Range SecondsRange = new(
        0.02f,
        (float)ActionEditing.MinSeconds,
        (float)ActionEditing.MaxSeconds
    );

    private static readonly PendingField.Range SkipRange = new(0.02f, 0f, (float)ActionEditing.MaxSeconds);

    private readonly PendingEdit<float> pending = new(() => choreography.CanEdit);

    private readonly DragHold dial = new(choreography);

    // True once a drag of the dial has ended, until the mouse is let go.
    private bool dialEnded;

    // What was selected at the last draw.
    private (int? Row, int? ActionIndex) last;

    /// <summary>The height it's always drawn at.</summary>
    public static float Height => ImGui.GetFrameHeight();

    /// <summary>Applies a field still held, since a closed window never reports it let go.</summary>
    public void Close()
    {
        pending.Commit();
        EndDial();
    }

    /// <summary>Draws the selected block's fields, the selected actor's, or who there is to select.</summary>
    public void Draw()
    {
        dial.Drawn();
        // However the dial stops being drawn, its drag ends with the mouse.
        if (!ImGui.IsMouseDown(ImGuiMouseButton.Left))
            EndDial();
        var row = choreography.Rows.Selected;
        var action = choreography.Rows.SelectedAction;
        if (last != (row?.Id, action))
            pending.Commit();
        last = (row?.Id, action);

        const ImGuiWindowFlags Flags = ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse;
        using var child = ImRaii.Child("inspector", new Vector2(0f, Height), false, Flags);
        if (!child)
            return;
        ImGui.AlignTextToFramePadding();
        if (row is null)
            DrawChoice();
        else if (action is { } index)
            using (ImRaii.Disabled(!choreography.CanEditRow(row.Id)))
                DrawAction(new Shown(row.Id, index, row.Schedule));
        else
            DrawActor(row);
    }

    /// <summary>With nobody selected, the characters there are to choose from.</summary>
    private void DrawChoice()
    {
        using var disabled = ImRaii.Disabled(choreography.Actors.Count == 0);
        ImGui.SetNextItemWidth(CharacterWidth * ImGuiHelpers.GlobalScale);
        using var combo = ImRaii.Combo("##actor", "Select a character");
        if (!combo)
            return;
        foreach (var (actor, _) in choreography.Actors)
            if (ImGui.Selectable($"{actor.Name} ({actor.Index})"))
                choreography.SelectActor(actor);
    }

    /// <summary>What can be done with an actor with no action selected, and why they can't be given any if so.</summary>
    private void DrawActor(ActorRow row)
    {
        var problem = choreography.ProblemOf(row.Id);
        var missing = choreography.IsMissing(row.Id);
        DrawCharacter(row, missing);
        var enabled = choreography.CanPlaceRow(row.Id) && game.State.Mode == CameraMode.Editing && row.Listed;
        using (ImRaii.Disabled(!enabled))
            if (ImGui.Button("Move to camera"))
                choreography.BringStartToCamera();
        Tooltip.OnHover("Move start position to the camera");
        DrawPlaceOnGround();
        if (!missing)
            DrawProblem(problem);
    }

    /// <summary>The character an actor is given to and whether they're missing, as a list of those the actions can be given to instead, which opens only when there are some.</summary>
    private void DrawCharacter(ActorRow row, bool missing)
    {
        Ring(row.Id);
        using (ImRaii.Disabled(!AnyoneElse(row)))
        {
            ImGui.SetNextItemWidth(CharacterWidth * ImGuiHelpers.GlobalScale);
            var name = choreography.NameOf(row.Id) + (missing ? " (missing)" : string.Empty);
            using var combo = ImRaii.Combo("##character", name);
            if (combo)
                DrawOthers(row);
        }

        Next();
    }

    private bool AnyoneElse(ActorRow row)
    {
        foreach (var (actor, _) in choreography.Actors)
            if (choreography.CanReassign(row.Id, actor))
                return true;
        return false;
    }

    private void DrawOthers(ActorRow row)
    {
        foreach (var (actor, _) in choreography.Actors)
            if (choreography.CanReassign(row.Id, actor) && ImGui.Selectable($"{actor.Name} ({actor.Index})"))
                choreography.Reassign(row.Id, actor);
    }

    private void DrawAction(Shown shown)
    {
        if (shown.Action is MoveAction move)
        {
            Title(shown.Row, $"{move.Gait} to mark {shown.Mark}");
            DrawSpeed(shown, move);
            Next();
            DrawSetOff(shown, move);
            DrawPlaceOnGround();
        }
        else if (shown.Action is EmoteAction emote)
        {
            var name = choreography.Emotes.Find(emote.Emote)?.Name ?? "Emote";
            Title(shown.Row, RowFit.Ellipsis(name, MostTitle * ImGuiHelpers.GlobalScale, t => ImGui.CalcTextSize(t).X));
            DrawLength(shown, emote);
            Next();
            DrawSkip(shown, emote);
        }

        Next();
        DrawRotation(shown);
        Next();
        DrawTurnSpeed(shown);
        DrawProblem(choreography.ProblemOf(shown.Row));
    }

    private void DrawPlaceOnGround()
    {
        Next();
        using (ImRaii.Disabled(!choreography.CanPlaceOnGround))
            if (ImGui.Button("Place on ground"))
                choreography.PlaceOnGround();
    }

    private static void DrawProblem(string? problem)
    {
        if (problem is null)
            return;
        ImGui.SameLine();
        using (ImRaii.PushColor(ImGuiCol.Text, UiColours.Amber))
            ImGui.TextUnformatted(problem);
    }

    private void DrawSpeed(Shown shown, MoveAction move)
    {
        Label("Speed");
        var speed = move.Speed ?? GaitSpeeds.Default.Of(move.Gait);
        Field(
            shown,
            "speed",
            speed,
            SpeedFormat,
            SpeedRange,
            (s, value) => ActionEditing.SetSpeed(s, shown.Index, value)
        );
        ImGui.SameLine();
        if (Reset("reset-speed", $"Reset {move.Gait.ToString().ToLowerInvariant()} speed", move.Speed is not null))
            Change(shown, s => ActionEditing.SetSpeed(s, shown.Index, null));
    }

    private void DrawSetOff(Shown shown, MoveAction move)
    {
        Label("Start turn");
        var speed = Angles.Degrees(move.SetOffSpeed ?? ActorSchedule.SetOffSpeed);
        Field(
            shown,
            "set-off",
            speed,
            TurnSpeedFormat,
            TurnSpeedRange,
            (s, value) => ActionEditing.SetSetOffSpeed(s, shown.Index, Angles.Radians(value))
        );
        ImGui.SameLine();
        if (Reset("reset-set-off", "Reset start turn", move.SetOffSpeed is not null))
            Change(shown, s => ActionEditing.SetSetOffSpeed(s, shown.Index, null));
    }

    private void DrawTurnSpeed(Shown shown)
    {
        var move = shown.Action is MoveAction;
        Label(move ? "End turn" : "Turn speed");
        var speed = Angles.Degrees(shown.Action.TurnSpeed ?? ActorSchedule.TurnSpeed);
        Field(
            shown,
            "turn",
            speed,
            TurnSpeedFormat,
            TurnSpeedRange,
            (s, value) => ActionEditing.SetTurnSpeed(s, shown.Index, Angles.Radians(value))
        );
        ImGui.SameLine();
        if (Reset("reset-turn", move ? "Reset end turn" : "Reset turn speed", shown.Action.TurnSpeed is not null))
            Change(shown, s => ActionEditing.SetTurnSpeed(s, shown.Index, null));
    }

    /// <summary>The action's rotation as a dial and a field, or dimmed, the way the actor faces without one.</summary>
    private void DrawRotation(Shown shown)
    {
        Label(shown.Action is MoveAction ? "End rotation" : "Rotation");
        var rotation = shown.Action.Rotation;
        var facing = rotation ?? shown.Facing;
        // The dial follows the field while that holds a value.
        var field = FieldId(shown, RotationField);
        var held = pending.HeldBy == field;
        var pointing = held ? Angles.Radians(pending.ValueOr(field, 0f)) : facing;
        var dialled = RotationDial.Draw("dial", pointing, held || rotation is not null, ActorColours.Of(shown.Row));
        Drag(shown, dialled, ImGui.IsItemActive());
        ImGui.SameLine();
        using (ImRaii.PushColor(ImGuiCol.Text, UiColours.Dim(), rotation is null))
            Field(
                shown,
                RotationField,
                EditLimits.AngleDegrees(facing),
                Units.DegreesField,
                RotationRange,
                (s, value) => ActionEditing.SetRotation(s, shown.Index, Angles.Radians(value))
            );
        ImGui.SameLine();
        if (IconButton.RowAction("clear-rotation", FontAwesomeIcon.Times, "Clear rotation", rotation is not null))
            Change(shown, s => ActionEditing.SetRotation(s, shown.Index, null));
    }

    /// <summary>Sets the rotation the dial is dragged to, as one step from when it's taken hold of until it's let go or something else ends it.</summary>
    private void Drag(Shown shown, float? rotation, bool active)
    {
        if (!active || rotation is not { } to)
            return;
        dialEnded |= !choreography.CanEdit || dial.Lost;
        if (dialEnded)
        {
            dial.End();
            return;
        }

        // A field let go of by this press is applied first.
        if (pending.HeldBy is not null)
        {
            pending.Commit();
            return;
        }

        dial.Begin();
        Change(shown, s => ActionEditing.SetRotation(s, shown.Index, to));
    }

    private void EndDial()
    {
        dial.End();
        dialEnded = false;
    }

    /// <summary>How far into the emote it begins.</summary>
    private void DrawSkip(Shown shown, EmoteAction emote)
    {
        Label("Start at");
        Field(
            shown,
            "skip",
            (float)shown.Schedule.SkipOf(emote),
            Units.SecondsField,
            SkipRange,
            (s, value) => ActionEditing.SetSkip(s, shown.Index, value)
        );
    }

    /// <summary>An emote's length: which of the three kinds, and the number the first two have.</summary>
    private void DrawLength(Shown shown, EmoteAction emote)
    {
        int kind = emote.Length switch
        {
            EmoteLength.Times => 0,
            EmoteLength.Seconds => 1,
            _ => 2,
        };
        if (Segments.Draw("length", kind, LengthKinds) is { } chosen && chosen != kind)
            Change(shown, s => ActionEditing.SetLength(s, shown.Index, AsKind(s, shown.Index, chosen)));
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
            ImGui.Dummy(new Vector2(FieldWidth, ImGui.GetFrameHeight()));
    }

    /// <summary>The length an emote has when its kind is changed to one of <see cref="LengthKinds"/>.</summary>
    private static EmoteLength AsKind(ActorSchedule schedule, int index, int kind) =>
        kind switch
        {
            0 => LengthChoice.AsTimes(schedule, index),
            1 => LengthChoice.AsSeconds(schedule, index),
            _ => new EmoteLength.Open(),
        };

    /// <summary>The actor's ring and what's selected, in their colour.</summary>
    private static void Title(int row, string text)
    {
        Ring(row);
        var colour = ActorColours.Of(row);
        ImGui.AlignTextToFramePadding();
        using (ImRaii.PushColor(ImGuiCol.Text, colour))
            ImGui.TextUnformatted(text);
        Next();
    }

    private static void Ring(int row)
    {
        var at = ImGui.GetCursorScreenPos();
        var left = TitleLeft * ImGuiHelpers.GlobalScale;
        var centre = at + new Vector2(left, ImGui.GetFrameHeight() / 2f);
        var radius = TimelineRows.SwatchRadius * ImGuiHelpers.GlobalScale;
        ImGui.GetWindowDrawList().AddCircleFilled(centre, radius, ImGui.GetColorU32(ActorColours.Of(row)));
        ImGui.SetCursorScreenPos(at with { X = at.X + (left * 2f) });
    }

    /// <summary>The gap between one thing that can be set and the next.</summary>
    private static void Next() => ImGui.SameLine(0f, ImGui.GetStyle().ItemSpacing.X * 2.5f);

    private void LengthField(
        Shown shown,
        string name,
        float current,
        string format,
        PendingField.Range range,
        Func<float, EmoteLength> length
    ) =>
        Field(
            shown,
            name,
            current,
            format,
            range,
            (s, value) => ActionEditing.SetLength(s, shown.Index, length(value))
        );

    private void Field(
        Shown shown,
        string name,
        float current,
        string format,
        PendingField.Range range,
        Func<ActorSchedule, float, Actor> change
    ) =>
        pending.Draw(
            FieldId(shown, name),
            current,
            format,
            FieldWidth,
            range,
            value => Change(shown, s => change(s, value))
        );

    private static string FieldId(Shown shown, string name) => $"{name}-{shown.Row}-{shown.Index}";

    /// <summary>Changes an action as it's drawn now, unless it's become another since it was shown.</summary>
    private void Change(Shown shown, Func<ActorSchedule, Actor> change)
    {
        if (choreography.Rows.Find(shown.Row) is not { } row || shown.Index >= row.Schedule.Blocks.Count)
            return;
        var now = row.Schedule.Actor.Actions[shown.Index];
        if (now with { Start = null } == shown.Action with { Start = null })
            choreography.Edit(shown.Row, change(row.Schedule));
    }

    private static void Label(string text)
    {
        ImGui.AlignTextToFramePadding();
        using (ImRaii.PushColor(ImGuiCol.Text, UiColours.Muted()))
            ImGui.TextUnformatted(text);
        ImGui.SameLine();
    }

    /// <summary>A button back to a default, there only while it's not what's used.</summary>
    private static bool Reset(string id, string tooltip, bool changed) =>
        IconButton.RowAction(id, FontAwesomeIcon.History, tooltip, changed);

    /// <summary>An action as it's shown, and the row it was found in.</summary>
    private readonly record struct Shown(int Row, int Index, ActorSchedule Schedule)
    {
        public ActorAction Action => Schedule.Actor.Actions[Index];

        /// <summary>Which of the actor's marks the action goes to, counting from 1.</summary>
        public int Mark => Schedule.Actor.MarkOf(Index);

        /// <summary>The way the actor faces once the action has turned them.</summary>
        public float Facing => Schedule.Turned(Index).Rotation;
    }
}
#endif
