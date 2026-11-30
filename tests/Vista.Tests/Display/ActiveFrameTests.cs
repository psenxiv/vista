using System.Numerics;
using CsCheck;
using Vista.Core.Display;
using Xunit;
using static Vista.Tests.Fixtures;

namespace Vista.Tests.Display;

public class ActiveFrameTests
{
    private static readonly Vector2 Screen = new(1920f, 1080f);

    private static void AssertFrame(FrameRect frame, float minX, float minY, float maxX, float maxY)
    {
        Assert.Equal(minX, frame.Min.X, 1e-3f);
        Assert.Equal(minY, frame.Min.Y, 1e-3f);
        Assert.Equal(maxX, frame.Max.X, 1e-3f);
        Assert.Equal(maxY, frame.Max.Y, 1e-3f);
    }

    private static void AssertMasks(
        IReadOnlyList<FrameRect> masks,
        params (float MinX, float MinY, float MaxX, float MaxY)[] expected
    )
    {
        Assert.Equal(expected.Length, masks.Count);
        for (var i = 0; i < expected.Length; i++)
            AssertFrame(masks[i], expected[i].MinX, expected[i].MinY, expected[i].MaxX, expected[i].MaxY);
    }

    [Fact]
    public void CinemaIsTwoPointThreeNineToOneCentredAndRounded()
    {
        // 1920 / 2.39 = 803.347 high, so y runs 138.326 to 941.674, rounded to 138 and 942.
        var frame = ActiveFrame.Of(AspectChoice.Cinema, 0f, 0f, Screen);
        AssertFrame(frame, 0f, 138f, 1920f, 942f);
        AssertMasks(ActiveFrame.Masks(frame, Screen), (0f, 0f, 1920f, 138f), (0f, 942f, 1920f, 1080f));
    }

    [Fact]
    public void FlatIsOnePointEightFiveToOne()
    {
        // 1920 / 1.85 = 1037.838 high, so y runs 21.081 to 1058.919, rounded to 21 and 1059.
        AssertFrame(ActiveFrame.Of(AspectChoice.Flat, 0f, 0f, Screen), 0f, 21f, 1920f, 1059f);
    }

    [Fact]
    public void WideIsTheWholeOfASixteenByNineScreen()
    {
        var frame = ActiveFrame.Of(AspectChoice.Wide, 0f, 0f, Screen);
        AssertFrame(frame, 0f, 0f, 1920f, 1080f);
        Assert.Empty(ActiveFrame.Masks(frame, Screen));
    }

    [Fact]
    public void TallIsNineBySixteenWithAMaskEitherSide()
    {
        // 1080 * 9 / 16 = 607.5 wide, so x runs 656.25 to 1263.75, rounded to 656 and 1264.
        var frame = ActiveFrame.Of(AspectChoice.Tall, 0f, 0f, Screen);
        AssertFrame(frame, 656f, 0f, 1264f, 1080f);
        AssertMasks(ActiveFrame.Masks(frame, Screen), (0f, 0f, 656f, 1080f), (1264f, 0f, 1920f, 1080f));
    }

    [Fact]
    public void ACustomRatioOfOneIsASquareOfTheScreensHeight()
    {
        // 1080 * 1 wide, so x runs (1920 - 1080) / 2 = 420 to 1500.
        AssertFrame(ActiveFrame.Of(AspectChoice.CustomRatio, 1f, 0f, Screen), 420f, 0f, 1500f, 1080f);
    }

    // Held to 0.25: 1080 * 0.25 = 270 wide, so x runs (1920 - 270) / 2 = 825 to 1095.
    // Held to 4: 1920 / 4 = 480 high, so y runs (1080 - 480) / 2 = 300 to 780.
    // Not a number gives 2: 1920 / 2 = 960 high, so y runs 60 to 1020.
    [Theory]
    [InlineData(0.1f, 825f, 0f, 1095f, 1080f)]
    [InlineData(9f, 0f, 300f, 1920f, 780f)]
    [InlineData(float.NaN, 0f, 60f, 1920f, 1020f)]
    public void ACustomRatioOutOfRangeFramesAsTheRatioItIsHeldTo(
        float ratio,
        float minX,
        float minY,
        float maxX,
        float maxY
    ) => AssertFrame(ActiveFrame.Of(AspectChoice.CustomRatio, ratio, 0f, Screen), minX, minY, maxX, maxY);

    [Fact]
    public void CustomBarsTakeTheirHeightOffTheTopAndBottom()
    {
        // 100 off each end: y runs 100 to 1080 - 100 = 980.
        var frame = ActiveFrame.Of(AspectChoice.CustomBars, 0f, 100f, Screen);
        AssertFrame(frame, 0f, 100f, 1920f, 980f);
        AssertMasks(ActiveFrame.Masks(frame, Screen), (0f, 0f, 1920f, 100f), (0f, 980f, 1920f, 1080f));
    }

