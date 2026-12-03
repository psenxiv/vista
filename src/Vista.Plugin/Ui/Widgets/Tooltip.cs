using Dalamud.Bindings.ImGui;

namespace Vista.Plugin.Ui.Widgets;

/// <summary>Tooltips on the item just drawn.</summary>
internal static class Tooltip
{
    /// <summary>Shows <paramref name="text"/> while the item just drawn is hovered, even while it's disabled.</summary>
    public static void OnHover(string text)
    {
        if (Hovered())
            ImGui.SetTooltip(text);
    }

    /// <summary>Whether the item just drawn is hovered, even while it's disabled, so a tooltip's text need only be made then.</summary>
    public static bool Hovered() => ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled);
}
