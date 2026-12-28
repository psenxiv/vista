#if DEBUG
using Vista.Core.SelfTest;
using Vista.Core.Session;
using Vista.Plugin.Choreography;
using Vista.Plugin.Game;
using Vista.Plugin.Session;
using Vista.Plugin.Ui.Windows;

namespace Vista.Plugin.SelfTest;

/// <summary>Sets the self-test's stage in GPose: opens its scene, moves it to the lead, and gives its shots and rows to the characters chosen; then selects the camera regression cases.</summary>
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
        Refusal = OpenScene() ?? MoveToLead(lead);
        if (Refusal is not null)
            yield break;

        timeline.IsOpen = true;
        // At least a frame even when it's open already, for the Timeline to read its rows from the new scene.
        var waited = 0;
        do yield return waited;
        while (!choreography.PanelOpen && ++waited < OpenWaitFrames);

        Refusal = RunSteps.NotOpen(choreography);
        if (Refusal is null)
            act(() =>
                Refusal =
                    GiveRow(SelfTestChecks.LeadRow, "lead", lead)
                    ?? GiveRow(SelfTestChecks.PartnerRow, "partner", partner)
            );
    }

    /// <summary>Selects the open scene's empty timeline, and with it the camera regression cases' playlist, ending in Off, with the Timeline's call made through <paramref name="act"/>. Returns why it was refused, or null.</summary>
    public string? SelectCases(Action<Action> act) =>
        InEdit(
            CameraMode.Off,
            () =>
            {
                string? refusal = null;
                act(() => refusal = choreography.SelectChoreography(SelfTestChecks.RegressionTimeline));
                return refusal;
            }
        );

    /// <summary>What the file called <paramref name="name"/> that this build carries holds, or null when it carries none.</summary>
    public static string? Carried(string name)
    {
        using var stream = typeof(SelfTestStage).Assembly.GetManifestResourceStream($"Vista.SelfTest.{name}.json");
        if (stream is null)
            return null;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    /// <summary>Opens the test scene afresh from the file this build carries. Returns why it was refused, or null.</summary>
    private string? OpenScene() =>
        Carried(SelfTestChecks.SceneName) is { } json
            ? files.Replace(SelfTestChecks.SceneName, json)
            : $"this build doesn't carry {SelfTestChecks.SceneName}";

    /// <summary>Moves the open scene to where <paramref name="lead"/> is seen to stand and puts its shots on them, ending in View. Returns why it was refused, or null.</summary>
    private string? MoveToLead(GposeCharacter lead) =>
        GposeCharacters.Where(lead, out var refused) is var (feet, _)
            ? InEdit(
                CameraMode.View,
                () => SelfTestStaging.Set(game.State, feet, lead.Name, CharacterTable.WorldAt(lead.Index))
            )
            : NotTaken("lead", refused);

    /// <summary>Makes <paramref name="change"/>, visiting Edit within this one call and ending in <paramref name="to"/>. Returns why it was refused, or null.</summary>
    private string? InEdit(CameraMode to, Func<string?> change)
    {
        game.EnterEdit();
        if (game.State.Mode != CameraMode.Editing)
            return "Vista couldn't go to Edit";
        try
        {
            return change();
        }
        finally
        {
            game.Release(SelfTestRunner.Reason, to);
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
