#if DEBUG
using System.Numerics;
using Vista.Core.Choreography;
using Vista.Core.SelfTest;
using Vista.Core.Session;
using Xunit;

namespace Vista.Tests.SelfTest;

public class SelfTestStagingTests
{
    private const float Tolerance = 1e-4f;

    private static readonly Vector3 Feet = new(100f, 5f, -20f);

    /// <summary>The test scene open, in View.</summary>
    private static SessionState Opened()
    {
        var state = Fixtures.EmptyPlaylistSession();
        Assert.Null(state.LoadScene(SelfTestScene.Build()));
        return state;
    }

    private static void AreAt(IEnumerable<Vector3> expected, IEnumerable<Vector3> places)
    {
        var (wanted, found) = (expected.ToList(), places.ToList());
        Assert.Equal(wanted.Count, found.Count);
        Assert.All(wanted.Zip(found), p => Assert.InRange(Vector3.Distance(p.First, p.Second), 0f, Tolerance));
    }

    private static SessionState Editing()
    {
        var state = Opened();
        state.Edit();
        return state;
    }

    [Fact]
    public void EveryStartAndMarkMovesToTheLead()
    {
        var state = Editing();

        Assert.Null(SelfTestStaging.Set(state, Feet, "Wol", "Omega"));

        // The scene's places from its anchor, each with (100, 5, -20) added.
        (string Place, Vector3 At)[] expected =
        [
            ("Lead's start", new Vector3(100f, 5f, -20f)),
            ("Lead's mark 1", new Vector3(104f, 5f, -17f)),
            ("Lead's mark 2", new Vector3(97.7f, 5f, -17f)),
            ("Partner's start", new Vector3(97f, 5f, -20f)),
        ];
        var inScene = ChoreographyPlaces
            .Entries(state.Scene)
            .Select(entry => entry.Actor)
            .SelectMany(actor => actor.Actions.OfType<MoveAction>().Select(move => move.Mark).Prepend(actor.Position));
        AreAt(expected.Select(p => p.At), inScene);
        var places = SelfTestStaging.Places(Feet);
        Assert.Equal(expected.Select(p => p.Place), places.Select(p => p.Place));
        AreAt(expected.Select(p => p.At), places.Select(p => p.At));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BothShotsTrackTheLeadWhicheverIsEditedAndKeepTheirPoints(bool following)
    {
        var state = Editing();
        Assert.Null(state.SwitchTrack(following ? SelfTestChecks.FollowTrack : SelfTestChecks.WatchTrack));
        var points = state.Scene.Tracks.SelectMany(t => t.Points).ToList();
        var cases = state.Scene.Tracks.Skip(2).ToList();

        Assert.Null(SelfTestStaging.Set(state, Feet, "Wol", "Omega"));

        Assert.All(
            SelfTestScene.Shots(state.Scene),
            t => Assert.Equal(("Wol", "Omega"), (t.TargetName, t.TargetWorld))
        );
        Assert.Equal(points, state.Scene.Tracks.SelectMany(t => t.Points));
        Assert.Equal(cases, state.Scene.Tracks.Skip(2));
    }

    [Fact]
    public void TheFirstTrackIsLeftEditedWithNothingSelected()
    {
        var state = Editing();

        Assert.Null(SelfTestStaging.Set(state, Feet, "Wol", null));

        Assert.Equal(SelfTestChecks.WatchTrack, state.EditedTrackId);
        Assert.Null(state.Selection.Anchor);
        Assert.Empty(state.Selection.Points);
    }

    [Fact]
    public void ALeadWhoCantBePlacedOrFoundIsRefusedWithNothingChanged()
    {
        var state = Editing();
        var before = state.Scene;

        Assert.Equal(
            "where the lead stands isn't a number",
            SelfTestStaging.Set(state, new Vector3(float.NaN, 0f, 0f), "Wol", null)
        );
        Assert.Equal("the lead has no name for the shots to find", SelfTestStaging.Set(state, Feet, " ", null));
        Assert.Same(before, state.Scene);
    }

    [Fact]
    public void OutsideEditItsRefused() =>
        Assert.Equal("Anchors can only be selected while editing.", SelfTestStaging.Set(Opened(), Feet, "Wol", null));

    [Fact]
    public void TheCasesAreSelectedWithAnEmptyTimelineAndTheActorsKeepsItsPlaylist()
    {
        var state = Editing();
        Assert.Null(SelfTestStaging.Set(state, Feet, "Wol", "Omega"));
        var shots = state.Scene.Playlists[0].Id;
        var actors = state.Scene.SelectedChoreographyId;

        Assert.Null(SelfTestStaging.SelectCases(state, state.NewChoreography));

        Assert.Equal(SelfTestChecks.RegressionPlaylist, state.Scene.SelectedPlaylistId);
        var selected = ChoreographyEditing.Selected(state.Scene);
        Assert.Empty(selected.Actors);
        Assert.Equal(SelfTestChecks.RegressionPlaylist, selected.PlaylistId);
        var kept = state.Scene.Choreographies.Single(c => c.Id == actors);
        Assert.Equal((shots, 2), (kept.PlaylistId, kept.Actors.Count));
        AreAt([Feet], [state.Scene.Anchor.Position]);
    }

    [Fact]
    public void TheCasesArentSelectedWhenTheTimelineIsRefusedOrOutsideEdit()
    {
        var state = Editing();
        var shots = state.Scene.SelectedPlaylistId;

        Assert.Equal("no", SelfTestStaging.SelectCases(state, _ => "no"));
        Assert.Equal("Playlists can only be switched while editing.", SelfTestStaging.SelectCases(Opened(), _ => null));
        Assert.Equal(shots, state.Scene.SelectedPlaylistId);
    }
}
#endif
