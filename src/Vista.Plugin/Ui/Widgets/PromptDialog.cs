using System.Numerics;
using Dalamud.Bindings.ImGui;
using Vista.Core.Input;
using Vista.Plugin.Game;

namespace Vista.Plugin.Ui.Widgets;

/// <summary>What NamePrompt and DeleteConfirm share: beginning a modal, its button width, reading Cancel, and whether one is open.</summary>
internal static class PromptDialog
{
    /// <summary>The width of a prompt's two buttons.</summary>
    public const float ButtonWidth = 127f;

    private static readonly PressEdge Escape = new();
    private static int drawnFrame = -1;
    private static bool escapePressed;

    /// <summary>True when the last frame drawn had a prompt open.</summary>
    public static bool IsOpen => drawnFrame == ImGui.GetFrameCount();

    /// <summary>Begins prompt <paramref name="popup"/>; true while it's open and has something to ask, otherwise it closes.</summary>
    public static bool Begin(string popup, bool asking)
    {
        if (!ImGui.BeginPopupModal(popup, ImGuiWindowFlags.AlwaysAutoResize))
            return false;
        if (asking)
        {
            ReadEscape();
            return true;
        }

        ImGui.CloseCurrentPopup();
        ImGui.EndPopup();
        return false;
    }

    /// <summary>A prompt's Cancel button; true when it or Escape is pressed.</summary>
    public static bool Cancelled() => ImGui.Button("Cancel", new Vector2(ButtonWidth, 0f)) || escapePressed;

    /// <summary>Reads Escape's physical key, as ImGui only has it while a text field does; one already down as the prompt opens is ignored.</summary>
    private static void ReadEscape()
    {
        var frame = ImGui.GetFrameCount();
        escapePressed = Escape.Read(
            PhysicalKeys.IsDown(HotkeyKeys.Virtual(Key.Escape)),
            listening: drawnFrame == frame - 1
        );
        // PhysicalKeys reads nothing while the game's window is inactive, but a field in a window outside it still gets the key.
        escapePressed |= ImGui.IsKeyPressed(ImGuiKey.Escape, repeat: false);
        drawnFrame = frame;
    }
}
