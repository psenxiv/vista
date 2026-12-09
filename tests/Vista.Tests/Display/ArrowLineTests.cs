using System.Numerics;
using Vista.Core.Display;
using Xunit;

namespace Vista.Tests.Display;

public class ArrowLineTests
{
    private const float Tolerance = 1e-4f;

    private static void Near(Vector2 expected, Vector2 actual)
    {
        Assert.Equal(expected.X, actual.X, Tolerance);
        Assert.Equal(expected.Y, actual.Y, Tolerance);
    }

    [Fact]
    public void DashesRepeatAlongTheLineAndTheLastIsCutAtTheEnd()
    {
        // 3 on, 2 off along 12: 0 to 3, 5 to 8, 10 to 12 (cut from 13).
        var dashes = ArrowLine.Dashes(Vector2.Zero, new Vector2(12f, 0f), 3f, 2f);

        Assert.Equal(3, dashes.Count);
        Near(new Vector2(0f, 0f), dashes[0].Start);
        Near(new Vector2(3f, 0f), dashes[0].End);
        Near(new Vector2(5f, 0f), dashes[1].Start);
        Near(new Vector2(8f, 0f), dashes[1].End);
        Near(new Vector2(10f, 0f), dashes[2].Start);
        Near(new Vector2(12f, 0f), dashes[2].End);
    }

    [Fact]
    public void AGapReachingTheEndAddsNoDash()
    {
        // Along 9: 0 to 3, 5 to 8; the next would start at 10, past the end.
        var dashes = ArrowLine.Dashes(Vector2.Zero, new Vector2(0f, 9f), 3f, 2f);

        Assert.Equal(2, dashes.Count);
        Near(new Vector2(0f, 8f), dashes[1].End);
    }

    [Fact]
    public void ALineWithNoLengthHasNoDashes() => Assert.Empty(ArrowLine.Dashes(Vector2.One, Vector2.One, 3f, 2f));

    [Fact]
    public void AnArrowheadPointsAlongTheLineAtItsEnd()
    {
        // Along +X to (10, 0), 4 long and 4 wide: tip at the end, base 4 back at x = 6, corners 2 either side.
        var head = ArrowLine.Head(Vector2.Zero, new Vector2(10f, 0f), 4f, 4f);

        Assert.NotNull(head);
        Near(new Vector2(10f, 0f), head.Value.Tip);
        Near(new Vector2(6f, 2f), head.Value.Left);
        Near(new Vector2(6f, -2f), head.Value.Right);
    }

    [Fact]
    public void ALineShorterThanTheArrowheadHasNone() =>
        // 3 long is under the head's 4.
        Assert.Null(ArrowLine.Head(Vector2.Zero, new Vector2(3f, 0f), 4f, 4f));
}
