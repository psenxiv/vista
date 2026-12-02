using System.Numerics;
using Vista.Core.Choreography;
using Vista.Core.Session;
using Xunit;
using static Vista.Tests.Choreography.ChoreographyFixtures;
using static Vista.Tests.Fixtures;

namespace Vista.Tests.Choreography;

public class ChoreographyFollowerTests
{
    private readonly SessionState state = EmptyPlaylistSession();
    private readonly ActorRows rows = new();
    private readonly ChoreographyFollower follower = new();

    // In View, with the rows read from the loaded scene as the Timeline does.
    public ChoreographyFollowerTests()
    {
        state.Release(CameraMode.View);
        Assert.Equal(FollowOutcome.Load, Follow());
        Reload();
    }

    private FollowOutcome Follow(bool opened = true) => follower.Follow(state, rows, opened);

    /// <summary>Reads the scene's selected choreography into the rows, as the Timeline does when told to.</summary>
    private void Reload()
    {
        rows.Restore(new ChoreographySnapshot(ChoreographyPlaces.Entries(state.Scene), null, null), _ => Runs);
        follower.Followed(state, rows);
    }

    /// <summary>The selected choreography's actors as the scene holds them, relative to its anchor.</summary>
    private IReadOnlyList<ActorEntry> InScene => ChoreographyEditing.Selected(state.Scene).Actors;

    /// <summary>Adds Wol at the world origin and gives him an emote, as the Timeline does.</summary>
    private int Wol()
    {
        var row = rows.Add(Someone, Schedule([]));
        rows.Set(row, new Actor(Vector3.Zero, 0f, [Emote(start: 0.0)]));
        return row;
    }

    private void StandsAt(int row, Vector3 world) =>
        rows.Set(row, rows.Find(row)!.Schedule.Actor with { Position = world });

    [Fact]
    public void ChangesMadeOutsideAnEditAreWrittenAndTheNextEditIsKept()
    {
        var row = Wol();
        Assert.Equal(FollowOutcome.InStep, Follow());
        Assert.Single(InScene);

        // Saying who an actor is, as finding them in GPose does, changes the rows outside any edit.
        rows.SetWho(row, Someone with { Index = 240 });
        Assert.Equal(FollowOutcome.InStep, Follow());
        Assert.Equal(240, InScene[0].Who.Index);

        StandsAt(row, new Vector3(1f, 0f, 0f));
        Assert.Equal(FollowOutcome.InStep, Follow());
        Near(new Vector3(1f, 0f, 0f), InScene[0].Actor.Position, 1e-6f);
    }

    [Fact]
    public void AWriteIsNotTheSceneChangingUnderTheRows()
    {
        Wol();
        Assert.Equal(FollowOutcome.InStep, Follow());
        var written = state.Scene.Choreographies;

        Assert.Equal(FollowOutcome.InStep, Follow());
        Assert.Same(written, state.Scene.Choreographies);
    }

    [Fact]
    public void ALoadedSceneIsReadWithNothingWrittenIntoIt()
    {
        Wol();
        Assert.Null(state.LoadScene(EmptyPlaylistScene()));

        Assert.Equal(FollowOutcome.Load, Follow());
        Assert.True(follower.Switched(state));
        Assert.Empty(InScene);
        Reload();
        Assert.False(follower.Switched(state));
        Assert.Equal(FollowOutcome.InStep, Follow());
    }

    [Fact]
    public void AnotherChoreographySelectedIsReadWithNothingWrittenIntoIt()
    {
        Wol();
        Assert.Null(state.NewChoreography("Second"));

        Assert.Equal(FollowOutcome.Switch, Follow());
        Assert.True(follower.Switched(state));
        Assert.Empty(InScene);
        Reload();
        Assert.Equal(FollowOutcome.InStep, Follow());
    }

    [Fact]
    public void ChoreographiesChangedUnderTheRowsAreReadAgain()
    {
        Assert.Null(state.RenameChoreography(state.Scene.SelectedChoreographyId, "Renamed"));

        Assert.Equal(FollowOutcome.Reload, Follow());
        Assert.False(follower.Switched(state));
        Reload();
        Assert.Equal(FollowOutcome.InStep, Follow());
    }

    [Fact]
    public void AnAnchorMoveIsReadBeforeAnyWrite()
    {
        // The first point places the anchor at (10, 0, 0), yaw 0, so Wol at the world origin is written as (-10, 0, 0).
        // Then he's moved to world (1, 0, 0) while the anchor is carried to (20, 0, 0): the scene's (-10, 0, 0) is kept.
        state.Edit();
        Assert.Null(state.AddToEnd(Point(10f)));
        Assert.Equal(FollowOutcome.Reload, Follow());
        Reload();
        var row = Wol();
        Assert.Equal(FollowOutcome.InStep, Follow());
        Near(new Vector3(-10f, 0f, 0f), InScene[0].Actor.Position, 1e-5f);

        StandsAt(row, new Vector3(1f, 0f, 0f));
        state.Selection.SelectSceneAnchor();
        Assert.Null(state.MoveAnchorTo(new Vector3(20f, 0f, 0f), carry: true));

        Assert.Equal(FollowOutcome.Reload, Follow());
        Near(new Vector3(-10f, 0f, 0f), InScene[0].Actor.Position, 1e-5f);
    }

    [Fact]
    public void NothingIsWrittenBeforeTheTimelineOpens()
    {
        Wol();

        Assert.Equal(FollowOutcome.InStep, Follow(opened: false));
        Assert.Empty(InScene);
        Assert.Equal(FollowOutcome.InStep, Follow());
        Assert.Single(InScene);
    }

    [Fact]
    public void NothingIsWrittenDuringALiveEditOfTheScene()
    {
        state.Edit();
        Assert.Equal(FollowOutcome.InStep, Follow());
        state.BeginLiveEdit();
        Wol();

        Assert.Equal(FollowOutcome.InStep, Follow());
        Assert.Empty(InScene);
        state.EndLiveEdit();
        Assert.Equal(FollowOutcome.InStep, Follow());
        Assert.Single(InScene);
    }

    [Fact]
    public void NothingIsWrittenOff()
    {
        state.Release(CameraMode.Off);
        Wol();

        Assert.Equal(FollowOutcome.InStep, Follow());
        Assert.Empty(InScene);
    }

    [Fact]
    public void NothingIsWrittenLive()
    {
        state.Edit();
        LiveTwoPoints(state);
        Reload();
        Wol();

        Assert.Equal(FollowOutcome.InStep, Follow());
        Assert.Empty(InScene);
    }
}
