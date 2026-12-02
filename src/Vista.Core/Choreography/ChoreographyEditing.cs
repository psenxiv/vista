using System.Diagnostics.CodeAnalysis;
using Vista.Core.Editing;
using Vista.Core.Scenes;

namespace Vista.Core.Choreography;

/// <summary>Edits a scene's choreographies: create, rename, duplicate, delete and select one, and make it follow the selected playlist.</summary>
public static class ChoreographyEditing
{
    private const string Stem = "Timeline";

    /// <summary>The name of a new scene's choreography.</summary>
    public const string FirstName = $"{Stem} 1";

    /// <summary>Why a choreography name can't be used: another choreography has it.</summary>
    public const string NameTaken = "A timeline with that name exists.";

    /// <summary>Why a choreography Id can't be used: no choreography has it.</summary>
    public const string NoSuchChoreography = "There is no such timeline.";

    /// <summary>Why a choreography can't be deleted: it is the only one.</summary>
    public const string LastChoreography = "The last timeline can't be deleted.";

    /// <summary>The id of a new scene's choreography.</summary>
    public static readonly Guid FirstId = new("c40f7a52-6b1e-4d3a-9e58-2f0b8d71a6c3");

    /// <summary>A new scene's choreographies: one empty choreography named <see cref="FirstName"/>.</summary>
    public static IReadOnlyList<SceneChoreography> FirstList { get; } = [new(FirstId, FirstName, null, [])];

    /// <summary>The selected choreography, which the Timeline shows and edits.</summary>
    public static SceneChoreography Selected(Scene scene) =>
        scene.Choreographies.First(c => c.Id == scene.SelectedChoreographyId);

    /// <summary>The choreography <paramref name="id"/>, refusing an unknown one.</summary>
    public static SceneChoreography Get(Scene scene, Guid id) =>
        TryGet(scene, id, out var choreography) ? choreography : throw new ArgumentException(NoSuchChoreography);

    /// <summary>Finds choreography <paramref name="id"/>; false when the scene has none with it.</summary>
    public static bool TryGet(Scene scene, Guid id, [NotNullWhen(true)] out SceneChoreography? choreography)
    {
        choreography = scene.Choreographies.FirstOrDefault(c => c.Id == id);
        return choreography is not null;
    }

    /// <summary>Why <paramref name="name"/> can't name a choreography, or null; choreography <paramref name="renaming"/> may take any case of its own name.</summary>
    public static string? NameRefusal(Scene scene, string name, Guid? renaming = null) =>
        SceneNames.ListRefusal(
            name,
            Names(scene),
            scene.Choreographies.FirstOrDefault(c => c.Id == renaming)?.Name,
            NameTaken
        );

    /// <summary>The first "Timeline n" no choreography has.</summary>
    public static string NewSuggestion(Scene scene) => SceneNames.NextFree(Stem, Names(scene));

    /// <summary>A name for a copy of choreography <paramref name="id"/> that no choreography has.</summary>
    public static string CopySuggestion(Scene scene, Guid id) => SceneNames.CopyOf(Get(scene, id).Name, Names(scene));

    /// <summary>True when the scene has more than one choreography.</summary>
    public static bool CanDelete(Scene scene) => scene.Choreographies.Count > 1;

    /// <summary>Selects choreography <paramref name="id"/>, and its playlist when the scene still has it; refuses an unknown choreography.</summary>
    public static Scene Select(Scene scene, Guid id)
    {
        var choreography = Get(scene, id);
        var playlist =
            choreography.PlaylistId is { } playlistId && PlaylistEditing.TryGet(scene, playlistId, out _)
                ? playlistId
                : scene.SelectedPlaylistId;
        return scene.SelectedChoreographyId == id && scene.SelectedPlaylistId == playlist
            ? scene
            : scene with
            {
                SelectedChoreographyId = id,
                SelectedPlaylistId = playlist,
            };
    }

