using Vista.Core.Display;
using Xunit;

namespace Vista.Tests.Display;

public class TimelineRowTests
{
    // 0 to 10 s over 1000 px from x 50: 100 px a second.
    private static readonly TimelineRow Row = new(new TimingView(0f, 10f), 50f, 1000f);

    private static DrawnBlock B(double start, double end, bool resizable = true) => new(start, end, resizable);

    [Fact]
    public void XAndTimeAreEachOthersInverse()
    {
        // 50 + 3 * 100 = 350.
        Assert.Equal(350f, Row.X(3.0), 1e-3f);
        Assert.Equal(3.0, Row.Time(350f), 1e-6);
        // Not held to the row: 50 + 12 * 100 = 1250 and 50 + -1 * 100 = -50.
        Assert.Equal(1250f, Row.X(12.0), 1e-3f);
        Assert.Equal(-50f, Row.X(-1.0), 1e-3f);
    }

    [Fact]
    public void SecondsIsADistanceAcrossTheRow()
    {
        // 8 px / 100 px a second.
        Assert.Equal(0.08, Row.Seconds(8f), 1e-6);
    }

    [Theory]
    [InlineData(350f, 3.0)] // (350 - 50) / 100.
    [InlineData(40f, 0.0)] // Left of the row: the view's start.
    [InlineData(1200f, 10.0)] // Right of the row: the view's end.
    public void HeadAtIsHeldToTheView(float x, double time) => Assert.Equal(time, Row.HeadAt(x, 10.0), 1e-6);

    [Fact]
    public void HeadAtTheRightOfTheWholeViewIsTheEndExactly()
    {
        // As floats these are 10.1000004, 10.3000002 and 33.2999992: above, above and below.
        foreach (var end in new[] { 10.1, 10.3, 33.3 })
        {
            var row = new TimelineRow(TimingView.Whole((float)end), 50f, 1000f);

            Assert.Equal(end, row.HeadAt(1050f, end), 0.0);
        }
    }

    [Fact]
    public void ABlockAtTheWholeViewsEndIsInItWhateverItsFloatRoundsTo()
    {
        // 33.3 as a float is 33.2999992, so the view ends short of the block's own end.
        var row = new TimelineRow(TimingView.Whole(33.3f), 50f, 1000f);

        Assert.Equal(new TimelineHit(0, true), row.Hit([B(5, 33.3)], 1049f));
        // Empty at the very end: the last 8 px.
        Assert.Equal((1042f, 1050f), row.Span(33.3, 33.3));
    }

    [Fact]
    public void HeadAtTheRightOfAZoomedViewIsTheViewsEnd()
    {
        // 2 to 4 s of 10: not the timeline's end.
        var row = new TimelineRow(new TimingView(2f, 4f), 50f, 1000f);

        Assert.Equal(4.0, row.HeadAt(2000f, 10.0), 1e-6);
        Assert.Equal(2.0, row.HeadAt(0f, 10.0), 1e-6);
    }

    [Theory]
    [InlineData(1.0, 2.0, 150f, 250f)] // 50 + 100 and 50 + 200.
    [InlineData(0.0, 0.0, 50f, 58f)] // Empty, as the view starts.
    [InlineData(1.0, 1.0, 150f, 158f)] // Empty: widened to MinWidth 8.
    [InlineData(9.99, 10.0, 1042f, 1050f)] // 1 px wide at the end: widened to 8 and kept in the row, 1050 - 8.
    [InlineData(-1.0, 1.0, 50f, 150f)] // Held to the row's start.
    [InlineData(5.0, double.PositiveInfinity, 550f, 1050f)] // Open: to the row's end.
    public void SpanIsMinWidthAndHeldToTheRow(double start, double end, float from, float to)
    {
        var span = Row.Span(start, end);

        Assert.NotNull(span);
        Assert.Equal(from, span.Value.From, 1e-2f);
        Assert.Equal(to, span.Value.To, 1e-2f);
    }

