using System.Numerics;
using Dalamud;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.ManagedFontAtlas;
using Dalamud.Interface.Utility;
using Vista.Core.Display;
using Vista.Core.Session;

namespace Vista.Plugin.Editor;

/// <summary>Draws the slate's count-in and flashes over everything, Vista's windows included.</summary>
internal sealed class SlateOverlay : IDisposable
{
    private const float DigitsSize = 384f;

    /// <summary>The outline's thickness, as a share of the number's font size.</summary>
    private const float OutlineShare = 0.02f;

    // Only the digits, and the space ImGui builds its tab from: a whole font this size would fill the atlas.
    private static readonly ushort[] DigitRanges = [' ', ' ', '0', '9', 0];

    private static readonly Vector2[] OutlineDirections =
    [
        new(1f, 0f),
        Vector2.Normalize(new(1f, 1f)),
        new(0f, 1f),
        Vector2.Normalize(new(-1f, 1f)),
        new(-1f, 0f),
        Vector2.Normalize(new(-1f, -1f)),
        new(0f, -1f),
        Vector2.Normalize(new(1f, -1f)),
    ];

    private readonly Slate slate;
    private readonly Configuration config;
    private readonly IFontHandle digits;

    public SlateOverlay(Slate slate, Configuration config, IFontAtlas atlas)
    {
        this.slate = slate;
        this.config = config;
        // Not scaled with Dalamud's UI, as the number is sized by the frame.
        digits = atlas.NewDelegateFontHandle(e =>
            e.OnPreBuild(tk =>
                tk.SetFontScaleMode(
                    tk.AddDalamudAssetFont(
                        DalamudAsset.NotoSansCjkMedium,
                        new SafeFontConfig { SizePx = DigitsSize, GlyphRanges = DigitRanges }
                    ),
                    FontScaleMode.SkipHandling
                )
            )
        );
    }

    public void Dispose() => digits.Dispose();

    /// <summary>Draws what the slate shows this frame. Call last from UiBuilder.Draw.</summary>
    public void Draw()
    {
        if (slate.Phase == SlatePhase.None)
            return;
        var viewport = ImGuiHelpers.MainViewport;
        var list = ImGui.GetForegroundDrawList(viewport);
        if (SlateDisplay.Flash(slate.Phase, config.SlateStartColour, config.SlateEndColour) is { } colour)
            list.AddRectFilled(viewport.Pos, viewport.Pos + viewport.Size, colour);
        else
            DrawNumber(list, $"{slate.Count}");
    }

    private void DrawNumber(ImDrawListPtr list, string number)
    {
        // Until the digits are built this pushes nothing, leaving the default font.
        using var pushed = digits.Push();
        var font = ImGui.GetFont();
        var fontSize = font.FontSize;
        var digit = ImGui.FindGlyph(font, '0');
        var width = ImGui.CalcTextSizeA(font, fontSize, float.MaxValue, 0f, number, out _).X;
        var (scale, at) = SlateDisplay.PlaceNumber(GuideOverlay.Frame(config), width, digit.Y0, digit.Y1);

        var size = fontSize * scale;
        foreach (var direction in OutlineDirections)
            list.AddText(font, size, at + (direction * size * OutlineShare), EditorColours.SlateOutline, number);
        list.AddText(font, size, at, EditorColours.SlateNumber, number);
    }
}
