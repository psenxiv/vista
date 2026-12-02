using Vista.Core.Scenes;

namespace Vista.Core.Choreography;

/// <summary>The scene's choreographies, relative to its anchor, which is selected, and the selected row and action, as one undo step restores them.</summary>
public sealed record ChoreographyStep(
    IReadOnlyList<SceneChoreography> Choreographies,
    Guid Selected,
    int? Row,
    int? ActionIndex
)
{
    /// <summary>The scene's choreographies with the selected one's actors taken from <paramref name="rows"/>, which are in the world.</summary>
    public static ChoreographyStep Of(Scene scene, ChoreographySnapshot rows) =>
        new(
            ChoreographyPlaces.WithActors(scene, rows.Actors).Choreographies,
            scene.SelectedChoreographyId,
            rows.Row,
            rows.ActionIndex
        );

    /// <summary>The rows <paramref name="scene"/>'s selected choreography puts in the world, with this step's row and action selected.</summary>
    public ChoreographySnapshot RowsIn(Scene scene) => new(ChoreographyPlaces.Entries(scene), Row, ActionIndex);

    /// <summary>True when both have the same choreographies, names and actors, and the same one selected, whatever their playlists or the selected row.</summary>
    public bool SameAs(ChoreographyStep other) =>
        Selected == other.Selected
        && Choreographies.Count == other.Choreographies.Count
        && Choreographies.Zip(other.Choreographies).All(p => Same(p.First, p.Second));

    private static bool Same(SceneChoreography a, SceneChoreography b) =>
        a.Id == b.Id
        && a.Name == b.Name
        && a.Actors.Count == b.Actors.Count
        && a.Actors.Zip(b.Actors).All(p => p.First.SameActions(p.Second));
}