    [Theory]
    [InlineData(11.0, 12.0)]
    [InlineData(-2.0, -1.0)]
    [InlineData(-1.0, 0.0)] // Ends as the view starts.
    public void SpanOutOfViewIsNull(double start, double end) => Assert.Null(Row.Span(start, end));

    [Fact]
    public void HitInTheBodyIsThatBlock()
    {
        // Block 1 is 2 to 4 s, drawn 250 to 450.
        var blocks = new[] { B(0, 1), B(2, 4) };

        Assert.Equal(new TimelineHit(1, false), Row.Hit(blocks, 300f));
    }

    [Fact]
    public void RightEdgeIsTheLastSixPixelsInclusive()
    {
        // Drawn 250 to 450: 450 - 6 = 444 is the edge, 443 isn't.
        var blocks = new[] { B(2, 4) };

        Assert.Equal(new TimelineHit(0, true), Row.Hit(blocks, 444f));
        Assert.Equal(new TimelineHit(0, false), Row.Hit(blocks, 443f));
    }

    [Fact]
    public void LeftEdgeIsTheFirstSixPixelsInclusive()
    {
        // Drawn 250 to 450: 250 + 6 = 256 is the edge, 257 isn't.
        var blocks = new[] { B(2, 4) };

        Assert.Equal(new TimelineHit(0, false, true), Row.Hit(blocks, 256f));
        Assert.Equal(new TimelineHit(0, false), Row.Hit(blocks, 257f));
    }

    [Fact]
    public void ABlockStartingAtTheViewsStartHasALeftEdge() =>
        // Drawn 50 to 250, so 53 is within the first 6 pixels.
        Assert.Equal(new TimelineHit(0, false, true), Row.Hit([B(0, 2)], 53f));

    [Fact]
    public void ABlockUnderEighteenPixelsHasItsFirstThirdAsTheLeftEdge()
    {
        // 3 to 3.12 s is drawn 350 to 362, 12 px: a third is 4, so the left edge ends at 354.
        var blocks = new[] { B(3, 3.12) };

        Assert.Equal(new TimelineHit(0, false, true), Row.Hit(blocks, 354f));
        Assert.Equal(new TimelineHit(0, false), Row.Hit(blocks, 355f));
    }

    [Fact]
    public void ABlockUnderEighteenPixelsHasItsLastThirdAsTheEdge()
    {
        // 3 to 3.12 s is drawn 350 to 362, 12 px: a third is 4, so the edge starts at 358.
        var blocks = new[] { B(3, 3.12) };

        Assert.Equal(new TimelineHit(0, true), Row.Hit(blocks, 358f));
        Assert.Equal(new TimelineHit(0, false), Row.Hit(blocks, 357f));
    }

    [Fact]
    public void ABlockThatCannotBeResizedHasNoEdge()
    {
        var blocks = new[] { B(2, 4, resizable: false) };

        Assert.Equal(new TimelineHit(0, false), Row.Hit(blocks, 449f));
        Assert.Equal(new TimelineHit(0, false), Row.Hit(blocks, 251f));
    }

    [Fact]
    public void ATinyBlockWinsWhereverItIsDrawn()
    {
        // Block 0 is 3 to 3.01 s, drawn 350 to 358 (widened). Block 1 is 3.01 to 5 s, drawn 351 to 550.
        var blocks = new[] { B(3, 3.01), B(3.01, 5) };

        // x 354 is 3.04 s: only block 1's real span has it, but a click there could reach block 0 no other way.
        Assert.Equal(0, Row.Hit(blocks, 354f)!.Value.Block);
        Assert.Equal(new TimelineHit(1, false), Row.Hit(blocks, 360f));
    }

    [Fact]
    public void AnEndlessBlockThatStartsAsTheRowEndsCanBeClicked()
    {
        // Drawn as the row's last 8 px, 1042 to 1050, over a walk that really goes to 10 s.
        var blocks = new[] { B(0, 10), B(10, double.PositiveInfinity) };

        Assert.Equal((1042f, 1050f), Row.Span(10.0, double.PositiveInfinity)!.Value);
        Assert.Equal(1, Row.Hit(blocks, 1045f)!.Value.Block);
        Assert.Equal(0, Row.Hit(blocks, 1040f)!.Value.Block);
    }

