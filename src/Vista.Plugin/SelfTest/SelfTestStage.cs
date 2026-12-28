#if DEBUG
using System.Numerics;
using Vista.Core.SelfTest;
using Vista.Core.Session;
using Vista.Plugin.Choreography;
using Vista.Plugin.Game;
using Vista.Plugin.Session;
using Vista.Plugin.Ui.Windows;

namespace Vista.Plugin.SelfTest;

/// <summary>Sets the self-test's stages in GPose: opens its scene, moves it to the lead, and gives its shots and rows to the characters chosen; then opens the camera regression scene over the lead.</summary>
internal sealed class SelfTestStage(
    GameSession game,
    SceneFiles files,
    ChoreographySession choreography,
    TimelineWindow timeline
)
{
    /// <summary>How many frames the Timeline window is given to open.</summary>
    private const int OpenWaitFrames = 120;

    /// <summary>Why the stage couldn't be set, or null.</summary>
    public string? Refusal { get; private set; }

    /// <summary>What a run says when Vista won't take <paramref name="part"/>.</summary>
    public static string NotTaken(string part, ActorRefusal? why) =>
        $"Vista can't take the {part}: {why?.Why ?? "they can't be read"}";

    /// <summary>Sets the stage for <paramref name="lead"/> and <paramref name="partner"/>, ending in View, with the Timeline's calls made through <paramref name="act"/>; yields once per frame it waits, and stops at the first refusal.</summary>
    public IEnumerable<int> Set(GposeCharacter lead, GposeCharacter partner, Action<Action> act)
    {
        Refusal =
            OpenScene(SelfTestChecks.SceneName, SelfTestChecks.SceneName)
            ?? MoveToLead(
                lead,
                CameraMode.View,
                feet => SelfTestStaging.Set(game.State, feet, lead.Name, CharacterTable.WorldAt(lead.Index))
            );
        if (Refusal is not null)
            yield break;

        timeline.IsOpen = true;
        // At least a frame even when it's open already, for the Timeline to read its rows from the new scene.
        var waited = 0;
        do yield return waited;
        while (!choreography.PanelOpen && ++waited < OpenWaitFrames);

        if (choreography.PanelOpen)
            act(() =>
                Refusal =
                    GiveRow(SelfTestChecks.LeadRow, "lead", lead)
                    ?? GiveRow(SelfTestChecks.PartnerRow, "partner", partner)
            );
        else
            Refusal = "the Timeline window didn't open";
    }

    /// <summary>Opens the camera regression scene over <paramref name="lead"/>, ending in Off. Returns why it was refused, or null.</summary>
    public string? SetRegression(GposeCharacter lead) =>
        OpenScene(SelfTestChecks.RegressionName, SelfTestChecks.RegressionFile)
        ?? MoveToLead(lead, CameraMode.Off, feet => SelfTestStaging.SetRegression(game.State, feet));

    /// <summary>What the file called <paramref name="name"/> that this build carries holds, or null when it carries none.</summary>
    public static string? Carried(string name)
    {
        using var stream = typeof(SelfTestStage).Assembly.GetManifestResourceStream($"Vista.SelfTest.{name}.json");
        if (stream is null)
            return null;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    /// <summary>Opens the scene called <paramref name="name"/> afresh from the <paramref name="file"/> this build carries. Returns why it was refused, or null.</summary>
    private string? OpenScene(string name, string file) =>
        Carried(file) is { } json ? files.Replace(name, json) : $"this build doesn't carry {file}";

    /// <summary>Moves the open scene to where <paramref name="lead"/> is seen to stand, as <paramref name="move"/> does it, visiting Edit within this one call and ending in <paramref name="to"/>. Returns why it was refused, or null.</summary>
    private string? MoveToLead(GposeCharacter lead, CameraMode to, Func<Vector3, string?> move)
    {
        if (GposeCharacters.Where(lead, out var refused) is not var (feet, _))
            return NotTaken("lead", refused);
        game.EnterEdit();
        if (game.State.Mode != CameraMode.Editing)
            return "Vista couldn't go to Edit";
        try
        {
            return move(feet);
        }
        finally
        {
            game.Release("self-test", to);
        }
    }

    /// <summary>Gives <paramref name="row"/> to <paramref name="who"/> as the Inspector's list does. Returns why it was refused, or null.</summary>
    private string? GiveRow(int row, string part, GposeCharacter who)
    {
        if (GposeCharacters.Where(who, out var refused) is null)
            return NotTaken(part, refused);
        choreography.Reassign(row, who);
        return choreography.RowOf(who) == row ? null : $"the Timeline didn't give the {part} their row";
    }
}
#endif
