using System.Numerics;

namespace Vista.Core.Display;

/// <summary>Finds which of the actors' markers a click landed on.</summary>
public static class ActorMarkerHitTest
{
    /// <summary>How near the mouse must be, in pixels, to a marker that isn't a character's.</summary>
    public const float Reach = 13f;

    /// <summary>How much nearer, in pixels, a marker must be to be chosen over one that comes before it: the selected row's own, then characters, then the other rows'.</summary>
    private const float Step = 6f;

    /// <summary>The index of the marker under <paramref name="cursor"/>, or null; of those as near, the later. A character's is reached from <paramref name="characterReach"/> pixels away.</summary>
    public static int? Nearest(
        IReadOnlyList<ActorMarker> markers,
        int? selectedRow,
        Vector2 cursor,
        float characterReach
    )
    {
        int? best = null;
        var least = float.PositiveInfinity;
        for (var i = 0; i < markers.Count; i++)
        {
            if (markers[i].Screen is not { } place)
                continue;
            var distance = Vector2.Distance(place, cursor);
            if (distance > (markers[i].IsCharacter ? characterReach : Reach))
                continue;
            var score = distance + (Step * Rank(markers[i], selectedRow));
            if (score > least)
                continue;
            (best, least) = (i, score);
        }

        return best;
    }

    private static int Rank(ActorMarker marker, int? selectedRow) =>
        marker.IsCharacter ? 1
        : marker.Row == selectedRow ? 0
        : 2;
}
