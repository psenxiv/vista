using System.Numerics;
using Vista.Core.Camera;
using Xunit;

namespace Vista.Tests.Camera;

public class CameraStateTests
{
    [Fact]
    public void ForwardIsTheUnitWayToTheLookAt() =>
        // From (1, 2, 3) to (1, 2, −7) is 10 along −z.
        Assert.Equal(
            new Vector3(0f, 0f, -1f),
            new CameraState(new Vector3(1f, 2f, 3f), new Vector3(1f, 2f, -7f), Vector3.UnitY, 1f).Forward
        );

    [Theory]
    // Each part moved by 0.001 against a tolerance of 0.002 is near, against 0.0005 isn't; the turns are 0.001 rad.
    [InlineData("position")]
    [InlineData("facing")]
    [InlineData("up")]
    [InlineData("fov")]
    public void NearFramesDifferByNoMoreThanTheTolerance(string part)
    {
        var frame = new CameraState(Vector3.Zero, new Vector3(0f, 0f, -10f), Vector3.UnitY, 1f);
        var turn = 0.001f;
        var moved = part switch
        {
            "position" => frame with { Position = new Vector3(0.001f, 0f, 0f), LookAt = new Vector3(0.001f, 0f, -10f) },
            "facing" => frame with { LookAt = new Vector3(10f * MathF.Sin(turn), 0f, -10f * MathF.Cos(turn)) },
            "up" => frame with { Up = new Vector3(MathF.Sin(turn), MathF.Cos(turn), 0f) },
            _ => frame with { Fov = 1.001f },
        };

        Assert.True(frame.Near(moved, 0.002f));
        Assert.False(frame.Near(moved, 0.0005f));
    }
}
