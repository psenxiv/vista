using System.Numerics;
using Vista.Core.Choreography;
using Vista.Core.Session;
using Vista.Core.Tracks;
using Xunit;
using static Vista.Tests.Choreography.ChoreographyFixtures;
using static Vista.Tests.Fixtures;

namespace Vista.Tests.Session;

public class SessionChoreographyTests
{
    private const string Refused = "Choreographies can only change in View or Edit.";

    // Wol standing at x on the origin's ground, facing +Z, with no actions.
    private static ActorEntry Standing(float x) => new(1, Someone, new Actor(new Vector3(x, 0f, 0f), 0f, []));

    private static SceneChoreography Selected(SessionState state) => ChoreographyEditing.Selected(state.Scene);

    private static Guid Reference(SessionState state) => Selected(state).PlaylistId!.Value;

    private static SessionState Editing()
    {
        var state = EmptyPlaylistSession();
        state.Edit();
        return state;
    }

    [Fact]
    public void SceneLoadsCountsEachLoad()
    {
        var state = new SessionState();
        Assert.Equal(0, state.SceneLoads);

        state.LoadScene(EmptyPlaylistScene());
        state.LoadScene(EmptyPlaylistScene());
        Assert.Equal(2, state.SceneLoads);

        var live = LiveTwoPoints();
        var loads = live.SceneLoads;
        Assert.NotNull(live.LoadScene(EmptyPlaylistScene()));
        Assert.Equal(loads, live.SceneLoads);
    }

    [Fact]
    public void SelectingAPlaylistUpdatesTheReference()
    {
        var state = Editing();
        var first = state.Scene.SelectedPlaylistId;
        Assert.Equal(first, Reference(state));

        state.NewPlaylist("Playlist 2");
        state.SelectPlaylist(first);

        Assert.Equal(first, Reference(state));
    }

    [Fact]
    public void NewDuplicateAndDeletePlaylistUpdateTheReference()
    {
        var state = Editing();
        var first = state.Scene.SelectedPlaylistId;

        Assert.Null(state.NewPlaylist("Playlist 2"));
        var second = state.Scene.Playlists[1].Id;
        Assert.Equal(second, Reference(state));

        // Duplicating the selected playlist selects the copy.
        Assert.Null(state.DuplicatePlaylist(second, "Playlist 3"));
        var third = state.Scene.Playlists[2].Id;
        Assert.Equal(third, Reference(state));

        // Deleting the selected one selects the first remaining by name: Playlist 1.
        Assert.Null(state.DeletePlaylist(third));
        Assert.Equal(first, Reference(state));
    }

    [Fact]
    public void UndoingANewPlaylistPutsTheReferenceBack()
    {
        var state = Editing();
        var first = state.Scene.SelectedPlaylistId;
        state.NewPlaylist("Playlist 2");

        Assert.True(state.Undo());

        Assert.Equal(first, state.Scene.SelectedPlaylistId);
        Assert.Equal(first, Reference(state));
    }

    [Fact]
    public void ActorsWrittenThroughAreRelativeToTheAnchor()
    {
        // Anchor at (10, 0, 0) turned pi/2, which maps local (x, y, z) to world (z, y, -x) before the move, so world to
        // local is (x, y, z) - (10, 0, 0) then (x, y, z) -> (-z, y, x): start (11, 0, 0) -> (1, 0, 0) -> (0, 0, 1);
        // mark (10, 0, -2) -> (0, 0, -2) -> (2, 0, 0); rotations lose pi/2: pi/2 -> 0 and pi -> pi/2.
        var state = EmptyPlaylistSession();
        state.LoadScene(
            state.Scene with
            {
                Anchor = new Anchor(new Vector3(10f, 0f, 0f), MathF.PI / 2f),
                AnchorPlaced = true,
            }
        );
        state.Release(CameraMode.View);
        var world = new ActorEntry(
            1,
            Someone,
            new Actor(new Vector3(11f, 0f, 0f), MathF.PI / 2f, [Walk(10f, 0f, -2f, MathF.PI)])
        );

        Assert.Null(state.SetChoreographyActors([world]));

        var local = Assert.Single(Selected(state).Actors).Actor;
        Near(new Vector3(0f, 0f, 1f), local.Position, 1e-5f);
        Assert.Equal(0f, local.Rotation, 1e-5f);
        var move = (MoveAction)Assert.Single(local.Actions);
        Near(new Vector3(2f, 0f, 0f), move.Mark, 1e-5f);
        Assert.Equal(MathF.PI / 2f, move.Rotation!.Value, 1e-5f);
    }

