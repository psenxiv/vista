#if DEBUG
using System.Numerics;
using Vista.Core.Choreography;
using Vista.Core.Scenes;
using Vista.Core.SelfTest;
using Vista.Core.Session;
using Vista.Tests.Regression;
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

        Assert.Null(SelfTestStaging.Set(state, Feet, "Wol", "Omega"));

        Assert.All(state.Scene.Tracks, t => Assert.Equal(("Wol", "Omega"), (t.TargetName, t.TargetWorld)));
        Assert.Equal(points, state.Scene.Tracks.SelectMany(t => t.Points));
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

    /// <summary>The camera regression scene open, in Edit.</summary>
    private static SessionState EditingRegression()
    {
        var state = Fixtures.EmptyPlaylistSession();
        Assert.Null(state.LoadScene(RegressionScene.Build()));
        state.Edit();
        return state;
    }

    [Fact]
    public void TheRegressionSceneMovesOverTheLeadWithEveryTrack()
    {
        var state = EditingRegression();
        var stored = state.Scene.Tracks;

        Assert.Null(SelfTestStaging.SetRegression(state, Feet));

        // 30 y above (100, 5, -20). The tracks are stored from the scene's anchor, so unchanged they have moved with it.
        AreAt([new Vector3(100f, 35f, -20f)], [state.Scene.Anchor.Position]);
        Assert.Equal(stored, state.Scene.Tracks);
        Assert.Null(state.Selection.Anchor);
    }

    [Fact]
    public void NoTrackOfTheRegressionSceneComesNearTheGround()
    {
        var state = EditingRegression();

        Assert.Null(SelfTestStaging.SetRegression(state, Vector3.Zero));

        // The lowest point is 10 y below the anchor, which is 30 y up.
        var lowest = state
            .Scene.Tracks.Select(track => SceneGeometry.InWorld(state.Scene, track))
            .SelectMany(track => track.Points.Select(point => point.Position.Y))
            .Min();
        Assert.Equal(20f, lowest, 1e-3f);
    }

    [Fact]
    public void TheRegressionSceneIsntMovedToNowhereOrOutsideEdit()
    {
        var state = EditingRegression();
        var before = state.Scene;

        Assert.Equal(
            "where the lead stands isn't a number",
            SelfTestStaging.SetRegression(state, new Vector3(0f, float.NaN, 0f))
        );
        Assert.Same(before, state.Scene);
        state.Release();
        Assert.Equal("Anchors can only be selected while editing.", SelfTestStaging.SetRegression(state, Feet));
    }
}
#endif
