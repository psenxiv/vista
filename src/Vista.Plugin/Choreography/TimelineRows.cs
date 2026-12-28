using System.Globalization;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility.Raii;
using Vista.Core.Choreography;
using Vista.Core.Display;
using Vista.Core.Editing;
using Vista.Core.Scenes;
using Vista.Plugin.Editor;
using Vista.Plugin.Session;
using Vista.Plugin.Ui.Widgets;

namespace Vista.Plugin.Choreography;

/// <summary>The ruler, the playlist's row and the actors' rows, with the playhead over them.</summary>
internal sealed class TimelineRows(GameSession game, ChoreographySession choreography)
{
    private const float NameWidth = 150f;
    private const float RowHeight = 28f;
    private const float FlagHeight = 18f;
    private const float RulerHeight = 38f;
    private const float ShotsHeight = 32f;
    private const float TickReach = 4f;

    /// <summary>The shots' own height within their row.</summary>
    private const float ShotHeight = 22f;

    /// <summary>The fewest actors' rows there's room for.</summary>
    private const int LeastRows = 2;

    /// <summary>The closest, in pixels, two of the ruler's labels are.</summary>
    private const float LabelGap = 60f;

    /// <summary>How far above the ruler's foot its ticks and the playhead's handle end, clear of the shots.</summary>
    private const float RulerFoot = 6f;
    private const float TickLength = 7f;
    private const float MinorTickLength = 3f;
    private const int MinorTicks = 5;
    private const float MinorGap = 5f;
    internal const float SwatchRadius = 5.5f;
    private const float SwatchLeft = 14f;
    private const float NameLeft = 28f;
    private const float SelectedBar = 3f;
    private const float LaneIndent = 12f;
    private const float LaneIconSize = 11f;
    private const float LaneIconSlot = 18f;
    private const float HeadWidth = 6f;
    private const float HeadHeight = 13f;
    private const float PlayheadThickness = 1.5f;

    // The chevron beside an actor's name that folds the rows under their action row, and how far up from that row's foot its ticks name a flag's value.
    private const float FoldWidth = 22f;
    private const float FoldIconSize = 11f;
    private const float BandReach = 6f;

    // The warning at the end of the name of an actor with a problem.
    private const float WarningIconSize = 12f;

    // The grip an actor's row is dragged by, and the outline round the row it would be dropped on.
    private const float GripWidth = 19f;
    private const float GripIconSize = 11f;
    private const float DropOutline = 2f;

    private const string ReorderHint = "Alt + drag to reorder";

    // The playlist row while the scene uses its switchboard, which Live plays in its place.
    private const string BoardRowName = "Switchboard";
    private const string BoardNote = "In use: Live doesn't follow a playlist";
    private const float BoardNoteInset = 8f;

    // How much the rows are veiled while they can't be changed, a little less where the Timeline still plays.
    private const float LockedVeil = 0.88f;
    private const float PlayingVeil = 0.75f;

    // What to do first, and then once a character is selected.
    private const string SelectSomeone = "Select a character to start";
    private const string AddSomething = "Double-click the ground or add an emote";

    private readonly ViewZoom<int> zoom = new();
    private readonly PlayheadFollow follow = new();
    private readonly ActionDrag drag = new(choreography);
    private readonly ChangeRow targetRow = FlagRow(choreography, FlagLane.Target);
    private readonly ChangeRow expressionRow = FlagRow(choreography, FlagLane.Expression);
    private readonly ChangeRow sittingRow = FlagRow(choreography, FlagLane.Sitting);
    private readonly ClickSelection space = new();
    private readonly HashSet<int> folded = [];
    private readonly NamePrompt labelPrompt = new("actor");

    /// <summary>The label a target's flag shows.</summary>
    private readonly Func<ActorTarget, string> targetName = choreography.TargetName;

    /// <summary>The label an expression's flag shows.</summary>
    private readonly Func<ActorExpression, string> expressionName = choreography.ExpressionName;

    /// <summary>The label a sitting's flag shows.</summary>
    private readonly Func<ActorSitting, string> sittingName = ChoreographySession.SittingName;

    private readonly List<DrawnBlock> extents = [];
    private readonly List<double> cuts = [];
    private readonly List<(float From, float To)> tickExtents = [];
    private readonly List<int> tickPoints = [];
    private bool scrubbing;

    // Where the rows were laid out at the last draw.
    private TimelineRow? lastLaid;

    // An actor row dropped on another this frame, moved once the rows are drawn.
    private (int Row, int Onto)? moving;

    // The row whose block is held: where it was last drawn, and its colour.
    private (float Top, float Bottom, uint Colour) carried;

    // The listed row selected at the last draw, to scroll to another as it's selected, and its action, to bring that into view.
    private int? revealed;
    private (int? Row, int? Action) shown;

    /// <summary>The least height it's drawn at.</summary>
    public static float LeastHeight =>
        Layout.Scaled(RulerHeight + ShotsHeight) + (Layout.Scaled(RowHeight + FlagHeight) * LeastRows);

    private float Length => (float)choreography.End.Seconds;

    /// <summary>Where the rows were laid out when a flag on any row was pressed, or null with none held.</summary>
    private TimelineRow? FlagLaid => targetRow.Laid ?? expressionRow.Laid ?? sittingRow.Laid;

    /// <summary>Where the rows were laid out when a block, a flag or a field began to be dragged, kept until it's let go, or null with none held.</summary>
    private TimelineRow? HeldLaid => drag.Laid ?? FlagLaid ?? (choreography.DraggingField ? lastLaid : null);

    /// <summary>Ends what the mouse holds, since a closed window never reports it let go.</summary>
    public void Close()
    {
        drag.End();
        EndFlags();
        space.Reset();
        scrubbing = false;
    }

