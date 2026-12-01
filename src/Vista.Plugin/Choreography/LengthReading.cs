#if DEBUG
using System.Diagnostics;

namespace Vista.Plugin.Choreography;

/// <summary>Reads how long the animation in slot 0 is, believed once it has had time to load and has read the same for some frames running; one that was slow to load is read again.</summary>
internal sealed class LengthReading
{
    private const int Frames = 3;

    /// <summary>How long, in seconds, after an animation began its length can still turn out to be another.</summary>
    private const double ReadFor = 2.0;

    private ushort timeline;
    private long since;
    private float last;
    private int same;
    private float? given;

    /// <summary>Begins again, for an animation started now.</summary>
    public void Restart()
    {
        since = Stopwatch.GetTimestamp();
        same = 0;
        given = null;
    }

    /// <summary>Notes the timeline slot 0 plays this frame, beginning again when it's another.</summary>
    public void See(ushort playing)
    {
        if (playing == timeline)
            return;
        timeline = playing;
        Restart();
    }

    /// <summary>Takes this frame's <paramref name="length"/>, and gives it when it's newly believed: more than <paramref name="after"/> seconds since the animation began.</summary>
    public float? Read(float? length, double after)
    {
        var elapsed = Stopwatch.GetElapsedTime(since).TotalSeconds;
        if (length is not { } now || elapsed <= after || elapsed > ReadFor)
        {
            same = 0;
            return null;
        }

        same = same > 0 && now == last ? same + 1 : 1;
        last = now;
        if (same < Frames || now == given)
            return null;
        given = now;
        return now;
    }
}
#endif
