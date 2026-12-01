using System.Numerics;
using System.Runtime.InteropServices;
using Dalamud.Bindings.ImGui;

namespace Storybook.App;

/// <summary>A window on the desktop: it feeds ImGui the mouse and keyboard and shows what it draws.</summary>
internal sealed unsafe class Screen : IDisposable
{
    private readonly nint window;
    private readonly nint renderer;
    private readonly nint font;
    private readonly Dictionary<ImGuiMouseCursor, nint> cursors = [];

    public Screen(string title, int width, int height)
    {
        if (!Sdl.SDL_Init(Sdl.InitVideo))
            throw new InvalidOperationException(Marshal.PtrToStringUTF8(Sdl.SDL_GetError()));
        window = Sdl.SDL_CreateWindow(title, width, height, Sdl.ResizableAndDense);
        renderer = Sdl.SDL_CreateRenderer(window, 0);
        Sdl.SDL_SetRenderVSync(renderer, 1);
        Sdl.SDL_StartTextInput(window);
        font = Texture();
    }

    /// <summary>Takes what the mouse and keyboard did since, giving <paramref name="press"/> each key pressed. False once the window is closed.</summary>
    public bool Read(Action<char, bool> press)
    {
        int width,
            height;
        Sdl.SDL_GetWindowSize(window, &width, &height);
        ImGui.GetIO().DisplaySize = new Vector2(width, height);
        var read = stackalloc byte[SdlEvent.Size];
        while (Sdl.SDL_PollEvent(read))
            if (!SdlEvent.Take(read, ImGui.GetIO(), press))
                return false;
        return true;
    }

    /// <summary>Shows what ImGui drew.</summary>
    public void Show(ImDrawDataPtr data)
    {
        SetCursor(ImGui.GetMouseCursor());
        Sdl.SDL_SetRenderDrawColor(renderer, 0x2B, 0x31, 0x38, 255);
        Sdl.SDL_RenderClear(renderer);
        var density = Sdl.SDL_GetWindowPixelDensity(window);
        for (var i = 0; i < data.CmdListsCount; i++)
            Draw(data.Handle->CmdLists[i], density);
        Sdl.SDL_SetRenderClipRect(renderer, null);
        Sdl.SDL_RenderPresent(renderer);
    }

    public void Dispose() => Sdl.SDL_Quit();

    private void Draw(ImDrawList* list, float density)
    {
        var count = list->VtxBuffer.Size;
        var places = new Vector2[count];
        var uvs = new Vector2[count];
        var colours = new Vector4[count];
        for (var i = 0; i < count; i++)
        {
            var vertex = list->VtxBuffer.Data[i];
            places[i] = vertex.Pos * density;
            uvs[i] = vertex.Uv;
            colours[i] = ImGui.ColorConvertU32ToFloat4(vertex.Col);
        }

        var clip = stackalloc int[4];
        fixed (
            Vector2* place = places,
                uv = uvs
        )
        fixed (Vector4* colour = colours)
            for (var c = 0; c < list->CmdBuffer.Size; c++)
            {
                var command = list->CmdBuffer.Data[c];
                var (from, to) = (
                    Corner(command.ClipRect.X, command.ClipRect.Y),
                    Corner(command.ClipRect.Z, command.ClipRect.W)
                );
                if (command.ElemCount == 0 || to.X <= from.X || to.Y <= from.Y)
                    continue;
                (clip[0], clip[1], clip[2], clip[3]) = (from.X, from.Y, to.X - from.X, to.Y - from.Y);
                Sdl.SDL_SetRenderClipRect(renderer, clip);
                Sdl.SDL_RenderGeometryRaw(
                    renderer,
                    font,
                    (float*)(place + command.VtxOffset),
                    sizeof(Vector2),
                    (float*)(colour + command.VtxOffset),
                    sizeof(Vector4),
                    (float*)(uv + command.VtxOffset),
                    sizeof(Vector2),
                    count - (int)command.VtxOffset,
                    list->IdxBuffer.Data + command.IdxOffset,
                    (int)command.ElemCount,
                    sizeof(ushort)
                );
            }

        (int X, int Y) Corner(float x, float y) => (Math.Max((int)(x * density), 0), Math.Max((int)(y * density), 0));
    }

    private nint Texture()
    {
        var (alpha, width, height) = Look.Atlas;
        var pixels = new uint[width * height];
        for (var i = 0; i < pixels.Length; i++)
            pixels[i] = 0x00FFFFFFu | ((uint)((byte*)alpha)[i] << 24);
        var texture = Sdl.SDL_CreateTexture(renderer, Sdl.Rgba32, 0, width, height);
        fixed (uint* from = pixels)
            Sdl.SDL_UpdateTexture(texture, 0, from, width * sizeof(uint));
        Sdl.SDL_SetTextureBlendMode(texture, Sdl.Blend);
        return texture;
    }

    private void SetCursor(ImGuiMouseCursor cursor)
    {
        // SDL's own numbers for its cursors.
        var kind = cursor switch
        {
            ImGuiMouseCursor.TextInput => 1,
            ImGuiMouseCursor.ResizeNwse => 5,
            ImGuiMouseCursor.ResizeNesw => 6,
            ImGuiMouseCursor.ResizeEw => 7,
            ImGuiMouseCursor.ResizeNs => 8,
            ImGuiMouseCursor.ResizeAll => 9,
            ImGuiMouseCursor.NotAllowed => 10,
            ImGuiMouseCursor.Hand => 11,
            _ => 0,
        };
        if (!cursors.TryGetValue(cursor, out var made))
            cursors[cursor] = made = Sdl.SDL_CreateSystemCursor(kind);
        Sdl.SDL_SetCursor(made);
    }
}