    /// <summary>A row of flags on <paramref name="lane"/>, selecting, showing as selected and moving only that lane's flags.</summary>
    private static ChangeRow FlagRow(ChoreographySession choreography, FlagLane lane) =>
        new(
            choreography,
            (row, flag) =>
            {
                if (flag is { } chosen)
                    choreography.SelectFlag(row, new FlagAt(lane, chosen));
                else
                    choreography.SelectRow(row);
            },
            row =>
                choreography.Rows.Selected?.Id == row
                && choreography.Rows.SelectedFlag is { } selected
                && selected.Lane == lane
                    ? selected.Index
                    : null,
            (row, flag, time) => choreography.MoveFlag(row, new FlagAt(lane, flag), time)
        );

    private void EndFlags()
    {
        targetRow.End();
        expressionRow.End();
        sittingRow.End();
    }

    /// <summary>Folds the rows under an actor's action row away, or back out if they are.</summary>
    public void Fold(int row)
    {
        if (!folded.Remove(row))
            folded.Add(row);
    }

    /// <summary>Draws the timeline <paramref name="area"/> big, and the prompt for an actor's label.</summary>
    public void Draw(Vector2 area)
    {
        DrawTimeline(area);
        labelPrompt.Draw();
    }

    private void DrawTimeline(Vector2 area)
    {
        const ImGuiWindowFlags Flags = ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse;
        using var child = ImRaii.Child("timeline", area, false, Flags);
        if (!child)
            return;
        using var spacing = ImRaii.PushStyle(ImGuiStyleVar.ItemSpacing, Vector2.Zero);
        var corner = ImGui.GetCursorScreenPos();
        var size = ImGui.GetContentRegionAvail();
        var row = HeldLaid ?? Lay(corner, size.X);
        lastLaid = row;

        DrawRuler(row);
        DrawPlaylist(row, corner.X);
        var rowsTop = ImGui.GetCursorScreenPos().Y;
        DrawRows(row);
        // A row that's gone never reports the mouse letting go.
        if (!ImGui.IsMouseDown(ImGuiMouseButton.Left))
        {
            drag.End();
            EndFlags();
        }

        DrawHead(row, corner.Y, rowsTop);
        Zoom(row, corner.Y, corner.Y + size.Y);
    }

    /// <summary>Where every row's time is on screen, right of the names and left of the scroll bar, following the playhead while it plays.</summary>
    private TimelineRow Lay(Vector2 corner, float width)
    {
        ShowSelected();
        var view = zoom.View(0, Length);
        var dt = ImGui.GetIO().DeltaTime;
        view = follow.Next(view, (float)choreography.Playhead, choreography.Playing && !scrubbing, dt, Length);
        zoom.Set(view, Length);

        var names = Layout.Scaled(NameWidth);
        var room = width - names - ImGui.GetStyle().ScrollbarSize - ImGui.GetStyle().WindowPadding.X;
        return new TimelineRow(view, corner.X + names, MathF.Max(room, 1f));
    }

    /// <summary>Brings an action into view as it's selected, unless that was here.</summary>
    private void ShowSelected()
    {
        var now = (choreography.Rows.Selected?.Id, choreography.Rows.SelectedAction);
        if (now == shown)
            return;
        shown = now;
        if (choreography.Rows is { Selected: { } row, SelectedAction: { } action })
            zoom.Show((float)row.Schedule.Blocks[action].Start, Length);
    }

    /// <summary>The ruler, which puts the playhead where it's pressed and dragged.</summary>
    private void DrawRuler(TimelineRow row)
    {
        ImGui.SetCursorScreenPos(ImGui.GetCursorScreenPos() with { X = row.Left });
        using (ImRaii.Disabled(!choreography.CanPlay))
            ImGui.InvisibleButton("ruler", new Vector2(row.Width, Layout.Scaled(RulerHeight)));
        scrubbing = ImGui.IsItemActive() && ImGui.IsMouseDown(ImGuiMouseButton.Left);
        if (scrubbing)
            choreography.Drag(row.HeadAt(ImGui.GetMousePos().X, choreography.End.Seconds));

        DrawSeconds(row, ImGui.GetItemRectMin(), ImGui.GetItemRectMax());
    }

    /// <summary>The ruler's ticks, each with its seconds.</summary>
    private static void DrawSeconds(TimelineRow row, Vector2 min, Vector2 max)
    {
        var list = ImGui.GetWindowDrawList();
        max.Y -= Layout.Scaled(RulerFoot);
        var step = Ticks.Step(row.View.Span, Math.Max((int)(row.Width / Layout.Scaled(LabelGap)), 1));
        var format = Ticks.Format(step);
        var minor = step / MinorTicks;
        if (minor / row.View.Span * row.Width >= MinorGap)
            foreach (var time in row.View.TickTimes(minor))
                list.AddLine(
                    new Vector2(row.X(time), max.Y - MinorTickLength),
                    new Vector2(row.X(time), max.Y),
                    ImGui.GetColorU32(UiColours.Faint())
                );
        foreach (var time in row.View.TickTimes(step))
        {
            var x = row.X(time);
            list.AddLine(
                new Vector2(x, max.Y - TickLength),
                new Vector2(x, max.Y),
                ImGui.GetColorU32(UiColours.Muted())
            );
            var label = time.ToString(format, CultureInfo.InvariantCulture);
            var width = ImGui.CalcTextSize(label).X;
            var left = Math.Clamp(x - (width / 2f), min.X, MathF.Max(max.X - width, min.X));
            list.AddText(new Vector2(left, min.Y), ImGui.GetColorU32(UiColours.Muted()), label);
        }
    }

