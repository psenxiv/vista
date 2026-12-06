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

    [Theory]
    // 0.04 above the ground is within 0.05, so on it; 0.06 above floats; below it is on it.
    [InlineData(10.04f, 10f, false)]
    [InlineData(10.06f, 10f, true)]
    [InlineData(9f, 10f, false)]
    public void APlaceFloatsMoreThanAHairAboveTheGround(float y, float ground, bool floats) =>
        Assert.Equal(floats, Footing.Floats(y, ground));

    [Fact]
    public void APlaceWithNoGroundUnderItIsOnIt() => Assert.False(Footing.Floats(50f, null));

    [Theory]
    // Moved level, it keeps what it was; raised 1 over ground at 10, it floats; lowered onto the ground, it's on it.
    [InlineData(true, 11f, 11f, true)]
    [InlineData(false, 11f, 11f, false)]
    [InlineData(false, 10f, 10f, false)]
    [InlineData(false, 10f, 11f, true)]
    [InlineData(true, 11f, 10f, false)]
    public void APlaceFloatsOnceItsRaisedAndLandsOnceItsLowered(bool floated, float from, float to, bool floats) =>
        Assert.Equal(floats, Footing.FloatsAfter(floated, from, to, 10f));
}
