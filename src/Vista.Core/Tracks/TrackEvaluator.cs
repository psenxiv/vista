using System.Numerics;
using Vista.Core.Camera;
using Vista.Core.Editing;
using Vista.Core.Tracks.Aiming;
using Vista.Core.Tracks.Playback;
using Vista.Core.Tracks.Spline;
using Vista.Core.Tracks.Timing;

namespace Vista.Core.Tracks;

/// <summary>Turns a track and a moment in time into where the camera is, looks and its field of view.</summary>
public sealed class TrackEvaluator
{
    /// <summary>Metres a segment counts as when timing, so a leg between coincident points still takes its time.</summary>
    public const float MinTimingLength = 0.1f;

    /// <summary>Closer than this, in yalms, the look-ahead spot counts as on the camera: about sixteen float steps of a coordinate 1,000 yalms from the origin.</summary>
    private const float SpotOnCamera = 1e-3f;

    /// <summary>A path whose ends are this close, in yalms, ends where it starts: too little to see.</summary>
    private const float SamePlace = 0.01f;

    private readonly Track _track;
    private readonly Vector3[] _positions;
    private readonly ArcLengthTable _table;
    private readonly float[] _lengths;
    private readonly float[] _distances;
    private readonly IReadOnlyList<TimingKey> _keys;
    private readonly TimingKey[] _distanceKeys;
    private readonly TimingCurve _curve;
    private readonly float[] _yaws;
    private readonly float[] _pitches;
    private readonly PathRotation? _rotation;
    private readonly PathChannel? _roll;
    private readonly PathChannel? _fov;
    private readonly float[] _arrive = [];
    private readonly float[] _depart = [];
    private LevelUp? _travelUp;
    private LevelUp? _lookAtUp;

    /// <summary>Total shot length: the compiled last key's time, 0 with no points.</summary>
    public double Duration => _curve.Duration;

    /// <summary>The track's compiled timing keys, positions in control-point units.</summary>
    public IReadOnlyList<TimingKey> Keys => _keys;

    /// <summary>The path's length as timing measures it, each segment at least <see cref="MinTimingLength"/>.</summary>
    public float TotalDistance => _distances[^1];

    /// <summary>True when going round from the end of a pass to the start of the next moves the camera: the path's ends are apart, and it isn't Ping-pong.</summary>
    public bool CutsAtWrap { get; }

    /// <summary>Builds the spline, arc-length table, compiled keys, distance timing curve and aim channels once for <paramref name="track"/>.</summary>
    public TrackEvaluator(Track track)
    {
        _track = track;
        _positions = track.Points.Select(p => p.Position).ToArray();
        _table = new ArcLengthTable(_positions);
        _lengths = _table.SegmentLengths(MinTimingLength);
        _distances = new float[_lengths.Length + 1];
        for (var i = 0; i < _lengths.Length; i++)
            _distances[i + 1] = _distances[i] + _lengths[i];

        var legLengths = new float[track.Points.Count];
        for (var leg = 1; leg < legLengths.Length; leg++)
            legLengths[leg] = _lengths[leg - 1];
        _keys = TimingCompiler.Compile(track, legLengths);
        _distanceKeys = _keys.Select(ToDistance).ToArray();
        _curve = new TimingCurve(_distanceKeys);
        _yaws = Angles.Unwrap(track.Points.Select(p => p.Yaw).ToArray());
        _pitches = track.Points.Select(p => p.Pitch).ToArray();
        var fovs = track.Points.Select(p => p.PlayedFov).ToArray();
        if (track.Points.Count == 0)
            return;

        CutsAtWrap =
            track.Direction != PlaybackDirection.PingPong
            && Vector3.Distance(_positions[0], _positions[^1]) > SamePlace;

        // Each point is reached at its key's time and left at its hold end's, or at once.
        _arrive = Enumerable.Range(0, track.Points.Count).Select(PointSeconds).ToArray();
        _depart = _arrive
            .Select((at, i) => track.Timing[i].Hold > 0f ? _keys[TrackEditing.PointKey(track, i) + 1].Time : at)
            .ToArray();
        var rolls = Angles.Unwrap(track.Points.Select(p => p.Roll).ToArray());
        _rotation = new PathRotation(
            _yaws.Select((yaw, i) => CameraRotation.FromAngles(yaw, _pitches[i], rolls[i])).ToArray(),
            _distances
        );
        _roll = new PathChannel(rolls, _distances);
        _fov = new PathChannel(fovs, _distances);
    }