    /// <summary>The selected playlist's row: a shot for each entry that plays, named by its track, whose cuts run down to the bottom; while the scene uses its switchboard, a note that Live doesn't follow a playlist.</summary>
    private void DrawPlaylist(TimelineRow row, float left)
    {
        cuts.Clear();
        var scene = game.State.Scene;
        var playlist = PlaylistEditing.Selected(scene);
        var board = game.State.UsesBoard;
        using var id = ImRaii.PushId("playlist");
        ImGui.SetCursorScreenPos(ImGui.GetCursorScreenPos() with { X = left });
        ImGui.InvisibleButton("name", new Vector2(row.Left - left, Layout.Scaled(ShotsHeight)));
        var (min, max) = (ImGui.GetItemRectMin(), ImGui.GetItemRectMax());
        max.Y = min.Y + Layout.Scaled(ShotHeight);
        using (ImRaii.PushColor(ImGuiCol.Text, UiColours.Muted()))
            RowText.Draw(
                board ? BoardRowName : playlist.Id,
                board ? BoardRowName : playlist.Name,
                min,
                max,
                row.Left - left
            );
        ImGui.SameLine(0f, 0f);
        ImGui.InvisibleButton("shots", new Vector2(row.Width, Layout.Scaled(ShotsHeight)));

        if (board)
        {
            var note = ImGui.GetItemRectMin();
            var top = note.Y + ((Layout.Scaled(ShotHeight) - ImGui.GetTextLineHeight()) / 2f);
            ImGui
                .GetWindowDrawList()
                .AddText(
                    new Vector2(row.Left + Layout.Scaled(BoardNoteInset), top),
                    ImGui.GetColorU32(UiColours.Dim()),
                    BoardNote
                );
            return;
        }

        if (game.State.SelectedPlaylistRow is not var (timeline, loops))
            return;
        var strip = new ShotStrip(row, min.Y, min.Y + Layout.Scaled(ShotHeight));
        var now = choreography.Playhead;
        tickExtents.Clear();
        tickPoints.Clear();
        var reach = Layout.Scaled(TickReach);
        var shownTo = Math.Min(row.Time(row.Left + row.Width), choreography.End.Seconds);
        foreach (var segment in timeline.Segments)
        {
            var end = segment.LoopsForever ? choreography.End.Seconds : segment.End;
            var isNow = timeline.IsOn(segment, now);
            var name = PlaylistEditing.TrackOf(scene, playlist, segment.EntryId)?.Track.Name ?? string.Empty;
            strip.Fill(segment.Start, end, isNow);
            cuts.Add(segment.Start);
            foreach (var tick in timeline.TicksOf(segment, shownTo))
                if (strip.Tick(tick.Time) is { } x)
                {
                    tickExtents.Add((x - reach, x + reach));
                    tickPoints.Add(tick.Point);
                }
            strip.Name(segment.Start, end, name, isNow, segment.LoopsForever);
        }

        var mouse = ImGui.GetMousePos();
        if (ImGui.IsItemHovered() && strip.Holds(mouse.Y) && TimelineRow.FlagAt(tickExtents, mouse.X) is { } hit)
            ImGui.SetTooltip($"Point {tickPoints[hit] + 1}");

        if (loops && !timeline.Segments[^1].LoopsForever)
            strip.Endless(choreography.End.Seconds);
    }

    /// <summary>The actors' rows, scrolled with the wheel over their names.</summary>
    private void DrawRows(TimelineRow row)
    {
        var overTime = ImGui.GetMousePos().X >= row.Left;
        var flags = overTime ? ImGuiWindowFlags.NoScrollWithMouse : ImGuiWindowFlags.None;
        using var bare = ImRaii.PushColor(ImGuiCol.ScrollbarBg, 0u);
        using var child = ImRaii.Child("rows", Vector2.Zero, false, flags);
        if (!child)
            return;
        DragRows.ScrollNearEdges(DragRows.Actor);
        var selected = choreography.Rows.Selected is { Listed: true } chosen ? chosen.Id : (int?)null;
        var reveals = selected != revealed;
        revealed = selected;
        var (top, height) = (ImGui.GetWindowPos().Y, ImGui.GetWindowSize().Y);
        var empty = choreography.Rows.Rows.All(r => !r.Listed);
        foreach (var cut in empty ? [] : cuts)
            ShotStrip.Cut(row, cut, top, top + height);
        // Selecting and editing change the rows.
        foreach (var actor in choreography.Rows.Rows.ToArray())
        {
            if (!actor.Listed)
                continue;
            DrawRow(row, actor, actor.Id == selected);
            if (reveals && actor.Id == selected)
                ImGuiP.ScrollToItem(ImGuiScrollFlags.KeepVisibleEdgeY);
        }

        // Moving changes the rows.
        if (moving is var (moved, onto))
        {
            moving = null;
            choreography.MoveRow(moved, onto);
        }

        DrawUnlisted(row);
        ReadSpace();
        DrawCarried(row);
        if (drag.Stuck)
            ImGui.SetTooltip(ReorderHint);
        else if (drag.Skip is { } skip)
            ImGui.SetTooltip(FormattableString.Invariant($"Starts {skip:0.00} s in"));
        else if ((drag.Start ?? targetRow.Moved ?? expressionRow.Moved ?? sittingRow.Moved) is { } time)
            ImGui.SetTooltip(Units.Seconds(time));
        if (TimelineLock.Of(game.State.Mode, Plugin.ClientState.IsGPosing) is { } locked)
            DrawLock(row, top, height, locked);
        else if (empty)
            DrawInvitation(row, ImGui.GetCursorScreenPos().Y, top + height);
        DrawPlayhead(row, top, top + height);
    }

