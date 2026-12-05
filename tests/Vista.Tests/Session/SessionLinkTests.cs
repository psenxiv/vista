using Vista.Core.Session;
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
    [InlineData("undo")]
    [InlineData("switch track")]
    [InlineData("view")]
    [InlineData("delete")]
    [InlineData("another live edit")]
    [InlineData("preview")]
    public void WhatEndsALiveEditEndsTheLinkKeepingWhatItDid(string ender)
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
    public void APointCanOnlyBeLinkedInEdit()
    {
        var state = EditingThreePoints();
        state.Release(CameraMode.View);

        Assert.Null(state.LinkPoint(1));
        Assert.Null(state.LinkedPoint);
    }
}
