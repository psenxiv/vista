using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility.Raii;

namespace Vista.Plugin.Ui.Widgets;

/// <summary>The search at the top of a drop-down's list, and the line saying it found nothing.</summary>
internal static class SearchBox
{
    /// <summary>What a list says when nothing matches the search.</summary>
    public const string NoMatches = "No matches";

    /// <summary>Draws the search box and gives what <paramref name="find"/> finds for its text, saying so when that's nothing; true, closing the drop-down, when Enter picks the first of them.</summary>
    public static bool Find<T>(ref string search, Func<string, IReadOnlyList<T>> find, out IReadOnlyList<T> found)
    {
        var entered = Draw(ref search, ImGuiInputTextFlags.EnterReturnsTrue);
        var text = search.Trim();
        found = find(text);
        if (found.Count == 0)
            Nothing(NoMatches);
        if (!entered || text.Length == 0 || found.Count == 0)
            return false;
        ImGui.CloseCurrentPopup();
        return true;
    }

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
