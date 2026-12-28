using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Vista.Core.Editing;

namespace Vista.Plugin.Ui.Widgets;

/// <summary>Fields whose dragged or typed value is held until the field is let go and then applied, so each change is one undo step.</summary>
internal static class PendingField
{
    /// <summary>How far a field moves per pixel dragged, and the values it stops at.</summary>
    public readonly record struct Range(float Speed, float Min, float Max);

    /// <summary>Draws a drag field showing <paramref name="current"/> within <paramref name="range"/>; double-click to type, unless <paramref name="flags"/> say otherwise. Applies the new value once the field is let go, except that each one the mouse drags it to goes to <paramref name="dragged"/> at once when given.</summary>
    public static void Draw(
        this PendingEdit<float> edit,
        string id,
        float current,
        string format,
        float width,
        Range range,
        Action<float> apply,
        ImGuiSliderFlags flags = ImGuiSliderFlags.None,
        Action<float>? dragged = null
    )
    {
        var value = edit.ValueOr(id, current);
        ImGui.SetNextItemWidth(width);
        var changed = ImGui.DragFloat(
            DragLabel(id),
            ref value,
            range.Speed,
            range.Min,
            range.Max,
            format,
            ImGuiSliderFlags.AlwaysClamp | flags
        );
        if (changed && dragged is not null && ByMouse(id))
            dragged(value);
        else if (changed)
            edit.Hold(id, value, current, apply);
        edit.Settle(id, ImGui.IsItemActive());
    }

    /// <summary>True while drag field <paramref name="id"/>, in the window and id scope being drawn, is being typed into.</summary>
    public static bool Typing(string id) => ImGuiP.TempInputIsActive(ImGui.GetID(DragLabel(id)));

    /// <summary>True while the mouse, not typing or a gamepad, changes drag field <paramref name="id"/>, the item just drawn.</summary>
    // ImGui has let go of a typed field by the time it gives the value Enter ends it with, and of a dragged one only once the mouse is up, when its value no longer changes.
    private static bool ByMouse(string id) =>
        ImGui.IsItemActive() && ImGui.GetCurrentContext().ActiveIdSource == ImGuiInputSource.Mouse && !Typing(id);

    /// <summary>A drag field's hidden ImGui label, which its ImGui id comes from.</summary>
    private static string DragLabel(string id) => $"##{id}";

    /// <summary>An icon, then a drag field as <see cref="Draw(PendingEdit{float}, string, float, string, float, Range, Action{float}, ImGuiSliderFlags, Action{float})"/> draws it; both show <paramref name="tooltip"/>, even while disabled.</summary>
    public static void DrawLabelled(
        this PendingEdit<float> edit,
        FontAwesomeIcon icon,
        string tooltip,
        string id,
        float current,
        string format,
        float width,
        Range range,
        Action<float> apply
    )
    {
        Label(icon, tooltip);
        edit.Draw(id, current, format, width, range, apply);
        Tooltip.OnHover(tooltip);
    }

    /// <summary>A field's icon, showing <paramref name="tooltip"/> even while disabled, with the next item on its line.</summary>
    public static void Label(FontAwesomeIcon icon, string tooltip)
    {
        ImGui.AlignTextToFramePadding();
        IconButton.Glyph(icon);
        Tooltip.OnHover(tooltip);
        ImGui.SameLine();
    }

    /// <summary>Draws field <paramref name="id"/> with <paramref name="field"/>, showing <paramref name="current"/> or the value it holds, and applies the new value once the field is let go.</summary>
    public static void Draw<T>(this PendingEdit<T> edit, string id, T current, FieldDraw<T> field, Action<T> apply)
        where T : IEqualityOperators<T, T, bool>
    {
        var value = edit.ValueOr(id, current);
        if (field(ref value))
            edit.Hold(id, value, current, apply);
        edit.Settle(id, ImGui.IsItemActive());
    }
}