    /// <summary>Appends an empty choreography named <paramref name="name"/>, trimmed, that follows the selected playlist, and selects it.</summary>
    public static Scene New(Scene scene, string name)
    {
        RequireName(scene, name);
        var added = new SceneChoreography(Guid.NewGuid(), name.Trim(), scene.SelectedPlaylistId, []);
        return scene with
        {
            Choreographies = ListEdit.Insert(scene.Choreographies, scene.Choreographies.Count, added),
            SelectedChoreographyId = added.Id,
        };
    }

    /// <summary>Renames choreography <paramref name="id"/> to <paramref name="name"/>, trimmed.</summary>
    public static Scene Rename(Scene scene, Guid id, string name)
    {
        var choreography = Get(scene, id);
        RequireName(scene, name, id);
        return choreography.Name == name.Trim()
            ? scene
            : WithChoreography(scene, choreography with { Name = name.Trim() });
    }

    /// <summary>Appends a copy of choreography <paramref name="id"/> named <paramref name="name"/>, trimmed, and selects it.</summary>
    public static Scene Duplicate(Scene scene, Guid id, string name)
    {
        var source = Get(scene, id);
        RequireName(scene, name);
        var copy = source with { Id = Guid.NewGuid(), Name = name.Trim() };
        return Select(
            scene with
            {
                Choreographies = ListEdit.Insert(scene.Choreographies, scene.Choreographies.Count, copy),
            },
            copy.Id
        );
    }

    /// <summary>Deletes choreography <paramref name="id"/>, refusing the last; deleting the selected one selects the next, or the previous when it was last.</summary>
    public static Scene Delete(Scene scene, Guid id)
    {
        Get(scene, id);
        if (!CanDelete(scene))
            throw new ArgumentException(LastChoreography);
        var index = ListEdit.IndexOf(scene.Choreographies, c => c.Id == id);
        var remaining = scene.Choreographies.Where(c => c.Id != id).ToArray();
        var without = scene with { Choreographies = remaining };
        return scene.SelectedChoreographyId == id
            ? Select(without, remaining[Math.Min(index, remaining.Length - 1)].Id)
            : without;
    }

    /// <summary>Puts back <paramref name="choreographies"/> with <paramref name="selected"/> selected, each keeping the scene's playlist for it; a change of selection selects that one's playlist, refusing an unknown one.</summary>
    public static Scene Restore(Scene scene, IReadOnlyList<SceneChoreography> choreographies, Guid selected)
    {
        var kept = choreographies
            .Select(c => TryGet(scene, c.Id, out var current) ? c with { PlaylistId = current.PlaylistId } : c)
            .ToArray();
        var restored = scene with { Choreographies = kept };
        return selected == scene.SelectedChoreographyId ? restored : Select(restored, selected);
    }

    /// <summary>Makes the selected choreography follow the selected playlist; the same scene when it already does.</summary>
    public static Scene Follow(Scene scene)
    {
        var selected = Selected(scene);
        return selected.PlaylistId == scene.SelectedPlaylistId
            ? scene
            : WithChoreography(scene, selected with { PlaylistId = scene.SelectedPlaylistId });
    }

    /// <summary>Throws the <see cref="NameRefusal"/> for <paramref name="name"/>, if any.</summary>
    private static void RequireName(Scene scene, string name, Guid? renaming = null)
    {
        if (NameRefusal(scene, name, renaming) is { } refusal)
            throw new ArgumentException(refusal);
    }

    /// <summary>The names of the scene's choreographies.</summary>
    private static IEnumerable<string> Names(Scene scene) => scene.Choreographies.Select(c => c.Name);

    /// <summary>The scene with <paramref name="choreography"/> in place of the choreography with its id.</summary>
    internal static Scene WithChoreography(Scene scene, SceneChoreography choreography) =>
        scene with
        {
            Choreographies = ListEdit.Replace(
                scene.Choreographies,
                ListEdit.IndexOf(scene.Choreographies, c => c.Id == choreography.Id),
                choreography
            ),
        };
}
