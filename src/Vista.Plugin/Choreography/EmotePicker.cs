#if DEBUG
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;
using Vista.Core.Choreography;
using Vista.Plugin.Ui.Widgets;

namespace Vista.Plugin.Choreography;

/// <summary>Adding to the selected actor: how the next move on the ground goes, and emotes, by a search over all of them or from the ones used last.</summary>
internal sealed class EmotePicker(ChoreographySession choreography)
{
    private const float SearchWidth = 150f;

    private static readonly string[] Gaits = [nameof(Gait.Walk), nameof(Gait.Run)];

    private string search = string.Empty;

    /// <summary>The height it's always drawn at.</summary>
    public static float Height => ImGui.GetFrameHeight();

    /// <summary>Draws the choice of walk or run, the search, and as many of the emotes used last as there's room for.</summary>
    public void Draw()
    {
        using var child = ImRaii.Child("add", new Vector2(0f, Height));
        if (!child)
            return;
        using (ImRaii.Disabled(!choreography.CanEdit))
        {
            if (
                Segments.Draw("gait", (int)choreography.NextGait, Gaits) is { } gait
                && gait != (int)choreography.NextGait
            )
                choreography.ToggleGait();
            Tooltip.OnHover("How the next move goes, and the selected one");
        }

        ImGui.SameLine(0f, ImGui.GetStyle().ItemSpacing.X * 2.5f);
        using var disabled = ImRaii.Disabled(!choreography.CanEdit || choreography.Rows.Selected is null);
        DrawSearch();
        foreach (var emote in choreography.Emotes.Recent)
        {
            ImGui.SameLine();
            var width = ImGui.CalcTextSize(emote.Name).X + (ImGui.GetStyle().FramePadding.X * 2f);
            if (ImGui.GetContentRegionAvail().X < width)
                return;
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
}
#endif
