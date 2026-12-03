using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility.Raii;
using Vista.Plugin.Ui.Widgets;

namespace Vista.Plugin.Choreography;

/// <summary>A choice of one of a few, as buttons that touch.</summary>
internal static class Segments
{
    /// <summary>Draws the choices with <paramref name="chosen"/> lit, sharing out any of <paramref name="width"/> beyond what their labels need; the one pressed, or null.</summary>
    public static int? Draw(string id, int? chosen, ReadOnlySpan<string> labels, float width = 0f)
    {
        var needed = 0f;
        foreach (var label in labels)
            needed += Layout.Holding(label);
        var extra = MathF.Max(0f, (width - needed) / labels.Length);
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
                .Push(ImGuiCol.Text, ActionColours.Text, on);
            if (Layout.TextButton(labels[i], Layout.Holding(labels[i]) + extra))
                pressed = i;
        }

        return pressed;
    }
}
