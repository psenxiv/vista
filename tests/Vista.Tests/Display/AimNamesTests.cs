using Vista.Core.Display;
using Vista.Core.Tracks.Aiming;
using Xunit;

namespace Vista.Tests.Display;

public class AimNamesTests
{
    [Theory]
    [InlineData(AimMode.AimKeys, "Recorded aim")]
    [InlineData(AimMode.PathTangent, "Direction of travel")]
    [InlineData(AimMode.LookAt, "Look At")]
    [InlineData(AimMode.WatchTarget, "Watch Target")]
    [InlineData(AimMode.FollowTarget, "Follow Target")]
    public void EachAimHasItsName(AimMode aim, string name) => Assert.Equal(name, AimNames.Name(aim));
}
