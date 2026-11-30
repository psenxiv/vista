using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Vista.Core.Display;

namespace Vista.Plugin.Editor;

/// <summary>Draws the masks and framing guides over the game and the track drawings.</summary>
internal sealed class GuideOverlay(Configuration config)
{
    private static readonly Vector2 ShadowOffset = Vector2.One;

    /// <summary>The active frame in absolute screen pixels.</summary>
    public static FrameRect Frame(Configuration config)
    {
        var origin = ImGuiHelpers.MainViewport.Pos;
        var frame = FrameInViewport(config);
        return new FrameRect(origin + frame.Min, origin + frame.Max);
    }

    /// <summary>Draws the guides for this frame. Call from UiBuilder.Draw.</summary>
    public void Draw()
    {
        var viewport = ImGuiHelpers.MainViewport;
        var list = ImGui.GetBackgroundDrawList(viewport);
        var mask = FrameGuides.MaskColour(config.MaskOpacity);
        foreach (var rect in ActiveFrame.Masks(FrameInViewport(config), viewport.Size))
            list.AddRectFilled(viewport.Pos + rect.Min, viewport.Pos + rect.Max, mask);

        var lines = FrameGuides.Lines(
            Frame(config),
            config.Aspect,
            config.ShowThirds,
            config.ShowCrosshair,
            config.ShowSafeArea
        );
        if (config.GuideShadow)
            DrawLines(list, lines, ShadowOffset, EditorColours.GuideShadow);
        DrawLines(list, lines, Vector2.Zero, config.GuideColour);
    }

    private static FrameRect FrameInViewport(Configuration config) =>
        ActiveFrame.Of(config.Aspect, config.FrameRatio, config.FrameBars, ImGuiHelpers.MainViewport.Size);

    private void DrawLines(ImDrawListPtr list, IReadOnlyList<FrameLine> lines, Vector2 offset, uint colour)
    {
        foreach (var line in lines)
            list.AddLine(line.From + offset, line.To + offset, colour, config.GuideThickness);
    }
}
