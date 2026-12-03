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

    [Theory]
    // Walk reads with its pace in steps a second to one decimal, after the others.
    [InlineData(0f, 0f, 0.4f, 1.8f, "Walk 40% at 1.8 steps/s")]
    [InlineData(0.4f, 0.2f, 0.5f, 2.76f, "Handheld 40%, Shake 20%, Walk 50% at 2.8 steps/s")]
    [InlineData(0f, 0.2f, 1f, 1f, "Shake 20%, Walk 100% at 1.0 steps/s")]
    // A pace without Walk is left out.
    [InlineData(0.4f, 0f, 0f, 2.5f, "Handheld 40%")]
    [InlineData(0f, 0f, 0f, 2.5f, "Effects")]
    public void TheSummaryGivesWalksPace(float handheld, float shake, float walk, float pace, string summary)
    {
        Assert.Equal(summary, EffectsText.Summary(new CameraEffects(handheld, shake, walk, pace)));
    }

    [Fact]
    public void ASummaryShowsWholePercent()
    {
        // 0.333 is 33.3%, shown as 33%; 0.006 is 0.6%, shown as 1%.
        Assert.Equal("Handheld 33%, Shake 1%", EffectsText.Summary(new CameraEffects(0.333f, 0.006f)));
    }
}
