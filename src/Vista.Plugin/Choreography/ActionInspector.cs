using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility.Raii;
using Vista.Core.Camera;
using Vista.Core.Choreography;
using Vista.Core.Display;
using Vista.Core.Editing;
using Vista.Plugin.Ui.Widgets;

namespace Vista.Plugin.Choreography;

/// <summary>The selected block's fields, or which blocks are selected when there are several, the selected flag's target, expression or sitting, or the selected actor's character and what can be done with them, one to a line; an actor's or a flag's under what holds at the playhead.</summary>
internal sealed class ActionInspector(ChoreographySession choreography)
{
    private const string RotationField = "rotation";
    private const string TimesFormat = "%.0f x";
    private const float TitleLeft = 9f;
    private const string SelectCharacter = "Select a character";
    private const string GiveActionsTo = "Give their actions to";
    private const string SeatHeight = "Seat height";
    private const string SeatDepth = "Seat depth";
    private const FontAwesomeIcon PoseIcon = FontAwesomeIcon.Child;
    private const FontAwesomeIcon SeatHeightIcon = FontAwesomeIcon.ArrowsAltV;
    private const FontAwesomeIcon SeatDepthIcon = FontAwesomeIcon.ArrowsAltH;
    private const string AimedRotation = "Turns to face the target";

    /// <summary>The kinds of length's labels, in <see cref="EmoteLengthKind"/>'s order.</summary>
    // In LengthChoice's order of kinds.
    private static readonly (FontAwesomeIcon Icon, string Tooltip)[] LengthKinds =
    [
        (FontAwesomeIcon.Repeat, "Times"),
        (FontAwesomeIcon.Stopwatch, "Seconds"),
        (FontAwesomeIcon.Infinity, "Endless"),
    ];

    private static readonly PendingField.Range SpeedRange = new(0.02f, ActionEditing.MinSpeed, ActionEditing.MaxSpeed);

    private static readonly PendingField.Range TurnSpeedRange = new(
        1f,
        Angles.Degrees(ActionEditing.MinTurnSpeed),
        Angles.Degrees(ActionEditing.MaxTurnSpeed)
    );

    /// <summary>No ends: an action's rotation is wrapped as it's set.</summary>
    private static readonly PendingField.Range RotationRange = new(PoseGrid.AngleSpeed, 0f, 0f);

    private static readonly PendingField.Range TimesRange = new(0.05f, ActionEditing.MinTimes, ActionEditing.MaxTimes);

    private static readonly PendingField.Range SecondsRange = new(
        0.02f,
        (float)ActionEditing.MinSeconds,
        (float)ActionEditing.MaxSeconds
    );

    private static readonly PendingField.Range SeatHeightRange = new(0.01f, SeatPlace.MinHeight, SeatPlace.MaxHeight);

    private static readonly PendingField.Range SeatDepthRange = new(0.01f, SeatPlace.MinDepth, SeatPlace.MaxDepth);

    private static readonly PendingField.Range SkipRange = new(0.02f, 0f, (float)ActionEditing.MaxSeconds);

    /// <summary>The room kept after every field for its reset or clear button, so the fields end in line whether it shows or not.</summary>
    private static float ButtonRoom =>
        MathF.Max(IconButton.Width(FontAwesomeIcon.History), IconButton.Width(FontAwesomeIcon.Times))
        + ImGui.GetStyle().ItemSpacing.X;

    /// <summary>The width a field takes in its cell, leaving room for its button.</summary>
    private static float FieldWidth => MathF.Max(1f, ImGui.GetContentRegionAvail().X - ButtonRoom);

    /// <summary>The width of the widest name the playhead's lists and fields can have.</summary>
    private static float PlayheadLabelWidth =>
        Enum.GetValues<FlagLane>()
            .Select(FlagLaneNames.Of)
            .Append(SeatHeight)
            .Append(SeatDepth)
            .Max(label => ImGui.CalcTextSize(label).X);

    /// <summary>The width of the widest icon beside those names.</summary>
    private static float PlayheadIconWidth =>
        Enum.GetValues<FlagLane>()
            .Select(FlagLaneNames.IconOf)
            .Append(PoseIcon)
            .Append(SeatHeightIcon)
            .Append(SeatDepthIcon)
            .Max(IconButton.GlyphWidth);

    private readonly PendingEdit<float> pending = new(() => choreography.CanEdit);

    // The field the mouse is dragging, which changes what it's for at once.
    private readonly InspectorDrag drag = new(choreography);

    private string targetSearch = string.Empty;
    private string expressionSearch = string.Empty;