    /// <summary>Leg <paramref name="leg"/>'s length as timing measures it.</summary>
    public float LegLength(int leg)
    {
        TrackEditing.ValidateLegIndex(_track, leg);
        return _lengths[leg - 1];
    }

    /// <summary>The times leg <paramref name="leg"/> starts and ends: its start key's and its end key's.</summary>
    public (float Start, float End) LegSpan(int leg) =>
        (_keys[TrackEditing.LegStartKey(_track, leg)].Time, _keys[TrackEditing.LegEndKey(_track, leg)].Time);

    /// <summary>The time leg <paramref name="leg"/> takes, from its start key to its end key.</summary>
    public float LegSeconds(int leg)
    {
        var (start, end) = LegSpan(leg);
        return end - start;
    }

    /// <summary>The time point <paramref name="point"/> is reached.</summary>
    public float PointSeconds(int point) => _keys[TrackEditing.PointKey(_track, point)].Time;

    /// <summary>The times point <paramref name="point"/> is reached and left, which differ while it holds.</summary>
    public (float Arrive, float Depart) PointSpan(int point) => (_arrive[point], _depart[point]);

    /// <summary>The leg whose time span holds <paramref name="time"/>, or null in a hold or outside the shot.</summary>
    public int? LegAt(float time)
    {
        for (var leg = 1; leg < _track.Points.Count; leg++)
        {
            var (start, end) = LegSpan(leg);
            if (time >= start && time <= end)
                return leg;
        }

        return null;
    }

    /// <summary>The point the camera is flying to or holding at, at <paramref name="time"/>: the last after the shot, or null with no points.</summary>
    public int? PointUpTo(double time)
    {
        for (var point = 0; point < _track.Points.Count; point++)
        {
            if (time <= _depart[point])
                return point;
        }

        return _track.Points.Count > 0 ? _track.Points.Count - 1 : null;
    }

    /// <summary>The camera's state at <paramref name="time"/>, aimed at <paramref name="target"/> when given, or null for a track with no points.</summary>
    public CameraState? Evaluate(double time, Vector3? target = null)
    {
        if (_track.Points.Count == 0)
            return null;

        if (_track.Points.Count == 1)
        {
            var only = _track.Points[0];
            var (onlyYaw, onlyPitch) = Toward(only.Position, target) ?? (only.Yaw, only.Pitch);
            return CameraState.FromAngles(only.Position, onlyYaw, onlyPitch, only.Roll, only.PlayedFov);
        }

        var distance = DistanceAt(time);
        var (cameraPosition, segment, fraction) = PlaceAt(distance);
        // Every point is within the range, but the blend can round a float step past it.
        var fov = Math.Clamp(_fov!.At(distance), EditLimits.MinFov, EditLimits.MaxFov);
        if (target is { } at && Toward(cameraPosition, at) is not null)
        {
            var toward = at - cameraPosition;
            var up =
                _track.UsesLookAt && at == _track.LookAt ? LookAtUp().At(time, toward) : CameraRotation.Upright(toward);
            return Framed(distance, cameraPosition, toward, up, fov);
        }

        return _track.Aim == AimMode.PathTangent
            ? Travel(time, distance, cameraPosition, segment, fraction, fov)
            : CameraState.FromRotation(cameraPosition, _rotation!.At(distance), fov);
    }

