#if DEBUG
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;
using Vista.Plugin.Ui.Widgets;

namespace Vista.Plugin.Choreography;

/// <summary>Giving the selected actor an emote: a search over all of them, and the ones used last as buttons.</summary>
internal sealed class EmotePicker(ChoreographySession choreography)
{
    private const float SearchWidth = 150f;
    private const int Lines = 2;

    private string search = string.Empty;

    /// <summary>The height it's always drawn at.</summary>
    public static float Height => (ImGui.GetFrameHeight() * Lines) + (ImGui.GetStyle().ItemSpacing.Y * (Lines - 1));

    /// <summary>Draws the search and, wrapping after it, the emotes used last.</summary>
    public void Draw()
    {
        using var child = ImRaii.Child("emotes", new Vector2(0f, Height));
        if (!child)
            return;
        using var disabled = ImRaii.Disabled(!choreography.CanEdit || choreography.Rows.Selected is null);
        DrawSearch();
        foreach (var emote in choreography.Emotes.Recent)
        {
            WrapBefore(ImGui.CalcTextSize(emote.Name).X + (ImGui.GetStyle().FramePadding.X * 2f));
            if (ImGui.Button($"{emote.Name}###recent{emote.Id}"))
                choreography.AddEmote(emote);
        }
    }

    /// <summary>The search box and the emotes found, under it; Enter adds the first.</summary>
    private void DrawSearch()
    {
        ImGui.SetNextItemWidth(SearchWidth * ImGuiHelpers.GlobalScale);
        using var combo = ImRaii.Combo("##all-emotes", "Search emotes", ImGuiComboFlags.HeightLarge);
        if (!combo)
            return;
        if (ImGui.IsWindowAppearing())
        {
            search = string.Empty;
            ImGui.SetKeyboardFocusHere();
        }

        ImGui.SetNextItemWidth(-1f);
        var entered = ImGui.InputTextWithHint(
            "##search",
            "Search",
            ref search,
            64,
            ImGuiInputTextFlags.EnterReturnsTrue
        );
        var text = search.Trim();
        var found = choreography.Emotes.Search(text);
        if (found.Count == 0)
            using (ImRaii.PushColor(ImGuiCol.Text, UiColours.Muted()))
                ImGui.TextUnformatted("No matches");
        if (entered && text.Length > 0 && found.Count > 0)
        {
            choreography.AddEmote(found[0]);
            ImGui.CloseCurrentPopup();
        }

        foreach (var emote in found)
            if (ImGui.Selectable($"{emote.Name}###{emote.Id}"))
                choreography.AddEmote(emote);
    }

    /// <summary>Stays on the line for an item <paramref name="width"/> wide when there's room for it.</summary>
    private static void WrapBefore(float width)
    {
        var right = ImGui.GetWindowPos().X + ImGui.GetWindowContentRegionMax().X;
        if (ImGui.GetItemRectMax().X + ImGui.GetStyle().ItemSpacing.X + width <= right)
            ImGui.SameLine();
    }
}
#endif
