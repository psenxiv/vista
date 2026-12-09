using System.Numerics;

namespace Vista.Core.Display;

/// <summary>A line on screen drawn as dashes ending in an arrowhead.</summary>
public static class ArrowLine
{
    /// <summary>The dashes from <paramref name="from"/> to <paramref name="to"/>, each <paramref name="dash"/> long with <paramref name="gap"/> between, the last cut at the end.</summary>
    public static IReadOnlyList<(Vector2 Start, Vector2 End)> Dashes(Vector2 from, Vector2 to, float dash, float gap)
    {
        var length = Vector2.Distance(from, to);
        var dashes = new List<(Vector2, Vector2)>();
        if (length <= 0f || dash <= 0f || gap < 0f)
            return dashes;
        var along = (to - from) / length;
        for (var at = 0f; at < length; at += dash + gap)
            dashes.Add((from + (along * at), from + (along * MathF.Min(at + dash, length))));
        return dashes;
    }

    /// <summary>An arrowhead at <paramref name="to"/> pointing away from <paramref name="from"/>, <paramref name="length"/> long and <paramref name="width"/> across its base, or null when the line is shorter than it.</summary>
    public static (Vector2 Tip, Vector2 Left, Vector2 Right)? Head(Vector2 from, Vector2 to, float length, float width)
    {
        var line = Vector2.Distance(from, to);
        if (line < length || line <= 0f)
            return null;
        var along = (to - from) / line;
        var across = new Vector2(-along.Y, along.X) * (width / 2f);
        var back = to - (along * length);
        return (to, back + across, back - across);
    }
}
