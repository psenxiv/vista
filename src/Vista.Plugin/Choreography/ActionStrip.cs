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

    // A walk's steps are dots and a run's are strides: how long each is drawn and how far apart they begin.
    private const float StepRadius = 1.6f;
    private const float StepEvery = 7f;
    private const float StrideLength = 7f;
    private const float StrideEvery = 10f;
    private const float StrideThickness = 2.5f;
    private const float StepOffset = 2.25f;

    // The line inside an emote's block where a run ends.
    private const float RunEndInset = 6f;
    private const float RunEndGap = 3f;
    private const float RunEndThickness = 1.5f;
    private const float RunEndAlpha = 0.4f;

    /// <summary>How far, in pixels, an endless emote takes to fade out.</summary>
    private const float FadeLength = 140f;

    /// <summary>Opacities of what isn't the selected actor's, and of the line they stand on.</summary>
    private const float TintAlpha = 0.28f;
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

    /// <summary>A move: its steps, then its mark with its <paramref name="number"/> and, when it has one, the way the actor turns to face there.</summary>
    public void Move(double start, double end, Gait gait, int number, float? facing)
    {
        if (row.Span(start, end) is not var (from, to))
            return;
        var list = ImGui.GetWindowDrawList();
        var radius = MathF.Min(MathF.Min(MarkRadius, HalfBlock), (to - from) / 2f);
        var mark = new Vector2(to - radius, Middle);
        Steps(list, from + 2f, mark.X - radius - 2f, gait);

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
        if (row.Span(start, end) is not var (from, to))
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
                new Vector2(to, BlockBottom) + gap,
                Shown(ActionColours.Outline),
                Rounding + OutlineGap,
                ImDrawFlags.None,
                OutlineThickness
            );
    }

    /// <summary>The style a row whose actor isn't written to is drawn in.</summary>
    public static IDisposable Dim(bool dimmed) =>
        ImRaii.PushStyle(ImGuiStyleVar.Alpha, ImGui.GetStyle().Alpha * UiColours.DimAlpha, dimmed);

    private float TextTop => MathF.Round(Middle - (ImGui.GetTextLineHeight() / 2f));

    private static uint Shown(uint colour) => ImGui.GetColorU32(colour);

    private static float Width(string text) => ImGui.CalcTextSize(text).X;

    /// <summary>Feet, one and then the other, at either side of the line: dots for a walk, strides for a run.</summary>
    private void Steps(ImDrawListPtr list, float from, float to, Gait gait)
    {
        var runs = gait == Gait.Run;
        var length = runs ? StrideLength : StepRadius * 2f;
        var side = -1f;
        for (var x = from; x + length <= to; x += runs ? StrideEvery : StepEvery)
        {
            var y = Middle + (side * StepOffset);
            if (runs)
                list.AddLine(new Vector2(x, y), new Vector2(x + length, y), Line, StrideThickness);
            else
                list.AddCircleFilled(new Vector2(x + StepRadius, y), StepRadius, Line);
            side = -side;
        }
    }

    private void Endless(ImDrawListPtr list, float right) =>
        list.AddText(new Vector2(right - TextPadding - Width(EndlessMark), TextTop), Line, EndlessMark);
}
#endif
