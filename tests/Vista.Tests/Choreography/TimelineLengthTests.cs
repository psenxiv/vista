using Vista.Core.Choreography;
using Vista.Core.Tracks.Playback;
using Xunit;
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
}
