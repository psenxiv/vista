#if DEBUG
using System.Numerics;
using Vista.Core.Camera;
using Vista.Core.Scenes;
using Vista.Core.Tracks.Aiming;
using static System.FormattableString;

namespace Vista.Core.SelfTest;

/// <summary>Judges the frames Live plays of the test <paramref name="scene"/>: each read back as written with the Timeline at Live's time, and its shots on the lead. A field of view below the game's <paramref name="fovFloor"/> may read back as the floor.</summary>
public sealed class SelfTestShotRules(Scene scene, float fovFloor)
{
    /// <summary>How far, in yalms, a shot may be from the lead's aim point or from its place beside them: well over what rounding gives 900 yalms from the origin (under 0.0001), and less than a walk covers in a frame.</summary>
    public const float ShotDistance = 0.002f;

    /// <summary>How far apart, in seconds, Live and the Timeline may be: the Timeline goes to its end from up to a millisecond before it.</summary>
    public const double TimeApart = 0.002;

    private const string Watching = "the Watch Target shot";
    private const string Following = "the Follow Target shot";

    private readonly float aimHeight = SceneEditing.Get(scene, SelfTestChecks.WatchTrack).AimHeight;
    private readonly Vector3 offset = SceneEditing.Get(scene, SelfTestChecks.FollowTrack).Points[0].Position;

    private readonly SelfTestFrames live = new(SelfTestChecks.LiveWithTimeline, [Watching, Following]);
    private readonly SelfTestFrames watch = new(SelfTestChecks.WatchTarget, [Watching]);
    private readonly SelfTestFrames follow = new(SelfTestChecks.FollowTarget, [Following]);
    private readonly SelfTestWorst apart = new("s between Live and the Timeline");
    private readonly SelfTestWorst aside = new("y from the aim point");
    private readonly SelfTestWorst away = new("y from its place");

    /// <summary>The largest error of each check, for the log.</summary>
    public IReadOnlyList<string> Facts =>
        [
            Fact(SelfTestChecks.LiveWithTimeline, apart, live),
            Fact(SelfTestChecks.WatchTarget, aside, watch),
            Fact(SelfTestChecks.FollowTarget, away, follow),
        ];

    /// <summary>Judges a frame of <paramref name="track"/>, <paramref name="head"/> seconds through Live's playlist with the Timeline at <paramref name="playhead"/>: <paramref name="written"/> with the <paramref name="lead"/> as the camera's lookup had them, then <paramref name="read"/> back; null is one not read.</summary>
    public void Check(
        Guid track,
        double head,
        double playhead,
        CameraState written,
        CameraState? read,
        LoadedCharacter? lead
    )
    {
        var watching = track == SelfTestChecks.WatchTrack;
        var off = Math.Abs(playhead - head);
        var shot = watching ? Watching : Following;
        apart.See(shot, head, (float)off);
        live.Judge(
            shot,
            head,
            read is not { } back
                ? "the camera wasn't read back"
                : SelfTestRules.FrameFault(written, back, fovFloor)
                    ?? (
                        // Written as "not within", so a reading that isn't a number is too far.
                        !(off <= TimeApart)
                            ? Invariant(
                                $"the Timeline was at {playhead:0.000} s, expected {head:0.000} s within {TimeApart:0.###} s"
                            )
                            : null
                    )
        );
        (watching ? watch : follow).Judge(
            shot,
            head,
            read is not { } camera ? "the camera wasn't read back"
                : lead is not { } on ? "the lead wasn't found"
                : watching ? Aimed(camera, on, head)
                : Placed(camera, on, head)
        );
    }

    /// <summary>The three checks' results, in the order they're listed.</summary>
    public IReadOnlyList<SelfTestResult> Results() =>
        [
            live.Result(Invariant($"read back exactly, the Timeline within {apart.Off:0.000} s of Live")),
            watch.Result(Invariant($"the line of sight within {aside.Off:0.0000} y of the lead's aim point")),
            follow.Result(Invariant($"the camera within {away.Off:0.0000} y of its place beside the lead")),
        ];

    /// <summary>What's wrong when the camera's line of sight misses the lead's aim point, their feet raised by the aim height; null when it doesn't.</summary>
    private string? Aimed(CameraState camera, LoadedCharacter lead, double head)
    {
        var aim = lead.Position with { Y = lead.Position.Y + aimHeight };
        var (view, toward) = (camera.LookAt - camera.Position, aim - camera.Position);
        // Nothing behind the camera is on its line of sight, so there it's as far off as it's away.
        var off =
            Vector3.Dot(view, toward) <= 0f ? toward.Length() : Vector3.Cross(view, toward).Length() / view.Length();
        aside.See(Watching, head, off);
        return off <= ShotDistance
            ? null
            : Invariant(
                $"the line of sight passed {off:0.000} y from {Show(aim)}, expected within {ShotDistance:0.###} y"
            );
    }

    /// <summary>What's wrong when the camera isn't at the shot's offset from the lead: X to their right, Y up and Z behind them; null when it is.</summary>
    private string? Placed(CameraState camera, LoadedCharacter lead, double head)
    {
        // A facing of 0 looks along -Z with +X on the right, and grows turning left.
        var (sin, cos) = MathF.SinCos(lead.Facing);
        var ahead = new Vector3(-sin, 0f, -cos);
        var right = new Vector3(cos, 0f, -sin);
        var place = lead.Position + (right * offset.X) + (Vector3.UnitY * offset.Y) - (ahead * offset.Z);
        var off = Vector3.Distance(camera.Position, place);
        away.See(Following, head, off);
        return off <= ShotDistance
            ? null
            : Invariant(
                $"at {Show(camera.Position)}, {off:0.000} y from {Show(place)}, expected within {ShotDistance:0.###} y"
            );
    }

    private static string Fact(string check, SelfTestWorst worst, SelfTestFrames frames) =>
        $"{check}: largest {worst}; {frames.Failed} of {frames.Judged} failed";

    private static string Show(Vector3 v) => Invariant($"({v.X:0.000}, {v.Y:0.000}, {v.Z:0.000})");
}
#endif
