using System.Numerics;
using Dalamud.Bindings.ImGui;
using Vista.Core.Choreography;
using Vista.Core.Display;
using Vista.Core.Editing;

namespace Vista.Plugin.Choreography;

/// <summary>A row under an actor's actions of spans, each holding a value from its flag until the next: drawn with their labels in the actor's colour, pressed to select their flag through <paramref name="select"/> (null for the row alone), and dragged in time by their left edge through <paramref name="move"/> as one step to undo.</summary>
internal sealed class ChangeRow(
    ChoreographySession choreography,
    Action<int, int?> select,
    Func<int, int?> selectedOf,
    Action<int, int, double> move
)
{
    /// <summary>How far a span is drawn from the row's top and bottom.</summary>
    private const float Inset = 1f;

    private readonly DragHold hold = new(choreography);
    private readonly List<DrawnBlock> spans = [];
    private Press? press;

    /// <summary>The row's place on screen as it was at the press, or null with no flag held.</summary>
    public TimelineRow? Laid => press?.Laid;

    /// <summary>Where the flag being dragged now is, in seconds, or null.</summary>
    public double? Moved => press is { Moving: true } p ? p.To : null;

    /// <summary>Draws row <paramref name="id"/>'s spans from the cursor, <paramref name="height"/> high, labelled by <paramref name="label"/> (null draws nothing), solid when its actor is <paramref name="selected"/>, and takes presses and drags on them.</summary>
    public void Draw<T>(
        TimelineRow row,
        int id,
        ChangePoints<T> points,
        Func<T, string?> label,
        uint colour,
        bool selected,
        float height
    )
        where T : notnull
    {
        ImGui.InvisibleButton("changes", new Vector2(row.Width, height));
        var (min, max) = (ImGui.GetItemRectMin(), ImGui.GetItemRectMax());
        Lay(points);
        if (ImGui.IsItemVisible())
        {
            var strip = new ActionStrip(row, min.Y, max.Y, colour, selected, Inset);
            for (var i = 0; i < points.Count; i++)
                if (label(points.Points[i].Value) is { } text)
                    strip.Span(spans[i].Start, spans[i].End, text);
            if (selectedOf(id) is { } chosen && chosen < spans.Count)
                strip.Outline(spans[chosen].Start, spans[chosen].End);
        }

        var hit = ImGui.IsItemHovered() ? row.Hit(spans, ImGui.GetMousePos().X) : null;
        if (ImGui.IsItemClicked())
            Take(row, id, hit);
        if (press?.Row == id)
            Continue(ImGui.IsItemActive());
        if (press is null ? hit is { LeftEdge: true } && choreography.CanEdit : press.Row == id)
            ImGui.SetMouseCursor(ImGuiMouseCursor.ResizeEw);
    }

    /// <summary>The labelled spans of a folded row as a thin band along the foot of the row above, drawn by <paramref name="strip"/>.</summary>
    public void Band<T>(ActionStrip strip, ChangePoints<T> points, Func<T, string?> label)
        where T : notnull
    {
        Lay(points);
        for (var i = 0; i < points.Count; i++)
            if (label(points.Points[i].Value) is not null)
                strip.Band(spans[i].Start, spans[i].End);
    }

    /// <summary>The label of the span drawn at <paramref name="x"/>, or null where none is.</summary>
    public string? LabelAt<T>(TimelineRow row, ChangePoints<T> points, Func<T, string?> label, float x)
        where T : notnull
    {
        Lay(points);
        return row.Hit(spans, x) is { } hit ? label(points.Points[hit.Block].Value) : null;
    }

    /// <summary>Ends the drag, keeping what it changed.</summary>
    public void End()
    {
        press = null;
        hold.End();
    }

    /// <summary>Selects the flag of the span pressed on, taking hold of it by the span's left edge, or only the row before the first.</summary>
    private void Take(TimelineRow row, int id, TimelineHit? hit)
    {
        End();
        select(id, hit?.Block);
        if (hit is { LeftEdge: true, Block: var flag } && choreography.CanEdit)
            press = new Press(row, id, flag, spans[flag].Start, ImGui.GetMousePos().X);
    }

    /// <summary>Where each point's span runs, to the next or the timeline's end.</summary>
    private void Lay<T>(ChangePoints<T> points)
        where T : notnull
    {
        spans.Clear();
        for (var i = 0; i < points.Count; i++)
            spans.Add(new DrawnBlock(points.Points[i].Time, points.EndOf(i, choreography.End.Seconds), true));
    }

    /// <summary>Carries on the drag, or ends it once it's let go or can't go on.</summary>
    private void Continue(bool held)
    {
        if (press is not { } p)
            return;
        hold.Drawn();
        if (!held || !choreography.CanEdit || hold.Lost || selectedOf(p.Row) is null)
        {
            End();
            return;
        }

        var by = ImGui.GetMousePos().X - p.At;
        if (!p.Moving)
        {
            if (MathF.Abs(by) <= BlockDrag.BeginsAfter)
                return;
            p.Moving = true;
            hold.Begin();
        }

        p.To = p.Laid.HeadAt(p.Laid.X(p.From) + by, choreography.End.Seconds);
        move(p.Row, p.Flag, p.To);
    }

    /// <summary>A flag as it was when pressed, and where its drag has taken it.</summary>
    private sealed class Press(TimelineRow laid, int row, int flag, double from, float at)
    {
        public TimelineRow Laid { get; } = laid;

        public int Row { get; } = row;

        /// <summary>The flag's index as the drag began.</summary>
        public int Flag { get; } = flag;

        /// <summary>The flag's time as the drag began.</summary>
        public double From { get; } = from;

        /// <summary>The mouse's x at the press.</summary>
        public float At { get; } = at;

        /// <summary>True once the mouse has moved far enough to drag.</summary>
        public bool Moving { get; set; }

        /// <summary>Where the drag last put the flag.</summary>
        public double To { get; set; }
    }
}