    // The expressions found for the search text, found afresh each time a list opens.
    private (string Text, IReadOnlyList<ActorExpression> Found)? expressionFound;

    // What was selected at the last draw, which a value typed then was typed with.
    private RowsSelection? last;

    /// <summary>Applies a field still held, before what it was typed for goes or since a closed window never reports it let go.</summary>
    public void Close()
    {
        pending.Commit();
        drag.End();
    }

    /// <summary>Applies a held field that wasn't drawn this frame, and ends a drag of one. Call each frame, after <see cref="Draw"/> if that's called.</summary>
    public void SettleUnshown()
    {
        pending.SettleUnshown();
        drag.SettleUndrawn();
    }

    /// <summary>Draws the selected block's fields, the list of several, the selected flag's, the selected actor's, or who there is to select.</summary>
    public void Draw()
    {
        var rows = choreography.Rows;
        if (last != rows.Selection)
            pending.Commit();
        // Read only now, since the value applied may have changed them.
        // A field dragged at the playhead stays there until it's let go, though the flag it adds is selected.
        var (row, action, selectedFlag) = (
            rows.Selected,
            rows.SelectedAction,
            drag.Time is null ? rows.SelectedFlag : null
        );
        var selection = last = rows.Selection;

        var acting = row is not null && selectedFlag is null && action is null;
        DrawCharacter(row, acting);
        if (row is null)
            return;
        if (rows.Picked.Count > 1)
            DrawSeveral(rows.PickedInOrder);
        else if (action is { } index)
            using (ImRaii.Disabled(!choreography.CanEdit))
                DrawAction(new Shown(row.Id, index, row.Schedule, selection));
        else
            DrawActor(row, selectedFlag, selection);
    }

    /// <summary>The selected actor's character, or a prompt to select one, as a list that selects anyone in GPose and gives the actor's actions to those with none; with the actor's ring while <paramref name="ring"/>.</summary>
    private void DrawCharacter(ActorRow? row, bool ring)
    {
        if (row is not null && ring)
            Ring(row.Id);
        var missing = row is not null && choreography.IsMissing(row.Id);
        var shown = row is null
            ? SelectCharacter
            : choreography.NameOf(row.Id) + (missing ? " (missing)" : string.Empty);
        using var disabled = ImRaii.Disabled(choreography.Actors.Count == 0);
        ImGui.SetNextItemWidth(ImGui.GetContentRegionAvail().X);
        using var combo = ImRaii.Combo("##actor", shown);
        if (!combo)
            return;
        foreach (var (actor, _) in choreography.Actors)
            if (
                ImGui.Selectable(
                    $"{actor.Name} ({actor.Index})",
                    row is not null && choreography.RowOf(actor) == row.Id
                )
            )
                choreography.SelectActor(actor);
        if (row is not null && AnyoneElse(row))
            DrawOthers(row);
    }

    /// <summary>How many actions are selected, each with its actor, and a button that deletes them.</summary>
    private void DrawSeveral(IReadOnlyList<(int Row, int Action)> picked)
    {
        ImGui.AlignTextToFramePadding();
        using (ImRaii.PushColor(ImGuiCol.Text, UiColours.Muted()))
            ImGui.TextUnformatted($"{picked.Count} actions selected");
        foreach (var (id, action) in picked)
            if (choreography.Rows.Find(id) is { } row)
                DrawPicked(NameOf(row.Schedule, action), choreography.NameOf(id), ActorColours.Of(id));
        using (ImRaii.Disabled(!choreography.CanDelete))
            if (Layout.TextButton("Delete actions", ImGui.GetContentRegionAvail().X))
                choreography.DeleteSelected();
    }

    /// <summary>An action's name and its actor's in their colour, on a line; both cut to fit, the actor's keeping up to half the room.</summary>
    private static void DrawPicked(string action, string actor, uint colour)
    {
        var room = ImGui.GetContentRegionAvail().X - ImGui.GetStyle().ItemSpacing.X;
        var kept = MathF.Min(ImGui.CalcTextSize(actor).X, room / 2f);
        ImGui.TextUnformatted(RowText.Fit(action, room - kept));
        ImGui.SameLine();
        using (ImRaii.PushColor(ImGuiCol.Text, colour))
            ImGui.TextUnformatted(RowText.Fit(actor, ImGui.GetContentRegionAvail().X));
    }