    /// <summary>The aim at <paramref name="target"/> from <paramref name="from"/>, or null with no target or one on the camera.</summary>
    private static (float Yaw, float Pitch)? Toward(Vector3 from, Vector3? target) =>
        target is { } at ? TrackAim.Toward(from, at) : null;

    /// <summary>Distance along the path at <paramref name="time"/>.</summary>
    public float DistanceAt(double time) => _curve.PositionAt(time);

    /// <summary>Speed along the path at <paramref name="time"/>, in distance per second.</summary>
    public float SlopeAt(double time) => _curve.SlopeAt(time);

    /// <summary>The resolved slope on one side of timing key <paramref name="key"/>, in distance per second.</summary>
    public float SideSlope(int key, KeySide side) => _curve.SideSlope(key, side);

    /// <summary>Distance along the path of a place in control-point units.</summary>
    public float DistanceOf(float position)
    {
        if (_lengths.Length == 0)
            return 0f;
        var clamped = Math.Clamp(position, 0f, _lengths.Length);
        var segment = Math.Min((int)MathF.Floor(clamped), _lengths.Length - 1);
        return _distances[segment] + ((clamped - segment) * _lengths[segment]);
    }

    /// <summary>A slope on one side of key <paramref name="key"/>, from distance per second to a ratio of that span's average speed.</summary>
    public float ToStoredSlope(int key, KeySide side, float distancePerSecond)
    {
        var secant = Secant(key, side);
        return secant == 0f ? 0f : distancePerSecond / secant;
    }

    /// <summary>The average speed, in distance per second, of the span on one side of key <paramref name="key"/>; 0 with no span.</summary>
    private float Secant(int key, KeySide side)
    {
        var start = side == KeySide.In ? key - 1 : key;
        if (start < 0 || start + 1 >= _distanceKeys.Length)
            return 0f;
        var a = _distanceKeys[start];
        var b = _distanceKeys[start + 1];
        return (b.Position - a.Position) / (b.Time - a.Time);
    }

    /// <summary>The key with its position moved from control-point units to distance along the path.</summary>
    private TimingKey ToDistance(TimingKey key) =>
        _lengths.Length == 0 ? key : key with { Position = DistanceOf(key.Position) };

    /// <summary>Splits a distance along the path into a segment index and the arc fraction into it.</summary>
    private (int Segment, float Fraction) LocateDistance(float distance)
    {
        var last = _lengths.Length - 1;
        if (distance >= _distances[^1])
            return (last, 1f);
        if (distance <= 0f)
            return (0, 0f);

        var lo = Search.LastAtOrBelow(_distances, distance, 0, _lengths.Length);

        return (lo, Fraction.Clamp((distance - _distances[lo]) / _lengths[lo]));
    }

    /// <summary>The Direction of travel frame at <paramref name="time"/>, <paramref name="distance"/> along the path: facing along the path or its look ahead, with up level (upright, or inverted over a loop) and the track's roll on top.</summary>
    private CameraState Travel(double time, float distance, Vector3 from, int segment, float fraction, float fov)
    {
        if (TravelDirection(distance, from, segment, fraction) is not { } direction)
            return CameraState.FromAngles(from, _yaws[0], _pitches[0], _roll!.At(distance), fov);

        _travelUp ??= LevelUp.Along(TravelDirection, (float)Duration, allowInverted: true, VerticalStartUp);
        return Framed(distance, from, direction, _travelUp.At(HoldStart(time), direction), fov);
    }

    /// <summary>The start of the hold <paramref name="time"/> falls in after arriving, or <paramref name="time"/> outside a hold.</summary>
    private double HoldStart(double time)
    {
        for (var point = 0; point < _arrive.Length; point++)
        {
            if (_arrive[point] < time && time <= _depart[point])
                return _arrive[point];
        }

        return time;
    }

