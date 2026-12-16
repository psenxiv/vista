using Vista.Core.Display;
using Xunit;

namespace Vista.Tests.Display;

public class CameraSizeTests
{
    [Fact]
    public void CamerasStartOneYalmDeep() => Assert.Equal(1f, CameraSize.Default);

    [Theory]
    [InlineData(2f, 2f)]
    [InlineData(0.25f, 0.25f)]
    [InlineData(4f, 4f)]
    [InlineData(0.1f, 0.25f)]
    [InlineData(-1f, 0.25f)]
    [InlineData(5f, 4f)]
    [InlineData(float.NaN, 1f)]
    [InlineData(float.PositiveInfinity, 1f)]
    [InlineData(float.NegativeInfinity, 1f)]
    public void ASizeIsHeldBetweenAQuarterAndFourTimesTheDefault(float size, float expected)
    {
        // A quarter of 1 is 0.25 and four times is 4; a size that isn't a number goes back to 1.
        Assert.Equal(expected, CameraSize.Clamp(size));
    }

    [Theory]
    [InlineData(1f, 100f)]
    [InlineData(0.25f, 25f)]
    [InlineData(4f, 400f)]
    [InlineData(1.5f, 150f)]
    public void TheSliderShowsASizeAsAPercentageOfTheDefault(float size, float expected)
    {
        // 1 is 100% of itself, 0.25 is a quarter of it, 4 is four times, and 1.5 is one and a half times.
        Assert.Equal(expected, CameraSize.Percent(size), 1e-4f);
    }

    [Theory]
    [InlineData(100f, 1f)]
    [InlineData(25f, 0.25f)]
    [InlineData(400f, 4f)]
    [InlineData(150f, 1.5f)]
    [InlineData(10f, 0.25f)]
    [InlineData(800f, 4f)]
    [InlineData(float.NaN, 1f)]
    public void APercentageGivesASizeWithinRange(float percent, float expected)
    {
        // 100% of 1 is 1, 25% is 0.25, 400% is 4 and 150% is 1.5; 10% (0.1) and 800% (8) are held at 0.25 and 4, and not a number gives 1.
        Assert.Equal(expected, CameraSize.FromPercent(percent), 1e-4f);
    }
}
