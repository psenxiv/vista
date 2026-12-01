using System.Reflection;
using System.Runtime.InteropServices;

namespace Storybook.App;

/// <summary>The calls of SDL 3 the screen uses.</summary>
internal static unsafe partial class Sdl
{
    public const uint InitVideo = 0x20;
    public const ulong ResizableAndDense = 0x2020;
    public const uint Rgba32 = 0x16762004;
    public const uint Blend = 1;

    private const string Library = "SDL3";

    // Where Homebrew puts it, on either kind of Mac.
    private static readonly string[] Places = ["/opt/homebrew/lib/libSDL3.dylib", "/usr/local/lib/libSDL3.dylib"];

    static Sdl() =>
        NativeLibrary.SetDllImportResolver(
            Assembly.GetExecutingAssembly(),
            (name, _, _) =>
                name == Library && Places.FirstOrDefault(File.Exists) is { } place ? NativeLibrary.Load(place) : 0
        );

    [LibraryImport(Library)]
    [return: MarshalAs(UnmanagedType.U1)]
    public static partial bool SDL_Init(uint flags);

    [LibraryImport(Library)]
    public static partial void SDL_Quit();

    [LibraryImport(Library)]
    public static partial nint SDL_GetError();

    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf8)]
    public static partial nint SDL_CreateWindow(string title, int width, int height, ulong flags);

    [LibraryImport(Library)]
    public static partial nint SDL_CreateRenderer(nint window, nint name);

    [LibraryImport(Library)]
    public static partial byte SDL_SetRenderVSync(nint renderer, int interval);

    [LibraryImport(Library)]
    public static partial float SDL_GetWindowPixelDensity(nint window);

    [LibraryImport(Library)]
    public static partial byte SDL_GetWindowSize(nint window, int* width, int* height);

    [LibraryImport(Library)]
    public static partial nint SDL_CreateTexture(nint renderer, uint format, int access, int width, int height);

    [LibraryImport(Library)]
    public static partial byte SDL_UpdateTexture(nint texture, nint area, void* pixels, int pitch);

    [LibraryImport(Library)]
    public static partial byte SDL_SetTextureBlendMode(nint texture, uint mode);

    [LibraryImport(Library)]
    [return: MarshalAs(UnmanagedType.U1)]
    public static partial bool SDL_PollEvent(byte* read);

    [LibraryImport(Library)]
    public static partial byte SDL_StartTextInput(nint window);

    [LibraryImport(Library)]
    public static partial byte SDL_SetRenderDrawColor(nint renderer, byte r, byte g, byte b, byte a);

    [LibraryImport(Library)]
    public static partial byte SDL_RenderClear(nint renderer);

    [LibraryImport(Library)]
    public static partial byte SDL_RenderPresent(nint renderer);

    [LibraryImport(Library)]
    public static partial byte SDL_SetRenderClipRect(nint renderer, int* area);

    [LibraryImport(Library)]
    public static partial byte SDL_RenderGeometryRaw(
        nint renderer,
        nint texture,
        float* xy,
        int xyStride,
        float* colour,
        int colourStride,
        float* uv,
        int uvStride,
        int vertices,
        void* indices,
        int count,
        int indexSize
    );

    [LibraryImport(Library)]
    public static partial nint SDL_CreateSystemCursor(int kind);

    [LibraryImport(Library)]
    public static partial byte SDL_SetCursor(nint cursor);
}
