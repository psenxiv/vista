using System.Numerics;
using Vista.Core.Display;
using Xunit;

namespace Vista.Tests.Display;

public class FrameGuidesTests
{
    private const float Tolerance = 1e-3f;

    private static void AssertLine(FrameLine line, float fromX, float fromY, float toX, float toY)
    {
        Assert.Equal(fromX, line.From.X, Tolerance);
        Assert.Equal(fromY, line.From.Y, Tolerance);
        Assert.Equal(toX, line.To.X, Tolerance);
        Assert.Equal(toY, line.To.Y, Tolerance);
    }

    private static readonly FrameRect Frame = new(Vector2.Zero, new Vector2(900f, 600f));

    [Fact]
    public void ThirdsAreTwoUprightAndTwoLevelLines()
    {
        // 900 / 3 = 300 and 600 across; 600 / 3 = 200 and 400 down.
        var lines = FrameGuides.Thirds(Frame);
        Assert.Equal(4, lines.Count);
        AssertLine(lines[0], 300f, 0f, 300f, 600f);
        AssertLine(lines[1], 600f, 0f, 600f, 600f);
        AssertLine(lines[2], 0f, 200f, 900f, 200f);
        AssertLine(lines[3], 0f, 400f, 900f, 400f);
    }

    [Fact]
    public void ThirdsFollowAFrameThatDoesNotStartAtTheCorner()
    {
        // (100, 50)-(400, 350) is 300 square: thirds at 100 and 200 in.
        var lines = FrameGuides.Thirds(new FrameRect(new Vector2(100f, 50f), new Vector2(400f, 350f)));
        AssertLine(lines[0], 200f, 50f, 200f, 350f);
        AssertLine(lines[1], 300f, 50f, 300f, 350f);
        AssertLine(lines[2], 100f, 150f, 400f, 150f);
        AssertLine(lines[3], 100f, 250f, 400f, 250f);
    }

    [Fact]
    public void TheCrosshairsArmsAreEachTwoAndAHalfPercentOfTheShorterSide()
    {
        // The shorter side is 600, so each arm is 0.025 * 600 = 15; the centre is (450, 300).
        var lines = FrameGuides.Crosshair(Frame);
        Assert.Equal(2, lines.Count);
        AssertLine(lines[0], 435f, 300f, 465f, 300f);
        AssertLine(lines[1], 450f, 285f, 450f, 315f);
    }

    [Fact]
    public void TheBorderIsTheFramesFourSidesClockwise()
    {
        var lines = FrameGuides.Border(Frame);
        Assert.Equal(4, lines.Count);
        AssertLine(lines[0], 0f, 0f, 900f, 0f);
        AssertLine(lines[1], 900f, 0f, 900f, 600f);
        AssertLine(lines[2], 900f, 600f, 0f, 600f);
        AssertLine(lines[3], 0f, 600f, 0f, 0f);
    }

    [Fact]
    public void TheSafeAreaTopSideIsDashesEveryFourteenPixels()
    {
        // 90% of (1000, 500) is (900, 450), inset 50 and 25: the top runs x = 50 to 950 at y = 25.
        // Dashes of 8 with gaps of 6 start every 14 from 50: starts below 900 are 0, 14, ..., 64 * 14 = 896, so 65 of them.
        var top = FrameGuides
            .SafeArea(new FrameRect(Vector2.Zero, new Vector2(1000f, 500f)))
            .Where(line => MathF.Abs(line.From.Y - 25f) < Tolerance && MathF.Abs(line.To.Y - 25f) < Tolerance)
            .ToList();
        Assert.Equal(65, top.Count);
        AssertLine(top[0], 50f, 25f, 58f, 25f);
        AssertLine(top[1], 64f, 25f, 72f, 25f);
        // The last starts at 50 + 896 = 946 and is clipped from 954 to the corner at 950.
        AssertLine(top[64], 946f, 25f, 950f, 25f);
    }

    [Fact]
    public void TheSafeAreaRunsClockwiseAndEveryDashLiesOnItsSides()
    {
        // Sides are 900, 450, 900 and 450 long: starts below each give 65, 33, 65 and 33 dashes.
        var dashes = FrameGuides.SafeArea(new FrameRect(Vector2.Zero, new Vector2(1000f, 500f)));
        Assert.Equal(65 + 33 + 65 + 33, dashes.Count);
        AssertLine(dashes[65], 950f, 25f, 950f, 33f);
        AssertLine(dashes[65 + 33], 950f, 475f, 942f, 475f);
        AssertLine(dashes[65 + 33 + 65], 50f, 475f, 50f, 467f);
    }

    [Theory]
    [InlineData(0.5f, 0.5f)]
    [InlineData(5f, 5f)]
    [InlineData(1.5f, 1.5f)]
    [InlineData(0.1f, 0.5f)]
    [InlineData(9f, 5f)]
    [InlineData(float.NaN, 1.5f)]
    public void ThicknessIsHeldBetweenHalfAndFivePixels(float thickness, float expected) =>
        Assert.Equal(expected, FrameGuides.ClampThickness(thickness), 1e-6f);

