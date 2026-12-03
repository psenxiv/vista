using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;
using Dalamud.Interface.Windowing;

namespace Vista.Plugin.Ui.Widgets;

/// <summary>The sizes Vista's windows share, right-aligning items, and placing and sizing windows.</summary>
internal static class Layout
{
    /// <summary>The item spacing Vista's windows draw with.</summary>
    public static readonly Vector2 Spacing = new(8f, 7f);

    /// <summary>A number field's width.</summary>
    public const float FieldWidth = 70f;

    /// <summary>A dialog's width: its character list, name field and full-width button.</summary>
    public const float DialogWidth = 260f;

    /// <summary>The width of an item that holds <paramref name="text"/> with twice the frame padding either side.</summary>
    public static float Holding(string text) => ImGui.CalcTextSize(text).X + (ImGui.GetStyle().FramePadding.X * 4f);

    /// <summary>A button wide enough for <paramref name="label"/> with padding, and at least <paramref name="least"/> wide; true when pressed.</summary>
    public static bool TextButton(string label, float least = 0f) =>
        ImGui.Button(label, new Vector2(MathF.Max(least, Holding(label)), 0f));

    /// <summary><paramref name="pixels"/> at Dalamud's scale.</summary>
    public static float Scaled(float pixels) => pixels * ImGuiHelpers.GlobalScale;

    /// <summary>Moves the cursor so an item of <paramref name="width"/> ends at the right edge.</summary>
    public static void RightAlign(float width) =>
        ImGui.SetCursorPosX(ImGui.GetCursorPosX() + MathF.Max(0f, ImGui.GetContentRegionAvail().X - width));

    /// <summary>Moves the cursor down so content <paramref name="height"/> tall sits centred in the space left in the window or child.</summary>
    public static void CentreRemaining(float height)
    {
        var slack = ImGui.GetContentRegionAvail().Y - height;
        if (slack > 0f)
            ImGui.SetCursorPosY(ImGui.GetCursorPosY() + (slack / 2f));
    }

    /// <summary>Draws <paramref name="text"/> in <paramref name="colour"/>, centred across and down the space left in the window or child.</summary>
    public static void CentredText(string text, uint colour)
    {
        var size = ImGui.CalcTextSize(text);
        CentreRemaining(size.Y);
        ImGui.SetCursorPosX(ImGui.GetCursorPosX() + MathF.Max(0f, (ImGui.GetContentRegionAvail().X - size.X) / 2f));
        using (ImRaii.PushColor(ImGuiCol.Text, colour))
            ImGui.TextUnformatted(text);
    }

    /// <summary>Pads below the item just drawn to match the window's top padding.</summary>
    public static void PadLikeWindowTop() =>
        ImGui.Dummy(new Vector2(0f, MathF.Max(0f, ImGui.GetStyle().WindowPadding.Y - ImGui.GetStyle().ItemSpacing.Y)));

    /// <summary>Centres the next window on the screen as it appears; call from its PreDraw.</summary>
    public static void CentreOnAppearing() =>
        ImGui.SetNextWindowPos(ImGui.GetMainViewport().GetCenter(), ImGuiCond.Appearing, new Vector2(0.5f, 0.5f));

    /// <summary>A window's size limits: at least <paramref name="minimum"/>, with no maximum.</summary>
    public static WindowSizeConstraints AtLeast(Vector2 minimum) =>
        new() { MinimumSize = minimum, MaximumSize = new Vector2(float.MaxValue, float.MaxValue) };
}
