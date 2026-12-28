using System.Numerics;
using Dalamud.Bindings.ImGui;
using Vista.Core.Choreography;
using Vista.Core.Display;
using Vista.Core.Editing;
using Vista.Plugin.Ui.Widgets;

namespace Vista.Plugin.Choreography;

/// <summary>A row of flags under an actor's actions, each holding its value until the next: drawn with their labels in the actor's colour, pressed anywhere on to select through <paramref name="select"/> (null for the row alone), and dragged in time through <paramref name="move"/> as one step to undo.</summary>
internal sealed class ChangeRow(
    ChoreographySession choreography,
    Action<int, int?> select,
    Func<int, int?> selectedOf,
    Action<int, int, double> move
)
{
    /// <summary>How far, in pixels, left of a flag's pole a press takes it, and either side of a folded row's tick.</summary>
    private const float Reach = 6f;

    /// <summary>How much of the actor's colour a flag is drawn with.</summary>
    private const float FlagShare = 0.8f;

    private const float Inset = 2f;
    private const float PoleThickness = 1.5f;
    private const float PennantWidth = 7f;
    private const float PennantHeight = 8f;
    private const float LabelGap = 3f;

    private readonly DragHold hold = new(choreography);
    private readonly List<(float From, float To)> extents = [];
    private readonly List<string> labels = [];
    private Press? press;

    /// <summary>The row's place on screen as it was at the press, or null with no flag held.</summary>
    public TimelineRow? Laid => press?.Laid;

    /// <summary>Where the flag being dragged now is, in seconds, or null.</summary>
    public double? Moved => press is { Moving: true } p ? p.To : null;

    /// <summary>Draws row <paramref name="id"/>'s flags from the cursor, <paramref name="height"/> high, labelled by <paramref name="label"/>, solid when its actor is <paramref name="selected"/>, and takes presses and drags on them.</summary>
    public void Draw<T>(
        TimelineRow row,
        int id,
        ChangePoints<T> points,
        Func<T, string> label,
        uint colour,
        bool selected,
        float height
    )
        where T : notnull
    {
        ImGui.InvisibleButton("changes", new Vector2(row.Width, height));
        var (min, max) = (ImGui.GetItemRectMin(), ImGui.GetItemRectMax());
        Lay(row, points, label, max.X);
        if (ImGui.IsItemVisible())
            DrawFlags(row, min, max, points, colour, selected, selectedOf(id));

        var hit = ImGui.IsItemHovered() ? TimelineRow.FlagAt(extents, ImGui.GetMousePos().X) : null;
        if (ImGui.IsItemClicked())
            Take(row, id, points, hit);
        if (press?.Row == id)
            Continue(ImGui.IsItemActive());
    }

    /// <summary>A folded row's flags as ticks along the foot of the row above, drawn by <paramref name="strip"/>.</summary>
    public static void Ticks<T>(ActionStrip strip, ChangePoints<T> points)
        where T : notnull
    {
        foreach (var point in points.Points)
            strip.Tick(point.Time);
    }

    /// <summary>The label of a folded row's tick at <paramref name="x"/>, or null where none is.</summary>
    public string? LabelAt<T>(TimelineRow row, ChangePoints<T> points, Func<T, string> label, float x)
        where T : notnull
    {
        extents.Clear();
        var reach = Layout.Scaled(Reach);
        foreach (var point in points.Points)
            extents.Add((row.X(point.Time) - reach, row.X(point.Time) + reach));
        return TimelineRow.FlagAt(extents, x) is { } flag ? label(points.Points[flag].Value) : null;
    }

    /// <summary>Ends the drag, keeping what it changed.</summary>
    public void End()
    {
        press = null;
        hold.End();
    }

    /// <summary>Selects the flag pressed on and takes hold of it, or only the row for its empty part.</summary>
    private void Take<T>(TimelineRow row, int id, ChangePoints<T> points, int? hit)
        where T : notnull
    {
        End();
        select(id, hit);
        if (hit is { } flag && choreography.CanEdit)
            press = new Press(row, id, flag, points.Points[flag].Time, ImGui.GetMousePos().X);
    }

    /// <summary>Each flag's label cut to the room before the next, or the row's <paramref name="right"/>, and what a press on it takes: from a little left of its pole to the end of its label.</summary>
    private void Lay<T>(TimelineRow row, ChangePoints<T> points, Func<T, string> label, float right)
        where T : notnull
    {
        extents.Clear();
        labels.Clear();
        var (width, gap, reach) = (Layout.Scaled(PennantWidth), Layout.Scaled(LabelGap), Layout.Scaled(Reach));
        for (var i = 0; i < points.Count; i++)
        {
            var x = MathF.Round(row.X(points.Points[i].Time));
            var left = x + width + gap;
            var room = (i + 1 < points.Count ? row.X(points.Points[i + 1].Time) - gap : right) - left;
            var text = room > 0f ? RowText.Fit(label(points.Points[i].Value), room) : string.Empty;
            labels.Add(text);
            extents.Add((x - reach, text.Length > 0 ? left + ImGui.CalcTextSize(text).X : x + width));
        }
    }

    /// <summary>Carries on the drag, or ends it once it's let go or can't go on.</summary>
    private void Continue(bool held)
    {
        if (press is not { } p)
            return;
        hold.Drawn();
        if (!held || !choreography.CanEdit || hold.Lost || selectedOf(p.Row) is not { } flag)
        {
            End();
            return;
        }

        var by = ImGui.GetMousePos().X - p.At;
        if (!p.Moving)
        {
            if (MathF.Abs(by) <= BlockDrag.BeginsAfter)
                return;
            // Read now, since a field let go by the press may have added a flag before it.
            p.Flag = flag;
            p.Moving = true;
            hold.Begin();
        }

        p.To = p.Laid.HeadAt(p.Laid.X(p.From) + by, choreography.End.Seconds);
        move(p.Row, p.Flag, p.To);
    }

    /// <summary>Each flag's pole, pennant and label, and the selected one's outline.</summary>
    private void DrawFlags<T>(
        TimelineRow row,
        Vector2 min,
        Vector2 max,
        ChangePoints<T> points,
        uint colour,
        bool solid,
        int? chosen
    )
        where T : notnull
    {
        var list = ImGui.GetWindowDrawList();
        var (top, bottom) = (min.Y + Layout.Scaled(Inset), max.Y - Layout.Scaled(Inset));
        var (width, height) = (Layout.Scaled(PennantWidth), Layout.Scaled(PennantHeight));
        var flag = UiColours.Faded(UiColours.Faded(colour, ActionColours.FlagTone), FlagShare);
        var line = Shown(solid ? flag : UiColours.Faded(flag, ActionStrip.QuietAlpha));
        var fill = Shown(solid ? flag : UiColours.Faded(flag, ActionStrip.TintAlpha));
        var textTop = MathF.Round(((min.Y + max.Y) / 2f) - (ImGui.GetTextLineHeight() / 2f));
        list.PushClipRect(min, max, true);
        for (var i = 0; i < points.Count; i++)
        {
            var x = MathF.Round(row.X(points.Points[i].Time));
            list.AddLine(new Vector2(x, top), new Vector2(x, bottom), line, PoleThickness);
            var (tip, foot) = (new Vector2(x + width, top + (height / 2f)), new Vector2(x, top + height));
            list.AddTriangleFilled(new Vector2(x, top), tip, foot, fill);
            list.AddTriangle(new Vector2(x, top), tip, foot, line);
            if (labels[i].Length > 0)
                list.AddText(new Vector2(x + width + Layout.Scaled(LabelGap), textTop), line, labels[i]);
            if (i == chosen)
                Outline(list, x, top, bottom, MathF.Max(extents[i].To, x + width));
        }

        list.PopClipRect();
    }

    /// <summary>The selected flag's outline around its pole, pennant and label, as the selected block's, ending at <paramref name="right"/>.</summary>
    private static void Outline(ImDrawListPtr list, float x, float top, float bottom, float right)
    {
        var gap = new Vector2(ActionStrip.OutlineGap);
        list.AddRect(
            new Vector2(x - PoleThickness, top) - gap,
            new Vector2(right, bottom) + gap,
            Shown(ActionColours.Outline),
            ActionStrip.OutlineGap,
            ImDrawFlags.None,
            ActionStrip.OutlineThickness
        );
    }

    private static uint Shown(uint colour) => ImGui.GetColorU32(colour);

    /// <summary>A flag as it was when pressed, and where its drag has taken it.</summary>
    private sealed class Press(TimelineRow laid, int row, int flag, double from, float at)
    {
        public TimelineRow Laid { get; } = laid;

        public int Row { get; } = row;

        /// <summary>The flag's index as the drag began.</summary>
        public int Flag { get; set; } = flag;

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
