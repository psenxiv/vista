using System.Globalization;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Vista.Core.Choreography;
using Vista.Core.Display;
using Vista.Plugin.Ui.Widgets;

namespace Vista.Plugin.Choreography;

/// <summary>Draws one actor's row in their colour, solid for the selected actor and a tint for the rest.</summary>
internal readonly struct ActionStrip(TimelineRow row, float top, float bottom, uint colour, bool solid)
{
    private const float TallestBlock = 24f;
    private const float BlockGap = 4f;

    // A folded row's flag, as a tick up from the row's foot.
    private const float TickHeight = 5f;
    private const float TickThickness = 2f;

    private const float Rounding = 4f;
    internal const float OutlineGap = 1.5f;
    internal const float OutlineThickness = 1.5f;

    private const float MarkRadius = 8.5f;
    private const float MarkThickness = 1.75f;

    // A block stops this far, in pixels, short of where it ends, so that it's clear of the next.
    private const float EndGap = 2f;

    // A move's figures, and the line from it to its mark: dashes for a walk and solid for a run, when there's room for two.
    private static readonly string WalkIcon = FontAwesomeIcon.Walking.ToIconString();
    private static readonly string RunIcon = FontAwesomeIcon.Running.ToIconString();
    private static readonly string SeatedIcon = FontAwesomeIcon.Chair.ToIconString();
    private const float FigureSize = 14f;
    private const float FigureInset = 1.5f;
    private const float FigureGap = 4f;
    private const float PathThickness = 1.75f;
    private const float DashLength = 4f;
    private const float DashEvery = 7.5f;
    private const float LeastPath = DashLength + DashEvery;
    private const float MarkGap = 2f;
    private const float MarkInset = 2f;

    private const float ViewSlack = 1f;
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
    internal const float TintAlpha = 0.28f;
    internal const float QuietAlpha = 0.75f;
    private const float StandingAlpha = 0.16f;

    private float Middle => MathF.Round((top + bottom) / 2f);

    private float HalfBlock =>
        MathF.Round(MathF.Min(Layout.Scaled(TallestBlock), bottom - top - Layout.Scaled(2f * BlockGap)) / 2f);

    private float BlockTop => Middle - HalfBlock;

    private float BlockBottom => Middle + HalfBlock;

    private uint Line => Shown(solid ? colour : UiColours.Faded(colour, QuietAlpha));

    private uint Fill => Shown(solid ? colour : UiColours.Faded(colour, TintAlpha));

    private uint OnFill => Shown(solid ? ActionColours.Text : UiColours.Faded(colour, 0.95f));

    /// <summary>The line the actor stands on while they do nothing.</summary>
    public void Standing() =>
        ImGui
            .GetWindowDrawList()
            .AddLine(
                new Vector2(row.Left, Middle),
                new Vector2(row.Left + row.Width, Middle),
                Shown(UiColours.Faded(colour, StandingAlpha))
            );

    /// <summary>A move: a figure walking or running, and a line to its mark with its <paramref name="number"/>.</summary>
    public void Move(double start, double end, Gait gait, int number)
    {
        if (Drawn(start, end) is not var (from, to))
            return;
        var list = ImGui.GetWindowDrawList();
        var radius = MathF.Min(MathF.Min(Layout.Scaled(MarkRadius), HalfBlock), (to - from) / 2f);
        var mark = new Vector2(to - radius - MathF.Min(MarkInset, ((to - from) / 2f) - radius), Middle);
        var ends = IsInView(end);
        if (!ends)
            // Its mark is past the view's edge, and its line goes there.
            mark.X = to + radius + MarkGap;
        var path = IsInView(start) ? Figure(list, from + FigureInset, mark.X - radius, gait) : from;
        // With no figure, any line shows where the move goes on from.
        var least = path > from + FigureInset ? LeastPath : DashLength;
        if (mark.X - radius - MarkGap - path >= least)
            Path(list, path, mark.X - radius - MarkGap, gait);
        if (!ends)
            return;

        list.AddCircleFilled(mark, radius, Shown(solid ? colour : ActionColours.MarkInside));
        list.AddCircle(mark, radius, Line, 0, MarkThickness);
        var text = number.ToString(CultureInfo.InvariantCulture);
        var size = ImGui.CalcTextSize(text);
        if (size.X <= radius * 2f)
            list.AddText(mark - (size / 2f), OnFill, text);
    }

    /// <summary>An emote as one block with its name, a chair after it when it <paramref name="seated"/>, fading out when it's endless, and a quiet line at each of <paramref name="runEnds"/>, where a run ends.</summary>
    public void Emote(double start, double end, string name, bool endless, IReadOnlyList<float> runEnds, bool seated)
    {
        if (Drawn(start, end) is not var (from, to))
            return;
        // One that goes on past the view fades out further on.
        endless &= IsInView(end);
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
            var clear = UiColours.Faded(Fill, 0.1f);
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

        var chair = seated ? RowText.SizeAt(UiBuilder.IconFont, Layout.Scaled(FigureSize), SeatedIcon).X : 0f;
        var nameRoom = fades - from - (2f * ShotStrip.TextPadding) - (seated ? chair + FigureGap : 0f);
        var text = nameRoom > 0f ? RowText.Fit(name, nameRoom) : string.Empty;
        list.AddText(new Vector2(from + ShotStrip.TextPadding, TextTop), OnFill, text);
        var after = from + ShotStrip.TextPadding + ImGui.CalcTextSize(text).X;
        if (seated && after + FigureGap + chair <= fades - ShotStrip.TextPadding)
        {
            var height = Layout.Scaled(FigureSize);
            var size = RowText.SizeAt(UiBuilder.IconFont, height, SeatedIcon);
            list.AddText(
                UiBuilder.IconFont,
                height,
                new Vector2(after + FigureGap, Middle - (size.Y / 2f)),
                OnFill,
                SeatedIcon
            );
            after += FigureGap + chair;
        }

        var mark = endless ? ImGui.CalcTextSize(Units.Endless).X + (2f * ShotStrip.TextPadding) : 0f;
        RunEnds(list, runEnds, after + RunEndGap, to - mark);
    }

    /// <summary>A folded row's flag at <paramref name="time"/>, as a tick up from the row's foot.</summary>
    public void Tick(double time)
    {
        if (!IsInView(time))
            return;
        var x = MathF.Round(row.X(time));
        ImGui
            .GetWindowDrawList()
            .AddLine(
                new Vector2(x, bottom - Layout.Scaled(TickHeight)),
                new Vector2(x, bottom),
                Shown(UiColours.Faded(colour, QuietAlpha)),
                TickThickness
            );
    }

    /// <summary>The lines inside an emote's block, clear of its name and its ∞.</summary>
    private void RunEnds(ImDrawListPtr list, IReadOnlyList<float> places, float least, float most)
    {
        var line = UiColours.Faded(OnFill, RunEndAlpha);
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

    private float TextTop => MathF.Round(Middle - (ImGui.GetTextLineHeight() / 2f));

    private static uint Shown(uint colour) => ImGui.GetColorU32(colour);

    /// <summary>True when <paramref name="time"/> is within what the row shows, its ends included.</summary>
    private bool IsInView(double time) =>
        row.X(time) >= row.Left - ViewSlack && row.X(time) <= row.Left + row.Width + ViewSlack;

    /// <summary>Where a block is drawn, stopping short of the next, or null when it isn't in view.</summary>
    private (float From, float To)? Drawn(double start, double end) =>
        row.Span(start, end) is var (from, to) ? (from, to - EndGap) : null;

    /// <summary>A move's figure, if there's room for it before <paramref name="to"/>; where its line begins.</summary>
    private float Figure(ImDrawListPtr list, float from, float to, Gait gait)
    {
        var icon = gait == Gait.Run ? RunIcon : WalkIcon;
        var height = Layout.Scaled(FigureSize);
        var size = RowText.SizeAt(UiBuilder.IconFont, height, icon);
        if (from + size.X > to)
            return from;
        list.AddText(UiBuilder.IconFont, height, new Vector2(from, Middle - (size.Y / 2f)), Line, icon);
        return from + size.X + FigureGap;
    }

    /// <summary>A move's line, evenly dashed from end to end for a walk.</summary>
    private void Path(ImDrawListPtr list, float from, float to, Gait gait)
    {
        var room = to - from;
        var dashes = gait == Gait.Walk ? 1 + (int)((room - DashLength) / DashEvery) : 1;
        var length = gait == Gait.Walk ? DashLength : room;
        var every = (room - DashLength) / MathF.Max(dashes - 1, 1f);
        for (var i = 0; i < dashes; i++)
        {
            var left = from + (i * every);
            list.AddLine(new Vector2(left, Middle), new Vector2(left + length, Middle), Line, PathThickness);
        }
    }

    private void Endless(ImDrawListPtr list, float right) =>
        list.AddText(
            new Vector2(right - ShotStrip.TextPadding - ImGui.CalcTextSize(Units.Endless).X, TextTop),
            Line,
            Units.Endless
        );
}
