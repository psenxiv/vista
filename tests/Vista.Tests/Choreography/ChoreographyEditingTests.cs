using System.Numerics;
using Vista.Core.Choreography;
using Vista.Core.Scenes;
using Xunit;

namespace Vista.Tests.Choreography;

public class ChoreographyEditingTests
{
    private static ActorEntry Entry(int id) =>
        new(id, ChoreographyFixtures.Someone, new Actor(Vector3.Zero, 0f, [ChoreographyFixtures.Walk(1f, 0f, 2f)]));

    // A new scene, then "Choreography 2" and "Choreography 3" added, the third selected.
    private static Scene Three()
    {
        var scene = SceneEditing.New();
        scene = ChoreographyEditing.New(scene, "Choreography 2");
        return ChoreographyEditing.New(scene, "Choreography 3");
    }

    private static string[] Names(Scene scene) => scene.Choreographies.Select(c => c.Name).ToArray();

    [Fact]
    public void ANewSceneHasOneEmptyChoreographySelected()
    {
        var scene = SceneEditing.New();
        var only = Assert.Single(scene.Choreographies);
        Assert.Equal("Choreography 1", only.Name);
        Assert.Empty(only.Actors);
        Assert.Equal(only.Id, scene.SelectedChoreographyId);
        Assert.Same(only, ChoreographyEditing.Selected(scene));
    }

    [Fact]
    public void NewIsEmptySelectedAndRefersToTheSelectedPlaylist()
    {
        var scene = SceneEditing.New();
        var made = ChoreographyEditing.New(scene, "  Walk  ");
        Assert.Equal(["Choreography 1", "Walk"], Names(made));
        var added = ChoreographyEditing.Selected(made);
        Assert.Equal("Walk", added.Name);
        Assert.Empty(added.Actors);
        Assert.Equal(scene.SelectedPlaylistId, added.PlaylistId);
        Assert.NotEqual(scene.SelectedChoreographyId, added.Id);
    }

    [Fact]
    public void RenameChangesOnlyTheName()
    {
        var scene = SceneEditing.New();
        var id = scene.SelectedChoreographyId;
        var withActor = scene with { Choreographies = [scene.Choreographies[0] with { Actors = [Entry(1)] }] };
        var renamed = ChoreographyEditing.Rename(withActor, id, " Opening ");
        var after = ChoreographyEditing.Get(renamed, id);
        Assert.Equal("Opening", after.Name);
        Assert.Equal(withActor.Choreographies[0] with { Name = "Opening" }, after);
        Assert.Equal(id, renamed.SelectedChoreographyId);
        Assert.Same(renamed, ChoreographyEditing.Rename(renamed, id, "Opening"));
    }

    [Fact]
    public void DuplicateCopiesActorsAndReferenceAndIsSelected()
    {
        // The source refers to the first playlist while the second is selected, so a copied reference differs from the selection.
        var scene = PlaylistEditing.New(SceneEditing.New(), "Playlist 2");
        var (first, second) = (scene.Playlists[0].Id, scene.Playlists[1].Id);
        var source = scene.Choreographies[0] with { Actors = [Entry(1), Entry(2)], PlaylistId = first };
        scene = scene with { Choreographies = [source] };
        Assert.Equal(second, scene.SelectedPlaylistId);
        var copied = ChoreographyEditing.Duplicate(scene, source.Id, "Copy");
        Assert.Equal(["Choreography 1", "Copy"], Names(copied));
        var copy = ChoreographyEditing.Selected(copied);
        Assert.NotEqual(source.Id, copy.Id);
        Assert.Equal(source.Actors, copy.Actors);
        Assert.Equal(first, copy.PlaylistId);
        Assert.Equal(first, copied.SelectedPlaylistId);
        Assert.Same(source, ChoreographyEditing.Get(copied, source.Id));
    }

    [Fact]
    public void DeletingTheSelectedOneSelectsTheNeighboursPlaylist()
    {
        var scene = PlaylistEditing.New(SceneEditing.New(), "Playlist 2");
        var (first, second) = (scene.Playlists[0].Id, scene.Playlists[1].Id);
        var a = scene.Choreographies[0] with { PlaylistId = first };
        var b = new SceneChoreography(Guid.NewGuid(), "B", second, []);
        scene = scene with { Choreographies = [a, b], SelectedChoreographyId = a.Id, SelectedPlaylistId = first };
        var deleted = ChoreographyEditing.Delete(scene, a.Id);
        Assert.Equal(b.Id, deleted.SelectedChoreographyId);
        Assert.Equal(second, deleted.SelectedPlaylistId);
    }

    [Fact]
    public void DeleteSelectsTheNextOrThePrevious()
    {
        var scene = Three();
        var (first, second, third) = (
            scene.Choreographies[0].Id,
            scene.Choreographies[1].Id,
            scene.Choreographies[2].Id
        );

        var middle = ChoreographyEditing.Delete(ChoreographyEditing.Select(scene, second), second);
        Assert.Equal(["Choreography 1", "Choreography 3"], Names(middle));
        Assert.Equal(third, middle.SelectedChoreographyId);

        var last = ChoreographyEditing.Delete(scene, third);
        Assert.Equal(second, last.SelectedChoreographyId);

        var other = ChoreographyEditing.Delete(scene, first);
        Assert.Equal(third, other.SelectedChoreographyId);
    }