    [Fact]
    public void WhenNoDrawnBlockIsReallyThereTheLastDrawnOneWins()
    {
        // Block 0 is 3 to 3.01 s, drawn 350 to 358. Block 1 is 3.04 to 3.05 s, drawn 354 to 362.
        // x 357 is 3.07 s: both draw it, neither is there.
        var blocks = new[] { B(3, 3.01, resizable: false), B(3.04, 3.05, resizable: false) };

        Assert.Equal(new TimelineHit(1, false), Row.Hit(blocks, 357f));
    }

    [Fact]
    public void BetweenBlocksIsNothing()
    {
        // x 300 is 2.5 s, between 1 to 2 s and 4 to 5 s.
        Assert.Null(Row.Hit(new[] { B(1, 2), B(4, 5) }, 300f));
    }

    [Fact]
    public void ABlockCutOffByTheRowsEndHasNoRightEdge()
    {
        // 8 to 12 s is drawn 850 to 1050 and goes on past the row.
        Assert.Equal(new TimelineHit(0, false), Row.Hit(new[] { B(8, 12) }, 1049f));
        Assert.Equal(new TimelineHit(0, false), Row.Hit(new[] { B(8, double.PositiveInfinity) }, 1049f));
    }

    [Fact]
    public void ABlockEndingAtTheRowsEndHasOne()
    {
        Assert.Equal(new TimelineHit(0, true), Row.Hit(new[] { B(8, 10) }, 1049f));
    }

    [Fact]
    public void TicksAreWhereEachRunAfterTheFirstEnds()
    {
        // First run ends at 1 s, then every 2 s: 3, 5, 7 (9 is past 8). x = 50 + 100 t.
        var ticks = Row.Ticks(1.0, 2.0, 8.0);

        Assert.Equal(3, ticks.Count);
        Assert.Equal(350f, ticks[0], 1e-2f);
        Assert.Equal(550f, ticks[1], 1e-2f);
        Assert.Equal(750f, ticks[2], 1e-2f);
    }

    [Fact]
    public void ThereIsNoTickAtTheEndItself()
    {
        // From 0 every 2 s gives 2, 4, 6, 8; 8 is the end, so it goes: 250, 450, 650.
        var ticks = Row.Ticks(0.0, 2.0, 8.0);

        Assert.Equal(new[] { 250f, 450f, 650f }, ticks.Select(t => MathF.Round(t)));
    }

    [Fact]
    public void TicksCloserThanSixPixelsAreNone()
    {
        // 0.05 s is 5 px.
        Assert.Empty(Row.Ticks(0.0, 0.05, double.PositiveInfinity));
    }

    [Fact]
    public void AMillionRunsOverAnOpenEndGiveOnlyThoseInView()
    {
        // Viewing 999990 to 1000000 s, a run a second from 0: ends at 999990 to 1000000 inclusive, eleven of them, x = 50 + 100 * 0 to 50 + 100 * 10.
        var row = new TimelineRow(new TimingView(999990f, 1000000f), 50f, 1000f);

        var ticks = row.Ticks(0.0, 1.0, double.PositiveInfinity);

        Assert.Equal(11, ticks.Count);
        Assert.Equal(50f, ticks[0], 1e-2f);
        Assert.Equal(1050f, ticks[10], 1e-2f);
    }

    [Fact]
    public void ABadStepGivesNoTicks()
    {
        Assert.Empty(Row.Ticks(0.0, 0.0, 8.0));
        Assert.Empty(Row.Ticks(0.0, double.NaN, 8.0));
    }

