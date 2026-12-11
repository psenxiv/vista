using Vista.Core.Choreography;
using Vista.Core.Tracks.Playback;
using Xunit;
using static Vista.Tests.Choreography.ChoreographyFixtures;
using static Vista.Tests.Tracks.Playback.PlaybackFixtures;

namespace Vista.Tests.Choreography;

public class TimelineLengthTests
{
    private const double Tolerance = 1e-3;

    /// <summary>A playlist of one entry <paramref name="seconds"/> long, which loops forever with <paramref name="loop"/>.</summary>
    private static PlaylistTimeline Playlist(float seconds, bool loop = false) =>
        new PlaylistPlayback([Item(OneLeg(seconds, loop))]).Timeline;

    [Theory]
    // Nothing, and actions shorter than the 10 s minimum.
    [InlineData(null, null, 10.0)]
    [InlineData(4.0, null, 10.0)]
    // The later of the actions and the playlist, whichever it is.
    [InlineData(30.0, 12f, 30.0)]
    [InlineData(5.0, 18f, 18.0)]
    [InlineData(30.0, null, 30.0)]
    public void ItEndsWithTheLatestRowAndLastsAtLeastTenSeconds(double? actions, float? playlist, double expected)
    {
        (double, bool)[] rows = actions is { } o ? [(2.0, false), (o, false), (1.0, false)] : [];

        var end = TimelineLength.Of(rows, playlist is { } p ? Playlist(p) : null, playlistLoops: false);

        Assert.Equal(expected, end.Seconds, Tolerance);
        Assert.False(end.Endless);
    }

    [Fact]
    public void AnyEndlessActionMakesItEndless()
    {
        var end = TimelineLength.Of([(20.0, false), (3.0, true), (1.0, true)], null, playlistLoops: false);

        Assert.True(end.Endless);
        Assert.Equal(20.0, end.Seconds, Tolerance);
    }

    [Fact]
    public void ALoopingPlaylistMakesItEndlessAndCountsOneRound()
    {
        var end = TimelineLength.Of([], Playlist(12f), playlistLoops: true);

        Assert.True(end.Endless);
        Assert.Equal(12.0, end.Seconds, Tolerance);
    }

    [Fact]
    public void ALastEntryThatLoopsForeverMakesItEndlessAndCountsOnePass()
    {
        var playlist = new PlaylistPlayback([Item(OneLeg(5f)), Item(OneLeg(8f, loop: true))]).Timeline;

        var end = TimelineLength.Of([], playlist, playlistLoops: false);

        // 5 s, then one pass of 8 s: 13.
        Assert.True(end.Endless);
        Assert.Equal(13.0, end.Seconds, Tolerance);
    }

    [Fact]
    public void ALoopingPlaylistWithNoRowIsNotEndless()
    {
        Assert.False(TimelineLength.Of([], null, playlistLoops: true).Endless);
    }

    [Fact]
    public void AnActorWithNoFlagsHasNoFlagsEnd() => Assert.Equal(0.0, TimelineLength.FlagsEnd(Actor()), Tolerance);

    [Theory]
    // The last flag on any row, plus the 2 s a flag's name is given.
    [InlineData(5.0, null, null, 7.0)]
    [InlineData(null, 6.0, null, 8.0)]
    [InlineData(null, null, 9.0, 11.0)]
    // The latest of the rows: 12 + 2.
    [InlineData(3.0, 12.0, 9.0, 14.0)]
    // A flag at the very start still gets its room.
    [InlineData(0.0, null, null, 2.0)]
    public void TheFlagsEndIsTheLatestFlagOnAnyRowPlusRoomForItsName(
        double? target,
        double? expression,
        double? sitting,
        double expected
    )
    {
        var actor = Actor();
        if (target is { } t)
            actor = Targeting(actor, (t, RowTwo));
        if (expression is { } e)
            actor = actor with { Expressions = new([new ChangePoint<ActorExpression>(e, Smile)]) };
        if (sitting is { } s)
            actor = Sitting(actor, (s, OnChair));

        Assert.Equal(expected, TimelineLength.FlagsEnd(actor), Tolerance);
    }

    private static Actor Actor() => new(System.Numerics.Vector3.Zero, 0f, []);
}
