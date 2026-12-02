using System.Numerics;
using Vista.Core.Choreography;
using Vista.Core.Scenes;
using Xunit;
using static Vista.Tests.Choreography.ChoreographyFixtures;

namespace Vista.Tests.Choreography;

public class ChoreographyEditingTests
{
    private static ActorEntry Entry(int id) => Wol(Vector3.Zero, 0f, Walk(1f, 0f, 2f)) with { Id = id };

    // A new scene, then "Timeline 2" and "Timeline 3" added, the third selected.
    private static Scene Three()
    {
        var scene = SceneEditing.New();
        scene = ChoreographyEditing.New(scene, "Timeline 2");
        return ChoreographyEditing.New(scene, "Timeline 3");
    }

    private static string[] Names(Scene scene) => scene.Choreographies.Select(c => c.Name).ToArray();

    [Fact]
    public void ANewSceneHasOneEmptyChoreographySelected()
    {
        var scene = SceneEditing.New();
        var only = Assert.Single(scene.Choreographies);
        Assert.Equal("Timeline 1", only.Name);
        Assert.Empty(only.Actors);
        Assert.Equal(only.Id, scene.SelectedChoreographyId);
        Assert.Same(only, ChoreographyEditing.Selected(scene));
    }

    [Fact]
    public void NewIsEmptySelectedAndRefersToTheSelectedPlaylist()
    {
        var scene = SceneEditing.New();
        var made = ChoreographyEditing.New(scene, "  Walk  ");
        Assert.Equal(["Timeline 1", "Walk"], Names(made));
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
        var withActor = WithLocalActors(scene, Entry(1));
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
        Assert.Equal(["Timeline 1", "Copy"], Names(copied));
        var copy = ChoreographyEditing.Selected(copied);
        Assert.NotEqual(source.Id, copy.Id);
        Assert.Equal(source.Actors, copy.Actors);
        Assert.Equal(first, copy.PlaylistId);
        Assert.Equal(first, copied.SelectedPlaylistId);
        Assert.Same(source, ChoreographyEditing.Get(copied, source.Id));
    }

    [Fact]
    public void DuplicatingOneNotSelectedKeepsTheSelection()
    {
        // Three() has "Timeline 3" selected; copying "Timeline 1" adds the copy last and leaves "Timeline 3" selected.
        var scene = Three();
        var (first, third) = (scene.Choreographies[0].Id, scene.Choreographies[2].Id);
        var copied = ChoreographyEditing.Duplicate(scene, first, "Copy");
        Assert.Equal(["Timeline 1", "Timeline 2", "Timeline 3", "Copy"], Names(copied));
        Assert.Equal(third, copied.SelectedChoreographyId);
        Assert.Equal(scene.SelectedPlaylistId, copied.SelectedPlaylistId);
    }

    [Fact]
    public void DeletingTheSelectedOneSelectsTheOneLeftsPlaylist()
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
    public void DeletingTheSelectedOneSelectsTheFirstLeftByName()
    {
        // In list order "Timeline 1", "Bravo", "alpha", with Bravo selected: by name, ignoring case, "alpha" comes first.
        var scene = ChoreographyEditing.New(ChoreographyEditing.New(SceneEditing.New(), "Bravo"), "alpha");
        var (first, bravo, alpha) = (
            scene.Choreographies[0].Id,
            scene.Choreographies[1].Id,
            scene.Choreographies[2].Id
        );
        scene = ChoreographyEditing.Select(scene, bravo);

        var deleted = ChoreographyEditing.Delete(scene, bravo);
        Assert.Equal(["Timeline 1", "alpha"], Names(deleted));
        Assert.Equal(alpha, deleted.SelectedChoreographyId);

        // Deleting one that isn't selected leaves the selection alone.
        var other = ChoreographyEditing.Delete(scene, first);
        Assert.Equal(bravo, other.SelectedChoreographyId);
    }

    [Fact]
    public void TheLastCantBeDeleted()
    {
        var scene = SceneEditing.New();
        Assert.False(ChoreographyEditing.CanDelete(scene));
        var error = Assert.Throws<ArgumentException>(() =>
            ChoreographyEditing.Delete(scene, scene.SelectedChoreographyId)
        );
        Assert.Equal("The last timeline can't be deleted.", error.Message);
        Assert.True(ChoreographyEditing.CanDelete(Three()));
    }