    [Theory]
    [InlineData(0f, 0f)]
    [InlineData(1f, 1f)]
    [InlineData(0.25f, 0.25f)]
    [InlineData(-1f, 0f)]
    [InlineData(2f, 1f)]
    [InlineData(float.NaN, 0.5f)]
    public void OpacityIsHeldBetweenNothingAndFull(float opacity, float expected) =>
        Assert.Equal(expected, FrameGuides.ClampOpacity(opacity), 1e-6f);

    [Theory]
    [InlineData(0f, 0f)]
    [InlineData(0.25f, 25f)]
    [InlineData(1f, 100f)]
    public void TheSliderShowsTheOpacityAsAPercentage(float opacity, float expected) =>
        Assert.Equal(expected, FrameGuides.Percent(opacity), 1e-4f);

    [Theory]
    [InlineData(0f, 0f)]
    [InlineData(25f, 0.25f)]
    [InlineData(100f, 1f)]
    [InlineData(-10f, 0f)]
    [InlineData(150f, 1f)]
    [InlineData(float.NaN, 0.5f)]
    public void APercentageGivesAnOpacityWithinRange(float percent, float expected) =>
        Assert.Equal(expected, FrameGuides.FromPercent(percent), 1e-6f);

    [Fact]
    public void NothingIsDrawnWithNoAspectRatioAndNoGuides() =>
        Assert.Empty(FrameGuides.Lines(Frame, AspectChoice.None, thirds: false, crosshair: false, safeArea: false));

    [Theory]
    [InlineData(AspectChoice.Cinema)]
    [InlineData(AspectChoice.Flat)]
    [InlineData(AspectChoice.Wide)]
    [InlineData(AspectChoice.Tall)]
    [InlineData(AspectChoice.CustomRatio)]
    [InlineData(AspectChoice.CustomBars)]
    public void EveryAspectRatioButNoneDrawsTheBorder(AspectChoice choice)
    {
        // The border is the frame's four sides, from the top one at y = 0 to the left one at x = 0.
        var lines = FrameGuides.Lines(Frame, choice, thirds: false, crosshair: false, safeArea: false);
        Assert.Equal(4, lines.Count);
        AssertLine(lines[0], 0f, 0f, 900f, 0f);
        AssertLine(lines[3], 0f, 600f, 0f, 0f);
    }

    [Fact]
    public void AnUnknownAspectRatioDrawsNoBorder() =>
        Assert.Empty(FrameGuides.Lines(Frame, (AspectChoice)99, thirds: false, crosshair: false, safeArea: false));

    [Fact]
    public void EachGuideShowsWithoutAnAspectRatio()
    {
        // Thirds start at 900 / 3 = 300; each arm is 0.025 * 600 = 15 from the centre (450, 300); 5% of (900, 600) is (45, 30).
        var thirds = FrameGuides.Lines(Frame, AspectChoice.None, thirds: true, crosshair: false, safeArea: false);
        Assert.Equal(4, thirds.Count);
        AssertLine(thirds[0], 300f, 0f, 300f, 600f);

        var crosshair = FrameGuides.Lines(Frame, AspectChoice.None, thirds: false, crosshair: true, safeArea: false);
        Assert.Equal(2, crosshair.Count);
        AssertLine(crosshair[0], 435f, 300f, 465f, 300f);

        var safeArea = FrameGuides.Lines(Frame, AspectChoice.None, thirds: false, crosshair: false, safeArea: true);
        AssertLine(safeArea[0], 45f, 30f, 53f, 30f);
    }

    [Fact]
    public void TheBorderAndEveryGuideAreDrawnTogether()
    {
        // 4 + 4 + 2, then the safe area's dashes every 14 px on sides of 810 and 540: 58 (57 * 14 = 798 < 810) and 39 (38 * 14 = 532 < 540), each twice.
        var lines = FrameGuides.Lines(Frame, AspectChoice.Cinema, thirds: true, crosshair: true, safeArea: true);
        Assert.Equal(10 + (2 * (58 + 39)), lines.Count);
        AssertLine(lines[4], 300f, 0f, 300f, 600f);
        AssertLine(lines[8], 435f, 300f, 465f, 300f);
        AssertLine(lines[10], 45f, 30f, 53f, 30f);
    }

    [Theory]
    [InlineData(0f, 0x00000000u)]
    [InlineData(1f, 0xFF000000u)]
    // 0.5 * 255 = 127.5, which rounds away from zero to 128 = 0x80.
    [InlineData(0.5f, 0x80000000u)]
    public void TheMaskIsBlackWithTheOpacityAsItsAlpha(float opacity, uint colour) =>
        Assert.Equal(colour, FrameGuides.MaskColour(opacity));
}
