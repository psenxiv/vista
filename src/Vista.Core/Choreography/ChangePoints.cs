namespace Vista.Core.Choreography;

/// <summary>Values that each hold from their time until the next one's, in time order.</summary>
public sealed class ChangePoints<T> : IEquatable<ChangePoints<T>>
    where T : notnull
{
    private readonly ChangePoint<T>[] _points;

    public ChangePoints(IEnumerable<ChangePoint<T>> points)
    {
        var clamped = points
            .Where(p => double.IsFinite(p.Time))
            .Select(p => p with { Time = Math.Clamp(p.Time, 0.0, ActionEditing.MaxStart) })
            .ToList();
        var kept = clamped
            .Where(
                (p, i) => !clamped.Skip(i + 1).Any(later => Math.Abs(later.Time - p.Time) < TimelineLength.SameSeconds)
            )
            .OrderBy(p => p.Time)
            .ToList();

        _points = [.. kept];
    }

    /// <summary>No change points.</summary>
    public static ChangePoints<T> None { get; } = new([]);

    public IReadOnlyList<ChangePoint<T>> Points => _points;

    public int Count => _points.Length;

    /// <summary>The last point at or before <paramref name="time"/>, or null before the first.</summary>
    public int? IndexAt(double time)
    {
        for (var i = _points.Length - 1; i >= 0; i--)
        {
            if (_points[i].Time <= time + TimelineLength.SameSeconds)
            {
                return i;
            }
        }

        return null;
    }

    /// <summary>When point <paramref name="index"/>'s value stops holding: at the next point, or for the last at <paramref name="end"/>, never before the point itself.</summary>
    public double EndOf(int index, double end) =>
        index + 1 < _points.Length ? _points[index + 1].Time : Math.Max(end, _points[index].Time);

    /// <summary>Sets the value from <paramref name="time"/>, returning the list and the point's index, or this and -1 when nothing changes.</summary>
    public (ChangePoints<T> Points, int Index) Add(double time, T value)
    {
        if (!double.IsFinite(time))
        {
            return (this, -1);
        }

        time = Math.Clamp(time, 0.0, ActionEditing.MaxStart);
        var holding = IndexAt(time);
        if (holding is { } at && EqualityComparer<T>.Default.Equals(_points[at].Value, value))
        {
            return (this, -1);
        }

        if (holding is { } same && Math.Abs(_points[same].Time - time) < TimelineLength.SameSeconds)
        {
            return (Set(same, value), same);
        }

        var list = _points.ToList();
        var index = holding is { } before ? before + 1 : 0;
        list.Insert(index, new ChangePoint<T>(time, value));
        return (new ChangePoints<T>(list), index);
    }

    /// <summary>Moves a point to <paramref name="time"/>, replacing any point already there, and returns its new index.</summary>
    public (ChangePoints<T> Points, int Index) Move(int index, double time)
    {
        if (!double.IsFinite(time))
        {
            return (this, index);
        }

        var moved = new ChangePoint<T>(Math.Clamp(time, 0.0, ActionEditing.MaxStart), _points[index].Value);
        var rest = _points.Where((_, i) => i != index).ToList();
        var result = new ChangePoints<T>(rest.Append(moved));
        return (result, result.IndexAt(moved.Time) ?? 0);
    }

    public ChangePoints<T> Set(int index, T value)
    {
        var list = _points.ToList();
        list[index] = list[index] with { Value = value };
        return new ChangePoints<T>(list);
    }

    public ChangePoints<T> Delete(int index)
    {
        var list = _points.ToList();
        list.RemoveAt(index);
        return new ChangePoints<T>(list);
    }

    public bool Equals(ChangePoints<T>? other) => other is not null && _points.AsSpan().SequenceEqual(other._points);

    public override bool Equals(object? obj) => obj is ChangePoints<T> other && Equals(other);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        foreach (var point in _points)
        {
            hash.Add(point);
        }

        return hash.ToHashCode();
    }
}