    /// <summary>Selects nobody on a plain click in the empty space under the rows; a drag from there moves the window instead.</summary>
    private void ReadSpace()
    {
        var mouse = ImGui.GetMousePos();
        var over = ImGui.IsWindowHovered() && mouse.Y >= ImGui.GetCursorScreenPos().Y;
        var takes = over && choreography.CanEdit && DragRows.Click() == RowClick.Plain;
        var click = space.Update(ImGui.IsMouseDown(ImGuiMouseButton.Left), mouse, default, !takes, false, null);
        if (click.Kind == ClickKind.Deselect)
            choreography.SelectActor(null);
    }

    /// <summary>A dim row for each character in GPose with nothing yet, selecting them when pressed.</summary>
    private void DrawUnlisted(TimelineRow row)
    {
        GposeCharacter? picked = null;
        foreach (var actor in choreography.Unlisted.ToArray())
        {
            var key = $"unlisted{actor.Index}{actor.Name}";
            using var id = ImRaii.PushId(key);
            var (left, height) = (ImGui.GetCursorScreenPos().X, Layout.Scaled(RowHeight));
            ImGui.InvisibleButton("row", new Vector2(row.Left + row.Width - left, height));
            var (min, max) = (ImGui.GetItemRectMin(), ImGui.GetItemRectMax());
            if (ImGui.IsItemClicked() && choreography.CanEdit)
                picked = actor;
            if (!ImGui.IsItemVisible())
                continue;
            var own = choreography.RowOf(actor);
            var list = ImGui.GetWindowDrawList();
            if (own is { } known && choreography.Rows.Selected?.Id == known)
                list.AddRectFilled(min, max, ImGui.GetColorU32(ActionColours.SelectedRow(ActorColours.Of(known))));
            else if (ImGui.IsItemHovered() && choreography.CanEdit)
                list.AddRectFilled(min, max, ImGui.GetColorU32(ActionColours.HoveredRow));
            using (ImRaii.PushColor(ImGuiCol.Text, UiColours.Dim()))
                DrawNameText(
                    key,
                    actor.Name.ToString(),
                    min with
                    {
                        X = min.X + Layout.Scaled(GripWidth),
                    },
                    max with
                    {
                        X = row.Left,
                    }
                );
            list.AddLine(
                new Vector2(left, max.Y),
                new Vector2(row.Left + row.Width, max.Y),
                ImGui.GetColorU32(ActionColours.ActorLine)
            );
        }

        // Selecting gives them a row, which changes what's listed.
        if (picked is { } chosen)
            choreography.SelectActor(chosen);
    }

    /// <summary>An actor's row, its presses and the drag on it, the rows under it unless they're folded, and the line under them all.</summary>
    private void DrawRow(TimelineRow row, ActorRow actor, bool selected)
    {
        using var id = ImRaii.PushId(actor.Id);
        var problem = choreography.ProblemOf(actor.Id);
        var colour = ActorColours.Of(actor.Id);
        var height = Layout.Scaled(RowHeight);
        var (left, top) = (ImGui.GetCursorScreenPos().X, ImGui.GetCursorScreenPos().Y);
        var (targets, expressions, sittings) = (
            actor.Schedule.Actor.Targets,
            actor.Schedule.Actor.Expressions,
            actor.Schedule.Actor.Sitting
        );
        var under = targets.Count > 0 || expressions.Count > 0 || sittings.Count > 0;
        var shut = under && folded.Contains(actor.Id);
        // Read before the row's buttons, since the one pressed takes the mouse from the rest of the row.
        var lit = IsUnderMouse(new Vector2(left, top), new Vector2(row.Left + row.Width, top + height));
        var grip = DrawGrip(actor, height);
        ImGui.SameLine(0f, 0f);
        DrawName(row, actor, selected, lit, problem, colour, height, under ? Layout.Scaled(FoldWidth) : 0f, left);
        if (under)
        {
            ImGui.SameLine(0f, 0f);
            DrawFold(actor.Id, shut, height, actor.Schedule.Actor);
        }

        ImGui.SameLine(0f, 0f);
        ImGui.InvisibleButton("blocks", new Vector2(row.Width, height));
        var (min, max) = (ImGui.GetItemRectMin(), ImGui.GetItemRectMax());
        if (drag.IsOn(actor.Id))
            carried = (min.Y, max.Y, colour);
        if (ImGui.IsItemVisible())
            using (WindowStyle.Dimmed(problem is not null))
            {
                var strip = new ActionStrip(row, min.Y, max.Y, colour, selected);
                DrawActions(strip, row, actor);
                if (shut)
                {
                    ChangeRow.Ticks(strip, targets);
                    ChangeRow.Ticks(strip, expressions);
                    ChangeRow.Ticks(strip, sittings);
                }
            }

        var mouse = ImGui.GetMousePos();
        var hit = ImGui.IsItemHovered() ? row.Hit(Extents(actor.Schedule), mouse.X) : null;
        if (shut && drag.Laid is null && ImGui.IsItemHovered() && mouse.Y >= max.Y - Layout.Scaled(BandReach))
            if (FoldedLabel(row, actor.Schedule.Actor, mouse.X) is { } name)
                ImGui.SetTooltip(name);
        if (ImGui.IsItemClicked())
            Press(row, actor, hit);
        if (drag.IsOn(actor.Id))
            drag.Continue(ImGui.IsItemActive(), EndOf);
        if (drag.Laid is null ? hit is { RightEdge: true } or { LeftEdge: true } && choreography.CanEdit : drag.OnEdge)
            ImGui.SetMouseCursor(ImGuiMouseCursor.ResizeEw);
        if (!shut && targets.Count > 0)
            DrawFlags(row, actor.Id, FlagLane.Target, false, selected, problem, colour, targetRow, targets, targetName);
        if (!shut && expressions.Count > 0)
            DrawFlags(
                row,
                actor.Id,
                FlagLane.Expression,
                targets.Count > 0,
                selected,
                problem,
                colour,
                expressionRow,
                expressions,
                expressionName
            );
        if (!shut && sittings.Count > 0)
            DrawFlags(
                row,
                actor.Id,
                FlagLane.Sitting,
                targets.Count + expressions.Count > 0,
                selected,
                problem,
                colour,
                sittingRow,
                sittings,
                sittingName
            );
        var bottom = ImGui.GetItemRectMax().Y;
        ImGui
            .GetWindowDrawList()
            .AddLine(
                new Vector2(left, bottom),
                new Vector2(row.Left + row.Width, bottom),
                ImGui.GetColorU32(ActionColours.ActorLine)
            );
        var (rowMin, rowMax) = (new Vector2(left, top), new Vector2(row.Left + row.Width, bottom));
        var hovered = IsUnderMouse(rowMin, rowMax);
        DrawGripDots(grip.Min, grip.Max, choreography.CanEdit && (hovered || DragRows.Dragging(DragRows.Actor)));
        if (AcceptRow(actor.Id, rowMin, rowMax))
            DrawDropOutline(rowMin, rowMax);
    }

