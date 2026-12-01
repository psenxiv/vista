#if DEBUG
using System.Globalization;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility.Raii;
using Vista.Core.Choreography;
using Vista.Core.Display;
using Vista.Plugin.Ui.Widgets;

namespace Vista.Plugin.Choreography;

/// <summary>Draws one actor's row from <paramref name="top"/> to <paramref name="bottom"/> on screen in their <paramref name="colour"/>: solid for the selected actor and a tint for the rest.</summary>
internal readonly struct ActionStrip(TimelineRow row, float top, float bottom, uint colour, bool solid)
{
    private const string EndlessMark = "∞";
    private const float TallestBlock = 24f;
    private const float BlockGap = 4f;
    private const float Rounding = 4f;
    private const float TextPadding = 7f;
    private const float OutlineGap = 1.5f;
    private const float OutlineThickness = 1.5f;

    private const float MarkRadius = 8.5f;
    private const float MarkThickness = 1.75f;
    private const float FacingRadius = 3f;

    private const float MarkInset = 3.5f;

    // A block stops this far, in pixels, short of where it ends, so that it's clear of the next.
    private const float EndGap = 2f;

    // The arrowheads of a move's gait: half their height, and how far apart they begin.
    private const float ArrowWidth = 3.5f;
    private const float ArrowHeight = 4f;
    private const float ArrowEvery = 5f;
    private const float ArrowThickness = 1.75f;
    private const float ArrowTextGap = 6f;

    private const float LiftedGap = 2.5f;
    private const float SlotThickness = 2.5f;

    // The line inside an emote's block where a run ends.
    private const float RunEndInset = 6f;
    private const float RunEndGap = 3f;
    private const float RunEndThickness = 1.5f;
    private const float RunEndAlpha = 0.4f;

    /// <summary>How far, in pixels, an endless emote takes to fade out.</summary>
    private const float FadeLength = 140f;

    /// <summary>Opacities of what isn't the selected actor's, and of the line they stand on.</summary>
    private const float TintAlpha = 0.28f;
    private const float MoveAlpha = 0.3f;
    private const float MoveTintAlpha = 0.16f;
    private const float QuietAlpha = 0.75f;
    private const float StandingAlpha = 0.16f;

    private float Middle => MathF.Round((top + bottom) / 2f);

    private float HalfBlock => MathF.Round(MathF.Min(TallestBlock, bottom - top - (2f * BlockGap)) / 2f);

    private float BlockTop => Middle - HalfBlock;

    private float BlockBottom => Middle + HalfBlock;

    private uint Line => Shown(solid ? colour : ActorColours.Faded(colour, QuietAlpha));

    private uint Fill => Shown(solid ? colour : ActorColours.Faded(colour, TintAlpha));

    private uint OnFill => Shown(solid ? ActionColours.Text : ActorColours.Faded(colour, 0.95f));

    /// <summary>The line the actor stands on while they do nothing.</summary>
    public void Standing() =>
        ImGui
            .GetWindowDrawList()
            .AddLine(
                new Vector2(row.Left, Middle),
                new Vector2(row.Left + row.Width, Middle),
                Shown(ActorColours.Faded(colour, StandingAlpha))
            );

    /// <summary>A move: a block round at its end, with its gait where there's room, and in that end its mark with its <paramref name="number"/> and, when it has one, the way the actor turns to face there.</summary>
    public void Move(double start, double end, Gait gait, int number, float? facing)
    {
        if (Drawn(start, end) is not var (from, to))
            return;
        var list = ImGui.GetWindowDrawList();
        var radius = MathF.Min(MathF.Min(MarkRadius, HalfBlock - MarkInset), (to - from) / 2f);
        var inset = MathF.Min(MarkInset, ((to - from) / 2f) - radius);
        var mark = new Vector2(to - inset - radius, Middle);
        Pill(list, from, to, Shown(ActorColours.Faded(colour, solid ? MoveAlpha : MoveTintAlpha)));
        Says(list, gait, from + TextPadding, mark.X - radius - MarkInset);

        list.AddCircleFilled(mark, radius, Shown(solid ? colour : ActionColours.MarkInside));
        list.AddCircle(mark, radius, Line, 0, MarkThickness);
        if (facing is { } rotation)
        {
            // Seen from above with the ground's south downwards.
            var towards = new Vector2(MathF.Sin(rotation), MathF.Cos(rotation));
            list.AddCircleFilled(mark + (towards * radius), FacingRadius, Shown(ActionColours.Outline));
        }

        var text = number.ToString(CultureInfo.InvariantCulture);
        var size = ImGui.CalcTextSize(text);
        if (size.X <= radius * 2f)
            list.AddText(mark - (size / 2f), OnFill, text);
    }

    /// <summary>An emote as one block with its name, fading out when it's endless, and a quiet line at each of <paramref name="runEnds"/>, where a run ends.</summary>
    public void Emote(double start, double end, string name, bool endless, IReadOnlyList<float> runEnds)
    {
        if (Drawn(start, end) is not var (from, to))
            return;
        var list = ImGui.GetWindowDrawList();
        var fades = endless ? MathF.Round(MathF.Max(to - FadeLength, (from + to) / 2f)) : to;
        var corners = endless ? ImDrawFlags.RoundCornersLeft : ImDrawFlags.RoundCornersAll;
        // Drawn past where it fades and cut there, since a rounded shape's own edge is soft.
        list.PushClipRect(new Vector2(from, BlockTop), new Vector2(fades, BlockBottom), true);
        var drawnTo = endless ? fades + Rounding : fades;
        list.AddRectFilled(new Vector2(from, BlockTop), new Vector2(drawnTo, BlockBottom), Fill, Rounding, corners);
        list.PopClipRect();
        if (endless)
        {
            var clear = ActorColours.Faded(Fill, 0.1f);
            list.AddRectFilledMultiColor(
                new Vector2(fades, BlockTop),
                new Vector2(to, BlockBottom),
                Fill,
                clear,
                clear,
                Fill
            );
            Endless(list, to);
        }

        var text = RowFit.Ellipsis(name, fades - from - (2f * TextPadding), Width);
        list.AddText(new Vector2(from + TextPadding, TextTop), OnFill, text);
        var mark = endless ? Width(EndlessMark) + (2f * TextPadding) : 0f;
        RunEnds(list, runEnds, from + TextPadding + Width(text) + RunEndGap, to - mark);
    }

    /// <summary>The lines inside an emote's block, clear of its name and its ∞.</summary>
    private void RunEnds(ImDrawListPtr list, IReadOnlyList<float> places, float least, float most)
    {
        var line = ActorColours.Faded(OnFill, RunEndAlpha);
        foreach (var x in places)
        {
            if (x < least || x > most)
                continue;
            var at = MathF.Round(x);
            list.AddLine(
                new Vector2(at, BlockTop + RunEndInset),
                new Vector2(at, BlockBottom - RunEndInset),
                line,
                RunEndThickness
            );
        }
    }

    /// <summary>The selected action's outline.</summary>
    public void Outline(double start, double end)
    {
        if (row.Span(start, end) is not var (from, to))
            return;
        var gap = new Vector2(OutlineGap);
        ImGui
            .GetWindowDrawList()
            .AddRect(
                new Vector2(from, BlockTop) - gap,
                new Vector2(to - EndGap, BlockBottom) + gap,
                Shown(ActionColours.Outline),
                Rounding + OutlineGap,
                ImDrawFlags.None,
                OutlineThickness
            );
    }

    /// <summary>A bar at <paramref name="x"/> of a row from <paramref name="top"/> to <paramref name="bottom"/>, where a block carried there would go.</summary>
    public static void Slot(float x, float top, float bottom)
    {
        var at = MathF.Round(x - (EndGap / 2f));
        var colour = Shown(ActionColours.Outline);
        ImGui
            .GetWindowDrawList()
            .AddLine(new Vector2(at, top + 2f), new Vector2(at, bottom - 2f), colour, SlotThickness);
    }

    /// <summary>What a carried block is drawn on, so that it stands out from those it's over.</summary>
    public void Lifted(double start, double end)
    {
        if (Drawn(start, end) is not var (from, to))
            return;
        var gap = new Vector2(LiftedGap);
        var (min, max) = (new Vector2(from, BlockTop) - gap, new Vector2(to, BlockBottom) + gap);
        var list = ImGui.GetWindowDrawList();
        list.AddRectFilled(min, max, Shown(ActionColours.MarkInside), Rounding + LiftedGap);
        list.AddRect(min, max, Shown(ActionColours.Outline), Rounding + LiftedGap, ImDrawFlags.None, OutlineThickness);
    }

    /// <summary>The style a row whose actor isn't written to is drawn in.</summary>
    public static IDisposable Dim(bool dimmed) =>
        ImRaii.PushStyle(ImGuiStyleVar.Alpha, ImGui.GetStyle().Alpha * UiColours.DimAlpha, dimmed);

    private float TextTop => MathF.Round(Middle - (ImGui.GetTextLineHeight() / 2f));

    private static uint Shown(uint colour) => ImGui.GetColorU32(colour);

    private static float Width(string text) => ImGui.CalcTextSize(text).X;

    /// <summary>Where a block is drawn, stopping short of the next, or null when it isn't in view.</summary>
    private (float From, float To)? Drawn(double start, double end) =>
        row.Span(start, end) is var (from, to) ? (from, to - EndGap) : null;

    /// <summary>A move's gait between <paramref name="from"/> and <paramref name="to"/>, as arrowheads and then in words, as far as there's room.</summary>
    private void Says(ImDrawListPtr list, Gait gait, float from, float to)
    {
        var count = gait == Gait.Run ? 2 : 1;
        if (from + ((count - 1) * ArrowEvery) + ArrowWidth > to)
            return;
        var text = Arrows(list, from, count) + ArrowTextGap;
        if (text + Width(gait.ToString()) <= to)
            list.AddText(new Vector2(text, TextTop), Line, gait.ToString());
    }

    /// <summary>A move's block: round at its end, and with an emote's corners at its start.</summary>
    private void Pill(ImDrawListPtr list, float from, float to, uint fill)
    {
        var (top, bottom) = (BlockTop, BlockBottom);
        var middle = MathF.Round((from + to) / 2f);
        // Two rounded blocks cut where they meet, since one has the same rounding all round and its own edge is soft.
        Half(from, to + Rounding, from, middle, Rounding, ImDrawFlags.RoundCornersLeft);
        Half(from - Rounding, to, middle, to, HalfBlock, ImDrawFlags.RoundCornersRight);

        void Half(float left, float right, float cutFrom, float cutTo, float rounding, ImDrawFlags corners)
        {
            list.PushClipRect(new Vector2(cutFrom, top), new Vector2(cutTo, bottom), true);
            list.AddRectFilled(
                new Vector2(left, top),
                new Vector2(right, bottom),
                fill,
                MathF.Min(rounding, right - left),
                corners
            );
            list.PopClipRect();
        }
    }

    /// <summary>Arrowheads along the line from <paramref name="from"/>: one for a walk and two for a run. Where they end.</summary>
    private float Arrows(ImDrawListPtr list, float from, int count)
    {
        for (var i = 0; i < count; i++)
        {
            var left = from + (i * ArrowEvery);
            list.PathLineTo(new Vector2(left, Middle - ArrowHeight));
            list.PathLineTo(new Vector2(left + ArrowWidth, Middle));
            list.PathLineTo(new Vector2(left, Middle + ArrowHeight));
            list.PathStroke(Line, ImDrawFlags.None, ArrowThickness);
        }

        return from + ((count - 1) * ArrowEvery) + ArrowWidth;
    }

    private void Endless(ImDrawListPtr list, float right) =>
        list.AddText(new Vector2(right - TextPadding - Width(EndlessMark), TextTop), Line, EndlessMark);
}
#endif
