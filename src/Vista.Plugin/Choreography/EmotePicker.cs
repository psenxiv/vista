using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility.Raii;
using Vista.Core.Choreography;
using Vista.Plugin.Ui.Widgets;

namespace Vista.Plugin.Choreography;

/// <summary>Adding to the selected actor: how the next move on the ground goes, and emotes, by a search over all of them.</summary>
internal sealed class EmotePicker(ChoreographySession choreography)
{
    private static readonly string[] Gaits = [nameof(Gait.Walk), nameof(Gait.Run)];

    private static readonly string SeatedIcon = FontAwesomeIcon.Chair.ToIconString();

    private string search = string.Empty;

    /// <summary>Draws the choice of walk or run, and the search filling the rest of the line.</summary>
    public void Draw()
    {
        using (ImRaii.Disabled(!choreography.CanEdit))
        {
            if (Segments.Draw("gait", (int)choreography.NextGait, Gaits) is { } gait)
                choreography.SetGait((Gait)gait);
        }

        ImGui.SameLine();
        using var disabled = ImRaii.Disabled(!choreography.CanAdd);
        DrawSearch();
    }

    /// <summary>The search box and the emotes found, under it; Enter adds the first.</summary>
    private void DrawSearch()
    {
        ImGui.SetNextItemWidth(ImGui.GetContentRegionAvail().X);
        using var combo = ImRaii.Combo("##all-emotes", "Search emotes", ImGuiComboFlags.HeightLarge);
        if (!combo)
            return;
        var entered = SearchBox.Draw(ref search, ImGuiInputTextFlags.EnterReturnsTrue);
        var text = search.Trim();
        var found = choreography.Emotes.Search(text);
        if (found.Count == 0)
            SearchBox.Nothing("No matches");
        if (entered && text.Length > 0 && found.Count > 0)
        {
            choreography.AddEmote(found[0]);
            ImGui.CloseCurrentPopup();
        }

        foreach (var emote in found)
        {
            if (ImGui.Selectable($"{emote.Name}###{emote.Id}"))
                choreography.AddEmote(emote);
            if (emote.HasSeated)
                DrawSeatedMark();
        }
    }

    /// <summary>The chair icon at the right end of the item just drawn, for an emote that has a seated version.</summary>
    private static void DrawSeatedMark()
    {
        var (min, max) = (ImGui.GetItemRectMin(), ImGui.GetItemRectMax());
        var height = ImGui.GetFontSize();
        var size = RowText.SizeAt(UiBuilder.IconFont, height, SeatedIcon);
        var at = new Vector2(
            max.X - size.X - ImGui.GetStyle().ItemInnerSpacing.X,
            min.Y + ((max.Y - min.Y - size.Y) / 2f)
        );
        ImGui.GetWindowDrawList().AddText(UiBuilder.IconFont, height, at, UiColours.Dim(), SeatedIcon);
    }
}
