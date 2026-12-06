using Vista.Core.Choreography;
using Xunit;

namespace Vista.Tests.Choreography;

public class GameEndWatchTests
{
    private const double Tolerance = 1e-9;

    // A one-off 2 s long, as Backflip is roughly, and its aimed version.
    private const double Length = 2.0;
    private static readonly EmoteVersion Backflip = new(123, false);
    private static readonly EmoteVersion AimedBackflip = new(123, true);

    [Fact]
    public void UntilTheGameEndsItAHeldEmoteIsPutAMarginBeforeItsLength()
    {
        var watch = Started();

        // 2 − 0.1 = 1.9 s at the latest; 1 s is well before that.
        Assert.Equal(1.9, watch.Hold(Backflip, 1.95, Length), Tolerance);
        Assert.Equal(1.0, watch.Hold(Backflip, 1.0, Length), Tolerance);
    }

    [Fact]
    public void WhereTheGameEndedItHoldsWhileTheFramesItIsNotPlayedGoOn()
    {
        var watch = Started();
        watch.Put(1.9);

        // Last put at 1.9 s while playing, the game ends it: however many frames go by, it's held at 1.9 − 0.1 = 1.8 s.
        for (var frame = 0; frame < 30; frame++)
            Assert.False(watch.Revives(1.95, Length, held: false));
        Assert.Equal(1.9, watch.EndOf(Backflip)!.Value, Tolerance);
        Assert.Equal(1.8, watch.Hold(Backflip, 1.95, Length), Tolerance);
    }

    [Fact]
    public void HeldStillOneTheGameEndedIsRevivedOnceAStart()
    {
        var watch = Started();
        watch.Put(1.9);

        // Held at 1.95 s it's put at 1.8 s, before the 1.9 s where the game ended it: revived, and not again until it starts.
        Assert.True(watch.Revives(1.95, Length, held: true));
        Assert.False(watch.Revives(1.95, Length, held: true));

        // Started again and not yet played, nothing has ended.
        watch.Started(Backflip);
        Assert.False(watch.Revives(1.95, Length, held: true));
    }

    [Fact]
    public void OneEndedWhilePlayingIsRevivedOnceHeld()
    {
        var watch = Started();
        watch.Put(1.7);

        // Ended at 1.7 s: playing on, it's left; paused at 1.75 s, it's put at 1.6 s, before 1.7 s.
        Assert.False(watch.Revives(1.75, Length, held: false));
        Assert.True(watch.Revives(1.75, Length, held: true));
    }

    [Fact]
    public void WhereTheGameEndsAnEmoteIsKeptAcrossStartsAndTheEarliestCounts()
    {
        var watch = Started();
        watch.Put(1.9);
        watch.Revives(1.95, Length, held: true);
        watch.Started(Backflip);
        watch.Put(1.8);
        watch.Revives(1.95, Length, held: true);
        watch.Started(null);
        watch.Started(Backflip);

        // Ended at 1.9 s and then at 1.8 s: 1.8 s counts, so it's held at 1.7 s.
        Assert.Equal(1.8, watch.EndOf(Backflip)!.Value, Tolerance);
        Assert.Equal(1.7, watch.Hold(Backflip, 1.95, Length), Tolerance);
    }

    [Fact]
    public void EachVersionHasItsOwnEnd()
    {
        var watch = Started();
        watch.Put(1.5);
        watch.Revives(1.95, Length, held: false);

        // Only the version for no target was ended, at 1.5 s; the aimed one is still held 0.1 s before its 2 s.
        Assert.Null(watch.EndOf(AimedBackflip));
        Assert.Equal(1.9, watch.Hold(AimedBackflip, 1.95, Length), Tolerance);
    }

    [Fact]
    public void NothingButAnEmotePlayedOnceIsWatched()
    {
        var watch = new GameEndWatch();
        watch.Started(null);
        watch.Put(1.9);

        Assert.False(watch.Revives(1.95, Length, held: true));
        Assert.Null(watch.EndOf(Backflip));
    }

    [Fact]
    public void AStartTheGameHasNotPlayedYetIsNotTakenForAnEnd()
    {
        var watch = Started();

        Assert.False(watch.Revives(1.0, Length, held: true));
        Assert.Null(watch.EndOf(Backflip));
    }

    [Fact]
    public void AnEndNearTheBeginningIsNotPutBeforeIt()
    {
        var watch = Started();
        watch.Put(0.05);

        // Ended at 0.05 s: 0.05 − 0.1 is below the beginning, so it's put at 0, which is still before the end.
        Assert.True(watch.Revives(0.0, Length, held: true));
        Assert.Equal(0.0, watch.Hold(Backflip, 0.0, Length), Tolerance);
    }

    [Fact]
    public void OneEndedAtItsBeginningIsNotRevived()
    {
        var watch = Started();
        watch.Put(0.0);

        // Put at 0, nothing is before where it ended.
        Assert.False(watch.Revives(0.0, Length, held: true));
    }

    [Fact]
    public void AnEarlierEndSeenFirstIsKeptOverALaterOne()
    {
        var watch = Started();
        watch.Put(1.8);
        watch.Revives(1.95, Length, held: true);
        watch.Started(Backflip);
        watch.Put(1.9);
        watch.Revives(1.95, Length, held: true);
        watch.Started(null);
        watch.Started(Backflip);

        // Ended at 1.8 s and then at 1.9 s: the earlier 1.8 s counts, so it's held at 1.7 s.
        Assert.Equal(1.8, watch.EndOf(Backflip)!.Value, Tolerance);
        Assert.Equal(1.7, watch.Hold(Backflip, 1.95, Length), Tolerance);
    }

    private static GameEndWatch Started()
    {
        var watch = new GameEndWatch();
        watch.Started(Backflip);
        return watch;
    }
}
