#if DEBUG
using Vista.Core.SelfTest;
using Vista.Core.Session;
using Xunit;

namespace Vista.Tests.SelfTest;

public class SelfTestLockTests
{
    [Theory]
    [InlineData(false, false, false)]
    [InlineData(false, true, false)]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    public void OnlyTheRunsOwnActionsGetThroughWhileItRuns(bool running, bool acting, bool blocks) =>
        Assert.Equal(blocks, SelfTestLock.Blocks(running, acting));

    [Theory]
    [InlineData(LiveUi.ShowAll)]
    [InlineData(LiveUi.HideGame)]
    [InlineData(LiveUi.HideAll)]
    public void LiveHidesNothingDuringARunAndWhatWasChosenOutsideOne(LiveUi chosen)
    {
        Assert.Equal(LiveUi.ShowAll, SelfTestLock.WhenLive(running: true, chosen));
        Assert.Equal(chosen, SelfTestLock.WhenLive(running: false, chosen));
    }

    [Fact]
    public void ARunTurnsOnlyTheStartSlateOff()
    {
        var chosen = new SlateSettings(Start: true, CountIn: 3, End: true, FlashMilliseconds: 200, Chimes: true);

        Assert.Equal(new SlateSettings(false, 3, true, 200, true), SelfTestLock.Slates(running: true, chosen));
        Assert.Equal(new SlateSettings(true, 3, true, 200, true), SelfTestLock.Slates(running: false, chosen));
    }
}
#endif
