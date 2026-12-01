using System.Runtime.InteropServices;
using Dalamud.Bindings.ImGui;
using Storybook.Fakes;
using Storybook.Stories;

namespace Storybook.App;

/// <summary>Opens the storybook, or with --shots writes a picture of each story to a folder: --shots FOLDER [part of a name].</summary>
internal static class Program
{
    private const string Shots = "--shots";

    private static void Main(string[] args)
    {
        NativeLibrary.SetDllImportResolver(
            typeof(ImGui).Assembly,
            (name, _, _) =>
                name == "cimgui" ? NativeLibrary.Load(Path.Combine(AppContext.BaseDirectory, "cimgui.so")) : 0
        );
        Look.Start();
        Services.Install();
        if (args is [Shots, var folder, ..])
            Pictures.Write(folder, args.Length > 2 ? args[2] : string.Empty);
        else
            new Book(args.FirstOrDefault()).Run();
    }
}
