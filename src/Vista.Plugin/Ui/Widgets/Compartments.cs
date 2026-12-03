using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Vista.Core.Display;

namespace Vista.Plugin.Ui.Widgets;

/// <summary>A window's side panels: their toggles, the edges that drag their widths, and the window growing or shrinking as one shows or hides.</summary>
internal sealed class Compartments(Configuration config)
{
    private float pendingWidth;
    private float? edgeGrabbed;

    /// <summary>The width a panel <paramref name="width"/> wide takes beside the rest, with its gap; none while hidden.</summary>
    public static float Room(bool shown, float width) => shown ? width + Layout.Spacing.X : 0f;

    /// <summary>A button that shows or hides the panel <paramref name="name"/>, lit while it's shown; true when pressed.</summary>
    public static bool Toggle(string id, FontAwesomeIcon icon, string name, bool shown) =>
        IconButton.Toggle(id, icon, shown, shown ? $"Hide {name}" : $"Show {name}");

    /// <summary>Grows the window by a panel <paramref name="width"/> wide as it shows, or shrinks it as it hides.</summary>
    public void Shown(bool shown, float width) => pendingWidth += (shown ? 1f : -1f) * Room(true, width);

    /// <summary>The gap beside a panel as a handle that drags its width, <paramref name="sign"/> 1 for a panel on the left and -1 on the right; the new width while dragged, saved when let go.</summary>
    public float? DrawEdge(string id, float width, float sign, PanelWidth range)
    {
        ImGui.InvisibleButton(id, new Vector2(Layout.Spacing.X, MathF.Max(1f, ImGui.GetContentRegionAvail().Y)));
        if (ImGui.IsItemHovered() || ImGui.IsItemActive())
            ImGui.SetMouseCursor(ImGuiMouseCursor.ResizeEw);
        if (ImGui.IsItemActivated())
            edgeGrabbed = width;
        if (ImGui.IsItemDeactivated())
            config.Save();
        if (!ImGui.IsItemActive() || edgeGrabbed is not { } grabbed)
            return null;
        return range.Clamp(grabbed + (sign * ImGui.GetMouseDragDelta(ImGuiMouseButton.Left, 0f).X));
    }

    /// <summary>Applies the growing or shrinking that showing or hiding panels asked for; call at the end of the window's Draw.</summary>
    public void Resize()
    {
        if (pendingWidth == 0f)
            return;
        ImGui.SetWindowSize(ImGui.GetWindowSize() + new Vector2(pendingWidth, 0f));
        pendingWidth = 0f;
    }
}