    [Fact]
    public void ActorWritesAreRefusedInOffAndLive()
    {
        var off = EmptyPlaylistSession();
        Assert.Equal(Refused, off.SetChoreographyActors([Standing(1f)]));
        Assert.Empty(Selected(off).Actors);

        var live = LiveTwoPoints();
        Assert.Equal(Refused, live.SetChoreographyActors([Standing(1f)]));
        Assert.Empty(Selected(live).Actors);
    }

    [Fact]
    public void ChoreographyOperationsWorkInViewAndAreRefusedInLive()
    {
        var view = EmptyPlaylistSession();
        view.Release(CameraMode.View);
        var first = Selected(view).Id;

        Assert.Null(view.NewChoreography("Choreography 2"));
        var second = Selected(view).Id;
        Assert.Null(view.RenameChoreography(second, "Dance"));
        Assert.Null(view.DuplicateChoreography(second, "Dance 2"));
        var copy = Selected(view).Id;
        Assert.Null(view.SelectChoreography(first));
        Assert.Null(view.DeleteChoreography(copy));
        Assert.Equal(["Choreography 1", "Dance"], view.Scene.Choreographies.Select(c => c.Name));
        Assert.Equal(first, view.Scene.SelectedChoreographyId);

        var live = LiveTwoPoints();
        var before = live.Scene;
        var only = Selected(live).Id;
        Assert.Equal(Refused, live.NewChoreography("Choreography 2"));
        Assert.Equal(Refused, live.RenameChoreography(only, "Dance"));
        Assert.Equal(Refused, live.DuplicateChoreography(only, "Dance"));
        Assert.Equal(Refused, live.SelectChoreography(only));
        Assert.Equal(Refused, live.DeleteChoreography(only));
        Assert.Same(before, live.Scene);

        Assert.Equal(Refused, live.RestoreChoreographies(before.Choreographies, only));
        Assert.Same(before, live.Scene);

        var off = EmptyPlaylistSession();
        Assert.Equal(Refused, off.NewChoreography("Choreography 2"));
        Assert.Equal(Refused, off.RestoreChoreographies(off.Scene.Choreographies, Selected(off).Id));
    }

    [Fact]
    public void ChoreographyOperationsAreNotSceneUndoSteps()
    {
        var state = Editing();

        state.NewChoreography("Choreography 2");
        var second = Selected(state).Id;
        state.RenameChoreography(second, "Dance");
        state.DuplicateChoreography(second, "Dance 2");
        state.SelectChoreography(second);
        state.DeleteChoreography(state.Scene.Choreographies[2].Id);
        state.SetChoreographyActors([Standing(1f)]);

        Assert.False(state.CanUndo);
    }

    [Fact]
    public void ARefusedChoreographyOperationSaysWhy()
    {
        var state = Editing();

        Assert.Equal(ChoreographyEditing.LastChoreography, state.DeleteChoreography(Selected(state).Id));
        Assert.Equal(ChoreographyEditing.NoSuchChoreography, state.SelectChoreography(Guid.NewGuid()));
    }

    [Fact]
    public void SelectingAChoreographyInViewSelectsItsPlaylist()
    {
        // Choreography 1 refers to Playlist 1; Choreography 2 was selected when Playlist 2 was made, so it refers to that.
        var state = Editing();
        var first = Selected(state).Id;
        var playlist1 = state.Scene.SelectedPlaylistId;
        state.NewChoreography("Choreography 2");
        var second = Selected(state).Id;
        state.NewPlaylist("Playlist 2");
        var playlist2 = state.Scene.SelectedPlaylistId;
        state.SelectChoreography(first);
        Assert.Equal(playlist1, state.Scene.SelectedPlaylistId);
        state.Release(CameraMode.View);

        Assert.Null(state.SelectChoreography(second));

        Assert.Equal(playlist2, state.Scene.SelectedPlaylistId);
    }

