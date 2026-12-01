using System.Diagnostics;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Storybook.Fakes;
using Storybook.Stories;

namespace Storybook.App;

/// <summary>The app: a list of the stories at the left, with a few knobs, and the chosen one beside it.</summary>
internal sealed class Book(string? first)
{
    private const float ListWidth = 230f;
    private const float LongestFrame = 0.1f;

    private Story story = Make(first);
    private float scale = 1f;

    /// <summary>Runs until the window is closed.</summary>
    public void Run()
    {
        using var screen = new Screen("Vista storybook", 1280, 860);
        var clock = Stopwatch.StartNew();
        while (screen.Read(Press))
        {
            var dt = Math.Clamp((float)clock.Elapsed.TotalSeconds, 1e-4f, LongestFrame);
            clock.Restart();
            ImGui.GetIO().DeltaTime = dt;
            ImGui.NewFrame();
            DrawList();
            var size = ImGui.GetIO().DisplaySize;
            Guarded(() => story.Draw(new Vector2(ListWidth, 0f), size with { X = size.X - ListWidth }, dt));
            ImGui.Render();
            screen.Show(ImGui.GetDrawData());
        }
    }

    /// <summary>The story whose name is or contains <paramref name="name"/>, or the first.</summary>
    private static Story Make(string? name)
    {
        var found = AllStories.List.Where(s =>
            s.Name.Contains(name ?? string.Empty, StringComparison.OrdinalIgnoreCase)
        );
        return found.Append(AllStories.List[0]).First().Make();
    }

    private void Press(char key, bool ctrl)
    {
        if (!ImGui.GetIO().WantTextInput)
            Guarded(() => story.Press(key, ctrl));
    }

    private void DrawList()
    {
        const ImGuiWindowFlags Flags =
            ImGuiWindowFlags.NoMove | ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoCollapse;
        ImGui.SetNextWindowPos(Vector2.Zero);
        ImGui.SetNextWindowSize(new Vector2(ListWidth, ImGui.GetIO().DisplaySize.Y));
        ImGui.Begin("Stories", Flags);
        if (ImGui.Button("Reset"))
            story = Make(story.Name);
        ImGui.SameLine();
        var inGpose = Services.InGpose;
        if (ImGui.Checkbox("In GPose", ref inGpose))
            Services.InGpose = inGpose;
        ImGui.SetNextItemWidth(-60f);
        if (ImGui.SliderFloat("Scale", ref scale, 0.25f, 2f, "%.2f"))
            Look.Scale(scale);
        ImGui.Separator();
        foreach (var (name, make) in AllStories.List)
            if (ImGui.Selectable(name, name == story.Name))
                story = make();
        ImGui.End();
    }

    /// <summary>Runs <paramref name="action"/>, reporting a fault rather than closing the app, so that an edit can fix it.</summary>
    private static void Guarded(Action action)
    {
        try
        {
            action();
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex);
        }
    }
}
