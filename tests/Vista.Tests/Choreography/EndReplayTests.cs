using Vista.Core.Choreography;
using Xunit;

namespace Vista.Tests.Choreography;

public class EndReplayTests
{
    [Fact]
    public void HeldStillOneTheGameEndedIsReplayedOnceAStart()
    {
        var replay = Played();

        Assert.True(replay.Replays(held: true, plays: false));
        replay.Started(replay: true);
        replay.Saw();
        Assert.False(replay.Replays(held: true, plays: false));
    }

    [Fact]
    public void OneTheGameStillPlaysIsNotReplayed() => Assert.False(Played().Replays(held: true, plays: true));

    [Fact]
    public void PlayingOnOneTheGameEndedIsLeft() => Assert.False(Played().Replays(held: false, plays: false));

    [Fact]
    public void AStartTheGameHasNotPlayedYetIsNotTakenForAnEnd()
    {
        var replay = new EndReplay();
        replay.Started(replay: false);

        Assert.False(replay.Replays(held: true, plays: false));
    }

    [Fact]
    public void AStartThatIsNotAReplayAllowsAnother()
    {
        var replay = Played();
        replay.Started(replay: true);
        replay.Started(replay: false);
        replay.Saw();

        Assert.True(replay.Replays(held: true, plays: false));
    }

    [Fact]
    public void AStartForgetsTheGamePlayingTheOneBefore()
    {
        var replay = Played();
        replay.Started(replay: false);

        Assert.False(replay.Replays(held: true, plays: false));
    }

    private static EndReplay Played()
    {
        var replay = new EndReplay();
        replay.Started(replay: false);
        replay.Saw();
        return replay;
    }
}