    /// <summary>The frame at <paramref name="from"/>, <paramref name="distance"/> along the path, facing <paramref name="direction"/> with <paramref name="up"/>, the track's roll turned on top.</summary>
    private CameraState Framed(float distance, Vector3 from, Vector3 direction, Vector3 up, float fov)
    {
        var forward = Vector3.Normalize(direction);
        var roll = _roll!.At(distance);
        if (roll != 0f)
            up = CameraRotation.RollUp(up, forward, roll);
        return new CameraState(from, from + (forward * FreeCamMotion.LookAtDistance), up, fov);
    }

    /// <summary>The up for a shot that starts facing straight up: the first point's heading at pitch 90°.</summary>
    private Vector3 VerticalStartUp => CameraRotation.Up(CameraRotation.FromAngles(_yaws[0], MathF.PI / 2f, 0f));

    /// <summary>A Look At track's up: upright, turning round from point to point as the camera passes under or over its point, worked out once.</summary>
    private LevelUp LookAtUp() =>
        _lookAtUp ??= LevelUp.Along(
            time =>
                _track.LookAt - PlaceAt(DistanceAt(time)).Position is var toward
                && toward.Length() >= TrackAim.MinTargetDistance
                    ? toward
                    : null,
            (float)Duration,
            allowInverted: false,
            VerticalStartUp,
            (_arrive, _depart)
        );

    /// <summary>The Direction of travel direction at <paramref name="distance"/> along the path, unclamped: the look-ahead, else the path's own; null where the path has none.</summary>
    private Vector3? TravelDirection(float distance, Vector3 from, int segment, float fraction) =>
        LookAhead(distance, from) ?? TrackAim.PathDirection(_positions, _table, segment, fraction);

    /// <summary>The Direction of travel direction at <paramref name="time"/>, unclamped; null where the path has none.</summary>
    private Vector3? TravelDirection(double time)
    {
        var distance = DistanceAt(time);
        var (position, segment, fraction) = PlaceAt(distance);
        return TravelDirection(distance, position, segment, fraction);
    }

    /// <summary>The direction from <paramref name="from"/>, <paramref name="distance"/> along the path, to its look-ahead spot; null with no look ahead, or where the spot is within <see cref="SpotOnCamera"/> of the camera, which faces along the path instead.</summary>
    private Vector3? LookAhead(float distance, Vector3 from)
    {
        if (_track.LookAhead <= 0f)
            return null;
        var toward = SpotAhead(distance) - from;
        return toward.Length() < SpotOnCamera ? null : toward;
    }

    /// <summary>Where the look-ahead spot is at <paramref name="time"/>, or null unless the track has points and aims along its path with a look-ahead.</summary>
    public Vector3? LookAheadSpot(double time) =>
        _track.Points.Count > 0 && _track.Aim == AimMode.PathTangent && _track.LookAhead > 0f
            ? SpotAhead(DistanceAt(time))
            : null;

    /// <summary>The look-ahead spot for a camera <paramref name="distance"/> along the path: the track's look ahead further on, carried on straight the way the path finishes past its end.</summary>
    private Vector3 SpotAhead(float distance)
    {
        var spot = distance + _track.LookAhead;
        var past = spot - _distances[^1];
        if (past <= 0f)
            return PlaceAt(spot).Position;
        var end = TrackAim.PathDirection(_positions, _table, _lengths.Length - 1, 1f);
        return _positions[^1] + (end is { } way ? Vector3.Normalize(way) * past : Vector3.Zero);
    }

    /// <summary>The place on the path <paramref name="distance"/> along it, and the segment and arc fraction it's in.</summary>
    private (Vector3 Position, int Segment, float Fraction) PlaceAt(float distance)
    {
        var (segment, fraction) = LocateDistance(distance);
        return (CatmullRom.Evaluate(_positions, segment, _table.ParameterAt(segment, fraction)), segment, fraction);
    }
}
