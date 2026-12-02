using Vista.Core.Choreography;
using Vista.Core.Session;
using Xunit;

namespace Vista.Tests.Choreography;

public class TimelineLockTests
{
    [Theory]
    [InlineData(CameraMode.Off)]
    [InlineData(CameraMode.View)]
    [InlineData(CameraMode.Editing)]
    [InlineData(CameraMode.Live)]
    public void OutsideGposeItAsksForGposeWhateverTheMode(CameraMode mode) =>
        Assert.Equal(new TimelineLock(TimelineLock.OutsideGpose, Plays: false), TimelineLock.Of(mode, gposing: false));

    [Fact]
    public void InGposeOffAsksForViewOrEdit() =>
        Assert.Equal(new TimelineLock(TimelineLock.Off, Plays: false), TimelineLock.Of(CameraMode.Off, gposing: true));

    [Fact]
    public void LiveStillPlaysButAsksForViewOrEditToChangeActions() =>
        Assert.Equal(new TimelineLock(TimelineLock.Live, Plays: true), TimelineLock.Of(CameraMode.Live, gposing: true));

    [Theory]
    [InlineData(CameraMode.View)]
    [InlineData(CameraMode.Editing)]
    public void ViewAndEditInGposeHaveNoLock(CameraMode mode) => Assert.Null(TimelineLock.Of(mode, gposing: true));
}
