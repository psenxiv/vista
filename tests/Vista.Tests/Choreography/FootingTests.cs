using Vista.Core.Choreography;
using Xunit;

namespace Vista.Tests.Choreography;

public class FootingTests
{
    [Theory]
    // 1.9 above and 1.9 below the line are within 2, and 2 itself is no more than 2.
    [InlineData(11.9f, 11.9f)]
    [InlineData(8.1f, 8.1f)]
    [InlineData(12f, 12f)]
    [InlineData(8f, 8f)]
    // 2.1 above or below is out of reach, so the line's 10.
    [InlineData(12.1f, 10f)]
    [InlineData(7.9f, 10f)]
    public void TheGroundCountsWithinTwoYalmsOfTheLine(float ground, float height) =>
        Assert.Equal(height, Footing.Height(10f, ground), 0.001f);

    [Fact]
    public void WithNoGroundTheHeightIsTheLines() => Assert.Equal(10f, Footing.Height(10f, null), 0.001f);
}
