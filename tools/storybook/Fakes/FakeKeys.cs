using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Keys;

namespace Vista.Plugin.Game;

/// <summary>Stands in for the keyboard as the game's window has it: no key is ever down.</summary>
internal static class PhysicalKeys
{
    public static bool IsDown(VirtualKey key) => false;

    public static void Hide(VirtualKey key) { }

    public static bool IsTyping() => ImGui.GetIO().WantTextInput;
}
