using System.Numerics;
using Vista.Core.Camera;
using Vista.Core.Editing;
using Vista.Core.Tracks.Aiming;
using Vista.Core.Tracks.Effects;
using Vista.Core.Tracks.Playback;
using Vista.Core.Tracks.Spline;
using Vista.Core.Tracks.Timing;

namespace Vista.Core.Tracks;

/// <summary>Edits a track's points and timing: the track speed, pinned legs and holds.</summary>
public static class TrackEditing
{
    /// <summary>A new track's speed, in yalms per second.</summary>
    public const float DefaultSpeed = 5f;

    /// <summary>The slowest track or leg speed, in yalms per second.</summary>
    public const float MinSpeed = 0.001f;

    /// <summary>The fastest track or leg speed, in yalms per second.</summary>
    public const float MaxSpeed = 100f;

    /// <summary>The shortest leg, in seconds.</summary>
    public const float MinLegSeconds = 0.1f;

    /// <summary>The longest leg or hold, in seconds.</summary>
    public const float MaxSeconds = 600f;

    /// <summary>The shortest shot, in seconds.</summary>
    public const float MinShotSeconds = 0.2f;

    /// <summary>The longest shot, in seconds.</summary>
    public const float MaxShotSeconds = 3600f;

    /// <summary>Keys stay at least this many seconds apart.</summary>
    public const float MinKeyGap = 0.05f;

    /// <summary>A new track's aim height above its character's feet, in yalms.</summary>
    public const float DefaultAimHeight = 1.3f;

    /// <summary>The highest aim height, in yalms.</summary>
    public const float MaxAimHeight = 3f;

    /// <summary>A new track's smoothing, from 0 (exact) to 1 (heavy).</summary>
    public const float DefaultSmoothing = 0.3f;

    /// <summary>Yalms ahead along the path a Direction of travel camera looks, by default and at most.</summary>
    public const float DefaultLookAhead = 2.5f;
    public const float MaxLookAhead = 10f;

    private const int DurationSteps = 60;

    /// <summary>What new tracks are named after: "Track 1", "Track 2", ….</summary>
    public const string NameStem = "Track";

    /// <summary>Why a point can't join a Follow Target track that has one.</summary>
    public const string FollowHasOnePoint = "A Follow Target track has one point.";

    /// <summary>Why an edit naming a point the track doesn't have is refused.</summary>
    public const string NoSuchPoint = "There is no such point.";

    /// <summary>Why a track with several points can't aim with Follow Target.</summary>
    private const string FollowNeedsOnePoint = "Follow Target needs a track with one point.";

    /// <summary>A track with a new Id and no points at the default speed, playing forward once.</summary>
    public static Track Empty(AimMode aim = AimMode.AimKeys, string name = NameStem + " 1") =>
        new(Guid.NewGuid(), name, [], [], DefaultSpeed, aim, PlaybackDirection.Forward, false);

    /// <summary>An empty track that keeps <paramref name="track"/>'s Id, Name and anchor.</summary>
    public static Track Clear(Track track) =>
        Empty(name: track.Name) with
        {
            Id = track.Id,
            Anchor = track.Anchor,
            AnchorPlaced = track.AnchorPlaced,
        };

    /// <summary>How many timing keys the track compiles to.</summary>
    public static int KeyCount(Track track) => track.Points.Count + track.Timing.Count(t => t.Hold > 0f);

    /// <summary>What timing key <paramref name="key"/> is.</summary>
    public static KeyRole RoleOf(Track track, int key) => Locate(track, key).Role;

    /// <summary>The point timing key <paramref name="key"/> belongs to.</summary>
    public static int PointOf(Track track, int key) => Locate(track, key).Point;

    /// <summary>Index of point <paramref name="point"/>'s key.</summary>
    public static int PointKey(Track track, int point)
    {
        ValidatePointIndex(track, point, "Point");
        var key = 0;
        for (var p = 0; p < point; p++)
            key += track.Timing[p].Hold > 0f ? 2 : 1;
        return key;
    }

    /// <summary>Index of the key leg <paramref name="leg"/> leaves from: the point before it, or its hold end.</summary>
    public static int LegStartKey(Track track, int leg)
    {
        ValidateLegIndex(track, leg);
        return PointKey(track, leg - 1) + (track.Timing[leg - 1].Hold > 0f ? 1 : 0);
    }

