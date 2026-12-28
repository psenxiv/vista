#if DEBUG
using System.Globalization;
using Vista.Core.Camera;
using Vista.Core.Tracks.Aiming;
using Vista.Core.Tracks.Playback;

namespace Vista.Core.SelfTest;

/// <summary>One regression case played in Live: checks each frame written was well-formed and read back exactly, then that they hold the snaps the case declares.</summary>
public sealed class SelfTestCaseRun
{
    private readonly SelfTestCase played;
    private readonly float fovFloor;
    private readonly PlaylistPlayback shot;
    private readonly List<(double Time, CameraState Frame)> written = [];
    private string? firstFailure;

    /// <summary>A run of <paramref name="played"/> as Live plays its <paramref name="item"/>, finding characters with <paramref name="targets"/>; a field of view below the game's <paramref name="fovFloor"/> may read back as the floor.</summary>
    public SelfTestCaseRun(SelfTestCase played, PlaylistItem item, NearbyCharacters? targets, float fovFloor)
    {
        this.played = played;
        this.fovFloor = fovFloor;
        shot = new PlaylistPlayback([item], targets: targets);
    }

    /// <summary>Checks the frame <paramref name="time"/> seconds into the case, counted through all its passes; frames come in the order they were written.</summary>
    public void Check(double time, CameraState frame, CameraState read)
    {
        written.Add((time, frame));
        if (firstFailure is null && SelfTestRules.FrameFault(frame, read, fovFloor) is { } rule)
            firstFailure = Invariant($"{time:0.00} s: {rule}");
    }

    /// <summary>The case's result; <paramref name="finished"/> says it played to its end.</summary>
    public SelfTestResult Result(bool finished)
    {
        if (written.Count == 0)
            return SelfTestResult.Fail(played.Name, "no frames checked");
        var frames = SelfTestReport.Counted(written.Count, "frame");
        if (firstFailure is { } failure)
            return SelfTestResult.Fail(played.Name, $"{frames} checked; first failure at {failure}");
        var length = shot.Timeline.Total;
        if (!finished)
            return SelfTestResult.Fail(
                played.Name,
                Invariant($"{frames} checked; stopped at {written[^1].Time:0.00} s of {length:0.00} s")
            );
        var snaps = new SnapFinder(At, length, written).Snaps();
        var counted = $"{SelfTestReport.Counted(snaps.Count, "snap")}, {played.Snaps} declared";
        return snaps.Count == played.Snaps
            ? SelfTestResult.Pass(played.Name, $"{frames} read back exactly; {counted}")
            : SelfTestResult.Fail(played.Name, string.Join("; ", snaps.Prepend(counted)));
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
