using System.Runtime.InteropServices;
using Dalamud.Bindings.ImGui;

namespace Storybook.App;

/// <summary>Reads SDL's events, by their fields' places in SDL_events.h.</summary>
internal static unsafe class SdlEvent
{
    /// <summary>The size of any event, in bytes.</summary>
    public const int Size = 128;

    private const uint Quit = 0x100;
    private const uint KeyDown = 0x300;
    private const uint KeyUp = 0x301;
    private const uint TextInput = 0x303;
    private const uint MouseMotion = 0x400;
    private const uint MouseDown = 0x401;
    private const uint MouseUp = 0x402;
    private const uint MouseWheel = 0x403;

    private const ushort Shift = 0x0003;
    private const ushort Alt = 0x0300;

    // Command counts as Ctrl, as a Mac's user would press it.
    private const ushort CtrlOrCommand = 0x00C0 | 0x0C00;

    private static readonly Dictionary<uint, ImGuiKey> Keys = new()
    {
        [8] = ImGuiKey.Backspace,
        [9] = ImGuiKey.Tab,
        [13] = ImGuiKey.Enter,
        [27] = ImGuiKey.Escape,
        [127] = ImGuiKey.Delete,
        ['a'] = ImGuiKey.A,
        ['c'] = ImGuiKey.C,
        ['v'] = ImGuiKey.V,
        ['x'] = ImGuiKey.X,
        [0x4000004F] = ImGuiKey.RightArrow,
        [0x40000050] = ImGuiKey.LeftArrow,
        [0x40000051] = ImGuiKey.DownArrow,
        [0x40000052] = ImGuiKey.UpArrow,
    };

    /// <summary>Gives ImGui an event, and <paramref name="press"/> a key pressed. False when it asks to close.</summary>
    public static bool Take(byte* read, ImGuiIOPtr io, Action<char, bool> press)
    {
        switch (*(uint*)read)
        {
            case Quit:
                return false;
            case MouseMotion:
                io.AddMousePosEvent(*(float*)(read + 28), *(float*)(read + 32));
                break;
            case MouseDown or MouseUp:
                io.AddMousePosEvent(*(float*)(read + 28), *(float*)(read + 32));
                io.AddMouseButtonEvent(
                    read[24] switch
                    {
                        1 => 0,
                        3 => 1,
                        _ => 2,
                    },
                    read[25] != 0
                );
                break;
            case MouseWheel:
                io.AddMouseWheelEvent(*(float*)(read + 24), *(float*)(read + 28));
                break;
            case TextInput:
                foreach (var typed in Marshal.PtrToStringUTF8(*(nint*)(read + 24)) ?? string.Empty)
                    io.AddInputCharacter(typed);
                break;
            case KeyDown or KeyUp:
                TakeKey(read, io, press);
                break;
        }

        return true;
    }

    private static void TakeKey(byte* read, ImGuiIOPtr io, Action<char, bool> press)
    {
        var key = *(uint*)(read + 28);
        var held = *(ushort*)(read + 32);
        var (down, again) = (read[36] != 0, read[37] != 0);
        var ctrl = (held & CtrlOrCommand) != 0;
        io.AddKeyEvent(ImGuiKey.ModCtrl, ctrl);
        io.AddKeyEvent(ImGuiKey.ModShift, (held & Shift) != 0);
        io.AddKeyEvent(ImGuiKey.ModAlt, (held & Alt) != 0);
        if (Keys.TryGetValue(key, out var known))
            io.AddKeyEvent(known, down);
        if (down && !again && key < 128)
            press((char)key, ctrl);
    }
}