    [Fact]
    public void UndoingACameraEditKeepsTheActors()
    {
        var state = Editing();
        state.SetChoreographyActors([Standing(1f)]);
        state.AddToEnd(Point(0f));
        state.SetChoreographyActors([Standing(2f)]);

        Assert.True(state.Undo());

        Assert.Empty(state.StoredTrack.Points);
        Assert.True(Assert.Single(Selected(state).Actors).SameActions(Standing(2f)));
    }

    [Fact]
    public void AnActorWriteDuringALiveEditSurvivesItsEnd()
    {
        // The live edit changes nothing of the camera, so its end puts back the scene it began with.
        var state = EditingTwoPoints();
        state.BeginLiveEdit();
        state.SetChoreographyActors([Standing(3f)]);

        state.EndLiveEdit();

        Assert.True(Assert.Single(Selected(state).Actors).SameActions(Standing(3f)));
    }

    [Fact]
    public void RestoringChoreographiesKeepsCurrentReferences()
    {
        // Saved: Choreography 1 and 2, both on Playlist 1, the second selected. Since: Playlist 2 made while the
        // second was selected, so it refers to Playlist 2; the second renamed; the first selected, with Playlist 1.
        var state = Editing();
        var first = Selected(state).Id;
        var playlist1 = state.Scene.SelectedPlaylistId;
        state.NewChoreography("Choreography 2");
        var second = Selected(state).Id;
        var saved = state.Scene.Choreographies;
        state.NewPlaylist("Playlist 2");
        var playlist2 = state.Scene.SelectedPlaylistId;
        state.RenameChoreography(second, "Dance");
        state.SelectChoreography(first);
        Assert.Equal(playlist1, state.Scene.SelectedPlaylistId);

        Assert.Null(state.RestoreChoreographies(saved, second));

        Assert.Equal(second, state.Scene.SelectedChoreographyId);
        Assert.Equal(["Choreography 1", "Choreography 2"], state.Scene.Choreographies.Select(c => c.Name));
        Assert.Equal(playlist2, state.Scene.SelectedPlaylistId);
        Assert.Equal([playlist1, playlist2], state.Scene.Choreographies.Select(c => c.PlaylistId!.Value));
    }

    [Fact]
    public void RestoringWithTheSameSelectionLeavesThePlaylist()
    {
        var state = Editing();
        var saved = state.Scene.Choreographies;
        state.NewPlaylist("Playlist 2");
        var playlist2 = state.Scene.SelectedPlaylistId;

        Assert.Null(state.RestoreChoreographies(saved, Selected(state).Id));

        Assert.Equal(playlist2, state.Scene.SelectedPlaylistId);
        Assert.Equal(playlist2, Reference(state));
    }

    // The actor's place in the world.
    private static Vector3 ActorInWorld(SessionState state) =>
        Assert.Single(ChoreographyPlaces.Entries(state.Scene)).Actor.Position;

    // Editing, Track 1's first point at x = 10 placing the scene anchor at (10, 0, 0), yaw 0, with the ground unknown;
    // then Wol written at world (1, 0, 0), local (1 - 10, 0, 0) = (-9, 0, 0), and the scene anchor selected.
    private static SessionState AnchoredWithAnActor()
    {
        var state = Editing();
        state.AddToEnd(Point(10f));
        state.SetChoreographyActors([Standing(1f)]);
        state.Selection.SelectSceneAnchor();
        return state;
    }