    /// <summary>The outline round a whole actor row while a dragged row would land beside it, kept inside the row so the list's edge doesn't cut it.</summary>
    private static void DrawDropOutline(Vector2 min, Vector2 max)
    {
        var inset = Layout.Scaled(DropOutline) / 2f;
        ImGui
            .GetWindowDrawList()
            .AddRect(
                min + new Vector2(inset),
                max - new Vector2(inset),
                ImGui.GetColorU32(ImGuiCol.DragDropTarget),
                0f,
                ImDrawFlags.None,
                Layout.Scaled(DropOutline)
            );
    }

    /// <summary>The grip at an actor row's far left that drags the row to another place among the actors, and where it is.</summary>
    private (Vector2 Min, Vector2 Max) DrawGrip(ActorRow actor, float height)
    {
        ImGui.InvisibleButton("grip", new Vector2(Layout.Scaled(GripWidth), height));
        if (choreography.CanEdit && (ImGui.IsItemHovered() || ImGui.IsItemActive()))
            ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
        if (choreography.CanEdit)
            DragRows.Source(DragRows.Actor, actor.Id, false, 1, "actors", choreography.NameOf(actor.Id));
        return (ImGui.GetItemRectMin(), ImGui.GetItemRectMax());
    }

    /// <summary>The grip's dots, centred clear of the selected row's bar, brighter while <paramref name="lit"/>.</summary>
    private static void DrawGripDots(Vector2 min, Vector2 max, bool lit)
    {
        var centre = new Vector2((min.X + Layout.Scaled(SelectedBar) + max.X) / 2f, (min.Y + max.Y) / 2f);
        var colour = ImGui.GetColorU32(lit ? UiColours.Muted() : UiColours.Dim());
        DrawIcon(FontAwesomeIcon.GripVertical, Layout.Scaled(GripIconSize), centre, colour);
    }

    /// <summary>An icon <paramref name="size"/> pixels high, centred on a point.</summary>
    private static void DrawIcon(FontAwesomeIcon icon, float size, Vector2 centre, uint colour)
    {
        var text = icon.ToIconString();
        var drawn = RowText.SizeAt(UiBuilder.IconFont, size, text);
        ImGui.GetWindowDrawList().AddText(UiBuilder.IconFont, size, Vector2.Round(centre - (drawn / 2f)), colour, text);
    }

    /// <summary>Makes a whole actor row, <paramref name="min"/> to <paramref name="max"/>, a place to drop a dragged row, moving it beside <paramref name="onto"/> once the rows are drawn; true while one hovers.</summary>
    private bool AcceptRow(int onto, Vector2 min, Vector2 max)
    {
        if (DragRows.Dragged(DragRows.Actor) is not { } held || held.Grabbed == onto)
            return false;
        if (!choreography.CanEdit || !ImGuiP.BeginDragDropTargetCustom(new ImRect(min, max), ImGui.GetID("drop")))
            return false;
        if (DragRows.AcceptOwnHighlight(DragRows.Actor, out var over) is { } dropped)
            moving = (dropped.Grabbed, onto);
        ImGui.EndDragDropTarget();
        return over;
    }

    /// <summary>The label of a folded flag's tick at <paramref name="x"/>, or null where none is.</summary>
    private string? FoldedLabel(TimelineRow row, Actor actor, float x) =>
        targetRow.LabelAt(row, actor.Targets, targetName, x)
        ?? expressionRow.LabelAt(row, actor.Expressions, expressionName, x)
        ?? sittingRow.LabelAt(row, actor.Sitting, sittingName, x);

    /// <summary>What the fold's tooltip calls the rows of flags <paramref name="actor"/> has.</summary>
    private static string FoldName(Actor actor)
    {
        var names = Enum.GetValues<FlagLane>()
            .Where(lane => FlagEditing.Count(actor, lane) > 0)
            .Select(FlagLaneNames.Together)
            .ToList();
        return names.Count > 1 ? $"{string.Join(", ", names[..^1])} and {names[^1]}" : string.Concat(names);
    }