    /// <summary>What holds at the playhead for an actor with no action selected, then their selected flag or what can be done with their start.</summary>
    private void DrawActor(ActorRow row, FlagAt? flag, RowsSelection selection)
    {
        var missing = choreography.IsMissing(row.Id);
        DrawProblem(choreography.ProblemOf(row.Id));
        if (missing && row.Listed)
            DrawGive(row);
        // A pick at the playhead adds nothing for someone who isn't there.
        DrawAtPlayhead(row, flag is null, choreography.CanEdit && !missing, selection);
        if (flag is { } selected)
        {
            DrawFlag(row, selected, selection);
            return;
        }

        DrawPlaceOnGround();
        using (ImRaii.Disabled(!choreography.CanBringStartToCamera))
            if (Layout.TextButton("Move start to camera", ImGui.GetContentRegionAvail().X))
                choreography.BringStartToCamera();
        if (choreography.BringsStartOnlyInEdit)
            Tooltip.OnHover("Only in Edit");
    }

    /// <summary>The playhead's time, and the target, expression and sitting there, each setting its lane from the playhead on; with the seat's own fields when <paramref name="seatFields"/>, and all greyed unless <paramref name="enabled"/>.</summary>
    private void DrawAtPlayhead(ActorRow row, bool seatFields, bool enabled, RowsSelection selection)
    {
        // Where it was as a field dragged there began to change, since the timeline may be playing.
        var playhead = drag.Time ?? choreography.Playhead;
        ImGui.AlignTextToFramePadding();
        using (ImRaii.PushColor(ImGuiCol.Text, UiColours.Muted()))
            ImGui.TextUnformatted($"At playhead {Units.Clock(playhead)}");
        var targets = row.Schedule.Actor.Targets;
        var target = targets.IndexAt(playhead) is { } at ? targets.Points[at].Value : ActorTarget.Nobody;
        var expression = row.Schedule.ExpressionAt(playhead) ?? ActorExpression.None;
        var sitting = row.Schedule.SittingAt(playhead) ?? ActorSitting.Standing;
        using var table = ImRaii.Table("flags", 3, ImGuiTableFlags.SizingFixedFit);
        if (!table)
            return;
        // As wide with the seat's fields as without, so that the lists don't shift as they come and go.
        SetUpColumns(PlayheadIconWidth, PlayheadLabelWidth);
        DrawTarget(row, target, enabled, choreography.AddTarget);
        DrawExpression(expression, enabled, choreography.AddExpression);
        DrawSitting(sitting.Kind, enabled, kind => choreography.AddSitting(new ActorSitting(kind)));
        if (seatFields && sitting.Kind is { } seat)
            DrawSeatFields(
                sitting,
                seat,
                $"actor-{row.Id}",
                enabled,
                choreography.AddSitting,
                change => choreography.SeatFrom(row.Id, playhead, change, selection),
                (shown, change) =>
                    FieldDrag.SeatFrom(choreography.Rows, row, playhead, shown, Units.YalmsUnitField, change)
            );
    }

    private bool AnyoneElse(ActorRow row)
    {
        foreach (var (actor, _) in choreography.Actors)
            if (choreography.CanReassign(row.Id, actor))
                return true;
        return false;
    }

    /// <summary>Under a heading, the characters with no actions that the actor's can be given to.</summary>
    private void DrawOthers(ActorRow row)
    {
        ImGui.Separator();
        using (ImRaii.PushColor(ImGuiCol.Text, UiColours.Dim()))
            ImGui.TextUnformatted(GiveActionsTo);
        DrawTakers(row);
    }

    /// <summary>A list of only the characters the actor's actions can be given to, greyed while there's nobody.</summary>
    private void DrawGive(ActorRow row)
    {
        using var disabled = ImRaii.Disabled(!AnyoneElse(row));
        ImGui.SetNextItemWidth(ImGui.GetContentRegionAvail().X);
        using var combo = ImRaii.Combo("##give", GiveActionsTo);
        if (combo)
            DrawTakers(row);
    }

    /// <summary>The characters the actor's actions can be given to, giving them to the one picked.</summary>
    private void DrawTakers(ActorRow row)
    {
        foreach (var (actor, _) in choreography.Actors)
            if (choreography.CanReassign(row.Id, actor) && ImGui.Selectable($"{actor.Name} ({actor.Index})##give"))
                choreography.Reassign(row.Id, actor);
    }

