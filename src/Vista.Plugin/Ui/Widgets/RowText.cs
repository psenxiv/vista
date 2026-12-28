using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility.Raii;
using Vista.Core.Display;

namespace Vista.Plugin.Ui.Widgets;

/// <summary>Text fitted to its room: cut with an ellipsis, measured at a height, or drawn inside a list row's selectable or an explicit rectangle for a row whose click area spans wider columns than the text's own.</summary>
internal static class RowText
{
    // The row whose name is scrolling, the frame it was last drawn hovered, and when its hover began.
    private static object? hovered;
    private static int hoveredFrame;
    private static double hoveredSince;

    /// <summary><paramref name="text"/> in the current font, cut with an ellipsis to fit <paramref name="room"/> pixels.</summary>
    public static string Fit(string text, float room) => RowFit.Ellipsis(text, room, s => ImGui.CalcTextSize(s).X);

    /// <summary>A list's entry across its width, highlighted while <paramref name="selected"/>, showing the whole of a <paramref name="text"/> the user typed, which ImGui's own cuts at ##; true when chosen.</summary>
    public static bool Selectable(string id, string text, bool selected)
    {
        var span = (ImGuiSelectableFlags)ImGuiSelectableFlagsPrivate.SpanAvailWidth;
        var at = ImGui.GetCursorScreenPos();
        var chosen = ImGui.Selectable($"##{id}", selected, span, new Vector2(ImGui.CalcTextSize(text).X, 0f));
        ImGui.GetWindowDrawList().AddText(at, ImGui.GetColorU32(ImGuiCol.Text), text);
        return chosen;
    }

    /// <summary>Begins a drop-down as wide as <paramref name="width"/>, naming what's chosen by the whole of a <paramref name="text"/> the user typed, which ImGui's own cuts at ##; dispose to end it.</summary>
    public static ImRaii.ComboDisposable Combo(string id, string text, float width, ImGuiComboFlags flags)
    {
        var (list, padding) = (ImGui.GetWindowDrawList(), ImGui.GetStyle().FramePadding);
        var at = ImGui.GetCursorScreenPos() + padding;
        var shown = Fit(text, width - ImGui.GetFrameHeight() - (padding.X * 2f));
        ImGui.SetNextItemWidth(width);
        var combo = ImRaii.Combo($"##{id}", string.Empty, flags);
        list.AddText(at, ImGui.GetColorU32(ImGuiCol.Text), shown);
        return combo;
    }

    /// <summary>How big <paramref name="text"/> is drawn in <paramref name="font"/> at <paramref name="height"/> pixels.</summary>
    public static Vector2 SizeAt(ImFontPtr font, float height, string text)
    {
        using (ImRaii.PushFont(font))
            return ImGui.CalcTextSize(text) * (height / ImGui.GetFontSize());
    }

    /// <summary>Draws <paramref name="text"/> inside the item just drawn, row <paramref name="row"/>: centred on its height, inset by twice the frame padding, clipped to its first <paramref name="width"/> pixels, cut with an ellipsis, and scrolled while hovered.</summary>
    public static void Draw(object row, string text, float width) =>
        Draw(row, text, ImGui.GetItemRectMin(), ImGui.GetItemRectMax(), width);

    /// <summary>Draws <paramref name="text"/> row <paramref name="row"/> in the rectangle from <paramref name="min"/> to <paramref name="max"/>'s height, clipped to its first <paramref name="width"/> pixels, cut with an ellipsis, and scrolled while the item just drawn is hovered.</summary>
    public static void Draw(object row, string text, Vector2 min, Vector2 max, float width)
    {
        var padding = ImGui.GetStyle().FramePadding.X * 2f;
        var right = MathF.Min(max.X, min.X + width) - padding;
        var room = right - (min.X + padding);
        var overflow = ImGui.CalcTextSize(text).X - room;

        var shift = 0f;
        var shown = text;
        if (overflow > 0f && ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
        {
            var frame = ImGui.GetFrameCount();
            if (!row.Equals(hovered) || hoveredFrame < frame - 1)
                hoveredSince = ImGui.GetTime();
            hovered = row;
            hoveredFrame = frame;
            shift = RowFit.Scroll(overflow, ImGui.GetTime() - hoveredSince);
        }
        else if (overflow > 0f)
        {
            shown = Fit(text, room);
        }

        var at = new Vector2(min.X + padding - shift, min.Y + ((max.Y - min.Y - ImGui.GetTextLineHeight()) * 0.5f));
        var list = ImGui.GetWindowDrawList();
        list.PushClipRect(min with { X = min.X + padding }, max with { X = right }, true);
        list.AddText(at, ImGui.GetColorU32(ImGuiCol.Text), shown);
        list.PopClipRect();
    }
}