    /// <summary>Index of the key leg <paramref name="leg"/> arrives at.</summary>
    public static int LegEndKey(Track track, int leg)
    {
        ValidateLegIndex(track, leg);
        return PointKey(track, leg);
    }

    /// <summary>Each leg's length as timing measures it, indexed by leg; index 0 is 0.</summary>
    public static float[] LegLengths(Track track)
    {
        var lengths = new float[track.Points.Count];
        if (lengths.Length < 2)
            return lengths;

        var segments = new ArcLengthTable(track.Points.Select(p => p.Position).ToArray()).SegmentLengths(
            TrackEvaluator.MinTimingLength
        );
        for (var leg = 1; leg < lengths.Length; leg++)
            lengths[leg] = segments[leg - 1];
        return lengths;
    }

    /// <summary>True when leg <paramref name="leg"/> has its own speed.</summary>
    public static bool IsPinned(Track track, int leg)
    {
        ValidateLegIndex(track, leg);
        return track.Timing[leg].LegSpeed is not null;
    }

    /// <summary>True when no leg follows the track speed, including a track with fewer than two points.</summary>
    public static bool AllPinned(Track track)
    {
        for (var leg = 1; leg < track.Points.Count; leg++)
        {
            if (track.Timing[leg].LegSpeed is null)
                return false;
        }

        return true;
    }

    /// <summary>The speed leg <paramref name="leg"/> is set to: its pinned speed, or the track's.</summary>
    public static float LegSpeed(Track track, int leg)
    {
        ValidateLegIndex(track, leg);
        return track.Timing[leg].LegSpeed ?? track.Speed;
    }

    /// <summary>Point <paramref name="point"/>'s hold, in seconds.</summary>
    public static float HoldSeconds(Track track, int point)
    {
        ValidatePointIndex(track, point, "Hold");
        return track.Timing[point].Hold;
    }

    /// <summary>Appends a point whose leg follows the track speed.</summary>
    public static Track Append(Track track, ControlPoint point) =>
        track with
        {
            Points = [.. track.Points, point],
            Timing =
            [
                .. track.Timing,
                new PointTiming { Effects = track.Timing.Count > 0 ? track.Timing[^1].Effects : CameraEffects.None },
            ],
        };

    /// <summary>Inserts a point after point <paramref name="index"/>, both halves keeping the split leg's speed and pin; after the last point it appends.</summary>
    public static Track InsertAfter(Track track, int index, ControlPoint point)
    {
        ValidatePointIndex(track, index, "Insert");
        if (index == track.Points.Count - 1)
            return Append(track, point);

        return track with
        {
            Points = ListEdit.Insert(track.Points, index + 1, point),
            Timing = ListEdit.Insert(
                track.Timing,
                index + 1,
                new PointTiming(LegSpeed: track.Timing[index + 1].LegSpeed) { Effects = track.Timing[index].Effects }
            ),
        };
    }

    /// <summary>Whether <paramref name="track"/> has a point to play.</summary>
    public static bool CanPlay(Track track) => track.Points.Count > 0;

    /// <summary>Whether <paramref name="track"/>'s points can be duplicated: not on a Follow Target track, which has one point.</summary>
    public static bool CanDuplicate(Track track) => track.Aim != AimMode.FollowTarget;

    /// <summary>Inserts an exact copy of point <paramref name="index"/> and its timing straight after it; refused on a Follow Target track.</summary>
    public static Track Duplicate(Track track, int index)
    {
        ValidatePointIndex(track, index, "Duplicate");
        if (!CanDuplicate(track))
            throw new ArgumentException(FollowHasOnePoint);
        return track with
        {
            Points = ListEdit.Insert(track.Points, index + 1, track.Points[index]),
            Timing = ListEdit.Insert(track.Timing, index + 1, track.Timing[index]),
        };
    }

    /// <summary>Removes point <paramref name="index"/>: a middle point's legs merge at the first leg's speed, an end point's leg goes.</summary>
    public static Track Delete(Track track, int index)
    {
        ValidatePointIndex(track, index, "Delete");
        var n = track.Points.Count;
        if (n == 1)
            return track with { Points = [], Timing = [] };

        var points = track.Points.ToList();
        points.RemoveAt(index);
        var timing = track.Timing.ToList();

        if (index == 0)
        {
            timing.RemoveAt(0);
            timing[0] = timing[0] with { LegSpeed = null };
            return track with { Points = points, Timing = timing };
        }

        if (index == n - 1)
        {
            timing.RemoveAt(index);
            return track with { Points = points, Timing = timing };
        }

        timing[index + 1] = timing[index + 1] with { LegSpeed = timing[index].LegSpeed };
        timing.RemoveAt(index);

        return track with
        {
            Points = points,
            Timing = timing,
        };
    }

