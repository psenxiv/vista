#if DEBUG
using System.Globalization;
using System.Numerics;
using Dalamud.Bindings.ImGui;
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
    private const float NameWidth = 150f;
    private const float RowHeight = 38f;

    /// <summary>A row's height once there are more than <see cref="MostTall"/>, when what each actor is doing isn't written out.</summary>
    private const float CompactHeight = 28f;
    private const int MostTall = 8;
    private const float RulerHeight = 38f;
    private const float ShotsHeight = 32f;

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
    private const float SwatchRadius = 5.5f;
    private const float SwatchLeft = 14f;
    private const float NameLeft = 28f;
    private const float SelectedBar = 3f;
    private const float HeadWidth = 6f;
    private const float HeadHeight = 13f;
    private const float PlayheadThickness = 1.5f;

    /// <summary>How much of a row's height above or below it the mouse is once it has left it.</summary>
    private const float ClearOfRow = 0.25f;

    private const float InvitationGap = 4f;

    private static readonly string[] Invitation =
    [
        "Nobody has anything to do yet.",
        "Select a character, then double-click the ground to have them walk there, or choose an emote.",
    ];

    private readonly ViewZoom<int> zoom = new();
    private readonly ActionDrag drag = new(choreography);
    private readonly List<(double Start, double End, bool Resizable)> extents = [];
    private readonly List<double> cuts = [];
    private bool scrubbing;

    // Where the row a block of is held was last drawn, and its colour.
    private (float Top, float Bottom, uint Colour) carried;

    // The listed row selected at the last draw, to scroll to another as it's selected.
    private int? revealed;

    /// <summary>The least height it's drawn at.</summary>
    public static float LeastHeight => Scaled(RulerHeight + ShotsHeight) + (Scaled(RowHeight) * LeastRows);

    private bool Compact => choreography.Rows.Rows.Count(row => row.Listed) > MostTall;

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
        DrawRows(row);
        DrawHead(row, corner.Y, rowsTop);
        Zoom(row, corner.Y, corner.Y + size.Y);
    }

    private static float Scaled(float pixels) => pixels * ImGuiHelpers.GlobalScale;

    /// <summary>Where every row's time is on screen: right of the names and left of the scroll bar, with as much room between as the bar has at its right, following the playhead while it plays.</summary>
    private TimelineRow Lay(Vector2 corner, float width)
    {
        var view = zoom.View(0, Length);
        if (choreography.Playing && !scrubbing)
        {
            zoom.Show((float)choreography.Playhead, Length);
            view = zoom.View(0, Length);
        }

        var names = Scaled(NameWidth);
        var room = width - names - ImGui.GetStyle().ScrollbarSize - ImGui.GetStyle().WindowPadding.X;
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

        DrawSeconds(row, ImGui.GetItemRectMin(), ImGui.GetItemRectMax());
    }

    /// <summary>The ruler's ticks, each with its seconds.</summary>
    private void DrawSeconds(TimelineRow row, Vector2 min, Vector2 max)
    {
        var list = ImGui.GetWindowDrawList();
        max.Y -= Scaled(RulerFoot);
        var step = Ticks.Step(row.View.Span, Math.Max((int)(row.Width / Scaled(LabelGap)), 1));
        var format = Ticks.Format(step);
        var graph = new TimingGraph(min, max - min, Length, 0f) { TimeFrom = row.View.From, TimeTo = row.View.To };
        var minor = step / MinorTicks;
        if (minor / row.View.Span * row.Width >= MinorGap)
            foreach (var time in graph.TickTimes(minor))
                list.AddLine(
                    new Vector2(row.X(time), max.Y - MinorTickLength),
                    new Vector2(row.X(time), max.Y),
                    ImGui.GetColorU32(UiColours.Faint())
                );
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

    /// <summary>The playlist's row, when there's a playlist to play: a shot for each entry, named by its track, whose cuts run down to the bottom.</summary>
    private void DrawPlaylist(TimelineRow row, float left)
    {
        cuts.Clear();
        if (game.State.SelectedPlaylistRow is not var (timeline, loops))
            return;
        var scene = game.State.Scene;
        var playlist = PlaylistEditing.Selected(scene);
        using var id = ImRaii.PushId("playlist");
        ImGui.SetCursorScreenPos(ImGui.GetCursorScreenPos() with { X = left });
        ImGui.InvisibleButton("name", new Vector2(row.Left - left, Scaled(ShotsHeight)));
        var (min, max) = (ImGui.GetItemRectMin(), ImGui.GetItemRectMax());
        max.Y = min.Y + Scaled(ShotHeight);
        using (ImRaii.PushColor(ImGuiCol.Text, UiColours.Muted()))
            RowText.Draw(playlist.Id, playlist.Name, min, max, row.Left - left);
        ImGui.SameLine(0f, 0f);
        ImGui.InvisibleButton("shots", new Vector2(row.Width, Scaled(ShotsHeight)));

        var strip = new ShotStrip(row, min.Y, min.Y + Scaled(ShotHeight));
        var now = choreography.Playhead;
        foreach (var segment in timeline.Segments)
        {
            var end = segment.LoopsForever ? choreography.End.Seconds : segment.End;
            var isNow = now >= segment.Start && now < end;
            strip.Shot(segment.Start, end, TrackName(scene, playlist, segment), isNow, segment.LoopsForever);
            cuts.Add(segment.Start);
        }

        if (loops && !timeline.Segments[^1].LoopsForever)
            strip.Endless(choreography.End.Seconds);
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
        using var bare = ImRaii.PushColor(ImGuiCol.ScrollbarBg, 0u);
        using var child = ImRaii.Child("rows", Vector2.Zero, false, flags);
        if (!child)
            return;
        var selected = choreography.Rows.Selected is { Listed: true } chosen ? chosen.Id : (int?)null;
        var reveals = selected != revealed;
        revealed = selected;
        var (top, height) = (ImGui.GetWindowPos().Y, ImGui.GetWindowSize().Y);
        foreach (var cut in cuts)
            ShotStrip.Cut(row, cut, top, top + height);
        var compact = Compact;
        // Selecting and editing change the rows.
        foreach (var actor in choreography.Rows.Rows.ToArray())
        {
            if (!actor.Listed)
                continue;
            DrawRow(row, actor, actor.Id == selected, compact);
            if (reveals && actor.Id == selected)
                ImGuiP.ScrollToItem(ImGuiScrollFlags.KeepVisibleEdgeY);
        }

        DrawCarried(row);
        if (selected is null && choreography.Rows.Rows.All(r => !r.Listed))
            DrawInvitation(row, top, height);
        DrawPlayhead(row, top, top + height);
    }

    /// <summary>An actor's row, its presses and the drag on it.</summary>
    private void DrawRow(TimelineRow row, ActorRow actor, bool selected, bool compact)
    {
        using var id = ImRaii.PushId(actor.Id);
        var problem = choreography.ProblemOf(actor.Id);
        var colour = ActorColours.Of(actor.Id);
        var height = Scaled(compact ? CompactHeight : RowHeight);
        DrawName(row, actor, selected, problem, colour, height);
        ImGui.SameLine(0f, 0f);
        ImGui.InvisibleButton("blocks", new Vector2(row.Width, height));
        var (min, max) = (ImGui.GetItemRectMin(), ImGui.GetItemRectMax());
        if (drag.IsOn(actor.Id))
            carried = (min.Y, max.Y, colour);
        if (ImGui.IsItemVisible())
            using (ActionStrip.Dim(problem is not null))
                DrawActions(new ActionStrip(row, min.Y, max.Y, colour, selected), row, actor, selected);

        var hit = ImGui.IsItemHovered() ? row.Hit(Extents(actor.Schedule), ImGui.GetMousePos().X) : null;
        if (ImGui.IsItemClicked())
            Press(row, actor, hit);
        if (drag.IsOn(actor.Id))
            drag.Continue(ImGui.IsItemActive(), LeftRow(min.Y, max.Y), EndOf);
        if (drag.Laid is null ? hit is { RightEdge: true } && choreography.CanEdit : drag.OnEdge)
            ImGui.SetMouseCursor(ImGuiMouseCursor.ResizeEw);
    }

    /// <summary>An actor's colour and name, which select them, and under it what they're doing or what's wrong with them.</summary>
    private void DrawName(TimelineRow row, ActorRow actor, bool selected, string? problem, uint colour, float height)
    {
        var width = row.Left - ImGui.GetCursorScreenPos().X;
        ImGui.InvisibleButton("name", new Vector2(width, height));
        if (ImGui.IsItemClicked())
            Select(actor.Id, null);
        var (min, max) = (ImGui.GetItemRectMin(), ImGui.GetItemRectMax());
        var list = ImGui.GetWindowDrawList();
        var right = row.Left + row.Width;
        if (selected || ImGui.IsItemHovered())
            list.AddRectFilled(min, max with { X = right }, ImGui.GetColorU32(ActionColours.SelectedRow));
        if (selected)
            list.AddRectFilled(min, max with { X = min.X + SelectedBar }, ImGui.GetColorU32(colour));
        list.AddLine(min with { Y = max.Y }, new Vector2(right, max.Y), ImGui.GetColorU32(ActionColours.RowLine));

        var moment = actor.Schedule.At(choreography.Playhead);
        var acts = moment.Activity != Activity.Standing;
        using (ActionStrip.Dim(problem is not null))
        {
            DrawSwatch(new Vector2(min.X + Scaled(SwatchLeft), (min.Y + max.Y) / 2f), colour, acts);
            DrawNameText(actor, min, max, problem, acts, moment, colour);
        }

        if (problem is not null)
            Tooltip.OnHover(problem);
    }

    /// <summary>The actor's ring as it is in the world, filled while they're doing something.</summary>
    private static void DrawSwatch(Vector2 centre, uint colour, bool filled)
    {
        var list = ImGui.GetWindowDrawList();
        if (filled)
            list.AddCircleFilled(centre, SwatchRadius, ImGui.GetColorU32(colour));
        list.AddCircle(centre, SwatchRadius, ImGui.GetColorU32(colour), 0, 1.75f);
    }

    private void DrawNameText(
        ActorRow actor,
        Vector2 min,
        Vector2 max,
        string? problem,
        bool acts,
        ActorMoment moment,
        uint colour
    )
    {
        var left = min.X + Scaled(NameLeft);
        var line = ImGui.GetTextLineHeight();
        // With no room for both, only the name.
        var two = max.Y - min.Y >= line * 2f;
        var top = MathF.Round(((min.Y + max.Y) / 2f) - (two ? line : line / 2f));
        RowText.Draw(
            actor.Id,
            choreography.NameOf(actor.Id),
            new Vector2(left - (ImGui.GetStyle().FramePadding.X * 2f), top),
            new Vector2(max.X, top + line),
            max.X - left + (ImGui.GetStyle().FramePadding.X * 2f)
        );
        if (!two)
            return;
        var name = moment.Emote is { } emote ? choreography.Emotes.Find(emote.Emote)?.Name : null;
        var words = problem ?? Doing.Words(moment, actor.Schedule, name);
        var room = max.X - left - ImGui.GetStyle().FramePadding.X;
        var shade =
            problem is not null ? UiColours.Red
            : acts ? colour
            : UiColours.Dim();
        ImGui
            .GetWindowDrawList()
            .AddText(
                new Vector2(left, top + line - 1f),
                ImGui.GetColorU32(shade),
                RowFit.Ellipsis(words, room, text => ImGui.CalcTextSize(text).X)
            );
    }

    /// <summary>An actor's actions, the marks over the emotes since they can be narrow, and the selected one's outline.</summary>
    private void DrawActions(ActionStrip strip, TimelineRow row, ActorRow actor, bool selected)
    {
        strip.Standing();
        foreach (var moves in (ReadOnlySpan<bool>)[false, true])
        {
            var mark = 0;
            foreach (var block in actor.Schedule.Blocks)
            {
                var isMove = actor.Schedule.Actor.Actions[block.ActionIndex] is MoveAction;
                mark += isMove ? 1 : 0;
                if (isMove == moves)
                    using (ActionStrip.Dim(IsCarried(actor, block.ActionIndex)))
                        DrawAction(strip, row, actor.Schedule, block, mark);
            }
        }

        if (
            selected
            && choreography.Rows.SelectedAction is { } action
            && action < actor.Schedule.Blocks.Count
            && !IsCarried(actor, action)
        )
            strip.Outline(actor.Schedule.Blocks[action].Start, EndOf(actor.Schedule.Blocks[action]));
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
        var run = schedule.RunOf(emote);
        var runEnds = row.Ticks(block.Acts + run.Opening, run.Seconds, end);
        strip.Emote(block.Start, end, name, double.IsPositiveInfinity(block.End), runEnds);
    }

    private bool IsCarried(ActorRow actor, int action) =>
        drag.IsOn(actor.Id) && drag.Carried is { } carry && carry.ActionIndex == action;

    /// <summary>True when the mouse is clear of a row from <paramref name="top"/> to <paramref name="bottom"/>.</summary>
    private static bool LeftRow(float top, float bottom)
    {
        var (y, clear) = (ImGui.GetMousePos().Y, (bottom - top) * ClearOfRow);
        return y < top - clear || y > bottom + clear;
    }

    /// <summary>The block being carried, under the mouse, and a bar where it would go.</summary>
    private void DrawCarried(TimelineRow row)
    {
        if (drag.Carried is not { } carry)
            return;
        var (top, bottom, colour) = carried;
        var block = carry.Schedule.Blocks[carry.ActionIndex];
        var mark = carry.Schedule.Actor.Actions.Take(carry.ActionIndex + 1).Count(a => a is MoveAction);
        var under = row with { Left = row.Left + carry.By.X };
        var strip = new ActionStrip(under, top + carry.By.Y, bottom + carry.By.Y, colour, true);
        strip.Lifted(block.Start, EndOf(block));
        DrawAction(strip, under, carry.Schedule, block, mark);
        if (row.Span(carry.Beside.Start, carry.Beside.End) is var (from, to))
            ActionStrip.Slot(carry.To.After ? to : from, top, bottom);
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

    /// <summary>What to do first, in the middle of where the rows will be.</summary>
    private static void DrawInvitation(TimelineRow row, float top, float height)
    {
        var line = ImGui.GetTextLineHeightWithSpacing() + Scaled(InvitationGap);
        var y = top + ((height - (line * Invitation.Length)) / 2f);
        foreach (var text in Invitation)
        {
            var x = row.Left + ((row.Width - ImGui.CalcTextSize(text).X) / 2f);
            ImGui.GetWindowDrawList().AddText(new Vector2(x, y), ImGui.GetColorU32(UiColours.Muted()), text);
            y += line;
        }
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
        if (x < row.Left - HeadWidth || x > row.Left + row.Width + HeadWidth)
            return;
        var list = ImGui.GetWindowDrawList();
        var colour = ImGui.GetColorU32(EditorColours.Playhead);
        var foot = top + Scaled(RulerHeight - RulerFoot);
        list.AddRectFilled(
            new Vector2(x - HeadWidth, foot - HeadHeight),
            new Vector2(x + HeadWidth, foot - HeadWidth),
            colour,
            2f
        );
        list.AddTriangleFilled(
            new Vector2(x - HeadWidth, foot - HeadWidth - 1f),
            new Vector2(x, foot),
            new Vector2(x + HeadWidth, foot - HeadWidth - 1f),
            colour
        );
        list.AddLine(new Vector2(x, foot - HeadWidth), new Vector2(x, bottom), colour, PlayheadThickness);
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
