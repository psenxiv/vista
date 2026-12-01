#if DEBUG
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility.Raii;
using System.Numerics;
using Vista.Plugin.Ui.Widgets;

namespace Vista.Plugin.Choreography;

/// <summary>A choice of one of a few, as buttons that touch.</summary>
internal static class Segments
{
    private const uint OnText = 0xFF1D1206;

    /// <summary>Draws the choices with <paramref name="chosen"/> lit; the one pressed, or null.</summary>
    public static int? Draw(string id, int? chosen, params ReadOnlySpan<string> labels)
    {
        using var scope = ImRaii.PushId(id);
        using var spacing = ImRaii.PushStyle(ImGuiStyleVar.ItemSpacing, Vector2.Zero);
        using var rounding = ImRaii.PushStyle(ImGuiStyleVar.FrameRounding, 0f);
        int? pressed = null;
        for (var i = 0; i < labels.Length; i++)
        {
            if (i > 0)
                ImGui.SameLine();
            var on = i == chosen;
            using var colour = ImRaii
                .PushColor(ImGuiCol.Button, on ? UiColours.Accent : ImGui.GetColorU32(ImGuiCol.FrameBg))
                .Push(ImGuiCol.ButtonHovered, UiColours.Accent, on)
                .Push(ImGuiCol.ButtonActive, UiColours.Accent, on)
                .Push(ImGuiCol.Text, OnText, on);
            if (ImGui.Button(labels[i], new Vector2(WidthOf(labels[i]), 0f)))
                pressed = i;
        }

        return pressed;
    }

    /// <summary>How wide the choices are together.</summary>
    public static float Width(params ReadOnlySpan<string> labels)
    {
        var width = 0f;
        foreach (var label in labels)
            width += WidthOf(label);
        return width;
    }

    private static float WidthOf(string label) => ImGui.CalcTextSize(label).X + (ImGui.GetStyle().FramePadding.X * 4f);
}
#endif