    /// <summary>Removes points <paramref name="indices"/>, highest first, each as <see cref="Delete(Track, int)"/> removes one.</summary>
    public static Track Delete(Track track, IReadOnlyCollection<int> indices) =>
        indices.Distinct().OrderDescending().Aggregate(track, Delete);

    /// <summary>Puts the points in <paramref name="order"/> (old indices); holds and effects travel with their point, leg speeds and easing stay in their slots.</summary>
    public static Track Reorder(Track track, IReadOnlyList<int> order)
    {
        var points = BlockMove.Apply(track.Points, order);
        if (order.Select((old, slot) => old == slot).All(same => same))
            return track;

        var timing = order
            .Select(
                (moved, slot) =>
                    track.Timing[slot] with
                    {
                        Hold = track.Timing[moved].Hold,
                        Effects = track.Timing[moved].Effects,
                    }
            )
            .ToList();
        timing[0] = timing[0] with { LegSpeed = null };
        return track with { Points = points, Timing = timing };
    }

    /// <summary>Replaces point <paramref name="index"/>, keeping its timing.</summary>
    public static Track Replace(Track track, int index, ControlPoint point)
    {
        ValidatePointIndex(track, index, "Replace");
        return Equals(track.Points[index], point)
            ? track
            : track with
            {
                Points = ListEdit.Replace(track.Points, index, point),
            };
    }

    /// <summary>Sets point <paramref name="index"/>'s hold, clamped to 0 to <see cref="MaxSeconds"/> and rounded down to 0 below <see cref="MinKeyGap"/>; later keys shift with it. Unchanged when not finite.</summary>
    public static Track SetHold(Track track, int index, float seconds)
    {
        ValidatePointIndex(track, index, "Hold");
        if (!float.IsFinite(seconds))
            return track;
        var clamped = Math.Clamp(seconds, 0f, MaxSeconds);
        if (clamped < MinKeyGap)
            clamped = 0f;
        return WithTiming(track, index, track.Timing[index] with { Hold = clamped });
    }

    /// <summary>Sets point <paramref name="index"/>'s effects, each amount clamped to 0 to 1 and the pace to its range. Unchanged when a value is not finite.</summary>
    public static Track SetEffects(Track track, int index, CameraEffects effects)
    {
        ValidatePointIndex(track, index, "Effects");
        if (
            !float.IsFinite(effects.Handheld)
            || !float.IsFinite(effects.Shake)
            || !float.IsFinite(effects.Walk)
            || !float.IsFinite(effects.Pace)
        )
            return track;
        var clamped = new CameraEffects(
            Math.Clamp(effects.Handheld, 0f, 1f),
            Math.Clamp(effects.Shake, 0f, 1f),
            Math.Clamp(effects.Walk, 0f, 1f),
            Math.Clamp(effects.Pace, CameraEffects.MinPace, CameraEffects.MaxPace)
        );
        return WithTiming(track, index, track.Timing[index] with { Effects = clamped });
    }

    /// <summary>Sets which way the track plays; never touches points or timing.</summary>
    public static Track SetDirection(Track track, PlaybackDirection direction) =>
        track.Direction == direction ? track : track with { Direction = direction };

    /// <summary>Sets whether the track loops; never touches points or timing.</summary>
    public static Track SetLoop(Track track, bool loop) => track.Loop == loop ? track : track with { Loop = loop };

    /// <summary>Why <paramref name="track"/> can't take aim mode <paramref name="aim"/>, or null: Follow Target needs one point at most.</summary>
    public static string? AimRefusal(Track track, AimMode aim) =>
        aim == AimMode.FollowTarget && track.Points.Count > 1 ? FollowNeedsOnePoint : null;

    /// <summary>True when setting <paramref name="aim"/> places the Look At point from the camera: the first Look At on a track with no points.</summary>
    public static bool LookAtFromCamera(Track track, AimMode aim) =>
        aim == AimMode.LookAt && track.Points.Count == 0 && !track.LookAtPlaced;