    [Fact]
    public void TheLastCantBeDeleted()
    {
        var scene = SceneEditing.New();
        Assert.False(ChoreographyEditing.CanDelete(scene));
        var error = Assert.Throws<ArgumentException>(() =>
            ChoreographyEditing.Delete(scene, scene.SelectedChoreographyId)
        );
        Assert.Equal("The last choreography can't be deleted.", error.Message);
        Assert.True(ChoreographyEditing.CanDelete(Three()));
    }

    [Fact]
    public void NamesAreSuggestedAndClashesRefused()
    {
        var scene = SceneEditing.New();
        var id = scene.SelectedChoreographyId;
        Assert.Equal("Choreography 2", ChoreographyEditing.NewSuggestion(scene));
        Assert.Equal("Choreography 1 copy", ChoreographyEditing.CopySuggestion(scene, id));
        Assert.Equal("A choreography with that name exists.", ChoreographyEditing.NameRefusal(scene, "choreography 1"));
        Assert.Equal("Enter a name.", ChoreographyEditing.NameRefusal(scene, "  "));
        Assert.Null(ChoreographyEditing.NameRefusal(scene, "Choreography 1", id));
        Assert.Null(ChoreographyEditing.NameRefusal(scene, "CHOREOGRAPHY 1", id));
        Assert.Null(ChoreographyEditing.NameRefusal(scene, "Walk"));
        Assert.Throws<ArgumentException>(() => ChoreographyEditing.New(scene, "Choreography 1"));
        Assert.Throws<ArgumentException>(() => ChoreographyEditing.Duplicate(scene, id, "Choreography 1"));
        Assert.Equal(
            "Choreography 3",
            ChoreographyEditing.NewSuggestion(ChoreographyEditing.New(scene, "Choreography 2"))
        );
    }

    [Fact]
    public void SelectingSelectsItsPlaylist()
    {
        var scene = PlaylistEditing.New(SceneEditing.New(), "Playlist 2");
        var second = scene.SelectedPlaylistId;
        var first = scene.Playlists[0].Id;
        scene = ChoreographyEditing.Follow(scene);
        var secondChoreo = scene.SelectedChoreographyId;
        scene = PlaylistEditing.Select(scene, first);
        var other = ChoreographyEditing.New(scene, "Other");
        Assert.Equal(first, ChoreographyEditing.Selected(other).PlaylistId);

        var selected = ChoreographyEditing.Select(other, secondChoreo);
        Assert.Equal(secondChoreo, selected.SelectedChoreographyId);
        Assert.Equal(second, selected.SelectedPlaylistId);
        Assert.Same(selected, ChoreographyEditing.Select(selected, secondChoreo));
    }

    [Fact]
    public void SelectingOneWhosePlaylistIsGoneLeavesTheSelection()
    {
        var scene = SceneEditing.New();
        var kept = scene.SelectedPlaylistId;
        var gone = scene.Choreographies[0] with { PlaylistId = Guid.NewGuid() };
        var made = ChoreographyEditing.New(scene with { Choreographies = [gone] }, "Other");
        var selected = ChoreographyEditing.Select(made, gone.Id);
        Assert.Equal(gone.Id, selected.SelectedChoreographyId);
        Assert.Equal(kept, selected.SelectedPlaylistId);
        Assert.Throws<ArgumentException>(() => ChoreographyEditing.Select(made, Guid.NewGuid()));
    }

    [Fact]
    public void FollowSetsTheSelectedOnesReferenceToTheSelectedPlaylist()
    {
        var scene = PlaylistEditing.New(SceneEditing.New(), "Playlist 2");
        Assert.Null(ChoreographyEditing.Selected(scene).PlaylistId);
        var followed = ChoreographyEditing.Follow(scene);
        Assert.Equal(scene.SelectedPlaylistId, ChoreographyEditing.Selected(followed).PlaylistId);
        Assert.Equal(scene.Choreographies[0].Actors, ChoreographyEditing.Selected(followed).Actors);
    }

    [Fact]
    public void FollowLeavesASceneThatAgreesAlone()
    {
        var scene = ChoreographyEditing.New(SceneEditing.New(), "Walk");
        Assert.Same(scene, ChoreographyEditing.Follow(scene));
    }

    [Fact]
    public void SelectedRefusesASelectionTheSceneDoesNotHave()
    {
        var scene = SceneEditing.New() with { SelectedChoreographyId = Guid.NewGuid() };
        Assert.Throws<InvalidOperationException>(() => ChoreographyEditing.Selected(scene));
    }

    [Fact]
    public void RenamingToAnotherOnesNameIsRefused()
    {
        var scene = Three();
        var first = scene.Choreographies[0].Id;
        var error = Assert.Throws<ArgumentException>(() => ChoreographyEditing.Rename(scene, first, "choreography 2"));
        Assert.Equal("A choreography with that name exists.", error.Message);
    }

    [Fact]
    public void DeletingOneTheSceneDoesNotHaveIsRefused()
    {
        var error = Assert.Throws<ArgumentException>(() => ChoreographyEditing.Delete(Three(), Guid.NewGuid()));
        Assert.Equal(ChoreographyEditing.NoSuchChoreography, error.Message);
    }
}
