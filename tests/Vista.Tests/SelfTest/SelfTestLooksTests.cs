#if DEBUG
using Vista.Core.SelfTest;
using Xunit;

namespace Vista.Tests.SelfTest;

public class SelfTestLooksTests
{
    private static SelfTestLooks Both() => new("Lead's target", "Lead's expression");

    [Fact]
    public void HeldFromHalfASecondAfterEachFlagPasses()
    {
        var looks = Both();
        looks.CheckTarget("Lead", 9.0, 0.0, 0xC9, 0xE0000000);
        looks.CheckTarget("Lead", 9.49, 0.49, 0xC9, 0xC9);
        looks.CheckTarget("Lead", 9.5, 0.5, 0xC9, 0xC9);
        looks.CheckFace("Lead", 9.9, 0.4, false);
        looks.CheckFace("Lead", 10.0, 0.5, true);

        Assert.Equal(
            SelfTestResult.Pass("target and expression", "2 frames; both targets and the expression held"),
            looks.Result()
        );
        Assert.Equal(
            "target and expression: first held 0.490 s after its flag (Lead's target), 0.500 s after its flag (Lead's expression); 0 of 2 failed",
            looks.Facts
        );
    }

    [Fact]
    public void AnotherTargetHalfASecondOnFails()
    {
        var looks = Both();
        looks.CheckTarget("Lead", 9.5, 0.5, 0xC9, 0xE0000000);

        Assert.Equal(
            SelfTestResult.Fail(
                "target and expression",
                "1 frame judged, 1 failed; first failure: Lead's target at 9.50 s: target E0000000, expected C9"
            ),
            looks.Result()
        );
        Assert.Equal(
            "target and expression: first held never (Lead's target), never (Lead's expression); 1 of 1 failed",
            looks.Facts
        );
    }

    [Fact]
    public void AMissingReadingOrFaceFails()
    {
        var unread = Both();
        unread.CheckTarget("Lead", 9.5, 0.5, 0xC9, null);
        Assert.EndsWith("Lead's target at 9.50 s: target not read", unread.Result().Detail, StringComparison.Ordinal);

        var plain = Both();
        plain.CheckFace("Lead", 10.0, 0.5, false);
        Assert.EndsWith("Lead's expression at 10.00 s: not shown", plain.Result().Detail, StringComparison.Ordinal);

        var faceless = Both();
        faceless.CheckFace("Lead", 10.0, 0.5, null);
        Assert.EndsWith("Lead's expression at 10.00 s: not read", faceless.Result().Detail, StringComparison.Ordinal);
    }

    [Fact]
    public void EachMustBeJudged()
    {
        var looks = Both();
        looks.CheckTarget("Lead", 9.5, 0.5, 0xC9, 0xC9);

        Assert.Equal(
            SelfTestResult.Fail("target and expression", "no frames judged for Lead's expression"),
            looks.Result()
        );
    }
}
#endif
