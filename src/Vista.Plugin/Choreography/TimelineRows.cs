#if DEBUG
using System.Globalization;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;
using Vista.Core.Choreography;
using Vista.Core.Display;
using Vista.Core.Editing;
using Vista.Core.Scenes;
using Vista.Core.Tracks.Playback;
using Vista.Plugin.Editor;
using Vista.Plugin.Session;
using Vista.Plugin.Ui.Widgets;

namespace Vista.Plugin.Choreography;

/// <summary>The ruler, the playlist's row and the actors' rows, with the playhead over them.</summary>
internal sealed class TimelineRows(GameSession game, ChoreographySession choreography)
{
    private const float NameWidth = 110f;
    private const float RowHeight = 26f;
    private const float RulerHeight = 22f;

    /// <summary>The fewest actors' rows there's room for.</summary>
    private const int LeastRows = 2;

    /// <summary>The closest, in pixels, two of the ruler's labels are.</summary>
    private const float LabelGap = 60f;
    private const float TickLength = 5f;
    private const float PlayheadThickness = 2f;

    /// <summary>The widest a block that's been widened is, allowing for rounding.</summary>
    private const float WidestNarrow = TimelineRow.MinWidth + 0.01f;

    private readonly ViewZoom<int> zoom = new();
    private readonly ActionDrag drag = new(choreography);
    private readonly List<(double Start, double End, bool Resizable)> extents = [];
    private bool scrubbing;

    // The listed row selected at the last draw, to scroll to another as it's selected.
    private int? revealed;

    /// <summary>The least height it's drawn at.</summary>
    public static float LeastHeight => Scaled(RulerHeight) + (Scaled(RowHeight) * (1 + LeastRows));

    private float Length => (float)choreography.End.Seconds;

    /// <summary>Ends what the mouse holds, since a closed window never reports it let go.</summary>
    public void Close()
    {
        drag.End();
        scrubbing = false;
    }

    /// <summary>Draws the timeline <paramref name="height"/> pixels high, across the window.</summary>
    public void Draw(float height)
    {
        const ImGuiWindowFlags Flags = ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse;
        using var child = ImRaii.Child("timeline", new Vector2(0f, height), false, Flags);
        if (!child)
            return;
        using var spacing = ImRaii.PushStyle(ImGuiStyleVar.ItemSpacing, Vector2.Zero);
        var corner = ImGui.GetCursorScreenPos();
        var size = ImGui.GetContentRegionAvail();
        var row = drag.Laid ?? Lay(corner, size.X);

        DrawRuler(row);
        DrawPlaylist(row, corner.X);
        var rowsTop = ImGui.GetCursorScreenPos().Y;
        DrawPlayhead(row, corner.Y, rowsTop);
        DrawRows(row);
        Zoom(row, corner.Y, corner.Y + size.Y);
    }

    private static float Scaled(float pixels) => pixels * ImGuiHelpers.GlobalScale;

    /// <summary>Where every row's time is on screen: right of the names and left of the scroll bar, following the playhead while it plays.</summary>
    private TimelineRow Lay(Vector2 corner, float width)
    {
        var view = zoom.View(0, Length);
        if (choreography.Playing && !scrubbing)
        {
            zoom.Show((float)choreography.Playhead, Length);
            view = zoom.View(0, Length);
        }

        var names = Scaled(NameWidth);
        var room = width - names - ImGui.GetStyle().ScrollbarSize;
        return new TimelineRow(view, corner.X + names, MathF.Max(room, 1f));
    }

    /// <summary>The ruler, which puts the playhead where it's pressed and dragged.</summary>
    private void DrawRuler(TimelineRow row)
    {
        ImGui.SetCursorScreenPos(ImGui.GetCursorScreenPos() with { X = row.Left });
        using (ImRaii.Disabled(!choreography.CanPlay))
            ImGui.InvisibleButton("ruler", new Vector2(row.Width, Scaled(RulerHeight)));
        scrubbing = ImGui.IsItemActive() && ImGui.IsMouseDown(ImGuiMouseButton.Left);
        if (scrubbing)
            choreography.Drag(row.HeadAt(ImGui.GetMousePos().X, choreography.End.Seconds));

        var (min, max) = (ImGui.GetItemRectMin(), ImGui.GetItemRectMax());
        ImGui.GetWindowDrawList().AddRectFilled(min, max, ImGui.GetColorU32(EditorColours.GraphBackground));
        DrawSeconds(row, min, max);
    }

