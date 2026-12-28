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

    [Theory]
    // In GPose with a listed actor selected and nothing blocking, only the mode decides, and it has to be Edit.
    [InlineData(CameraMode.Editing, true, false, true, CameraStart.Now)]
    [InlineData(CameraMode.View, true, false, true, CameraStart.OnlyInEdit)]
    [InlineData(CameraMode.Live, true, false, true, CameraStart.OnlyInEdit)]
    [InlineData(CameraMode.Off, true, false, true, CameraStart.OnlyInEdit)]
    // Outside GPose, blocked, or with no listed actor selected, Edit wouldn't help either.
    [InlineData(CameraMode.Editing, false, false, true, CameraStart.Never)]
    [InlineData(CameraMode.View, false, false, true, CameraStart.Never)]
    [InlineData(CameraMode.Editing, true, true, true, CameraStart.Never)]
    [InlineData(CameraMode.View, true, true, true, CameraStart.Never)]
    [InlineData(CameraMode.Editing, true, false, false, CameraStart.Never)]
    [InlineData(CameraMode.View, true, false, false, CameraStart.Never)]
    public void AStartIsBroughtToTheCameraOnlyInEdit(
        CameraMode mode,
        bool gposing,
        bool blocked,
        bool listed,
        CameraStart expected
    ) => Assert.Equal(expected, TimelineLock.StartToCamera(mode, gposing, blocked, listed));
}