    [Fact]
    public void NamesAreSuggestedAndClashesRefused()
    {
        var scene = SceneEditing.New();
        var id = scene.SelectedChoreographyId;
        Assert.Equal("Timeline 2", ChoreographyEditing.NewSuggestion(scene));
        Assert.Equal("Timeline 1 copy", ChoreographyEditing.CopySuggestion(scene, id));
        Assert.Equal("A timeline with that name exists.", ChoreographyEditing.NameRefusal(scene, "timeline 1"));
        Assert.Equal("Enter a name.", ChoreographyEditing.NameRefusal(scene, "  "));
        Assert.Null(ChoreographyEditing.NameRefusal(scene, "Timeline 1", id));
        Assert.Null(ChoreographyEditing.NameRefusal(scene, "CHOREOGRAPHY 1", id));
        Assert.Null(ChoreographyEditing.NameRefusal(scene, "Walk"));
        Assert.Throws<ArgumentException>(() => ChoreographyEditing.New(scene, "Timeline 1"));
        Assert.Throws<ArgumentException>(() => ChoreographyEditing.Duplicate(scene, id, "Timeline 1"));
        Assert.Equal("Timeline 3", ChoreographyEditing.NewSuggestion(ChoreographyEditing.New(scene, "Timeline 2")));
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
    public void RestoreKeepsTheScenesPlaylistForEachAndSelectsTheRestoredOnesPlaylist()
    {
        // Saved: Timelines 1, 2 and 3, all on Playlist 1, the third selected. Since: the third deleted and the
        // second selected; Playlist 2 made and the second following it; the second renamed; the first selected.
        var scene = ChoreographyEditing.Follow(SceneEditing.New());
        var first = scene.SelectedChoreographyId;
        var playlist1 = scene.SelectedPlaylistId;
        scene = ChoreographyEditing.New(scene, "Timeline 2");
        var second = scene.SelectedChoreographyId;
        scene = ChoreographyEditing.New(scene, "Timeline 3");
        var saved = scene.Choreographies;
        scene = ChoreographyEditing.Select(ChoreographyEditing.Delete(scene, scene.SelectedChoreographyId), second);
        scene = ChoreographyEditing.Follow(PlaylistEditing.New(scene, "Playlist 2"));
        var playlist2 = scene.SelectedPlaylistId;
        scene = ChoreographyEditing.Select(ChoreographyEditing.Rename(scene, second, "Dance"), first);

        var restored = ChoreographyEditing.Restore(scene, saved, second);

        // The names are the saved ones; the first and second keep the scene's references, the third its own.
        Assert.Equal(["Timeline 1", "Timeline 2", "Timeline 3"], Names(restored));
        Assert.Equal([playlist1, playlist2, playlist1], restored.Choreographies.Select(c => c.PlaylistId!.Value));
        Assert.Equal(second, restored.SelectedChoreographyId);
        Assert.Equal(playlist2, restored.SelectedPlaylistId);
    }

    [Fact]
    public void RestoringWithTheSameSelectionLeavesThePlaylist()
    {
        // Saved on Playlist 1; Playlist 2 made and selected since, with the choreography still on Playlist 1.
        var scene = ChoreographyEditing.Follow(SceneEditing.New());
        var playlist1 = scene.SelectedPlaylistId;
        var saved = scene.Choreographies;
        scene = PlaylistEditing.New(scene, "Playlist 2");
        var playlist2 = scene.SelectedPlaylistId;

        var restored = ChoreographyEditing.Restore(scene, saved, scene.SelectedChoreographyId);

        Assert.Equal(playlist2, restored.SelectedPlaylistId);
        Assert.Equal(playlist1, ChoreographyEditing.Selected(restored).PlaylistId);
    }

    [Fact]
    public void RestoringASelectionTheListDoesNotHaveIsRefused()
    {
        var scene = Three();
        var error = Assert.Throws<ArgumentException>(() =>
            ChoreographyEditing.Restore(scene, scene.Choreographies, Guid.NewGuid())
        );
        Assert.Equal("There is no such timeline.", error.Message);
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
        var error = Assert.Throws<ArgumentException>(() => ChoreographyEditing.Rename(scene, first, "timeline 2"));
        Assert.Equal("A timeline with that name exists.", error.Message);
    }

    [Fact]
    public void DeletingOneTheSceneDoesNotHaveIsRefused()
    {
        var error = Assert.Throws<ArgumentException>(() => ChoreographyEditing.Delete(Three(), Guid.NewGuid()));
        Assert.Equal(ChoreographyEditing.NoSuchChoreography, error.Message);
    }
}
