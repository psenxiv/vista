using Vista.Core.Session;
using Xunit;

namespace Vista.Tests.Session;

public class LiveUiRulesTests
{
    [Theory]
    [InlineData(LiveUi.ShowAll, "Show all UI", "When Live: Show all UI")]
    [InlineData(LiveUi.HideGame, "Hide game UI", "When Live: Hide game UI")]
    [InlineData(LiveUi.HideAll, "Hide all UI", "When Live: Hide all UI")]
    public void EachChoiceHasItsLabelAndTheTooltipPutsTheHeadingBeforeIt(LiveUi ui, string label, string tooltip)
    {
        Assert.Equal(label, LiveUiRules.Label(ui));
        Assert.Equal(tooltip, LiveUiRules.Tooltip(ui));
    }

    [Fact]
    public void AnUnknownChoiceHasNoLabel()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => LiveUiRules.Label((LiveUi)99));
    }

    [Theory]
    [InlineData(LiveUi.ShowAll, false)]
    [InlineData(LiveUi.HideGame, true)]
    [InlineData(LiveUi.HideAll, true)]
    public void OnlyShowAllLeavesTheGameUiUp(LiveUi ui, bool hides)
    {
        Assert.Equal(hides, LiveUiRules.HidesGameUi(ui));
    }

    // Vista's windows stay only for Hide game UI, and only while Vista hid the UI: the game's own hide key hides them as before.
    [Theory]
    [InlineData(LiveUi.ShowAll, true, false)]
    [InlineData(LiveUi.HideGame, true, true)]
    [InlineData(LiveUi.HideGame, false, false)]
    [InlineData(LiveUi.HideAll, true, false)]
    public void VistasWindowsStayOnlyForHideGameUiWhileVistaHidIt(LiveUi ui, bool hiddenByVista, bool keeps)
    {
        Assert.Equal(keeps, LiveUiRules.KeepsWindows(ui, hiddenByVista));
    }

    // Vista stops drawing its windows only for Hide all UI, and only while Vista hid the UI.
    [Theory]
    [InlineData(LiveUi.ShowAll, true, false)]
    [InlineData(LiveUi.HideGame, true, false)]
    [InlineData(LiveUi.HideAll, true, true)]
    [InlineData(LiveUi.HideAll, false, false)]
    public void VistasWindowsHideOnlyForHideAllUiWhileVistaHidIt(LiveUi ui, bool hiddenByVista, bool hides)
    {
        Assert.Equal(hides, LiveUiRules.HidesWindows(ui, hiddenByVista));
    }

    [Theory]
    [InlineData(false, LiveUi.ShowAll)]
    [InlineData(true, LiveUi.HideAll)]
    public void TheOldSettingCarriesOverAsShowAllOrHideAll(bool hide, LiveUi ui)
    {
        Assert.Equal(ui, LiveUiRules.FromLegacy(hide));
    }

    // Vista keeps drawing for its own windows under Hide game UI, or for the slate whatever is hidden.
    [Theory]
    [InlineData(LiveUi.ShowAll, false, false, false)]
    [InlineData(LiveUi.ShowAll, false, true, true)]
    [InlineData(LiveUi.ShowAll, true, false, false)]
    [InlineData(LiveUi.ShowAll, true, true, true)]
    [InlineData(LiveUi.HideGame, false, false, false)]
    [InlineData(LiveUi.HideGame, false, true, true)]
    [InlineData(LiveUi.HideGame, true, false, true)]
    [InlineData(LiveUi.HideGame, true, true, true)]
    [InlineData(LiveUi.HideAll, false, false, false)]
    [InlineData(LiveUi.HideAll, false, true, true)]
    [InlineData(LiveUi.HideAll, true, false, false)]
    [InlineData(LiveUi.HideAll, true, true, true)]
    public void VistaKeepsDrawingForItsWindowsOrTheSlate(LiveUi ui, bool hiddenByVista, bool slateReady, bool keeps)
    {
        Assert.Equal(keeps, LiveUiRules.KeepsDrawing(ui, hiddenByVista, slateReady));
    }

    // Hide all UI hides the windows while Vista hid the UI, and Hide game UI keeps them. Otherwise they go only with a game UI the player hid, which Dalamud does itself but for the slate keeping Vista drawing.
    [Theory]
    [InlineData(LiveUi.ShowAll, false, false, false, true)]
    [InlineData(LiveUi.ShowAll, false, false, true, true)]
    [InlineData(LiveUi.ShowAll, false, true, false, true)]
    [InlineData(LiveUi.ShowAll, false, true, true, false)]
    [InlineData(LiveUi.ShowAll, true, false, false, true)]
    [InlineData(LiveUi.ShowAll, true, false, true, true)]
    [InlineData(LiveUi.ShowAll, true, true, false, true)]
    [InlineData(LiveUi.ShowAll, true, true, true, false)]
    [InlineData(LiveUi.HideGame, false, false, false, true)]
    [InlineData(LiveUi.HideGame, false, false, true, true)]
    [InlineData(LiveUi.HideGame, false, true, false, true)]
    [InlineData(LiveUi.HideGame, false, true, true, false)]
    [InlineData(LiveUi.HideGame, true, false, false, true)]
    [InlineData(LiveUi.HideGame, true, false, true, true)]
    [InlineData(LiveUi.HideGame, true, true, false, true)]
    [InlineData(LiveUi.HideGame, true, true, true, true)]
    [InlineData(LiveUi.HideAll, false, false, false, true)]
    [InlineData(LiveUi.HideAll, false, false, true, true)]
    [InlineData(LiveUi.HideAll, false, true, false, true)]
    [InlineData(LiveUi.HideAll, false, true, true, false)]
    [InlineData(LiveUi.HideAll, true, false, false, false)]
    [InlineData(LiveUi.HideAll, true, false, true, false)]
    [InlineData(LiveUi.HideAll, true, true, false, false)]
    [InlineData(LiveUi.HideAll, true, true, true, false)]
    public void TheSlateKeepingVistaDrawingBringsNoWindowsBack(
        LiveUi ui,
        bool hiddenByVista,
        bool gameUiHidden,
        bool slateReady,
        bool draws
    )
    {
        Assert.Equal(draws, LiveUiRules.DrawsWindows(ui, hiddenByVista, gameUiHidden, slateReady));
    }
}
