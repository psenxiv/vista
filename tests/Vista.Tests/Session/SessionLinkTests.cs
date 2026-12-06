using System.Numerics;
using Vista.Core.Session;
using Vista.Core.Tracks;
using Vista.Core.Tracks.Aiming;
using Xunit;
using static Vista.Tests.Fixtures;
using static Vista.Tests.Session.SessionFixtures;

namespace Vista.Tests.Session;

public class SessionLinkTests
{
    private const float Tolerance = 1e-4f;

    [Fact]
    public void LinkingAPointGoesToItAndFollowingTheCameraMovesItKeepingItsTiming()
    {
        var state = EditingThreePoints();
        var timing = state.Track.Timing[1];

        // Point 1 sits at x = 10, so its frame is there.
        var frame = state.LinkPoint(1);
        Assert.Equal(10f, frame!.Value.Position.X, Tolerance);
        Assert.Equal(1, state.LinkedPoint);

        Assert.Null(state.FollowLinked(Point(12f)));

        Assert.Equal(12f, state.Track.Points[1].Position.X, Tolerance);
        Assert.Equal(timing, state.Track.Timing[1]);
    }

    [Fact]
    public void UnlinkingKeepsWhereThePointWentAndOneUndoPutsItBack()
    {
        var state = EditingThreePoints();
        state.LinkPoint(1);
        state.FollowLinked(Point(12f));
        state.FollowLinked(Point(13f));

        state.Unlink();

        Assert.Null(state.LinkedPoint);
        Assert.False(state.LiveEditing);
        Assert.Equal(13f, state.Track.Points[1].Position.X, Tolerance);
        Assert.True(state.Undo());
        Assert.Equal(10f, state.Track.Points[1].Position.X, Tolerance);
        Assert.Equal(3, state.Track.Points.Count);
    }

    [Theory]
    // Undoing the last step before the link: adding x = 20 leaves two points; the aim change puts back AimKeys.
    [InlineData(AimMode.AimKeys, 2)]
    [InlineData(AimMode.PathTangent, 3)]
    public void LinkingAndUnlinkingWithoutMovingRecordsNoStep(AimMode aim, int pointsAfterUndo)
    {
        var state = EditingThreePoints();
        if (aim != AimMode.AimKeys)
            Assert.Null(state.ChangeTrack(t => t with { Aim = aim }));
        var scene = state.Scene;

        var handed = state.LinkPoint(1)!.Value;
        Assert.Null(state.FollowLinked(ControlPoint.FromFrame(handed)));
        state.Unlink();

        Assert.Same(scene, state.Scene);
        Assert.True(state.Undo());
        Assert.Equal(AimMode.AimKeys, state.Track.Aim);
        Assert.Equal(pointsAfterUndo, state.Track.Points.Count);
    }

    [Fact]
    public void ACameraLessThanAThousandthOfAYalmFromTheHandedFrameHasNotMoved()
    {
        var state = EditingThreePoints();
        var scene = state.Scene;

        // 0.0005 yalms is under the 0.001 round-off, and many times a float's step at world coordinates near 1000 (about 6e-5).
        var handed = state.LinkPoint(1)!.Value;
        var nudged = ControlPoint.FromFrame(handed);
        Assert.Null(state.FollowLinked(nudged with { Position = nudged.Position + new Vector3(0.0005f, 0f, 0f) }));
        state.Unlink();

        Assert.Same(scene, state.Scene);
    }

    [Fact]
    public void OnceTheCameraHasMovedThePointFollowsItBackToWhereItWasHanded()
    {
        var state = EditingThreePoints();
        var handed = state.LinkPoint(1)!.Value;

        Assert.Null(state.FollowLinked(Point(12f)));
        Assert.Null(state.FollowLinked(ControlPoint.FromFrame(handed)));

        // Point 1's frame is at x = 10.
        Assert.Equal(10f, state.Track.Points[1].Position.X, Tolerance);
    }

    [Fact]
    public void LinkingAnotherPointMovesTheLinkAndEachLinkIsItsOwnStep()
    {
        var state = EditingThreePoints();
        state.LinkPoint(1);
        state.FollowLinked(Point(12f));

        state.LinkPoint(2);
        state.FollowLinked(Point(25f));
        state.Unlink();

        Assert.Equal(12f, state.Track.Points[1].Position.X, Tolerance);
        Assert.Equal(25f, state.Track.Points[2].Position.X, Tolerance);
        state.Undo();
        Assert.Equal(20f, state.Track.Points[2].Position.X, Tolerance);
        Assert.Equal(12f, state.Track.Points[1].Position.X, Tolerance);
    }

