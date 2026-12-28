using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;

namespace Storybook.Stories;

/// <summary>One piece of the interface in a set state. A new one is made whenever it's chosen or reset.</summary>
internal abstract class Story
{
    /// <summary>What the list shows; the part before a slash groups it.</summary>
    public abstract string Name { get; }

    /// <summary>Frames drawn before its picture is taken, since a window settles its size over a few.</summary>
    public virtual int Settling => 6;

    /// <summary>Draws the story into the space from <paramref name="origin"/>, <paramref name="size"/> big; <paramref name="dt"/> seconds have passed.</summary>
    public abstract void Draw(Vector2 origin, Vector2 size, float dt);

    /// <summary>Acts on a key press, given as the character on the key.</summary>
    public virtual void Press(char key, bool ctrl) { }

    /// <summary>Draws one of the plugin's windows, at <paramref name="size"/> the first time.</summary>
    protected static void ShowWindow(Window window, Vector2 at, Vector2 size)
    {
        window.PreDraw();
        ImGui.SetNextWindowPos(at, ImGuiCond.Appearing);
        // Scaled as Dalamud does.
        var scale = ImGuiHelpers.GlobalScale;
        ImGui.SetNextWindowSize(size * scale, ImGuiCond.Appearing);
        if (window.SizeConstraints is { } limits)
            ImGui.SetNextWindowSizeConstraints(limits.MinimumSize * scale, limits.MaximumSize * scale);
        if (ImGui.Begin(window.WindowName, window.Flags))
            window.Draw();
        ImGui.End();
        window.PostDraw();
    }
}