    /// <summary>The chevron beside an actor's name that folds the rows of flags <paramref name="flags"/> has under their action row away and back.</summary>
    private void DrawFold(int actor, bool shut, float height, Actor flags)
    {
        ImGui.InvisibleButton("fold", new Vector2(Layout.Scaled(FoldWidth), height));
        if (ImGui.IsItemClicked())
            Fold(actor);
        if (Tooltip.Hovered())
            ImGui.SetTooltip($"{(shut ? "Show" : "Hide")} {FoldName(flags)}");
        if (!ImGui.IsItemVisible())
            return;
        var icon = shut ? FontAwesomeIcon.ChevronRight : FontAwesomeIcon.ChevronDown;
        var centre = (ImGui.GetItemRectMin() + ImGui.GetItemRectMax()) / 2f;
        var colour = ImGui.IsItemHovered() ? ImGui.GetColorU32(ImGuiCol.Text) : ImGui.GetColorU32(UiColours.Muted());
        DrawIcon(icon, Layout.Scaled(FoldIconSize), centre, colour);
    }

    /// <summary>One of an actor's rows of flags under their actions, on <paramref name="lane"/>.</summary>
    private void DrawFlags<T>(
        TimelineRow row,
        int actor,
        FlagLane lane,
        bool divided,
        bool selected,
        string? problem,
        uint colour,
        ChangeRow flags,
        ChangePoints<T> points,
        Func<T, string> label
    )
        where T : notnull
    {
        var name = FlagLaneNames.Of(lane);
        using var id = ImRaii.PushId(name);
        var height = Layout.Scaled(FlagHeight);
        if (divided)
            ImGui
                .GetWindowDrawList()
                .AddLine(
                    ImGui.GetCursorScreenPos(),
                    new Vector2(row.Left + row.Width, ImGui.GetCursorScreenPos().Y),
                    ImGui.GetColorU32(ActionColours.RowLine)
                );
        var corner = ImGui.GetCursorScreenPos();
        var hovered = IsUnderMouse(corner, new Vector2(row.Left + row.Width, corner.Y + height));
        ImGui.InvisibleButton("name", new Vector2(row.Left - corner.X, height));
        if (ImGui.IsItemClicked())
            Select(actor, null);
        var (min, max) = (ImGui.GetItemRectMin(), ImGui.GetItemRectMax());
        if (ImGui.IsItemVisible())
            DrawFlagsName(min, max with { X = row.Left + row.Width }, lane, selected, hovered, colour);
        ImGui.SameLine(0f, 0f);
        using (WindowStyle.Dimmed(problem is not null))
            flags.Draw(row, actor, points, label, colour, selected, height);
        // Selected here, so the list stays where it's scrolled to.
        if (ImGui.IsItemClicked())
            (revealed, shown) = (actor, (actor, null));
    }

    /// <summary>A row's fill over its whole width: its actor's colour, with a bar at the left, when <paramref name="selected"/>, or a faint one while <paramref name="hovered"/>.</summary>
    private static void DrawState(Vector2 min, Vector2 max, bool selected, bool hovered, uint colour)
    {
        var list = ImGui.GetWindowDrawList();
        if (selected)
        {
            list.AddRectFilled(min, max, ImGui.GetColorU32(ActionColours.SelectedRow(colour)));
            list.AddRectFilled(min, max with { X = min.X + Layout.Scaled(SelectedBar) }, ImGui.GetColorU32(colour));
        }
        else if (hovered)
        {
            list.AddRectFilled(min, max, ImGui.GetColorU32(ActionColours.HoveredRow));
        }
    }

    /// <summary>True while the mouse is anywhere on a row, with nothing held.</summary>
    private static bool IsUnderMouse(Vector2 min, Vector2 max) =>
        ImGui.IsWindowHovered() && ImGui.IsMouseHoveringRect(min, max);

    /// <summary>A flag row's fill, as its actor's row has, and <paramref name="lane"/>'s icon and name.</summary>
    private static void DrawFlagsName(Vector2 min, Vector2 max, FlagLane lane, bool selected, bool hovered, uint colour)
    {
        DrawState(min, max, selected, hovered, colour);
        var left = min.X + Layout.Scaled(GripWidth + NameLeft + LaneIndent);
        DrawIcon(
            FlagLaneNames.IconOf(lane),
            Layout.Scaled(LaneIconSize),
            new Vector2(left + (Layout.Scaled(LaneIconSlot) / 2f), (min.Y + max.Y) / 2f),
            ImGui.GetColorU32(UiColours.Dim())
        );
        ImGui
            .GetWindowDrawList()
            .AddText(
                new Vector2(
                    left + Layout.Scaled(LaneIconSlot),
                    MathF.Round((min.Y + max.Y - ImGui.GetTextLineHeight()) / 2f)
                ),
                ImGui.GetColorU32(UiColours.Muted()),
                FlagLaneNames.Of(lane)
            );
    }

    /// <summary>An actor's colour and name, which select them, and a warning when there's a <paramref name="problem"/>, short of the <paramref name="fold"/> pixels their chevron takes; the row's fill starts at <paramref name="left"/>, under the grip.</summary>
    private void DrawName(
        TimelineRow row,
        ActorRow actor,
        bool selected,
        bool hovered,
        string? problem,
        uint colour,
        float height,
        float fold,
        float left
    )
    {
        var width = row.Left - ImGui.GetCursorScreenPos().X - fold;
        ImGui.InvisibleButton("name", new Vector2(width, height));
        if (ImGui.IsItemClicked())
            Select(actor.Id, null);
        if (!ImGui.IsItemVisible())
            return;
        var (min, max) = (ImGui.GetItemRectMin(), ImGui.GetItemRectMax());
        DrawState(min with { X = left }, max with { X = row.Left + row.Width }, selected, hovered, colour);

        var acts = actor.Schedule.At(choreography.Playhead).Activity != Activity.Standing;
        DrawSwatch(new Vector2(min.X + Layout.Scaled(SwatchLeft), (min.Y + max.Y) / 2f), colour, acts);
        var nameEnd = problem is null ? max.X : DrawWarning(min, max);
        DrawNameText(actor.Id, choreography.NameOf(actor.Id), min, max with { X = nameEnd });
        if (problem is not null)
            Tooltip.OnHover(problem);
        DrawNameMenu(actor);
    }

