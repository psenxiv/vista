using Vista.Core.Choreography;
using Xunit;

namespace Vista.Tests.Choreography;

public class TurningTests
{
    [Theory]
    // Half a turn either way: an actor at 0 faces +Z, which is a camera's yaw of π, and one at 90° a camera's −90°.
    [InlineData(MathF.PI / 2f, -MathF.PI / 2f)]
    [InlineData(-MathF.PI / 4f, 3f * MathF.PI / 4f)]
    public void ARotationIsHalfATurnFromACamerasYaw(float rotation, float yaw)
    {
        Assert.Equal(yaw, Turning.YawOf(rotation), 0.0001f);
        Assert.Equal(rotation, Turning.RotationOf(yaw), 0.0001f);
    }

    [Fact]
    public void ARotationOfHalfATurnIsPi() => Assert.Equal(MathF.PI, Turning.RotationOf(0f), 0.0001f);
}
