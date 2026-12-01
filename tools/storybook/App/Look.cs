using System.Numerics;
using System.Runtime.InteropServices;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Storybook.Fakes;

namespace Storybook.App;

/// <summary>ImGui set up to look as it does in the game: Dalamud's fonts, colours and spacing.</summary>
internal static unsafe class Look
{
    /// <summary>How much larger than their size the fonts are baked, so that they're sharp on a dense screen and in pictures.</summary>
    public const float Density = 2f;

    private const string AssetsVariable = "DALAMUD_ASSETS";
    private const string BodyFont = "NotoSansCJKjp-Medium.otf";
    private const string IconFont = "FontAwesome710FreeSolid.otf";

    // Latin, and the arrows, mathematical signs and punctuation the windows use.
    private static readonly ushort[] BodyGlyphs = [0x20, 0xFF, 0x2000, 0x206F, 0x2190, 0x22FF];

    /// <summary>The font texture, one byte a pixel.</summary>
    public static (nint Pixels, int Width, int Height) Atlas { get; private set; }

    /// <summary>Makes the context and bakes the fonts.</summary>
    public static void Start()
    {
        ImGui.SetCurrentContext(ImGui.CreateContext());
        var io = ImGui.GetIO();
        io.Handle->IniFilename = null;
        io.DeltaTime = 1f / 60f;
        io.DisplaySize = new Vector2(1280f, 800f);
        // A list with more vertices than an index can count is drawn in parts.
        io.BackendFlags |= ImGuiBackendFlags.RendererHasVtxOffset;

        var assets =
            Environment.GetEnvironmentVariable(AssetsVariable)
            ?? throw new InvalidOperationException($"{AssetsVariable} isn't set; run it with make storybook");
        Bake(io, Path.Combine(assets, BodyFont), BodyGlyphs);
        UiBuilder.IconFont = Bake(io, Path.Combine(assets, IconFont), IconGlyphs());
        io.Fonts.Build();

        byte* pixels = null;
        int width = 0,
            height = 0,
            perPixel = 0;
        io.Fonts.GetTexDataAsAlpha8(0, &pixels, &width, &height, &perPixel);
        io.Fonts.SetTexID(0, new ImTextureID(1));
        Atlas = ((nint)pixels, width, height);
        Scale(1f);
    }

    /// <summary>Sets the interface's scale, as Dalamud's global scale does.</summary>
    public static void Scale(float scale)
    {
        ImGui.GetIO().FontGlobalScale = scale;
        var style = ImGui.GetStyle();
        ImGui.StyleColorsDark();
        style.WindowPadding = new Vector2(8f, 8f) * scale;
        style.FramePadding = new Vector2(4f, 3f) * scale;
        style.ItemSpacing = new Vector2(8f, 4f) * scale;
        style.ItemInnerSpacing = new Vector2(4f, 4f) * scale;
        style.IndentSpacing = 21f * scale;
        style.ScrollbarSize = 16f * scale;
        style.GrabMinSize = 13f * scale;
        style.WindowRounding = style.FrameRounding = style.PopupRounding = style.GrabRounding = 4f * scale;
        style.WindowBorderSize = 0f;
        Colour(ImGuiCol.WindowBg, 0.06f, 0.06f, 0.06f, 0.93f);
        Colour(ImGuiCol.FrameBg, 0.29f, 0.29f, 0.29f, 0.54f);
        Colour(ImGuiCol.FrameBgHovered, 0.54f, 0.54f, 0.54f, 0.4f);
        Colour(ImGuiCol.TitleBg, 0.022f, 0.022f, 0.022f, 1f);
        Colour(ImGuiCol.TitleBgActive, 0.38f, 0.22f, 0.22f, 1f);
        Colour(ImGuiCol.CheckMark, 0.86f, 0.86f, 0.86f, 1f);
        Colour(ImGuiCol.Button, 0.71f, 0.71f, 0.71f, 0.4f);
        Colour(ImGuiCol.ButtonHovered, 0.47f, 0.47f, 0.47f, 1f);
        Colour(ImGuiCol.Header, 0.59f, 0.59f, 0.59f, 0.31f);
    }

    private static void Colour(ImGuiCol which, float r, float g, float b, float a) =>
        ImGui.GetStyle().Colors[(int)which] = new Vector4(r, g, b, a);

    /// <summary>Adds a font; the glyph ranges have to stay where they are until it's built, so they're never freed.</summary>
    private static ImFontPtr Bake(ImGuiIOPtr io, string file, ushort[] glyphs)
    {
        var ranges = (ushort*)Marshal.AllocHGlobal((glyphs.Length + 1) * sizeof(ushort));
        for (var i = 0; i < glyphs.Length; i++)
            ranges[i] = glyphs[i];
        ranges[glyphs.Length] = 0;
        var config = ImGui.ImFontConfig();
        config.OversampleH = config.OversampleV = 1;
        var font = io.Fonts.AddFontFromFileTTF(file, UiBuilder.DefaultFontSizePx * Density, config, ranges);
        font.Scale = 1f / Density;
        return font;
    }

    /// <summary>The icons the plugin's sources name. The whole font doesn't bake cleanly.</summary>
    private static ushort[] IconGlyphs() =>
        [.. UsedIcons.All.Select(icon => (ushort)icon).Distinct().Order().SelectMany(code => new[] { code, code })];
}