    /// <summary>The menu on the name just drawn, which renames the actor.</summary>
    private void DrawNameMenu(ActorRow actor)
    {
        if (!choreography.CanEdit)
            return;
        // The rows have no spacing, which the menu would take on.
        using var spacing = ImRaii.PushStyle(ImGuiStyleVar.ItemSpacing, Layout.Spacing);
        if (!ImGui.BeginPopupContextItem("actor-menu"))
            return;
        if (Menu.Item(Menu.Rename))
            labelPrompt.Ask(
                Menu.Rename,
                actor.Schedule.Actor.Label ?? string.Empty,
                text => (choreography.Rows.LabelRefusal(actor.Id, text), null),
                label => Refusal.Report(choreography.Label(actor.Id, label))
            );
        ImGui.EndPopup();
    }

    /// <summary>The warning at the right end of a name's cell; where the room left for the name ends.</summary>
    private static float DrawWarning(Vector2 min, Vector2 max)
    {
        var size = Layout.Scaled(WarningIconSize);
        var half = RowText.SizeAt(UiBuilder.IconFont, size, IconButton.WarningIcon.ToIconString()).X / 2f;
        var padding = ImGui.GetStyle().FramePadding.X;
        var centre = new Vector2(max.X - padding - half, (min.Y + max.Y) / 2f);
        DrawIcon(IconButton.WarningIcon, size, centre, ImGui.GetColorU32(UiColours.Amber));
        // A name is cut twice the padding short of its room.
        return centre.X - half + padding;
    }

    /// <summary>The actor's ring as it is in the world, filled while they're doing something.</summary>
    private static void DrawSwatch(Vector2 centre, uint colour, bool filled)
    {
        var list = ImGui.GetWindowDrawList();
        if (filled)
            list.AddCircleFilled(centre, Layout.Scaled(SwatchRadius), ImGui.GetColorU32(colour));
        list.AddCircle(centre, Layout.Scaled(SwatchRadius), ImGui.GetColorU32(colour), 0, 1.75f);
    }

    private static void DrawNameText(object id, string name, Vector2 min, Vector2 max)
    {
        var padding = ImGui.GetStyle().FramePadding.X * 2f;
        var left = min.X + Layout.Scaled(NameLeft) - padding;
        RowText.Draw(id, name, min with { X = left }, max, max.X - left);
    }

    /// <summary>An actor's actions, the marks over the emotes since they can be narrow, and the selected ones' outlines.</summary>
    private void DrawActions(ActionStrip strip, TimelineRow row, ActorRow actor)
    {
        strip.Standing();
        foreach (var moves in (ReadOnlySpan<bool>)[false, true])
        {
            var mark = 0;
            foreach (var block in actor.Schedule.Blocks)
            {
                var isMove = actor.Schedule.Actor.Actions[block.ActionIndex] is MoveAction;
                mark += isMove ? 1 : 0;
                if (isMove != moves)
                    continue;
                using (WindowStyle.Dimmed(IsCarried(actor, block.ActionIndex)))
                    DrawAction(strip, row, actor.Schedule, block, mark);
            }
        }

        foreach (var (picked, action) in choreography.Rows.Picked)
        {
            if (picked == actor.Id && action < actor.Schedule.Blocks.Count && !IsCarried(actor, action))
                strip.Outline(actor.Schedule.Blocks[action].Start, EndOf(actor.Schedule.Blocks[action]));
        }
    }

    private void DrawAction(ActionStrip strip, TimelineRow row, ActorSchedule schedule, ActionSpan block, int mark)
    {
        var end = EndOf(block);
        if (schedule.Actor.Actions[block.ActionIndex] is MoveAction move)
        {
            strip.Move(block.Start, end, move.Gait, mark);
            return;
        }

        var emote = (EmoteAction)schedule.Actor.Actions[block.ActionIndex];
        var name = choreography.Emotes.Find(emote.Emote)?.Name ?? string.Empty;
        var run = schedule.RunOf(block.ActionIndex);
        var runEnds = row.Ticks(block.Acts + run.Opening, run.Seconds, end);
        var seated = schedule.VersionOf(block.ActionIndex).Seat is not null;
        strip.Emote(block.Start, end, name, double.IsPositiveInfinity(block.End), runEnds, seated);
    }

    private bool IsCarried(ActorRow actor, int action) =>
        drag.IsOn(actor.Id) && drag.Carried is { } carry && carry.ActionIndex == action;

    /// <summary>The block being carried, under the mouse, and a bar where it would go, or at its own place how to shift it instead.</summary>
    private void DrawCarried(TimelineRow row)
    {
        if (drag.Carried is not { } carry)
            return;
        var (top, bottom, colour) = carried;
        var block = carry.Schedule.Blocks[carry.ActionIndex];
        var mark = carry.Schedule.Actor.MarkOf(carry.ActionIndex);
        var under = row with { Left = row.Left + carry.By.X };
        var strip = new ActionStrip(under, top + carry.By.Y, bottom + carry.By.Y, colour, true);
        strip.Lifted(block.Start, EndOf(block));
        DrawAction(strip, under, carry.Schedule, block, mark);
        if (carry.To is { } slot && row.Span(carry.Beside.Start, carry.Beside.End) is var (from, to))
            ActionStrip.Slot(slot.After ? to : from, top, bottom);
    }

