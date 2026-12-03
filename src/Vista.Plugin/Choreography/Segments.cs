using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility.Raii;
using Vista.Plugin.Ui.Widgets;

namespace Vista.Plugin.Choreography;

/// <summary>A choice of one of a few, as buttons that touch.</summary>
internal static class Segments
{
    /// <summary>Draws text choices with <paramref name="chosen"/> lit, sharing out any of <paramref name="width"/> beyond what their labels need; the one pressed, or null.</summary>
    public static int? Draw(string id, int? chosen, IReadOnlyList<string> labels, float width = 0f) =>
        Draw(
            id,
            chosen,
            labels.Count,
            width,
            i => Layout.Holding(labels[i]),
            (i, size) => Layout.TextButton(labels[i], size),
            null
        );

    /// <summary>Draws icon choices, each named by its tooltip, with <paramref name="chosen"/> lit, sharing out any of <paramref name="width"/> beyond what their icons need; the one pressed, or null.</summary>
    public static int? Draw(
        string id,
        int? chosen,
        IReadOnlyList<(FontAwesomeIcon Icon, string Tooltip)> choices,
        float width = 0f
    ) =>
        Draw(
            id,
            chosen,
            choices.Count,
            width,
            i => IconButton.Width(choices[i].Icon),
            (i, size) =>
            {
                using (ImRaii.PushFont(UiBuilder.IconFont))
                    return ImGui.Button(choices[i].Icon.ToIconString(), new Vector2(size, 0f));
            },
            i => Tooltip.OnHover(choices[i].Tooltip)
        );

    private static int? Draw(
        string id,
        int? chosen,
        int count,
        float width,
        Func<int, float> needs,
        Func<int, float, bool> button,
        Action<int>? after
    )
    {
        var needed = 0f;
        for (var i = 0; i < count; i++)
            needed += needs(i);
        var extra = MathF.Max(0f, (width - needed) / count);
        using var scope = ImRaii.PushId(id);
        using var spacing = ImRaii.PushStyle(ImGuiStyleVar.ItemSpacing, Vector2.Zero);
        using var rounding = ImRaii.PushStyle(ImGuiStyleVar.FrameRounding, 0f);
        int? pressed = null;
        for (var i = 0; i < count; i++)
        {
            if (i > 0)
                ImGui.SameLine();
            var on = i == chosen;
            bool hit;
            using (
                ImRaii
                    .PushColor(ImGuiCol.Button, on ? UiColours.Accent : ImGui.GetColorU32(ImGuiCol.FrameBg))
                    .Push(ImGuiCol.ButtonHovered, UiColours.Accent, on)
                    .Push(ImGuiCol.ButtonActive, UiColours.Accent, on)
                    .Push(ImGuiCol.Text, ActionColours.Text, on)
            )
                hit = button(i, needs(i) + extra);
            // After the lit colours are let go, or a lit one's tooltip would be written in its button's text colour.
            after?.Invoke(i);
            if (hit)
                pressed = i;
        }

        return pressed;
    }
}
