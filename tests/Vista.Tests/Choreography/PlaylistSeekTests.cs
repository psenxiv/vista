using Vista.Core.Choreography;
using Vista.Core.Tracks;
using Vista.Core.Tracks.Playback;
using Xunit;
using static Vista.Tests.Fixtures;
using static Vista.Tests.Tracks.Playback.PlaybackFixtures;

namespace Vista.Tests.Choreography;

// Playlists of a 5 s entry and then a 4 s one, unless said: one round is 9 s.
public class PlaylistSeekTests
{
    private const double Tolerance = 1e-3;

    private static PlaylistTimeline FiveThenFour(bool lastLoops = false) =>
        new PlaylistPlayback([Item(OneLeg(5f)), Item(OneLeg(4f, lastLoops))]).Timeline;

    /// <summary>An entry of one point, no seconds long.</summary>
    private static PlaylistItem NoLength(bool loop = false) =>
        Item(TrackEditing.Append(TrackEditing.SetLoop(TrackEditing.Empty(), loop), Point(0f)));

    [Theory]
    [InlineData(7.0, 7.0)]
    [InlineData(9.0, 9.0)]
    // Past the end is the end.
    [InlineData(20.0, 9.0)]
    // Before the start, and a time that isn't one, are the start.
    [InlineData(-1.0, 0.0)]
    [InlineData(double.NaN, 0.0)]
    public void APlaylistThatEndsStopsAtItsEnd(double time, double expected)
    {
        Assert.Equal(expected, PlaylistSeek.At(FiveThenFour(), loops: false, time), Tolerance);
    }

    [Theory]
    [InlineData(7.0, 7.0)]
    // 20 is two rounds, 18, and 2 more.
    [InlineData(20.0, 2.0)]
    // The exact end of a round is its last frame, not the next one's first.
    [InlineData(9.0, 9.0)]
    [InlineData(18.0, 9.0)]
    // Less than 0.001 s either side of the end of a round is that end.
    [InlineData(17.9996, 9.0)]
    [InlineData(18.0004, 9.0)]
    // 18.002 is past it: 0.002 into the third round.
    [InlineData(18.002, 0.002)]
    [InlineData(-1.0, 0.0)]
    [InlineData(double.NaN, 0.0)]
    [InlineData(double.PositiveInfinity, 0.0)]
    public void ALoopingPlaylistGoesRound(double time, double expected)
    {
        Assert.Equal(expected, PlaylistSeek.At(FiveThenFour(), loops: true, time), 4e-4);
    }

    [Theory]
    [InlineData(3.0, false, 3.0)]
    // 20 is 15 s past the second entry's start at 5, and 15 mod 4 is 3: 5 + 3.
    [InlineData(20.0, false, 8.0)]
    // 13 is 8 s past it, the exact end of its second pass, so its last frame: 5 + 4.
    [InlineData(13.0, false, 9.0)]
    // The same when the playlist loops too, since its end is never reached.
    [InlineData(20.0, true, 8.0)]
    [InlineData(13.0, true, 9.0)]
    public void ALastEntryThatLoopsForeverGoesRoundByItself(double time, bool loops, double expected)
    {
        Assert.Equal(expected, PlaylistSeek.At(FiveThenFour(lastLoops: true), loops, time), Tolerance);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void APlaylistOfNoLengthIsAlwaysAtItsStart(bool loops)
    {
        Assert.Equal(0.0, PlaylistSeek.At(new PlaylistPlayback([NoLength()]).Timeline, loops, 5.0), Tolerance);
    }

    [Fact]
    public void ALastEntryOfNoLengthThatLoopsForeverHoldsTheEnd()
    {
        var playlist = new PlaylistPlayback([Item(OneLeg(5f)), NoLength(loop: true)]).Timeline;

        // It starts at 5 and has nothing to go round.
        Assert.Equal(5.0, PlaylistSeek.At(playlist, loops: false, 20.0), Tolerance);
    }

    [Theory]
    // 1.5 s into the 4 s entry, which begins at 5 s.
    [InlineData(1.5, 6.5)]
    // Past its end is its end, 5 + 4; before its start is its start.
    [InlineData(10.0, 9.0)]
    [InlineData(-1.0, 5.0)]
    public void AShotsTimeIsWhereItsEntryIsInThePlaylist(double time, double expected)
    {
        var playlist = FiveThenFour();
        var second = new HashSet<Guid> { playlist.Segments[1].EntryId };
        Assert.Equal(expected, PlaylistSeek.OfShot(playlist, second, time)!.Value, Tolerance);
    }

    [Fact]
    public void AShotPlayedTwiceIsFoundAtItsFirstEntry()
    {
        var playlist = FiveThenFour();
        var both = playlist.Segments.Select(segment => segment.EntryId).ToHashSet();
        // The first entry, from 0: 2 s in is 2 s.
        Assert.Equal(2.0, PlaylistSeek.OfShot(playlist, both, 2.0)!.Value, Tolerance);
    }

    [Fact]
    public void AShotNotInThePlaylistHasNoTimeThere() =>
        Assert.Null(PlaylistSeek.OfShot(FiveThenFour(), new HashSet<Guid> { Guid.NewGuid() }, 1.0));
}
