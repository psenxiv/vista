#if DEBUG
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility.Raii;
using Vista.Core.Display;
using Vista.Plugin.Ui.Widgets;

namespace Vista.Plugin.Choreography;

/// <summary>Draws one row's blocks, from <paramref name="top"/> to <paramref name="bottom"/> on screen; dimmed for a row whose actor isn't written to.</summary>
internal readonly struct ActionStrip(TimelineRow row, float top, float bottom, bool dimmed)
{
    private const string EndlessMark = "∞";
    private const float Inset = 2f;
    private const float Rounding = 3f;
    private const float TextPadding = 4f;
    private const float OutlineThickness = 2f;
    private const float TickShare = 0.4f;

    /// <summary>Pixels past the row's right the timeline's end can round to.</summary>
    private const float EndSlack = 1f;

    private uint TextColour => Shown(dimmed ? ActionColours.DimmedText : ActionColours.Text);

    /// <summary>A block in <paramref name="colour"/>, with as much of its name as fits, leaving room for ∞ when it's <paramref name="endless"/>.</summary>
    public void Block(double start, double end, uint colour, string name, bool endless)
    {
        if (row.Span(start, end) is not var (from, to))
            return;
        var list = ImGui.GetWindowDrawList();
        using (Dim(dimmed))
            list.AddRectFilled(Min(from), Max(to), Shown(colour), Rounding);

        var room = to - from - (2f * TextPadding) - (endless ? Width(EndlessMark) + TextPadding : 0f);
        var text = RowFit.Ellipsis(name, room, Width);
        if (text.Length > 0)
            list.AddText(new Vector2(from + TextPadding, TextTop()), TextColour, text);
        if (endless)
            Endless(end, TextColour);
    }

    /// <summary>A tick at the bottom of the row at each of <paramref name="places"/>.</summary>
    public void Ticks(IReadOnlyList<float> places)
    {
        var from = bottom - ((bottom - top) * TickShare);
        foreach (var x in places)
            ImGui
                .GetWindowDrawList()
                .AddLine(new Vector2(x, from), new Vector2(x, bottom - Inset), Shown(ActionColours.Tick));
    }

    /// <summary>The selected block's outline.</summary>
    public void Outline(double start, double end)
    {
        if (row.Span(start, end) is var (from, to))
            ImGui
                .GetWindowDrawList()
                .AddRect(
                    Min(from),
                    Max(to),
                    Shown(ActionColours.Outline),
                    Rounding,
                    ImDrawFlags.None,
                    OutlineThickness
                );
    }

    /// <summary>The ∞ where the timeline ends at <paramref name="end"/>, when that's in view.</summary>
    public void Endless(double end, uint colour)
    {
        var right = row.X(end);
        var x = right - TextPadding - Width(EndlessMark);
        if (x >= row.Left && right <= row.Left + row.Width + EndSlack)
            ImGui.GetWindowDrawList().AddText(new Vector2(x, TextTop()), colour, EndlessMark);
    }

    /// <summary>The style a dimmed row's blocks and name are drawn in.</summary>
    public static IDisposable Dim(bool dimmed) =>
        ImRaii.PushStyle(ImGuiStyleVar.Alpha, ImGui.GetStyle().Alpha * UiColours.DimAlpha, dimmed);

    private static uint Shown(uint colour) => ImGui.GetColorU32(colour);

    private static float Width(string text) => ImGui.CalcTextSize(text).X;

    private float TextTop() => top + ((bottom - top - ImGui.GetTextLineHeight()) / 2f);

    private Vector2 Min(float from) => new(from, top + Inset);

    private Vector2 Max(float to) => new(to, bottom - Inset);
}
#endif
