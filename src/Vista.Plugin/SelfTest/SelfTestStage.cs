#if DEBUG
using System.Numerics;
using Vista.Core.SelfTest;
using Vista.Core.Session;
using Vista.Plugin.Choreography;
using Vista.Plugin.Game;
using Vista.Plugin.Session;
using Vista.Plugin.Ui.Windows;

namespace Vista.Plugin.SelfTest;

/// <summary>Sets the self-test's stage in GPose: opens its scene, moves it to the lead, and gives its shots and rows to the characters chosen.</summary>
internal sealed class SelfTestStage(
    GameSession game,
    SceneFiles files,
    ChoreographySession choreography,
    TimelineWindow timeline
)
{
    /// <summary>How many frames the Timeline window is given to open.</summary>
    private const int OpenWaitFrames = 120;

    private const string Resource = $"Vista.SelfTest.{SelfTestChecks.SceneName}.json";

    private readonly List<SeenCharacter> seen = [];

    /// <summary>Why the stage couldn't be set, or null.</summary>
    public string? Refusal { get; private set; }

    /// <summary>How many others in the scene's layout a tracking shot could take for the lead, as of the last stage set.</summary>
    public int Namesakes { get; private set; }

    /// <summary>What a run says when Vista won't take <paramref name="part"/>.</summary>
    public static string NotTaken(string part, ActorRefusal? why) =>
        $"Vista can't take the {part}: {why?.Why ?? "they can't be read"}";

    /// <summary>Sets the stage for <paramref name="lead"/> and <paramref name="partner"/>, ending in View, with the Timeline's calls made through <paramref name="act"/>; yields once per frame it waits, and stops at the first refusal.</summary>
    public IEnumerable<int> Set(GposeCharacter lead, GposeCharacter partner, Action<Action> act)
    {
        Refusal = OpenScene() ?? MoveToLead(lead, partner);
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

    /// <summary>Opens the test scene afresh from the copy this build carries. Returns why it was refused, or null.</summary>
    private string? OpenScene()
    {
        using var stream = typeof(SelfTestStage).Assembly.GetManifestResourceStream(Resource);
        if (stream is null)
            return "this build doesn't carry the test scene";
        using var reader = new StreamReader(stream);
        return files.Replace(SelfTestChecks.SceneName, reader.ReadToEnd());
    }

    /// <summary>Moves the scene to where <paramref name="lead"/> is seen to stand and its shots onto them, visiting Edit within this one call. Returns why it was refused, or null.</summary>
    private string? MoveToLead(GposeCharacter lead, GposeCharacter partner)
    {
        if (GposeCharacters.Where(lead, out var refused) is not var (feet, _))
            return NotTaken("lead", refused);
        game.EnterEdit();
        if (game.State.Mode != CameraMode.Editing)
            return "Vista couldn't go to Edit";
        try
        {
            if (SelfTestStaging.Set(game.State, feet, lead.Name, CharacterTable.WorldAt(lead.Index)) is { } refusal)
                return refusal;
        }
        finally
        {
            game.Release("self-test", CameraMode.View);
        }

        CountNamesakes(lead, partner, feet);
        return null;
    }

    private void CountNamesakes(GposeCharacter lead, GposeCharacter partner, Vector3 anchor)
    {
        GposeCharacters.List(seen);
        var characters = seen.ConvertAll(character =>
            (
                character.Actor,
                character.Actor.Name,
                CharacterTable.WorldAt(character.Actor.Index),
                // One whose model isn't drawn has no place where they're seen, only their own.
                character.Drawn
                    ? character.Feet
                    : Plugin.ObjectTable[character.Actor.Index]?.Position ?? anchor
            )
        );
        Namesakes = SelfTestActors.Namesakes(characters, lead, partner, anchor);
        Plugin.Log.Information("[selftest] others a shot could take for the lead: {Count}", Namesakes);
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