    [Fact]
    public void UndoingTheFirstPointLeavesTheActorsWhereTheyStand()
    {
        // The unplaced anchor is the origin, so Wol at world (1, 0, 0) is local (1, 0, 0). The first point places the
        // anchor at (10, 0, 0), yaw 0, re-expressing Wol as (-9, 0, 0); undo and redo keep him at world (1, 0, 0).
        var state = Editing();
        state.SetChoreographyActors([Standing(1f)]);
        state.AddToEnd(Point(10f));
        Near(new Vector3(-9f, 0f, 0f), Assert.Single(Selected(state).Actors).Actor.Position, 1e-5f);

        Assert.True(state.Undo());
        Assert.False(state.Scene.AnchorPlaced);
        Near(new Vector3(1f, 0f, 0f), ActorInWorld(state), 1e-5f);

        Assert.True(state.Redo());
        Assert.Equal(new Vector3(10f, 0f, 0f), state.Scene.Anchor.Position);
        Near(new Vector3(1f, 0f, 0f), ActorInWorld(state), 1e-5f);
    }

    [Fact]
    public void UndoingAMoveWithoutCarryLeavesTheActorsWhereTheyStand()
    {
        // The anchor goes from (10, 0, 0) to (20, 0, 0) alone, so Wol stays at world (1, 0, 0), local (-19, 0, 0).
        var state = AnchoredWithAnActor();
        Assert.Null(state.MoveAnchorTo(new Vector3(20f, 0f, 0f), carry: false));
        Near(new Vector3(1f, 0f, 0f), ActorInWorld(state), 1e-5f);

        Assert.True(state.Undo());
        Assert.Equal(new Vector3(10f, 0f, 0f), state.Scene.Anchor.Position);
        Near(new Vector3(1f, 0f, 0f), ActorInWorld(state), 1e-5f);

        Assert.True(state.Redo());
        Assert.Equal(new Vector3(20f, 0f, 0f), state.Scene.Anchor.Position);
        Near(new Vector3(1f, 0f, 0f), ActorInWorld(state), 1e-5f);
    }

    [Fact]
    public void UndoingADragWithoutCarryLeavesTheActorsWhereTheyStand()
    {
        var state = AnchoredWithAnActor();
        state.BeginLiveEdit();
        Assert.Null(state.PreviewAnchor(new Anchor(new Vector3(20f, 0f, 0f), 0f), carry: false));
        state.EndLiveEdit();

        Assert.True(state.Undo());

        Assert.Equal(new Vector3(10f, 0f, 0f), state.Scene.Anchor.Position);
        Near(new Vector3(1f, 0f, 0f), ActorInWorld(state), 1e-5f);
    }

    [Fact]
    public void UndoingACarryMoveBringsTheActorsBackWithTheAnchor()
    {
        // Carried from (10, 0, 0) to (20, 0, 0), Wol keeps local (-9, 0, 0): world (20 - 9, 0, 0) = (11, 0, 0).
        // Undone, the anchor is back at (10, 0, 0) and so is he, at world (10 - 9, 0, 0) = (1, 0, 0).
        var state = AnchoredWithAnActor();
        Assert.Null(state.MoveAnchorTo(new Vector3(20f, 0f, 0f), carry: true));
        Near(new Vector3(11f, 0f, 0f), ActorInWorld(state), 1e-5f);

        Assert.True(state.Undo());
        Near(new Vector3(1f, 0f, 0f), ActorInWorld(state), 1e-5f);

        Assert.True(state.Redo());
        Near(new Vector3(11f, 0f, 0f), ActorInWorld(state), 1e-5f);
    }

    [Fact]
    public void UndoingThePlacingKeepsActorsWrittenSinceWhereTheyWereWritten()
    {
        // Wol is written at world (1, 0, 0) after the first point placed the anchor at (10, 0, 0): local (-9, 0, 0).
        // Undoing the placing puts the anchor back at the origin, unplaced; re-expressed there, he is local and world (1, 0, 0).
        var state = Editing();
        state.AddToEnd(Point(10f));
        state.SetChoreographyActors([Standing(1f)]);

        Assert.True(state.Undo());

        Assert.False(state.Scene.AnchorPlaced);
        Near(new Vector3(1f, 0f, 0f), Assert.Single(Selected(state).Actors).Actor.Position, 1e-5f);
        Near(new Vector3(1f, 0f, 0f), ActorInWorld(state), 1e-5f);
    }

