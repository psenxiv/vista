namespace Vista.Core.Choreography;

/// <summary>Reads how long the animation watched in a timeline slot is, believed once it has had time to load and has read the same for some frames running; one that was slow to load is read again. Times are seconds on any clock that only goes forward.</summary>
public sealed class LengthReading
{
    private const int Frames = 3;

    /// <summary>How long, in seconds, after an animation began its length can still turn out to be another.</summary>
    private const double ReadFor = 2.0;

    private ushort timeline;
    private double since;
    private float last;
    private int same;
    private float? given;

    /// <summary>Begins again, for an animation started at <paramref name="now"/>.</summary>
    public void Restart(double now)
    {
        since = now;
        same = 0;
        given = null;
    }

    /// <summary>Notes the timeline the slot watched plays at <paramref name="now"/>, beginning again when it's another.</summary>
    public void See(ushort playing, double now)
    {
        if (playing == timeline)
            return;
        timeline = playing;
        Restart(now);
    }

    /// <summary>Takes the <paramref name="length"/> read at <paramref name="now"/>, and gives it when it's newly believed: more than <paramref name="after"/> seconds since the animation began.</summary>
    public float? Read(float? length, double after, double now)
    {
        var elapsed = now - since;
        if (length is not { } read || elapsed <= after || elapsed > ReadFor)
        {
            same = 0;
            return null;
        }

        same = same > 0 && read == last ? same + 1 : 1;
        last = read;
        if (same < Frames || read == given)
            return null;
        given = read;
        return read;
    }
}
