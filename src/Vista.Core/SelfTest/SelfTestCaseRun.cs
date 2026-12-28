#if DEBUG
using System.Globalization;
using Vista.Core.Camera;
using Vista.Core.Tracks.Aiming;
using Vista.Core.Tracks.Playback;

namespace Vista.Core.SelfTest;

/// <summary>One regression case played to its end in Live: checks each frame written was well-formed and read back exactly, then that they hold the snaps the case declares.</summary>
public sealed class SelfTestCaseRun
{
    private readonly SelfTestCase played;
    private readonly float fovFloor;
    private readonly PlaylistPlayback shot;
    private readonly List<(double Time, CameraState Frame)> written = [];
    private string? firstFailure;
    private IReadOnlyList<string>? snaps;

    /// <summary>A run of <paramref name="played"/> as Live plays its <paramref name="item"/>, finding characters with <paramref name="targets"/>; a field of view below the game's <paramref name="fovFloor"/> may read back as the floor.</summary>
    public SelfTestCaseRun(SelfTestCase played, PlaylistItem item, NearbyCharacters? targets, float fovFloor)
    {
        this.played = played;
        this.fovFloor = fovFloor;
        shot = new PlaylistPlayback([item], targets: targets);
    }

    /// <summary>The case's name, how many frames it was given, and its snaps against those it declares, for the log. Read once the case is over.</summary>
    public string Facts => $"{played.Name}: {Frames}; {Counted}";

    private string Frames => SelfTestReport.Counted(written.Count, "frame");

    private string Counted => $"{SelfTestReport.Counted(Snaps.Count, "snap")}, {played.Snaps} declared";

    private IReadOnlyList<string> Snaps => snaps ??= new SnapFinder(At, shot.Timeline.Total, written).Snaps();

    /// <summary>Checks the frame <paramref name="time"/> seconds into the case, counted through all its passes, against what was <paramref name="read"/> back, null when it couldn't be; frames come in the order they were written.</summary>
    public void Check(double time, CameraState frame, CameraState? read)
    {
        written.Add((time, frame));
        if (firstFailure is null && SelfTestRules.FrameFault(frame, read, fovFloor) is { } rule)
            firstFailure = Invariant($"{time:0.00} s: {rule}");
    }

    /// <summary>The case's result, once it has played to its end.</summary>
    public SelfTestResult Result()
    {
        if (written.Count == 0)
            return SelfTestResult.Fail(played.Name, "no frames checked");
        if (firstFailure is { } failure)
            return SelfTestResult.Fail(played.Name, $"{Frames} checked; first failure at {failure}");
        return Snaps.Count == played.Snaps
            ? SelfTestResult.Pass(played.Name, $"{Frames} read back exactly; {Counted}")
            : SelfTestResult.Fail(played.Name, string.Join("; ", Snaps.Prepend(Counted)));
    }

    /// <summary>The case's frame at <paramref name="time"/>, for between those the game was given.</summary>
    private CameraState At(double time)
    {
        shot.SeekPlaylist(time);
        // Null only for a track with no points, which no playlist item has.
        return shot.Advance(0f)!.Value;
    }

    private static string Invariant(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}
#endif