    [Fact]
    public void ReanchoringIsToldWithTheAnchorsItWentBetween()
    {
        // The first point places the anchor from the unplaced origin to (10, 0, 0), yaw 0 both; undo goes back, redo forward.
        var state = Editing();
        var told = new List<(Anchor From, Anchor To)>();
        state.ChoreographiesReanchored += (_, e) => told.Add((e.From, e.To));
        var origin = state.Scene.Anchor;
        var placed = new Anchor(new Vector3(10f, 0f, 0f), 0f);

        state.AddToEnd(Point(10f));
        state.Undo();
        state.Redo();

        Assert.Equal(new Anchor(Vector3.Zero, 0f), origin);
        Assert.Equal([(origin, placed), (placed, origin), (origin, placed)], told);
    }

    [Fact]
    public void ACarryMoveIsNotToldAsReanchoring()
    {
        var state = AnchoredWithAnActor();
        var told = 0;
        state.ChoreographiesReanchored += (_, _) => told++;

        state.MoveAnchorTo(new Vector3(20f, 0f, 0f), carry: true);
        state.Undo();
        state.Redo();

        Assert.Equal(0, told);
    }

    [Fact]
    public void ChangingChoreographiesEndsALiveEdit()
    {
        var state = EditingTwoPoints();
        state.BeginLiveEdit();
        Assert.Null(state.PreviewPoint(1, Point(25f)));

        Assert.Null(state.NewChoreography("Choreography 2"));

        Assert.False(state.LiveEditing);
        Assert.True(state.CanUndo);
    }

    [Fact]
    public void RestoringChoreographiesEndsALiveEdit()
    {
        var state = EditingTwoPoints();
        state.BeginLiveEdit();
        Assert.Null(state.PreviewPoint(1, Point(25f)));

        Assert.Null(state.RestoreChoreographies(state.Scene.Choreographies, Selected(state).Id));

        Assert.False(state.LiveEditing);
        Assert.True(state.CanUndo);
    }

    [Fact]
    public void UndoingACameraEditKeepsTheChoreographySelectedSince()
    {
        var state = Editing();
        var first = Selected(state).Id;
        state.NewChoreography("Choreography 2");
        state.AddToEnd(Point(0f));
        Assert.Null(state.SelectChoreography(first));

        Assert.True(state.Undo());

        Assert.Equal(first, state.Scene.SelectedChoreographyId);
    }

    [Fact]
    public void AnUnchangedLiveEditKeepsTheSceneInstance()
    {
        var state = EditingTwoPoints();
        var before = state.Scene;
        state.BeginLiveEdit();
        Assert.Null(state.PreviewPoint(1, Point(25f)));
        Assert.Null(state.PreviewPoint(1, Point(10f)));

        state.EndLiveEdit();

        Assert.Same(before, state.Scene);
    }

    [Fact]
    public void AMoveWithoutCarryIsToldAsReanchoring()
    {
        // The scene anchor goes from (10, 0, 0) to (20, 0, 0), yaw 0 both.
        var state = AnchoredWithAnActor();
        var told = new List<(Anchor From, Anchor To)>();
        state.ChoreographiesReanchored += (_, e) => told.Add((e.From, e.To));

        state.MoveAnchorTo(new Vector3(20f, 0f, 0f), carry: false);

        Assert.Equal([(new Anchor(new Vector3(10f, 0f, 0f), 0f), new Anchor(new Vector3(20f, 0f, 0f), 0f))], told);
    }

    [Fact]
    public void PlacingTheAnchorWhereItStoodIsToldAsReanchoring()
    {
        // The first point at the origin leaves the anchor at the origin, but it was unplaced and now is placed.
        var state = Editing();
        var told = 0;
        state.ChoreographiesReanchored += (_, _) => told++;
        Assert.False(state.Scene.AnchorPlaced);

        state.AddToEnd(Point(0f));

        Assert.True(state.Scene.AnchorPlaced);
        Assert.Equal(Vector3.Zero, state.Scene.Anchor.Position);
        Assert.Equal(1, told);
    }
}