    /// <summary>Under a line, a flag's time and the target, expression or sitting it sets, or nothing when the row hasn't got it.</summary>
    private void DrawFlag(ActorRow row, FlagAt flag, RowsSelection selection)
    {
        if (!row.Has(flag))
            return;
        var (actor, index) = (row.Schedule.Actor, flag.Index);
        var time = flag.Lane switch
        {
            FlagLane.Target => actor.Targets.Points[index].Time,
            FlagLane.Expression => actor.Expressions.Points[index].Time,
            FlagLane.Sitting => actor.Sitting.Points[index].Time,
            _ => throw new ArgumentOutOfRangeException(nameof(flag), flag, "There's no such row of flags."),
        };
        ImGui.Separator();
        Title(row.Id, FlagLaneNames.Of(flag.Lane), time);
        using var table = ImRaii.Table("flag", 3, ImGuiTableFlags.SizingFixedFit);
        if (!table)
            return;
        SetUpColumns(PlayheadIconWidth, PlayheadLabelWidth);
        switch (flag.Lane)
        {
            case FlagLane.Target:
                DrawTarget(
                    row,
                    actor.Targets.Points[index].Value,
                    choreography.CanEdit,
                    target => choreography.SetTarget(row.Id, index, target)
                );
                break;
            case FlagLane.Expression:
                DrawExpression(
                    actor.Expressions.Points[index].Value,
                    choreography.CanEdit,
                    expression => choreography.SetExpression(row.Id, index, expression)
                );
                break;
            case FlagLane.Sitting:
                DrawSeat(row, index, selection);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(flag), flag, "There's no such row of flags.");
        }
    }

    /// <summary>The target shown, as a search over nobody, the camera, the timeline's other actors and GPose's characters not on it, giving <paramref name="pick"/> the one picked; Enter picks the first found.</summary>
    private void DrawTarget(ActorRow row, ActorTarget shown, bool enabled, Action<ActorTarget> pick)
    {
        Row(FlagLaneNames.IconOf(FlagLane.Target), FlagLaneNames.Of(FlagLane.Target));
        using var disabled = ImRaii.Disabled(!enabled);
        ImGui.SetNextItemWidth(ImGui.GetContentRegionAvail().X);
        using var combo = ImRaii.Combo("##target", choreography.TargetName(shown), ImGuiComboFlags.HeightLarge);
        if (!combo)
            return;
        var entered = SearchBox.Draw(ref targetSearch, ImGuiInputTextFlags.EnterReturnsTrue);
        var text = targetSearch.Trim();
        var found = EmoteSearch.Of([.. Targets(row)], target => target.Name, text);
        if (found.Count == 0)
            SearchBox.Nothing("No matches");
        ActorTarget? picked = null;
        if (entered && text.Length > 0 && found.Count > 0)
        {
            picked = found[0].Target;
            ImGui.CloseCurrentPopup();
        }

        for (var i = 0; i < found.Count; i++)
        {
            // Two characters can have one name.
            using var id = ImRaii.PushId(i);
            if (ImGui.Selectable(found[i].Name, found[i].Target == shown))
                picked = found[i].Target;
        }

        if (picked is not null)
            pick(picked);
    }

    /// <summary>What an actor can target, each with the name it's listed by.</summary>
    private IEnumerable<(ActorTarget Target, string Name)> Targets(ActorRow row)
    {
        yield return (ActorTarget.Nobody, choreography.TargetName(ActorTarget.Nobody));
        yield return (ActorTarget.Camera, choreography.TargetName(ActorTarget.Camera));
        foreach (var other in choreography.Rows.Rows)
            if (other.Listed && other.Id != row.Id)
                yield return (new TargetRow(other.Id), choreography.NameOf(other.Id));
        foreach (var (actor, _) in choreography.Actors)
            if (!OnTimeline(row, actor.Who()))
                yield return (new TargetCharacter(actor.Who() with { Index = 0 }), $"{actor.Name} ({actor.Index})");
    }

    /// <summary>The expression shown, as a search over none and the game's expressions ranked together, giving <paramref name="pick"/> the one picked; Enter picks the first found.</summary>
    private void DrawExpression(ActorExpression shown, bool enabled, Action<ActorExpression> pick)
    {
        Row(FlagLaneNames.IconOf(FlagLane.Expression), FlagLaneNames.Of(FlagLane.Expression));
        using var disabled = ImRaii.Disabled(!enabled);
        ImGui.SetNextItemWidth(ImGui.GetContentRegionAvail().X);
        using var combo = ImRaii.Combo("##expression", choreography.ExpressionName(shown), ImGuiComboFlags.HeightLarge);
        if (!combo)
            return;
        // The list for the playhead and a selected flag's share this, and only one is open at a time.
        if (ImGui.IsWindowAppearing())
            expressionFound = null;
        var entered = SearchBox.Draw(ref expressionSearch, ImGuiInputTextFlags.EnterReturnsTrue);
        var text = expressionSearch.Trim();
        if (expressionFound is not { } cached || cached.Text != text)
        {
            var every = choreography.Expressions.Search(string.Empty).Select(e => new ActorExpression(e.Id)).ToArray();
            expressionFound = (text, EmoteSearch.Of(ActorExpression.None, every, choreography.ExpressionName, text));
        }
        var found = expressionFound.Value.Found;
        if (found.Count == 0)
            SearchBox.Nothing("No matches");
        ActorExpression? picked = null;
        if (entered && text.Length > 0 && found.Count > 0)
        {
            picked = found[0];
            ImGui.CloseCurrentPopup();
        }

        foreach (var expression in found)
            if (
                ImGui.Selectable($"{choreography.ExpressionName(expression)}###{expression.Emote}", expression == shown)
            )
                picked = expression;
        if (picked is not null)
            pick(picked);
    }

    /// <summary>The sitting shown, as a list of standing, a chair and the ground, giving <paramref name="pick"/> the kind picked.</summary>
    private static void DrawSitting(SeatKind? shown, bool enabled, Action<SeatKind?> pick)
    {
        Row(FlagLaneNames.IconOf(FlagLane.Sitting), FlagLaneNames.Of(FlagLane.Sitting));
        using var disabled = ImRaii.Disabled(!enabled);
        ImGui.SetNextItemWidth(ImGui.GetContentRegionAvail().X);
        using var combo = ImRaii.Combo("##sitting", ChoreographySession.SittingName(new ActorSitting(shown)));
        if (!combo)
            return;
        foreach (var kind in Kinds)
            if (
                ImGui.Selectable(ChoreographySession.SittingName(new ActorSitting(kind)), kind == shown)
                && kind != shown
            )
                pick(kind);
    }

    /// <summary>A sitting flag's kind and, for a seat, its pose and, for a chair, its height and depth.</summary>
    private void DrawSeat(ActorRow row, int index, RowsSelection selection)
    {
        var (time, shown) = row.Schedule.Actor.Sitting.Points[index];
        DrawSitting(
            shown.Kind,
            choreography.CanEdit,
            kind => choreography.SetSitting(row.Id, index, new ActorSitting(kind))
        );
        if (shown.Kind is { } seat)
            DrawSeatFields(
                shown,
                seat,
                $"{row.Id}-{index}",
                choreography.CanEdit,
                sitting => choreography.SetSitting(row.Id, index, sitting),
                change => choreography.SetSeat(row.Id, time, change, selection),
                (from, change) =>
                    FieldDrag.Of(
                        choreography.Rows,
                        row,
                        from,
                        Units.YalmsUnitField,
                        (s, value) => FlagEditing.SetSitting(s.Actor, index, change(shown, value))
                    )
            );
    }

    /// <summary>A seat's pose, and for a chair its height and depth, giving <paramref name="pick"/> the sitting with the pose picked and <paramref name="apply"/> how a typed field changes it; <paramref name="begin"/> begins a field's drag from the value shown.</summary>
    private void DrawSeatFields(
        ActorSitting shown,
        SeatKind kind,
        string id,
        bool enabled,
        Action<ActorSitting> pick,
        Action<Func<ActorSitting, ActorSitting>> apply,
        Func<float, Func<ActorSitting, float, ActorSitting>, FieldDrag> begin
    )
    {
        DrawPose(shown, kind, enabled, pose => pick(shown with { Pose = pose }));
        if (kind != SeatKind.Chair)
            return;
        SeatField(
            id,
            SeatHeight,
            "height",
            SeatHeightIcon,
            shown.Height,
            SeatHeightRange,
            enabled,
            (now, value) => now with { Height = value },
            apply,
            begin
        );
        SeatField(
            id,
            SeatDepth,
            "depth",
            SeatDepthIcon,
            shown.Depth,
            SeatDepthRange,
            enabled,
            (now, value) => now with { Depth = value },
            apply,
            begin
        );
    }

    /// <summary>The pose shown, as a list of the sit's own and its alternates by number, giving <paramref name="pick"/> the one picked.</summary>
    private void DrawPose(ActorSitting shown, SeatKind kind, bool enabled, Action<int> pick)
    {
        Row(PoseIcon, "Pose");
        using var disabled = ImRaii.Disabled(!enabled);
        ImGui.SetNextItemWidth(ImGui.GetContentRegionAvail().X);
        using var combo = ImRaii.Combo("##pose", ChoreographySession.PoseName(shown.Pose));
        if (!combo)
            return;
        for (var pose = 0; pose <= choreography.PoseCount(kind); pose++)
            if (ImGui.Selectable(ChoreographySession.PoseName(pose), pose == shown.Pose) && pose != shown.Pose)
                pick(pose);
    }

    /// <summary>A seat's height or depth as a drag field in yalms, which <paramref name="change"/> gives a sitting: <paramref name="apply"/> takes a typed one, and <paramref name="begin"/> begins a drag.</summary>
    private void SeatField(
        string id,
        string label,
        string name,
        FontAwesomeIcon icon,
        float current,
        PendingField.Range range,
        bool enabled,
        Func<ActorSitting, float, ActorSitting> change,
        Action<Func<ActorSitting, ActorSitting>> apply,
        Func<float, Func<ActorSitting, float, ActorSitting>, FieldDrag> begin
    )
    {
        Row(icon, label);
        using var disabled = ImRaii.Disabled(!enabled);
        Field(
            $"{name}-{id}",
            current,
            Units.YalmsUnitField,
            range,
            enabled,
            value => apply(now => change(now, value)),
            () => begin(current, change)
        );
    }

    /// <summary>True when <paramref name="who"/> is the selected row's actor or a listed row's.</summary>
    private bool OnTimeline(ActorRow selected, ActorCharacter who)
    {
        if (selected.Who.Resembles(who))
            return true;
        foreach (var other in choreography.Rows.Rows)
            if (other.Listed && other.Who.Resembles(who))
                return true;
        return false;
    }

    private static readonly SeatKind?[] Kinds = [null, SeatKind.Chair, SeatKind.Ground];

    /// <summary>The columns fields are laid out in: icon, name, and the field in the rest; the icons <paramref name="icons"/> and the names <paramref name="labels"/> wide, or as wide as the widest drawn when that's 0.</summary>
    private static void SetUpColumns(float icons = 0f, float labels = 0f)
    {
        ImGui.TableSetupColumn("##icon", ImGuiTableColumnFlags.WidthFixed, icons);
        ImGui.TableSetupColumn("##label", ImGuiTableColumnFlags.WidthFixed, labels);
        ImGui.TableSetupColumn("##field", ImGuiTableColumnFlags.WidthStretch);
    }

    private void DrawAction(Shown shown)
    {
        var move = shown.Action as MoveAction;
        var emote = shown.Action as EmoteAction;
        Title(shown.Row, NameOf(shown.Schedule, shown.Index), shown.Schedule.Blocks[shown.Index].Start);
        DrawProblem(choreography.ProblemOf(shown.Row));
        if (move is not null)
            DrawPlaceOnGround();

        using var table = ImRaii.Table("fields", 3, ImGuiTableFlags.SizingFixedFit);
        if (!table)
            return;
        SetUpColumns();
        if (move is not null)
        {
            DrawSpeed(shown, move);
            DrawSetOff(shown, move);
        }
        else if (emote is not null)
        {
            DrawLength(shown, emote);
            DrawSkip(shown);
        }

        DrawRotation(shown);
        DrawTurnSpeed(shown);
    }

    /// <summary>What an action is called: a move by its gait and mark, an emote by its name in the game.</summary>
    private string NameOf(ActorSchedule schedule, int action) =>
        schedule.Actor.Actions[action] switch
        {
            MoveAction move => $"{move.Gait} to mark {schedule.Actor.MarkOf(action)}",
            EmoteAction emote => choreography.Emotes.Find(emote.Emote)?.Name ?? "Emote",
            var other => throw new ArgumentOutOfRangeException(nameof(action), other, "There's no such action."),
        };

    private void DrawPlaceOnGround()
    {
        using (ImRaii.Disabled(!choreography.CanPlaceOnGround))
            if (Layout.TextButton("Place on ground", ImGui.GetContentRegionAvail().X))
                choreography.PlaceOnGround();
        if (choreography.Rows.SelectedFloats is false)
            Tooltip.OnHover("Already on the ground");
    }

    private static void DrawProblem(string? problem)
    {
        if (problem is null)
            return;
        using (ImRaii.PushColor(ImGuiCol.Text, UiColours.Amber))
            ImGui.TextWrapped(problem);
    }

    /// <summary>Starts a field's line: its icon and name, with <paramref name="tip"/> on hovering the name, then the cell the field goes in.</summary>
    private static void Row(FontAwesomeIcon? icon, string label, string? tip = null)
    {
        ImGui.TableNextRow();
        ImGui.TableNextColumn();
        if (icon is { } glyph)
        {
            ImGui.AlignTextToFramePadding();
            IconButton.Glyph(glyph, UiColours.Muted());
        }

        ImGui.TableNextColumn();
        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted(label);
        if (tip is not null)
            Tooltip.OnHover(tip);
        ImGui.TableNextColumn();
    }

    private void DrawSpeed(Shown shown, MoveAction move)
    {
        var speed = move.Speed ?? GaitSpeeds.Default.Of(move.Gait);
        Row(FontAwesomeIcon.TachometerAlt, "Speed", "Yalms per second");
        Field(
            shown,
            "speed",
            speed,
            Units.YalmsPerSecondField(speed) + " y/s",
            SpeedRange,
            (s, value) => ActionEditing.SetSpeed(s, shown.Index, value)
        );
        if (Reset("reset-speed", $"Reset {move.Gait.ToString().ToLowerInvariant()} speed", move.Speed is not null))
            Change(shown, s => ActionEditing.SetSpeed(s, shown.Index, null));
    }

    private void DrawSetOff(Shown shown, MoveAction move)
    {
        var speed = Angles.Degrees(move.SetOffSpeed ?? ActorSchedule.SetOffSpeed);
        Row(FontAwesomeIcon.RedoAlt, "Start turn", "How fast they turn as they set off");
        Field(
            shown,
            "set-off",
            speed,
            Units.TurnSpeedField,
            TurnSpeedRange,
            (s, value) => ActionEditing.SetSetOffSpeed(s, shown.Index, Angles.Radians(value))
        );
        if (Reset("reset-set-off", "Reset start turn", move.SetOffSpeed is not null))
            Change(shown, s => ActionEditing.SetSetOffSpeed(s, shown.Index, null));
    }

    private void DrawTurnSpeed(Shown shown)
    {
        var move = shown.Action is MoveAction;
        var speed = Angles.Degrees(shown.Action.TurnSpeed ?? ActorSchedule.TurnSpeed);
        Row(
            FontAwesomeIcon.RedoAlt,
            move ? "End turn" : "Turn speed",
            move ? "How fast they turn on arrival" : "How fast they turn before the emote"
        );
        Field(
            shown,
            "turn",
            speed,
            Units.TurnSpeedField,
            TurnSpeedRange,
            (s, value) => ActionEditing.SetTurnSpeed(s, shown.Index, Angles.Radians(value))
        );
        if (Reset("reset-turn", move ? "Reset end turn" : "Reset turn speed", shown.Action.TurnSpeed is not null))
            Change(shown, s => ActionEditing.SetTurnSpeed(s, shown.Index, null));
    }

    /// <summary>The action's rotation, or dimmed, the way the actor faces without one; greyed while an emote turns to face its target instead.</summary>
    private void DrawRotation(Shown shown)
    {
        Row(
            FontAwesomeIcon.Compass,
            shown.Action is MoveAction ? "End rotation" : "Rotation",
            shown.Action is MoveAction ? "Facing on arrival" : "Facing before the emote"
        );
        var aimed = shown.Schedule.AimOf(shown.Index) is not null;
        var rotation = aimed ? null : shown.Action.Rotation;
        var facing = rotation ?? shown.Facing;
        using var disabled = ImRaii.Disabled(aimed);
        using (ImRaii.PushColor(ImGuiCol.Text, UiColours.Dim(), rotation is null))
            Field(
                shown,
                RotationField,
                EditLimits.AngleDegrees(facing),
                Units.DegreesField,
                RotationRange,
                (s, value) => ActionEditing.SetRotation(s, shown.Index, Angles.Radians(value)),
                enabled: !aimed
            );
        if (aimed)
            Tooltip.OnHover(AimedRotation);
        if (Beside(rotation is not null, "clear-rotation", FontAwesomeIcon.Times, "Clear rotation"))
            Change(shown, s => ActionEditing.SetRotation(s, shown.Index, null));
    }

    /// <summary>How far into the emote it begins.</summary>
    private void DrawSkip(Shown shown)
    {
        Row(FontAwesomeIcon.HourglassStart, "Start at", "Seconds into the emote");
        Field(
            shown,
            "skip",
            (float)shown.Schedule.SkipOf(shown.Index),
            Units.SecondsField,
            SkipRange,
            (s, value) => ActionEditing.SetSkip(s, shown.Index, value)
        );
    }

    /// <summary>An emote's length: which of the three kinds, and on the line under it the number the first two have.</summary>
    private void DrawLength(Shown shown, EmoteAction emote)
    {
        Row(FontAwesomeIcon.RulerHorizontal, "Length");
        var kind = (int)LengthChoice.KindOf(emote.Length);
        if (Segments.Draw("length", kind, LengthKinds, FieldWidth) is { } chosen && chosen != kind)
            Change(
                shown,
                s => ActionEditing.SetLength(s, shown.Index, LengthChoice.As(s, shown.Index, (EmoteLengthKind)chosen))
            );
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
    }

    /// <summary>The actor's ring, and what's selected and when it starts, in their colour; the name is cut to fit.</summary>
    private static void Title(int row, string name, double time)
    {
        Ring(row);
        var colour = ActorColours.Of(row);
        var at = $" at {Units.Seconds(time)}";
        ImGui.AlignTextToFramePadding();
        using (ImRaii.PushColor(ImGuiCol.Text, colour))
            ImGui.TextUnformatted(RowText.Fit(name, ImGui.GetContentRegionAvail().X - ImGui.CalcTextSize(at).X) + at);
    }

    private static void Ring(int row)
    {
        var at = ImGui.GetCursorScreenPos();
        var left = Layout.Scaled(TitleLeft);
        var centre = at + new Vector2(left, ImGui.GetFrameHeight() / 2f);
        var radius = Layout.Scaled(TimelineRows.SwatchRadius);
        ImGui.GetWindowDrawList().AddCircleFilled(centre, radius, ImGui.GetColorU32(ActorColours.Of(row)));
        ImGui.SetCursorScreenPos(at with { X = at.X + (left * 2f) });
    }

    private void LengthField(
        Shown shown,
        string name,
        float current,
        string format,
        PendingField.Range range,
        Func<float, EmoteLength> length
    )
    {
        Row(null, string.Empty);
        Field(
            shown,
            name,
            current,
            format,
            range,
            (s, value) => ActionEditing.SetLength(s, shown.Index, length(value))
        );
    }

    /// <summary>A field of an action, changed by <paramref name="change"/>.</summary>
    private void Field(
        Shown shown,
        string name,
        float current,
        string format,
        PendingField.Range range,
        Func<ActorSchedule, float, Actor> change,
        bool enabled = true
    ) =>
        Field(
            $"{name}-{shown.Row}-{shown.Index}",
            current,
            format,
            range,
            enabled,
            value =>
                Change(shown, s => change(s, value), (row, actor) => choreography.Revise(row, actor, shown.Selection)),
            () =>
                choreography.Rows.Find(shown.Row) is { } row && ReferenceEquals(row.Schedule, shown.Schedule)
                    ? FieldDrag.Of(choreography.Rows, row, current, format, change)
                    : null
        );

    /// <summary>A field filling its cell up to the room kept for its button: a typed value is given to <paramref name="apply"/> once it's let go, and what <paramref name="begin"/> gives takes each one it's dragged to.</summary>
    private void Field(
        string id,
        float current,
        string format,
        PendingField.Range range,
        bool enabled,
        Action<float> apply,
        Func<FieldDrag?> begin
    )
    {
        pending.Draw(
            id,
            current,
            format,
            FieldWidth,
            range,
            apply,
            dragged: value =>
            {
                if (enabled)
                    drag.To(id, value, begin);
            }
        );
        drag.Settle(id, ImGui.IsItemActive(), enabled);
    }

    /// <summary>Changes an action as it's drawn now, leaving only the selected one picked.</summary>
    private void Change(Shown shown, Func<ActorSchedule, Actor> change) =>
        Change(shown, change, (row, actor) => choreography.Edit(row, actor));

    /// <summary>Gives <paramref name="give"/> the row and its actor with an action changed as it's drawn now, unless it's become another since it was shown.</summary>
    private void Change(Shown shown, Func<ActorSchedule, Actor> change, Action<int, Actor> give)
    {
        if (choreography.Rows.Find(shown.Row) is not { } row || shown.Index >= row.Schedule.Blocks.Count)
            return;
        var now = row.Schedule.Actor.Actions[shown.Index];
        if (now with { Start = null } == shown.Action with { Start = null })
            give(shown.Row, change(row.Schedule));
    }

    /// <summary>A button back to a default, beside the last item only while it's not what's used; true when pressed.</summary>
    private static bool Reset(string id, string tooltip, bool changed) =>
        Beside(changed, id, FontAwesomeIcon.History, tooltip);

    /// <summary>An icon button beside the last item when <paramref name="shown"/>, taking no room otherwise; true when pressed.</summary>
    private static bool Beside(bool shown, string id, FontAwesomeIcon icon, string tooltip)
    {
        if (!shown)
            return false;
        ImGui.SameLine();
        return IconButton.Draw(id, icon, tooltip);
    }

    /// <summary>An action as it's shown, the row it was found in, and what was selected then.</summary>
    private readonly record struct Shown(int Row, int Index, ActorSchedule Schedule, RowsSelection Selection)
    {
        public ActorAction Action => Schedule.Actor.Actions[Index];

        /// <summary>The way the actor faces once the action has turned them.</summary>
        public float Facing => Schedule.Turned(Index).Rotation;
    }
}
