using System.Numerics;
using Dalamud.Bindings.ImGui;
using Vista.Core.Display;
using Vista.Plugin.Ui.Widgets;

namespace Vista.Plugin.Choreography;

/// <summary>Draws the playlist's row as a strip of shots from <paramref name="top"/> to <paramref name="bottom"/> on screen.</summary>
internal readonly struct ShotStrip(TimelineRow row, float top, float bottom)
{
    /// <summary>How far, in pixels, a strip's text is from a block's ends.</summary>
    internal const float TextPadding = 7f;

    private const float Gap = 1f;
    private const float Rounding = 2f;
    private const float DashLength = 2f;
    private const float DashEvery = 6f;
    private const float TickShare = 0.3f;
    private const float TickThickness = 2f;

    private float TextTop => MathF.Round((top + bottom - ImGui.GetTextLineHeight()) / 2f);

    /// <summary>A shot's body, brighter while it's the one at the playhead.</summary>
    public void Fill(double start, double end, bool now)
    {
        if (row.Span(start, end) is not var (from, to))
            return;
        ImGui
            .GetWindowDrawList()
            .AddRectFilled(
                new Vector2(from + Gap, top),
                new Vector2(to - Gap, bottom),
                ImGui.GetColorU32(now ? ActionColours.ShotNow : ActionColours.Shot),
                Rounding
            );
    }

    /// <summary>A shot's name, over its body and ticks.</summary>
    public void Name(double start, double end, string name, bool now, bool endless)
    {
        if (row.Span(start, end) is not var (from, to))
            return;
        var list = ImGui.GetWindowDrawList();
        var colour = now ? ImGui.GetColorU32(ImGuiCol.Text) : ImGui.GetColorU32(ActionColours.ShotText);
        var room = to - from - (2f * TextPadding) - (endless ? ImGui.CalcTextSize(Units.Endless).X + TextPadding : 0f);
        list.AddText(new Vector2(from + TextPadding, TextTop), colour, RowText.Fit(name, room));
        if (endless)
            Endless(end);
    }

    /// <summary>The ∞ where the timeline ends, when that's in view.</summary>
    public void Endless(double end)
    {
        var right = row.X(end);
        if (right > row.Left + row.Width + Gap)
            return;
        var at = new Vector2(right - TextPadding - ImGui.CalcTextSize(Units.Endless).X, TextTop);
        ImGui.GetWindowDrawList().AddText(at, ImGui.GetColorU32(ActionColours.ShotText), Units.Endless);
    }

    /// <summary>True when screen height <paramref name="y"/> is within the strip.</summary>
    public bool Holds(float y) => y >= top && y <= bottom;

    /// <summary>A short line rising from the strip's bottom edge at <paramref name="time"/>, and the x it's drawn at; null when out of view.</summary>
    public float? Tick(double time)
    {
        var x = MathF.Round(row.X(time));
        if (x < row.Left || x > row.Left + row.Width)
            return null;
        var height = (bottom - top) * TickShare;
        ImGui
            .GetWindowDrawList()
            .AddLine(
                new Vector2(x, bottom - height),
                new Vector2(x, bottom),
                ImGui.GetColorU32(ActionColours.PointTick),
                Layout.Scaled(TickThickness)
            );
        return x;
    }

    /// <summary>A dashed line where one shot cuts to the next, down to <paramref name="to"/>.</summary>
    public static void Cut(TimelineRow row, double time, float from, float to)
    {
        var x = MathF.Round(row.X(time));
        if (x <= row.Left || x >= row.Left + row.Width)
            return;
        var list = ImGui.GetWindowDrawList();
        var colour = ImGui.GetColorU32(ActionColours.Cut);
        for (var y = from; y < to; y += DashEvery)
            list.AddLine(new Vector2(x, y), new Vector2(x, MathF.Min(y + DashLength, to)), colour);
    }
}