    /// <summary>The ruler's ticks, each with its seconds.</summary>
    private void DrawSeconds(TimelineRow row, Vector2 min, Vector2 max)
    {
        var list = ImGui.GetWindowDrawList();
        var step = Ticks.Step(row.View.Span, Math.Max((int)(row.Width / Scaled(LabelGap)), 1));
        var format = Ticks.Format(step);
        var graph = new TimingGraph(min, max - min, Length, 0f) { TimeFrom = row.View.From, TimeTo = row.View.To };
        foreach (var time in graph.TickTimes(step))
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

    /// <summary>The playlist's row, when there's a playlist to play: a block for each entry, named by its track.</summary>
    private void DrawPlaylist(TimelineRow row, float left)
    {
        if (game.State.SelectedPlaylistRow is not var (timeline, loops))
            return;
        var scene = game.State.Scene;
        var playlist = PlaylistEditing.Selected(scene);
        using var id = ImRaii.PushId("playlist");
        ImGui.SetCursorScreenPos(ImGui.GetCursorScreenPos() with { X = left });
        ImGui.InvisibleButton("name", new Vector2(row.Left - left, Scaled(RowHeight)));
        RowText.Draw(playlist.Id, playlist.Name, row.Left - left);
        ImGui.SameLine(0f, 0f);
        var (min, max) = DrawTrack(row, selected: false);

        var strip = new ActionStrip(row, min.Y, max.Y, dimmed: false);
        foreach (var segment in timeline.Segments)
        {
            var end = segment.LoopsForever ? choreography.End.Seconds : segment.End;
            var name = TrackName(scene, playlist, segment);
            strip.Block(segment.Start, end, ActionColours.Playlist, name, segment.LoopsForever);
        }

        if (loops && !timeline.Segments[^1].LoopsForever)
            strip.Endless(choreography.End.Seconds, ImGui.GetColorU32(UiColours.Muted()));
    }

    private static string TrackName(Scene scene, Playlist playlist, PlaylistSegment segment)
    {
        var entry = ListEdit.IndexOf(playlist.Entries, e => e.Id == segment.EntryId);
        return entry >= 0 && SceneEditing.TryGet(scene, playlist.Entries[entry].TrackId, out var track)
            ? track.Name
            : string.Empty;
    }

    /// <summary>The actors' rows, scrolled with the wheel over their names.</summary>
    private void DrawRows(TimelineRow row)
    {
        var overTime = ImGui.GetMousePos().X >= row.Left;
        var flags = overTime ? ImGuiWindowFlags.NoScrollWithMouse : ImGuiWindowFlags.None;
        using var child = ImRaii.Child("rows", Vector2.Zero, false, flags);
        if (!child)
            return;
        var selected = choreography.Rows.Selected is { Listed: true } chosen ? chosen.Id : (int?)null;
        var reveals = selected != revealed;
        revealed = selected;
        // Selecting and editing change the rows.
        foreach (var actor in choreography.Rows.Rows.ToArray())
        {
            if (!actor.Listed)
                continue;
            DrawRow(row, actor, actor.Id == selected);
            if (reveals && actor.Id == selected)
                ImGuiP.ScrollToItem(ImGuiScrollFlags.KeepVisibleEdgeY);
        }

        var top = ImGui.GetWindowPos().Y;
        DrawPlayhead(row, top, top + ImGui.GetWindowSize().Y);
    }

    /// <summary>An actor's row, its presses and the drag on it.</summary>
    private void DrawRow(TimelineRow row, ActorRow actor, bool selected)
    {
        using var id = ImRaii.PushId(actor.Id);
        var problem = choreography.ProblemOf(actor.Id);
        DrawName(row, actor, selected, problem);
        ImGui.SameLine(0f, 0f);
        var (min, max) = DrawTrack(row, selected);
        if (ImGui.IsItemVisible())
            DrawBlocks(new ActionStrip(row, min.Y, max.Y, problem is not null), row, actor, selected);

        var hit = ImGui.IsItemHovered() ? row.Hit(Extents(actor.Schedule), ImGui.GetMousePos().X) : null;
        if (ImGui.IsItemClicked())
            Press(row, actor, hit);
        if (drag.IsOn(actor.Id))
            drag.Continue(ImGui.IsItemActive(), EndOf);
        if (drag.Laid is null ? hit is { RightEdge: true } && choreography.CanEdit : drag.OnEdge)
            ImGui.SetMouseCursor(ImGuiMouseCursor.ResizeEw);
    }

    /// <summary>An actor's name, which selects them, with what's wrong with them.</summary>
    private void DrawName(TimelineRow row, ActorRow actor, bool selected, string? problem)
    {
        var width = row.Left - ImGui.GetCursorScreenPos().X;
        ImGui.InvisibleButton("name", new Vector2(width, Scaled(RowHeight)));
        if (ImGui.IsItemClicked())
            Select(actor.Id, null);

        var (min, max) = (ImGui.GetItemRectMin(), ImGui.GetItemRectMax());
        if (selected)
            ImGui.GetWindowDrawList().AddRectFilled(min, max, ImGui.GetColorU32(UiColours.Selected()));
        var warning = problem is null ? 0f : DrawWarning(min, max);
        using (ActionStrip.Dim(problem is not null))
            RowText.Draw(
                actor.Id,
                choreography.NameOf(actor.Id),
                min with
                {
                    X = min.X + warning,
                },
                max,
                width - warning
            );
        if (problem is not null)
            Tooltip.OnHover(problem);
    }

    /// <summary>The warning icon at the left of a name; how wide it is.</summary>
    private static float DrawWarning(Vector2 min, Vector2 max)
    {
        var padding = ImGui.GetStyle().FramePadding.X;
        using var font = ImRaii.PushFont(UiBuilder.IconFont);
        var icon = IconButton.WarningIcon.ToIconString();
        var size = ImGui.CalcTextSize(icon);
        var at = new Vector2(min.X + padding, (min.Y + max.Y - size.Y) / 2f);
        ImGui.GetWindowDrawList().AddText(at, ImGui.GetColorU32(UiColours.Red), icon);
        return size.X + padding;
    }

    /// <summary>The background blocks are drawn on, which takes the mouse; where it is.</summary>
    private static (Vector2 Min, Vector2 Max) DrawTrack(TimelineRow row, bool selected)
    {
        ImGui.InvisibleButton("blocks", new Vector2(row.Width, Scaled(RowHeight)));
        var (min, max) = (ImGui.GetItemRectMin(), ImGui.GetItemRectMax());
        var list = ImGui.GetWindowDrawList();
        list.AddRectFilled(min, max, ImGui.GetColorU32(EditorColours.GraphBackground));
        if (selected)
            list.AddRectFilled(min, max, ImGui.GetColorU32(UiColours.Faint()));
        list.AddLine(min with { Y = max.Y - 1f }, max with { Y = max.Y - 1f }, ImGui.GetColorU32(UiColours.Faint()));
        return (min, max);
    }

    /// <summary>An actor's blocks, those drawn wider than they are over the rest as they take the click, and the selected one's outline.</summary>
    private void DrawBlocks(ActionStrip strip, TimelineRow row, ActorRow actor, bool selected)
    {
        foreach (var narrow in (ReadOnlySpan<bool>)[false, true])
        foreach (var block in actor.Schedule.Blocks)
            if (row.Span(block.Start, EndOf(block)) is var (from, to) && to - from <= WidestNarrow == narrow)
                DrawBlock(strip, row, actor.Schedule, block);

        if (selected && choreography.Rows.SelectedAction is { } action && action < actor.Schedule.Blocks.Count)
            strip.Outline(actor.Schedule.Blocks[action].Start, EndOf(actor.Schedule.Blocks[action]));
    }

    /// <summary>A block, with a tick where each run of an emote ends.</summary>
    private void DrawBlock(ActionStrip strip, TimelineRow row, ActorSchedule schedule, ActionSpan block)
    {
        var end = EndOf(block);
        if (schedule.Actor.Actions[block.ActionIndex] is not EmoteAction emote)
        {
            var gait = ((MoveAction)schedule.Actor.Actions[block.ActionIndex]).Gait.ToString();
            strip.Block(block.Start, end, ActionColours.Move, gait, endless: false);
            return;
        }

        var name = choreography.Emotes.Find(emote.Emote)?.Name ?? string.Empty;
        strip.Block(block.Start, end, ActionColours.Emote, name, double.IsPositiveInfinity(block.End));
        var run = schedule.RunOf(emote);
        strip.Ticks(row.Ticks(block.Acts + run.Opening, run.Seconds, end));
    }

    /// <summary>Where a block is drawn to: an endless one to the timeline's end.</summary>
    private double EndOf(ActionSpan block) =>
        double.IsPositiveInfinity(block.End) ? Math.Max(choreography.End.Seconds, block.Start) : block.End;

    /// <summary>A row's blocks as they're clicked.</summary>
    private List<(double Start, double End, bool Resizable)> Extents(ActorSchedule schedule)
    {
        extents.Clear();
        foreach (var block in schedule.Blocks)
            extents.Add((block.Start, EndOf(block), schedule.Actor.Actions[block.ActionIndex] is EmoteAction));
        return extents;
    }

    /// <summary>Selects the block pressed on and takes hold of it, or only its actor for the row's empty part.</summary>
    private void Press(TimelineRow row, ActorRow actor, TimelineHit? hit)
    {
        Select(actor.Id, hit?.Block);
        if (hit is { } on && choreography.CanEdit)
            drag.Begin(row, actor, on);
    }

    /// <summary>Selects a row here, and an action of it, leaving the list where it's scrolled to.</summary>
    private void Select(int row, int? action)
    {
        revealed = row;
        if (action is { } chosen)
            choreography.SelectAction(row, chosen);
        else
            choreography.SelectRow(row);
    }

    /// <summary>The playhead's line between two heights, while it's in view.</summary>
    private void DrawPlayhead(TimelineRow row, float top, float bottom)
    {
        var x = row.X(choreography.Playhead);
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

    /// <summary>The wheel anywhere but over the names zooms around the mouse, and a drag of the right button slides the view, while nothing is held.</summary>
    private void Zoom(TimelineRow row, float top, float bottom)
    {
        var (min, max) = (new Vector2(row.Left, top), new Vector2(row.Left + row.Width, bottom));
        if (drag.Laid is not null || scrubbing || !IconButton.RowHovered(min, max))
            return;
        zoom.Zoom((float)row.Time(ImGui.GetMousePos().X), ImGui.GetIO().MouseWheel, Length);
        if (zoom.Zoomed && ImGui.IsMouseDown(ImGuiMouseButton.Right))
            zoom.Set(zoom.View(0, Length).Drag(-ImGui.GetIO().MouseDelta.X, row.Width, Length), Length);
    }
}
#endif
