#if DEBUG
using Vista.Core.SelfTest;
using Xunit;

namespace Vista.Tests.SelfTest;

public class SelfTestTimelineRulesTests
{
    [Fact]
    public void ATargetStillHeldASecondAfterTheWindowClosedPasses() =>
        Assert.Equal(
            SelfTestResult.Pass("window closed", "the lead's target still held 1.00 s after"),
            SelfTestTimelineRules.WindowClosed(1.0, 0xC9, 0xC9, 0xC9)
        );

    [Fact]
    public void ATargetLostOrNotReadFails()
    {
        Assert.Equal(
            SelfTestResult.Fail("window closed", "1.02 s after, target E0000000, expected C9"),
            SelfTestTimelineRules.WindowClosed(1.02, 0xC9, 0xC9, 0xE0000000)
        );
        Assert.Equal(
            SelfTestResult.Fail("window closed", "1.02 s after, target not read"),
            SelfTestTimelineRules.WindowClosed(1.02, 0xC9, 0xC9, null)
        );
    }

    [Fact]
    public void ATargetNotHeldBeforehandProvesNothingAndFails() =>
        Assert.Equal(
            SelfTestResult.Fail("window closed", "before it closed, target not read"),
            SelfTestTimelineRules.WindowClosed(1.0, 0xC9, null, 0xC9)
        );

    [Fact]
    public void ReadTooSoonFails() =>
        Assert.Equal(
            SelfTestResult.Fail("window closed", "read 0.99 s after it closed, expected at least 1 s"),
            SelfTestTimelineRules.WindowClosed(0.99, 0xC9, 0xC9, 0xC9)
        );
}
#endif
