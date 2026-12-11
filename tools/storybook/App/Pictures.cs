using System.Numerics;
using Dalamud.Bindings.ImGui;
using Storybook.Stories;

namespace Storybook.App;

/// <summary>Writes pictures of the stories, with no window open.</summary>
internal static class Pictures
{
    /// <summary>Frames drawn first, since a window settles its size over a few.</summary>
    private const int Settling = 6;
    private const uint Background = 0x2B3138;
    private static readonly Vector2 Size = new(1000f, 560f);

    /// <summary>Writes a picture of each story whose name contains <paramref name="part"/> into <paramref name="folder"/>.</summary>
    public static void Write(string folder, string part)
    {
        Directory.CreateDirectory(folder);
        ImGui.GetIO().DisplaySize = Size;
        foreach (var (name, make) in AllStories.List)
        {
            if (!name.Contains(part, StringComparison.OrdinalIgnoreCase))
                continue;
            var story = make();
            // A story that opens a popup or moves the mouse mustn't leave either for the next one's picture.
            ImGui.GetIO().AddMousePosEvent(-float.MaxValue, -float.MaxValue);
            for (var frame = 0; frame < Settling; frame++)
            {
                ImGui.NewFrame();
                if (
                    frame == 0
                    && ImGui.IsPopupOpen(string.Empty, ImGuiPopupFlags.AnyPopupId | ImGuiPopupFlags.AnyPopupLevel)
                )
                    ImGuiP.ClosePopupToLevel(0, false);
                story.Draw(Vector2.Zero, Size, 0f);
                ImGui.Render();
            }

            var file = Path.Combine(folder, name.Replace('/', '-').Replace(' ', '-').ToLowerInvariant() + ".png");
            File.WriteAllBytes(file, Raster.Draw(ImGui.GetDrawData(), Size, Background));
            Console.WriteLine(file);
        }
    }
}
