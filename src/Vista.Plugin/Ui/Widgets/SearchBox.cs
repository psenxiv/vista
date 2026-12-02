using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility.Raii;

namespace Vista.Plugin.Ui.Widgets;

/// <summary>The search at the top of a drop-down's list, and the line saying it found nothing.</summary>
internal static class SearchBox
{
    /// <summary>Draws the search box across the drop-down, emptied and focused as it opens; true when <paramref name="flags"/> make it report Enter and it's pressed.</summary>
    public static bool Draw(ref string search, ImGuiInputTextFlags flags = ImGuiInputTextFlags.None)
    {
        if (ImGui.IsWindowAppearing())
        {
            search = string.Empty;
            ImGui.SetKeyboardFocusHere();
        }

        ImGui.SetNextItemWidth(-1f);
        return ImGui.InputTextWithHint("##search", "Search", ref search, 64, flags);
    }

    /// <summary>A muted line saying the search found nothing.</summary>
    public static void Nothing(string text)
    {
        using (ImRaii.PushColor(ImGuiCol.Text, UiColours.Muted()))
            ImGui.TextUnformatted(text);
    }
}
