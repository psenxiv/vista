using System.Numerics;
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

    [Fact]
    public void AModelTurnedAQuarterAboutTheVerticalFacesAQuarter()
    {
        // A quarter turn about +Y is (0, sin π/4, 0, cos π/4), and 2·atan2(sin π/4, cos π/4) is π/2.
        var half = MathF.Sqrt(0.5f);
        Assert.Equal(MathF.PI / 2f, Turning.FacingOf(new Quaternion(0f, half, 0f, half)), 0.0001f);
        var rotation = Turning.ModelRotation(MathF.PI / 2f);
        Assert.Equal(0f, rotation.X, 0.0001f);
        Assert.Equal(half, rotation.Y, 0.0001f);
        Assert.Equal(0f, rotation.Z, 0.0001f);
        Assert.Equal(half, rotation.W, 0.0001f);
    }

    [Fact]
    public void ADrawOffsetTurnsWithTheActor()
    {
        // Turning (0, y, z) by r about +Y gives (z·sin r, y, z·cos r). The game's chair sit, measured in game on an actor
        // at r = −0.3255391: (0, −0.5, 0.42) was drawn at (0.42·sin r, −0.5, 0.42·cos r) = (−0.1343, −0.5, 0.3979).
        var offset = Turning.DrawOffset(new Vector3(0f, -0.5f, 0.42f), -0.3255391f);
        Assert.Equal(-0.1343f, offset.X, 0.001f);
        Assert.Equal(-0.5f, offset.Y, 0.001f);
        Assert.Equal(0.3979f, offset.Z, 0.001f);
    }

    [Fact]
    public void ADrawOffsetIsUnturnedAtNoRotation()
    {
        // sin 0 = 0 and cos 0 = 1, so the offset is as given.
        var offset = Turning.DrawOffset(new Vector3(0f, -0.5f, 0.42f), 0f);
        Assert.Equal(0f, offset.X, 0.001f);
        Assert.Equal(-0.5f, offset.Y, 0.001f);
        Assert.Equal(0.42f, offset.Z, 0.001f);
    }

    [Fact]
    public void AModelsFacingIsWrappedToHalfATurn()
    {
        // Three quarters about +Y is (0, sin 3π/4, 0, cos 3π/4) = (0, √½, 0, −√½): 2·atan2(√½, −√½) is 3π/2, which wraps to −π/2.
        var half = MathF.Sqrt(0.5f);
        Assert.Equal(-MathF.PI / 2f, Turning.FacingOf(new Quaternion(0f, half, 0f, -half)), 0.0001f);
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(1f)]
    [InlineData(-2.5f)]
    [InlineData(3f)]
    public void AModelRotationFacesItsRotation(float rotation) =>
        Assert.Equal(rotation, Turning.FacingOf(Turning.ModelRotation(rotation)), 0.0001f);
}
