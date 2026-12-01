// The plugin's sources see these in the place of Dalamud's, which wait for services there's no game to start.
global using ImGuiComponents = Storybook.Fakes.ImGuiComponents;
global using UiBuilder = Storybook.Fakes.UiBuilder;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;

namespace Storybook.Fakes;

/// <summary>The fonts the plugin asks Dalamud for.</summary>
public static class UiBuilder
{
    public const float DefaultFontSizePx = 17f;

    public static ImFontPtr IconFont { get; set; }
}

/// <summary>Dalamud's icon button.</summary>
public static class ImGuiComponents
{
    public static bool IconButton(string id, FontAwesomeIcon icon)
    {
        var text = icon.ToIconString();
        ImGui.PushFont(UiBuilder.IconFont);
        var width = ImGui.CalcTextSize(text).X;
        ImGui.PopFont();

        var at = ImGui.GetCursorScreenPos();
        var padding = ImGui.GetStyle().FramePadding;
        var pressed = ImGui.Button($"##{id}", new Vector2(width + (padding.X * 2f), ImGui.GetFrameHeight()));
        ImGui.PushFont(UiBuilder.IconFont);
        ImGui.GetWindowDrawList().AddText(at + padding, ImGui.GetColorU32(ImGuiCol.Text), text);
        ImGui.PopFont();
        return pressed;
    }
}
