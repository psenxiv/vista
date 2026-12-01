#if DEBUG
using System.Diagnostics;

namespace Vista.Plugin.Blocking;

/// <summary>Reads how long the animation in slot 0 is, believed once it has had time to load and has read the same for some frames running.</summary>
internal sealed class LengthReading
{
    private const int Frames = 3;

    private ushort timeline;
    private long since;
    private float last;
    private int same;
    private bool given;

    /// <summary>Begins again, for an animation started now.</summary>
    public void Restart()
    {
        since = Stopwatch.GetTimestamp();
        same = 0;
        given = false;
    }

    /// <summary>Notes the timeline slot 0 plays this frame, beginning again when it's another.</summary>
    public void See(ushort playing)
    {
        if (playing == timeline)
            return;
        timeline = playing;
        Restart();
    }

    /// <summary>Takes this frame's <paramref name="length"/>, and gives it, once, when it's believed: more than <paramref name="after"/> seconds since the animation began.</summary>
    public float? Read(float? length, double after)
    {
        if (given || length is not { } now || Stopwatch.GetElapsedTime(since).TotalSeconds <= after)
        {
            same = 0;
            return null;
        }

        same = same > 0 && now == last ? same + 1 : 1;
        last = now;
        if (same < Frames)
            return null;
        given = true;
        return now;
    }
}
#endif