    [Fact]
    public void AViewOfNoLengthIsAllAtItsStart()
    {
        var empty = new TimelineRow(new TimingView(3f, 3f), 50f, 1000f);

        Assert.Equal(50f, empty.X(5.0), 1e-3f);
        Assert.Equal(3.0, empty.Time(400f), 1e-6);
        Assert.Equal(0.0, empty.Seconds(8f), 1e-6);
    }

    [Fact]
    public void TicksStartWithTheFirstRunEndInView()
    {
        // View 4 to 10 s over 600 px: 100 px a second. Runs end at 3, 5, 7, 9 and 11 s.
        var row = new TimelineRow(new TimingView(4f, 10f), 50f, 600f);

        var ticks = row.Ticks(1.0, 2.0, 100.0);

        Assert.Equal(3, ticks.Count);
        Assert.Equal(150f, ticks[0], 1e-2f);
        Assert.Equal(350f, ticks[1], 1e-2f);
        Assert.Equal(550f, ticks[2], 1e-2f);
    }

    [Theory]
    // Blocks at 150 to 250, 350 to 550 and 850 to 950, the second held. Nearest the first, either side of its middle at 200.
    [InlineData(60f, 0, false)]
    [InlineData(199f, 0, false)]
    [InlineData(200f, 0, true)]
    [InlineData(400f, 0, true)]
    // From 550, as far from the first's end as from the third's start, it's the third's.
    [InlineData(549f, 0, true)]
    [InlineData(551f, 2, false)]
    [InlineData(899f, 2, false)]
    [InlineData(1040f, 2, true)]
    public void ASlotIsBesideTheNearestOtherBlock(float x, int block, bool after) =>
        Assert.Equal(new TimelineSlot(block, after), Row.Slot([B(1, 2), B(3, 5), B(8, 9)], 1, x));

    [Fact]
    public void ThereIsNoSlotWithNoOtherBlockInView() => Assert.Null(Row.Slot([B(1, 2), B(12, 13)], 0, 300f));

    [Theory]
    [InlineData(false, 3)]
    [InlineData(true, 4)]
    public void ASlotsPlaceCountsTheBlocksBeforeIt(bool after, int place) =>
        Assert.Equal(place, new TimelineSlot(3, after).Place);

    [Theory]
    // Beside itself, after the one before it and before the one after it are its own place.
    [InlineData(1, true, false)]
    [InlineData(2, false, false)]
    [InlineData(2, true, false)]
    [InlineData(3, false, false)]
    [InlineData(1, false, true)]
    [InlineData(3, true, true)]
    public void ASlotMovesABlockAnywhereButItsOwnPlace(int block, bool after, bool moves) =>
        Assert.Equal(moves, new TimelineSlot(block, after).Moves(2));

    [Fact]
    public void WhereTwoBlocksMeetTheLatersLeftEdgeWins()
    {
        // Drawn 250 to 450 and 450 to 650: 450 is in both, and the later's first 6 pixels; 449 is only in the earlier's last 6.
        var blocks = new[] { B(2, 4), B(4, 6) };

        Assert.Equal(new TimelineHit(1, false, true), Row.Hit(blocks, 450f));
        Assert.Equal(new TimelineHit(0, true), Row.Hit(blocks, 449f));
    }

    [Theory]
    // Flags drawn from 4 to 30 and from 24 to 50 pixels.
    [InlineData(10f, 0)] // Only in the first.
    [InlineData(26f, 1)] // In both: the later wins.
    [InlineData(30f, 1)] // The first's end, inside the second.
    [InlineData(4f, 0)] // The first's start, its ends included.
    [InlineData(50f, 1)] // The second's end.
    public void FlagAtIsTheLaterOfThoseDrawnThere(float x, int flag) =>
        Assert.Equal(flag, TimelineRow.FlagAt([(4f, 30f), (24f, 50f)], x));

    [Theory]
    [InlineData(3f)] // Left of the first.
    [InlineData(51f)] // Right of the second.
    public void FlagAtIsNullClearOfEveryFlag(float x) => Assert.Null(TimelineRow.FlagAt([(4f, 30f), (24f, 50f)], x));
}
