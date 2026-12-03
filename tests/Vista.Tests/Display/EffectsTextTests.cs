using Vista.Core.Display;
using Vista.Core.Tracks.Effects;
using Xunit;

namespace Vista.Tests.Display;

public class EffectsTextTests
{
    [Theory]
    // Each amount set reads as its name and whole percent: 0.4 is 40%, 0.2 is 20%.
    [InlineData(0.4f, 0.2f, "Handheld 40%, Shake 20%")]
    [InlineData(1f, 1f, "Handheld 100%, Shake 100%")]
    // An amount at 0 is left out.
    [InlineData(0.4f, 0f, "Handheld 40%")]
    [InlineData(0f, 0.2f, "Shake 20%")]
    // Nothing set reads as the menu's title.
    [InlineData(0f, 0f, "Effects")]
    public void TheSummaryNamesOnlyWhatIsSet(float handheld, float shake, string summary)
    {
        Assert.Equal(summary, EffectsText.Summary(new CameraEffects(handheld, shake)));
    }

    [Fact]
    public void ASummaryShowsWholePercent()
    {
        // 0.333 is 33.3%, shown as 33%; 0.006 is 0.6%, shown as 1%.
        Assert.Equal("Handheld 33%, Shake 1%", EffectsText.Summary(new CameraEffects(0.333f, 0.006f)));
    }
}
