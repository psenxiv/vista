using Vista.Core.Choreography;
using Xunit;

namespace Vista.Tests.Choreography;

public class GameEndWatchTests
{
    private const double Tolerance = 1e-9;

    [Fact]
    public void NothingIsClampedBeforeTheGameEndsTheEmote()
    {
        var watch = new GameEndWatch();
        watch.Put(2.0);

        Assert.Equal(2.5, watch.Clamp(2.5), Tolerance);
    }

    [Fact]
    public void WhereTheGameEndedItHoldsWhileTheFramesItIsNotPlayedGoOn()
    {
        var watch = new GameEndWatch();
        watch.Put(2.0);

        // Last put at 2 s, the game ends it: the playhead at 2.5 s is past there, so it isn't revived, and is put at 2 − 0.1 = 1.9 s however many frames go by.
        for (var frame = 0; frame < 30; frame++)
            Assert.False(watch.Revives(2.5));
        Assert.Equal(1.9, watch.Clamp(2.5), Tolerance);
    }

    [Fact]
    public void DraggedBackBeforeWhereTheGameEndedItItIsRevivedOnce()
    {
        var watch = new GameEndWatch();
        watch.Put(2.0);
        watch.Revives(2.5);

        // 1.5 s is before the 2 s where it ended: revived, and not again until the game plays it.
        Assert.True(watch.Revives(1.5));
        Assert.False(watch.Revives(1.5));
        Assert.False(watch.Revives(1.0));
    }

    [Fact]
    public void PlayedAgainAndEndedEarlierTheEarlierEndCounts()
    {
        var watch = new GameEndWatch();
        watch.Put(2.0);
        watch.Revives(1.5);
        watch.Started();
        watch.Put(1.5);

        // Ended at 1.5 s this time, earlier than 2 s: 1.2 s is before it, and 1.8 s is put at 1.5 − 0.1 = 1.4 s.
        Assert.True(watch.Revives(1.2));
        Assert.Equal(1.4, watch.Clamp(1.8), Tolerance);
    }

    [Fact]
    public void AStartTheGameHasNotPlayedYetIsNotTakenForAnEnd()
    {
        var watch = new GameEndWatch();
        watch.Put(2.0);
        watch.Started();

        Assert.False(watch.Revives(1.0));
        Assert.Equal(2.5, watch.Clamp(2.5), Tolerance);
    }

    [Fact]
    public void ResettingForgetsWhereTheGameEndedIt()
    {
        var watch = new GameEndWatch();
        watch.Put(2.0);
        watch.Revives(1.5);

        watch.Reset();

        // Forgotten, and no longer revived: the same frame not played again revives it at 1.5 s, before the 2 s still last put.
        Assert.Equal(2.5, watch.Clamp(2.5), Tolerance);
        Assert.True(watch.Revives(1.5));
    }

    [Fact]
    public void AnEndNearTheBeginningIsNotPutBeforeIt()
    {
        var watch = new GameEndWatch();
        watch.Put(0.05);

        // Ended at 0.05 s: 0.05 − 0.1 is below the beginning, so it's put at 0.
        Assert.True(watch.Revives(0.0));
        Assert.Equal(0.0, watch.Clamp(0.0), Tolerance);
    }
}
