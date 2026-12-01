#if DEBUG
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Vista.Plugin.Ui.Widgets;

namespace Vista.Plugin.Choreography;

/// <summary>A small dial that shows a rotation as seen from above, and sets it while it's dragged.</summary>
internal static class RotationDial
{
    private const float DeadZone = 3f;

    /// <summary>Draws the dial at the height of a field; the rotation it's dragged to, or null. Dimmed unless <paramref name="own"/>.</summary>
    public static float? Draw(string id, float rotation, bool own, uint colour)
    {
        var size = ImGui.GetFrameHeight();
        var centre = ImGui.GetCursorScreenPos() + new Vector2(size / 2f);
        ImGui.InvisibleButton(id, new Vector2(size));
        var shown = ImGui.GetColorU32(own ? colour : UiColours.Dim());
        var rim = ImGui.IsItemHovered() || ImGui.IsItemActive() ? ImGui.GetColorU32(ImGuiCol.Text) : shown;
        var list = ImGui.GetWindowDrawList();
        var radius = (size / 2f) - 1.5f;
        list.AddCircle(centre, radius, rim, 0, 1.5f);
        list.AddLine(centre, centre + (Towards(rotation) * radius), shown, 2.5f);
        list.AddCircleFilled(centre, 2f, shown);

        var drag = ImGui.GetMousePos() - centre;
        return ImGui.IsItemActive() && drag.Length() > DeadZone ? MathF.Atan2(drag.X, drag.Y) : null;
    }

    /// <summary>The way a rotation points on screen, seen from above with the ground's south downwards.</summary>
    private static Vector2 Towards(float rotation) => new(MathF.Sin(rotation), MathF.Cos(rotation));
}
#endif
