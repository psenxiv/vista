using Vista.Core.Display;
using Vista.Core.Tracks;
using Xunit;
using static Vista.Tests.Fixtures;

namespace Vista.Tests.Display;

public class TimingViewTests
{
    private static void Is(float from, float to, TimingView view)
    {
        Assert.Equal(from, view.From, 1e-4f);
        Assert.Equal(to, view.To, 1e-4f);
    }

    [Fact]
    public void ZoomingKeepsTheAnchorWhereItWas()
    {
        // Halving 0-10 leaves 5 s. Around 5 s, the anchor's middle place gives 2.5-7.5; around
        // 2 s, a fifth of the way in, it gives 2 - 1 = 1 to 6.
        Is(2.5f, 7.5f, TimingView.Whole(10f).Zoom(5f, 0.5f, 10f));
        Is(1f, 6f, TimingView.Whole(10f).Zoom(2f, 0.5f, 10f));
    }

    [Fact]
    public void ZoomingOutStopsAtTheWholeShot()
    {
        var view = new TimingView(2f, 6f).Zoom(4f, 10f, 10f);

        Is(0f, 10f, view);
        Assert.True(view.IsWhole(10f));
    }

    [Fact]
    public void ZoomingInStopsAtTheMinimumSpan()
    {
        // A hundredth of 1 s is below 0.2 s, so it stops there, centred on 0.5 s: 0.4 to 0.6.
        Is(0.4f, 0.6f, new TimingView(0f, 1f).Zoom(0.5f, 0.01f, 10f));
    }

    [Fact]
    public void PanningStopsAtEitherEndOfTheShot()
    {
        Is(4f, 8f, new TimingView(2f, 6f).Pan(3f, 8f));
        Is(0f, 4f, new TimingView(2f, 6f).Pan(-5f, 8f));
    }

    [Fact]
    public void AViewFollowsAShotThatShrinks()
    {
        Is(2f, 6f, new TimingView(4f, 8f).Clamp(6f));
        Is(0f, 3f, new TimingView(4f, 8f).Clamp(3f));
    }

    [Fact]
    public void TheDistanceAxisFitsTheView()
    {
        // Build3PointTrack's keys sit at 0, 5 and 10 s and 0, 10 and 20 yalms. Both timing secants
        // are 2, so the distance curve is the line d = 2t: 2.5-7.5 s covers 5-15 yalms.
        var (from, to) = new TimingView(2.5f, 7.5f).Distances(new TrackEvaluator(Build3PointTrack()));

        Assert.Equal(5f, from, 1e-3f);
        Assert.Equal(15f, to, 1e-3f);
    }

    [Fact]
    public void AFlatStretchWidensToAYalm()
    {
        // A 2 s hold at point 1 keeps the camera at 10 yalms from 5 s to 7 s.
        var track = TrackEditing.SetHold(Build3PointTrack(), 1, 2f);
        var (from, to) = new TimingView(5.5f, 6.5f).Distances(new TrackEvaluator(track));

        Assert.Equal(9.5f, from, 1e-3f);
        Assert.Equal(10.5f, to, 1e-3f);
    }

    [Fact]
    public void AWholeViewIsNone()
    {
        Assert.Null(TimingView.Whole(10f).UnlessWhole(10f));
        Assert.Equal(new TimingView(2f, 4f), new TimingView(2f, 4f).UnlessWhole(10f));
    }

    [Theory]
    [InlineData(10f, 10.0, true)] // Exactly the end.
    [InlineData(33.3f, 33.3, true)] // 33.2999992 as a float, above 33.3 × (1 − 1e-6) = 33.2999667.
    [InlineData(9.9999f, 10.0, false)] // 9.9998999 as a float, below 10 × (1 − 1e-6) = 9.99999.
    [InlineData(4f, 10.0, false)] // A zoomed view, well short.
    public void AViewReachesAnEndItsFloatsRoundShortOf(float to, double end, bool reaches) =>
        Assert.Equal(reaches, new TimingView(0f, to).Reaches(end));

    // Whole seconds are exact in float, so the views compare exactly.

    [Fact]
    public void DraggingMovesTheViewByTheShareOfThePlotDragged()
    {
        // 50 of 100 px is half the 2 s span: 1 s later.
        Assert.Equal(new TimingView(3f, 5f), new TimingView(2f, 4f).Drag(50f, 100f, 10f));
        // −300 px is 6 s earlier, stopping at the start.
        Assert.Equal(new TimingView(0f, 2f), new TimingView(2f, 4f).Drag(-300f, 100f, 10f));
    }

    [Fact]
    public void TimeAtIsThatShareOfTheWayAcross() =>
        // 2 s + 0.25 × (6 − 2) s = 3 s.
        Assert.Equal(3f, new TimingView(2f, 6f).TimeAt(0.25f), 1e-6f);

    [Theory]
    [InlineData(5f, 3f, 5f)] // Past the end: slid right by 1 s.
    [InlineData(1f, 1f, 3f)] // Before the start: slid left by 1 s.
    [InlineData(3f, 2f, 4f)] // Already in it: the same.
    public void ShowingSlidesJustFarEnoughToHaveTheTime(float time, float from, float to)
    {
        var view = new TimingView(2f, 4f).Showing(time, 10f);

        Assert.Equal(from, view.From, 1e-5f);
        Assert.Equal(to, view.To, 1e-5f);
    }

    [Fact]
    public void ShowingLeavesTheWholeViewAlone() =>
        Assert.Equal(new TimingView(0f, 10f), TimingView.Whole(10f).Showing(12f, 10f));

    // Ticks run from ⌈from / step − 1e-4⌉ steps while k · step ≤ to + 1e-4, so a tick on either edge stays. Halves are exact in float, so the lists compare exactly.

    [Fact]
    public void TimeTicksCoverTheViewAtTheStep()
    {
        Assert.Equal([0f, 0.5f, 1f, 1.5f, 2f], new TimingView(0f, 2f).TickTimes(0.5f));
        // ⌈0.6 − 1e-4⌉ = 1, and 1.5 is past 1.2001.
        Assert.Equal([0.5f, 1f], new TimingView(0.3f, 1.2f).TickTimes(0.5f));
        // 2 ≤ 1.99995 + 1e-4.
        Assert.Equal(2f, new TimingView(0f, 1.99995f).TickTimes(0.5f)[^1]);
        // ⌈1.5 / 0.5 − 1e-4⌉ = 3, so the first tick is on the edge at 1.5.
        Assert.Equal([1.5f, 2f, 2.5f], new TimingView(1.5f, 2.5f).TickTimes(0.5f));
    }
}
