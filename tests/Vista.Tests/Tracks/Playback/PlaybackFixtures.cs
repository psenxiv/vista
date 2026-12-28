using System.Numerics;
using CsCheck;
using Vista.Core.Camera;
using Vista.Core.Scenes;
using Vista.Core.Tracks;
using Vista.Core.Tracks.Aiming;
using Vista.Core.Tracks.Effects;
using Vista.Core.Tracks.Playback;
using static Vista.Tests.Fixtures;

namespace Vista.Tests.Tracks.Playback;

/// <summary>Tracks the playback tests play.</summary>
internal static class PlaybackFixtures
{
    // Points at x = 0, 5, 10 in two 5 s legs: a 10 s track.
    internal static Track StraightTrack(bool loop = false, PlaybackDirection direction = PlaybackDirection.Forward)
    {
        var track = TrackEditing.SetDirection(
            TrackEditing.SetLoop(TrackEditing.Empty(AimMode.PathTangent), loop),
            direction
        );
        foreach (var x in new[] { 0f, 5f, 10f })
            track = TrackEditing.Append(track, Point(x));
        return TrackEditing.SetLegDuration(TrackEditing.SetLegDuration(track, 1, 5f), 2, 5f);
    }

    // Points at x = 0 and 10 in one leg of the given seconds.
    internal static Track OneLeg(float seconds, bool loop = false) =>
        TrackEditing.SetLegDuration(
            WithTwoPoints(TrackEditing.SetLoop(TrackEditing.Empty(AimMode.PathTangent), loop)),
            1,
            seconds
        );

    /// <summary>A single point at <paramref name="x"/> held for <paramref name="hold"/> seconds.</summary>
    internal static Track Snap(float x, float hold, bool loop = false) =>
        TrackEditing.SetHold(TrackEditing.SetLoop(TrackEditing.Append(TrackEditing.Empty(), Point(x)), loop), 0, hold);

    /// <summary><paramref name="track"/> with full Handheld on every point.</summary>
    internal static Track Handheld(Track track) => WithEffects(track, new CameraEffects(1f, 0f));

    /// <summary><paramref name="track"/> walking at full amount, at 1 step a second from its first point and 3 from the rest.</summary>
    internal static Track Walking(Track track) =>
        TrackEditing.SetEffects(
            WithEffects(track, new CameraEffects(0f, 0f, 1f, 3f)),
            0,
            new CameraEffects(0f, 0f, 1f, 1f)
        );

    /// <summary><paramref name="track"/>'s unsmoothed frame at <paramref name="shotTime"/>, swayed at <paramref name="clock"/> in a shot played <paramref name="passes"/> times.</summary>
    internal static CameraState Swayed(
        Track track,
        TrackEvaluator evaluator,
        double shotTime,
        double clock,
        double passes = 1.0
    ) => EffectMotion.Apply(evaluator.Evaluate(shotTime)!.Value, track, evaluator, shotTime, clock, passes);

    /// <summary>A 2 s track watching Guard without smoothing: held 0.5 s at (5, <paramref name="height"/>, 6), 1 s across to (−5, <paramref name="height"/>, 6), held 0.5 s there.</summary>
    internal static Track PastGuard(
        float height,
        bool loop = false,
        PlaybackDirection direction = PlaybackDirection.Forward
    )
    {
        var track = TrackThrough([Point(5f, height, 6f), Point(-5f, height, 6f)], AimMode.WatchTarget);
        track = TrackEditing.SetDirection(TrackEditing.SetLoop(track, loop), direction);
        track = TrackEditing.SetHold(TrackEditing.SetHold(track, 0, 0.5f), 1, 0.5f);
        return TrackEditing.SetLegDuration(track, 1, 1f) with { TargetName = "Guard", Smoothing = 0f };
    }

    /// <summary><see cref="PastGuard"/> 3 yalms up with 1 s back to its first point, held 0.5 s there: 3.5 s round a closed path.</summary>
    internal static Track ThereAndBackPastGuard(
        bool loop = false,
        PlaybackDirection direction = PlaybackDirection.Forward
    )
    {
        var track = TrackEditing.Append(PastGuard(3f, loop, direction), Point(5f, 3f, 6f));
        return TrackEditing.SetHold(TrackEditing.SetLegDuration(track, 2, 1f), 2, 0.5f);
    }

