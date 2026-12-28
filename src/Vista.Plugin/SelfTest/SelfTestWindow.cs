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

/// <summary>The Self-test window: who plays the lead and the partner, Run or Stop, a light for each thing a run needs, and the last run's lines.</summary>
internal sealed class SelfTestWindow : Window
{
    private const float ButtonWidth = 90f;
    private const float LightRadius = 5f;

    private readonly SelfTestRunner runner;
    private readonly List<SeenCharacter> seen = [];

    // As they were when the run started, while one is going.
    private IReadOnlyList<SelfTestPrerequisite> prerequisites = [];

    public SelfTestWindow(SelfTestRunner runner)
        : base("Self-test###vista-self-test", ImGuiWindowFlags.NoCollapse)
    {
        this.runner = runner;
        RespectCloseHotkey = false;
        SizeCondition = ImGuiCond.FirstUseEver;
        Size = new Vector2(860f, 540f);
        SizeConstraints = Layout.AtLeast(new Vector2(320f, 260f));
    }

    /// <summary>Who's chosen to play the lead, or null.</summary>
    public GposeCharacter? Lead { get; set; }

    /// <summary>Who's chosen to play the partner, or null.</summary>
    public GposeCharacter? Partner { get; set; }

    public override void Draw()
    {
        using var style = WindowStyle.Push();
        GposeCharacters.List(seen);
        var characters = seen.ConvertAll(character => character.Actor);
        Lead = SelfTestActors.Lead(characters, Lead, IsPlayer);
        Partner = SelfTestActors.Partner(characters, Partner, Lead);

        using (ImRaii.Disabled(!Plugin.ClientState.IsGPosing || runner.Running))
        {
            var labels = MathF.Max(ImGui.CalcTextSize("Lead").X, ImGui.CalcTextSize("Partner").X);
            var fields = ImGui.GetCursorPosX() + labels + ImGui.GetStyle().ItemSpacing.X;
            if (Pick("Lead", characters, Lead, fields) is { } lead)
                Lead = lead;
            if (Pick("Partner", characters.Where(character => !character.Equals(Lead)), Partner, fields) is { } partner)
                Partner = partner;
        }

        if (!runner.Running)
            prerequisites = runner.Prerequisites(Lead, Partner);
        DrawButton();
        foreach (var prerequisite in prerequisites)
            DrawLight(prerequisite);
        DrawLines();
    }

    private void DrawButton()
    {
        if (runner.Running)
        {
            if (Layout.TextButton("Stop", Layout.Scaled(ButtonWidth)))
                runner.Stop();
            return;
        }

        using var disabled = ImRaii.Disabled(!SelfTestPrerequisites.AllMet(prerequisites));
        if (Layout.TextButton("Run", Layout.Scaled(ButtonWidth)))
            runner.Start(Lead, Partner);
    }

    /// <summary>A green or red dot with its label after the item just drawn, or on a new line when there's no room; pointing at a red one says what to do.</summary>
    private static void DrawLight(SelfTestPrerequisite prerequisite)
    {
        var radius = Layout.Scaled(LightRadius);
        var gap = ImGui.GetStyle().ItemInnerSpacing.X;
        ImGui.SameLine();
        if (ImGui.GetContentRegionAvail().X < (2f * radius) + gap + ImGui.CalcTextSize(prerequisite.Label).X)
            ImGui.NewLine();
        using (ImRaii.Group())
        {
            var height = ImGui.GetFrameHeight();
            var centre = ImGui.GetCursorScreenPos() + new Vector2(radius, height / 2f);
            ImGui
                .GetWindowDrawList()
                .AddCircleFilled(centre, radius, ImGui.GetColorU32(prerequisite.Met ? UiColours.Green : UiColours.Red));
            ImGui.Dummy(new Vector2(2f * radius, height));
            ImGui.SameLine(0f, gap);
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted(prerequisite.Label);
        }

        if (!prerequisite.Met)
            Tooltip.OnHover(prerequisite.WhenUnmet);
    }

    /// <summary>A labelled list of <paramref name="characters"/> with <paramref name="chosen"/> shown. Returns the one just picked, or null.</summary>
    private static GposeCharacter? Pick(
        string label,
        IEnumerable<GposeCharacter> characters,
        GposeCharacter? chosen,
        float fields
    )
    {
        using var combo = List(label, chosen?.Listed ?? ActionInspector.SelectCharacter, fields);
        if (!combo)
            return null;
        GposeCharacter? picked = null;
        foreach (var character in characters)
            if (ImGui.Selectable(character.Listed, character.Equals(chosen)))
                picked = character;
        return picked;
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
        using var child = ImRaii.Child("lines", Vector2.Zero, false, ImGuiWindowFlags.HorizontalScrollbar);
        if (!child)
            return;
        // A multi-line field neither wraps nor has a scrollbar along it, so it's as large as its text and the child scrolls it.
        var size = Vector2.Max(
            ImGui.CalcTextSize(text) + (2f * ImGui.GetStyle().FramePadding),
            ImGui.GetContentRegionAvail()
        );
        // The field takes itself to be wider than its frame by its padding, and would use a sideways wheel to scroll by that.
        ImGui.SetNextWindowContentSize(new Vector2(1f, 0f));
        ImGui.InputTextMultiline("##lines", ref text, length, size, ImGuiInputTextFlags.ReadOnly);
    }

    /// <summary>True for a copy of the user's own character, by name and home world.</summary>
    private static bool IsPlayer(GposeCharacter character) =>
        Plugin.ObjectTable.LocalPlayer is { } player
        && character.Kind == player.ObjectKind
        && character.WorldId == player.HomeWorld.RowId
        && character.Name == player.Name.TextValue;
}
#endif
