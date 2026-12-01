#if DEBUG
using System.Diagnostics;

namespace Vista.Plugin.Choreography;

/// <summary>What something done once a frame costs, averaged over the last frames.</summary>
internal sealed class FrameCost
{
    private readonly double[] frames = new double[60];
    private int next;
    private int count;

    /// <summary>The average cost, in milliseconds.</summary>
    public double Milliseconds { get; private set; }

    /// <summary>Counts a frame that began at <paramref name="start"/>, a <see cref="Stopwatch"/> timestamp, and ends now.</summary>
    public void Add(long start)
    {
        frames[next] = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        next = (next + 1) % frames.Length;
        count = Math.Min(count + 1, frames.Length);
        var total = 0.0;
        foreach (var frame in frames)
            total += frame;
        Milliseconds = total / count;
    }
}
#endif