    /// <summary>Sets the aim mode; the first Look At places its point 10 yalms along the first point's aim, or <paramref name="camera"/>'s with no points.</summary>
    public static Track SetAim(Track track, AimMode aim, ControlPoint camera)
    {
        if (track.Aim == aim)
            return track;
        var result = track with { Aim = aim };
        if (aim != AimMode.LookAt || track.LookAtPlaced)
            return result;

        var from = LookAtFromCamera(track, aim) ? camera : track.Points[0];
        return result with
        {
            LookAt = FreeCamMotion.LookAtFrom(from.Position, from.Yaw, from.Pitch),
            LookAtPlaced = true,
        };
    }

    /// <summary>Puts the Look At point at <paramref name="local"/>, relative to the track's anchor; unchanged when not finite.</summary>
    public static Track SetLookAt(Track track, Vector3 local)
    {
        if (!Vectors.IsFinite(local))
            return track;
        return track.LookAtPlaced && track.LookAt == local ? track : track with { LookAt = local, LookAtPlaced = true };
    }

    /// <summary>Names the character to watch or follow, with a player's home world or null for an NPC; a null or blank name chooses none.</summary>
    public static Track SetTarget(Track track, string? name, string? world)
    {
        var chosen = string.IsNullOrWhiteSpace(name) ? null : name;
        var home = chosen is null || string.IsNullOrWhiteSpace(world) ? null : world;
        return track.TargetName == chosen && track.TargetWorld == home
            ? track
            : track with
            {
                TargetName = chosen,
                TargetWorld = home,
            };
    }

    /// <summary>Sets the aim height above the character's feet, clamped to 0 to <see cref="MaxAimHeight"/>.</summary>
    public static Track SetAimHeight(Track track, float yalms)
    {
        if (!float.IsFinite(yalms))
            return track;
        var clamped = Math.Clamp(yalms, 0f, MaxAimHeight);
        return clamped == track.AimHeight ? track : track with { AimHeight = clamped };
    }

    /// <summary>Sets how far ahead along the path Direction of travel looks, clamped to 0 to <see cref="MaxLookAhead"/> yalms.</summary>
    public static Track SetLookAhead(Track track, float yalms)
    {
        if (!float.IsFinite(yalms))
            return track;
        var clamped = Math.Clamp(yalms, 0f, MaxLookAhead);
        return clamped == track.LookAhead ? track : track with { LookAhead = clamped };
    }

    /// <summary>Sets how heavily the aim eases onto the character, clamped to 0 to 1.</summary>
    public static Track SetSmoothing(Track track, float smoothing)
    {
        if (!float.IsFinite(smoothing))
            return track;
        var clamped = Fraction.Clamp(smoothing);
        return clamped == track.Smoothing ? track : track with { Smoothing = clamped };
    }

    /// <summary>Sets whether a Follow Target offset turns as the character turns.</summary>
    public static Track SetFollowTurns(Track track, bool turns) =>
        track.FollowTurns == turns ? track : track with { FollowTurns = turns };

    /// <summary>Sets whether a Follow Target camera looks at the character rather than keeping its recorded aim.</summary>
    public static Track SetFollowLooks(Track track, bool looks) =>
        track.FollowLooks == looks ? track : track with { FollowLooks = looks };

    /// <summary>Sets the speed unpinned legs follow, clamped to <see cref="MinSpeed"/> to <see cref="MaxSpeed"/>; unchanged when not finite.</summary>
    public static Track SetSpeed(Track track, float speed)
    {
        if (!float.IsFinite(speed))
            return track;
        var clamped = ClampSpeed(speed);
        return clamped == track.Speed ? track : track with { Speed = clamped };
    }

    /// <summary>Sets the track speed so the shot, holds included, takes <paramref name="seconds"/>, clamped to <see cref="MinShotSeconds"/> to <see cref="MaxShotSeconds"/>, as near as the ranges allow; unchanged when not finite or every leg is pinned.</summary>
    public static Track SetDuration(Track track, float seconds)
    {
        if (!float.IsFinite(seconds) || AllPinned(track))
            return track;

        var target = Math.Clamp(seconds, MinShotSeconds, MaxShotSeconds);
        var lengths = LegLengths(track);
        var fixedSeconds = track.Timing.Sum(t => (double)t.Hold);
        for (var leg = 1; leg < lengths.Length; leg++)
        {
            if (track.Timing[leg].LegSpeed is { } pinned)
                fixedSeconds += TimingCompiler.LegDuration(lengths[leg], pinned);
        }

        double Total(double speed)
        {
            var total = fixedSeconds;
            for (var leg = 1; leg < lengths.Length; leg++)
            {
                if (track.Timing[leg].LegSpeed is null)
                    total += TimingCompiler.LegDuration(lengths[leg], (float)speed);
            }

            return total;
        }

        if (Total(MinSpeed) <= target)
            return SetSpeed(track, MinSpeed);
        if (Total(MaxSpeed) >= target)
            return SetSpeed(track, MaxSpeed);

        var low = Math.Log(MinSpeed);
        var high = Math.Log(MaxSpeed);
        for (var i = 0; i < DurationSteps; i++)
        {
            var mid = (low + high) / 2.0;
            if (Total(Math.Exp(mid)) > target)
                low = mid;
            else
                high = mid;
        }

        return SetSpeed(track, (float)Math.Exp((low + high) / 2.0));
    }

