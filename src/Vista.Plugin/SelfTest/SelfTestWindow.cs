#if DEBUG
using System.Numerics;
using System.Text;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility.Raii;
using Dalamud.Interface.Windowing;
using Vista.Core.SelfTest;
using Vista.Plugin.Choreography;
using Vista.Plugin.Ui.Widgets;

namespace Vista.Plugin.SelfTest;

/// <summary>The Self-test window: who plays the lead and the partner, Run or Stop, and the last run's lines.</summary>
internal sealed class SelfTestWindow : Window
{
    private const string NoPartner = "None";
    private const float ButtonWidth = 90f;

    private readonly SelfTestRunner runner;
    private readonly List<SeenCharacter> seen = [];

    // Kept while they're away, so someone who comes back plays their part again.
    private GposeCharacter? chosenLead;
    private GposeCharacter? chosenPartner;

    public SelfTestWindow(SelfTestRunner runner)
        : base("Self-test###vista-self-test", ImGuiWindowFlags.NoCollapse)
    {
        this.runner = runner;
        RespectCloseHotkey = false;
        SizeCondition = ImGuiCond.FirstUseEver;
        Size = new Vector2(620f, 540f);
        SizeConstraints = Layout.AtLeast(new Vector2(320f, 260f));
    }

    public override void Draw()
    {
        using var style = WindowStyle.Push();
        GposeCharacters.List(seen);
        var characters = seen.ConvertAll(character => character.Actor);
        var lead = SelfTestActors.Lead(characters, chosenLead, IsPlayer);
        var partner = SelfTestActors.Partner(characters, chosenPartner, lead);

        using (ImRaii.Disabled(!Plugin.ClientState.IsGPosing || runner.Running))
        {
            var labels = MathF.Max(ImGui.CalcTextSize("Lead").X, ImGui.CalcTextSize("Partner").X);
            var fields = ImGui.GetCursorPosX() + labels + ImGui.GetStyle().ItemSpacing.X;
            DrawLead(characters, lead, fields);
            DrawPartner(characters, lead, partner, fields);
        }

        if (runner.Running)
        {
            if (Layout.TextButton("Stop", Layout.Scaled(ButtonWidth)))
                runner.Stop();
        }
        else if (Layout.TextButton("Run", Layout.Scaled(ButtonWidth)))
        {
            runner.Start(lead, partner);
        }

        DrawLines();
    }

    private void DrawLead(List<GposeCharacter> characters, GposeCharacter? lead, float fields)
    {
        using var combo = List("Lead", lead?.Listed ?? ActionInspector.SelectCharacter, fields);
        if (!combo)
            return;
        foreach (var character in characters)
            if (ImGui.Selectable(character.Listed, character.Equals(lead)))
                chosenLead = character;
    }

    private void DrawPartner(
        List<GposeCharacter> characters,
        GposeCharacter? lead,
        GposeCharacter? partner,
        float fields
    )
    {
        using var combo = List("Partner", partner?.Listed ?? NoPartner, fields);
        if (!combo)
            return;
        if (ImGui.Selectable(NoPartner, partner is null))
            chosenPartner = null;
        foreach (var character in characters)
            if (!character.Equals(lead) && ImGui.Selectable(character.Listed, character.Equals(partner)))
                chosenPartner = character;
    }

    /// <summary>A labelled drop-down across the window, its field starting at <paramref name="fields"/>.</summary>
    private static ImRaii.ComboDisposable List(string label, string shown, float fields)
    {
        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted(label);
        ImGui.SameLine(fields);
        ImGui.SetNextItemWidth(-1f);
        return ImRaii.Combo($"##{label}", shown);
    }

    /// <summary>The runner's lines in the rest of the window, as text that can be selected and copied but not changed.</summary>
    private void DrawLines()
    {
        var text = string.Join('\n', runner.Lines);
        // The length is in bytes, and the default would cut a run's lines short.
        var length = Encoding.UTF8.GetByteCount(text);
        ImGui.InputTextMultiline("##lines", ref text, length, new Vector2(-1f, -1f), ImGuiInputTextFlags.ReadOnly);
    }

    /// <summary>True for a copy of the user's own character, by name and home world.</summary>
    private static bool IsPlayer(GposeCharacter character) =>
        Plugin.ObjectTable.LocalPlayer is { } player
        && character.Kind == player.ObjectKind
        && character.WorldId == player.HomeWorld.RowId
        && character.Name == player.Name.TextValue;
}
#endif
