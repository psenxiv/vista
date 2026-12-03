using System.Numerics;
using Vista.Core.Choreography;

namespace Vista.Core.Display;

/// <summary>Where a row's blocks are on screen, over <paramref name="Width"/> pixels from <paramref name="Left"/> showing <paramref name="View"/>.</summary>
public readonly record struct TimelineRow(TimingView View, float Left, float Width)
{
    /// <summary>The narrowest a block is drawn, in pixels.</summary>
    public const float MinWidth = 8f;

    /// <summary>Pixels at a resizable block's right end that grab its edge.</summary>
    private const float EdgeReach = 6f;

    /// <summary>The closest, in pixels, two run ends are marked.</summary>
    private const float MinTickGap = 6f;

    /// <summary>A block this narrow or narrower has its last third as the edge.</summary>
    private const float NarrowWidth = 18f;

    private float Right => Left + Width;

    private double PixelsPerSecond => View.Span > 0f ? Width / (double)View.Span : 0.0;

    /// <summary>The x of <paramref name="time"/>, not held to the row.</summary>
    public float X(double time) => (float)(Left + ((time - View.From) * PixelsPerSecond));

    /// <summary>The time at <paramref name="x"/>.</summary>
    public double Time(float x) => PixelsPerSecond > 0.0 ? View.From + ((x - Left) / PixelsPerSecond) : View.From;

    /// <summary>How long a distance of <paramref name="pixels"/> across the row is.</summary>
    public double Seconds(float pixels) => PixelsPerSecond > 0.0 ? pixels / PixelsPerSecond : 0.0;

    /// <summary>Where a playhead dragged to <paramref name="x"/> goes on a timeline ending at <paramref name="end"/>: held to the view, and exactly the end at the right of a view that reaches it.</summary>
    public double HeadAt(float x, double end)
    {
        if (x >= Right && View.Reaches(end))
            return end;
        return Math.Clamp(Time(x), View.From, View.To);
    }

    /// <summary>Where a block drawn from <paramref name="start"/> to <paramref name="end"/> sits, held to the row and at least <see cref="MinWidth"/> wide, or null when it isn't in view; an infinite end goes to the row's end.</summary>
    public (float From, float To)? Span(double start, double end)
    {
        if (end < View.From || (end == View.From && start < end) || IsPastView(start))
            return null;

        var from = Math.Clamp(X(start), Left, Right);
        var to = double.IsPositiveInfinity(end) ? Right : Math.Clamp(X(end), Left, Right);
        if (to - from < MinWidth)
        {
            to = from + MinWidth;
            if (to > Right)
            {
                to = Right;
                from = MathF.Max(Left, Right - MinWidth);
            }
        }

        return (from, to);
    }

    /// <summary>The block at <paramref name="x"/>: of those drawn there, the last widened to be clickable, else the last; and whether it's at a resizable block's right edge, or else its left edge.</summary>
    public TimelineHit? Hit(IReadOnlyList<DrawnBlock> blocks, float x)
    {
        int? drawn = null;
        int? widened = null;
        for (var i = 0; i < blocks.Count; i++)
        {
            if (Span(blocks[i].Start, blocks[i].End) is not { } span || x < span.From || x > span.To)
                continue;
            drawn = i;
            if (Seconds(MinWidth) > Math.Min(blocks[i].End, View.To) - Math.Max(blocks[i].Start, View.From))
                widened = i;
        }

        if ((widened ?? drawn) is not { } index)
            return null;

        var block = blocks[index];
        var (from, to) = Span(block.Start, block.End)!.Value;
        var reach = to - from < NarrowWidth ? (to - from) / 3f : EdgeReach;
        var right = block.Resizable && !IsPastView(block.End) && x >= to - reach;
        var left = block.Resizable && !right && block.Start >= View.From && x <= from + reach;
        return new TimelineHit(index, right, left);
    }

    /// <summary>The flag at <paramref name="times"/> whose x is nearest <paramref name="x"/> within <paramref name="reach"/> pixels, the later on a tie, or null.</summary>
    public int? FlagAt(IReadOnlyList<double> times, float x, float reach)
    {
        var row = this;
        return MarkerHitTest.Nearest(
            times,
            t => new Vector2(row.X(t), 0f),
            new Vector2(x, 0f),
            reach,
            laterWinsTie: true
        );
    }

    /// <summary>Where block <paramref name="held"/> would go if let go of at <paramref name="x"/>: before or after whichever other block drawn is nearest, by the side of its middle; null with no other in view.</summary>
    public TimelineSlot? Slot(IReadOnlyList<DrawnBlock> blocks, int held, float x)
    {
        TimelineSlot? slot = null;
        var nearest = float.PositiveInfinity;
        for (var i = 0; i < blocks.Count; i++)
        {
            if (i == held || Span(blocks[i].Start, blocks[i].End) is not var (from, to))
                continue;
            var away = MathF.Max(MathF.Max(from - x, x - to), 0f);
            if (away >= nearest)
                continue;
            nearest = away;
            slot = new TimelineSlot(i, x >= (from + to) / 2f);
        }

        return slot;
    }

    /// <summary>Where each run after the <paramref name="first"/> ends, before <paramref name="end"/> and in view, or none when they would be closer than a few pixels.</summary>
    public IReadOnlyList<float> Ticks(double first, double step, double end)
    {
        if (!double.IsFinite(first) || !double.IsFinite(step) || step <= 0.0 || step * PixelsPerSecond < MinTickGap)
            return [];

        var ticks = new List<float>();
        var k = Math.Max(1.0, Math.Ceiling((View.From - first) / step));
        for (var time = first + (k * step); time <= View.To && time < end - TimelineLength.SameSeconds; time += step)
            ticks.Add(X(time));
        return ticks;
    }

    /// <summary>True when <paramref name="time"/> is right of the view, by more than the view's floats can round.</summary>
    private bool IsPastView(double time) => time > View.To + TimelineLength.SameSeconds;
}
