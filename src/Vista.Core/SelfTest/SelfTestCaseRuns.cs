#if DEBUG
using Vista.Core.Camera;
using Vista.Core.Tracks.Aiming;
using Vista.Core.Tracks.Playback;

namespace Vista.Core.SelfTest;

/// <summary>The camera regression scene as Live plays it: gives each frame to the case whose playlist entry it's from, and says when each case is over.</summary>
public sealed class SelfTestCaseRuns
{
    /// <summary>How many times faster than real time the cases play: their 221 s take about 22.</summary>
    public const float Speed = 10f;

    /// <summary>The furthest one frame moves the cases on, in seconds, so that a slow frame can't pass over a whole case; the shortest is 2 s.</summary>
    public const float LongestStep = 1f;

    private readonly SelfTestCaseRun[] runs;
    private int over;
    private int taken;

    /// <summary>Runs of <paramref name="cases"/>, each as Live plays the item in the same place in <paramref name="items"/>, finding characters with <paramref name="targets"/>; a field of view below the game's <paramref name="fovFloor"/> may read back as the floor.</summary>
    public SelfTestCaseRuns(
        IReadOnlyList<SelfTestCase> cases,
        IReadOnlyList<PlaylistItem> items,
        NearbyCharacters? targets,
        float fovFloor
    ) => runs = [.. cases.Zip(items, (played, item) => new SelfTestCaseRun(played, item, targets, fovFloor))];

    /// <summary>How far a frame of <paramref name="dt"/> seconds moves the cases on.</summary>
    public static float Step(float dt) => Math.Min(dt * Speed, LongestStep);

    /// <summary>Why <paramref name="cases"/> can't be judged by playing <paramref name="items"/>, or null when they match name for name.</summary>
    public static string? Refusal(IReadOnlyList<SelfTestCase> cases, IReadOnlyList<PlaylistItem> items) =>
        cases.Count > 0
        && cases.Select(c => c.Name).SequenceEqual(items.Select(i => i.Track.Name), StringComparer.Ordinal)
            ? null
            : "the regression scene's playlist isn't the cases listed";

    /// <summary>The entry <paramref name="shot"/> is playing, and the seconds into it through all its passes.</summary>
    public static (int Entry, double Time) At(IPlayingShot shot) =>
        (shot.EntryIndex, shot.Head - (shot.Timeline?.Segments[shot.EntryIndex].Start ?? 0.0));

    /// <summary>True once every case is over and has been taken.</summary>
    public bool Done => taken == runs.Length;

    /// <summary>Checks a frame of the case at <paramref name="entry"/>, <paramref name="time"/> seconds into it, against what was <paramref name="read"/> back; every case before it is over, and it is too when the frame <paramref name="finished"/> the playlist.</summary>
    public void Check(int entry, double time, CameraState frame, CameraState? read, bool finished)
    {
        runs[entry].Check(time, frame, read);
        over = finished ? runs.Length : entry;
    }

    /// <summary>The next case that's over, once each in playlist order, or null while there's none.</summary>
    public SelfTestCaseRun? TakeOver() => taken < over ? runs[taken++] : null;
}
#endif