    [Theory]
    // Point 1 of Track 1 afterwards: undo puts it back at 10; deleting it leaves the point at 20 in its place; the rest keep the link's 12.
    [InlineData("undo", 10f)]
    [InlineData("switch track", 12f)]
    [InlineData("view", 12f)]
    [InlineData("delete", 20f)]
    [InlineData("another live edit", 12f)]
    [InlineData("preview", 12f)]
    public void WhatEndsALiveEditEndsTheLinkKeepingWhatItDid(string ender, float pointOneX)
    {
        var state = EditingTwoTracks();
        state.LinkPoint(1);
        state.FollowLinked(Point(12f));

        switch (ender)
        {
            case "undo":
                state.Undo();
                break;
            case "switch track":
                state.SwitchTrack(TrackId(state, 1));
                break;
            case "view":
                state.Release(CameraMode.View);
                break;
            case "delete":
                state.Selection.Select(1);
                state.DeleteSelected();
                break;
            case "another live edit":
                state.BeginLiveEdit();
                break;
            case "preview":
                state.Play();
                break;
        }

        Assert.Null(state.LinkedPoint);
        Assert.NotNull(state.FollowLinked(Point(30f)));
        if (ender == "switch track")
            Assert.Null(state.SwitchTrack(TrackId(state, 0)));
        Assert.Equal(pointOneX, state.Track.Points[1].Position.X, Tolerance);
    }

    [Theory]
    [InlineData("jump to a point")]
    [InlineData("scrub")]
    [InlineData("go to start")]
    [InlineData("cut hand-off")]
    public void WhatPutsTheCameraElsewhereEndsTheLinkKeepingWhereThePointWent(string mover)
    {
        var state = EditingSwitchboard();
        state.LinkPoint(1);
        state.FollowLinked(Point(12f));

        switch (mover)
        {
            case "jump to a point":
                state.JumpToPoint(2);
                break;
            case "scrub":
                state.Transport.BeginScrub();
                break;
            case "go to start":
                Assert.Equal(PlayOutcome.WentToStart, state.GoToStart().Outcome);
                break;
            case "cut hand-off":
                CutTo(state.Board!, 1);
                Assert.NotNull(state.Transport.EditingFrame(1f, flying: false).Shown);
                Assert.NotNull(state.Transport.EditingFrame(1f, flying: true).FlyFrom);
                break;
        }

        Assert.Null(state.LinkedPoint);
        Assert.Equal(12f, state.Track.Points[1].Position.X, Tolerance);
    }

    [Fact]
    public void LinkingEndsALiveEditInProgressAsItsOwnStep()
    {
        // Points at x = 0, 10, 20: point 1 dragged to 12, then point 2 linked and flown to 25.
        var state = EditingThreePoints();
        state.BeginLiveEdit();
        state.PreviewPoint(1, Point(12f));
        state.LinkPoint(2);
        state.FollowLinked(Point(25f));
        state.Unlink();

        // One undo takes back only the link's move; the drag before it was its own step.
        Assert.True(state.Undo());
        Assert.Equal(20f, state.Track.Points[2].Position.X, Tolerance);
        Assert.Equal(12f, state.Track.Points[1].Position.X, Tolerance);
    }

    [Fact]
    public void AFollowThatIsRefusedEndsTheLinkKeepingWhereThePointWent()
    {
        var state = EditingThreePoints();
        state.LinkPoint(1);
        state.FollowLinked(Point(12f));

        // A camera position that isn't a number can't be placed.
        Assert.NotNull(state.FollowLinked(Point(float.NaN)));
        Assert.Null(state.LinkedPoint);
        Assert.Equal(12f, state.Track.Points[1].Position.X, Tolerance);
    }

    [Fact]
    public void AnEditingFrameWithNoHandOffKeepsTheLink()
    {
        var state = EditingThreePoints();
        state.LinkPoint(1);

        Assert.Null(state.Transport.EditingFrame(0.016f, flying: false).FlyFrom);
        Assert.Equal(1, state.LinkedPoint);
    }

    [Fact]
    public void APointCanOnlyBeLinkedInEdit()
    {
        var state = EditingThreePoints();
        state.Release(CameraMode.View);

        Assert.Null(state.LinkPoint(1));
        Assert.Null(state.LinkedPoint);
    }

    [Fact]
    public void LinkingWhatIsntAPointIsRefusedLeavingTheLinkThatWasOn()
    {
        var state = EditingThreePoints();
        state.LinkPoint(1);
        state.FollowLinked(Point(12f));

        // Three points are indices 0 to 2.
        Assert.Null(state.LinkPoint(3));

        Assert.Equal(1, state.LinkedPoint);
        Assert.Equal(12f, state.Track.Points[1].Position.X, Tolerance);
    }
}
