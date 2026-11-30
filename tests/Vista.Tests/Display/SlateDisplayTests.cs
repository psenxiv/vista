using System.Numerics;
using Vista.Core.Display;
using Vista.Core.Session;
using Xunit;

namespace Vista.Tests.Display;

public class SlateDisplayTests
{
    private const float Tolerance = 1e-3f;

    // Digits 40 high, from 10 to 50 down, and 24 wide.
    // Wide: 600 is shorter, so 150 high, 150 / 40 = 3.75; centre (550, 320), less 24 * 3.75 / 2 = 45 and (10 + 50) * 3.75 / 2 = 112.5.
    // Tall: 400 is shorter, so 100 high, 100 / 40 = 2.5; centre (200, 400), less 24 * 2.5 / 2 = 30 and 60 * 2.5 / 2 = 75.
    [Theory]
    [InlineData(100f, 20f, 1000f, 620f, 3.75f, 505f, 207.5f)]
    [InlineData(0f, 0f, 400f, 800f, 2.5f, 170f, 325f)]
    public void TheNumberIsCentredAQuarterOfTheShorterSideHigh(
        float left,
        float top,
        float right,
        float bottom,
        float scale,
        float x,
        float y
    )
    {
        var frame = new FrameRect(new Vector2(left, top), new Vector2(right, bottom));

        var placed = SlateDisplay.PlaceNumber(frame, width: 24f, top: 10f, bottom: 50f);

        Assert.Equal(scale, placed.Scale, Tolerance);
        Assert.Equal(x, placed.At.X, Tolerance);
        Assert.Equal(y, placed.At.Y, Tolerance);
    }

    // The flashes keep their colours and take alpha 0xFF, whatever alpha is stored.
    [Theory]
    [InlineData(SlatePhase.StartFlash, 0xFF123456u)]
    [InlineData(SlatePhase.EndFlash, 0xFF789ABCu)]
    [InlineData(SlatePhase.CountIn, null)]
    [InlineData(SlatePhase.None, null)]
    public void OnlyAFlashFillsTheScreenAndItIsSolid(SlatePhase phase, uint? colour)
    {
        Assert.Equal(colour, SlateDisplay.Flash(phase, start: 0x00123456, end: 0x80789ABC));
    }
}