    /// <summary>Guard's aim point swung round <see cref="PastGuard"/>'s first point, 3 yalms up, from the origin to its far side: 79.6° of yaw at the same 21.0° down.</summary>
    internal static readonly Vector3 SwungRound = new(10f, 0f, 0f);

    /// <summary>The degrees of roll 0.02 s after Guard swings to <see cref="SwungRound"/>, with the up carried round and settling.</summary>
    /// <remarks>Swinging ψ of yaw at pitch p rolls the picture 2·atan(tan(ψ/2)·sin p): tan(ψ/2) = 5/6 and sin p = 3/√70, so 2·atan(0.29881) = 33.27°, less 180°·0.02 = 3.6°.</remarks>
    internal const float CarriedRoll = 29.67f;

    /// <summary>Guard's aim point just before and just after passing straight over a camera at the origin, 5.7° short of overhead and 5.7° past it.</summary>
    internal static readonly (Vector3 Before, Vector3 After) Overhead = (new(-1f, 10f, 0f), new(1f, 10f, 0f));

    /// <summary>The up just after Guard passes <see cref="Overhead"/>, carried over from upright just before.</summary>
    /// <remarks>Before, the facing is (−1, 10, 0)/√101 and upright is (10, 1, 0)/√101. Turning both the 2·atan(0.1) about z that takes the facing to (1, 10, 0)/√101 takes the up to (10, −1, 0)/√101. Within 15° of overhead it doesn't settle; upright there would be (−10, 1, 0)/√101.</remarks>
    internal static readonly Vector3 CarriedOverhead = new(0.99504f, -0.09950f, 0f);

    /// <summary>The upright up at <see cref="PastGuard"/>'s ends from 3 yalms above an aim point at the origin, at x = 5 for <paramref name="side"/> 1 and −5 for −1.</summary>
    internal static Vector3 UprightPastGuard(float side) =>
        // From (5, 3, 6) the facing is f = (−5, −3, −6)/√70, 21.0° down, and the ends are 2·atan(5/6) = 79.6° of yaw apart.
        // World up less its part along f is (0, 1, 0) + 3/70·(−5, −3, −6) = (−15, 61, −18)/70, √4270/70 long, so the up is
        // (−15, 61, −18)/65.3452 = (−0.22955, 0.93350, −0.27546). The other end mirrors x.
        new(-0.22955f * side, 0.93350f, -0.27546f);

    /// <summary>A playlist item playing <paramref name="track"/> under a new entry id, <paramref name="loops"/> times or following the track.</summary>
    internal static PlaylistItem Item(Track track, int? loops = null) => new(Guid.NewGuid(), track, loops);

    /// <summary>A generated path track, looping or not, played any way round.</summary>
    internal static readonly Gen<Track> AnyPlayedTrack =
        from track in AnyPathTrack
        from loop in Gen.Bool
        from direction in Gen.Enum<PlaybackDirection>()
        select TrackEditing.SetDirection(TrackEditing.SetLoop(track, loop), direction);

    /// <summary>One to three generated tracks and a playlist of one to five of them, each playing once, repeated or following its track, looping or not, built as the Playlist panel builds it.</summary>
    internal static readonly Gen<Scene> AnyPlaylistScene =
        from tracks in AnyPlayedTrack.Array[1, 3]
        // Per entry: which track, and 0 to follow the track or a repeat count.
        from entries in Gen.Select(Gen.Int[0, tracks.Length - 1], Gen.Int[0, 3]).Array[1, 5]
        from loops in Gen.Bool
        select PlaylistScene(tracks, entries, loops);

    /// <summary>A scene of <paramref name="tracks"/> whose playlist plays each entry's track its count of times (0 follows the track).</summary>
    private static Scene PlaylistScene(Track[] tracks, (int Track, int Loops)[] entries, bool loops)
    {
        var scene = OnePlaylist(tracks);
        foreach (var (track, count) in entries)
        {
            scene = PlaylistEditing.Add(scene, [tracks[track].Id]);
            scene = PlaylistEditing.SetLoops(scene, Entries(scene)[^1].Id, count == 0 ? null : count);
        }

        return PlaylistEditing.SetPlaylistLoops(scene, loops);
    }
}