    [Fact]
    public void CustomBarsNeverTakeMoreThanFortyFivePercentOfTheHeightEach()
    {
        // 1000 is more than 0.45 * 1080 = 486, so y runs 486 to 594.
        AssertFrame(ActiveFrame.Of(AspectChoice.CustomBars, 0f, 1000f, Screen), 0f, 486f, 1920f, 594f);
    }

    [Fact]
    public void CustomBarsOfZeroAreTheWholeScreen()
    {
        var frame = ActiveFrame.Of(AspectChoice.CustomBars, 0f, 0f, Screen);
        AssertFrame(frame, 0f, 0f, 1920f, 1080f);
        Assert.Empty(ActiveFrame.Masks(frame, Screen));
    }

    [Fact]
    public void CustomBarsThatAreNotANumberUseTheDefault()
    {
        AssertFrame(ActiveFrame.Of(AspectChoice.CustomBars, 0f, float.NaN, Screen), 0f, 100f, 1920f, 980f);
    }

    [Theory]
    [InlineData(AspectChoice.None)]
    [InlineData((AspectChoice)99)]
    public void NoChoiceFramesTheWholeScreen(AspectChoice choice)
    {
        var frame = ActiveFrame.Of(choice, 2f, 100f, Screen);
        AssertFrame(frame, 0f, 0f, 1920f, 1080f);
        Assert.Empty(ActiveFrame.Masks(frame, Screen));
    }

    [Theory]
    [InlineData(AspectChoice.None, "None")]
    [InlineData(AspectChoice.Cinema, "2.39:1")]
    [InlineData(AspectChoice.Flat, "1.85:1")]
    [InlineData(AspectChoice.Wide, "16:9")]
    [InlineData(AspectChoice.Tall, "9:16")]
    [InlineData(AspectChoice.CustomRatio, "Custom ratio")]
    [InlineData(AspectChoice.CustomBars, "Custom bars")]
    public void EveryChoiceHasItsLabel(AspectChoice choice, string label) =>
        Assert.Equal(label, ActiveFrame.Label(choice));

    [Fact]
    public void AnUndefinedChoiceHasNoLabel() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => ActiveFrame.Label((AspectChoice)99));

    [Fact]
    public void AnUndefinedChoiceIsKnownAsNone()
    {
        Assert.Equal(AspectChoice.None, ActiveFrame.Known((AspectChoice)99));
        Assert.Equal(AspectChoice.CustomBars, ActiveFrame.Known(AspectChoice.CustomBars));
    }

    [Theory]
    [InlineData(0.25f, 0.25f)]
    [InlineData(1.5f, 1.5f)]
    [InlineData(4f, 4f)]
    [InlineData(0.1f, 0.25f)]
    [InlineData(9f, 4f)]
    [InlineData(float.NaN, 2f)]
    public void ARatioIsHeldBetweenAQuarterAndFour(float ratio, float expected) =>
        Assert.Equal(expected, ActiveFrame.ClampRatio(ratio), 1e-6f);

    [Theory]
    [InlineData(0f, 0f)]
    [InlineData(300f, 300f)]
    [InlineData(1000f, 1000f)]
    [InlineData(-5f, 0f)]
    [InlineData(2000f, 1000f)]
    [InlineData(float.NaN, 100f)]
    public void BarsAreHeldBetweenZeroAndAThousand(float bars, float expected) =>
        Assert.Equal(expected, ActiveFrame.ClampBars(bars), 1e-6f);

    private static readonly Gen<AspectChoice> AnyChoice = Gen.Int[0, 6].Select(i => (AspectChoice)i);

    [Fact]
    [Trait("Category", "Property")]
    public void TheFrameAndItsMasksCoverTheScreenExactlyOnce()
    {
        (
            from choice in AnyChoice
            from ratio in Gen.Float[ActiveFrame.MinRatio, ActiveFrame.MaxRatio]
            from bars in Gen.Float[ActiveFrame.MinBars, ActiveFrame.MaxBars]
            from width in Gen.Int[1, 8000]
            from height in Gen.Int[1, 8000]
            select (choice, ratio, bars, Screen: new Vector2(width, height))
        ).Sample(
            input =>
            {
                var frame = ActiveFrame.Of(input.choice, input.ratio, input.bars, input.Screen);
                Assert.True(frame.Min.X >= 0f && frame.Min.Y >= 0f);
                Assert.True(frame.Max.X <= input.Screen.X && frame.Max.Y <= input.Screen.Y);
                Assert.True(frame.Max.X >= frame.Min.X && frame.Max.Y >= frame.Min.Y);
                var covered = Area(frame);
                foreach (var mask in ActiveFrame.Masks(frame, input.Screen))
                    covered += Area(mask);

                Assert.Equal((double)input.Screen.X * input.Screen.Y, covered, 1e-1);
            },
            iter: 1000,
            print: Kept<(AspectChoice choice, float ratio, float bars, Vector2 Screen)>(input =>
                $"{input.choice}, ratio {input.ratio}, bars {input.bars}, screen {input.Screen}"
            )
        );
    }

    private static double Area(FrameRect rect) => (double)(rect.Max.X - rect.Min.X) * (rect.Max.Y - rect.Min.Y);
}