    /// <summary>Pins leg <paramref name="leg"/> at <paramref name="speed"/>, clamped to <see cref="MinSpeed"/> to <see cref="MaxSpeed"/>; unchanged when not finite.</summary>
    public static Track SetLegSpeed(Track track, int leg, float speed)
    {
        ValidateLegIndex(track, leg);
        if (!float.IsFinite(speed))
            return track;
        return WithTiming(track, leg, track.Timing[leg] with { LegSpeed = ClampSpeed(speed) });
    }

    /// <summary>Pins leg <paramref name="leg"/> at the speed that takes <paramref name="seconds"/>, clamped to the leg range; unchanged when not finite.</summary>
    public static Track SetLegDuration(Track track, int leg, float seconds)
    {
        ValidateLegIndex(track, leg);
        if (!float.IsFinite(seconds))
            return track;
        return SetLegSpeed(track, leg, LegLengths(track)[leg] / Math.Clamp(seconds, MinLegSeconds, MaxSeconds));
    }

    /// <summary>Unpins leg <paramref name="leg"/> so it follows the track speed again.</summary>
    public static Track ResetLeg(Track track, int leg)
    {
        ValidateLegIndex(track, leg);
        return WithTiming(track, leg, track.Timing[leg] with { LegSpeed = null });
    }

    /// <summary>The track with point <paramref name="index"/>'s timing replaced, or the same track when it is unchanged.</summary>
    internal static Track WithTiming(Track track, int index, PointTiming value)
    {
        return track.Timing[index] == value
            ? track
            : track with
            {
                Timing = ListEdit.Replace(track.Timing, index, value),
            };
    }

    /// <summary>True when <paramref name="index"/> is one of the track's points.</summary>
    public static bool IsPoint(Track track, int index) => index >= 0 && index < track.Points.Count;

    /// <summary>True when <paramref name="leg"/> is one of the track's legs, 1 to one less than its points.</summary>
    public static bool IsLeg(Track track, int leg) => leg >= 1 && leg < track.Points.Count;

    /// <summary>True when <paramref name="key"/> is one of the track's timing keys.</summary>
    public static bool IsKey(Track track, int key) => key >= 0 && key < KeyCount(track);

    internal static void ValidateLegIndex(Track track, int index)
    {
        var n = track.Points.Count;
        if (n < 2)
            throw new ArgumentOutOfRangeException(null, "This track has no legs.");
        if (!IsLeg(track, index))
            throw new ArgumentOutOfRangeException(null, $"Leg index must be 1..{n - 1} for a {n}-point track.");
    }

    internal static void ValidatePointIndex(Track track, int index, string what)
    {
        var n = track.Points.Count;
        if (n == 0)
            throw new ArgumentOutOfRangeException(null, "This track has no points.");
        if (!IsPoint(track, index))
            throw new ArgumentOutOfRangeException(null, $"{what} index must be 0..{n - 1} for a {n}-point track.");
    }

    private static float ClampSpeed(float speed) => Math.Clamp(speed, MinSpeed, MaxSpeed);

    private static (int Point, KeyRole Role) Locate(Track track, int key)
    {
        if (!IsKey(track, key))
            throw new ArgumentOutOfRangeException(null, $"Key index must be 0..{KeyCount(track) - 1}.");

        var first = 0;
        for (var p = 0; ; p++)
        {
            var next = first + (track.Timing[p].Hold > 0f ? 2 : 1);
            if (key < next)
                return (p, key == first ? KeyRole.Point : KeyRole.HoldEnd);
            first = next;
        }
    }
}