    /// <summary>Where a block is drawn to: an endless one to the timeline's end.</summary>
    private double EndOf(ActionSpan block) =>
        double.IsPositiveInfinity(block.End) ? Math.Max(choreography.End.Seconds, block.Start) : block.End;

    /// <summary>A row's blocks as they're clicked.</summary>
    private List<DrawnBlock> Extents(ActorSchedule schedule)
    {
        extents.Clear();
        foreach (var block in schedule.Blocks)
            extents.Add(
                new DrawnBlock(block.Start, EndOf(block), schedule.Actor.Actions[block.ActionIndex] is EmoteAction)
            );
        return extents;
    }

    /// <summary>Selects the block pressed on and takes hold of it, or only its actor for the row's empty part.</summary>
    private void Press(TimelineRow row, ActorRow actor, TimelineHit? hit)
    {
        // With Ctrl, letting go picks the block, and dragging takes what's after it along.
        var picks = hit is not null && ImGui.GetIO().KeyCtrl;
        if (!picks)
            Select(actor.Id, hit?.Block);
        if (hit is { } on && choreography.CanEdit)
            drag.Begin(row, actor, on);
        else if (picks)
            choreography.PickAction(actor.Id, actor.Schedule.Blocks[hit!.Value.Block].ActionIndex);
    }

    /// <summary>Selects a row here, and an action of it, leaving the list where it's scrolled to.</summary>
    private void Select(int row, int? action)
    {
        revealed = row;
        if (action is { } chosen)
            choreography.SelectAction(row, chosen);
        else
            choreography.SelectRow(row);
        shown = (row, action);
    }

    /// <summary>What to do next, in the middle of where the rows will be.</summary>
    private void DrawInvitation(TimelineRow row, float top, float bottom)
    {
        var text = choreography.Rows.Selected is null ? SelectSomeone : AddSomething;
        var size = ImGui.CalcTextSize(text);
        if (bottom - top < size.Y)
            return;
        var at = new Vector2(row.Left + ((row.Width - size.X) / 2f), top + ((bottom - top - size.Y) / 2f));
        ImGui.GetWindowDrawList().AddText(at, ImGui.GetColorU32(UiColours.Muted()), text);
    }

    /// <summary>A veil over the rows, saying why they can't be changed.</summary>
    private static void DrawLock(TimelineRow row, float top, float height, TimelineLock locked)
    {
        var list = ImGui.GetWindowDrawList();
        var left = ImGui.GetWindowPos().X;
        var right = left + ImGui.GetWindowSize().X;
        list.AddRectFilled(
            new Vector2(left, top),
            new Vector2(right, top + height),
            UiColours.Veil(locked.Plays ? PlayingVeil : LockedVeil)
        );
        var size = ImGui.CalcTextSize(locked.Text);
        var at = new Vector2(row.Left + ((row.Width - size.X) / 2f), top + ((height - size.Y) / 2f));
        list.AddText(at, ImGui.GetColorU32(ImGuiCol.Text), locked.Text);
    }

    /// <summary>The playhead's line between two heights, while it's in view.</summary>
    private void DrawPlayhead(TimelineRow row, float top, float bottom)
    {
        var x = MathF.Round(row.X(choreography.Playhead));
        if (x < row.Left - PlayheadThickness || x > row.Left + row.Width + PlayheadThickness)
            return;
        ImGui
            .GetWindowDrawList()
            .AddLine(
                new Vector2(x, top),
                new Vector2(x, bottom),
                ImGui.GetColorU32(EditorColours.Playhead),
                PlayheadThickness
            );
    }

    /// <summary>The playhead's handle in the ruler and its line across the shots, over everything.</summary>
    private void DrawHead(TimelineRow row, float top, float bottom)
    {
        var x = MathF.Round(row.X(choreography.Playhead));
        if (x < row.Left - Layout.Scaled(HeadWidth) || x > row.Left + row.Width + Layout.Scaled(HeadWidth))
            return;
        var list = ImGui.GetWindowDrawList();
        var colour = ImGui.GetColorU32(EditorColours.Playhead);
        var foot = top + Layout.Scaled(RulerHeight - RulerFoot);
        list.AddRectFilled(
            new Vector2(x - Layout.Scaled(HeadWidth), foot - Layout.Scaled(HeadHeight)),
            new Vector2(x + Layout.Scaled(HeadWidth), foot - Layout.Scaled(HeadWidth)),
            colour,
            2f
        );
        list.AddTriangleFilled(
            new Vector2(x - Layout.Scaled(HeadWidth), foot - Layout.Scaled(HeadWidth) - 1f),
            new Vector2(x, foot),
            new Vector2(x + Layout.Scaled(HeadWidth), foot - Layout.Scaled(HeadWidth) - 1f),
            colour
        );
        list.AddLine(
            new Vector2(x, foot - Layout.Scaled(HeadWidth)),
            new Vector2(x, bottom),
            colour,
            PlayheadThickness
        );
    }

    /// <summary>The wheel anywhere but over the names zooms around the mouse, and a drag of the right button slides the view, while nothing is held.</summary>
    private void Zoom(TimelineRow row, float top, float bottom)
    {
        var (min, max) = (new Vector2(row.Left, top), new Vector2(row.Left + row.Width, bottom));
        if (HeldLaid is not null || scrubbing || !IconButton.RowHovered(min, max))
            return;
        zoom.Zoom((float)row.Time(ImGui.GetMousePos().X), ImGui.GetIO().MouseWheel, Length);
        var slid = ImGui.GetIO().MouseDelta.X;
        if (!zoom.Zoomed || slid == 0f || !ImGui.IsMouseDown(ImGuiMouseButton.Right))
            return;
        zoom.Set(zoom.View(0, Length).Drag(-slid, row.Width, Length), Length);
        follow.Hold();
    }
}
